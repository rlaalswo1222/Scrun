using UnityEngine;
using UnityEngine.InputSystem;

namespace Scrun
{
    // 새 아바타(우주 루프) 걷기·달리기 구동(11/17 상준 실험에서 정식으로, 계획 0066). 섬 Y Bot은 RunnerAnimator 그대로 — 둘 다 러너 속도만 읽음.
    // 걷기 무리(Walk)와 달리기 무리(Run)를 섞지 않고 둘 중 하나만 재생한다. 속도가 경계를 넘으면 짧게 교차 전환.
    //  - 달리기 시작: runAboveKmh 이상, 걷기로 돌아감: walkBelowKmh 이하(사이는 지금 상태 유지 = 깜빡임 방지)
    //  - 각 무리 안에서는 블렌드 값 = 속도(기준점은 이 아바타로 잰 발 속도). 기준 범위를 벗어나면 재생 속도로 맞춘다
    //  - 발 미끄러짐을 줄이려고 재생 속도 = 속도 / 그 블렌드의 발 속도
    // 이동은 이 스크립트가 직접(앞으로 속도만큼). 루트 모션은 쓰지 않는다.
    [RequireComponent(typeof(Animator))]
    public partial class AvatarGaitDriver : MonoBehaviour   // 변주(12/08)는 AvatarGaitDriver.Vars.cs
    {
        public enum Mode { Sweep, Keys, Fixed, External }

        public static readonly int SpeedParam = Animator.StringToHash("SpeedKmh");
        static readonly int WalkState = Animator.StringToHash("Walk");
        static readonly int RunState = Animator.StringToHash("Run");
        static readonly int IdleState = Animator.StringToHash("Idle");
        static readonly int FlipState = Animator.StringToHash("Flip");
        static readonly int FlyState = Animator.StringToHash("Fly");
        static readonly int DriveState = Animator.StringToHash("Drive");
        // 16 km/h 묘기 고르기(11/27 상준 "16에서 날개 달거나 자동차 타는 걸로도"): 덤블링 / 날개 달고 달리기 / 자동차 타기. 재생 중에도 바꿀 수 있음
        public enum Style16 { Flip, Wings, Car }

        [Header("속도")]
        public Mode mode = Mode.Sweep;
        public float fixedKmh = 6f;
        public float sweepMaxKmh = 14f;
        public float sweepSeconds = 40f;       // 0 → 최대 → 0 한 바퀴
        [HideInInspector] public float speedKmh;

        // 기본값은 새 아바타(다리 0.54m) 값: Froude 수 0.5 기준 6.2 이상 달리기, 5.4 이하 걷기(README "다리 길이 대비 걸음 박자").
        // 사람 키 체형(Y Bot 다리 0.83m)은 Hreljac 외 연구 6.8–7.8 km/h → 7.5 / 6.5. 빌더(저장소 밖)가 쓰던 값을 리셋해도 같게
        [Header("걷기·달리기 경계 (다리 길이로 정함, 가운데를 비워 깜빡임 방지)")]
        public float runAboveKmh = 6.2f;
        public float walkBelowKmh = 5.4f;
        public float crossFade = 0.25f;
        public float stopBelowKmh = 0.3f, startAboveKmh = 0.5f;

        [Header("이 아바타로 잰 발 속도(빌더가 채움)")]
        public float walkMinKmh = 4f, walkMaxKmh = 4f;     // 걷기 무리 기준점 범위
        public float runMinKmh = 6f, runMaxKmh = 18f;      // 달리기 무리 기준점 범위

        [Header("체형 보정(머리 크고 다리 짧은 체형). 달리기일 때만 runW만큼 들어감")]
        [Range(0, 30)] public float armOutDeg = 0f;        // 걷기·달리기 공통: 위팔을 몸 바깥으로
        [Range(0, 30)] public float runArmOutDeg = 0f;     // 달리기 추가: 손이 가슴 앞에서 교차하지 않게
        [Range(0, 25)] public float runSpineBackDeg = 0f;  // 달리기: 몸통을 뒤로 세움(앞으로 숙인 자세 줄이기)
        [Range(0, 25)] public float runHeadUpDeg = 0f;     // 달리기: 고개를 들어 얼굴이 앞을 보게
        float runW;
        Transform spine, head;

