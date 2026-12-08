using System;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.UIElements.Experimental;

namespace Scrun.App
{
    // 러닝 설정 뒤 달리기 시작까지(계획 0035, BL-10·11): D-07 센서 확인 → D-08 달림 인식 대기 → D-09 3·2·1 → GO, 폰 센서 실패면 I-01.
    // 모양·움직임은 프로토 12/03판(계획 0091 PR 2): D-08 고리 둘이 퍼지며 사라짐, D-09 숫자가 커졌다 줄며 바뀌고 출발할 때 GO.
    // RunSetupView처럼 MapScreen 안의 층이다. 단계 판단은 RunReadyFlow(테스트), 여기는 입력 모으기·그리기·버튼만.
    // 흐림은 MapScreen이 Blur(true/false)를 받아 MapBackdrop으로 한다: D-07·D-08·I-01은 흐림, D-09는 맵이 보임.
    // 센서는 D-07에 들어올 때 켠다(섬 쪽 NativeSpeedSource가 이미 켰으면 빌려 씀). 여기서 켠 것만 취소·맵 나가기 때 끈다.
    public sealed class RunReadyView : IDisposable
    {
        public event Action Started;      // 3·2·1이 끝남 → MapScreen.StartRunning()
        public event Action Cancelled;    // 뒤로·X → 마지막 안내(D-06·D-05, 계획 0091)
        public event Action NeedsCalibration; // 쓸 수 있는 보정이 없음 → 맵을 나가 보정 안내
        public event Action<bool> Blur;   // 흐린 배경을 켜고 끔

        readonly VisualElement root;
        readonly VisualElement checkStep, waitStep, countStep, failStep;
        readonly Row phoneRow, earphoneRow, calibrationRow, networkRow;
        readonly Label goalChip, countNumber, checkTitle, ghostChip;
        readonly VisualElement waitArt;
        readonly IVisualElementScheduledItem ringOuter, ringInner;
        ValueAnimation<float> countBeat;
        int countShown;  // 마지막으로 움직인 숫자(같은 숫자에 다시 움직이지 않게)
        int goToken;     // GO를 보여 주는 중에 다시 시작하면 늦게 오는 숨기기를 버림
        const int GoMs = 900;
        readonly Button ready;
        readonly Func<IRunTogether> together;
        readonly Func<CalibrationState> calibration;
        readonly Action retryCalibration;
        readonly Func<double> clock;
        readonly RunReadyFlow flow = new RunReadyFlow();
        // 걷는 중 판단: 섬 아바타(NativeSpeedSource)와 같은 규칙(AvatarSpeed, 계획 0034)으로 같은 센서 값을 따로 셈.
        // 카운트다운이 도는데 아바타는 서 있는(또는 그 반대) 일이 없게(PR #49 리뷰 3번)
        readonly AvatarSpeed walking = new AvatarSpeed();

        IVisualElementScheduledItem ticking;
        ReadyStep? shown;      // 마지막으로 그린 단계(처음엔 없음)
        bool sensorStartedHere, sensorBroken;
        ReadyInputs last;

