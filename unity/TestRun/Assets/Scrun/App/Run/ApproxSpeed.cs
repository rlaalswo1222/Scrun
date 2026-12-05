using System;

namespace Scrun.App
{
    // 달리는 중 보이는 속도는 1 km/h 단위 어림 "약 9 km/h"(계획 0101). 추정 오차(실측 중앙 약 0.5·최대 1.28 km/h, docs/speed)보다
    // 정확해 보이지 않게 하고, 정확한 값은 계기판에 맡김. 숫자 고르기는 내 HUD 카드·다른 러너 이름표·러너 카드가 같이 씀.
    // 멈춤 표기만 다름: 내 카드 칸은 "0 km/h"(거리·시간 옆 숫자 칸이라), 이름표·러너 카드는 "멈춤"(계획 0101 3번)
    public static class ApproxSpeed
    {
        // 지금 보이는 값에서 이만큼 넘게 벗어날 때만 바꿈: 9.5 근처에서 9·10을 오가며 깜빡이지 않게(가설, 프로토 v4와 같은 값)
        public const float HoldKmh = 0.6f;
        public const float EverySec = 1f; // 1초에 한 번만 바꿈(초당 2번 오는 값이 매번 바뀌면 떨려 보임)

        // 다음에 보일 정수 km/h. 멈춤(달리지 않음·값 없음·아바타가 서는 문턱 아래)이면 null
        public static int? Next(int? shown, float kmh, bool running)
        {
            if (!running || float.IsNaN(kmh) || float.IsInfinity(kmh) || kmh < RunnerGait.StopKmh) return null;
            if (shown is int s && Math.Abs(kmh - s) <= HoldKmh + 1e-4f) return s; // float 오차(10 − 9.4f = 0.6000004)로 경계가 어긋나지 않게
            return Math.Max(1, (int)Math.Round(kmh, MidpointRounding.AwayFromZero)); // 움직이는데 "0"은 아님
        }

        public const string Prefix = "약";
        public const string StoppedText = "멈춤";

        // 이름표·러너 카드 한 줄: "약 9 km/h", 멈추면 "멈춤"
        public static string Text(int? kmh) => kmh is int k ? $"{Prefix} {k} km/h" : StoppedText;
    }

    // 한 사람의 보이는 어림 속도와 다음에 바꿀 시각. 사람마다 한 곳에서만 갱신하고 이름표·카드는 읽기만(둘이 다른 숫자를 보이지 않게, 리뷰)
    public sealed class ApproxSpeedTracker
    {
        float nextAt = float.NegativeInfinity;

        public int? Kmh { get; private set; }

        // 1초가 지났으면 새 값으로. 바뀌었으면 true
        public bool Update(float kmh, bool running, float now)
        {
            if (now < nextAt) return false;
            nextAt = now + ApproxSpeed.EverySec;
            int? next = ApproxSpeed.Next(Kmh, kmh, running);
            if (next == Kmh) return false;
            Kmh = next;
            return true;
        }
    }
}
