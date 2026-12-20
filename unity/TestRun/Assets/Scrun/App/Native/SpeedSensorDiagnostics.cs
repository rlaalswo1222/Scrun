namespace Scrun.App
{
    // 점검 화면(NativeCheckScreen)만 보는 값. 아이폰 센서(IosSpeedSensor)가 scrun_speed_read 칸 9·10으로 채운다(계획 0024).
    // 화면 코드는 ISpeedSensor만 쓰고, 이건 `Native.Speed as ISpeedSensorDiagnostics`로 있을 때만 읽는다.
    public interface ISpeedSensorDiagnostics
    {
        int PhoneSamplesPerSec { get; }   // 지난 1초 폰 가속도 샘플 수(요청 100 Hz)
        int AirPodsSamplesPerSec { get; } // 지난 1초 에어팟 헤드폰 모션 샘플 수(에어팟 프로 3 약 49 Hz)
        SpeedMethodReading Methods { get; } // 달리기 방식별 속도(계획 0060, 개발 표시용)
    }

    // 세 방식을 다 계산한 값(scrun_speed_read 칸 11–15). 없으면 NaN, Swift가 옛 11칸이면 Has = false
    public struct SpeedMethodReading
    {
        public bool Has;
        public float BaseKmh, BlendKmh, FixKmh;
        public float FlightMs;      // 최근 6초 에어팟 공중 시간 중앙값
        public SpeedMethod InUse;   // Swift가 지금 쓰는 방식

        // 계획 0090 속도 기록용(칸 16–21). Swift가 옛 16칸이면 HasTrace = false
        public bool HasTrace;
        public float PhoneKmh;      // 폰만 쓴 속도(달리기일 때, 에어팟 섞기 전)
        public float Impact;        // 폰 충격
        public float AirPodsAmp;    // 에어팟 흔들림 폭
        public float LowgMs;        // 에어팟 0.5 g 아래 시간
        public float StrideKmh;     // 보폭 속도(섞기 전)
        public float Bias;          // 치우침 고치기 값
    }
}
