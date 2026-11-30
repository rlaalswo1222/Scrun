import CoreMotion
import Foundation
import UIKit

// 러닝머신 속도 센서(계획 0024). 폰 가속도 100 Hz + 에어팟 헤드폰 모션을 직렬 큐에서 SpeedEstimator에 넣고,
// 최신 결과를 잠금으로 보호한 칸 하나에 둔다. C#(IosSpeedSensor)은 매 프레임 scrun_speed_read로 그 칸만 읽는다.
// ScrunBridge(JSON 통로)는 쓰지 않는다(ADR-0009). C 함수 이름·칸 순서는 C# IosSpeedSensor와 짝이다. 바꾸면 양쪽을 같이.
// 모든 C 함수는 메인 스레드에서 불린다. 추정기는 모션 큐(OperationQueue, 한 번에 하나)에서만 만지고, 메인은 필요하면
// 그 큐에 작업을 넣고 끝날 때까지 기다린다(onQueue: 앞에 쌓인 샘플 뒤에 돈다. 큐는 메인을 기다리지 않으므로 서로 막히지 않음).
final class ScrunSpeed {
    static let shared = ScrunSpeed()

    static let slotVersion = 1.0
    // 0–10은 계획 0024 약속, 11–15는 계획 0060(달리기 방식 실험), 16–21은 계획 0090(개발 빌드 속도 기록)에서 덧붙임.
    // C#은 11칸이면 옛 약속, 16칸이면 0060까지로 읽는다
    static let slotCount = 22
    // 흐름 판정(계획 0020, 숫자는 가설이고 아이폰에서 고침)
    static let phoneOkPerSec = 80, airOkPerSec = 20, lostAfterS = 2.0

    enum Flow: Double { case off = 0, waiting = 1, ok = 2, lost = 3 }

    private let phone = CMMotionManager()
    private let dq = DispatchQueue(label: "scrun.speed", qos: .userInitiated)
    private lazy var queue: OperationQueue = {
        let q = OperationQueue()
        q.maxConcurrentOperationCount = 1
        q.underlyingQueue = dq
        return q
    }()

    // ---- 모션 큐에서만 ----
    private var est = SpeedEstimator()
    // 에어팟 시각 고정 차이: 첫 샘플에서 한 번 정함(일부 iOS는 헤드폰 모션 시각이 폰 시계와 크게 다름 → 받은 시각에 맞춤).
    // 샘플마다 바꾸면 차이가 2초 근처에서 흔들릴 때 시각 순서가 섞여 slice·count(정렬 가정)가 틀린다(PR #36 리뷰)
    private var airOffset: Double?

    // ---- 잠금으로 보호(큐가 쓰고 메인이 읽음) ----
    private let lock = NSLock()
    private var snap: SpeedEstimator.Snapshot?
    private var steps = 0             // 누적 걸음(봉우리 세기, 샘플마다 늘어남)
    private var phoneTimes: [Double] = [] // 최근 2초 샘플 시각(기기 부팅 뒤 초)
    private var airTimes: [Double] = []

    // ---- 메인에서만 ----
    private var running = false
    private var method = SpeedEstimator.methodBase // 달리기 방식(계획 0060). start 때 새 추정기에 넘김
    private var t0 = 0.0
    private var points: [SpeedEstimator.Point] = [] // 지금 보정(C#이 확정·불러온 것)
    private var openStage: (v: Double, t: Double)?
    private var stageBroken = false   // 단계 중에 백그라운드로 감
    private var background = false
    private var phoneFlow = Flow.off
    private var airFlow = Flow.off
    private var airSince = 0.0        // 에어팟을 쓸 수 있게 된 시각(도중에 연결해도 2초는 기다린 뒤 Lost)
    private var observers: [NSObjectProtocol] = []

    private init() {}

    private static var uptime: Double { ProcessInfo.processInfo.systemUptime }

    // MARK: 켜기·끄기

