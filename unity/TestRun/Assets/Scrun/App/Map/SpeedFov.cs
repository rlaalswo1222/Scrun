using UnityEngine;

namespace Scrun.App
{
    // 빨라지면 카메라 시야각을 넓혀 배경이 빨리 스쳐 가게(계획 0107, 근거 docs/research/speed_perception_fov.md).
    // 러닝머신에서 화면 흐름 = 실제 속도면 느리게 느끼고(Caramenti 2018·2019), 시야각을 넓히면 빨라 보인다(Diels 2010·Holm 2017).
    // 숫자는 모두 가설: 앱 안 비교 실험(0107 4번)으로 정한다.
    public static class SpeedFov
    {
        public const float StartKmh = 6f;     // 이 속도까지는 장면 시야각 그대로(걷기)
        public const float FullKmh = 16f;     // 여기서 더 넓히지 않음
        public const float MaxExtraDeg = 12.75f; // S자라 13 km/h에서 +10°(58 → 68°), 16 km/h에서 +12.75°
        public const float HoldKmh = 0.3f;    // 지금 기준 속도에서 이만큼 넘게 벗어날 때만 따라감(추정값 흔들림에 화면이 숨 쉬지 않게)
        public const float SmoothSec = 0.8f;  // SmoothDamp 시간: 바뀐 속도를 2초쯤에 걸쳐 따라감(러닝머신 속도도 몇 초에 걸쳐 바뀜)

        // 속도에 따라 더할 시야각(도). 6 km/h 이하 0, 16 km/h 이상 MaxExtraDeg, 사이는 S자(smoothstep)
        public static float ExtraDeg(float kmh)
        {
            if (float.IsNaN(kmh) || float.IsInfinity(kmh)) return 0f;
            float t = Mathf.Clamp01((kmh - StartKmh) / (FullKmh - StartKmh));
            return MaxExtraDeg * t * t * (3f - 2f * t);
        }

        public static float TargetFov(float baseFov, float kmh) => baseFov + ExtraDeg(kmh);

        // 따라갈 기준 속도: 지금 기준에서 HoldKmh 넘게 벗어났을 때만 새 값
        public static float Hold(float held, float kmh)
        {
            if (float.IsNaN(kmh) || float.IsInfinity(kmh)) return held;
            return Mathf.Abs(kmh - held) > HoldKmh + 1e-4f ? kmh : held; // float 오차(10.3f − 10 = 0.3000002)로 경계가 어긋나지 않게
        }

        // 시야각을 넓혀도 구도는 그대로: 아바타 크기·화면 속 아바타 자리·지평선 높이를 장면 시야각 때와 같게 하는
        // 카메라 뒤 거리·높이·바라보는 점 높이. 평지 기준(경사에서는 FollowCamera가 길 높이를 따라감).
        // 거리·높이를 같은 비율로만 줄이면 내려다보는 각이 얕아져 아바타가 화면 위로 오르고 지평선이 내려옴(에디터 캡처로 확인)
        public struct Rig { public float Distance, Height, LookHeight; }

        public const float PivotHeight = 1f; // 화면 자리를 맞출 아바타 몸통 높이(m, 발 0·머리 꼭대기 약 1.8 m)

        // seen = 장면 시야각에서의 카메라(FollowCamera 인스펙터 값). lookAhead = 바라보는 점이 아바타 앞 몇 m인지(바뀌지 않음)
        public static Rig Frame(float baseFov, float fov, Rig seen, float lookAhead)
        {
            float distance = seen.Distance, height = seen.Height, lookHeight = seen.LookHeight;
            float tb = Mathf.Tan(baseFov * 0.5f * Mathf.Deg2Rad), tf = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            if (tb < 1e-4f || tf < 1e-4f || distance < 1e-3f || Mathf.Abs(tf - tb) < 1e-6f) return seen;
            float s = tf / tb;
            float pitch = Mathf.Atan2(height - lookHeight, distance + lookAhead);       // 내려다보는 각
            float toBody = Mathf.Atan2(height - PivotHeight, distance);                 // 아바타 몸까지 내려다보는 각
            float pitch2 = Mathf.Atan(Mathf.Tan(pitch) * s);                            // 지평선이 화면 같은 자리: tan(각)/tan(시야각/2) 그대로
            float toBody2 = pitch2 + Mathf.Atan(Mathf.Tan(toBody - pitch) * s);        // 아바타가 화면 같은 자리
            float r = Mathf.Sqrt(distance * distance + (height - PivotHeight) * (height - PivotHeight)) / s; // 같은 크기
            float d2 = r * Mathf.Cos(toBody2), h2 = PivotHeight + r * Mathf.Sin(toBody2);
            return new Rig { Distance = d2, Height = h2, LookHeight = h2 - (d2 + lookAhead) * Mathf.Tan(pitch2) };
        }
    }
}
