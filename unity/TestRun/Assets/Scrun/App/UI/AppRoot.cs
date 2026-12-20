using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using UnityEngine.UIElements.Experimental;

namespace Scrun.App
{
    // 앱 씬(Scrun → Build App Scene)의 시작점. 화면 틀(AppShell.uxml)을 띄우고, 화면에 따라
    // 세로 고정·가로 전환, 노치·홈 바 영역(안전 영역) 띄우기, 뒤로 가기(에디터 Esc)를 맞춘다.
    // 다른 코드에서는 AppRoot.Nav로 화면을 바꾼다.
    [RequireComponent(typeof(UIDocument))]
    [DefaultExecutionOrder(-1000)] // Awake에서 UIDocument가 패널을 만들기 전에 패널 설정 복사본을 끼움
    public sealed class AppRoot : MonoBehaviour
    {
        // 세로 기준 크기(아이폰 14·15 = 390×844pt, Figma 프레임과 같은 크기라고 가정). 패널 설정 에셋도 이 값으로 만든다
        public static readonly Vector2Int PortraitReference = new Vector2Int(390, 844);

        public static Navigator Nav { get; private set; }

        static AppRoot current;   // 친구 탭 LIVE 숫자처럼 화면이 탭 바를 건드릴 때
        static int friendsLive;   // 마지막으로 알려 준 지금 달리는 친구 수(탭 바를 다시 만들 때도 유지)
        static float friendsLiveAt = float.NegativeInfinity; // 그 숫자를 받은 시각(realtimeSinceStartup)
        const float FriendsLiveStaleS = 30f; // 기록·마이 탭으로 옮길 때 이보다 오래된 숫자면 다시 받음
        bool friendsLiveLoading;
        IVisualElementScheduledItem livePing; // LIVE 둘레 퍼짐(숫자가 0이면 멈춤)
        ValueAnimation<float> wiggleAnim, scrollAnim; // 재선택 연타 때 앞 움직임을 멈추려고

        UIDocument doc;
        PanelSettings panel; // 실행 중에만 쓰는 복사본(원본 에셋을 바꾸지 않게)
        VisualElement safeArea;
        VisualElement appRoot;
        VisualElement tabBar;
        bool started;
        bool pendingInit;
        bool subscribed;
        bool landscape;
        bool orientationApplied;
        string rootClass; // 지금 app-root에 붙어 있는 화면 배경 클래스(AppScreen.RootClass)
        AppTab? lastTab;  // 탭 키 움직임: 지난번에 고른 탭(처음엔 null)
        // 안전 영역을 마지막으로 맞춘 조건(화면 크기·안전 영역·패널 크기·탭 바 보임 중 하나라도 바뀌면 다시)
        Rect lastSafe;
        Vector2Int lastScreen;
        Vector2 lastPanelSize;
        bool lastTabsShown;

        void Awake()
        {
            doc = GetComponent<UIDocument>();
            panel = Instantiate(doc.panelSettings);
            panel.name = doc.panelSettings.name + " (실행 중)";
            doc.panelSettings = panel;
        }

        // 화면 틀은 UIDocument가 UXML을 펼친 뒤(Start)에 잡는다. 껐다 켜면(OnEnable) UIDocument가 틀을 다시 만들므로 다시 잡는다
        void Start()
        {
            started = true;
            Init();
        }

        void OnEnable()
        {
            // 다시 켤 때는 UIDocument가 이 뒤에 틀을 다시 펼치므로 다음 프레임에 잡는다(이 스크립트가 먼저 불림)
            if (started) pendingInit = true;
        }

        void Init()
        {
            var root = doc.rootVisualElement;
            KoreanLineBreak.Install(root);
            safeArea = root.Q("safe-area");
            appRoot = root.Q("app-root");
            tabBar = root.Q("tab-bar");
            Nav = new Navigator(root.Q("screen-host"), tabBar, TabRoot) { Transitions = new ScreenTransitions() };
            Nav.Changed += OnScreenChanged;
            Nav.Reselected += OnTabReselected;
            current = this;
            lastTab = null;
            livePing = null; // 탭 바를 새로 펼쳤으면 옛 요소의 일정은 패널에서 떨어져 끝남
            ApplyFriendsLive();
            orientationApplied = false;
            rootClass = null;
            lastPanelSize = default;
            Feedback.Attach(root);
            Feedback.OnNotLoggedIn = GoToLogin;
            StateView.GoHome = () => Nav?.ShowTabRoot(AppTab.Home); // 공통 칸 I-09 "홈으로"

            try
            {
                Api.Session.Expired += OnSessionExpired;
                subscribed = true;
            }
            catch (Exception e)
            {
                // 기기 기능이 없는 빌드(PlatformNotSupportedException)·네이티브 초기화 실패: 빈 화면 대신 로그인 화면을 띄우고, 누르면 안내가 뜬다
                Debug.LogException(e);
            }
            // A-01 스플래시(계획 0030) 뒤에 넘어감. 로그인 상태는 스플래시가 끝날 때 읽음(그 사이 로그아웃·만료 대비)
            Nav.StartFlow(new SplashScreen(() => AfterSplash(Nav, ReadLoggedIn())));
        }

