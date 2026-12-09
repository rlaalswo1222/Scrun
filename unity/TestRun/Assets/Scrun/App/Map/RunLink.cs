using System;
using UnityEngine;

namespace Scrun.App
{
    // 맵 화면(앱) ↔ 섬 씬이 달리는 동안 주고받는 것(계획 0029). MapLaunch와 같은 이유로 정적 값:
    // 앱 코드 묶음은 섬 스크립트를 부를 수 없고, 섬 쪽(AppRunBridge)이 매 프레임 여기를 읽고 쓴다.
    // 앱에서 들어오지 않은 섬 단독 Play에서는 아무도 안 씀(Active = false).
    public static class RunLink
    {
        // ---- 앱 → 섬 ----
        public static bool Active { get; private set; }  // 앱 맵 화면이 섬을 쓰는 중
        public static bool Moving { get; set; }          // 달리는 중(카운트다운 뒤). 꺼져 있으면 내 아바타 속도 0
        public static IRunTogether Together { get; private set; } // 같은 맵의 다른 러너(없으면 null)
        // 내 러닝복 단계 1–6(서버 /users/me/progress outfitStage, 마이 화면과 같은 값, 계획 0067). 맵 입장마다 새로 받음,
        // 받기 전·실패면 null → 섬이 Lv.1 러닝복. 섬은 달리기 전에 처음 알게 된 값으로 한 번만 입힘(러닝 중엔 안 바꿈, BL-34 ④)
        public static int? MyOutfitStage { get; set; }
        // 거리 배율(계획 0116): 맵 입장 때 서버가 준 값. 이 맵에 있는 동안 센서 속도에 곱함(NativeSpeedSource) → 아바타·HUD·거리·
        // 실시간·시계열이 모두 같은 값. 달리는 중엔 안 바꿈(다시 입장할 때만). 사용자에게 보이지 않음(12/09 민재 "몰래 고쳐")
        public static float DistanceTrim
        {
            get => distanceTrim;
            set => distanceTrim = TrimOrOne(value);
        }
        static float distanceTrim = 1f;
        public const float TrimMin = 0.9f, TrimMax = 1.1f; // 서버 한도 ±10%(core/distance_trim.LIMIT)

        // 서버 값이 이상하면(없음·NaN·한도 밖) 1: 배율이 속도를 크게 틀지 않게 앱에서도 한 번 더 막음
        public static float TrimOrOne(float v) =>
            float.IsNaN(v) || float.IsInfinity(v) || v < TrimMin - 1e-4f || v > TrimMax + 1e-4f ? 1f : v;

        // 아바타·HUD·거리·같이 달리기가 쓰는 속도(NativeSpeedSource가 부름). 배율은 배터리 측정(계획 0111, 정한 속도로 달림)에도 곱함:
        // 서버가 기록 거리 ÷ 배율로 원본을 구하므로 늘 같이 곱해야 맞음. 보정 화면(C-03)은 센서 값을 바로 써서 안 거침
        public static float ShownSpeedKmh(float avatarKmh) =>
            (BatteryTestRun.On ? BatteryTestRun.Kmh : avatarKmh) * DistanceTrim;

        // ---- 섬 → 앱 (섬이 매 프레임 씀) ----
        public static bool IslandReady { get; private set; }
        public static float PlayerDistanceM { get; private set; } // 입장 위치부터 이어지는 누적 거리(m, 바퀴 넘어도 계속 늘어남)
        public static float PlayerSpeedKmh { get; private set; }  // 아바타에 쓰는 속도(달리기 전 0)
        public static float LapLengthM { get; private set; }      // 섬 코스 한 바퀴(m)
        // 섬 → 앱: 그래픽 품질 한 단계 낮추기(ScrunQuality가 섬 씬에서 채움, I-12 "품질 낮추기", 계획 0039). 못 낮추면 false
        public static Func<bool> LowerQuality { get; set; }
        public static Func<bool> CanLowerQuality { get; set; } // 지금보다 낮은 단계가 있음
        public static bool SpeedUnsteady { get; set; }            // 섬 → 앱: 추정이 이상해 직전 속도로 버티는 중(AvatarSpeed.Unsteady, I-03)
        // 섬 → 앱(계획 0041): 미니맵용 코스 모양(위에서 본 x·z, 한 바퀴를 같은 간격으로 나눈 점, i번째 = i/개수 × 한 바퀴)
        public static Vector2[] RouteShape { get; set; }
        // 섬 → 앱(계획 0041): 다른 러너 머리 위 화면 위치(픽셀, y는 아래에서 위). 카메라 앞 이름표 거리 안의 사람만, 매 프레임 다시 채움
        public static readonly System.Collections.Generic.Dictionary<string, Vector2> Heads =
            new System.Collections.Generic.Dictionary<string, Vector2>();

        // ---- 앱 안 ----
        public static float? MyRunM { get; set; } // 이번 달리기 거리(m, HUD가 채움, 실시간 state의 run)
        // 앱 → 섬: 내 아바타를 코스 위 한 바퀴 안 위치(m)로 옮김(같이 달리기, 계획 0047). 섬이 열려 있을 때만 있음(AppRunBridge가 넣음).
        // 부르면 바로 ReportPlayer까지 해서 PlayerDistanceM이 새 자리
        public static Action<float> TeleportPlayer { get; set; }

        // 앱 → 섬: 고스트(계획 0050)의 지금 자리(내 누적 거리와 같은 기준)·걸음 속도. 없으면 null → 섬이 고스트 몸을 숨김.
        // 섬이 매 프레임 불러 부드럽게(앱 HUD는 200ms마다). 실시간 방에는 안 보냄(나에게만)
        public static Func<GhostPose?> Ghost { get; set; }
        public const string GhostKey = "ghost"; // Heads에서 고스트 머리 위치(사람 ID는 ULID라 안 겹침)

        public static float PlayerLapPositionM => LoopMath.Wrap(PlayerDistanceM, LapLengthM);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() => End();

        public static void Begin(IRunTogether together)
        {
            End();
            Active = true;
            Together = together;
        }

        public static void End()
        {
            Active = false;
            Moving = false;
            Together = null;
            MyOutfitStage = null;
            distanceTrim = 1f;
            IslandReady = false;
            PlayerDistanceM = 0f;
            PlayerSpeedKmh = 0f;
            LapLengthM = 0f;
            SpeedUnsteady = false;
            RouteShape = null;
            Heads.Clear();
            MyRunM = null;
            TeleportPlayer = null;
            Ghost = null;
        }

        public static void ReportPlayer(float distanceM, float speedKmh, float lapLengthM)
        {
            IslandReady = true;
            PlayerDistanceM = distanceM;
            PlayerSpeedKmh = speedKmh;
            LapLengthM = lapLengthM;
        }

        // 섬이 내려감(다시 열릴 때까지 내 상태를 안 보냄)
        public static void IslandGone()
        {
            IslandReady = false;
            PlayerSpeedKmh = 0f;
            Heads.Clear();
            RouteShape = null; // 다시 열린 섬이 새로 넣음(앞 코스 모양이 남지 않게)
        }

        // 실시간 방에 보낼 내 상태. 섬이 아직 안 열렸으면 null(안 보냄: 입장 위치가 아닌 0m에 나타나지 않게)
        public static MyRunState? MyState() =>
            IslandReady ? new MyRunState(PlayerLapPositionM, PlayerSpeedKmh, Moving, MyRunM) : (MyRunState?)null;
    }
}
