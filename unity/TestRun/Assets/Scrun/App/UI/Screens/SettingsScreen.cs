using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Scrun.App
{
    // H-10 설정(계획 0049, Figma 610:2647). 알림·공개·연결·데이터 줄 + 아래 로그아웃·계정 삭제.
    // 되는 것: 친구에게 러닝 기록 보이기(feedShareDefault, PATCH /users/me/settings), 이어폰 지금 상태, 약관 문서 열기, 로그아웃.
    // 주간 목표 리마인더(BL-46, 계획 0079)는 이 기기 스위치(WeeklyReminder). 켤 때 알림 권한이 없으면 묻고, 거부했으면 iOS 설정으로.
    // 아직 없는 것(정할 것 1 나): "친구가 달릴 때"(서버 푸시)·공동 맵 인증 마크 보이기(API 없음)는 잠긴 스위치 + "준비 중". 계정 삭제는 계획 0058(확인 시트 → DELETE /users/me).
    // 개발 빌드면 맨 아래 "네이티브 점검"(예전 마이 자리에서 옮김)
    // 데이터 묶음 끝 "앱 버전", 그 아래 "개발자" 묶음(달리기 화면 시연용·개발용, 계획 0102. 출시 빌드는 버전 줄 7번 뒤에 보임)
    public sealed class SettingsScreen : AppScreen
    {
        VisualElement content, feedSwitch, reminderSwitch, devSection, hudSwitch, batteryTestSwitch;
        readonly TapUnlock versionTaps = new TapUnlock();
        internal const string HudDevTitle = "개발용 달리기 화면";
        internal const string HudDevSub = "달릴 때 위에 정확한 속도·연결 상태를 보여요";
        internal static readonly string BatteryTestTitle = $"걸음 없이 {BatteryTestRun.Kmh:0} km/h (배터리 측정)";
        internal const string BatteryTestSub = "폰을 책상에 두고 아바타가 루프를 돌아요. 기록은 안 올리고, 앱을 다시 켜면 꺼져요";
        Label headphones;
        UserSettings settings;
        List<Agreement> agreements;
        FriendParts.Sheet sheet;
        bool loading, saving, loggingOut, deleting, askingReminder;

        protected override string Uxml => "UI/Settings";
        public override bool HidesTabBar => true;

        protected override void OnCreate()
        {
            Q<Button>("back").clicked += () => { if (Nav.Current == this) Nav.Pop(); };
            content = Q<VisualElement>("content");

            var alerts = MyParts.Group(content, "알림");
            alerts.Add(MyParts.SwitchRow("친구가 달릴 때", "친구가 달리기 시작하면 알려줘요", false, null, locked: true, onLocked: Soon));
            var reminder = MyParts.SwitchRow("주간 목표 리마인더", "목표까지 남은 횟수를 알려줘요", WeeklyReminder.ShownOn, SetReminder);
            reminder.name = "weekly-reminder";
            reminderSwitch = reminder.Q<VisualElement>("switch");
            alerts.Add(reminder);
            MyParts.MarkLast(alerts);

            var open = MyParts.Group(content, "공개 설정");
            var feed = MyParts.SwitchRow("친구에게 러닝 기록 보이기", "새로 달린 기록을 친구 프로필에 보여줘요", false, SetFeedShare);
            feed.name = "feed-share";
            feedSwitch = feed.Q<VisualElement>("switch");
            feedSwitch.AddToClassList("my-switch--locked"); // 서버 값을 받기 전엔 흐리게(켜짐·꺼짐을 지어내지 않음)
            open.Add(feed);
            open.Add(MyParts.SwitchRow("공동 맵에서 인증 마크 보이기", null, false, null, locked: true, onLocked: Soon));
            MyParts.MarkLast(open);

            var link = MyParts.Group(content, "연결");
            var ear = MyParts.Row("이어폰", MyText.Headphones(HeadphoneStatus.NotConnected, null), null, null, chevron: false);
            headphones = ear.Q<Label>(className: "my-row-sub");
            link.Add(ear);
            link.Add(MyParts.Row("카카오 계정", null, "연결됨", null, chevron: false));
            MyParts.MarkLast(link);

            var data = MyParts.Group(content, "데이터");
            // 확정 11/06(BL-40 ①): OCR 직후 폐기. 개발 빌드 아이폰은 보낸 사진을 이 폰 앱 폴더에 남김(계획 0085) → 그대로 보여 줌
            data.Add(MyParts.Row("계기판 사진", null, VerifyPhotoLog.Enabled ? "개발 빌드: 폰에 남김" : "인증 직후 삭제", null, chevron: false));
            data.Add(MyParts.Row("약관·개인정보처리방침", null, null, OpenTerms));
            // 앱 버전(출시 앱 기본 정보). 출시 빌드에서 7번 누르면 아래 개발자 묶음이 나타남(계획 0102)
            var version = MyParts.Row("앱 버전", null, Application.version, TapVersion, chevron: false);
            version.name = "app-version";
            data.Add(version);
            MyParts.MarkLast(data);

            // 개발자(계획 0102): 달리기 화면 시연용·개발용. 개발 빌드는 늘, 출시 빌드는 버전 7번 뒤에 보임
            devSection = new VisualElement { name = "dev-section" };
            content.Add(devSection);
            var devGroup = MyParts.Group(devSection, "개발자");
            var hud = MyParts.SwitchRow(HudDevTitle, HudDevSub, HudMode.Dev, SetHudDev);
            hud.name = "hud-dev";
            hudSwitch = hud.Q<VisualElement>("switch");
            devGroup.Add(hud);
            // 배터리 측정(계획 0111): 개발 빌드만(출시 빌드는 버전 7번 뒤에도 안 보임)
            if (BatteryTestRun.Available)
            {
                var battery = MyParts.SwitchRow(BatteryTestTitle, BatteryTestSub, BatteryTestRun.On, SetBatteryTest);
                battery.name = "battery-test";
                batteryTestSwitch = battery.Q<VisualElement>("switch");
                devGroup.Add(battery);
            }
            MyParts.MarkLast(devGroup);
            devSection.SetVisible(HudMode.GroupShown);

            var foot = new VisualElement();
            foot.AddToClassList("my-foot");
            var logout = new Button(AskLogout) { text = "로그아웃", name = "logout" };
            logout.AddToClassList("my-foot-btn");
            var delete = new Button(AskDelete) { text = "계정 삭제", name = "delete-account" };
            delete.AddToClassList("my-foot-btn");
            foot.Add(logout);
            foot.Add(UiExtensions.Text("·", "my-foot-dot")); // 미리보기 settings: 로그아웃 · 계정 삭제
            foot.Add(delete);
            content.Add(foot);

            if (Debug.isDebugBuild)
            {
                var dev = new Button(() => { if (Nav.Current == this) Nav.Push(new NativeCheckScreen()); }) { text = "네이티브 점검 (개발 빌드)" };
                dev.AddToClassList("link-button");
                content.Add(dev);
                // 아이폰 확인용(계획 0079): 리마인더 예약 자리 하나를 1분 뒤로. 앱을 내리고 기다리면 알림이 와야 함
                var remind = new Button(() => WeeklyReminder.TestInOneMinute()) { text = "리마인더 1분 뒤 시험 (개발 빌드)" };
                remind.AddToClassList("link-button");
                content.Add(remind);
            }
        }

        internal void SetHudDev(bool on)
        {
            HudMode.SetDev(on);
            MyParts.SetSwitch(hudSwitch, on);
        }

        internal void SetBatteryTest(bool on)
        {
            BatteryTestRun.Set(on);
            MyParts.SetSwitch(batteryTestSwitch, BatteryTestRun.On);
        }

        // 출시 빌드: 7번째 누름에서 개발자 묶음을 보이고 기억(개발 빌드는 이미 보여서 세지 않음)
        internal void TapVersion()
        {
            if (HudMode.GroupShown) return;
            if (!versionTaps.Tap(Time.unscaledTime)) return;
            HudMode.UnlockGroup();
            devSection.SetVisible(true);
        }

        // 이어폰 상태는 구독하는 동안에만 정확(IHeadphones 주석) → 보이는 동안만 구독
        protected internal override void OnShow()
        {
            try
            {
                Native.Headphones.Changed += OnHeadphones;
                OnHeadphones(Native.Headphones.Status);
                // iOS 설정에서 알림을 허용·거부하고 돌아오면 리마인더 스위치를 다시 그림(계획 0079 리뷰)
                Native.Permissions.Changed += OnPermission;
                MyParts.SetSwitch(reminderSwitch, WeeklyReminder.ShownOn);
            }
            catch (System.Exception e) { Debug.LogWarning("[설정] 이어폰·알림 상태를 못 읽음: " + e.Message); }
            Load();
        }

        protected internal override void OnHide()
        {
            try
            {
                Native.Headphones.Changed -= OnHeadphones;
                Native.Permissions.Changed -= OnPermission;
            }
            catch (System.Exception e) { Debug.LogWarning("[설정] 이어폰·알림 구독을 못 뺌: " + e.Message); }
        }

        protected internal override bool OnBack()
        {
            if (sheet?.Open != true) return false;
            sheet.Close();
            return true;
        }

        void OnHeadphones(HeadphoneStatus s)
        {
            if (Root.panel == null) return;
            string device = null;
            try { device = Native.Headphones.DeviceName; } catch (System.Exception) { }
            headphones.text = MyText.Headphones(s, device);
        }

        async void Load()
        {
            if (loading) return;
            loading = true;
            UserSettings got = null;
            bool ok = await Feedback.Run(async () => got = await Api.Users.SettingsAsync(), Load);
            loading = false;
            if (!ok || Root.panel == null) return;
            settings = got;
            feedSwitch.RemoveFromClassList("my-switch--locked");
            MyParts.SetSwitch(feedSwitch, settings.FeedShareDefault);
        }

        async void SetFeedShare(bool on)
        {
            if (saving) return;
            if (settings == null) { Load(); return; } // 아직 못 받음(실패해 닫음 등) → 다시 받기(로딩·오류 안내가 뜸)
            saving = true;
            MyParts.SetSwitch(feedSwitch, on); // 바로 바꿔 보이고, 실패하면 되돌림
            UserSettings got = null;
            bool ok = await Feedback.Run(async () => got = await Api.Users.UpdateSettingsAsync(on));
            saving = false;
            if (Root.panel == null) return;
            if (ok) settings = got;
            MyParts.SetSwitch(feedSwitch, settings.FeedShareDefault);
        }

        void OnPermission(PermissionKind kind, PermissionStatus _)
        {
            if (kind == PermissionKind.Notifications && Root.panel != null) MyParts.SetSwitch(reminderSwitch, WeeklyReminder.ShownOn);
        }

        async void SetReminder(bool on)
        {
            if (askingReminder) return;
            if (on)
            {
                var status = Native.Permissions.GetStatus(PermissionKind.Notifications);
                if (status == PermissionStatus.NotDetermined)
                {
                    askingReminder = true;
                    status = await Native.Permissions.RequestAsync(PermissionKind.Notifications);
                    askingReminder = false;
                    if (Root.panel == null) return;
                }
                if (status != PermissionStatus.Granted)
                {
                    // 거부·제한: 앱에서 다시 물을 수 없음 → iOS 설정의 이 앱 화면. 돌아와서 다시 켜면 됨
                    if (status == PermissionStatus.Denied) Native.Permissions.OpenSettings();
                    MyParts.SetSwitch(reminderSwitch, false);
                    return;
                }
            }
            WeeklyReminder.SetEnabled(on);
            MyParts.SetSwitch(reminderSwitch, WeeklyReminder.ShownOn);
        }

        async void OpenTerms()
        {
            if (agreements == null)
            {
                List<Agreement> got = null;
                if (!await Feedback.Run(async () => got = await Api.Auth.AgreementsAsync(), OpenTerms) || Root.panel == null) return;
                agreements = got;
            }
            if (sheet?.Open == true || Nav.Current != this) return;
            sheet = new FriendParts.Sheet(Root);
            sheet.Body.Add(UiExtensions.Text("약관·개인정보처리방침", "fr-sheet-title"));
            foreach (var a in agreements)
            {
                if (string.IsNullOrEmpty(a.Url)) continue;
                string url = a.Url;
                sheet.Button(a.Title, "btn-ghost", () => Application.OpenURL(url), "terms-" + a.AgreementId);
            }
            sheet.Button("닫기", "btn-ghost", sheet.Close, "terms-close");
        }

        void AskLogout()
        {
            if (sheet?.Open == true || Nav.Current != this) return;
            sheet = new FriendParts.Sheet(Root);
            sheet.Body.Add(UiExtensions.Text("로그아웃할까요?", "fr-sheet-title"));
            sheet.Info("이 기기에서만 로그아웃돼요. 기록은 그대로 남아요.");
            sheet.Button("로그아웃", "btn-danger", Logout, "logout-confirm");
            sheet.Button("취소", "btn-ghost", sheet.Close, "logout-cancel");
        }

        // 서버에 못 알려도 이 기기 토큰은 지움(AuthApi.LogoutAsync). 무슨 일이 있어도 로그인 화면으로(정리는 AppRoot.GoToLogin 한 곳)
        async void Logout()
        {
            if (loggingOut) return;
            loggingOut = true;
            sheet?.Close();
            Feedback.ShowLoading(true);
            try { await Api.Auth.LogoutAsync(); }
            catch (System.Exception e) { Debug.LogException(e); }
            finally { Feedback.ShowLoading(false); }
            AppRoot.GoToLogin(null);
        }

        // 계정 삭제(계획 0058, BL-48): 확인 시트 한 번(정할 것 3 가). 지우는 중엔 시트를 잠금
        internal void AskDelete()
        {
            if (sheet?.Open == true || deleting || (Nav != null && Nav.Current != this)) return;
            sheet = new FriendParts.Sheet(Root);
            sheet.Body.Add(UiExtensions.Text(MyText.DeleteTitle, "fr-sheet-title"));
            sheet.Info(MyText.DeleteBody);
            sheet.Info(MyText.DeleteKakao);
            sheet.Button(MyText.DeleteConfirm, "btn-danger", DeleteAccount, "delete-confirm");
            sheet.Button("취소", "btn-ghost", sheet.Close, "delete-cancel");
        }

        // 서버가 카카오 연결을 끊고 모두 지운 뒤에만 이 기기를 정리하고 로그인 화면으로. 실패(카카오 503·연결)는 안내창의 다시 시도
        async void DeleteAccount()
        {
            if (deleting) return;
            deleting = true;
            var mine = sheet;
            if (mine != null) mine.Locked = true;
            string uid = RunRecordUploader.TokenSubject(Api.Session.AccessToken);
            bool gone = false;
            bool ok;
            // 지운 뒤 응답만 못 받고 "다시 시도"하면 그 계정 토큰은 401(재발급도 거절) → 이미 지워진 것으로 보고 마무리(리뷰).
            // 몇 초 전에 살아 있던 로그인이 이 요청에서만 거절되는 다른 경우는 없음
            try
            {
                ok = await Feedback.Run(() => Api.Users.DeleteMeAsync(), DeleteAccount, e =>
                {
                    gone = e.Failure == ApiFailure.NotLoggedIn;
                    return gone;
                });
            }
            finally
            {
                deleting = false;
                if (mine != null) mine.Locked = false;
            }
            if (!ok && !gone) return;
            mine?.Close();
            AccountCleanup.Forget(uid);
            AppRoot.GoToLogin(MyText.Deleted);
        }

        void Soon()
        {
            if (sheet?.Open == true) return;
            sheet = MyParts.Soon(this);
        }
    }
}