        // 저장된 로그인이 있는지(토큰이 실제로 살아 있는지는 첫 서버 호출 때 재발급으로 확인).
        // 기기 기능이 없는 빌드 등으로 읽지 못하면 로그인 화면(누르면 안내)
        static bool ReadLoggedIn()
        {
            try { return Api.Session.IsLoggedIn; }
            catch (Exception e) { Debug.LogException(e); return false; }
        }

        // 스플래시 다음: 로그인됨 → 권한 안내(모션을 아직 안 물어봤으면, 계획 0025)·주간 목표(가입 직후) 또는 홈,
        // 로그인 없음 → 로그인(A-05). 서비스 소개(A-02–A-04)는 Figma에서 지워 앱에서도 뺌(계획 0068 정할 것 2)
        internal static void AfterSplash(Navigator nav, bool loggedIn)
        {
            switch (Onboarding.AfterSplash(loggedIn))
            {
                case StartStep.Onboarding: Onboarding.Begin(nav); break;
                default: nav.StartFlow(new LoginScreen()); break;
            }
        }

        void OnDisable()
        {
            if (subscribed) Api.Session.Expired -= OnSessionExpired;
            subscribed = false;
            Feedback.OnNotLoggedIn = null;
            StateView.GoHome = null;
            Feedback.Detach();
            Nav?.Dispose(); // 화면마다 OnHide·OnDestroy(구독 해제)가 불리게
            Nav = null;
            if (current == this) current = null;
        }

        void OnSessionExpired() => GoToLogin("다시 로그인해 주세요.");

        // 로그인이 끝났을 때(재발급 거절·가입용 토큰 만료·마이 설정의 로그아웃, 계획 0049): 지금 화면을 모두 정리하고 로그인부터
        internal static void GoToLogin(string notice)
        {
            if (Nav == null) return;
            Feedback.HideError();
            try { Api.Session.Clear(); } catch (Exception e) { Debug.LogException(e); } // 만료된 가입용 토큰까지 정리. 실패해도 로그인 화면으로는 간다
            Onboarding.ForgetNewUser(); // 가입 직후 주간 목표는 그 사람 것. 다음에 로그인하는 사람이 이어받지 않게
            SetFriendsLive(0); // 앞 사람의 LIVE 숫자가 다음 사람 탭 바에 남지 않게
            friendsLiveAt = float.NegativeInfinity;
            if (!Nav.InTabs && Nav.Current is LoginScreen) return;
            Nav.StartFlow(new LoginScreen(notice));
        }

        void OnDestroy()
        {
            if (panel != null) Destroy(panel);
        }

        // 앱으로 돌아옴: access가 곧 만료면 미리 재발급(돌아와서 처음 누른 화면이 401 → 재발급 → 다시를 기다리지 않게, 계획 0074 D)
        async void OnApplicationPause(bool paused)
        {
            if (paused) return;
            try
            {
                if (Api.Session.IsLoggedIn) await Api.Client.RefreshIfExpiringSoonAsync();
            }
            catch (ApiException e)
            {
                Debug.Log("[미리 재발급] " + e.Message); // 다시 로그인 필요면 Session.Expired가 로그인 화면으로 보냄
            }
            catch (Exception e)
            {
                Debug.LogException(e); // 키체인 등. 앱 복귀를 막지 않음
            }
        }

        static AppScreen TabRoot(AppTab tab) => tab switch
        {
            AppTab.Home => new HomeScreen(),
            AppTab.Records => new RecordsScreen(), // F-01(계획 0053)
            AppTab.Friends => new FriendsScreen(), // G-01(계획 0044)
            _ => new MyScreen(), // H-01(계획 0049)
        };

        // 친구 탭 LIVE 숫자(프로토 tabbar.js refreshBadge): 지금 달리는 친구 수. 홈·친구 화면이 받을 때마다 알려 줌, 0이면 숨김
        public static void SetFriendsLive(int count)
        {
            friendsLive = Mathf.Max(0, count);
            friendsLiveAt = Time.realtimeSinceStartup;
            current?.ApplyFriendsLive();
        }

        void ApplyFriendsLive()
        {
            var badge = tabBar?.Q("tab-friends-live");
            if (badge == null) return;
            bool on = friendsLive > 0;
            badge.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            var count = badge.Q<Label>("tab-friends-live-count");
            if (count != null) count.text = friendsLive > 99 ? "99+" : friendsLive.ToString();
            if (!on) { livePing?.Pause(); return; }
            if (livePing == null) livePing = UiMotion.Ping(badge.Q("tab-friends-live-ring"));
            else livePing.Resume();
        }