        // together: 지금 실시간 방(없으면 null). calibration: 보정값 상태, retryCalibration: 보정 다시 불러오기(MapScreen)
        public RunReadyView(VisualElement host, string courseName, Func<IRunTogether> together,
                            Func<CalibrationState> calibration, Action retryCalibration, Func<double> clock = null)
        {
            if (host == null) throw new ArgumentNullException(nameof(host));
            this.together = together ?? (() => null);
            this.calibration = calibration ?? throw new ArgumentNullException(nameof(calibration));
            this.retryCalibration = retryCalibration;
            this.clock = clock ?? RealtimeClock.Now;

            var tree = Resources.Load<VisualTreeAsset>("UI/RunReady")
                       ?? throw new InvalidOperationException("UXML을 찾지 못함: Resources/UI/RunReady.uxml");
            var container = tree.Instantiate();
            container.AddToClassList("run-ready");
            container.pickingMode = PickingMode.Ignore;
            root = container; // host에는 다 만든 뒤 붙인다(RunSetupView와 같음)

            checkStep = Q<VisualElement>("check-step");
            waitStep = Q<VisualElement>("wait-step");
            countStep = Q<VisualElement>("count-step");
            failStep = Q<VisualElement>("fail-step");
            SafeArea.Bleed(Q<VisualElement>("count-dim"));
            SafeArea.Bleed(Q<VisualElement>("fail-dim"));
            phoneRow = new Row(Q<VisualElement>("row-phone"));
            earphoneRow = new Row(Q<VisualElement>("row-earphone"));
            calibrationRow = new Row(Q<VisualElement>("row-calibration"));
            networkRow = new Row(Q<VisualElement>("row-network"));
            goalChip = Q<Label>("goal-chip");
            countNumber = Q<Label>("count-number");
            ready = Q<Button>("ready");
            checkTitle = Q<Label>("check-title");
            ghostChip = Q<Label>("ghost-chip");
            waitArt = Q<VisualElement>("wait-art");
            ringOuter = UiMotion.Ring(Q<VisualElement>("ring-outer"));
            ringInner = UiMotion.Ring(Q<VisualElement>("ring-inner"), 0.6f);
            SetRings(false);

            Q<Label>("course-chip").text = courseName ?? "";
            Q<Label>("count-chip-text").text = RunReadyText.CountdownChip;
            ready.clicked += () =>
            {
                if (flow.Skip(last)) Render();
            };
            calibrationRow.Chip.clicked += () =>
            {
                if (RunReadyFlow.CanRetryCalibration(calibration())) retryCalibration?.Invoke();
            };
            // 나가는 길: D-07·I-01 뒤로, D-08 X → 마지막 안내(아이폰엔 뒤로 키가 없음, 리뷰). D-09는 3초라 버튼 없음(뒤로 가기는 됨).
            // D-08 X를 D-07로 보내지 않음: D-07은 다 정상이면 1.5초 뒤 저절로 D-08이라 되돌아옴
            Q<Button>("check-close").clicked += Cancel;
            Q<Button>("wait-close").clicked += Cancel;
            Q<Button>("fail-close").clicked += Cancel;
            Q<Button>("open-settings").clicked += () => Native.Permissions.OpenSettings();
            Q<Button>("retry").clicked += Retry;

            root.SetVisible(false);
            root.RegisterCallback<GeometryChangedEvent>(_ => SafeArea.FitStepFrame(root));
            host.Add(root);
        }

        public bool Visible => root.IsVisible();

        // D-06 "시작할게요" 뒤. 맵 위에 D-07부터. ghost: 고스트러너를 켬(D-08 "고스트 ON" 칩)
        public void Start(RunGoal goal, bool ghost = false)
        {
            goToken++;
            goalChip.text = RunReadyText.GoalChip(goal);
            ghostChip.SetVisible(ghost);
            // 가운데 캐릭터 = 곧 달릴 내 아바타의 러닝복(맵 입장 때 받은 단계, 아직이면 마이·홈이 받아 둔 값, 그것도 없으면 1단계)
            MyParts.SetOutfit(waitArt, RunLink.MyOutfitStage ?? Api.Users.CachedProgress()?.OutfitStage ?? 1);
            countShown = 0;
            StartSensor();
            walking.Reset(); // 센서를 새로 켜면 걸음 수도 0부터
            flow.Begin();
            earphoneReadAt = double.NegativeInfinity; // 들어올 때마다 바로 한 번 읽음
            shown = null;
            root.SetVisible(true);
            Tick();
            ticking ??= root.schedule.Execute(Tick).Every(33); // 숫자가 1초마다 바뀌니 30번이면 충분
            ticking.Resume();
        }

        // 뒤로 가기(Esc·안드로이드 뒤로). 아직 시작 전이면 D-01로
        public void Back() => Cancel();

        public void Dispose()
        {
            ticking?.Pause();
            StopSensor();
            root.RemoveFromHierarchy();
        }

        void Cancel()
        {
            bool blurred = RunReadyFlow.Blurred(flow.Step);
            if (!flow.Cancel()) return;
            Close(blurOff: !blurred); // 흐린 배경은 D-01이 이어서 씀
            StopSensor();
            Cancelled?.Invoke();
        }

