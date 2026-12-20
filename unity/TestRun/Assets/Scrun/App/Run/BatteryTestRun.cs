using UnityEngine;

namespace Scrun.App
{
    // 배터리 측정용 "걸음 없이 9 km/h"(계획 0111, 개발 빌드만). 책상에 폰을 둔 채 아바타가 루프 5구간을 돌게 해
    // 화면 부담을 실제 달리기와 비슷하게 만든다. 센서는 그대로 켜고 읽음(센서·속도 계산 부담도 같게), 아바타 속도만 이 값.
    // 이 달리기는 서버에 안 올리고 폰에도 안 남김(가짜 9 km가 계정 기록·경험치·친구 피드에 가지 않게, MapScreen).
    // 앱을 껐다 켜면 꺼짐(저장 안 함): 켜 둔 걸 잊고 진짜 달리기를 하는 일이 없게. 켤 곳은 설정 "개발자" 묶음
    public static class BatteryTestRun
    {
        public const float Kmh = 9f;

        // 테스트가 출시 빌드를 흉내 낼 때만(에디터는 늘 개발 빌드)
        internal static bool? DebugBuildOverride;
        static bool on;

        public static bool Available => DebugBuildOverride ?? Debug.isDebugBuild;
        public static bool On => on && Available;

        public static void Set(bool value) => on = value;

        // 에디터는 도메인 리로드를 꺼 둬서 정적 값이 다음 Play로 넘어감 → Play마다 꺼서 "앱을 다시 켜면 꺼짐"과 같게(리뷰)
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnLaunch() => on = false;
    }
}
