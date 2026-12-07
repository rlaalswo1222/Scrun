using System.Collections.Generic;
using UnityEngine;

namespace Scrun
{
    // 12/08 달리기 변주(상준 "그냥 달리는 것도 좋은데 일정 속도에서는 덤블링을 하거나 재밌는 요소를" → 제안 1·2 "다 반영해줘", 계획 0083 1-28).
    //  1) 속도 구간별: 걷기(두리번·기지개·손 흔들기), 조깅 6.2–9(깡충 스킵. 팔 돌리기는 12/08 뺌), 달리기 9–12(점프 한 바퀴·치고 나가기),
    //     질주 12–16(덤블링·옆돌기·허들 넘기). 16 이상은 자동차 그대로
    //  2) 맵 구간별(600m 테마마다 들어선 뒤 한 번): 구름 깡충·화성 멀리뛰기·숲 버섯 트램펄린·얼음 스케이트·달 점프
    //  언제: 속도를 1 km/h 이상 올린 순간(그 속도 구간 동작), 맵 구간에 들어설 때(그 구간 동작), 꾸준히 달릴 때 22–40초마다 한 번.
    //  규칙: 한 번에 하나, 어떤 변주든 사이 8초, 같은 변주 사이 20초. 걸음 주기 처음(왼발 착지)에 넣고 끝나면 같은 걸음 처음으로 돌아감.
    //  동작은 art/avatar/scripts/gait_v26_vars.py(바탕 걸음 주기의 정수배라 앞뒤가 걸음과 이어짐). 입자·소리·카메라 흔들림 없음(상준 취향)
    public partial class AvatarGaitDriver
    {
        [Header("변주(12/08, 계획 0083 1-28)")]
        public bool variations = true;
        public Vector2 varEverySec = new Vector2(22f, 40f);   // 같은 빠르기로 꾸준히 갈 때 사이 간격
        public float varMinGap = 8f, varSameGap = 20f;
        public float speedUpKmh = 1f;                          // 이만큼 올리면 반응
        public float zoneMoveDelay = 1.2f;                     // 구간에 들어선 뒤 이만큼 지나서(새 풍경 안에서)
        public float zoneLength = 600f;
        public float firstVarAfterSec = 6f;                    // 걷기·달리기 시작 뒤 처음 변주까지
        [System.NonSerialized] public string varPlaying;      // 지금 재생 중인 변주(없으면 null). 저장하면 장면에 ""로 남아 시작 6초 동안 서 있었음(12/08) → 저장 안 함

        static readonly string[] WalkVars = { "WalkLook", "WalkStretch", "WalkWave" };
        static readonly string[] JogVars = { "JogSkip" };   // 12/08 상준 "달리면서 팔 돌리는 거는 빼줘, 너무 부자연스럽다" → 팔 돌리기 뺌
        static readonly string[] RunVars = { "RunSpin", "RunDash" };
        static readonly string[] SprintVars = { "SprintFlip", "SprintCartwheel", "SprintHurdle" };
        static readonly string[] ZoneVars = { "ZoneSkyHops", "ZoneLongJump", "ZoneMushroomBounce", "ZoneIceSkate", "ZoneMoonJump" };   // 0 구름 … 4 달
        public static readonly Dictionary<string, string> VarKo = new Dictionary<string, string> {
            { "WalkLook", "두리번" }, { "WalkStretch", "기지개" }, { "WalkWave", "손 흔들기" }, { "JogSkip", "깡충 스킵" }, { "JogArmCircle", "팔 돌리기" },
            { "RunSpin", "점프 한 바퀴" }, { "RunDash", "치고 나가기" }, { "SprintFlip", "덤블링" }, { "SprintCartwheel", "옆돌기" }, { "SprintHurdle", "허들 넘기" },
            { "ZoneSkyHops", "구름 깡충" }, { "ZoneLongJump", "멀리뛰기" }, { "ZoneMushroomBounce", "버섯 트램펄린" }, { "ZoneIceSkate", "스케이트" }, { "ZoneMoonJump", "달 점프" } };

        readonly Dictionary<string, float> varLastAt = new Dictionary<string, float>();
        string varWant; float varWantUntil; bool varForce;
        int varBase;                       // 변주 전 걸음(1 걷기, 2 달리기): 끝나면 여기로
        float varStartedAt, varLastAny = -999f, varNextRandom = -1f, varGaitSince = -1f, speedLow = -1f;
        int zoneLast = -1, zonePending = -1; float zonePendingAt;
        int varPrevState;

        public bool VarHold => varPlaying != null;
        public string VarLabel => varPlaying != null && VarKo.TryGetValue(varPlaying, out var k) ? k : null;

