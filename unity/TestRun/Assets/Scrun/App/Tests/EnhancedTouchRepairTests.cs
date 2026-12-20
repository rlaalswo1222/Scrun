using System.Reflection;
using NUnit.Framework;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using ETouch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace Scrun.App.Tests
{
    // 계획 0093 1번: App UI가 EnhancedTouch를 켠 뒤 Input System이 터치 상태를 지운 순서(아이폰에서 오류 난 순서)를 에디터에서 만들고 고쳐지는지
    public class EnhancedTouchRepairTests
    {
        [Test]
        public void RepairTargetsExistInThisInputSystem()
        {
            Assert.IsTrue(EnhancedTouchRepair.TargetsFound(), "Input System을 올리면 고칠 대상 이름이 바뀌었는지 확인"); // 찾기만(에디터 연결은 안 뗌)
        }

        [Test]
        public void RepairsWipedStateWithOneSubscription()
        {
            Assume.That(!EnhancedTouchSupport.enabled, "다른 곳이 켜 둔 상태면 이 시험은 못 함");
            Touchscreen screen = null;
            try
            {
                EnhancedTouchSupport.Enable();                         // App UI가 먼저(SubsystemRegistration)
                typeof(ETouch).GetMethod("InitializeGlobalTouchState", BindingFlags.Static | BindingFlags.NonPublic)
                    .Invoke(null, null);                               // Input System이 뒤에 같은 단계에서 상태를 지움
                Assert.IsFalse(EnhancedTouchSupport.enabled, "지워진 상태(켠 횟수 0, 연결만 남음)");

                Assert.IsTrue(EnhancedTouchRepair.Repair(shouldBeOn: true));
                Assert.IsTrue(EnhancedTouchSupport.enabled);

                screen = InputSystem.AddDevice<Touchscreen>();         // 고치기 전이면 여기서 예외("not a valid update mask")
                int expected = 0; // 에디터엔 터치스크린이 이미 있을 수 있음(시뮬레이터) → 지금 있는 것 모두
                foreach (var d in InputSystem.devices)
                    if (d is Touchscreen t) expected += t.touches.Count;
                Assert.AreEqual(expected, ETouch.fingers.Count, "연결이 하나뿐(두 번 붙으면 손가락이 두 배)");

                Assert.IsFalse(EnhancedTouchRepair.Repair(shouldBeOn: true), "이미 맞는 상태면 그대로");
            }
            finally
            {
                if (screen != null) InputSystem.RemoveDevice(screen);
                EnhancedTouchSupport.Disable();
                EnhancedTouchRepair.RemoveStaleHooks();
            }
        }
    }
}
