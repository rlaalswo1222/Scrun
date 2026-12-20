using System;
using System.Text.RegularExpressions;
using System.Threading;
using NUnit.Framework;
using UnityEngine;

namespace Scrun.App.Tests
{
    // 헬스장마다 보정(계획 0115): 장소 목록·장소 판단·입장 판단·장소별 보정 불러오기
    public class GymPlacesTests
    {
        static readonly DateTime T0 = new DateTime(2026, 12, 9, 6, 0, 0, DateTimeKind.Utc);
        const double ALat = 37.5665, ALon = 126.9780;
        const double MPerDegLat = 111195; // 위도 1도(m, 지구 반지름 6371 km)

        static LocationFix At(double northM, float acc = 30f) => new LocationFix(ALat + northM / MPerDegLat, ALon, acc);

        SynchronizationContext savedContext;

        [SetUp]
        public void SetUp()
        {
            savedContext = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null); // await 뒤가 바로 이어지게
            PlaceCheck.Reset();
        }

        [TearDown]
        public void TearDown()
        {
            PlaceCheck.Reset();
            CalibrationStore.ClearPending();
            CalibrationStore.SetLoadedPlaceForTests(null);
            SynchronizationContext.SetSynchronizationContext(savedContext);
        }

        [Test]
        public void 거리는_위도_1000m를_1000m로_잰다() =>
            Assert.AreEqual(1000, GeoMath.DistanceM(ALat, ALon, At(1000).Lat, ALon), 1.0);

        [Test]
        public void 반경_200m_안이면_같은_헬스장_넘으면_아님()
        {
            var g = new GymPlaces();
            g.AddAnchor("pl_aaaaaaaaaaaaaaaa", At(0), T0);
            Assert.AreEqual("pl_aaaaaaaaaaaaaaaa", g.Match(At(190))?.Id);
            Assert.IsNull(g.Match(At(210)));
        }

        [Test]
        public void 가장_가까운_헬스장을_고른다()
        {
            var g = new GymPlaces();
            g.AddAnchor("pl_aaaaaaaaaaaaaaaa", At(0), T0);
            g.AddAnchor("pl_bbbbbbbbbbbbbbbb", At(300), T0);
            Assert.AreEqual("pl_bbbbbbbbbbbbbbbb", g.Match(At(180))?.Id);
            Assert.AreEqual("pl_aaaaaaaaaaaaaaaa", g.Nearest(At(-500)).place.Id);
        }

        [TestCase(30f, true)]
        [TestCase(150f, true)]
        [TestCase(151f, false)]  // 실내에서 크게 튄 값
        [TestCase(3000f, false)] // 대략적 위치
        [TestCase(0f, false)]
        public void 오차가_크면_판단에_안_쓴다(float acc, bool usable) =>
            Assert.AreEqual(usable, GymPlaces.Usable(At(0, acc)));

        [Test]
        public void 위치가_없으면_판단에_안_쓴다() => Assert.IsFalse(GymPlaces.Usable(null));

        [Test]
        public void 기준점은_30m_안이면_안_늘리고_5개를_넘으면_첫_점은_남긴다()
        {
            var g = new GymPlaces();
            g.AddAnchor("pl_aaaaaaaaaaaaaaaa", At(0), T0);
            g.AddAnchor("pl_aaaaaaaaaaaaaaaa", At(20), T0);
            Assert.AreEqual(1, g.Places[0].Anchors.Count);
            for (int i = 1; i <= 6; i++) g.AddAnchor("pl_aaaaaaaaaaaaaaaa", At(i * 100), T0);
            var anchors = g.Places[0].Anchors;
            Assert.AreEqual(GymPlaces.MaxAnchors, anchors.Count);
            Assert.AreEqual(ALat, anchors[0].Lat, 1e-9, "처음 보정한 자리는 남김");
            Assert.AreEqual(At(600).Lat, anchors[anchors.Count - 1].Lat, 1e-9, "방금 넣은 자리도 남김");
        }

