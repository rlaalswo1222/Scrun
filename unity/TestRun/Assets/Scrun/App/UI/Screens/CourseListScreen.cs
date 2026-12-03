using System.Collections.Generic;
using System.Linq;
using UnityEngine.UIElements;

namespace Scrun.App
{
    // C-01 코스 선택(GET /v1/courses). 홈 탭에 쌓이는 화면이라 Figma대로 뒤로 가기 버튼이 없다(아래 탭 "홈"을 다시 누르면 홈).
    // 보일 때마다 다시 불러 "지금 달리는 사람 수"를 새로 보여 준다. 카드를 누르면 상세(C-02).
    // 프로토 12/03(계획 0091 PR 3): 전체·지금 달리는 중 칩은 뺌(코스가 적고 LIVE·인원은 카드에 있음, 12/01 민재 댓글),
    // 지금 달리는 친구는 홈에서 옮겨 와 그 코스 카드 안에 "지민 · 하준 달리는 중"(GET /v1/friends/running, 못 받으면 줄 없이)
    // 기록 상세 "이 기록으로 고스트 달리기"(F-03, 계획 0053)로 오면 기록 탭에 쌓이고, 고른 코스의 러닝 설정에 그 기록을 고스트로 켜 둠
    public sealed class CourseListScreen : AppScreen
    {
        readonly RunSummary ghost;

        public CourseListScreen(RunSummary ghost = null) => this.ghost = ghost;

        VisualElement list;
        StateView state;
        List<Course> courses;
        List<RunningFriend> friends = new List<RunningFriend>();
        bool loading;

        protected override string Uxml => "UI/CourseList";
        public override string RootClass => SpaceArt.RootClass; // 프로토 12/03: 다른 탭과 같은 우주 바탕(bg_base, 계획 0091 PR 3)

        protected override void OnCreate()
        {
            list = Q<VisualElement>("list");
            state = new StateView(Q<VisualElement>("state"), SkeletonKind.Cards, "코스를 불러오지 못했어요");
            if (ghost != null) Q<Label>("lead").text = CourseText.GhostLead;
            var back = Q<Button>("back");
            back.SetVisible(ghost != null); // 홈 탭에선 Figma대로 없음, 기록 탭에 쌓였을 땐 상세로 돌아갈 길
            back.clicked += () => { if (Nav.Current == this) Nav.Pop(); };
        }

        protected internal override void OnShow() => Load();

        // 보여 줄 코스: 실사 영상(VIDEO)은 아직 달릴 수 없어 뺌
        public static List<Course> Filter(IEnumerable<Course> all) =>
            (all ?? Enumerable.Empty<Course>())
            .Where(c => c != null && c.Type != CourseText.VideoType)
            .ToList();

        async void Load()
        {
            if (loading) return;
            loading = true;
            LoadFriends();
            List<Course> got = null;
            // 처음만 스켈레톤(실패하면 그 자리에 실패 안내), 다시 보일 때(달리는 사람 수 새로)는 지금 목록을 둔 채 조용히
            bool ok = await Feedback.Load(state, courses != null, async () => got = await Api.Courses.ListAsync(), Load);
            loading = false;
            if (Root.panel == null || !ok) return; // 기다리는 사이 화면을 떠남
            courses = got ?? new List<Course>();
            Build();
        }

        // 지금 달리는 친구: 받아 둔 것으로 먼저, 새로 받으면 카드만 다시(실패는 조용히 — 친구 줄은 덤)
        async void LoadFriends()
        {
            if (Api.Friends.CachedRunning() is List<RunningFriend> cached) friends = cached;
            List<RunningFriend> got = null;
            bool ok = await Feedback.RunQuiet(async () => got = await Api.Friends.RunningAsync()); // 로그인 만료만 로그인 화면으로
            if (!ok || Root.panel == null || got == null) return;
            friends = got;
            AppRoot.SetFriendsLive(got.Count);
            Build();
        }

        void Build()
        {
            list.Clear();
            if (courses == null) return;
            var shown = Filter(courses);
            foreach (var c in shown) list.Add(Card(c));
            if (shown.Count == 0) state.Empty(CourseText.Empty);
            else state.Clear();
        }

        // 코스 카드(프로토 courses): 그림 136(LIVE·지금 N명) + 이름·달리는 사람 얼굴 + "한 바퀴 6.7km · 3D 루프 · 5구간" + (있으면) 달리는 친구 줄
        Button Card(Course c)
        {
            var id = c.CourseId;
            // 두 번 눌러 상세가 둘 쌓이지 않게(맨 위일 때만)
            var card = new Button(() => { if (Nav.Current == this) Nav.Push(new CourseDetailScreen(id, ghost: ghost)); }) { name = "course-" + id };
            card.AddToClassList("bc-card");
            card.AddToClassList("cl-card");
            card.Add(CourseParts.SpaceThumb(c.RunnersNow));
            var info = CourseParts.Part("cl-info");
            var nameRow = CourseParts.Part("cl-name-row");
            var text = CourseParts.Part("cl-name-text");
            text.Add(UiExtensions.Text(c.Name, "cl-name"));
            text.Add(UiExtensions.Text(CourseText.CardMeta(c.LengthM), "cl-meta"));
            nameRow.Add(text);
            nameRow.Add(CourseParts.Runners(c.RunnersNow));
            info.Add(nameRow);
            var mine = CourseText.FriendsOnCourse(friends, id);
            if (mine.Count > 0) info.Add(CourseParts.FriendsRunning(mine));
            card.Add(info);
            return card;
        }
    }
}
