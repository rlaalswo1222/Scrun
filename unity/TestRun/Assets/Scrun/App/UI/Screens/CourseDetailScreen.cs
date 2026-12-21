using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;

namespace Scrun.App
{
    // C-02 코스 상세(GET /v1/courses/{id}). "맵 입장"을 누르면 가로 맵 화면으로 가고, 입장(POST /entries)·로딩(I-10)·가득 참(I-11)은 맵 화면이 맡는다.
    // 순서: "맵 입장" → 모션 권한 확인(계획 0025, 없으면 팝업·I-05) → 맵 → 보정 없음(409)이면 보정 안내(A-11, 계획 0023) → 다시 Enter(모션은 이미 허용이라 통과).
    // 맵 화면이 입장하지 못하고 돌려보내면(ReturnFromMap): 보정 없음 → 보정 안내를 거쳐 다시 입장, 다른 코스 보기 → 목록으로.
    // 없는 코스(404)는 안내창 대신 화면 안에 "다른 코스 보기"로 보여 준다(목록으로 바로 돌아가면 목록 불러오기 안내가 덮을 수 있음).
    public sealed class CourseDetailScreen : AppScreen
    {
        readonly string courseId;
        CourseDetail course;
        Label title, description, runners, length, friends, friendsUnit, liveTag, liveText;
        int friendsAsk;  // 친구 수 요청 번호(늦게 온 옛 답은 버림)
        bool friendsKnown;
        Button enter;
        VisualElement content;
        StateView state;
        bool loading, skipReload, notFound, gating, fromCalibration;
        FriendParts.Sheet calibSheet; // C-03 "먼저 속도 보정이 필요해요"(계획 0091 PR 3)
        FriendParts.Sheet newPlaceSheet; // "처음 보는 곳이에요"(계획 0115)
        FriendParts.Sheet recalibrateSheet; // "속도를 다시 맞춰 볼까요?"(계획 0116)
        string adoptId; // "전에 보정한 곳"에서 서버 보정을 옮겨 올릴 새 장소 ID(다시 시도해도 같은 ID, 계획 0115 리뷰)
        CalibrationRecord latestForAdopt; // 새 헬스장 판단 때 받은 가장 최근 보정(아는 헬스장이 없을 때 "전에 보정한 곳"이 이 장소로 옮겨 씀)
        MapScreen map; // 띄운 맵(돌아올 때 끝낸 기록 ID를 받음)
        bool enterOnLoad; // 친구 탭 "같이 달리기"(G-03, 계획 0044): 처음 불러오면 바로 "맵 입장"
        RunningFriend together; // 같이 달리기로 왔으면 그 친구(계획 0047): 다음 맵 한 번만 친구 뒤로 입장(X로 나와도 비워짐)
        readonly RunSummary ghost; // 기록 상세 "이 기록으로 고스트 달리기"로 왔으면 그 기록(계획 0053): 러닝 설정에 고스트를 켜 둠(다시 입장해도)

        public CourseDetailScreen(string courseId, bool enterOnLoad = false, RunningFriend together = null, RunSummary ghost = null)
        {
            this.courseId = courseId;
            this.enterOnLoad = enterOnLoad;
            this.together = together;
            this.ghost = ghost;
        }

        const float HeroHeight = 366f; // HomeSpace.uss .cd-hero height(안전 영역 안 기준)

        protected override string Uxml => "UI/CourseDetail";
        public override bool HidesTabBar => true;
        public override string RootClass => SpaceArt.CourseDetailRootClass; // 우주 시안 C-02(계획 0062)

        protected override void OnCreate()
        {
            Q<Button>("back").clicked += () => Nav.Pop();
            title = Q<Label>("title");
            description = Q<Label>("description");
            runners = Q<Label>("runners");
            length = Q<Label>("length");
            friends = Q<Label>("friends");
            friendsUnit = Q<Label>("friends-unit");
            SetFriends(null);
            liveTag = Q<Label>("live-tag");
            liveText = Q<Label>("live-text");
            content = Q<VisualElement>("content");
            SafeArea.BleedTop(Q<ScrollView>("scroll"), Q<VisualElement>("hero"), HeroHeight); // 그림을 상태 표시줄 밑까지(QA 0096 #13)
            var zones = Q<VisualElement>("zones");
            zones.Add(CourseParts.Zones("cd-zones", "cd-zone-icon", labels: true));
            state = new StateView(Q<VisualElement>("state"), SkeletonKind.Detail, "코스를 불러오지 못했어요");
            enter = Q<Button>("enter");
            enter.clicked += Enter;
            content.SetVisible(false);
            enter.SetEnabled(false);
        }