        // 프로토는 화면이 바뀔 때마다 배지를 새로 셈. 앱은 홈·친구 화면이 받을 때만 알려 주므로, 기록·마이 탭으로 옮길 때
        // 숫자가 30초보다 오래됐으면 조용히 다시 받는다(실패하면 지난 숫자 그대로, 안내 없음)
        async void RefreshFriendsLiveIfStale()
        {
            if (friendsLiveLoading || Time.realtimeSinceStartup - friendsLiveAt < FriendsLiveStaleS) return;
            if (!Api.Session.IsLoggedIn) return;
            friendsLiveLoading = true;
            try
            {
                var got = await Api.Friends.RunningAsync();
                if (got != null && current == this && Nav != null && Nav.InTabs) SetFriendsLive(got.Count);
            }
            catch (ApiException) { }
            finally { friendsLiveLoading = false; }
        }

        VisualElement TabIcon(AppTab tab) =>
            tabBar?.Q<Button>("tab-" + tab.ToString().ToLowerInvariant())?.Q(className: "tab-icon");

        // 지금 탭의 첫 화면에서 다시 누르면 아이콘이 흔들리고 목록이 맨 위로(프로토 tabbar.js).
        // 가로 칩 목록이 먼저 있어도 세로 목록을 올림. 연타하면 앞 움직임을 멈추고 다시
        void OnTabReselected(AppTab tab)
        {
            wiggleAnim = UiMotion.Wiggle(TabIcon(tab), wiggleAnim);
            var scroll = Nav?.Current?.Root?.Query<ScrollView>().Where(v => v.mode != ScrollViewMode.Horizontal).First();
            scrollAnim = UiMotion.ScrollToTop(scroll, scrollAnim);
        }

        // 탭을 고르면 그 탭 아이콘이 통 튐(Notion 디자인 스펙 7.11, 프로토 tbPop). 유리 탭 바라 LED는 없음(12/3)
        void AnimateTab()
        {
            if (Nav == null || !Nav.InTabs || tabBar == null) return;
            var tab = Nav.CurrentTab;
            if (lastTab == tab) return;
            bool first = lastTab == null;
            lastTab = tab;
            if (first) return; // 앱을 막 열었을 때는 가만히
            UiMotion.Pop(TabIcon(tab));
            if (tab == AppTab.Records || tab == AppTab.Me) RefreshFriendsLiveIfStale(); // 홈·친구는 화면이 직접 받음
        }

        void OnScreenChanged(AppScreen screen)
        {
            AnimateTab();
            Feedback.HideError(); // 오류창은 그 화면 것 → 화면이 바뀌면 닫음(다시 시도가 사라진 화면을 부르지 않게)
            appRoot?.EnableInClassList("app-root--world", screen.ShowsWorld); // 맵: 앱 배경을 투명하게
            if (appRoot != null && screen.RootClass != rootClass) // 스플래시 그라데이션처럼 노치·홈 바까지 칠하는 배경
            {
                if (rootClass != null) appRoot.RemoveFromClassList(rootClass);
                rootClass = screen.RootClass;
                if (rootClass != null) appRoot.AddToClassList(rootClass);
            }
            if (orientationApplied && screen.Landscape == landscape) return;
            orientationApplied = true;
            landscape = screen.Landscape;
            AppOrientation.Apply(landscape);
            panel.referenceResolution = landscape
                ? new Vector2Int(PortraitReference.y, PortraitReference.x)
                : PortraitReference;
        }

        void Update()
        {
            if (pendingInit)
            {
                pendingInit = false;
                Init();
            }

            // 회전하면 화면 크기가 먼저 바뀌고 패널 크기 맞춤은 한 프레임 뒤에 따라온다 → 패널 크기도 같이 보고,
            // 셋 중 하나라도 바뀌면 다시 맞춘다
            if (safeArea?.panel != null)
            {
                var screen = new Vector2Int(Screen.width, Screen.height);
                var panelSize = safeArea.panel.visualTree.layout.size;
                bool tabsShown = tabBar != null && SafeArea.BarShown(tabBar);
                if (Screen.safeArea != lastSafe || screen != lastScreen || panelSize != lastPanelSize || tabsShown != lastTabsShown)
                {
                    if (SafeArea.Apply(safeArea, tabBar))
                    {
                        lastSafe = Screen.safeArea;
                        lastScreen = screen;
                        lastPanelSize = panelSize;
                        lastTabsShown = tabsShown;
                    }
                }
            }

            // 뒤로 가기: 에디터·안드로이드는 Esc/뒤로 키. 아이폰은 화면의 뒤로 버튼(각 화면이 Nav.Pop)
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame && !Feedback.IsBlocking && Nav != null) // 로딩·오류창 중엔 막음
            {
                if (Nav.Current == null || !Nav.Current.OnBack()) Nav.Pop(); // 화면이 직접 처리하면(확인 묻기 등) 닫지 않음
            }
        }
    }
}