        [Header("묘기(11/27 상준, 계획 0083 1-16): 16 km/h부터 가끔 덤블링, 18부터 날개 펴고 날기")]
        public bool tricks;   // 12/08 앱 반영: 기본 끔. 켜면 16 km/h 묘기(자동차·날개는 AvatarKart·AvatarWings와 모형이 더 있어야 보임)
        public Style16 style16 = Style16.Flip;
        public float flipAboveKmh = 16f;            // 16 km/h 묘기 시작(덤블링·날개·자동차 공통)
        public float trick16BelowKmh = 15.5f;       // 날개 접기·자동차 내리기
        public float wingRunLiftM = 0.12f;          // 날개 달고 달릴 때 살짝 떠서(발이 가볍게)
        public float hopM = 0.35f, hopSeconds = 0.4f;   // 자동차 타고 내릴 때 깡충
        public Vector2 flipEverySec = new Vector2(8f, 14f);   // 덤블링 사이 간격(무작위)
        public float flipFirstSec = 3f;                        // 16 km/h가 된 뒤 첫 덤블링까지
        public float flyAboveKmh = 18f, flyBelowKmh = 17.5f;
        public float flyLiftM = 0.9f, liftSeconds = 0.8f, landSeconds = 0.5f;   // 날 때 떠오르는 높이·걸리는 시간, 내려오는 시간(공중에서 오래 달리지 않게)
        public bool Flying => state == 3;
        public bool Driving => state == 4;
        public bool WingsOut => state == 3 || wingRun;                 // 날개 펴짐(날기, 날개 달리기)
        public float WingFlapScale => state == 3 ? 1f : 0.55f;         // 달릴 때는 날갯짓을 작게
        public float WingPhase { get; private set; }                   // 날갯짓 박자(날기 = 날기 동작, 달리기 = 걸음 주기)
        bool wingRun; float wingRunW, hopT = 1f;
        public float FlyWeight { get; private set; }
        public float FlyPhase { get; private set; }            // 날기 동작 진행(0–1), 날개 박자
        bool flipping;
        float nextFlipAt = -1f, baseY;

        public bool moveForward = true;
        [Tooltip("Mode = External일 때 속도를 읽을 러너(맵의 Runner). 이동은 러너가 하므로 moveForward는 끈다")]
        public RunnerController runner;
        [Tooltip("달리기 v25(12/08)와 짝: 컨트롤러에 RunV25 동작이 있으면 러너 맵 배율을 속도 따라 곡선으로(3 km/h 이하 2.5배 → 13 이상 5배, SmoothScale). 끄면 러너·트랙 배율 그대로")]
        public bool runnerScaleBySpeed = true;
        public string gaitLabel = "서 있기";

        Animator an;
        int state;   // 0 서 있기, 1 걷기, 2 달리기, 3 날기, 4 자동차
        float t;
        Transform lUpper, rUpper;

        void Awake()
        {
            an = GetComponent<Animator>();
            an.applyRootMotion = false;
            lUpper = an.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            rUpper = an.GetBoneTransform(HumanBodyBones.RightUpperArm);
            spine = an.GetBoneTransform(HumanBodyBones.Spine);
            head = an.GetBoneTransform(HumanBodyBones.Head);
            baseY = transform.localPosition.y;
            // v25 동작은 이 배율로 디딘 발이 밀리게 만들어졌다(gait_v20_run.py STYLE=tier5 MAPSCALE). 다른 컨트롤러면 배율을 건드리지 않음
            // [팀 확인] 켜면 내 맵 위치가 실제 거리 × 배율보다 앞서 간다(RunnerController.trackExtra). 같은 맵의 다른 러너·고스트·서버 자리 계산이 같이 바뀌어야 함
            if (runner && runnerScaleBySpeed && HasClip("RunV25")) { runner.ScaleKnots = SmoothScaleKnots(); runner.ScaleBySpeed = true; }
        }

        // 맵 배율 곡선(v25): S(v) = 2.5 + 2.5·smoothstep((v − 3)/10). 3 km/h 이하 2.5배, 5 2.76, 6 3.04, 7 3.38, 9 4.12, 11 4.74, 13 이상 5배.
        //   화면 속도(v·S)가 1 km/h마다 3–8 km/h씩 고르게 늘어 꺾이는 곳이 없음. 0.5 km/h마다 점을 찍어 RunnerController가 직선으로 이음.
        //   gait_v20_run.py STYLE=tier5의 MAPSCALE과 같은 점(달리기 디딘 발이 이 속도로 밂). [팀 확인] 같은 맵의 다른 러너도 같은 곡선을 써야 함
        public static float SmoothScale(float kmh) { float x = Mathf.Clamp01((kmh - 3f) / 10f); return 2.5f + 2.5f * x * x * (3f - 2f * x); }
        static Vector2[] SmoothScaleKnots()
        {
            var k = new Vector2[41];
            for (int i = 0; i <= 40; i++) k[i] = new Vector2(i * 0.5f, SmoothScale(i * 0.5f));
            return k;
        }

