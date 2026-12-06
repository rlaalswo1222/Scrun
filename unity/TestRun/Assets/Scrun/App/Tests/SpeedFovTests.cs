using NUnit.Framework;
using UnityEngine;

namespace Scrun.App.Tests
{
    // 계획 0107: 빨라지면 시야각 넓히기, 카메라를 당겨 아바타 크기 유지
    public class SpeedFovTests
    {
        const float Base = 58f;
        static readonly SpeedFov.Rig Seen = new SpeedFov.Rig { Distance = 4.6f, Height = 2.2f, LookHeight = 1.2f }; // SpaceLoop FollowCamera

        [Test]
        public void WalkingKeepsSceneFov()
        {
            Assert.AreEqual(Base, SpeedFov.TargetFov(Base, 0f), 1e-4f);
            Assert.AreEqual(Base, SpeedFov.TargetFov(Base, 6f), 1e-4f);
        }

        [Test]
        public void ThirteenKmhIsAboutTenDegreesWider()
        {
            Assert.AreEqual(68f, SpeedFov.TargetFov(Base, 13f), 0.05f);
        }

        [Test]
        public void StopsWideningAtSixteen()
        {
            float top = SpeedFov.TargetFov(Base, 16f);
            Assert.AreEqual(Base + SpeedFov.MaxExtraDeg, top, 1e-4f);
            Assert.AreEqual(top, SpeedFov.TargetFov(Base, 25f), 1e-4f);
        }

        [Test]
        public void WidensSmoothlyWithoutGoingBack()
        {
            float prev = SpeedFov.TargetFov(Base, 0f);
            for (float v = 0.1f; v <= 20f; v += 0.1f)
            {
                float f = SpeedFov.TargetFov(Base, v);
                Assert.GreaterOrEqual(f, prev - 1e-5f, $"{v} km/h");
                Assert.Less(f - prev, 0.25f, $"{v} km/h에서 한 번에 크게 뜀");
                prev = f;
            }
        }

        [Test]
        public void BadSpeedKeepsSceneFov()
        {
            Assert.AreEqual(Base, SpeedFov.TargetFov(Base, float.NaN), 1e-4f);
            Assert.AreEqual(Base, SpeedFov.TargetFov(Base, float.PositiveInfinity), 1e-4f);
            Assert.AreEqual(Base, SpeedFov.TargetFov(Base, -3f), 1e-4f);
        }

        [Test]
        public void SmallWobbleIsIgnored()
        {
            Assert.AreEqual(10f, SpeedFov.Hold(10f, 10.3f), 1e-4f);
            Assert.AreEqual(10f, SpeedFov.Hold(10f, 9.75f), 1e-4f);
            Assert.AreEqual(10.4f, SpeedFov.Hold(10f, 10.4f), 1e-4f);
            Assert.AreEqual(10f, SpeedFov.Hold(10f, float.NaN), 1e-4f);
        }

        // FollowCamera와 같은 SmoothDamp: 6 → 12 km/h로 바뀌면 2초쯤에 거의 다 따라가고 넘치지 않음(초당 30장)
        [Test]
        public void FollowsSpeedChangeInAboutTwoSeconds()
        {
            float from = SpeedFov.TargetFov(Base, 6f), to = SpeedFov.TargetFov(Base, 12f);
            float fov = from, vel = 0f, at1 = 0f, max = from;
            const float dt = 1f / 30f;
            for (int i = 1; i <= 90; i++)
            {
                fov = Mathf.SmoothDamp(fov, to, ref vel, SpeedFov.SmoothSec, Mathf.Infinity, dt);
                if (i == 30) at1 = fov;
                if (i <= 60) max = Mathf.Max(max, fov);
                if (i == 60) Assert.Greater((fov - from) / (to - from), 0.9f, "2초에 90% 넘게");
            }
            float p1 = (at1 - from) / (to - from);
            Assert.That(p1, Is.InRange(0.6f, 0.8f), "1초에 70%쯤(천천히, 너무 굼뜨지도 않게)");
            Assert.LessOrEqual(max, to + 1e-3f, "넘치지 않음");
        }

        [Test]
        public void SceneFovKeepsRigAsIs()
        {
            var r = SpeedFov.Frame(Base, Base, Seen, 10f);
            Assert.AreEqual(4.6f, r.Distance, 1e-5f);
            Assert.AreEqual(2.2f, r.Height, 1e-5f);
            Assert.AreEqual(1.2f, r.LookHeight, 1e-5f);
        }

        // 진짜 카메라로 찍어 비교: 시야각을 넓혀도 아바타 크기·자리와 지평선 높이가 그대로, 카메라는 가까이
        [TestCase(62f)]
        [TestCase(68f)]
        [TestCase(70.75f)]
        public void WiderFovKeepsAvatarAndHorizonInPlace(float fov)
        {
            var go = new GameObject("SpeedFovTestCam");
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.aspect = 9f / 19.5f; // 세로 아이폰
                var before = Shoot(cam, Base, SpeedFov.Frame(Base, Base, Seen, 10f));
                var rig = SpeedFov.Frame(Base, fov, Seen, 10f);
                var after = Shoot(cam, fov, rig);
                Assert.Less(rig.Distance, 4.6f, "넓히면 가까이");
                Assert.AreEqual(before.body, after.body, 1e-3f, "아바타 몸 자리");
                Assert.AreEqual(before.horizon, after.horizon, 1e-3f, "지평선 높이");
                Assert.AreEqual(before.size, after.size, 0.01f * before.size, "아바타 크기");
            }
            finally { Object.DestroyImmediate(go); }
        }

        // 평지에서 아바타(발 0, 몸 PivotHeight, 머리 1.8 m)를 화면 세로 위치(0–1)로
        static (float body, float horizon, float size) Shoot(Camera cam, float fov, SpeedFov.Rig rig)
        {
            cam.fieldOfView = fov;
            cam.transform.position = new Vector3(0f, rig.Height, -rig.Distance);
            cam.transform.LookAt(new Vector3(0f, rig.LookHeight, 10f));
            float body = cam.WorldToViewportPoint(new Vector3(0f, SpeedFov.PivotHeight, 0f)).y;
            float horizon = cam.WorldToViewportPoint(new Vector3(0f, rig.Height, 1e5f)).y;
            float size = cam.WorldToViewportPoint(new Vector3(0f, 1.8f, 0f)).y - cam.WorldToViewportPoint(Vector3.zero).y;
            return (body, horizon, size);
        }
    }
}
