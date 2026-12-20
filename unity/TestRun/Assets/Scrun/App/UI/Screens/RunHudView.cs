using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Scrun.App
{
    // 달리는 중 기본 HUD(계획 0029): 거리·시간·목표 진행(BL-12 ②), 앞뒤 가장 가까운 러너 간격(④), 들어옴·나감 토스트(BL-21 ⑤),
    // 연결 상태. S6(계획 0041): 구간 알림(⑦ D-24·D-25), 끊김 배너·흐림(D-16). 맵 화면 안의 층이다(RunSetupView와 같은 방식). 섬 값은 RunLink에서 읽는다.
    public sealed class RunHudView : IDisposable
    {
        const long RefreshMs = 200;
        const double ToastSec = 3; // BL-12 ⑦과 같은 3초, 한 번에 하나

        readonly VisualElement root;
        readonly RunSession session;
        readonly IRunTogether together;
        readonly Label speed, speedApprox; // 셋째 칸 "약 9 km/h"(계획 0101)
        readonly ApproxSpeedTracker mySpeed = new ApproxSpeedTracker(); // 보이는 내 어림 속도(멈춤 null). 이름표 ▲▼ 기준
        readonly Label distance, time, goal, aheadName, aheadGap, behindName, behindGap, toast, net, devSpeed, devText, unsteady, ghostBanner;
        readonly VisualElement goalFill, gaps, ahead, behind, dev;
        readonly IVisualElementScheduledItem tick, frameTick;
        readonly LoopMinimap minimap;  // 왼쪽 아래 미니맵(계획 0114, BL-12 ③, 계획 0041 → 0099 내 주변 확대)
        readonly RunnerTagsView tagsView; // 이름표·러너 카드(BL-22)
        readonly List<MinimapRunner> mapRunners = new List<MinimapRunner>();
        readonly Queue<string> toasts = new Queue<string>();
        readonly bool showDev = HudMode.Dev; // 개발 상자(계획 0102: 설정의 시연용·개발용, 달리기를 시작할 때 정함)
        readonly RunMoments moments; // 구간 알림(D-24·D-25, 계획 0041)
        string moment;               // 다음에 띄울 구간 알림(들어옴·나감보다 먼저)
        readonly List<(string, float)> others = new List<(string, float)>();
        double toastUntil;

        public RunHudView(VisualElement host, RunSession session, IRunTogether together)
        {
            if (host == null) throw new ArgumentNullException(nameof(host));
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.together = together;

            var tree = Resources.Load<VisualTreeAsset>("UI/RunHud")
                       ?? throw new InvalidOperationException("UXML을 찾지 못함: Resources/UI/RunHud.uxml");
            var container = tree.Instantiate();
            container.pickingMode = PickingMode.Ignore;
            container.style.position = Position.Absolute;
            container.style.left = 0;
            container.style.top = 0;
            container.style.right = 0;
            container.style.bottom = 0;
            root = container;

            distance = Q<Label>("hud-distance");
            time = Q<Label>("hud-time");
            speed = Q<Label>("hud-speed");
            speedApprox = Q<Label>("hud-speed-approx");
            speedApprox.text = ApproxSpeed.Prefix;
            speedApprox.style.visibility = Visibility.Hidden; // 처음은 멈춤 "0 km/h"(UXML 값), 달리기 시작하면 RefreshSpeed가 보임
            goal = Q<Label>("hud-goal");
            goalFill = Q<VisualElement>("hud-goal-fill");
            gaps = Q<VisualElement>("hud-gaps");
            ahead = Q<VisualElement>("hud-ahead");
            behind = Q<VisualElement>("hud-behind");
            aheadName = Q<Label>("hud-ahead-name");
            aheadGap = Q<Label>("hud-ahead-gap");
            behindName = Q<Label>("hud-behind-name");
            behindGap = Q<Label>("hud-behind-gap");
            toast = Q<Label>("hud-toast");
            net = Q<Label>("hud-net");
            dev = Q<VisualElement>("hud-dev");
            devSpeed = Q<Label>("hud-dev-speed");
            devText = Q<Label>("hud-dev-text");
            unsteady = Q<Label>("hud-unsteady");
            unsteady.text = RunEndText.Unsteady;
            unsteady.SetVisible(false);
            ghostBanner = Q<Label>("hud-ghost");
            ghostBanner.SetVisible(false);

            goal.text = GoalText(session.Goal);
            moments = new RunMoments(session.Goal);
            minimap = new LoopMinimap();
            minimap.style.flexGrow = 1;
            Q<VisualElement>("hud-map").Add(minimap);
            tagsView = new RunnerTagsView(root, together);
            dev.SetVisible(showDev);
            if (HudMode.MarkButtonShown(showDev)) dev.Add(MarkButton(() => MarkTapped?.Invoke()));
            toast.SetVisible(false);
            net.SetVisible(false);

            if (together != null)
            {
                together.Joined += OnJoined;
                together.Left += OnLeft;
            }

            host.Add(root); // 다 만든 뒤에 붙인다
            tick = root.schedule.Execute(Refresh).Every(RefreshMs);
            frameTick = root.schedule.Execute(FrameTick).Every(0); // 이름표·미니맵은 매 프레임
            Refresh();
        }

        public void Dispose()
        {
            tick?.Pause();
            frameTick?.Pause();
            RunLink.MyRunM = null;
            if (together != null)
            {
                together.Joined -= OnJoined;
                together.Left -= OnLeft;
            }
            root.RemoveFromHierarchy();
        }

        // 끝 창(D-17·D-18·D-19·D-22·측정 끊김·발열)이 떠 있는 동안 HUD 전체(미니맵·카드·앞뒤 러너·이름표·개발 표시)를 숨긴다
        // (QA 0096 #1·#2·#7, 프로토 hud-off). 값 갱신은 계속해서 다시 보일 때 바로 맞는 값. 이름표 위치 계산(매 프레임)은 쉰다
        public bool Hidden { get; private set; }

        public void SetHidden(bool hidden)
        {
            if (hidden == Hidden) return;
            Hidden = hidden;
            root.SetVisible(!hidden);
            if (hidden) frameTick?.Pause();
            else frameTick?.Resume();
        }

        public static string GoalText(RunGoal g) => $"목표 {g.ValueText}{(g.Kind == GoalKind.Distance ? " " : "")}{g.UnitText}";

        // D-16(BL-26, 계획 0041): 끊긴 동안 위 가운데 배너, 다른 러너 정보는 흐리게. 내 달리기·기록은 그대로(폰에 쌓이고
        // 다시 붙으면 1분 묶음이 이어서 올라감, 0037). 오래 끊겨도 막지 않고 계속 다시 붙음(정할 것 1)
        public const string Reconnecting = "연결이 불안정해요 · 재연결 중…";

        // 다른 러너 위치를 믿을 수 없는 동안(끊겨서 마지막 값으로 내다보는 중) → 간격 카드·이름표를 흐리게
        public static bool OthersStale(RunTogetherStatus status) =>
            status == RunTogetherStatus.Reconnecting || status == RunTogetherStatus.Stopped;

        public static string NetText(RunTogetherStatus status, RunTogetherStop stop)
        {
            switch (status)
            {
                case RunTogetherStatus.Reconnecting: return Reconnecting; // D-16
                case RunTogetherStatus.Stopped:
                    switch (stop)
                    {
                        case RunTogetherStop.ReplacedElsewhere: return "다른 기기에서 같은 계정으로 들어와 연결을 끊었어요";
                        case RunTogetherStop.NeedsReentry: return "같이 뛰기 연결이 끝났어요. 맵에 다시 들어와 주세요";
                        case RunTogetherStop.ProtocolError: return "같이 뛰기 연결에 문제가 생겼어요";
                        default: return null;
                    }
                default: return null;
            }
        }

        // 이번 달리기의 고스트(계획 0050). 맵 화면이 시계열을 받으면 넣음(받기 전·고르지 않았으면 null)
        public GhostRun Ghost { get; set; }

        // 위 가운데 3초 알림(한 번에 하나). 에어팟 끊김 등(계획 0039)
        public void Notice(string text) => toasts.Enqueue(text);

        // 개발 빌드: "표시" 버튼(계획 0090 속도 기록, 옆 사람이 러닝머신 속도를 바꾼 순간)
        public event Action MarkTapped;

        // 개발 상자 오른쪽 아래 작은 버튼. 개발 빌드에만 붙여서 UXML·USS(출시 화면)엔 안 넣음. 상자 자체는 터치를 안 막음
        static Button MarkButton(Action tapped)
        {
            var b = new Button(tapped) { text = "표시", name = "hud-dev-mark" };
            var s = b.style;
            s.position = Position.Absolute;
            s.right = 6;
            s.bottom = 6;
            s.width = 56;
            s.height = 36;
            s.fontSize = 15;
            s.color = Color.white;
            s.backgroundColor = new Color(0.85f, 0.25f, 0.2f, 0.9f);
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 8;
            s.marginLeft = s.marginRight = s.marginTop = s.marginBottom = 0;
            return b;
        }

        // I-03 측정값 이상 띠(계획 0039)
        public void SetUnsteady(bool on) => unsteady.SetVisible(on);

        // 봇은 사람이 들고 날 때 빈자리를 채우며 따라 들고 나므로(계획 0040) 알리지 않음
        void OnJoined(RemoteRunner r)
        {
            if (!r.IsBot) toasts.Enqueue($"{r.Nickname}님이 들어왔어요");
        }

        void OnLeft(RemoteRunner r)
        {
            if (!r.IsBot) toasts.Enqueue($"{r.Nickname}님이 나갔어요");
        }

        void Refresh()
        {
            float me = RunLink.PlayerDistanceM;
            distance.text = RunSession.DistanceText(session.DistanceM(me));
            time.text = RunSession.TimeText(session.ElapsedSec);
            goalFill.style.width = Length.Percent(session.Progress(me) * 100f);
            RefreshSpeed();

            RunLink.MyRunM = session.Started ? session.DistanceM(me) : (float?)null; // 다른 사람의 러너 카드 "누적 거리"
            RefreshGhost(me);
            RefreshGaps(me);
            if (session.Phase == RunPhase.Running)
                moment = moments.Check(session.DistanceM(me), session.ElapsedSec, NearestPerson()) ?? moment;
            RefreshToast();

            string netText = together == null ? null : NetText(together.Status, together.StopReason);
            net.SetVisible(netText != null);
            if (netText != null) net.text = netText;
            bool stale = together != null && OthersStale(together.Status);
            gaps.EnableInClassList("hud-dimmed", stale);

            if (showDev)
            {
                double? rtt = together?.RoundTripMs;
                // 11/27 민재: 아래 작은 글씨라 달리며 안 보임 → 위(미니맵 옆) 상자, 속도는 크게
                devSpeed.text = $"{RunLink.PlayerSpeedKmh:0.0} km/h";
                devText.text = (MethodsDev() +
                                $"\n왕복 {(rtt.HasValue ? rtt.Value.ToString("0") + "ms" : "-")} · {together?.Status.ToString() ?? "혼자"}")
                               .TrimStart('\n', ' ', '·'); // 속도 줄이 따로라 앞의 줄바꿈·구분점은 뺌
            }
        }

        // 셋째 칸 내 속도(계획 0101): 아바타 속도(= 서버·남의 화면과 같은 값)를 1 km/h 어림으로, 1초에 한 번. 멈추면 "0 km/h"("약" 숨김).
        // 달림 여부는 남의 화면이 받는 running과 같은 RunLink.Moving(일시정지하면 남의 이름표 "멈춤"과 같은 순간에 0)
        void RefreshSpeed()
        {
            if (!mySpeed.Update(RunLink.PlayerSpeedKmh, RunLink.Moving, Time.unscaledTime)) return;
            var (showPrefix, number) = SpeedParts(mySpeed.Kmh);
            speed.text = number;
            // display가 아니라 visibility: 멈췄다 달릴 때 카드 폭이 바뀌어 거리·시간 칸이 좌우로 밀리지 않게
            speedApprox.style.visibility = showPrefix ? Visibility.Visible : Visibility.Hidden;
        }

        // (앞에 "약"을 보일지, 숫자). 멈춤은 어림이 아니라 0
        public static (bool showPrefix, string number) SpeedParts(int? kmh) => kmh is int k ? (true, k.ToString()) : (false, "0");

        // 개발 표시: 세 방식 값과 에어팟 공중 시간(계획 0060). 아이폰 센서가 덧붙인 칸을 줄 때만
        internal static string MethodsDev()
        {
            var diag = Native.Speed as ISpeedSensorDiagnostics;
            return MethodsDev(diag?.Methods ?? default) + AirDev(diag?.AirPodsSamplesPerSec, Native.Speed?.Current.UsingAirPods ?? false);
        }

        // 11/27 민재 "세 값이 똑같다": 준비 화면 "연결됨"은 에어팟 20개/초 이상인데 계산은 약 32개/초(45의 70%) 이상이어야 에어팟을 씀.
        // 그 사이면 연결됨으로 보여도 계산엔 안 쓰임 → 몇 개/초인지와 계산이 지금 에어팟을 쓰는지 같이 보임
        internal static string AirDev(int? perSec, bool used) =>
            perSec == null ? "" : $" · {perSec}개/초 · 계산에 {(used ? "씀" : "안 씀")}";

        internal static string MethodsDev(SpeedMethodReading m)
        {
            if (!m.Has) return "";
            // 둘째 자리까지: 보정한 날엔 세 값이 0.1 안으로 붙어 같은 숫자로 보임(11/27)
            static string K(float v) => float.IsNaN(v) ? "-" : v.ToString("0.00");
            return $"\n기본 {K(m.BaseKmh)} · 섞기 {K(m.BlendKmh)} · 고치기 {K(m.FixKmh)}  (쓰는 중: {SpeedMethodPrefs.Name(m.InUse)})" +
                   "\n에어팟 공중 " + (float.IsNaN(m.FlightMs) ? "-" : m.FlightMs.ToString("0") + "ms");
        }

        // D-13 배너: 같은 출발선·같은 시계라 거리 차이 = 내 이번 거리 − 고스트 거리
        void RefreshGhost(float me)
        {
            var g = Ghost;
            bool on = g != null && session.Started;
            ghostBanner.SetVisible(on);
            if (!on) return;
            double t = session.ElapsedSec;
            ghostBanner.text = GhostText.Banner(session.DistanceM(me), g.Track.DistanceAt(t), g.Track.FinishedAt(t));
        }

        void RefreshGaps(float me)
        {
            float lap = RunLink.LapLengthM;
            others.Clear();
            if (together != null && lap > 0f)
            {
                double now = RealtimeClock.Now();
                foreach (var r in together.Runners) others.Add((r.DisplayName, r.PositionAt(now)));
            }
            var (a, b) = LoopMath.Nearest(RunLink.PlayerLapPositionM, others, lap);
            if (Ghost != null && session.Started) // 앞뒤 간격 줄에 "어제의 나"(D-13). 바퀴로 접지 않은 차이(배너와 같은 값)
                (a, b) = LoopMath.WithExact((a, b), GhostText.Name, Ghost.Track.DistanceAt(session.ElapsedSec) - session.DistanceM(me));
            gaps.SetVisible(a != null || b != null);
            ahead.SetVisible(a != null);
            behind.SetVisible(b != null);
            if (a != null)
            {
                aheadName.text = a.Value.Name;
                aheadGap.text = LoopMath.GapText(a.Value.GapM, ahead: true);
            }
            if (b != null)
            {
                behindName.text = b.Value.Name;
                behindGap.text = LoopMath.GapText(b.Value.GapM, ahead: false);
            }
        }

        void FrameTick()
        {
            bool stale = together != null && OthersStale(together.Status);
            tagsView.Tick(stale, mySpeed.Kmh);
            RefreshMinimap(stale);
        }

        // 매 프레임(계획 0099): 진행 방향이 위인 지도가 돌 때 0.2초씩 끊겨 보이지 않게. 다른 사람 위치는 이미 매 순간 내다본 값
        void RefreshMinimap(bool stale)
        {
            float lap = RunLink.LapLengthM;
            mapRunners.Clear();
            if (together != null && lap > 0f)
            {
                double now = RealtimeClock.Now();
                var list = together.Runners;
                for (int i = 0; i < list.Count; i++) mapRunners.Add(MapRunner(list[i], list[i].PositionAt(now))); // 매 프레임이라 foreach(열거자 박싱) 대신
            }
            minimap.Set(RunLink.RouteShape, lap, RunLink.PlayerLapPositionM, mapRunners);
            minimap.EnableInClassList("hud-dimmed", stale);
        }

        // 미니맵 이름표 이름: 봇은 "BOT"(이름표 "BOT · 페이스 6:40"은 지도 칸에 길어서), 친구는 FriendDirectory(계획 0044)
        internal static MinimapRunner MapRunner(RemoteRunner r, float lapM) =>
            new MinimapRunner(r.IsBot ? "BOT" : r.Nickname, lapM,
                r.IsBot ? MinimapKind.Bot : FriendDirectory.Contains(r.UserId) ? MinimapKind.Friend : MinimapKind.Person);

        // 가장 가까운 사람(봇 빼고, 끊긴 동안은 위치를 못 믿어 없음): 이름, 간격(앞 +, 뒤 −)
        (string, float)? NearestPerson()
        {
            float lap = RunLink.LapLengthM;
            if (together == null || lap <= 0f || OthersStale(together.Status)) return null;
            double now = RealtimeClock.Now();
            float me = RunLink.PlayerLapPositionM;
            (string, float)? best = null;
            foreach (var r in together.Runners)
            {
                if (r.IsBot) continue;
                float gap = LoopMath.Delta(me, r.PositionAt(now), lap);
                if (best == null || System.Math.Abs(gap) < System.Math.Abs(best.Value.Item2)) best = (r.Nickname, gap);
            }
            return best;
        }

        void RefreshToast()
        {
            double now = RealtimeClock.Now();
            if (now < toastUntil || Hidden) return; // 끝 창으로 숨긴 동안 온 알림은 쌓아 뒀다가 다시 보일 때 띄움(안 보이는 동안 3초씩 흘려보내지 않게)
            if (moment == null && toasts.Count == 0)
            {
                toast.SetVisible(false);
                return;
            }
            if (moment != null)
            {
                toast.text = moment;
                moment = null;
            }
            else toast.text = toasts.Dequeue();
            toast.SetVisible(true);
            toastUntil = now + ToastSec;
        }

        T Q<T>(string name) where T : VisualElement =>
            root.Q<T>(name) ?? throw new InvalidOperationException($"RunHud.uxml에 '{name}'({typeof(T).Name})이 없음");
    }
}