        // 맵에서 나왔을 때도 인원을 새로(곧 다른 곳으로 갈 때는 빼고).
        // 보정에서 돌아올 때도 다시 불러오지 않음: 끝나면 곧바로 맵으로 가서, 불러오기 오류창이 맵을 덮을 수 있음
        protected internal override void OnShow()
        {
            if (fromCalibration)
            {
                fromCalibration = false;
                return;
            }
            if (!skipReload && !notFound) Load();
        }

        async void Load()
        {
            if (loading) return;
            loading = true;
            LoadFriends(); // 코스와 같이(따로 기다리지 않음)
            CourseDetail got = null;
            // 처음만 스켈레톤(실패하면 그 자리에), 인증·맵에서 돌아오면 지금 상세를 둔 채 조용히(그새 없어진 코스면 그대로 알림)
            bool ok = await Feedback.Load(state, course != null, async () => got = await Api.Courses.GetAsync(courseId), Load, OnLoadFailure);
            loading = false;
            // 바로 입장은 첫 불러오기 한 번만: 실패했거나 그 사이 다른 화면이 덮였으면 그냥 상세(나중에 다시 불러올 때 몰래 맵으로 가지 않게)
            bool autoEnter = enterOnLoad && ok && got != null && Nav.Current == this;
            enterOnLoad = false;
            if (Root.panel == null) return;
            if (ok && got != null)
            {
                course = got;
                Render();
                if (autoEnter) Enter();
            }
            else if (notFound)
            {
                ShowNotFound();
            }
            else if (ok && course == null)
            {
                state.Failed(null, Load); // 빈 응답(리뷰): 아무것도 안 보이는 화면에 갇히지 않게
            }
        }

        void Render()
        {
            content.SetVisible(true);
            state.Clear();
            title.text = course.Name;
            description.text = course.Description ?? "";
            liveTag.parent.SetVisible(course.RunnersNow > 0); // LIVE 칩(점 + 글자를 감싼 칸, 계획 0068)
            liveText.EnableInClassList("cd-live-text--alone", course.RunnersNow <= 0); // LIVE가 없으면 왼쪽 여백 없이
            liveText.text = CourseText.RunningNow(course.RunnersNow);
            runners.text = System.Math.Max(0, course.RunnersNow).ToString();
            length.text = CourseText.KmNumber(course.LengthM);
            enter.SetEnabled(true);
        }

        // 친구 칸: 지금 달리는 친구 중 이 코스(GET /v1/friends/running). 다시 불러오는 동안·실패하면 지난 값 그대로(처음이면 "–")
        async void LoadFriends()
        {
            int ask = ++friendsAsk;
            try
            {
                var list = await Api.Friends.RunningAsync();
                if (Root.panel == null || ask != friendsAsk) return;
                SetFriends(CourseText.FriendsOn(list, courseId));
            }
            catch (ApiException) { /* 친구 수만 못 보여 줌 */ }
        }

        // null이면 "–"(단위 "명"은 숨김), 한 번 받은 뒤엔 실패해도 그 값 유지
        void SetFriends(int? n)
        {
            if (n == null && friendsKnown) return;
            friendsKnown = n != null;
            friends.text = n?.ToString() ?? "–";
            friendsUnit.SetVisible(n != null);
        }

        void ShowNotFound()
        {
            var (t, b) = CourseText.Failure(CourseText.CourseNotFound).Value;
            content.SetVisible(false);
            enter.SetEnabled(false);
            state.Message(t, b, "다른 코스 보기", () => { if (Nav?.Current == this) Nav.Pop(); });
        }