    func start() {
        guard !running else { return }
        running = true
        t0 = Self.uptime
        phoneFlow = .waiting
        airFlow = .off
        openStage = nil
        background = UIApplication.shared.applicationState == .background
        let saved = points, m = method
        onQueue {
            self.est = SpeedEstimator()
            self.est.method = m
            self.est.load(saved)
            self.airOffset = nil
        }
        lock.lock()
        snap = nil
        steps = 0
        phoneTimes = []
        airTimes = []
        lock.unlock()

        if phone.isDeviceMotionAvailable {
            phone.deviceMotionUpdateInterval = 1.0 / SpeedEstimator.fs
            phone.startDeviceMotionUpdates(to: queue) { [weak self] m, _ in
                guard let self, let m else { return }
                let g = SpeedEstimator.g, a = m.userAcceleration, gr = m.gravity
                self.addPhone(m.timestamp, (a.x + gr.x) * g, (a.y + gr.y) * g, (a.z + gr.z) * g)
            }
        }
        ScrunHeadphones.shared.setSpeedHandler(queue) { [weak self] m, _ in
            guard let self, let m else { return }
            if self.airOffset == nil {
                let d = Self.uptime - m.timestamp
                self.airOffset = abs(d) > 2 ? d : 0
            }
            let t = m.timestamp + (self.airOffset ?? 0)
            let g = SpeedEstimator.g, a = m.userAcceleration, gr = m.gravity
            // 중력도 따로: 수직으로 걸음마다 공중 시간(계획 0060)
            self.est.addAirPods(t, (a.x + gr.x) * g, (a.y + gr.y) * g, (a.z + gr.z) * g,
                                gx: gr.x * g, gy: gr.y * g, gz: gr.z * g)
            self.lock.lock()
            Self.push(&self.airTimes, t)
            self.lock.unlock()
        }

        let nc = NotificationCenter.default
        observers = [
            nc.addObserver(forName: UIApplication.willResignActiveNotification, object: nil, queue: .main) { [weak self] _ in
                self?.setBackground(true)
            },
            nc.addObserver(forName: UIApplication.didBecomeActiveNotification, object: nil, queue: .main) { [weak self] _ in
                self?.setBackground(false)
            },
        ]
    }

    func stop() {
        guard running else { return }
        running = false
        openStage = nil
        phone.stopDeviceMotionUpdates()
        ScrunHeadphones.shared.setSpeedHandler(nil, nil)
        observers.forEach(NotificationCenter.default.removeObserver)
        observers = []
        // 아직 안 돈 샘플 작업은 버리고, 돌고 있는 것은 끝날 때까지 기다린 뒤 비운다
        // (그냥 두면 멈춘 뒤에 돌아 값을 되살리거나, 바로 다시 켜면 새 계산에 섞임, PR #36 리뷰)
        queue.cancelAllOperations()
        queue.waitUntilAllOperationsAreFinished()
        lock.lock()
        snap = nil
        steps = 0
        phoneTimes = []
        airTimes = []
        lock.unlock()
        phoneFlow = .off
        airFlow = .off
    }

    // 화면이 꺼지거나 다른 앱으로 가면 가속도가 멈춘다 → 바로 끊김으로 보이고, 재는 단계는 실패(SensorLost)
    private func setBackground(_ on: Bool) {
        background = on
        if on && openStage != nil {
            stageBroken = true
            print("[ScrunSpeed] 단계 재는 중 앱이 비활성이 됨(제어 센터·알림·잠금·시스템 팝업) → 이 단계는 SensorLost")
        }
    }

    // MARK: 모션 큐

    private func addPhone(_ t: Double, _ x: Double, _ y: Double, _ z: Double) {
        let s = est.addPhone(t, x, y, z)
        lock.lock()
        Self.push(&phoneTimes, t)
        steps = est.steps
        if let s { snap = s }
        lock.unlock()
    }

    // 메인에서: 모션 큐에 작업을 넣고(앞에 쌓인 샘플 뒤) 끝날 때까지 기다림
    @discardableResult
    private func onQueue<T>(_ work: @escaping () -> T) -> T {
        var result: T?
        let op = BlockOperation { result = work() }
        queue.addOperations([op], waitUntilFinished: true)
        return result!
    }

    private static func push(_ times: inout [Double], _ t: Double) {
        times.append(t)
        if times.count > 400, let k = times.firstIndex(where: { $0 >= t - 2 }), k > 0 { times.removeFirst(k) }
    }

