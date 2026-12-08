using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Scrun.App.Tests
{
    // 계획 0111: 배터리 측정용 "걸음 없이 9 km/h". 개발 빌드만, 앱을 다시 켜면 꺼짐, 끝낼 때 "안 올림" 안내
    public class BatteryTestRunTests
    {
        string savedUnlock;

        [SetUp]
        public void SetUp()
        {
            savedUnlock = PlayerPrefs.HasKey(HudMode.UnlockKey) ? PlayerPrefs.GetString(HudMode.UnlockKey) : null;
            BatteryTestRun.Set(false);
        }

        [TearDown]
        public void TearDown()
        {
            BatteryTestRun.Set(false);   // 에디터는 도메인 리로드를 꺼 둬서 정적 값이 다음 Play로 넘어감 → 꼭 끔
            BatteryTestRun.DebugBuildOverride = null;
            HudMode.DebugBuildOverride = null;
            if (savedUnlock != null) PlayerPrefs.SetString(HudMode.UnlockKey, savedUnlock);
            else PlayerPrefs.DeleteKey(HudMode.UnlockKey);
            PlayerPrefs.Save();
        }

        [Test]
        public void 출시_빌드에선_켜도_꺼진_것으로()
        {
            BatteryTestRun.DebugBuildOverride = false;
            BatteryTestRun.Set(true);
            Assert.IsFalse(BatteryTestRun.On);
            BatteryTestRun.DebugBuildOverride = true;
            Assert.IsTrue(BatteryTestRun.On);
        }

        [Test]
        public void 개발_빌드_설정에_스위치가_있고_누르면_켜진다()
        {
            BatteryTestRun.DebugBuildOverride = true;
            HudMode.DebugBuildOverride = true;
            var s = new SettingsScreen();
            s.Create(null);
            var row = s.Root.Q<Button>("battery-test");
            Assert.IsNotNull(row);
            Assert.IsFalse(row.Q("switch").ClassListContains("my-switch--on"), "기본은 꺼짐");
            s.SetBatteryTest(true);   // 패널에 안 붙은 버튼은 눌림 이벤트가 안 와서 직접(HudModeTests와 같게)
            Assert.IsTrue(row.Q("switch").ClassListContains("my-switch--on"));
            Assert.IsTrue(BatteryTestRun.On);
            Assert.IsTrue(row.ClassListContains("my-row--last"), "개발자 묶음 마지막 줄");
        }

        [Test]
        public void 출시_빌드는_개발자_묶음을_열어도_스위치가_없다()
        {
            BatteryTestRun.DebugBuildOverride = false;
            HudMode.DebugBuildOverride = false;
            HudMode.UnlockGroup();
            var s = new SettingsScreen();
            s.Create(null);
            Assert.IsNotNull(s.Root.Q<Button>("hud-dev"), "개발용 화면 스위치는 그대로");
            Assert.IsNull(s.Root.Q<Button>("battery-test"));
        }

        [Test]
        public void 끝낼_때_안_올렸다고_알린다()
        {
            StringAssert.Contains("올리지 않았어요", RunEndText.Saving(RunSaveState.TestOnly));
        }
    }
}
