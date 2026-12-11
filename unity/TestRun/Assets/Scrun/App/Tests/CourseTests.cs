using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine.UIElements;

namespace Scrun.App.Tests
{
    // 코스 화면(계획 0022): 서버 응답 읽기, 코스 → 맵 씬(계획 0097), 문구
    public class CourseTests
    {

        SynchronizationContext savedContext;
        FakeHttp http;
        CoursesApi courses;

        [SetUp]
        public void SetUp()
        {
            savedContext = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            http = new FakeHttp();
            var session = new Session(new MemorySecureStore());
            session.SetTokens("access", "refresh");
            courses = new CoursesApi(new ApiClient(http, session, () => "http://test"));
        }

        [TearDown]
        public void TearDown() => SynchronizationContext.SetSynchronizationContext(savedContext);

        static HttpResponse Ok(string data) => new HttpResponse
        {
            Status = 200,
            Body = "{\"resultType\":\"SUCCESS\",\"success\":{\"data\":" + data + "},\"error\":null,\"meta\":{\"requestId\":\"req_ok\"}}"
        };

        static HttpResponse Fail(int status, string code) => new HttpResponse
        {
            Status = status,
            Body = "{\"resultType\":\"FAIL\",\"success\":null,\"error\":{\"code\":\"" + code +
                   "\",\"message\":\"m\",\"details\":null},\"meta\":{\"requestId\":\"req_fail\"}}"
        };

        static T Run<T>(Task<T> t)
        {
            Assert.IsTrue(t.IsCompleted, "가짜 응답이면 바로 끝나야 함");
            return t.GetAwaiter().GetResult();
        }

        // ---------- 서버 응답(docs/api/examples의 모양) ----------
        [Test]
        public void ListReadsServerCourses()
        {
            http.Handler = _ => Ok("[{\"courseId\":\"crs_space_loop\",\"name\":\"우주 루프\",\"type\":\"LOOP_3D\"," +
                                   "\"lengthM\":3000,\"runnersNow\":3,\"thumbnailUrl\":null}]");
            var list = Run(courses.ListAsync());
            Assert.AreEqual(1, list.Count);
            Assert.AreEqual("crs_space_loop", list[0].CourseId);
            Assert.AreEqual(3000, list[0].LengthM);
            Assert.AreEqual(3, list[0].RunnersNow);
            Assert.IsNull(list[0].ThumbnailUrl);
            Assert.AreEqual("GET", http.Sent[0].Method);
            StringAssert.EndsWith("/v1/courses", http.Sent[0].Url);
            Assert.AreEqual("Bearer access", http.Sent[0].Headers["Authorization"]);
        }

        [Test]
        public void DetailReadsExtraFields()
        {
            http.Handler = _ => Ok("{\"courseId\":\"crs_space_loop\",\"name\":\"우주 루프\",\"type\":\"LOOP_3D\",\"lengthM\":3000," +
                                   "\"runnersNow\":0,\"thumbnailUrl\":null,\"description\":\"d\",\"mood\":\"m\",\"maxRunnersPerMap\":20}");
            var c = Run(courses.GetAsync("crs_space_loop"));
            Assert.AreEqual(20, c.MaxRunnersPerMap);
            Assert.AreEqual("m", c.Mood);
            StringAssert.EndsWith("/v1/courses/crs_space_loop", http.Sent[0].Url);
        }

        [Test]
        public void EnterPostsAndReadsEntry()
        {
            http.Handler = _ => new HttpResponse
            {
                Status = 201,
                Body = "{\"resultType\":\"SUCCESS\",\"success\":{\"data\":{\"mapInstanceId\":\"map_crs_space_loop\"," +
                       "\"courseId\":\"crs_space_loop\",\"entryPositionM\":1574.3,\"realtime\":null}},\"error\":null,\"meta\":{}}"
            };
            var e = Run(courses.EnterAsync("crs_space_loop"));
            Assert.AreEqual("POST", http.Sent[0].Method);
            StringAssert.EndsWith("/v1/courses/crs_space_loop/entries?trimMode=ask", http.Sent[0].Url);
            Assert.AreEqual("map_crs_space_loop", e.MapInstanceId);
            Assert.AreEqual(1574.3f, e.EntryPositionM, 0.01f);
            Assert.IsNull(e.Realtime);
            Assert.AreEqual(1f, e.DistanceTrim, "옛 서버(칸 없음)면 배율 1(계획 0116)");
            Assert.IsFalse(e.RecalibrateSuggested);
        }

