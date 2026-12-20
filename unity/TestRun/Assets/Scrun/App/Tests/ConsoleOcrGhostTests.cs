using NUnit.Framework;
using Scrun.ConsoleOcr;

namespace Scrun.App.Tests
{
    // 7세그먼트 글자 거르기(SegReader.DropGhosts, 12/08): 꺼진 자리 "8"·켜진 숫자 안의 가짜 숫자. 모델 없이 그린 그림과 상자로.
    // 서버 backend/tests/test_console_seg.py와 같은 경우·같은 답(서버 뒤 검증이 앱 값과 맞아야 함)
    public class ConsoleOcrGhostTests
    {
        static readonly byte[] Red = { 40, 40, 230 }, Ghost = { 150, 160, 175 };   // BGR: 켜진 빨간 LED / 꺼진 획이 비친 베이지

        // 가로 200 × 세로 70, 바탕 (20, 20, 20), 칸(x0, x1)마다 세로 10–60을 색칠
        static Mat8 Panel(params (int x0, int x1, byte[] bgr)[] cells) => Panel(20, cells);

        static Mat8 Panel(byte bg, params (int x0, int x1, byte[] bgr)[] cells)
        {
            var m = new Mat8(200, 70, 3);
            for (int i = 0; i < m.D.Length; i++) m.D[i] = bg;
            foreach (var (x0, x1, c) in cells)
                for (int y = 10; y < 60; y++)
                    for (int x = x0; x < x1; x++)
                    {
                        int o = (y * 200 + x) * 3;
                        m.D[o] = c[0]; m.D[o + 1] = c[1]; m.D[o + 2] = c[2];
                    }
            return m;
        }

        static float[] Box(float x0, float x1, string cls, float score, float y0 = 10, float y1 = 60) =>
            new[] { x0, y0, x1, y1, score, SegReader.ClassOf(cls) };

        [Test]
        public void DimLeadingEightIsDropped()
        {
            // 13 mini 앱 사진(0.07 km)과 같은 모양: 꺼진 "8" + 켜진 0 . 0 7
            var img = Panel((0, 30, Ghost), (40, 70, Red), (72, 78, Red), (80, 110, Red), (120, 150, Red));
            var boxes = new[] { Box(0, 30, "8", 0.45f), Box(40, 70, "0", 0.84f), Box(72, 78, ".", 0.74f, 50, 60),
                                Box(80, 110, "0", 0.91f), Box(120, 150, "7", 0.87f) };
            Assert.AreEqual("80.07", SegReader.ReadBoxes(boxes, img, dropGhosts: false));
            Assert.AreEqual("0.07", SegReader.ReadBoxes(boxes, img));
        }

        [Test]
        public void NarrowDigitInsideALitDigitIsDropped()
        {
            var img = Panel((40, 70, Red), (80, 110, Red));
            var boxes = new[] { Box(35, 50, "1", 0.50f), Box(40, 70, "0", 0.84f), Box(80, 110, "7", 0.9f) };
            Assert.AreEqual("07", SegReader.ReadBoxes(boxes, img));
        }

        [Test]
        public void SideBySideDigitsAreKept()
        {
            var img = Panel((10, 40, Red), (44, 74, Red));
            Assert.AreEqual("12", SegReader.ReadBoxes(new[] { Box(10, 40, "1", 0.6f), Box(44, 74, "2", 0.9f) }, img));
        }

        [Test]
        public void ColorlessDisplayIsNotFiltered()
        {
            // 흰 LED·LCD: 가장 선명한 숫자도 채도가 GhostMinTop 아래 → 그대로
            var img = Panel((0, 30, new byte[] { 120, 120, 120 }), (40, 70, new byte[] { 235, 235, 235 }));
            Assert.AreEqual("83", SegReader.ReadBoxes(new[] { Box(0, 30, "8", 0.45f), Box(40, 70, "3", 0.9f) }, img));
        }

        [Test]
        public void DimDotBetweenGhostsGoesToo()
        {
            var img = Panel((0, 30, Ghost), (32, 38, Ghost), (40, 70, Red));
            var boxes = new[] { Box(0, 30, "8", 0.45f), Box(32, 38, ".", 0.6f, 50, 60), Box(40, 70, "5", 0.9f) };
            Assert.AreEqual("5", SegReader.ReadBoxes(boxes, img));
        }

        [Test]
        public void PercentileMatchesNumpyLinear()
        {
            // np.percentile([0, 10, 20, 30, 100], 95) = 86.0, np.percentile([5], 95) = 5.0, np.percentile([1, 2], 95) = 1.95
            Assert.AreEqual(86.0, SegReader.Percentile(new[] { 100, 0, 20, 10, 30 }, 95), 1e-9);
            Assert.AreEqual(5.0, SegReader.Percentile(new[] { 5 }, 95), 1e-9);
            Assert.AreEqual(1.95, SegReader.Percentile(new[] { 1, 2 }, 95), 1e-9);
        }
    }
}