        // 맵 입장 전 모션 권한 확인(계획 0025): 아직 안 물어봤으면 팝업, 거부·제한이면 I-05
        async void Enter()
        {
            if (course == null || gating || Nav.Current != this) return; // 두 번 눌러 맵이 둘 쌓이지 않게
            var motion = Onboarding.MotionStatus();
            if (Onboarding.BeforeMap(motion) == MotionGate.Ask)
            {
                gating = true;
                try { motion = await Onboarding.Ask(PermissionKind.Motion); } // 답이 안 오면 시간 제한 뒤 지금 상태로(입장 버튼이 잠기지 않게)
                finally { gating = false; }
                if (Root.panel == null || Nav.Current != this) return;
            }
            switch (Onboarding.BeforeMap(motion))
            {
                case MotionGate.Go:
                    GoToMap();
                    break;
                case MotionGate.Blocked:
                    Nav.Push(new MotionDeniedScreen(onGranted: AfterMotionGranted, onLater: PopQuietly));
                    break;
                // Ask: 시간 제한 안에 답이 없었음(거부한 게 아님) → 아무것도 안 띄우고 다시 누를 수 있게만
            }
        }

        // 모션 권한 뒤 맵으로(프로토 enterMap 순서): 기기에 망이 없으면 I-07 전체 화면 → 헬스장 판단(계획 0115, 처음이면 위치 팝업) →
        // 보정이 없으면 C-03 시트, 새 헬스장인데 다른 곳 보정이 있으면 "처음 보는 곳이에요" 시트(맵을 불러오기 전에), 아니면 맵
        async void GoToMap()
        {
            if (gating || Nav.Current != this) return;
            if (!StateView.HasNetwork())
            {
                ShowOffline();
                return;
            }
            gating = true;
            EntryCalibration? next = null;
            try
            {
                // 위치 팝업은 덮개 없이(시스템 팝업 뒤가 "잠시만요"로 덮이지 않게). 답이 없거나 실패해도 장소 모름으로 계속
                await PlaceCheck.AskIfNeededAsync(Native.Location);
                if (Root.panel == null || Nav.Current != this) return;
                Feedback.ShowLoading(true); // 위치 찾기(최대 4초)·서버 보정 확인
                try
                {
                    var place = await PlaceCheck.ResolveAsync(Native.Location, GymPlaceStore.Load(), askPermission: false, DateTime.UtcNow);
                    next = await DecideCalibrationAsync(place);
                }
                finally { Feedback.ShowLoading(false); }
            }
            finally { gating = false; }
            if (next == null || Root.panel == null || Nav.Current != this) return;
            if (next == EntryCalibration.Go && PlaceCheck.Current.Kind == PlaceKind.Known)
            {
                GymPlaceStore.Load().Touch(PlaceCheck.Current.PlaceId, DateTime.UtcNow); // 마이 재보정이 저장할 "마지막 헬스장"
                GymPlaceStore.Save();
            }
            switch (next.Value)
            {
                case EntryCalibration.Calibrate: ShowCalibrationSheet(); break;
                case EntryCalibration.AskNewPlace: ShowNewPlaceSheet(); break;
                default: PushMap(); break;
            }
        }

        // 쓸 보정이 있나: 센서·이 폰에 못 올린 보정(맵 입장 409 길이 올림)을 먼저 보고, 없으면 서버(아는 헬스장이면 그곳 것, 아니면 가장 최근 것).
        // 서버에 못 물으면(연결 등) 들어가 보고 서버 409·맵의 보정 불러오기가 판단 → Go. 로그인 만료·앱 오류는 공통 안내가 떴으니 멈춤 → null
        async Task<EntryCalibration?> DecideCalibrationAsync(PlaceResult place)
        {
            latestForAdopt = null;
            string pid = place.QueryPlaceId;
            // 이 폰에 못 올린 보정이 있으면 먼저 조용히 올림(다른 곳 보정이 서버에 있으면 입장 409가 안 나서 올릴 기회가 없음, 계획 0115 리뷰).
            // 실패해도 그대로 판단(남긴 보정은 센서·입장 409 길이 씀)
            if (CalibrationStore.Pending != null) await Feedback.RunQuiet(CalibrationStore.UploadPendingAsync, _ => true);
            bool hasForPlace, hasAny;
            try
            {
                hasForPlace = CalibrationStore.SensorHasFor(Native.Speed, pid) || CalibrationStore.PendingFor(pid);
                hasAny = Native.Speed.HasCalibration || CalibrationStore.Pending != null;
            }
            catch (Exception) { return EntryCalibration.Go; } // 센서 없는 빌드: 서버가 판단
            if (place.Kind == PlaceKind.Known && hasForPlace) return EntryCalibration.Go;
            if (place.Kind == PlaceKind.Unknown && (hasAny || HasModel(Api.Users.CachedCalibration()))) return EntryCalibration.Go;
            CalibrationRecord got = null;
            bool unknown = false;
            bool ok = await Feedback.Run(async () => got = await Api.Users.GetCalibrationAsync(pid),
                                         onError: e => unknown = e.Failure != ApiFailure.NotLoggedIn, overlay: false);
            if (!ok) return unknown ? EntryCalibration.Go : (EntryCalibration?)null;
            if (place.Kind == PlaceKind.Known) hasForPlace = HasModel(got);
            else hasAny |= HasModel(got);
            if (place.Kind == PlaceKind.New) latestForAdopt = got;
            return PlaceCheck.DecideEntry(place.Kind, hasForPlace, hasAny);
        }