        [Test]
        public void EnterSendsPlaceAndReadsTrim()
        {
            http.Handler = _ => new HttpResponse
            {
                Status = 201,
                Body = "{\"resultType\":\"SUCCESS\",\"success\":{\"data\":{\"mapInstanceId\":\"map_crs_space_loop\"," +
                       "\"courseId\":\"crs_space_loop\",\"entryPositionM\":10,\"realtime\":null," +
                       "\"distanceTrim\":0.9703,\"recalibrateSuggested\":true}},\"error\":null,\"meta\":{}}"
            };
            var e = Run(courses.EnterAsync("crs_space_loop", "pl_abc12345"));
            StringAssert.EndsWith("/v1/courses/crs_space_loop/entries?trimMode=ask&placeId=pl_abc12345", http.Sent[0].Url);
            Run(courses.EnterAsync("crs_space_loop", keepTrim: true));
            StringAssert.EndsWith("/v1/courses/crs_space_loop/entries?trimMode=keep", http.Sent[1].Url, "[이대로 달리기]로 답하고 다시 입장");
            Assert.AreEqual(0.9703f, e.DistanceTrim, 1e-5f);
            Assert.IsTrue(e.RecalibrateSuggested);
        }

        // 거리 배율(계획 0116): 서버 한도 ±10% 밖·NaN이면 앱도 1로(속도를 크게 틀지 않게)
        [TestCase(0.97f, 0.97f)]
        [TestCase(1.1f, 1.1f)]
        [TestCase(0.9f, 0.9f)]
        [TestCase(1.2f, 1f)]
        [TestCase(0.5f, 1f)]
        [TestCase(0f, 1f)]
        [TestCase(float.NaN, 1f)]
        public void TrimOutsideLimitIsOne(float given, float used)
        {
            try
            {
                RunLink.DistanceTrim = given;
                Assert.AreEqual(used, RunLink.DistanceTrim, 1e-6f);
            }
            finally { RunLink.End(); }
            Assert.AreEqual(1f, RunLink.DistanceTrim, "맵을 나가면 1");
        }

        [Test]
        public void TrimMultipliesShownSpeedAlsoInBatteryRun()
        {
            try
            {
                RunLink.DistanceTrim = 0.95f;
                Assert.AreEqual(9.5f, RunLink.ShownSpeedKmh(10f), 1e-5f);
                BatteryTestRun.DebugBuildOverride = true;
                BatteryTestRun.Set(true);
                Assert.AreEqual(BatteryTestRun.Kmh * 0.95f, RunLink.ShownSpeedKmh(3f), 1e-5f, "서버가 거리 ÷ 배율로 원본을 구하므로 같이 곱함");
            }
            finally
            {
                BatteryTestRun.Set(false);
                BatteryTestRun.DebugBuildOverride = null;
                RunLink.End();
            }
            Assert.AreEqual(10f, RunLink.ShownSpeedKmh(10f), 1e-5f, "맵을 나가면 배율 1");
        }

        [TestCase(409, "COURSE_FULL")]
        [TestCase(409, "CALIBRATION_REQUIRED")]
        [TestCase(404, "COURSE_NOT_FOUND")]
        public void EnterFailureKeepsCode(int status, string code)
        {
            http.Handler = _ => Fail(status, code);
            var ex = Assert.Throws<ApiException>(() => Run(courses.EnterAsync("crs_space_loop")));
            Assert.AreEqual(ApiFailure.Server, ex.Failure);
            Assert.AreEqual(code, ex.Code);
            Assert.IsNotNull(CourseText.Failure(code), "화면이 직접 안내하는 실패");
        }

