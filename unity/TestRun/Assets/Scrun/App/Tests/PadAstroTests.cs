using NUnit.Framework;
using UnityEngine.UIElements;

namespace Scrun.App.Tests
{
    // G-04 출발대 우주복 캐릭터(계획 0094, 프로토 startMotion MOTION_PLAN.greet)
    public class PadAstroTests
    {
        [Test]
        public void IdleLoopsThenWavesAfterEightToTwelveSeconds()
        {
            var m = new AstroMotion(0, () => 0.0); // 가끔 할 손 흔들기 = 8초 뒤 첫 쉬기 끝
            Assert.AreEqual(0, m.Frame(0));
            Assert.AreEqual(12, m.Frame(1.0), "쉬기 12fps");
            Assert.AreEqual(47, m.Frame(3.99));
            Assert.AreEqual(0, m.Frame(4.0), "48장 = 4초 반복");
            Assert.AreEqual(PadAstro.Idle.Name, m.Current.Name, "8초 전이라 아직 쉬기");
            Assert.AreEqual(0, m.Frame(8.0));
            Assert.AreEqual(PadAstro.Wave.Name, m.Current.Name, "쉬기 한 바퀴 끝에서 손 흔들기");
            Assert.AreEqual(57, m.Frame(8.0 + 57 / 24.0), "손 흔들기 58장 24fps");
            Assert.AreEqual(0, m.Frame(8.0 + 58 / 24.0 + 1e-6));
            Assert.AreEqual(PadAstro.Idle.Name, m.Current.Name, "한 번 하고 쉬기로");

            var late = new AstroMotion(0, () => 1.0); // 12초 뒤
            late.Frame(8.0);
            Assert.AreEqual(PadAstro.Idle.Name, late.Current.Name);
            late.Frame(12.0);
            Assert.AreEqual(PadAstro.Wave.Name, late.Current.Name);
        }

        [Test]
        public void EnterWaveStartsRightAwayEvenMidLoop()
        {
            var m = new AstroMotion(0, () => 0.5);
            m.WaveAt(0.45);
            Assert.AreEqual(3, m.Frame(0.3));
            Assert.AreEqual(0, m.Frame(0.45));
            Assert.AreEqual(PadAstro.Wave.Name, m.Current.Name, "들어오면 0.45초 뒤 바로(한 바퀴를 기다리지 않음)");
            Assert.IsTrue(m.EnterWaveStarted);
            Assert.IsFalse(new AstroMotion(0, () => 0.5).EnterWaveStarted, "건 적 없으면 거짓");
        }

        [Test]
        public void SlicesSheetsIntoFramesAtProtoSpot()
        {
            var astro = new VisualElement();
            var glow = new VisualElement();
            var pad = new PadAstro(astro, glow);
            pad.Play();
            try
            {
                var sprite = astro.style.backgroundImage.value.sprite;
                Assert.IsNotNull(sprite, "Resources/Friends/AstroIdle");
                Assert.AreEqual(1808 / 8f, sprite.rect.width, 0.01f, "8열");
                Assert.AreEqual(2748 / 6f, sprite.rect.height, 0.01f, "48장 = 6줄");
                Assert.AreEqual(2748 - 2748 / 6f, sprite.rect.y, 0.01f, "첫 장은 왼쪽 위");
                Assert.AreEqual(129f, astro.style.left.value.value, "프로토가 보이는 자리(동작을 바꾸면 빈 자리 38이 빠짐)");
                Assert.AreEqual(113f, astro.style.width.value.value);
                Assert.That(glow.style.opacity.value, Is.InRange(0.75f, 1f));
            }
            finally { pad.Release(); }
            Assert.IsFalse(pad.Playing);
            Assert.AreEqual(StyleKeyword.Null, astro.style.backgroundImage.keyword, "내려놓으면 그림도 뗌");
        }
    }
}