        static bool HasModel(CalibrationRecord r) => r?.Model != null && r.Model.Type != Newtonsoft.Json.Linq.JTokenType.Null;

        internal bool CalibrationSheetOpen => calibSheet?.Open == true;
        internal bool NewPlaceSheetOpen => newPlaceSheet?.Open == true;
        internal bool RecalibrateSheetOpen => recalibrateSheet?.Open == true;

        // 계기판과 계속 어긋남(계획 0116, 맵 입장 응답이 알려 줌): 다시 보정하기 → A-11(끝나면 바로 다시 입장, 새 보정은 배율 1),
        // 이대로 달리기 → keepTrim으로 다시 입장(서버가 권함을 지움). 바깥을 눌러 닫거나 보정을 그만두면 다음 입장에서 다시 물음
        void ShowRecalibrateSheet()
        {
            if (RecalibrateSheetOpen) return;
            recalibrateSheet = CourseParts.RecalibrateSheet(Root, () =>
            {
                recalibrateSheet.Close();
                if (Nav.Current != this) return;
                fromCalibration = true;
                Nav.Push(new CalibrationIntroScreen(onDone: AfterCalibration));
            }, () =>
            {
                recalibrateSheet.Close();
                PushMap(keepTrim: true);
            });
        }

        // "처음 보는 곳이에요": 여기서 보정하기 → A-11(끝나면 이 위치로 새 헬스장 저장 후 다시 입장), 전에 보정한 곳이에요 → 이 위치를 그 헬스장에 더하고 다시 입장
        void ShowNewPlaceSheet()
        {
            if (NewPlaceSheetOpen) return;
            newPlaceSheet = CourseParts.NewPlaceSheet(Root, () =>
            {
                newPlaceSheet.Close();
                if (Nav.Current != this) return;
                fromCalibration = true;
                Nav.Push(new CalibrationIntroScreen(onDone: AfterCalibration));
            }, () =>
            {
                newPlaceSheet.Close();
                AdoptHereThenEnter();
            });
        }

        // 아는 헬스장이 있으면 가장 가까운 곳에 이 위치를 더함. 없으면(업데이트 뒤 처음·다시 깖) 서버의 가장 최근 보정을 이 장소 것으로:
        // 그 보정에 장소 ID가 있으면 그 ID, 없으면 새 ID로 한 번 더 올림(실패하면 안내창 "다시 시도")
        async void AdoptHereThenEnter()
        {
            if (gating || Nav.Current != this || PlaceCheck.Current.Kind != PlaceKind.New) return;
            var places = GymPlaceStore.Load();
            string id = null;
            if (places.IsEmpty)
            {
                var rec = latestForAdopt;
                if (rec?.PlaceId != null) id = rec.PlaceId;
                else if (HasModel(rec))
                {
                    string newId = adoptId ??= GymPlaces.NewId();
                    gating = true;
                    bool ok;
                    try { ok = await Feedback.Run(() => CalibrationStore.CopyToPlaceAsync(rec, newId), AdoptHereThenEnter); }
                    finally { gating = false; }
                    if (!ok || Root.panel == null || PlaceCheck.Current.Kind != PlaceKind.New) return;
                    id = newId;
                }
            }
            PlaceCheck.AdoptHere(places, id, DateTime.UtcNow);
            GymPlaceStore.Save();
            adoptId = null;
            GoToMap(); // 이제 아는 헬스장(방금 얻은 위치를 다시 씀)
        }

