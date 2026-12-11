using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace Scrun.App
{
    // 한 줄에 들어갈 그 순간 값(MapScreen이 센서·세션에서 모아 넘김)
    public struct SpeedTraceSample
    {
        public double WallSec;          // 기록을 시작한 뒤 실제 흐른 초(일시정지 포함, 러닝머신 시계와 맞추는 기준)
        public double RunSec;           // 달린 시간(일시정지 뺀 것, 앱 화면 시간)
        public bool Paused;
        public SpeedReading Reading;
        public SpeedMethodReading Methods;
        public int PhoneHz, AirPodsHz;
        public SensorFlow Phone, AirPods;
        public float AvatarKmh;
        // 폰 상태(계획 0111, 1시간 달리기 배터리·발열). 부른 쪽이 From 뒤에 채움. 모르면 null(빈 칸, 0으로 잘못 남지 않게)
        public float? Battery;          // 0에서 1
        public bool Charging;
        public ThermalLevel? Thermal;
        public float? Brightness;       // 화면 밝기 0에서 1(측정 중 밝기가 바뀌었는지 확인용)
        public int Frame;               // Time.frameCount. 앞 반초 줄과의 차로 fps(0 이하면 fps 빈 칸)
        public float Trim;              // 거리 배율(계획 0116). avatar_kmh = 센서 × 배율. 0이면 빈 칸(옛 기록과 같게)

        // 센서에서 한 줄 재료를 모음. 센서를 못 읽으면 그 칸만 비우고 warn에 한 번 알림(부른 쪽이 한 번만 찍음)
        public static SpeedTraceSample From(ISpeedSensor sensor, double wallSec, double runSec, bool paused, float avatarKmh,
                                            Action<Exception> warn = null)
        {
            var s = new SpeedTraceSample { WallSec = wallSec, RunSec = runSec, Paused = paused, AvatarKmh = avatarKmh };
            if (sensor == null) return s;
            try
            {
                s.Reading = sensor.Current;
                s.Phone = sensor.Phone;
                s.AirPods = sensor.AirPods;
                if (sensor is ISpeedSensorDiagnostics d)
                {
                    s.Methods = d.Methods;
                    s.PhoneHz = d.PhoneSamplesPerSec;
                    s.AirPodsHz = d.AirPodsSamplesPerSec;
                }
            }
            catch (Exception e)
            {
                warn?.Invoke(e);
            }
            return s;
        }
    }

    // 개발 빌드 속도 연속 기록(계획 0090): 러닝머신 속도를 바꾸는 "동안" 앱 값이 어떻게 따라가는지 보려고(교수님 요청).
    // 달리기 하나 = 파일 하나 Documents/run-log/speed-<UTC 시각>_<기록 ID 앞 8자>.csv, 0.5초마다 한 줄 + 표시 줄.
    // 출시 빌드·에디터는 아무것도 안 씀. 쓰기에 실패하면 경고 한 번만 남기고 그 뒤로 조용히 멈춤(달리기는 그대로).
    // 꺼내기·분석: speedlab/exp/speed_trace.py 맨 위(명령은 그 한 곳에만)
    public sealed class SpeedTraceLog : IDisposable
    {
        public const double IntervalSec = 0.5;
        // 개발 빌드 아이폰만(안드로이드 S22 실험 빌드는 SpeedLab 앱이 따로 기록)
        public static bool Enabled => Application.platform == RuntimePlatform.IPhonePlayer && Debug.isDebugBuild;
        public static string DefaultRoot => Path.Combine(Application.persistentDataPath, "run-log");

        // 열 순서는 분석 스크립트와 약속(바꾸면 speed_trace.py도). 값이 없으면 빈 칸
        public const string Header =
            "wall_sec,run_sec,paused,mark,shown_kmh,gait,cadence_spm,steps,airpods_used," +
            "base_kmh,blend_kmh,fix_kmh,phone_kmh,stride_kmh,impact,airpods_amp,lowg_ms,flight_ms,bias,method," +
            "phone_hz,airpods_hz,phone_flow,airpods_flow,avatar_kmh," +
            "battery,charging,thermal,fps,brightness," +  // 계획 0111(분석 speedlab/exp/device_trace.py)
            "trim";                                        // 계획 0116 거리 배율

        public string FilePath { get; }
        public int Marks { get; private set; }

        TextWriter writer;
        double nextAt;
        // fps: 앞 반초 줄(표시 줄 말고)의 프레임 번호·시각. 표시 줄은 간격이 들쭉날쭉해 fps를 안 씀
        int lastFrame;
        double lastFrameAt;

        SpeedTraceLog(string path, TextWriter writer)
        {
            FilePath = path;
            this.writer = writer;
        }

        // 시험용: 파일 대신 아무 TextWriter(쓰기 실패 흉내 등)
        internal static SpeedTraceLog ForTest(TextWriter writer)
        {
            writer.WriteLine(Header);
            return new SpeedTraceLog(null, writer);
        }

        // 달리기 시작. 남기지 않는 빌드거나 파일을 못 만들면 null. root·enabled는 테스트용
        public static SpeedTraceLog Begin(string clientRunId, DateTime nowUtc, string root = null, bool? enabled = null)
        {
            if (!(enabled ?? Enabled)) return null;
            try
            {
                string id = clientRunId ?? "";
                string dir = root ?? DefaultRoot;
                Directory.CreateDirectory(dir);
                string name = "speed-" + nowUtc.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "_" +
                              (id.Length > 8 ? id.Substring(0, 8) : id);
                string path = Path.Combine(dir, name + ".csv");
                if (File.Exists(path)) path = Path.Combine(dir, name + "_" + Guid.NewGuid().ToString("N").Substring(0, 4) + ".csv");
                // 앱이 갑자기 꺼져도 그때까지 남게 줄마다 내보냄(0.5초에 한 줄이라 부담 없음)
                var w = new StreamWriter(path, false, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
                w.WriteLine(Header);
                return new SpeedTraceLog(path, w);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[속도 기록] 파일을 못 만듦: " + e.Message);
                return null;
            }
        }

        // 자주 불러도 됨(MapScreen 0.1초마다). IntervalSec마다 한 줄. 잠깐 멈췄다 와도 밀린 줄을 몰아 쓰지 않음
        public void Tick(in SpeedTraceSample s)
        {
            if (writer == null || s.WallSec < nextAt) return;
            nextAt += IntervalSec;
            if (nextAt <= s.WallSec) nextAt = s.WallSec + IntervalSec;   // 오래 안 불렸으면 지금부터 다시 반초
            float fps = Fps(lastFrame, lastFrameAt, s.Frame, s.WallSec);
            lastFrame = s.Frame;
            lastFrameAt = s.WallSec;
            Write(s, 0, fps);
        }

        // 앞 줄부터 지금까지 평균 fps. 첫 줄·프레임 번호 없음·시간이 안 흐름·번호가 줄어듦은 NaN(빈 칸).
        // 오래 안 불렸다 와도(백그라운드 등) 그 사이 평균이라 그대로 씀: 화면이 멈췄던 것도 기록에 남아야 함
        internal static float Fps(int prevFrame, double prevAt, int frame, double at)
        {
            if (prevFrame <= 0 || frame <= 0 || frame < prevFrame || at <= prevAt) return float.NaN;
            return (float)((frame - prevFrame) / (at - prevAt));
        }

        // "표시"(옆 사람이 러닝머신 속도를 바꾼 순간). 그 순간 값으로 바로 한 줄, mark = 1부터 번호
        public int Mark(in SpeedTraceSample s)
        {
            if (writer == null) return 0;
            Marks++;
            Write(s, Marks, float.NaN);
            return Marks;
        }

        public void Dispose()
        {
            try { writer?.Dispose(); }
            catch (Exception) { /* 닫다 실패해도 이미 줄마다 내보냄 */ }
            writer = null;
        }

        void Write(in SpeedTraceSample s, int mark, float fps)
        {
            try
            {
                writer.WriteLine(Line(s, mark, fps));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[속도 기록] 쓰기 실패, 이번 달리기는 그만 씀: " + e.Message);
                Dispose();
            }
        }

        internal static string Line(in SpeedTraceSample s, int mark, float fps = float.NaN)
        {
            var r = s.Reading;
            var m = s.Methods;
            bool trace = m.HasTrace;
            var c = new[]
            {
                F(s.WallSec, "0.00"), F(s.RunSec, "0.00"), s.Paused ? "1" : "0", mark > 0 ? mark.ToString(CultureInfo.InvariantCulture) : "",
                r.HasSpeed ? F(r.SpeedKmh, "0.00") : "", r.Gait.ToString(), F(r.CadenceSpm, "0.0"),
                r.Steps.ToString(CultureInfo.InvariantCulture), r.UsingAirPods ? "1" : "0",
                m.Has ? F(m.BaseKmh, "0.00") : "", m.Has ? F(m.BlendKmh, "0.00") : "", m.Has ? F(m.FixKmh, "0.00") : "",
                trace ? F(m.PhoneKmh, "0.00") : "", trace ? F(m.StrideKmh, "0.00") : "", trace ? F(m.Impact, "0.0000") : "",
                trace ? F(m.AirPodsAmp, "0.0000") : "", trace ? F(m.LowgMs, "0") : "", m.Has ? F(m.FlightMs, "0") : "",
                trace ? F(m.Bias, "0.000") : "", m.Has ? m.InUse.ToString() : "",
                s.PhoneHz.ToString(CultureInfo.InvariantCulture), s.AirPodsHz.ToString(CultureInfo.InvariantCulture),
                s.Phone.ToString(), s.AirPods.ToString(), F(s.AvatarKmh, "0.00"),
                s.Battery.HasValue ? F(s.Battery.Value, "0.00") : "", s.Battery.HasValue ? (s.Charging ? "1" : "0") : "",
                s.Thermal.HasValue ? ((int)s.Thermal.Value).ToString(CultureInfo.InvariantCulture) : "",
                F(fps, "0.0"), s.Brightness.HasValue ? F(s.Brightness.Value, "0.00") : "",
                s.Trim > 0 ? F(s.Trim, "0.0000") : "",
            };
            return string.Join(",", c);
        }

        // NaN·무한은 빈 칸(분석에서 "없음")
        static string F(double v, string fmt) =>
            double.IsNaN(v) || double.IsInfinity(v) ? "" : v.ToString(fmt, CultureInfo.InvariantCulture);
    }
}