    // MARK: 읽기(메인, 매 프레임)

    // 매 프레임 불리므로 배열을 만들지 않고 out에 바로 쓴다(앞 k칸만, 나머지 칸은 건드리지 않음)
    func read(_ out: UnsafeMutablePointer<Double>, _ n: Int) -> Int {
        let k = max(0, min(n, Self.slotCount))
        func put(_ i: Int, _ x: Double) { if i < k { out[i] = x } }
        for i in 0..<k { out[i] = 0 }
        put(0, Self.slotVersion)
        put(2, .nan)
        // 덧붙인 값 칸(11–14, 16–21)은 꺼져 있으면 0이 아니라 "없음"(다시 측정으로 껐다 켤 때 0 km/h가 기록에 섞이지 않게)
        for i in [11, 12, 13, 14, 16, 17, 18, 19, 20, 21] { put(i, .nan) }
        put(15, Double(method))
        if running {
            let now = Self.uptime
            lock.lock()
            let s = snap, st = steps
            let phoneN = Self.count(phoneTimes, since: now - 1), phoneLast = phoneTimes.last
            let airN = Self.count(airTimes, since: now - 1), airLast = airTimes.last
            lock.unlock()

            phoneFlow = Self.flow(phoneFlow, n: phoneN, okN: Self.phoneOkPerSec, last: phoneLast, now: now, since: t0)
            if background { phoneFlow = .lost }
            if ScrunHeadphones.shared.motionReady || (airLast.map { now - $0 <= Self.lostAfterS } ?? false) {
                if airFlow == .off { airSince = now }
                airFlow = Self.flow(airFlow, n: airN, okN: Self.airOkPerSec,
                                    last: airLast.map { max($0, airSince) }, now: now, since: airSince)
            } else {
                airFlow = .off // 연결·허용이 없으면 실패가 아니라 "이어폰 없이"
            }

            put(1, now - t0)
            if let s, s.state != 0 {
                put(2, s.kmh ?? .nan)
                put(3, Double(s.state))
                put(4, s.cad ?? 0)
            }
            put(5, Double(st))
            put(6, (s?.byAirPods ?? false) ? 1 : 0)
            put(7, phoneFlow.rawValue)
            put(8, airFlow.rawValue)
            put(9, Double(phoneN))
            put(10, Double(airN))
            // 계획 0060: 방식별 속도(걸음 없음이면 NaN), 창 안 에어팟 공중 ms(없으면 NaN), 지금 방식
            let moving = s.map { $0.state != 0 } ?? false
            put(11, moving ? (s?.kmhBase ?? .nan) : .nan)
            put(12, moving ? (s?.kmhBlend ?? .nan) : .nan)
            put(13, moving ? (s?.kmhFix ?? .nan) : .nan)
            put(14, s?.flMs ?? .nan)
            put(15, Double(s?.method ?? method)) // 2번 칸 속도를 계산한 방식(바꾼 직후 0.5초는 이전 방식)
            // 계획 0090: 속도 기록(CSV)용 재료. 폰만 쓴 속도는 달리기일 때만, 나머지는 없으면 NaN
            put(16, s?.kmhPhone ?? .nan)
            put(17, s?.imp ?? .nan)
            put(18, s?.amp ?? .nan)
            put(19, s?.lowgMs ?? .nan)
            put(20, s?.kmhStride ?? .nan)
            put(21, s?.bias ?? .nan)
        }
        return k
    }

    private static func count(_ times: [Double], since t: Double) -> Int {
        var n = 0
        for x in times.reversed() { if x > t { n += 1 } else { break } }
        return n
    }

    // 지난 1초 okN개 이상 → Ok, 2초 넘게 안 옴(처음부터 포함) → Lost, 그 사이는 지난 상태 유지
    private static func flow(_ prev: Flow, n: Int, okN: Int, last: Double?, now: Double, since start: Double) -> Flow {
        if n >= okN { return .ok }
        if now - (last ?? start) > lostAfterS { return .lost }
        return prev == .off ? .waiting : prev
    }

    // MARK: 보정

