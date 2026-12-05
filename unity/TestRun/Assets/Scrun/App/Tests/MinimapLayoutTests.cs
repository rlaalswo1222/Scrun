using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Scrun.App.Tests
{
    // 계획 0099: 확대 미니맵에 누구를 어디에, 누구에게 이름표
    public class MinimapLayoutTests
    {
        const float Lap = 3000f;

        static MinimapLayout Layout() => new MinimapLayout { BehindM = 70f, AheadM = 230f, Margin = 15f, MinM = 35f, SpreadM = 27f };

        static MinimapRunner R(string name, float d, MinimapKind kind = MinimapKind.Person) => new MinimapRunner(name, d, kind);

        static MinimapLayout.Placed Of(MinimapLayout l, int index) => l.OnMap.Single(p => p.Index == index);

        [Test]
        public void InViewOnMapOutOfViewAtEdges()
        {
            var l = Layout();
            var rs = new List<MinimapRunner> { R("가", 300f), R("나", 600f), R("다", 100f), R("라", 3000f - 200f + 100f) };
            l.Place(100f, Lap, rs); // 나 = 100 m
            CollectionAssert.AreEquivalent(new[] { 0, 2 }, l.OnMap.Select(p => p.Index), "200 m 앞·같은 자리는 지도");
            Assert.AreEqual(1, l.EdgeAhead.Index, "500 m 앞은 위 가장자리");
            Assert.AreEqual(500f, l.EdgeAhead.Gap, 1e-3);
            Assert.AreEqual(3, l.EdgeBehind.Index, "고리라 2900 m 자리는 200 m 뒤");
            Assert.AreEqual(-200f, l.EdgeBehind.Gap, 1e-3);
        }

        [Test]
        public void EdgeIsNearestOutOfViewAndSkipsBots()
        {
            var l = Layout();
            var rs = new List<MinimapRunner> { R("멀리", 1200f), R("봇", 400f, MinimapKind.Bot), R("가까이", 700f, MinimapKind.Friend) };
            l.Place(0f, Lap, rs);
            Assert.AreEqual(2, l.EdgeAhead.Index, "지도 밖에서 가장 가까운 사람(봇 빼고)");
            Assert.IsFalse(l.EdgeBehind.Has);
        }

        [Test]
        public void EdgePrefersFriendOverNearerStranger()
        {
            var l = Layout();
            var rs = new List<MinimapRunner>
            {
                R("모르는 사람", 400f), R("친구", 900f, MinimapKind.Friend), R("뒤 사람", 3000f - 300f),
            };
            l.Place(0f, Lap, rs);
            Assert.AreEqual(1, l.EdgeAhead.Index, "앞에 친구가 있으면 더 가까운 모르는 사람보다 친구");
            Assert.AreEqual(2, l.EdgeBehind.Index, "뒤에 친구가 없으면 가장 가까운 사람");
        }

        [Test]
        public void NearPeopleSpreadAlongTrackKeepingOrder()
        {
            var l = Layout();
            var rs = new List<MinimapRunner> { R("a", 5f), R("b", 12f), R("c", 3000f - 4f), R("d", 150f) };
            l.Place(0f, Lap, rs);
            Assert.AreEqual(35f, Of(l, 0).Shown, 1e-3, "가장 가까운 앞 사람은 MinM까지 밀림");
            Assert.AreEqual(62f, Of(l, 1).Shown, 1e-3, "다음 사람은 StepM 더");
            Assert.AreEqual(-35f, Of(l, 2).Shown, 1e-3, "뒤도 같은 방식");
            Assert.AreEqual(150f, Of(l, 3).Shown, 1e-3, "멀면 제자리");
            Assert.AreEqual(5f, Of(l, 0).Gap, 1e-3, "이름표 간격은 진짜 값");
        }

        [Test]
        public void SpreadNeverPushesPastTheMapEnd()
        {
            var l = Layout();
            var rs = Enumerable.Range(0, 12).Select(i => R("r" + i, 3000f - 1f - i)).ToList(); // 뒤 1–12 m에 12명
            l.Place(0f, Lap, rs);
            Assert.AreEqual(12, l.OnMap.Count);
            Assert.IsTrue(l.OnMap.All(p => p.Shown >= -70f - 1e-3f), "뒤 범위 끝(70 m)에서 멈춤");
            Assert.AreEqual(12, l.OnMap.Select(p => p.Index).Distinct().Count());
        }

        [Test]
        public void LabelsForFriendsAndNearestAheadAndBehind()
        {
            var l = Layout();
            var rs = new List<MinimapRunner>
            {
                R("앞1", 40f), R("앞2", 90f), R("친구", 200f, MinimapKind.Friend), R("뒤1", 3000f - 20f), R("뒤2", 3000f - 60f),
                R("봇", 20f, MinimapKind.Bot),
            };
            l.Place(0f, Lap, rs);
            var labeled = l.OnMap.Where(p => p.HasLabel).Select(p => rs[p.Index].Name).ToList();
            CollectionAssert.AreEquivalent(new[] { "봇", "친구", "뒤1" }, labeled, "바로 앞(봇이어도)·바로 뒤·친구");
        }

        [Test]
        public void SameSpotCountsAsAhead()
        {
            var l = Layout();
            l.Place(500f, Lap, new List<MinimapRunner> { R("같이", 500f) });
            Assert.AreEqual(35f, l.OnMap[0].Shown, 1e-3);
            Assert.IsTrue(l.OnMap[0].HasLabel);
        }

        [Test]
        public void NoRunnersOrNoLapIsEmpty()
        {
            var l = Layout();
            l.Place(0f, Lap, null);
            Assert.AreEqual(0, l.OnMap.Count);
            l.Place(0f, 0f, new List<MinimapRunner> { R("a", 1f) });
            Assert.AreEqual(0, l.OnMap.Count);
            Assert.IsFalse(l.EdgeAhead.Has);
        }

        [Test]
        public void LabelText()
        {
            Assert.AreEqual("지환 33m 앞", MinimapLayout.LabelText("지환", 33.2f));
            Assert.AreEqual("BOT 25m 뒤", MinimapLayout.LabelText("BOT", -25f));
            Assert.AreEqual("상준 1.2km 앞", MinimapLayout.LabelText("상준", 1210f));
        }

        [Test]
        public void TextKeyChangesWhenCrossingFromBehindToAhead()
        {
            Assert.AreNotEqual(MinimapLayout.TextKey(-0.3f), MinimapLayout.TextKey(0.3f), "\"0m 뒤\" → \"0m 앞\"");
            Assert.AreEqual(MinimapLayout.TextKey(33.2f), MinimapLayout.TextKey(32.8f), "같은 33m 앞");
            Assert.AreNotEqual(MinimapLayout.TextKey(33f), MinimapLayout.TextKey(34f));
        }

        [Test]
        public void FarPersonJustPastRangeIsNotPulledIn()
        {
            var l = Layout();
            l.Place(0f, Lap, new List<MinimapRunner> { R("끝", 3000f - 80f) }); // 뒤 80 m: 범위(70) 밖, 걸침(15) 안
            Assert.AreEqual(-80f, l.OnMap[0].Shown, 1e-3, "범위 끝으로 당기지 않고 제자리");
        }
    }
}