        bool HasClip(string prefix)
        {
            var rc = an ? an.runtimeAnimatorController : null; if (!rc) return false;
            foreach (var c in rc.animationClips) if (c && c.name.StartsWith(prefix)) return true;
            return false;
        }

        // 꺼졌다 켜지면 Animator는 처음 상태(서 있기)로 돌아가는데 state는 그대로라 전환이 안 일어나
        // 선 채로 미끄러졌음(12/02 아이폰 고스트 시험: 고스트 끔 → 켬). 켜질 때 서 있기부터 다시 → 다음 Update에서 속도에 맞는 동작으로 넘어감
        void OnEnable() { state = 0; flipping = false; }

        void Update()
        {
            t += Time.deltaTime;
            switch (mode)
            {
                case Mode.Sweep:
                    float p = Mathf.PingPong(t / (sweepSeconds * 0.5f), 1f);
                    speedKmh = Mathf.Round(p * sweepMaxKmh * 10f) / 10f;
                    break;
                case Mode.Keys:
                    var kb = Keyboard.current;
                    if (kb != null && kb.upArrowKey.wasPressedThisFrame) speedKmh += 0.5f;
                    if (kb != null && kb.downArrowKey.wasPressedThisFrame) speedKmh = Mathf.Max(0, speedKmh - 0.5f);
                    break;
                case Mode.External:
                    speedKmh = runner ? runner.SpeedKmh : 0f;
                    break;
                default:
                    speedKmh = fixedKmh;
                    break;
            }

            int next = state;
            if (flipping || varPlaying != null) next = state;   // 덤블링·변주는 끝까지(중간에 걷기·날기로 안 바꿈)
            else if (state == 0 && speedKmh >= startAboveKmh) next = speedKmh >= runAboveKmh ? 2 : 1;
            else if (state == 1 && speedKmh >= runAboveKmh) next = 2;
            else if (state == 1 && speedKmh <= stopBelowKmh) next = 0;
            else if (state == 2 && tricks && speedKmh >= flyAboveKmh) next = 3;
            else if (state == 2 && tricks && style16 == Style16.Car && speedKmh >= flipAboveKmh) next = 4;
            else if (state == 2 && speedKmh <= walkBelowKmh) next = speedKmh <= stopBelowKmh ? 0 : 1;
            else if (state == 3 && speedKmh <= flyBelowKmh) next = style16 == Style16.Car && speedKmh > trick16BelowKmh ? 4 : 2;
            else if (state == 4 && speedKmh >= flyAboveKmh) next = 3;
            else if (state == 4 && (speedKmh <= trick16BelowKmh || style16 != Style16.Car || !tricks)) next = 2;
            if (next != state)
            {
                int prev = state;
                state = next;
                // 날기 ↔ 달리기는 천천히 섞음(몸이 눕고 세워지는 시간)
                float fade = state == 3 || prev == 3 ? 0.45f : state == 4 || prev == 4 ? 0.3f : crossFade;
                if ((state == 4) != (prev == 4)) hopT = 0f;   // 자동차 타고 내릴 때 깡충
                an.CrossFadeInFixedTime(state == 4 ? DriveState : state == 3 ? FlyState : state == 2 ? RunState : state == 1 ? WalkState : IdleState, fade);
            }
            Tricks();
            Vars();

            float blend, play = 1f;
            if (state == 1) blend = Mathf.Clamp(speedKmh, walkMinKmh, walkMaxKmh);
            else if (state == 2) blend = Mathf.Clamp(speedKmh, runMinKmh, runMaxKmh);
            else blend = 0f;
            if (state == 1 || state == 2) play = Mathf.Clamp(speedKmh / Mathf.Max(blend, 0.1f), 0.05f, 2.5f);
            an.SetFloat(SpeedParam, blend);
            an.speed = play;
            gaitLabel = state == 4 ? "자동차" : state == 3 ? "날기" : flipping ? "덤블링" : state == 2 ? (wingRun ? "날개 달리기" : "달리기") : state == 1 ? "걷기" : "서 있기";
            if (VarLabel != null) gaitLabel = (state == 1 ? "걷기 · " : "달리기 · ") + VarLabel;

            // 날 때 떠오름(동작에는 높이를 넣지 않음: 달리기 ↔ 날기 섞는 동안 부드럽게)
            FlyWeight = Mathf.MoveTowards(FlyWeight, state == 3 ? 1f : 0f, Time.deltaTime / Mathf.Max(state == 3 ? liftSeconds : landSeconds, 0.01f));
            var lp = transform.localPosition;
            // 날개 달리기: 16 이상 켜고 15.5 이하 끔
            if (!tricks || style16 != Style16.Wings || state != 2) wingRun = false;
            else if (speedKmh >= flipAboveKmh) wingRun = true;
            else if (speedKmh <= trick16BelowKmh) wingRun = false;
            wingRunW = Mathf.MoveTowards(wingRunW, wingRun ? 1f : 0f, Time.deltaTime / 0.4f);
            hopT = Mathf.Min(1f, hopT + Time.deltaTime / Mathf.Max(hopSeconds, 0.01f));
            lp.y = baseY + flyLiftM * Mathf.SmoothStep(0f, 1f, FlyWeight) + wingRunLiftM * Mathf.SmoothStep(0f, 1f, wingRunW) + hopM * Mathf.Sin(Mathf.PI * hopT);
            transform.localPosition = lp;

            if (moveForward) transform.position += transform.forward * (speedKmh / 3.6f) * Time.deltaTime;
            runW = Mathf.MoveTowards(runW, state == 2 ? 1f : 0f, Time.deltaTime / Mathf.Max(crossFade, 0.01f));
        }