        // I-01 "다시 시도": 센서를 껐다 켜고 D-07부터. 섬 쪽이 켜서 빌려 쓰던 센서라도 다시 켜 둔 채로 끝나므로
        // "켠 쪽이 끈다"(계획 0020)와 어긋나지 않는다: 끈 채로 두지 않고, 끄는 일은 여전히 섬 쪽(NativeSpeedSource)이 함
        void Retry()
        {
            try
            {
                var s = Native.Speed;
                bool mine = sensorStartedHere || !s.IsRunning;
                s.Stop();
                s.Start();
                sensorStartedHere = mine;
                sensorBroken = false;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[센서 준비] 센서를 다시 켜지 못함: " + e.Message);
                sensorBroken = true;
            }
            walking.Reset(); // 센서를 새로 켜면 걸음 수도 0부터
            flow.Retry();
            earphoneReadAt = double.NegativeInfinity;
            Tick();
        }

        void StartSensor()
        {
            sensorBroken = false;
            try
            {
                var s = Native.Speed;
                if (s.IsRunning) return; // 섬 쪽이 켬 → 빌려 씀
                s.Start();
                sensorStartedHere = true;
            }
            catch (Exception e)
            {
                // 진짜 센서가 없는 빌드 등 → I-01(5초 기다리지 않고 바로)
                Debug.LogWarning("[센서 준비] 센서를 켜지 못함: " + e.Message);
                sensorBroken = true;
            }
        }

        void StopSensor()
        {
            if (!sensorStartedHere) return;
            sensorStartedHere = false;
            try { Native.Speed.Stop(); }
            catch (Exception e) { Debug.LogWarning("[센서 준비] 센서를 끄지 못함: " + e.Message); }
        }

        void Close(bool blurOff = true)
        {
            ticking?.Pause();
            SetRings(false);
            root.SetVisible(false);
            if (blurOff) Blur?.Invoke(false);
        }

        // D-08 고리는 그 단계에서만 돎(숨은 동안 매 프레임 스타일을 바꾸지 않게)
        void SetRings(bool on)
        {
            if (on) { ringOuter?.Resume(); ringInner?.Resume(); }
            else { ringOuter?.Pause(); ringInner?.Pause(); }
        }

        // 3·2·1이 끝나 달리기가 시작됨: 같은 자리에 GO가 한 번 커졌다 사라진 뒤 층을 숨김(달리기 시작·POST /runs는 기다리지 않음)
        void ShowGo()
        {
            ticking?.Pause();
            countStep.SetVisible(true);
            root.BringToFront(); // 막 만든 HUD 위에(누르기는 막지 않음: 층·카운트다운은 picking Ignore)
            countNumber.text = RunReadyText.Go;
            countNumber.AddToClassList("count-number--go");
            countBeat = UiMotion.CountBeat(countNumber, countBeat, GoMs);
            int token = ++goToken;
            root.schedule.Execute(() =>
            {
                if (token != goToken) return;
                countNumber.RemoveFromClassList("count-number--go");
                Close();
            }).ExecuteLater(GoMs);
        }

        ReadyInputs Read()
        {
            var i = new ReadyInputs { Calibration = calibration(), Phone = SensorFlow.Lost };
            if (!sensorBroken)
            {
                try
                {
                    var s = Native.Speed;
                    i.Phone = s.Phone;
                    i.AirPods = s.AirPods;
                    walking.Update(s.Current, s.Phone == SensorFlow.Ok);
                    // 배터리 측정(계획 0111, 개발 빌드): 책상 위라 걸음이 없어도 카운트다운으로 넘어감
                    i.Stepping = walking.Stepping || BatteryTestRun.On;
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[센서 준비] 센서 값을 못 읽음: " + e.Message);
                    sensorBroken = true;
                }
            }
            if (flow.Step != ReadyStep.Checking) return i; // 이어폰·네트워크 줄은 D-07에만 보임
            ReadEarphone(ref i);
            i.Network = together()?.Status;
            return i;
        }

        // 이어폰 연결·헤드폰 모션 권한: 아이폰에선 읽을 때마다 네이티브 호출이라 33ms마다 묻지 않고 0.5초마다(#49 2차 리뷰).
        // 설정 앱에서 바꾸고 돌아와도 0.5초 안에 보임
        const double EarphoneReadSec = 0.5;
        double earphoneReadAt = double.NegativeInfinity;
        HeadphoneStatus earphone = HeadphoneStatus.NotConnected;
        bool motionGranted;