    func stageBegin(_ kmh: Double) {
        openStage = running ? (kmh, Self.uptime) : nil
        stageBroken = background
    }

    func stageCancel() {
        openStage = nil
    }

    func stageEnd() -> [String: Any] {
        guard running, let b = openStage else { return ["result": "SensorLost", "point": NSNull()] }
        openStage = nil
        if stageBroken { return ["result": "SensorLost", "point": NSNull()] }
        let end = Self.uptime
        let (res, p) = onQueue { self.est.measureStage(b.v, begin: b.t, end: end) }
        guard res == .ok, let p else {
            // 왜 실패했는지 콘솔에(아이폰 확인용). SensorLost면 샘플 공백(앞·뒤 끝 포함 2초 넘게 빔)
            print(String(format: "[ScrunSpeed] 단계 %@: %.0f km/h, 잰 시간 %.1f초(앞 %.0f초 버림)",
                         res.rawValue, b.v, end - b.t, SpeedEstimator.calSkipS))
            return ["result": res.rawValue, "point": NSNull()]
        }
        return ["result": res.rawValue, "point": [
            "v": p.v, "limp": p.limp, "cad": p.cad, "amp": p.amp as Any? ?? NSNull(), "running": p.running,
            "fl": p.fl as Any? ?? NSNull(),
        ] as [String: Any]]
    }

    // 달리기 방식(계획 0060): 0 기본, 1 섞기, 2 섞기 + 치우침 고치기. 모르는 값은 기본
    func setMethod(_ m: Int) {
        method = (SpeedEstimator.methodBase...SpeedEstimator.methodFix).contains(m) ? m : SpeedEstimator.methodBase
        let v = method
        if running { onQueue { self.est.method = v } }
    }

    // C# CalibrationModel JSON. nil·빈 문자열이면 보정 지움. 모양이 틀리면 false(지금 보정 그대로)
    func load(_ json: String?) -> Bool {
        var pts: [SpeedEstimator.Point] = []
        if let json, !json.trimmingCharacters(in: .whitespaces).isEmpty {
            struct Model: Decodable { let version: Int; let points: [SpeedEstimator.Point] }
            guard let d = json.data(using: .utf8), let m = try? JSONDecoder().decode(Model.self, from: d),
                  m.version == 1, !m.points.isEmpty,
                  m.points.allSatisfy({ $0.v > 0 && $0.cad > 0 && $0.limp.isFinite })
            else { return false }
            pts = m.points
        }
        points = pts
        if running { onQueue { self.est.load(pts) } }
        return true
    }
}

// ---- C#이 부르는 함수(IosSpeedSensor.cs, [DllImport("__Internal")]). 메인 스레드에서 ----

@_cdecl("scrun_speed_start")
public func scrun_speed_start() { ScrunSpeed.shared.start() }

@_cdecl("scrun_speed_stop")
public func scrun_speed_stop() { ScrunSpeed.shared.stop() }

@_cdecl("scrun_speed_read")
public func scrun_speed_read(_ out: UnsafeMutablePointer<Double>?, _ n: Int32) -> Int32 {
    guard let out else { return 0 }
    return Int32(ScrunSpeed.shared.read(out, Int(n)))
}

@_cdecl("scrun_speed_stage_begin")
public func scrun_speed_stage_begin(_ kmh: Double) { ScrunSpeed.shared.stageBegin(kmh) }

// 받은 쪽이 scrun_free
@_cdecl("scrun_speed_stage_end")
public func scrun_speed_stage_end() -> UnsafeMutablePointer<CChar>? {
    strdup(ScrunBridge.encode(ScrunSpeed.shared.stageEnd()))
}

@_cdecl("scrun_speed_stage_cancel")
public func scrun_speed_stage_cancel() { ScrunSpeed.shared.stageCancel() }

@_cdecl("scrun_speed_set_method")
public func scrun_speed_set_method(_ method: Int32) { ScrunSpeed.shared.setMethod(Int(method)) }

@_cdecl("scrun_speed_load")
public func scrun_speed_load(_ json: UnsafePointer<CChar>?) -> Int32 {
    ScrunSpeed.shared.load(json.map { String(cString: $0) }) ? 1 : 0
}