        // C-03 시트: 보정 시작 → A-11 보정 안내(끝나면 바로 다시 입장), 닫기 → 이 화면에 머묾
        void ShowCalibrationSheet()
        {
            if (CalibrationSheetOpen) return;
            calibSheet = CourseParts.CalibrationSheet(Root, () =>
            {
                calibSheet.Close();
                if (Nav.Current != this) return;
                fromCalibration = true;
                Nav.Push(new CalibrationIntroScreen(onDone: AfterCalibration));
            });
        }

        protected internal override bool OnBack()
        {
            if (NewPlaceSheetOpen)
            {
                newPlaceSheet.Close();
                return true;
            }
            if (RecalibrateSheetOpen)
            {
                recalibrateSheet.Close();
                return true;
            }
            if (!CalibrationSheetOpen) return false;
            calibSheet.Close();
            return true;
        }

        // I-05에서 설정을 켜고 돌아왔을 때: I-05를 내리고 맵으로(망·보정 확인은 같은 길)
        void AfterMotionGranted()
        {
            PopQuietly();
            GoToMap();
        }

        // I-05·I-07을 내린다. 이 화면은 다시 불러오지 않음(방금 본 값 그대로, 로딩 덮개가 맵 로딩에 겹치지 않게)
        void PopQuietly()
        {
            skipReload = true;
            try { Nav.Pop(); }
            finally { skipReload = false; }
        }

        // I-07: 다시 시도로 망이 생기면 그 화면을 내리고 같은 길로 다시(보정 확인부터)
        void ShowOffline() => Nav.Push(new OfflineScreen(onRetry: () => { PopQuietly(); GoToMap(); }, onBack: PopQuietly));

        // GoToMap이 망을 봤지만 보정을 묻는 사이 끊겼을 수 있어 한 번 더
        void PushMap(bool keepTrim = false)
        {
            if (Nav.Current != this) return;
            if (!StateView.HasNetwork())
            {
                ShowOffline();
                return;
            }
            map = new MapScreen(course, ReturnFromMap, together, ghost, keepTrim);
            together = null; // 이번 맵이 가져감. 나중에 "맵 입장"을 직접 누르면 일반 입장
            Nav.Push(map);
        }