        void ReadEarphone(ref ReadyInputs i)
        {
            double now = clock();
            if (now - earphoneReadAt >= EarphoneReadSec)
            {
                earphoneReadAt = now;
                try
                {
                    earphone = Native.Headphones.Status;
                    motionGranted = Native.Permissions.GetStatus(PermissionKind.HeadphoneMotion) == PermissionStatus.Granted;
                }
                catch (Exception)
                {
                    earphone = HeadphoneStatus.NotConnected; // 이어폰은 막지 않음
                    motionGranted = false;
                }
            }
            i.Headphones = earphone;
            i.HeadphoneMotionGranted = motionGranted;
        }

        void Tick()
        {
            last = Read();
            var before = flow.Step;
            flow.Update(clock(), last);
            Render();
            if (before == flow.Step) return;
            if (flow.Step == ReadyStep.Started)
            {
                ShowGo();
                Started?.Invoke(); // 센서는 켜 둠(달리는 동안 씀). 맵을 나가면 Dispose가 끔
            }
            else if (flow.Step == ReadyStep.NeedsCalibration)
            {
                Close();
                StopSensor();
                NeedsCalibration?.Invoke();
            }
        }

        void Render()
        {
            var step = flow.Step;
            if (step != shown)
            {
                checkStep.SetVisible(step == ReadyStep.Checking);
                waitStep.SetVisible(step == ReadyStep.Waiting);
                countStep.SetVisible(step == ReadyStep.Countdown);
                failStep.SetVisible(step == ReadyStep.SensorFailed);
                bool blurNow = RunReadyFlow.Blurred(step);
                if (shown == null || blurNow != RunReadyFlow.Blurred(shown.Value)) Blur?.Invoke(blurNow);
                SetRings(step == ReadyStep.Waiting);
                if (step != ReadyStep.Countdown) countShown = 0; // D-08로 돌아갔다 다시 세면 3부터 다시 움직임
                shown = step;
            }
            if (step == ReadyStep.Checking)
            {
                phoneRow.Show(RunReadyText.Phone(last.Phone));
                earphoneRow.Show(RunReadyText.Earphone(last.Headphones, last.HeadphoneMotionGranted, last.AirPods));
                calibrationRow.Show(RunReadyText.Calibration(last.Calibration), RunReadyFlow.CanRetryCalibration(last.Calibration));
                networkRow.Show(RunReadyText.Network(last.Network));
                bool ok = RunReadyFlow.CanProceed(last);
                ready.SetEnabled(ok);
                checkTitle.text = ok ? RunReadyText.CheckedTitle : RunReadyText.CheckingTitle;
            }
            else if (step == ReadyStep.Countdown && flow.CountdownNumber != countShown)
            {
                countShown = flow.CountdownNumber;
                countNumber.RemoveFromClassList("count-number--go");
                countNumber.text = countShown.ToString();
                countBeat = UiMotion.CountBeat(countNumber, countBeat);
            }
        }

        T Q<T>(string name) where T : VisualElement =>
            root.Q<T>(name) ?? throw new InvalidOperationException($"RunReady.uxml에 '{name}'({typeof(T).Name})이 없음");

        // D-07 한 줄: 아래 작은 글자 + 상태 칩
        sealed class Row
        {
            static readonly string[] Tones = { "check-chip--ok", "check-chip--pending", "check-chip--fallback", "check-chip--failed" };
            readonly Label sub;
            public readonly Button Chip;

            public Row(VisualElement row)
            {
                sub = row.Q<Label>("sub") ?? throw new InvalidOperationException($"{row.name}에 sub가 없음");
                Chip = row.Q<Button>("chip") ?? throw new InvalidOperationException($"{row.name}에 chip이 없음");
            }

            public void Show(ReadyRow r, bool clickable = false)
            {
                sub.text = r.Sub;
                Chip.text = r.Chip;
                for (int t = 0; t < Tones.Length; t++) Chip.EnableInClassList(Tones[t], t == (int)r.Tone);
                Chip.pickingMode = clickable ? PickingMode.Position : PickingMode.Ignore;
            }
        }
    }
}