        [Test]
        public void 저장했다_읽으면_같고_깨진_값은_빈_목록()
        {
            var g = new GymPlaces();
            g.AddAnchor("pl_aaaaaaaaaaaaaaaa", At(0), T0);
            var back = GymPlaces.Parse(g.ToJson());
            Assert.AreEqual("pl_aaaaaaaaaaaaaaaa", back.Places[0].Id);
            Assert.AreEqual(ALat, back.Places[0].Anchors[0].Lat, 1e-9);
            Assert.AreEqual(T0.Ticks, back.Places[0].LastUsedTicks);
            Assert.IsTrue(GymPlaces.Parse("{깨짐").IsEmpty);
            Assert.IsTrue(GymPlaces.Parse("").IsEmpty);
            Assert.IsTrue(GymPlaces.Parse("{\"Places\":[{\"Id\":\"pl_x\",\"Anchors\":[]}]}").IsEmpty, "기준점 없는 장소는 버림");
        }

        [Test]
        public void 새_장소_ID는_서버_모양에_맞는다() =>
            StringAssert.IsMatch(@"^pl_[A-Za-z0-9]{8,60}$", GymPlaces.NewId()); // backend schemas/user.py PLACE_ID_PATTERN

        [Test]
        public void 장소_판단()
        {
            var g = new GymPlaces();
            Assert.AreEqual(PlaceKind.New, PlaceCheck.Decide(At(0), g).Kind, "아는 곳이 없으면 새 장소");
            g.AddAnchor("pl_aaaaaaaaaaaaaaaa", At(0), T0);
            var known = PlaceCheck.Decide(At(50), g);
            Assert.AreEqual(PlaceKind.Known, known.Kind);
            Assert.AreEqual("pl_aaaaaaaaaaaaaaaa", known.QueryPlaceId);
            Assert.AreEqual(PlaceKind.New, PlaceCheck.Decide(At(1000), g).Kind);
            Assert.AreEqual(PlaceKind.Unknown, PlaceCheck.Decide(At(0, 500f), g).Kind);
            Assert.IsNull(PlaceCheck.Decide(At(1000), g).QueryPlaceId, "새 장소는 서버에 장소로 묻지 않음");
        }

        [TestCase(PlaceKind.Known, true, true, EntryCalibration.Go)]
        [TestCase(PlaceKind.Known, false, true, EntryCalibration.Calibrate)]
        [TestCase(PlaceKind.New, false, true, EntryCalibration.AskNewPlace)]
        [TestCase(PlaceKind.New, false, false, EntryCalibration.Calibrate)] // 처음 보정
        [TestCase(PlaceKind.Unknown, false, true, EntryCalibration.Go)]     // 위치를 모르면 지금처럼 최근 보정
        [TestCase(PlaceKind.Unknown, false, false, EntryCalibration.Calibrate)]
        public void 입장_판단(PlaceKind kind, bool hasForPlace, bool hasAny, EntryCalibration expected) =>
            Assert.AreEqual(expected, PlaceCheck.DecideEntry(kind, hasForPlace, hasAny));

        FakeNative Fake(LocationAccess start, double northM = 0, float acc = 30f)
        {
            var cfg = new FakeNativeConfig
            {
                requestDelaySec = 0f, locationDelaySec = 0f, locationStart = start,
                latitude = At(northM).Lat, longitude = ALon, locationAccuracyM = acc,
            };
            return new FakeNative(cfg);
        }

        PlaceResult Resolve(ILocation loc, GymPlaces g, bool ask, DateTime now)
        {
            var t = PlaceCheck.ResolveAsync(loc, g, ask, now);
            Assert.IsTrue(t.IsCompleted, "가짜 위치는 기다리지 않음");
            return t.Result;
        }

        [Test]
        public void 위치_권한이_없으면_장소_모름()
        {
            var g = new GymPlaces();
            Assert.AreEqual(PlaceKind.Unknown, Resolve(Fake(LocationAccess.Denied), g, true, T0).Kind);
            Assert.AreEqual(PlaceKind.Unknown, Resolve(Fake(LocationAccess.Approximate), g, true, T0).Kind);
            Assert.AreEqual(PlaceKind.Unknown, Resolve(Fake(LocationAccess.NotDetermined), g, false, T0).Kind, "묻지 않기로 하면 팝업 없음");
        }

        [Test]
        public void 처음이면_팝업에서_허용하고_위치를_얻는다()
        {
            var fake = Fake(LocationAccess.NotDetermined);
            var r = Resolve(fake, new GymPlaces(), true, T0);
            Assert.AreEqual(LocationAccess.Granted, fake.Access);
            Assert.AreEqual(PlaceKind.New, r.Kind);
            Assert.AreSame(r, PlaceCheck.Current);
        }