        // ---------- 앱 → 맵 씬 ----------
        [Test]
        public void LaunchIsTakenOnce()
        {
            MapLaunch.Store(new MapEntry { CourseId = "crs_space_loop", EntryPositionM = 120.5f });
            Assert.IsTrue(MapLaunch.HasPending);
            var r = MapLaunch.Take();
            Assert.AreEqual("crs_space_loop", r.CourseId);
            Assert.AreEqual(120.5f, r.EntryPositionM, 0.001f);
            Assert.IsNull(MapLaunch.Take(), "두 번 적용되지 않게");
        }

        // 코스 → 맵 씬(계획 0066·0097): 맵은 우주 루프 하나. 옛 섬 코스·앱이 모르는 새 코스는 맵 없음
        [Test]
        public void SpaceLoopHasMap()
        {
            Assert.AreEqual("SpaceLoop", MapLaunch.SceneOf("crs_space_loop"));
            Assert.IsTrue(MapLaunch.HasMap("crs_space_loop"));
            Assert.IsTrue(MapLaunch.IsMapScene("SpaceLoop"));
        }

        [TestCase("crs_lake_loop")]
        [TestCase("crs_island_tour")]
        [TestCase("crs_new_course")]
        [TestCase("")]
        [TestCase(null)]
        public void OtherCoursesHaveNoMap(string courseId)
        {
            MapLaunch.Clear();
            Assert.IsNull(MapLaunch.SceneOf(courseId));
            Assert.IsFalse(MapLaunch.HasMap(courseId));
            Assert.Throws<ArgumentException>(() => MapLaunch.Store(new MapEntry { CourseId = courseId }));
            Assert.IsFalse(MapLaunch.HasPending, "맵이 없는 코스는 남기지 않음");
        }

        [Test]
        public void IslandIsNotAMapScene() => Assert.IsFalse(MapLaunch.IsMapScene("Island01"), "빌드에서 빠진 옛 섬 맵");

        [Test]
        public void PendingBelongsToItsScene()
        {
            MapLaunch.Store(new MapEntry { CourseId = "crs_space_loop", EntryPositionM = 0f });
            Assert.IsTrue(MapLaunch.IsPendingFor("SpaceLoop"));
            Assert.IsFalse(MapLaunch.IsPendingFor("Island01"), "다른 씬이 우주 루프 요청을 가져가지 않게");
            Assert.AreEqual("SpaceLoop", MapLaunch.Take().SceneName);
            Assert.IsFalse(MapLaunch.IsPendingFor("SpaceLoop"));
        }

        [Test]
        public void ClearDropsPending()
        {
            MapLaunch.Store(new MapEntry { CourseId = "crs_space_loop", EntryPositionM = 1f });
            MapLaunch.Clear();
            Assert.IsFalse(MapLaunch.HasPending);
        }

        // ---------- 문구 ----------
        [TestCase(6671, "6.7km")]
        [TestCase(10884, "10.9km")]
        [TestCase(3000, "3.0km")]
        [TestCase(1050, "1.1km")] // 0.05는 올림(float 나눗셈이면 1.0)
        [TestCase(1049, "1.0km")]
        public void KmHasOneDecimal(int m, string text) => Assert.AreEqual(text, CourseText.Km(m));

        [TestCase("우주 루프", "우")]
        [TestCase("🏝️ 섬 일주", "🏝️")] // 이모지(서로게이트 쌍 + 변형 선택자)를 반쪽만 자르지 않음
        [TestCase("", "")]
        [TestCase(null, "")]
        public void InitialIsOneTextElement(string name, string expected) => Assert.AreEqual(expected, CourseText.Initial(name));

        [Test]
        public void RunnersText()
        {
            Assert.AreEqual("지금 달리는 사람 없음", CourseText.RunningNow(0));
            Assert.AreEqual("지금 3명 달리는 중", CourseText.RunningNow(3));
        }

        [Test]
        public void OtherFailuresUseCommonNotice() => Assert.IsNull(CourseText.Failure("RATE_LIMITED"));

        [Test]
        public void LapAndPeopleCount()
        {
            Assert.AreEqual("한 바퀴 6.7km", CourseText.Lap(6671));
            Assert.AreEqual("0명", CourseText.PeopleCount(-1));
        }

