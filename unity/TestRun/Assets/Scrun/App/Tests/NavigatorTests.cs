using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine.UIElements;

namespace Scrun.App.Tests
{
    // 화면 전환 규칙: 탭마다 따로 쌓임, 같은 탭 다시 누르면 첫 화면으로, 흐름 화면은 아래 탭 없음, 화면 생명주기 순서.
    public class NavigatorTests
    {
        sealed class Probe : AppScreen
        {
            public readonly string Name;
            public readonly List<string> Log;
            public bool Hides;
            public Probe(string name, List<string> log) { Name = name; Log = log; }
            protected override string Uxml => "UI/Placeholder";
            public override bool HidesTabBar => Hides;
            protected override void OnCreate() => Log.Add(Name + ":create");
            protected internal override void OnShow() => Log.Add(Name + ":show");
            protected internal override void OnHide() => Log.Add(Name + ":hide");
            protected internal override void OnDestroy() => Log.Add(Name + ":destroy");
        }

        sealed class Broken : AppScreen
        {
            protected override string Uxml => "UI/없는화면";
        }

        List<string> log;
        VisualElement host, tabBar;
        Navigator nav;

        [SetUp]
        public void SetUp()
        {
            log = new List<string>();
            host = new VisualElement();
            tabBar = new VisualElement();
            foreach (var n in new[] { "home", "records", "friends", "me" }) tabBar.Add(new Button { name = "tab-" + n });
            nav = new Navigator(host, tabBar, t => new Probe(t.ToString(), log));
        }

        static bool Visible(VisualElement e) => e.style.display != DisplayStyle.None;
        string Top => ((Probe)nav.Current).Name;

        [Test]
        public void 탭마다_따로_쌓이고_탭을_바꿔도_남는다()
        {
            nav.ShowTabs(AppTab.Home);
            nav.Push(new Probe("상세", log));
            nav.SelectTab(AppTab.Records);
            Assert.AreEqual("Records", Top);
            nav.SelectTab(AppTab.Home);
            Assert.AreEqual("상세", Top, "홈 탭에 쌓아 둔 화면이 그대로");
            Assert.IsTrue(tabBar.Q<Button>("tab-home").ClassListContains("tab--selected"));
            Assert.IsFalse(tabBar.Q<Button>("tab-records").ClassListContains("tab--selected"));
        }

        [Test]
        public void 지금_탭을_다시_누르면_그_탭_첫_화면으로()
        {
            nav.ShowTabs(AppTab.Home);
            nav.Push(new Probe("상세1", log));
            nav.Push(new Probe("상세2", log));
            nav.SelectTab(AppTab.Home);
            Assert.AreEqual("Home", Top);
            CollectionAssert.Contains(log, "상세2:destroy");
            CollectionAssert.Contains(log, "상세1:destroy");
        }

        [Test]
        public void 뒤로는_맨_아래에서_멈추고_생명주기는_순서대로()
        {
            nav.ShowTabs(AppTab.Home);
            nav.Push(new Probe("상세", log));
            Assert.IsTrue(nav.Pop());
            Assert.IsFalse(nav.Pop(), "탭 첫 화면에서는 더 못 감");
            CollectionAssert.AreEqual(new[]
            {
                "Home:create", "Home:show",
                "상세:create", "Home:hide", "상세:show", // 새 화면을 먼저 만들어 본 뒤에 바꿈
                "상세:hide", "상세:destroy", "Home:show",
            }, log);
            Assert.AreEqual(1, host.childCount, "없어진 화면은 트리에서도 빠짐");
        }

        [Test]
        public void 흐름_화면은_아래_탭이_없고_탭으로_가면_흐름은_정리된다()
        {
            nav.StartFlow(new Probe("로그인", log));
            Assert.IsFalse(nav.InTabs);
            Assert.IsFalse(Visible(tabBar));
            nav.SelectTab(AppTab.Friends); // 흐름 중엔 탭 버튼이 무시됨
            Assert.AreEqual("로그인", Top);

            nav.ShowTabs(AppTab.Me);
            Assert.IsTrue(nav.InTabs);
            Assert.IsTrue(Visible(tabBar));
            Assert.AreEqual("Me", Top);
            CollectionAssert.Contains(log, "로그인:destroy");
        }

        [Test]
        public void 탭_안에서도_아래_탭을_숨기는_화면이_있다()
        {
            nav.ShowTabs(AppTab.Home);
            nav.Push(new Probe("전체 화면", log) { Hides = true });
            Assert.IsFalse(Visible(tabBar));
            nav.Pop();
            Assert.IsTrue(Visible(tabBar));
        }

