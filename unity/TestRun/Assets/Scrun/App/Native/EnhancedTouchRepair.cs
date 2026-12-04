using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;

namespace Scrun.App
{
    // 앱을 켤 때마다 나던 "'InputUpdateType.None' is not a valid update mask"(아이폰 12/04, 계획 0093 1번) 고치기.
    // 원인(패키지 코드로 확인): 계기판 OCR용 com.unity.ai.inference 2.6.1이 끌고 온 com.unity.dt.app-ui 2.2.4가 SubsystemRegistration에서
    // 모바일이면 EnhancedTouchSupport.Enable()(AppUI.RunInitializeInPlayer → AppUIInput.Initialize). Input System 1.20.1도 같은 단계에서
    // Touch.InitializeGlobalTouchState()로 터치 전역 상태를 새로 만든다. 같은 단계라 순서가 안 정해져, App UI가 먼저면 켠 횟수·updateMask가
    // 지워지고 onDeviceChange 연결만 남음 → BeforeSceneLoad 첫 갱신에서 터치스크린이 붙을 때 Finger 생성자에서 예외.
    // 고침: 두 초기화가 끝나고 장치가 붙기 전(AfterAssembliesLoaded)에, 켜져 있어야 하는데 지워진 상태면 남은 연결을 떼고 다시 켠다.
    // 순서가 맞았던 실행(이미 켜짐)은 그대로. 우리 코드는 EnhancedTouch를 안 쓰고 App UI 핀치만 씀
    public static class EnhancedTouchRepair
    {
        const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

#if !UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        static void OnLoad() => Repair(Application.isMobilePlatform);
#endif

        // shouldBeOn: App UI가 켜려 한 환경(모바일)인지. 돌려주는 값 = 남은 연결을 뗐는지(모바일이 아니면 떼기만 하고 다시 켜진 않음)
        internal static bool Repair(bool shouldBeOn)
        {
            if (EnhancedTouchSupport.enabled) return false; // 순서가 맞았음(Input System이 먼저 지우고 App UI가 뒤에 켬)
            if (!RemoveStaleHooks()) return false;           // 패키지가 바뀌어 고칠 대상을 못 찾음(TargetsFound 테스트가 잡음)
            if (shouldBeOn) EnhancedTouchSupport.Enable();
            return true;
        }

        // EnhancedTouchSupport.Enable이 붙이는 세 연결의 대상(Input System 1.20.1 내부 이름). 하나라도 없으면 false
        internal static bool TargetsFound() => FindTargets(out _, out _, out _);

        static bool FindTargets(out MethodInfo onDevice, out MethodInfo onSettings, out MethodInfo beginUpdate)
        {
            onDevice = typeof(EnhancedTouchSupport).GetMethod("OnDeviceChange", Static);
            onSettings = typeof(EnhancedTouchSupport).GetMethod("OnSettingsChange", Static);
            beginUpdate = typeof(UnityEngine.InputSystem.EnhancedTouch.Touch).GetMethod("BeginUpdate", Static);
            return onDevice != null && onSettings != null && beginUpdate != null;
        }

        // 세 연결을 뗀다(없으면 아무 일 없음, 정적 메서드 대리자라 같은 메서드면 같은 것으로 봄). 대상을 다 찾았는지 돌려줌
        internal static bool RemoveStaleHooks()
        {
            if (!FindTargets(out var onDevice, out var onSettings, out var beginUpdate)) return false;
            InputSystem.onDeviceChange -= (Action<InputDevice, InputDeviceChange>)Delegate.CreateDelegate(typeof(Action<InputDevice, InputDeviceChange>), onDevice);
            InputSystem.onSettingsChange -= (Action)Delegate.CreateDelegate(typeof(Action), onSettings);
            InputSystem.onBeforeUpdate -= (Action)Delegate.CreateDelegate(typeof(Action), beginUpdate);
            return true;
        }
    }
}
