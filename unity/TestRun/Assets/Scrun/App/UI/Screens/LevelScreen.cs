using System;
using UnityEngine.UIElements;

namespace Scrun.App
{
    // H-04 레벨·러닝복(계획 0049, Figma 610:2212). 지금 레벨·세트·누적·다음 레벨까지(서버 progress 그대로) + Lv.1–6 표.
    // 마지막 세트(Lv.6)면 H-05 완성 카드(가운데 큰 캐릭터 + "완성" 칩, 아래 "엘리트 세트 완성!")와 아래 "달리기 시작"(→ 홈 탭 코스 목록,
    // 계획 0091 PR 5, 프로토 12/03 levels).
    // 레벨은 인증 완료 기록의 누적 거리 기준이라 줄지 않음(BL-34 ①). 프로토 12/03처럼 표 제목·지난 단계 체크·임팩트 줄 없음
    // (지난 단계는 흐리지 않는 것으로 구분, 임팩트는 마이 "내 캐릭터"에)
    public sealed class LevelScreen : AppScreen
    {
        readonly Progress progress;

        public LevelScreen(Progress progress) => this.progress = progress ?? throw new ArgumentNullException(nameof(progress));

        protected override string Uxml => "UI/Level";
        public override bool HidesTabBar => true;

        protected override void OnCreate()
        {
            Q<Button>("back").clicked += () => { if (Nav.Current == this) Nav.Pop(); };
            var content = Q<VisualElement>("content");
            var p = progress;
            int stage = Math.Max(1, Math.Min(MyText.LevelStartKm.Length, p.OutfitStage));

            bool complete = stage >= MyText.LevelStartKm.Length;
            if (complete) AddComplete(content);
            else AddHero(content, p, stage);

            var levels = MyParts.Group(content);
            levels.AddToClassList("my-group--levels");
            for (int lv = 1; lv <= MyText.LevelStartKm.Length; lv++)
            {
                var row = MyParts.Row(MyText.LevelRow(lv), lv == stage ? "현재 단계" : null, null, null, chevron: false);
                row.name = "level-" + lv;
                row.EnableInClassList("my-row--current", lv == stage);
                row.EnableInClassList("my-row--locked", lv > stage);
                row.Insert(0, Face(lv, now: lv == stage));
                levels.Add(row);
            }
            MyParts.MarkLast(levels);

            var foot = Q<VisualElement>("foot");
            foot.SetVisible(complete);
            var start = Q<Button>("start");
            start.text = MyText.StartRun;
            start.clicked += StartRun;
        }

        // 우주 디자인(계획 0068, 미리보기 levels): Lv 칩(하늘색) · 세트 이름 · 누적, 오른쪽에 러닝복 캐릭터
        static void AddHero(VisualElement content, Progress p, int stage)
        {
            var hero = new VisualElement { name = "hero" };
            hero.AddToClassList("my-hero");
            var art = new VisualElement { pickingMode = PickingMode.Ignore };
            art.AddToClassList("my-hero-set");
            MyParts.SetOutfit(art, stage);
            hero.Add(art);
            hero.Add(FriendParts.Chip(MyText.Level(p.Level), FriendParts.ChipKind.Live));
            hero.Add(Styled(UiExtensions.Text(MyText.Outfit(stage), "my-hero-name"), "ui-heading"));
            hero.Add(Styled(UiExtensions.Text(MyText.LevelLead(p).Replace(" · ", "\n"), "my-hero-lead"), "ui-sm")); // 미리보기처럼 두 줄(그림 옆이 좁음)
            content.Add(hero);
        }

        // H-05 완성(프로토 levels lv >= 6): 높이 240 카드 가운데 큰 마지막 세트 캐릭터 + 왼쪽 위 "완성" 칩, 카드 아래 제목·설명
        static void AddComplete(VisualElement content)
        {
            var hero = new VisualElement { name = "complete" };
            hero.AddToClassList("my-hero");
            hero.AddToClassList("my-hero--complete");
            var art = new VisualElement { pickingMode = PickingMode.Ignore };
            art.AddToClassList("my-hero-set");
            art.AddToClassList("my-hero-set--complete");
            MyParts.SetOutfit(art, MyText.LevelStartKm.Length);
            hero.Add(art);
            hero.Add(FriendParts.Chip(MyText.CompleteChip, FriendParts.ChipKind.Warn));
            content.Add(hero);
            content.Add(Styled(UiExtensions.Text(MyText.CompleteTitle, "my-complete-title"), "ui-heading"));
            content.Add(Styled(Styled(UiExtensions.Text(MyText.CompleteBody, "my-complete-body"), "ui-text"), "ui-c2"));
        }

        // "달리기 시작": 홈 탭으로 가서 코스 목록(홈 "달리기 시작"과 같은 곳, 프로토 root('home') → courses)
        void StartRun()
        {
            var nav = Nav;
            if (nav == null || nav.Current != this) return;
            nav.ShowTabRoot(AppTab.Home); // 마이 탭에 쌓인 이 화면도 정리
            nav.Push(new CourseListScreen());
        }

        static Label Styled(Label l, string cls)
        {
            l.AddToClassList(cls);
            return l;
        }

        // 레벨 줄 얼굴 40: 지금 단계는 하늘색 테(프로토 levels)
        static VisualElement Face(int level, bool now)
        {
            var face = new VisualElement { pickingMode = PickingMode.Ignore };
            face.AddToClassList("my-level-face");
            face.AddToClassList("my-level-face--" + level); // 그 단계 러닝복 얼굴
            if (now)
            {
                var ring = new VisualElement { pickingMode = PickingMode.Ignore };
                ring.AddToClassList("my-level-ring");
                face.Add(ring);
            }
            return face;
        }
    }
}