        [Test]
        public void 위치를_못_얻으면_장소_모름()
        {
            var fails = new FakeNativeConfig { locationStart = LocationAccess.Granted, locationFails = true, locationDelaySec = 0f };
            Assert.AreEqual(PlaceKind.Unknown, Resolve(new FakeNative(fails), new GymPlaces(), true, T0).Kind);
            Assert.AreEqual(PlaceKind.Unknown, Resolve(Fake(LocationAccess.Granted, 0, 400f), new GymPlaces(), true, T0).Kind);
        }

        [Test]
        public void 얻은_위치는_2분_안에만_다시_쓴다()
        {
            var g = new GymPlaces();
            g.AddAnchor("pl_aaaaaaaaaaaaaaaa", At(0), T0);
            Assert.AreEqual(PlaceKind.Known, Resolve(Fake(LocationAccess.Granted, 0), g, true, T0).Kind);
            Assert.AreEqual(PlaceKind.Known, Resolve(Fake(LocationAccess.Granted, 2000), g, true, T0.AddSeconds(90)).Kind, "90초 뒤: 같은 위치");
            Assert.AreEqual(PlaceKind.New, Resolve(Fake(LocationAccess.Granted, 2000), g, true, T0.AddMinutes(3)).Kind, "3분 뒤: 새로 얻음");
        }

        [Test]
        public void 재보정은_마지막으로_쓴_헬스장으로()
        {
            var g = new GymPlaces();
            PlaceCheck.UseLastPlace(g);
            Assert.AreEqual(PlaceKind.Unknown, PlaceCheck.Current.Kind, "아는 곳이 없으면 장소 없는 보정");
            g.AddAnchor("pl_aaaaaaaaaaaaaaaa", At(0), T0);
            g.AddAnchor("pl_bbbbbbbbbbbbbbbb", At(5000), T0.AddDays(1));
            g.Touch("pl_aaaaaaaaaaaaaaaa", T0.AddDays(2));
            PlaceCheck.UseLastPlace(g);
            Assert.AreEqual("pl_aaaaaaaaaaaaaaaa", PlaceCheck.PlaceIdForSave(g, T0.AddDays(3)));
        }

        [Test]
        public void 새_장소에서_보정을_저장하면_그_위치로_장소가_생긴다()
        {
            var g = new GymPlaces();
            PlaceCheck.SetCurrentForTests(PlaceResult.New(At(0)));
            string id = PlaceCheck.PlaceIdForSave(g, T0);
            StringAssert.StartsWith("pl_", id);
            Assert.AreEqual(id, g.Match(At(10))?.Id);
            Assert.AreEqual(PlaceKind.Known, PlaceCheck.Current.Kind);
            Assert.AreEqual(id, PlaceCheck.PlaceIdForSave(g, T0), "다시 저장하면 같은 장소");
        }

        [Test]
        public void 위치를_모르면_장소_없는_보정()
        {
            PlaceCheck.SetCurrentForTests(PlaceResult.Unknown);
            var g = new GymPlaces();
            Assert.IsNull(PlaceCheck.PlaceIdForSave(g, T0));
            Assert.IsTrue(g.IsEmpty);
        }

        [Test]
        public void 전에_보정한_곳이에요는_가장_가까운_헬스장에_이_위치를_더한다()
        {
            var g = new GymPlaces();
            g.AddAnchor("pl_aaaaaaaaaaaaaaaa", At(0), T0);
            g.AddAnchor("pl_bbbbbbbbbbbbbbbb", At(5000), T0);
            PlaceCheck.SetCurrentForTests(PlaceResult.New(At(400)));
            Assert.AreEqual("pl_aaaaaaaaaaaaaaaa", PlaceCheck.AdoptHere(g, null, T0));
            Assert.AreEqual("pl_aaaaaaaaaaaaaaaa", g.Match(At(400))?.Id, "다음엔 묻지 않음");
            Assert.AreEqual("pl_aaaaaaaaaaaaaaaa", PlaceCheck.Current.QueryPlaceId);
        }

