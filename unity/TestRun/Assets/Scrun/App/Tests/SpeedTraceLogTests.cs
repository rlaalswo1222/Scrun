using System;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace Scrun.App.Tests
{
    // 개발 빌드 속도 연속 기록(계획 0090): 0.5초 간격·열 순서·표시 줄·출시 빌드는 안 씀·실패해도 달리기는 계속
    public class SpeedTraceLogTests
    {
        string root;
        static readonly DateTime T0 = new DateTime(2026, 11, 30, 10, 0, 0, DateTimeKind.Utc);

        [SetUp]
        public void SetUp() => root = Path.Combine(Path.GetTempPath(), "scrun-speed-trace-" + Guid.NewGuid().ToString("N"));

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }

        static SpeedTraceSample At(double wall, float kmh = 9.1f, bool paused = false) => new SpeedTraceSample
        {
            WallSec = wall,
            RunSec = wall,
            Paused = paused,
            Reading = new SpeedReading { HasSpeed = true, SpeedKmh = kmh, Gait = Gait.Running, CadenceSpm = 172, Steps = 40 },
            Methods = new SpeedMethodReading
            {
                Has = true, BaseKmh = 9.1f, BlendKmh = 9.0f, FixKmh = 8.9f, FlightMs = 95, InUse = SpeedMethod.Base,
                HasTrace = true, PhoneKmh = 9.3f, Impact = 0.41f, AirPodsAmp = float.NaN, LowgMs = 110, StrideKmh = 8.8f, Bias = 0.1f,
            },
            PhoneHz = 100, AirPodsHz = 49, Phone = SensorFlow.Ok, AirPods = SensorFlow.Ok, AvatarKmh = 9.0f,
        };

        static string[] Rows(SpeedTraceLog log)
        {
            log.Dispose();
            return File.ReadAllLines(log.FilePath);
        }

        [Test]
        public void 반초마다_한_줄_밀린_줄은_몰아_쓰지_않는다()
        {
            var log = SpeedTraceLog.Begin("01JABCDEFGH", T0, root, enabled: true);
            foreach (double t in new[] { 0.0, 0.2, 0.4, 0.6, 0.8, 1.0, 5.0, 5.2, 5.4, 5.6 }) log.Tick(At(t));
            var rows = Rows(log);
            Assert.AreEqual(SpeedTraceLog.Header, rows[0]);
            CollectionAssert.AreEqual(new[] { "0.00", "0.60", "1.00", "5.00", "5.60" }, rows.Skip(1).Select(r => r.Split(',')[0]).ToArray(),
                "0.2초마다 불러도 0.5초 간격, 4초 멈췄다 와도 한 줄만");
            StringAssert.Contains("speed-20261130-100000_01JABCDE.csv", log.FilePath);
        }

        [Test]
        public void 열_순서가_머리줄과_같고_없는_값은_빈칸()
        {
            var log = SpeedTraceLog.Begin("r", T0, root, enabled: true);
            log.Tick(At(0));
            var rows = Rows(log);
            var head = rows[0].Split(',');
            var cell = rows[1].Split(',');
            Assert.AreEqual(head.Length, cell.Length);
            string V(string name) => cell[Array.IndexOf(head, name)];
            Assert.AreEqual("9.10", V("shown_kmh"));
            Assert.AreEqual("9.30", V("phone_kmh"));
            Assert.AreEqual("", V("airpods_amp"), "NaN은 빈 칸");
            Assert.AreEqual("Running", V("gait"));
            Assert.AreEqual("Base", V("method"));
            Assert.AreEqual("", V("mark"));
        }

        [Test]
        public void 표시는_바로_번호를_매겨_쓴다()
        {
            var log = SpeedTraceLog.Begin("r", T0, root, enabled: true);
            log.Tick(At(0));
            Assert.AreEqual(1, log.Mark(At(0.1)));
            Assert.AreEqual(2, log.Mark(At(0.2, paused: true)));
            var rows = Rows(log);
            Assert.AreEqual(4, rows.Length);
            StringAssert.StartsWith("0.10,0.10,0,1,", rows[2]);
            StringAssert.StartsWith("0.20,0.20,1,2,", rows[3]);
        }

        [Test]
        public void 기록용_칸이_없으면_그_열만_빈칸()
        {
            var log = SpeedTraceLog.Begin("r", T0, root, enabled: true);
            var s = At(0);
            s.Methods.HasTrace = false;
            log.Tick(s);
            var rows = Rows(log);
            var head = rows[0].Split(',');
            var cell = rows[1].Split(',');
            Assert.AreEqual("", cell[Array.IndexOf(head, "phone_kmh")]);
            Assert.AreEqual("9.10", cell[Array.IndexOf(head, "base_kmh")]);
        }

        [Test]
        public void 개발_빌드가_아니면_아무것도_안_쓴다()
        {
            Assert.IsNull(SpeedTraceLog.Begin("r", T0, root, enabled: false));
            Assert.IsFalse(Directory.Exists(root));
        }

        [Test]
        public void 파일을_못_만들어도_예외_없이_null()
        {
            Directory.CreateDirectory(root);
            string blocked = Path.Combine(root, "file-not-dir");
            File.WriteAllText(blocked, "x");   // 폴더 자리에 파일 → 만들기 실패
            UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Warning, new System.Text.RegularExpressions.Regex("못 만듦"));
            Assert.IsNull(SpeedTraceLog.Begin("r", T0, blocked, enabled: true));
        }

        // 머리줄은 쓰고 그다음 줄부터 실패(달리는 중 공간 부족 흉내)
        sealed class FailAfterHeader : StringWriter
        {
            int lines;
            public override void WriteLine(string value)
            {
                if (lines++ > 0) throw new IOException("공간 없음");
                base.WriteLine(value);
            }
        }

        [Test]
        public void 달리는_중_쓰기가_실패하면_경고_한_번_뒤_조용히_멈춘다()
        {
            var log = SpeedTraceLog.ForTest(new FailAfterHeader());
            UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Warning, new System.Text.RegularExpressions.Regex("쓰기 실패"));
            Assert.DoesNotThrow(() => log.Tick(At(0)));
            Assert.DoesNotThrow(() => log.Tick(At(1)));
            Assert.AreEqual(0, log.Mark(At(2)), "멈춘 뒤엔 표시도 안 씀");
            UnityEngine.TestTools.LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void 센서가_없으면_시간만_채운다()
        {
            var s = SpeedTraceSample.From(null, 3.5, 3.0, paused: true, avatarKmh: 0f);
            Assert.AreEqual(3.5, s.WallSec);
            Assert.IsTrue(s.Paused);
            Assert.IsFalse(s.Reading.HasSpeed);
            StringAssert.StartsWith("3.50,3.00,1,,,None,", SpeedTraceLog.Line(s, 0));
        }

        // 계획 0111: 1시간 달리기 배터리·발열·fps·밝기
        static string Cell(string row, string name) => row.Split(',')[Array.IndexOf(SpeedTraceLog.Header.Split(','), name)];

        [Test]
        public void 폰_상태_칸을_머리줄_끝에_쓴다()
        {
            var log = SpeedTraceLog.Begin("r", T0, root, enabled: true);
            var s = At(0);
            s.Battery = 0.734f;
            s.Charging = false;
            s.Thermal = ThermalLevel.Serious;
            s.Brightness = 0.5f;
            s.Frame = 100;
            log.Tick(s);
            var rows = Rows(log);
            StringAssert.EndsWith(",avatar_kmh,battery,charging,thermal,fps,brightness,trim", rows[0], "옛 분석 스크립트가 안 깨지게 맨 끝에");
            Assert.AreEqual("", Cell(rows[1], "trim"), "배율을 안 넣으면 빈 칸");
            Assert.AreEqual("0.73", Cell(rows[1], "battery"));
            Assert.AreEqual("0", Cell(rows[1], "charging"));
            Assert.AreEqual("2", Cell(rows[1], "thermal"), "iOS thermalState와 같은 0–3");
            Assert.AreEqual("0.50", Cell(rows[1], "brightness"));
            Assert.AreEqual("", Cell(rows[1], "fps"), "첫 줄은 앞 줄이 없어 비움");
        }

        [Test]
        public void 폰_상태를_모르면_0이_아니라_빈칸()
        {
            var line = SpeedTraceLog.Line(At(0), 0);
            foreach (var name in new[] { "battery", "charging", "thermal", "fps", "brightness" })
                Assert.AreEqual("", Cell(line, name), name);
            var fromNull = SpeedTraceSample.From(null, 0, 0, false, 0f);
            Assert.IsNull(fromNull.Battery);
            Assert.IsNull(fromNull.Thermal);
        }

        [Test]
        public void 거리_배율을_맨_끝_칸에_쓴다()
        {
            var s = At(0);
            s.Trim = 0.97f;
            Assert.AreEqual("0.9700", Cell(SpeedTraceLog.Line(s, 0), "trim"), "avatar_kmh = 센서 × 배율(계획 0116)");
        }

        [Test]
        public void fps는_앞_반초_줄과의_프레임_차로_구하고_표시_줄은_비운다()
        {
            var log = SpeedTraceLog.Begin("r", T0, root, enabled: true);
            var a = At(0); a.Frame = 1000; log.Tick(a);
            var m = At(0.2); m.Frame = 1006; log.Mark(m);
            var b = At(0.5); b.Frame = 1015; log.Tick(b);       // 15프레임 / 0.5초
            var c = At(5.5); c.Frame = 1045; log.Tick(c);       // 5초 멈칫(백그라운드 등): 30 / 5 = 6
            var rows = Rows(log);
            Assert.AreEqual("", Cell(rows[2], "fps"), "표시 줄");
            Assert.AreEqual("30.0", Cell(rows[3], "fps"));
            Assert.AreEqual("6.0", Cell(rows[4], "fps"), "멈춘 동안도 평균에 남음");
        }

        [Test]
        public void fps_못_구하는_경우는_NaN()
        {
            Assert.IsNaN(SpeedTraceLog.Fps(0, 0, 30, 1), "첫 줄");
            Assert.IsNaN(SpeedTraceLog.Fps(30, 1, 0, 2), "프레임 번호 없음");
            Assert.IsNaN(SpeedTraceLog.Fps(30, 1, 60, 1), "시간이 안 흐름");
            Assert.IsNaN(SpeedTraceLog.Fps(60, 1, 30, 2), "번호가 줄어듦");
            Assert.AreEqual(30f, SpeedTraceLog.Fps(30, 1, 45, 1.5), 1e-4);
        }

        [Test]
        public void 닫은_뒤_불러도_아무_일_없음()
        {
            var log = SpeedTraceLog.Begin("r", T0, root, enabled: true);
            log.Dispose();
            log.Tick(At(0));
            Assert.AreEqual(0, log.Mark(At(1)));
        }
    }
}
