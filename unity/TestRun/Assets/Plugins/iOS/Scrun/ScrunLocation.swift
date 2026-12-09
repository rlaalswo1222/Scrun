import CoreLocation
import Foundation

// 헬스장 구분용 위치(계획 0115). C# IosNative의 ILocation과 짝(이름·값 문자열을 같이 고친다).
// 좌표는 C#이 폰에만 저장하고 서버로 보내지 않는다(GymPlaces.cs). 권한은 "앱을 사용하는 동안"만
// (Info.plist NSLocationWhenInUseUsageDescription, IosPostprocess.cs). 위치는 한 번 얻으면 바로 끈다(배터리).
// 모든 상태는 메인 스레드에서만 만진다(ScrunBridge가 메인으로 넘겨 부름).
final class ScrunLocation: NSObject, CLLocationManagerDelegate {
    static let shared = ScrunLocation()

    // 이만큼 정확하면 시간 제한 전에 바로 답한다(m). 그보다 나쁘면 시간 끝까지 더 나은 값을 기다림
    private static let goodEnough: CLLocationAccuracy = 50
    // 이보다 오래된 위치는 쓰지 않는다(초). 다른 헬스장에서 얻어 둔 값이 남아 있을 수 있음
    private static let maxAge: TimeInterval = 120

    private let manager = CLLocationManager()
    private var authWaiters: [(String) -> Void] = []
    private var fixWaiters: [(Any?) -> Void] = []
    private var best: CLLocation?
    private var generation = 0 // 시간 제한 타이머가 앞 요청의 것이면 무시

    private override init() {
        super.init()
        manager.delegate = self
        manager.desiredAccuracy = kCLLocationAccuracyNearestTenMeters
    }

    // C# LocationAccess 이름: notDetermined / granted / approximate / denied
    func access() -> String {
        switch manager.authorizationStatus {
        case .notDetermined: return "notDetermined"
        case .authorizedWhenInUse, .authorizedAlways:
            // "정확한 위치"를 끄면 수 km 단위라 가까운 헬스장끼리 못 가림 → C#이 장소 모름으로 다룸
            return manager.accuracyAuthorization == .fullAccuracy ? "granted" : "approximate"
        case .denied, .restricted: return "denied"
        @unknown default: return "denied"
        }
    }

    // 안 물어봤으면 시스템 팝업, 답이 오면(locationManagerDidChangeAuthorization) 그 상태. 이미 정해졌으면 바로
    func request(_ done: @escaping (String) -> Void) {
        guard manager.authorizationStatus == .notDetermined else {
            done(access())
            return
        }
        authWaiters.append(done)
        if authWaiters.count == 1 { manager.requestWhenInUseAuthorization() }
    }

    func locationManagerDidChangeAuthorization(_ m: CLLocationManager) {
        // 만들 때도 한 번 불린다(notDetermined). 팝업에 답했을 때만 기다리던 요청을 끝냄
        guard m.authorizationStatus != .notDetermined, !authWaiters.isEmpty else { return }
        let s = access()
        let waiting = authWaiters
        authWaiters = []
        for w in waiting { w(s) }
    }

    // 지금 위치 한 번: {"lat", "lon", "acc"} 또는 nil(권한 없음·시간 안에 못 얻음)
    func fix(timeout: TimeInterval, _ done: @escaping (Any?) -> Void) {
        let s = access()
        guard s == "granted" || s == "approximate" else {
            done(nil)
            return
        }
        if let l = manager.location, Self.fresh(l), l.horizontalAccuracy <= Self.goodEnough {
            done(Self.json(l)) // 방금 얻은 좋은 값이 있으면 켜지 않고 바로
            return
        }
        fixWaiters.append(done)
        guard fixWaiters.count == 1 else { return } // 이미 찾는 중이면 같은 답을 같이 받음
        best = nil
        generation += 1
        let gen = generation
        manager.startUpdatingLocation()
        DispatchQueue.main.asyncAfter(deadline: .now() + max(0.5, timeout)) { [weak self] in
            guard let self = self, gen == self.generation else { return }
            self.finish()
        }
    }

    func locationManager(_ m: CLLocationManager, didUpdateLocations locations: [CLLocation]) {
        for l in locations where Self.fresh(l) {
            if best == nil || l.horizontalAccuracy < best!.horizontalAccuracy { best = l }
        }
        if let b = best, b.horizontalAccuracy <= Self.goodEnough { finish() }
    }

    func locationManager(_ m: CLLocationManager, didFailWithError error: Error) {
        // locationUnknown = 아직 못 찾았지만 계속 찾는 중 → 시간 제한까지 기다림. 그 밖(거부 등)은 바로 끝
        if (error as? CLError)?.code == .locationUnknown { return }
        finish()
    }

    private func finish() {
        guard !fixWaiters.isEmpty else { return }
        generation += 1
        manager.stopUpdatingLocation()
        let value: Any? = best.map(Self.json)
        best = nil
        let waiting = fixWaiters
        fixWaiters = []
        for w in waiting { w(value) }
    }

    private static func fresh(_ l: CLLocation) -> Bool {
        l.horizontalAccuracy >= 0 && -l.timestamp.timeIntervalSinceNow < maxAge
    }

    private static func json(_ l: CLLocation) -> [String: Any] {
        ["lat": l.coordinate.latitude, "lon": l.coordinate.longitude, "acc": l.horizontalAccuracy]
    }
}