        [Test]
        public void 아는_헬스장이_없으면_서버_보정의_장소_ID로_만든다()
        {
            var g = new GymPlaces();
            PlaceCheck.SetCurrentForTests(PlaceResult.New(At(0)));
            Assert.AreEqual("pl_cccccccccccccccc", PlaceCheck.AdoptHere(g, "pl_cccccccccccccccc", T0));
            Assert.AreEqual("pl_cccccccccccccccc", g.Match(At(0))?.Id);
        }

        [Test]
        public void 아는_장소가_아니면_전에_보정한_곳을_쓸_수_없다()
        {
            PlaceCheck.SetCurrentForTests(PlaceResult.Unknown);
            Assert.Throws<InvalidOperationException>(() => PlaceCheck.AdoptHere(new GymPlaces(), null, T0));
        }

        FakeSpeedSensor Sensor()
        {
            var cfg = new FakeNativeConfig { requestDelaySec = 0f, hasCalibration = false };
            var native = new FakeNative(cfg);
            return new FakeSpeedSensor(cfg, native, native, () => 0);
        }

        [Test]
        public void 센서에_같은_헬스장_보정이_있으면_서버를_부르지_않는다()
        {
            var s = Sensor();
            s.LoadCalibration(FakeSpeedSensor.SampleModel().ToJson());
            CalibrationStore.SetLoadedPlaceForTests("pl_aaaaaaaaaaaaaaaa");
            var t = CalibrationStore.EnsureLoadedAsync(s, "pl_aaaaaaaaaaaaaaaa"); // Api를 부르면 테스트 환경엔 서버가 없어 실패
            Assert.IsTrue(t.IsCompleted && !t.IsFaulted);
            Assert.AreEqual(CalibrationLoad.Loaded, t.Result);
            Assert.IsTrue(CalibrationStore.SensorHasFor(s, null), "장소 모름이면 어느 보정이든");
        }

        [Test]
        public void 다른_헬스장_보정이_들어_있으면_비우고_이_헬스장의_못_올린_보정을_넣는다()
        {
            var s = Sensor();
            var other = FakeSpeedSensor.SampleModel().ToJson();
            s.LoadCalibration(other);
            CalibrationStore.SetLoadedPlaceForTests("pl_aaaaaaaaaaaaaaaa");
            Assert.IsFalse(CalibrationStore.SensorHasFor(s, "pl_bbbbbbbbbbbbbbbb"));
            PlayerPrefs.SetString("Scrun.Calibration.Pending", other);
            PlayerPrefs.SetString("Scrun.Calibration.PendingPlace", "pl_bbbbbbbbbbbbbbbb");
            var t = CalibrationStore.EnsureLoadedAsync(s, "pl_bbbbbbbbbbbbbbbb");
            Assert.IsTrue(t.IsCompleted && !t.IsFaulted);
            Assert.AreEqual(CalibrationLoad.Loaded, t.Result);
            Assert.IsTrue(CalibrationStore.SensorHasFor(s, "pl_bbbbbbbbbbbbbbbb"));
            Assert.IsFalse(CalibrationStore.SensorHasFor(s, "pl_aaaaaaaaaaaaaaaa"));
        }

        [Test]
        public void 다른_헬스장의_못_올린_보정은_이_헬스장_것으로_치지_않는다()
        {
            PlayerPrefs.SetString("Scrun.Calibration.Pending", FakeSpeedSensor.SampleModel().ToJson());
            PlayerPrefs.SetString("Scrun.Calibration.PendingPlace", "pl_aaaaaaaaaaaaaaaa");
            Assert.IsTrue(CalibrationStore.PendingFor("pl_aaaaaaaaaaaaaaaa"));
            Assert.IsFalse(CalibrationStore.PendingFor("pl_bbbbbbbbbbbbbbbb"));
            Assert.IsTrue(CalibrationStore.PendingFor(null));
        }

        [Test]
        public void 올리는_본문에_장소_ID가_실린다()
        {
            var body = CalibrationStore.ToUpload(FakeSpeedSensor.SampleModel().ToJson(), "pl_aaaaaaaaaaaaaaaa");
            Assert.AreEqual("pl_aaaaaaaaaaaaaaaa", body.PlaceId);
            Assert.IsNull(CalibrationStore.ToUpload(FakeSpeedSensor.SampleModel().ToJson()).PlaceId);
        }
    }
}