        // 녹화·시험용: 그 변주를 다음 걸음 주기 처음에 바로(간격·속도 구간 무시)
        public void PlayVariation(string name) { varWant = name; varWantUntil = Time.time + 3f; varForce = true; }

        string[] BandVars()
        {
            if (state == 1) return WalkVars;
            if (state != 2 || speedKmh >= flipAboveKmh) return null;
            if (speedKmh < 9f) return JogVars;
            if (speedKmh < 12f) return RunVars;
            return SprintVars;
        }

        string PickFrom(string[] set)
        {
            if (set == null) return null;
            var ok = new List<string>();
            foreach (var s in set) if (!varLastAt.TryGetValue(s, out var t0) || Time.time - t0 >= varSameGap) ok.Add(s);
            return ok.Count > 0 ? ok[Random.Range(0, ok.Count)] : null;
        }

        int ZoneNow()
        {
            if (!runner) return -1;
            float lap = zoneLength * 5f, d = Mathf.Repeat(runner.TrackDistance, lap);
            return Mathf.Clamp((int)(d / zoneLength), 0, 4);
        }

        void Vars()
        {
            if (!variations) { varWant = null; return; }
            var info = an.GetCurrentAnimatorStateInfo(0);
            // 재생 중: 끝나면 원래 걸음 처음으로
            if (varPlaying != null)
            {
                bool inVar = info.shortNameHash == Animator.StringToHash("Var_" + varPlaying);
                if ((inVar && !an.IsInTransition(0) && info.normalizedTime >= 0.985f) || Time.time - varStartedAt > 6f)
                {
                    an.CrossFadeInFixedTime(varBase == 1 ? WalkState : RunState, 0.08f, 0, 0f);
                    varLastAt[varPlaying] = Time.time; varLastAny = Time.time; varPlaying = null;
                    varNextRandom = Time.time + Random.Range(varEverySec.x, varEverySec.y);
                }
                return;
            }
            bool gait = state == 1 || state == 2;
            if (state != varPrevState) { varPrevState = state; varGaitSince = Time.time; }
            if (!gait || flipping) { speedLow = speedKmh; zonePending = -1; return; }
            if (varNextRandom < 0f) varNextRandom = Time.time + Random.Range(varEverySec.x, varEverySec.y);

            // 1) 속도를 올린 순간: 낮은 기준은 내려갈 땐 바로, 올라갈 땐 천천히(초당 0.35 km/h) 따라감
            if (speedLow < 0f || speedKmh < speedLow) speedLow = speedKmh;
            else speedLow = Mathf.Min(speedKmh, speedLow + 0.35f * Time.deltaTime);
            if (varWant == null && speedKmh - speedLow >= speedUpKmh) { varWant = PickFrom(BandVars()); varWantUntil = Time.time + 2.5f; varForce = false; speedLow = speedKmh; }
            // 2) 맵 구간에 들어설 때(달리기일 때만)
            int z = ZoneNow();
            if (z >= 0 && z != zoneLast) { if (zoneLast >= 0) { zonePending = z; zonePendingAt = Time.time + zoneMoveDelay; } zoneLast = z; }
            if (zonePending >= 0 && Time.time >= zonePendingAt)
            {
                if (varWant == null && state == 2 && speedKmh < flipAboveKmh) { var zn = ZoneVars[zonePending]; if (!varLastAt.TryGetValue(zn, out var t0) || Time.time - t0 >= varSameGap) { varWant = zn; varWantUntil = Time.time + 12f; varForce = false; } }   // 다른 변주 바로 뒤면 8초 간격을 기다렸다가(12초 안에) 나옴
                zonePending = -1;
            }
            // 3) 꾸준히 갈 때 가끔
            if (varWant == null && Time.time >= varNextRandom) { varWant = PickFrom(BandVars()); varWantUntil = Time.time + 2.5f; varForce = false; varNextRandom = Time.time + Random.Range(varEverySec.x, varEverySec.y); }

            if (varWant == null) return;
            if (Time.time > varWantUntil) { varWant = null; return; }
            if (!varForce && (Time.time - varLastAny < varMinGap || Time.time - varGaitSince < firstVarAfterSec)) return;
            int baseHash = state == 1 ? WalkState : RunState;
            if (an.IsInTransition(0) || info.shortNameHash != baseHash) return;
            if (info.normalizedTime % 1f > 0.06f) return;   // 걸음 주기 처음(왼발 착지)까지 기다림
            int h = Animator.StringToHash("Var_" + varWant);
            if (!an.HasState(0, h)) { varWant = null; return; }
            an.CrossFadeInFixedTime(h, 0.08f, 0, 0f);
            varPlaying = varWant; varWant = null; varBase = state; varStartedAt = Time.time;
        }
    }
}