        // 덤블링: 16 km/h 이상 달리는 중 가끔. 덤블링 동작은 달리기 첫 장면에서 시작·끝나므로 달리기 주기 처음에 넣고 끝나면 달리기 처음으로
        void Tricks()
        {
            var info = an.GetCurrentAnimatorStateInfo(0);
            if (state == 3 && info.shortNameHash == FlyState) FlyPhase = info.normalizedTime % 1f;
            else if (state != 3) FlyPhase = 0f;
            WingPhase = state == 3 ? FlyPhase : info.shortNameHash == RunState ? info.normalizedTime % 1f : WingPhase;
            if (flipping)
            {
                if (info.shortNameHash == FlipState && !an.IsInTransition(0) && info.normalizedTime >= 0.985f)
                {
                    an.CrossFadeInFixedTime(RunState, 0.08f, 0, 0f);
                    flipping = false;
                    nextFlipAt = Time.time + Random.Range(flipEverySec.x, flipEverySec.y);
                }
                return;
            }
            if (!tricks || style16 != Style16.Flip || state != 2 || speedKmh < flipAboveKmh || speedKmh >= flyAboveKmh) { nextFlipAt = -1f; return; }
            if (nextFlipAt < 0f) nextFlipAt = Time.time + flipFirstSec;
            if (Time.time < nextFlipAt || an.IsInTransition(0) || info.shortNameHash != RunState) return;
            if (info.normalizedTime % 1f > 0.06f) return;   // 달리기 주기 처음(왼발 착지)까지 기다림
            an.CrossFadeInFixedTime(FlipState, 0.06f, 0, 0f);
            flipping = true;
        }

        // 애니메이션이 끝난 뒤 체형 보정. 축은 캐릭터 기준(오른쪽 축 = 앞뒤로 숙이기, 앞 축 = 팔 벌리기)
        void LateUpdate()
        {
            var right = transform.right;
            var fwd = transform.forward;
            float back = runSpineBackDeg * runW;
            if (spine != null && back > 0) spine.rotation = Quaternion.AngleAxis(-back, right) * spine.rotation;
            float up = runHeadUpDeg * runW;
            if (head != null && up > 0) head.rotation = Quaternion.AngleAxis(-up, right) * head.rotation;
            float arm = armOutDeg + runArmOutDeg * runW;
            if (arm > 0 && lUpper != null && rUpper != null)
            {
                lUpper.rotation = Quaternion.AngleAxis(-arm, fwd) * lUpper.rotation;
                rUpper.rotation = Quaternion.AngleAxis(arm, fwd) * rUpper.rotation;
            }
        }
    }
}
