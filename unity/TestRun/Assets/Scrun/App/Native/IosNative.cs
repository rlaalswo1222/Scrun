using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Scrun.App
{
    // 아이폰 진짜 구현. 실제 일은 Swift(Assets/Plugins/iOS/Scrun*.swift)가 하고, 여기서는 이름·JSON만 오간다.
    // 통로(INativeChannel)만 바꿔 끼우면 에디터 테스트에서도 같은 코드가 돈다(IosNativeTests).
    // 이름·값 문자열은 Swift ScrunBridge.swift와 짝이다. 바꾸면 양쪽을 같이 고친다.
    internal sealed class IosNative : IPermissions, IHeadphones, ISecureStore, IKakaoLogin, ICamera, IDeviceStatus, IShare, INotifications, ILocation
    {
        readonly NativeBridge bridge;

        public event Action<PermissionKind, PermissionStatus> Changed;
        event Action<HeadphoneStatus> headphonesChanged;
        int headphoneWatchers;

        // 구독자가 있는 동안에만 Swift가 에어팟 모션 연결을 지켜본다(모션 업데이트를 켜 둠 = 배터리, ADR-0009)
        event Action<HeadphoneStatus> IHeadphones.Changed
        {
            add
            {
                if (value == null) return;
                headphonesChanged += value;
                if (++headphoneWatchers == 1) Watch(true);
            }
            remove
            {
                if (value == null || headphonesChanged == null) return;
                int before = headphonesChanged.GetInvocationList().Length;
                headphonesChanged -= value;
                int after = headphonesChanged?.GetInvocationList().Length ?? 0;
                if (after == before) return; // 구독한 적 없는 것을 빼려 함
                if (--headphoneWatchers == 0) Watch(false);
            }
        }

        public IosNative(NativeBridge bridge)
        {
            this.bridge = bridge;
            bridge.Event += OnEvent;
        }

        // ---- IPermissions ----

        public PermissionStatus GetStatus(PermissionKind kind) =>
            ParseStatus((string)bridge.Query("permissions.status", new { kind = KindName(kind) }));

        public async Awaitable<PermissionStatus> RequestAsync(PermissionKind kind) =>
            ParseStatus((string)await bridge.CallAsync("permissions.request", new { kind = KindName(kind) }));

        public void OpenSettings() => bridge.Query("app.openSettings");

        // ---- IHeadphones ----

        // 구독(+=)이 예외를 던지면 화면 코드가 깨지므로 실패는 로그만(그 경우 에어팟도 ConnectedNoMotion으로 보임)
        void Watch(bool on)
        {
            try
            {
                bridge.Query("headphones.watch", new { on });
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        public HeadphoneStatus Status => ParseHeadphones((string)HeadphonesNow()["status"]);
        public string DeviceName => (string)HeadphonesNow()["name"];

        JToken HeadphonesNow() => bridge.Query("headphones.status");

        // ---- 폰 상태(계획 0039): 발열은 Swift ProcessInfo.thermalState, 배터리는 Unity ----
        public ThermalLevel Thermal => ParseThermal((string)bridge.Query("device.thermal"));
        public float BatteryLevel => UnityBattery.Level;
        public bool Charging => UnityBattery.Charging;

        internal static ThermalLevel ParseThermal(string s) => s switch
        {
            "fair" => ThermalLevel.Fair,
            "serious" => ThermalLevel.Serious,
            "critical" => ThermalLevel.Critical,
            _ => ThermalLevel.Nominal,
        };

        // ---- ISecureStore (키체인) ----

        public string Get(string key) => (string)bridge.Query("secure.get", new { key });
        public void Set(string key, string value) => bridge.Query("secure.set", new { key, value });
        public void Delete(string key) => bridge.Query("secure.delete", new { key });

        // ---- IKakaoLogin ----

        // 카카오 access 토큰, 사용자가 취소하면 null(Swift가 null을 줌)
        public async Awaitable<string> LoginAsync() => (string)await bridge.CallAsync("kakao.login");

        // ---- ICamera (계기판 촬영 E-03, 계획 0033) ----

        public async Awaitable<CameraShot> ShootAsync(CameraShootOptions options = null)
        {
            options ??= new CameraShootOptions();
            var v = await bridge.CallAsync("camera.shoot", new
            {
                timeLimitSec = options.TimeLimitSec,
                guideLabel = options.GuideLabel,
                hint = options.Hint,
                biases = options.ExposureBiases,
                maxSide = options.MaxSide,
            });
            return ParseShot(v);
        }

        // Swift는 자기 카메라 폴더 안의 파일만 지운다
        public void Discard(CameraShot shot)
        {
            var paths = shot?.Photos.Where(p => !string.IsNullOrEmpty(p?.Path)).Select(p => p.Path).ToArray();
            if (paths == null || paths.Length == 0) return;
            bridge.Query("camera.discard", new { paths });
        }

        // ---- IShare (내 친구 코드, 계획 0044) ----

        // UIPasteboard는 Unity가 이미 잇는다(systemCopyBuffer)
        public void Copy(string text) => GUIUtility.systemCopyBuffer = text ?? "";

        // 공유 시트가 닫히면 Swift가 보냈는지(true)·취소(false)를 줌
        public async Awaitable<bool> ShareTextAsync(string text) =>
            (bool?)await bridge.CallAsync("app.share", new { text = text ?? "" }) ?? false;

        // ---- INotifications (주간 목표 리마인더, 계획 0079) ----

        // Swift는 ids를 지우고 notices를 폰 시계의 그 날짜·시각으로 예약(달력 트리거, 시간대 없음)
        public void Replace(IReadOnlyCollection<string> ids, IReadOnlyList<LocalNotice> notices)
        {
            bridge.Query("notify.replace", new
            {
                ids,
                items = notices.Select(n => new
                {
                    id = n.Id, title = n.Title, body = n.Body,
                    year = n.At.Year, month = n.At.Month, day = n.At.Day, hour = n.At.Hour, minute = n.At.Minute,
                }).ToArray(),
            });
        }

        // ---- ILocation (헬스장 구분, 계획 0115). 좌표는 C#에서 폰에만 저장(GymPlaces) ----

        public LocationAccess Access => ParseAccess((string)bridge.Query("location.access"));

        public async Awaitable<LocationAccess> RequestAsync() =>
            ParseAccess((string)await bridge.CallAsync("location.request"));

        // {"lat": 37.5, "lon": 127.0, "acc": 35.0} 또는 null(못 얻음)
        public async Awaitable<LocationFix> FixAsync(float timeoutSec) =>
            ParseFix(await bridge.CallAsync("location.fix", new { timeoutSec }));

        internal static LocationAccess ParseAccess(string s) => s switch
        {
            "notDetermined" => LocationAccess.NotDetermined,
            "granted" => LocationAccess.Granted,
            "approximate" => LocationAccess.Approximate,
            "denied" => LocationAccess.Denied,
            _ => throw new NativeException("모르는 위치 권한: " + s),
        };

        internal static LocationFix ParseFix(JToken v)
        {
            if (v == null || v.Type == JTokenType.Null) return null;
            if (v is not JObject o || o["lat"] == null || o["lon"] == null || o["acc"] == null)
                throw new NativeException("위치 답 모양이 다릅니다: " + v);
            return new LocationFix((double)o["lat"], (double)o["lon"], (float)o["acc"]);
        }

        // ---- 이벤트 ----

        void OnEvent(string name, JObject e)
        {
            switch (name)
            {
                case "permission":
                    Changed?.Invoke(ParseKind((string)e["kind"]), ParseStatus((string)e["status"]));
                    break;
                case "headphones":
                    headphonesChanged?.Invoke(ParseHeadphones((string)e["status"]));
                    break;
                default:
                    Debug.LogWarning("[Native] 모르는 이벤트: " + name);
                    break;
            }
        }

        // ---- 이름 ↔ 값 ----

        internal static string KindName(PermissionKind k) => k switch
        {
            PermissionKind.Motion => "motion",
            PermissionKind.Camera => "camera",
            PermissionKind.HeadphoneMotion => "headphoneMotion",
            PermissionKind.Notifications => "notifications",
            _ => throw new ArgumentOutOfRangeException(nameof(k), k, null),
        };

        internal static PermissionKind ParseKind(string s) => s switch
        {
            "motion" => PermissionKind.Motion,
            "camera" => PermissionKind.Camera,
            "headphoneMotion" => PermissionKind.HeadphoneMotion,
            "notifications" => PermissionKind.Notifications,
            _ => throw new NativeException("모르는 권한 이름: " + s),
        };

        internal static PermissionStatus ParseStatus(string s) => s switch
        {
            "notDetermined" => PermissionStatus.NotDetermined,
            "granted" => PermissionStatus.Granted,
            "denied" => PermissionStatus.Denied,
            "restricted" => PermissionStatus.Restricted,
            _ => throw new NativeException("모르는 권한 상태: " + s),
        };

        // {"outcome": "taken", "photos": [{"path": "...", "bias": -1.5}, ...]}
        internal static CameraShot ParseShot(JToken v)
        {
            if (v is not JObject o) throw new NativeException("카메라 답 모양이 다릅니다: " + v);
            var shot = new CameraShot { Outcome = ParseOutcome((string)o["outcome"]) };
            if (o["photos"] is JArray photos)
                foreach (var p in photos)
                    shot.Photos.Add(new CameraPhoto { Path = (string)p["path"], ExposureBias = (float?)p["bias"] ?? 0f });
            if (shot.Outcome == CameraOutcome.Taken && shot.Photos.Count == 0)
                throw new NativeException("찍었다는데 사진이 없습니다.");
            return shot;
        }

        internal static CameraOutcome ParseOutcome(string s) => s switch
        {
            "taken" => CameraOutcome.Taken,
            "cancelled" => CameraOutcome.Cancelled,
            "timedOut" => CameraOutcome.TimedOut,
            "noPermission" => CameraOutcome.NoPermission,
            "unavailable" => CameraOutcome.Unavailable,
            _ => throw new NativeException("모르는 촬영 결과: " + s),
        };

        internal static HeadphoneStatus ParseHeadphones(string s) => s switch
        {
            "notConnected" => HeadphoneStatus.NotConnected,
            "connectedNoMotion" => HeadphoneStatus.ConnectedNoMotion,
            "connected" => HeadphoneStatus.Connected,
            _ => throw new NativeException("모르는 이어폰 상태: " + s),
        };
    }
}