        // ---------- 목록 거르기(C-01, 칩은 계획 0091 PR 3에서 뺌) ----------
        [Test]
        public void FilterDropsVideoAndKeepsOrder()
        {
            var all = new List<Course>
            {
                new Course { CourseId = "crs_a", Type = "LOOP_3D", RunnersNow = 0 },
                new Course { CourseId = "crs_v", Type = CourseText.VideoType, RunnersNow = 5 },
                null,
                new Course { CourseId = "crs_b", Type = "LOOP_3D", RunnersNow = 2 },
            };
            CollectionAssert.AreEqual(new[] { "crs_a", "crs_b" },
                                      CourseListScreen.Filter(all).ConvertAll(c => c.CourseId));
            Assert.IsEmpty(CourseListScreen.Filter(null));
        }

        // 코스 카드 친구 줄(홈에서 옮김): 이 코스·이름 있는 친구만, 둘까지 이름 + 외 N명
        [Test]
        public void FriendsRunningLine()
        {
            RunningFriend F(string name, string course) => new RunningFriend { UserId = name, Nickname = name, CourseId = course };
            var all = new List<RunningFriend> { F("지민", "crs_a"), null, F("하준", "crs_a"), F("", "crs_a"), F("도윤", "crs_b"), F("서연", "crs_a") };
            var mine = CourseText.FriendsOnCourse(all, "crs_a");
            Assert.AreEqual(3, mine.Count);
            Assert.AreEqual("지민 · 하준 외 1명 달리는 중", CourseText.FriendsRunning(mine));
            Assert.AreEqual("지민 · 하준 달리는 중", CourseText.FriendsRunning(mine.GetRange(0, 2)));
            Assert.AreEqual("도윤 달리는 중", CourseText.FriendsRunning(CourseText.FriendsOnCourse(all, "crs_b")));
            Assert.AreEqual("", CourseText.FriendsRunning(CourseText.FriendsOnCourse(all, "crs_c")));
            Assert.AreEqual(2, CourseParts.FriendsRunning(mine).Q(className: "cl-friend-faces").childCount, "얼굴은 둘까지");
        }

        // C-03 "먼저 속도 보정이 필요해요" 시트(프로토 12/03): 제목, 단계 칩 셋, 보정 시작·닫기
        [Test]
        public void CalibrationSheetHasTitleChipsAndButtons()
        {
            var root = new VisualElement();
            var sheet = CourseParts.CalibrationSheet(root, () => { });
            Assert.IsTrue(sheet.Open);
            Assert.AreEqual(CourseText.CalibTitle, root.Q<Label>(className: "fr-sheet-title").text);
            Assert.AreEqual(3, root.Q(className: "fr-sheet-chips").childCount);
            Assert.IsNotNull(root.Q<Button>("calib-start"));
            Assert.IsNotNull(root.Q<Button>("calib-close"));
            sheet.Close();
            Assert.IsFalse(sheet.Open);
        }

        // I-07(프로토 12/03 offline): 망이 없으면 머물며 한 줄, 생기면 onRetry 한 번, 뒤로는 onBack
        [Test]
        public void OfflineScreenRetriesOnlyWithNetwork()
        {
            var saved = StateView.HasNetwork;
            try
            {
                var tabBar = new VisualElement();
                foreach (var n in new[] { "home", "records", "friends", "me" }) tabBar.Add(new Button { name = "tab-" + n });
                var nav = new Navigator(new VisualElement(), tabBar, _ => new PlaceholderScreen("tab", ""));
                int retried = 0, back = 0;
                var s = new OfflineScreen(() => retried++, () => back++);
                nav.ShowTabs();
                nav.Push(s);
                Assert.AreEqual(CourseText.NoNetworkTitle, s.Root.Q<Label>("title").text);
                Assert.IsFalse(s.StillShown);

                bool net = false;
                StateView.HasNetwork = () => net;
                s.Retry();
                Assert.AreEqual(0, retried);
                Assert.IsTrue(s.StillShown, "아직 연결되지 않았어요");

                net = true;
                s.Retry();
                s.Retry();
                Assert.AreEqual(1, retried, "한 번만");
                Assert.IsTrue(s.OnBack());
                Assert.AreEqual(0, back, "이미 떠남");
            }
            finally { StateView.HasNetwork = saved; }
        }
    }
}
