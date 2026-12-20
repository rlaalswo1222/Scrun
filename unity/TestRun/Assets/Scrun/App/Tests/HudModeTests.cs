using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Scrun.App.Tests
{
    // 계획 0102: 설정의 "개발용 달리기 화면" 스위치, 출시 빌드는 "앱 버전" 7번 뒤에 개발자 묶음
    public class HudModeTests
    {
        // 개발자가 에디터에서 정해 둔 값(테스트가 지우지 않게 되돌림, IosSpeedSensorTests와 같은 방식)
        string savedDev, savedUnlock;

        [SetUp]
        public void SetUp()
        {
            savedDev = PlayerPrefs.HasKey(HudMode.DevKey) ? PlayerPrefs.GetString(HudMode.DevKey) : null;
            savedUnlock = PlayerPrefs.HasKey(HudMode.UnlockKey) ? PlayerPrefs.GetString(HudMode.UnlockKey) : null;
            PlayerPrefs.DeleteKey(HudMode.DevKey);
            PlayerPrefs.DeleteKey(HudMode.UnlockKey);
        }

        [TearDown]
        public void TearDown()
        {
            HudMode.DebugBuildOverride = null;
            Restore(HudMode.DevKey, savedDev);
            Restore(HudMode.UnlockKey, savedUnlock);
            PlayerPrefs.Save();
        }

        static void Restore(string key, string value)
        {
            if (value != null) PlayerPrefs.SetString(key, value);
            else PlayerPrefs.DeleteKey(key);
        }

        [Test]
        public void SavedChoiceWinsOverTheBuildDefault()
        {
            Assert.IsTrue(HudMode.ShowsDev(isDebugBuild: true, saved: null), "개발 빌드 기본 = 개발용(지금 동작 그대로)");
            Assert.IsFalse(HudMode.ShowsDev(isDebugBuild: false, saved: null), "출시 빌드 기본 = 시연용");
            Assert.IsFalse(HudMode.ShowsDev(isDebugBuild: true, saved: false), "개발 빌드에서도 시연용으로 바꿀 수 있음");
            Assert.IsTrue(HudMode.ShowsDev(isDebugBuild: false, saved: true), "출시 빌드에서도 개발용으로 바꿀 수 있음");
            Assert.IsTrue(HudMode.ShowsDev(isDebugBuild: true, saved: true));
            Assert.IsFalse(HudMode.ShowsDev(isDebugBuild: false, saved: false));
        }

        [Test]
        public void MarkButtonOnlyInDebugBuildWithDevHud()
        {
            Assert.IsTrue(HudMode.ShowsMarkButton(isDebugBuild: true, dev: true));
            Assert.IsFalse(HudMode.ShowsMarkButton(isDebugBuild: true, dev: false), "시연용이면 개발 상자째 없음");
            Assert.IsFalse(HudMode.ShowsMarkButton(isDebugBuild: false, dev: true), "출시 빌드는 눌러도 남는 기록이 없어 숨김");
        }

        [Test]
        public void DevGroupIsHiddenInReleaseUntilUnlocked()
        {
            Assert.IsTrue(HudMode.ShowsDevGroup(isDebugBuild: true, unlocked: false));
            Assert.IsFalse(HudMode.ShowsDevGroup(isDebugBuild: false, unlocked: false));
            Assert.IsTrue(HudMode.ShowsDevGroup(isDebugBuild: false, unlocked: true));
        }

        [Test]
        public void SevenQuickTapsUnlockOnce()
        {
            var t = new TapUnlock();
            for (int i = 0; i < 6; i++) Assert.IsFalse(t.Tap(i * 0.5f));
            Assert.IsTrue(t.Tap(3.0f), "7번째");
            Assert.IsFalse(t.Tap(3.2f), "한 번만");
        }

        [Test]
        public void SlowTapStartsOver()
        {
            var t = new TapUnlock();
            for (int i = 0; i < 6; i++) t.Tap(i * 0.5f);
            Assert.IsFalse(t.Tap(2.5f + TapUnlock.Gap + 0.1f), "사이가 길면 처음부터");
            Assert.AreEqual(1, t.Count);
        }

        [Test]
        public void SwitchSavesTheChoice()
        {
            HudMode.DebugBuildOverride = true;
            var s = new SettingsScreen();
            s.Create(null);
            var row = s.Root.Q<Button>("hud-dev");
            Assert.IsTrue(row.Q("switch").ClassListContains("my-switch--on"), "개발 빌드 기본은 켜짐");
            s.SetHudDev(false); // 패널에 안 붙은 버튼은 눌림 이벤트가 안 와서 줄이 부르는 함수를 직접
            Assert.IsFalse(row.Q("switch").ClassListContains("my-switch--on"));
            Assert.IsFalse(HudMode.Dev, "이 폰에 저장 → 다음 달리기부터 시연용");
            s.SetHudDev(true);
            Assert.IsTrue(HudMode.Dev);
        }

        [Test]
        public void ReleaseBuildShowsDevGroupAfterSevenVersionTaps()
        {
            HudMode.DebugBuildOverride = false;
            var s = new SettingsScreen();
            s.Create(null);
            Assert.IsNotNull(s.Root.Q<Button>("app-version"), "앱 버전 줄");
            var section = s.Root.Q("dev-section");
            Assert.IsFalse(section.IsVisible(), "출시 빌드는 처음에 숨김");
            for (int i = 0; i < 6; i++) s.TapVersion();
            Assert.IsFalse(section.IsVisible());
            s.TapVersion();
            Assert.IsTrue(section.IsVisible(), "7번째에 나타남");
            Assert.IsTrue(HudMode.GroupShown, "기억함(다음에 설정을 열어도 보임)");
            Assert.IsFalse(HudMode.Dev, "묶음이 보여도 화면은 시연용 그대로(스위치를 켜야 개발용)");
        }
    }
}
