using UnityEngine;

namespace Scrun.App
{
    // 달리기 HUD "시연용 / 개발용"(계획 0102). 개발용 = 위 가운데 개발 상자(0.1 단위 속도·속도 방식·왕복 지연).
    // 설정 "개발자" 묶음의 스위치로 바꾸고 이 폰에 저장. 값이 없으면 빌드 기본(개발 빌드 = 개발용, 출시 빌드 = 시연용).
    // 출시 빌드는 설정의 "앱 버전" 줄을 7번 눌러야 묶음이 보임(스토어 사용자에겐 안 보이게).
    // 판단은 순수 함수(ShowsDev·ShowsDevGroup)라 EditMode 테스트에서 빌드 종류를 바꿔 확인
    public static class HudMode
    {
        internal const string DevKey = "Scrun.HudDev";              // "1" 개발용, "0" 시연용, 없으면 빌드 기본
        internal const string UnlockKey = "Scrun.DevGroupUnlocked"; // "1"이면 출시 빌드에서도 개발자 묶음을 보임

        public static bool ShowsDev(bool isDebugBuild, bool? saved) => saved ?? isDebugBuild;

        public static bool ShowsDevGroup(bool isDebugBuild, bool unlocked) => isDebugBuild || unlocked;

        // 개발 상자의 "표시" 버튼: 누른 시각을 남기는 RunEventLog가 개발 빌드에서만 파일을 써서, 출시 빌드에서 개발용을 켜도 숨김
        public static bool ShowsMarkButton(bool isDebugBuild, bool dev) => dev && isDebugBuild;

        // 테스트가 출시 빌드를 흉내 낼 때만(에디터는 늘 개발 빌드)
        internal static bool? DebugBuildOverride;
        static bool IsDebugBuild => DebugBuildOverride ?? Debug.isDebugBuild;

        // 지금 이 폰에서 달리기 화면이 개발용인지
        public static bool Dev => ShowsDev(IsDebugBuild, Saved);

        public static bool GroupShown => ShowsDevGroup(IsDebugBuild, PlayerPrefs.GetString(UnlockKey, "") == "1");

        // dev = 이번 달리기에 정한 개발용 여부(RunHudView가 시작할 때 한 번 읽은 값)
        public static bool MarkButtonShown(bool dev) => ShowsMarkButton(IsDebugBuild, dev);

        static bool? Saved
        {
            get
            {
                var v = PlayerPrefs.GetString(DevKey, "");
                return v == "1" ? true : v == "0" ? false : (bool?)null;
            }
        }

        public static void SetDev(bool on)
        {
            PlayerPrefs.SetString(DevKey, on ? "1" : "0");
            PlayerPrefs.Save();
        }

        public static void UnlockGroup()
        {
            PlayerPrefs.SetString(UnlockKey, "1");
            PlayerPrefs.Save();
        }
    }

    // "앱 버전" 줄 연속 7번 누르기(안드로이드 개발자 옵션과 같은 방식). 누름 사이가 Gap초를 넘으면 처음부터
    public sealed class TapUnlock
    {
        public const int Needed = 7;
        public const float Gap = 1.5f;

        int count;
        float last = float.NegativeInfinity;

        public int Count => count;

        // 이번 누름으로 처음 Needed번이 채워졌으면 true(한 번만)
        public bool Tap(float now)
        {
            if (count >= Needed) return false;
            count = now - last > Gap ? 1 : count + 1;
            last = now;
            return count == Needed;
        }
    }
}