        // 맵 화면이 돌려보낼 때. 입장 실패면 맵을 내리고 곧 안내·목록으로 가므로 다시 불러오지 않는다
        // (불러오기 로딩·오류창이 안내를 덮지 않게). 달리기를 끝내고 나오면 다시 불러옴(인원이 바뀜)
        void ReturnFromMap(MapExit exit, ApiException error)
        {
            string finishedRunId = map?.FinishedRunId; // 인증 화면에 넘길 기록(지환 E-02)
            DateTime? deadline = map?.FinishedDeadline;
            RunningFriend friendBack = map?.Friend; // 보정 안내를 거쳐 다시 들어가면 같이 달리기를 이어 감
            RunStatsBody sensor = map?.Session?.FinishBody?.Sensor; // 인증 결과 표의 센서 값(서버 답에도 있음, 에디터 가짜 OCR용)
            string clientRunId = map?.Session?.ClientRunId;
            RunSession finishedSession = map?.Session;
            Task skip = map?.SkipTask;
            map = null;
            if (exit == MapExit.NeedsCalibration || exit == MapExit.SuggestRecalibration) together = friendBack;
            // 끝낸 기록을 서버에 못 올렸지만 이 폰에 남겼으면 간이 결과(정할 것 1 가). 저장도 못 했으면(Failed) 결과 없이 D-22 안내로 끝
            bool keptLocal = finishedRunId == null && clientRunId != null && PendingRunStore.Default.Has(clientRunId);
            bool toResult = exit == MapExit.Finished && (finishedRunId != null || keptLocal);
            // 결과·인증 화면을 바로 올리면 다시 불러오지 않음(아무도 안 봄, 결과를 닫으면 홈으로). 결과 없이 끝내고 나오면 인원이 바뀌어 다시 불러옴.
            // 인증 안내 때는 안내창이 로딩에 덮이지 않게
            skipReload = exit != MapExit.Finished || toResult;
            try { Nav.Pop(); }
            finally { skipReload = false; }
            if (Nav.Current != this) return;
            switch (exit)
            {
                case MapExit.OtherCourse:
                    Nav.Pop(); // 목록은 보일 때 다시 불러와 인원이 새로 보임
                    break;
                case MapExit.NeedsCalibration:
                    // 서버에 못 올린 보정이 이 폰에 있으면 그것부터 올리고 다시 입장(보정을 또 시키지 않음)
                    if (CalibrationStore.Pending != null)
                    {
                        UploadPendingThenEnter();
                        break;
                    }
                    // 보정 없음(409, 입장 전 확인이 연결 실패로 못 봤을 때) → C-03 시트 → A-11 보정 안내(계획 0023). 끝나면 바로 다시 입장
                    ShowCalibrationSheet();
                    break;
                case MapExit.SuggestRecalibration:
                    ShowRecalibrateSheet();
                    break;
                case MapExit.Finished:
                    // D-22 "촬영 없이 마무리" → E-14 결과(계획 0051). 서버에 못 올렸으면 이 폰의 값으로(정할 것 1 가)
                    if (finishedRunId != null) Nav.Push(new RunResultScreen(finishedRunId, skip));
                    else if (keptLocal && finishedSession?.FinishBody != null) Nav.Push(RunResultScreen.Offline(finishedSession));
                    break;
                case MapExit.VerifyConsole:
                    // D-22 "계기판 촬영하기" → E-02(계획 0038). 끝나면 이 화면을 다시 불러옴(인원이 바뀜)
                    if (finishedRunId != null)
                    {
                        string id = finishedRunId;
                        Nav.Push(new VerifyScreen(id, sensor, verified => AfterVerify(id, verified), deadline));
                        break;
                    }
                    // 기록을 서버에 아직 못 올림(이 폰에 남음, 나중에 올림) → 인증은 종료 직후에만이라 미인증으로 표시
                    if (clientRunId != null) PendingRunStore.Default.MarkSkipVerification(clientRunId);
                    Feedback.ShowError("지금은 인증할 수 없어요", "기록을 서버에 아직 올리지 못했어요. 연결되면 미인증 기록으로 올라가요.");
                    break;
            }
        }

        // 인증 화면이 끝남 → 인증 화면을 결과로 바꿈(계획 0051): 인증 완료면 E-11 반영 → E-12, 미인증 저장이면 E-14.
        // 이 화면(코스 상세)은 결과 아래에 남고, 결과를 닫으면 홈으로
        void AfterVerify(string runId, bool verified)
        {
            if (!(Nav.Current is VerifyScreen)) return;
            skipReload = true; // 이 화면은 결과 아래에 깔리기만 함
            try { Nav.Pop(); }
            finally { skipReload = false; }
            Nav.Push(verified ? (AppScreen)new RunRewardsScreen(runId) : new RunResultScreen(runId));
        }

        // 보정이 끝남. 서버 저장이 실패했으면(이 폰에 남음) 입장해도 또 409라, 한 번 더 올려 보고 들어간다
        void AfterCalibration()
        {
            if (CalibrationStore.Pending == null) Enter();
            else UploadPendingThenEnter();
        }

        // 실패하면 안내창의 "다시 시도"로 다시 올림. 보정 화면으로는 돌려보내지 않는다
        async void UploadPendingThenEnter()
        {
            bool ok = await Feedback.Run(CalibrationStore.UploadPendingAsync, UploadPendingThenEnter);
            if (ok && Root.panel != null) Enter();
        }

        // 없는 코스(404)는 화면 안에서 안내. true면 공통 안내창을 띄우지 않음
        bool OnLoadFailure(ApiException e)
        {
            if (e.Failure != ApiFailure.Server || e.Code != CourseText.CourseNotFound) return false;
            notFound = true;
            return true;
        }
    }
}
