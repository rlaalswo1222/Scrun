using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Scrun.App
{
    // 홈 탭 첫 화면 B-01–B-04(계획 0057 → 0091 PR 3, 상준 프로토 12/03 "지구 위 러닝머신"). 보일 때마다 GET /v1/home 한 번
    // (처음만 스켈레톤, 다시 보일 땐 지금 화면을 둔 채 조용히). 위에서부터:
    //  - 이번 주 궤도 카드: 목표 있음 → "2/3회"·궤도·한 줄(누르면 기록 탭), 없음 → "목표 정하기 ›"·빈 궤도(누르면 H-08 시트)
    //  - 지구·러닝머신 무대(HomeStage, 아바타는 실시간 3D + 지금 러닝복): 들어오면 잠깐 달리다 쉼, 누르면 다시 달리며 한마디
    //  - 이름판(Lv·닉네임·다음 옷까지·막대) → H-04, 달리기 시작 → 아바타가 달리기로 빨라진 뒤 C-01
    // 지금 달리는 친구 줄은 코스 목록 카드로 옮김(12/01 상준). 홈을 못 받아도 달리기 시작은 동작.
    // 앱을 켠 뒤 처음이면 끝나지 않은 러닝을 묻는다(I-04, RecoveryPrompt)
    public sealed class HomeScreen : AppScreen
    {
        const string GreetedKey = "scrun.home.greeted";        // 첫 인사를 한 계정(이 기기)
        const string CelebratedKey = "scrun.home.celebrated";  // 축하한 주기(계정|주기 첫날)

        StateView state;
        Button week, plate, start;
        VisualElement weekCount, weekSet;
        Label weekLabel, weekLeft, weekDone, weekTarget, weekMsg, plateLv, plateNext, name;
        VisualElement plateFill;
        HomeOrbit orbit;
        HomeStage stage;
        AmbientSky ambient; // v2만: 화면 하늘 별 반짝임
        HomeData home;
        bool loading, reloadAfter, entered;
        WeeklyGoalSheet sheet;

        // 홈 v2 시험(계획 0092, 상준 확인 전): true면 시안 무대(HomeStageV2·은하수 하늘·인공위성)·일직선 궤도·이름판 v2.
        // 되돌리기 = false(옛 그림·USS는 그대로 둠)
        internal const bool UseV2 = true;

        protected override string Uxml => "UI/Home";
        public override string RootClass => UseV2 ? "app-root--home-v2" : SpaceArt.RootClass; // 프로토 12/03: 홈도 다른 탭과 같은 우주 바탕(bg_base), 행성은 카드 밑 층

        // 테스트
        internal HomeText.State? Shown { get; private set; }
        internal bool SheetOpen => sheet?.Open == true;
        internal HomeStage Stage => stage;

        protected override void OnCreate()
        {
            // 여기가 홈이라 I-09 "홈으로"는 뺌. 달리기 시작은 늘 보여 그대로 됨
            state = new StateView(Q<VisualElement>("state"), SkeletonKind.Cards, HomeText.FailTitle).WithoutHomeButton();
            week = Q<Button>("week");
            weekCount = Q<VisualElement>("week-count");
            weekSet = Q<VisualElement>("week-set");
            weekLabel = Q<Label>("week-label");
            weekLeft = Q<Label>("week-left");
            weekDone = Q<Label>("week-done");
            weekTarget = Q<Label>("week-target");
            weekMsg = Q<Label>("week-msg");
            plate = Q<Button>("plate");
            plateLv = Q<Label>("plate-lv");
            plateNext = Q<Label>("plate-next");
            plateFill = Q<VisualElement>("plate-fill");
            name = Q<Label>("name");
            start = Q<Button>("start");
            orbit = new HomeOrbit();
            Q<VisualElement>("orbit-slot").Add(orbit);
            stage = new HomeStage(Q<VisualElement>("stage"), UseV2 ? StageLayout.V2 : StageLayout.V1);
            if (UseV2)
            {
                Root.Q(className: "hs")?.AddToClassList("hs--v2");
                orbit.Straight = true;
                ambient = new AmbientSky(92, 20, 3, 0); // 화면 하늘 반짝임(프로토 28개 / 140% 높이 → 화면에 20개), 맨 뒤 층
                Root.Insert(0, ambient);
            }

            weekLabel.text = HomeText.WeekLabel;
            Q<Label>("week-set-text").text = HomeText.EmptySet;
            Q<Label>("start-text").text = HomeText.Start;

            start.clicked += Start;
            week.clicked += OpenWeek;
            plate.clicked += () => { if (CanPush && home?.Progress != null) Nav.Push(new LevelScreen(home.Progress)); };
            stage.Hit.clicked += TapCharacter;

            week.SetVisible(false);
            plate.SetVisible(false);
        }

        // 두 번 눌러 둘 쌓이지 않게(맨 위일 때만), 시트가 떠 있으면 무시
        bool CanPush => Nav != null && Nav.Current == this && !SheetOpen && !stage.Going; // 달리기 시작 연출 중(0.7초)엔 다른 것 안 받음

        void Start()
        {
            if (!CanPush) return;
            stage.Go(() => { if (Nav != null && Nav.Current == this) Nav.Push(new CourseListScreen()); });
        }

        // 앱을 켠 뒤 처음이면 끝나지 않은 러닝을 묻고(I-04, 계획 0052), 지난번에 서버에 못 보낸 달리기 기록(기기에 남긴 것)을
        // 뒤에서 보낸다(계획 0037). 보내기 실패는 화면에 안 알림(다음에 다시)
        protected internal override void OnShow()
        {
            RecoveryPrompt.CheckOnShow(this, FlushPendingRuns);
            entered = false;
            stage.Show(home?.Progress?.OutfitStage ?? CachedOutfitStage);
            if (Application.isPlaying) ambient?.Play();
            Load();
        }

        protected internal override void OnHide()
        {
            stage.Hide();
            ambient?.Pause();
        }

        protected internal override void OnDestroy() => stage.Dispose();

        protected internal override bool OnBack()
        {
            if (RecoveryPrompt.OnBack()) return true; // I-04가 맨 위(목표 시트 위에 뜰 수 있음)
            if (SheetOpen)
            {
                sheet.Close();
                return true;
            }
            return false;
        }

        static async void FlushPendingRuns()
        {
            try { await PendingRunStore.Default.FlushAsync(RunRecordUploader.TokenSubject(Api.Session.AccessToken)); }
            catch (Exception e) { Debug.LogException(e); }
        }

        // 홈을 받기 전 무대 옷: 지난 응답(캐시)의 러닝복 단계, 없으면 1
        static int CachedOutfitStage => Api.Users.CachedHome()?.Progress?.OutfitStage ?? 1;

        // 불러오는 중에 다시 부르면(목표를 저장한 직후 등) 지금 것이 끝난 뒤 한 번 더 받음(진행 중 응답은 저장 전 값일 수 있음, 리뷰)
        async void Load()
        {
            if (loading)
            {
                reloadAfter = true;
                return;
            }
            loading = true;
            reloadAfter = false;
            // 앱을 다시 켰을 때: 지난 응답(캐시)으로 먼저 그리고 아래에서 조용히 새로 받음(스켈레톤 없음, 계획 0074 A)
            if (home == null && Api.Users.CachedHome() is HomeData cached) Show(cached);
            HomeData got = null;
            bool ok = await Feedback.Load(state, home != null, async () => got = await Api.Users.HomeAsync(), Load);
            loading = false;
            if (Root.panel == null) return; // 기다리는 사이 화면을 떠남(다시 보일 때 OnShow가 받음)
            if (ok && got != null)
            {
                Show(got);
                TabPrefetch.Run(); // 기록·친구 탭 첫 화면을 뒤에서 받아 둠(이번 실행에 한 번, 계획 0074 B)
            }
            else if (!entered) EnterStage(); // 못 받아도 무대는 움직임(말풍선 없이)
            if (reloadAfter) Load();
        }

        internal void Show(HomeData h)
        {
            home = h ?? new HomeData();
            state.Clear();
            week.SetVisible(true);
            plate.SetVisible(true);
            AppRoot.SetFriendsLive(home.RunningFriends?.Count ?? 0); // 친구 탭 LIVE 숫자(친구 줄은 코스 목록으로 옮김)

            var s = HomeText.Pick(home);
            Shown = s;
            var g = home.WeeklyGoal;
            bool hasGoal = WeeklyGoalText.HasGoal(g);
            weekCount.SetVisible(hasGoal);
            weekSet.SetVisible(!hasGoal);
            weekLeft.text = hasGoal ? HomeText.DaysLeft(g) : HomeText.EmptyRange;
            if (hasGoal)
            {
                weekDone.text = HomeText.CountDone(g);
                weekTarget.text = HomeText.CountTarget(g);
                weekMsg.text = HomeText.WeekMessage(g, HomeText.RanToday(home.RecentRuns, DateTime.Now));
                orbit.Set(g.TargetCount ?? 0, g.DoneCount);
            }
            else
            {
                weekMsg.text = HomeText.EmptyMsg;
                orbit.Set(0, 0);
            }

            var p = home.Progress;
            name.text = string.IsNullOrEmpty(home.Nickname) ? HomeText.DefaultName : home.Nickname;
            plateLv.text = MyText.Level(p?.Level ?? 1);
            plateNext.text = p == null ? "" : HomeText.NextOutfit(p);
            plateFill.style.width = Length.Percent(Math.Max(4f, HomeText.LevelFill(p) * 100f));

            stage.Show(p?.OutfitStage ?? 1);
            if (!entered) EnterStage();
        }

        // 무대 들어오기: 잠깐 달리다 쉼 + (첫 이용이면 인사 / 이번 주 목표를 처음 채웠으면 축하) 한 번
        void EnterStage()
        {
            entered = true;
            stage.Enter();
            if (home == null) return;
            string uid = RunRecordUploader.TokenSubject(Api.Session.AccessToken) ?? "";
            bool greeted = PlayerPrefs.GetString(GreetedKey, "") == uid;
            string celebrated = PlayerPrefs.GetString(CelebratedKey, "");
            string mine = celebrated.StartsWith(uid + "|", StringComparison.Ordinal) ? celebrated.Substring(uid.Length + 1) : "";
            var line = HomeText.EnterLine(home, greeted, mine);
            if (line == null) return;
            if (line == HomeText.Greet) PlayerPrefs.SetString(GreetedKey, uid);
            else PlayerPrefs.SetString(CelebratedKey, uid + "|" + HomeText.CycleKey(home.WeeklyGoal));
            PlayerPrefs.Save();
            Root.schedule.Execute(() => Say(line, 2600)).ExecuteLater(500);
        }

        // 캐릭터를 누름: 쉬고 있으면 다시 달리고, 자세별 한마디(1.8초)
        void TapCharacter()
        {
            if (!CanPush) return;
            stage.Tap();
            Say(HomeText.Say(home, DateTime.Now), 1800);
        }

        void Say(string text, long ms)
        {
            if (Root.panel == null || string.IsNullOrEmpty(text)) return;
            stage.Say(text, ms);
        }

        // 궤도 카드: 목표가 있으면 기록 탭(프로토 weekTap), 없으면 H-08 목표 정하기 시트
        void OpenWeek()
        {
            if (!CanPush || home == null) return;
            if (WeeklyGoalText.HasGoal(home.WeeklyGoal)) Nav.SelectTab(AppTab.Records);
            else if (sheet?.Saving != true) sheet = new WeeklyGoalSheet(Root, home.WeeklyGoal ?? new WeeklyGoal(), _ => { if (Root.panel != null) Load(); });
        }
    }
}