        [Test]
        public void 흐름을_새로_시작하면_탭에_쌓인_화면도_모두_정리된다()
        {
            nav.ShowTabs(AppTab.Home);
            nav.Push(new Probe("상세", log));
            nav.StartFlow(new Probe("다시 로그인", log));
            CollectionAssert.Contains(log, "상세:destroy");
            CollectionAssert.Contains(log, "Home:destroy");
            Assert.AreEqual(1, host.childCount);
        }
        [Test]
        public void 새_화면을_못_만들면_지금_화면이_그대로_남는다()
        {
            nav.ShowTabs(AppTab.Home);
            Assert.Throws<System.InvalidOperationException>(() => nav.Push(new Broken()));
            Assert.AreEqual("Home", Top);
            Assert.IsTrue(Visible(nav.Current.Root));

            nav.Push(new Probe("상세", log));
            Assert.Throws<System.InvalidOperationException>(() => nav.StartFlow(new Broken()));
            Assert.IsTrue(nav.InTabs, "흐름으로 넘어가지 않음");
            Assert.AreEqual("상세", Top);
            Assert.IsTrue(Visible(nav.Current.Root));
        }

        [Test]
        public void 첫_화면으로_돌아갈_때_중간_화면은_다시_보이지_않는다()
        {
            nav.ShowTabs(AppTab.Home);
            nav.Push(new Probe("A", log));
            nav.Push(new Probe("B", log));
            log.Clear();
            nav.SelectTab(AppTab.Home);
            CollectionAssert.DoesNotContain(log, "A:show");
            CollectionAssert.AreEqual(new[] { "B:hide", "B:destroy", "A:destroy", "Home:show" }, log);
        }

        [Test]
        public void 첫_화면에서_지금_탭을_다시_누르면_재선택만_알린다()
        {
            var got = new List<AppTab>();
            nav.Reselected += got.Add;
            nav.ShowTabs(AppTab.Records);
            log.Clear();
            nav.SelectTab(AppTab.Records);
            CollectionAssert.AreEqual(new[] { AppTab.Records }, got);
            CollectionAssert.IsEmpty(log, "화면은 다시 만들거나 보이지 않음");
            Assert.AreEqual("Records", Top);
        }

        [Test]
        public void 쌓인_화면이_있으면_첫_화면으로만_가고_재선택은_안_알린다()
        {
            var got = new List<AppTab>();
            nav.Reselected += got.Add;
            nav.ShowTabs(AppTab.Home);
            nav.Push(new Probe("상세", log));
            nav.SelectTab(AppTab.Home);
            Assert.AreEqual("Home", Top);
            CollectionAssert.IsEmpty(got);
        }

        sealed class World : AppScreen
        {
            protected override string Uxml => "UI/Placeholder";
            public override bool ShowsWorld => true;
        }

        static VisualElement Backdrop(AppScreen s) => ScreenTransitions.BackdropOf(s.Root);

        // 계획 0106: 넘기는 동안 두 화면이 겹쳐 비치지 않게 화면마다 바탕(평소엔 숨김), 맵처럼 뒤 3D가 보이는 화면은 없음
        [Test]
        public void 화면마다_숨긴_바탕을_맨_아래에_두고_맵_화면엔_안_둔다()
        {
            nav.ShowTabs(AppTab.Home);
            var detail = new Probe("상세", log);
            nav.Push(detail);
            var b = Backdrop(detail);
            Assert.IsNotNull(b, "바탕이 Root 맨 아래");
            Assert.AreEqual(DisplayStyle.None, b.style.display.value, "움직임이 없으면 안 보임");
            Assert.AreEqual(PickingMode.Ignore, b.pickingMode);
            var map = new World();
            nav.Push(map);
            Assert.IsNull(Backdrop(map));
        }

        // 나가는 동안 고정한 높이·보이던 바탕은 다시 보일 때(움직임이 끊기거나 끝나면 같은 정리) 남지 않음
        [Test]
        public void 다시_보이면_나갈_때_고정한_높이와_바탕을_푼다()
        {
            var el = new VisualElement();
            ScreenTransitions.AddBackdrop(el, "app-root--celebrate");
            var b = ScreenTransitions.BackdropOf(el);
            Assert.IsTrue(b.ClassListContains("app-root--celebrate"), "그 화면의 바탕 클래스");
            el.style.bottom = StyleKeyword.Auto; // Leave가 움직이는 동안 넣는 값
            el.style.height = 500f;
            b.style.display = DisplayStyle.Flex;
            new ScreenTransitions().Enter(el, NavMotion.None);
            Assert.AreEqual(StyleKeyword.Null, el.style.height.keyword);
            Assert.AreEqual(StyleKeyword.Null, el.style.bottom.keyword);
            Assert.AreEqual(DisplayStyle.None, b.style.display.value);
        }

        [Test]
        public void 숨는_중인_탭_바는_안_보이는_것으로_본다()
        {
            Assert.IsTrue(SafeArea.BarShown(tabBar));
            tabBar.AddToClassList(Navigator.TabBarLeaving);
            Assert.IsFalse(SafeArea.BarShown(tabBar), "내려가는 동안 아래 여백은 화면 쪽으로");
            tabBar.RemoveFromClassList(Navigator.TabBarLeaving);
            tabBar.style.display = DisplayStyle.None;
            Assert.IsFalse(SafeArea.BarShown(tabBar));
        }
    }
}

