using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine.UIElements;

namespace Scrun.App.Tests
{
    // 계획 0057 → 0091 PR 3(홈 B-01–B-04, 프로토 12/03): 상태 고르기·궤도 카드·이름판·말풍선·코스 글자. 서버 호출 없이(Show에 응답을 바로 넣음)
    public class HomeTests
    {
        static readonly RunSummary OneRun = new RunSummary { RunId = "run_1", StartedAt = DateTime.UtcNow, Verification = VerifyStatus.Unverified };

        static HomeData Data(int? target = null, int done = 0, bool runs = true, int friends = 0) => new HomeData
        {
            Nickname = "러너123",
            WeeklyGoal = new WeeklyGoal { TargetCount = target, DoneCount = done },
            Progress = new Progress { Level = 2, XpM = 4400, NextLevelAtM = 10000, NextLevelRemainingM = 5600, OutfitStage = 2,
                                      LevelStartsM = new List<int> { 0, 3000, 10000, 25000, 50000, 100000 } },
            RecentRuns = runs ? new List<RunSummary> { OneRun } : new List<RunSummary>(),
            RunningFriends = Friends(friends),
        };

        static List<RunningFriend> Friends(int n)
        {
            var list = new List<RunningFriend>();
            for (int i = 0; i < n; i++)
                list.Add(new RunningFriend { UserId = "u" + i, Nickname = "비락식혜" + i, CourseId = "crs_lake_loop", CourseName = "노을 호수 한 바퀴", DistanceM = 3200 });
            return list;
        }

        static HomeScreen Screen(HomeData h)
        {
            var s = new HomeScreen();
            s.Create(null);
            s.Show(h);
            return s;
        }

        static string Text(HomeScreen s, string name) => s.Root.Q<Label>(name).text;
        static bool Shown(HomeScreen s, string name) => s.Root.Q(name).IsVisible();

        // ---------- 상태 고르기(정할 것 4 가: 끝낸 러닝 0개 = 첫 이용, 목표가 있어도) ----------
        [Test]
        public void PicksStateFromRunsAndGoal()
        {
            Assert.AreEqual(HomeText.State.First, HomeText.Pick(Data(runs: false)));
            Assert.AreEqual(HomeText.State.First, HomeText.Pick(Data(target: 3, runs: false)), "온보딩에서 목표를 정했어도 기록이 없으면 B-04");
            Assert.AreEqual(HomeText.State.NoGoal, HomeText.Pick(Data()));
            Assert.AreEqual(HomeText.State.Progress, HomeText.Pick(Data(3, 2)));
            Assert.AreEqual(HomeText.State.Done, HomeText.Pick(Data(3, 3)));
            Assert.AreEqual(HomeText.State.Done, HomeText.Pick(Data(3, 4)));
            Assert.AreEqual(HomeText.State.First, HomeText.Pick(null));
        }

        // E-01·오프라인 결과의 평균 페이스는 서버(runs._pace, 반올림)와 같게(리뷰)
        [Test]
        public void AvgPaceRoundsLikeServer()
        {
            Assert.AreEqual(331, RunResultText.AvgPace(1850, 612)); // 330.8
            Assert.AreEqual(330, RunResultText.AvgPace(1000, 330));
            Assert.IsNull(RunResultText.AvgPace(0, 100));
        }

        // ---------- 이름판(계획 0091 PR 3) ----------
        [Test]
        public void PlateNextOutfitAndFill()
        {
            var p = Data().Progress;
            Assert.AreEqual("다음 옷까지 5.6km", HomeText.NextOutfit(p));
            Assert.AreEqual("모든 러닝복을 모았어요", HomeText.NextOutfit(new Progress { Level = 6, XpM = 120000, OutfitStage = 6 }));
            Assert.AreEqual((4400 - 3000) / 7000f, HomeText.LevelFill(p), 1e-4);
            Assert.AreEqual(1f, HomeText.LevelFill(new Progress { Level = 6, XpM = 120000, NextLevelAtM = null, OutfitStage = 6 }), "마지막 레벨은 가득");
            Assert.AreEqual(0f, HomeText.LevelFill(null));

            var s = Screen(Data(3, 2));
            Assert.AreEqual("러너123", Text(s, "name"));
            Assert.AreEqual("Lv.2", Text(s, "plate-lv"));
            Assert.AreEqual("다음 옷까지 5.6km", Text(s, "plate-next"));
        }

        // ---------- 이번 주 궤도 카드(프로토 orbitCard·orbitEmptyCard) ----------
        [Test]
        public void WeekCardWithGoal()
        {
            var g = new WeeklyGoal { TargetCount = 3, DoneCount = 2, DaysLeft = 3 };
            var h = Data(3, 2);
            h.WeeklyGoal = g;
            var s = Screen(h);
            Assert.AreEqual(HomeText.State.Progress, s.Shown);
            Assert.AreEqual("이번 주 목표", Text(s, "week-label"));
            Assert.AreEqual("3일 남음", Text(s, "week-left"));
            Assert.IsTrue(Shown(s, "week-count"));
            Assert.IsFalse(Shown(s, "week-set"));
            Assert.AreEqual("2", Text(s, "week-done"));
            Assert.AreEqual("/3회", Text(s, "week-target"));
            Assert.AreEqual("오늘 달리면 목표 달성", Text(s, "week-msg"), "OneRun은 미인증이라 오늘 센 러닝이 아님");
            var orbit = s.Root.Q<HomeOrbit>();
            Assert.AreEqual(3, orbit.Target);
            Assert.AreEqual(2, orbit.Done);
            Assert.AreEqual(2, s.Root.Query(className: "hs-orb").ToList().Count, "달린 칸만 구슬");
        }

        [Test]
        public void WeekMessages()
        {
            WeeklyGoal G(int n, int d) => new WeeklyGoal { TargetCount = n, DoneCount = d };
            Assert.AreEqual("이번 주 목표를 채웠어요", HomeText.WeekMessage(G(3, 3), false));
            Assert.AreEqual("이번 주 목표를 채웠어요", HomeText.WeekMessage(G(3, 4), true));
            Assert.AreEqual("오늘 달렸어요. 1번 더 달리면 목표 달성", HomeText.WeekMessage(G(3, 2), true));
            Assert.AreEqual("오늘 달리면 목표 달성", HomeText.WeekMessage(G(3, 2), false));
            Assert.AreEqual("3번 더 달리면 목표 달성", HomeText.WeekMessage(G(5, 2), false));
            Assert.AreEqual("1일 남음", HomeText.DaysLeft(new WeeklyGoal { TargetCount = 3, DaysLeft = 1 }), "서버 값 그대로(오늘 포함)");
            Assert.AreEqual("", HomeText.DaysLeft(new WeeklyGoal { TargetCount = 3 }), "서버가 안 주면 지어내지 않음");
        }

        // 오늘 센 러닝 = 인증 완료 + 5분 이상 + 오늘(폰 시간대). 서버 주간 횟수와 같은 기준
        [Test]
        public void RanTodayCountsOnlyWeeklyRuns()
        {
            var now = new DateTime(2026, 12, 3, 21, 0, 0, DateTimeKind.Local);
            RunSummary R(DateTime at, int sec, string v) => new RunSummary { StartedAt = at.ToUniversalTime(), DurationS = sec, Verification = v };
            Assert.IsTrue(HomeText.RanToday(new[] { R(now.AddHours(-2), 300, VerifyStatus.Verified) }, now));
            Assert.IsFalse(HomeText.RanToday(new[] { R(now.AddHours(-2), 299, VerifyStatus.Verified) }, now), "5분 미만");
            Assert.IsFalse(HomeText.RanToday(new[] { R(now.AddHours(-2), 900, VerifyStatus.Unverified) }, now), "미인증");
            Assert.IsFalse(HomeText.RanToday(new[] { R(now.AddDays(-1), 900, VerifyStatus.Verified) }, now), "어제");
            Assert.IsFalse(HomeText.RanToday(null, now));
        }

        [Test]
        public void WeekCardWithoutGoalOffersSetGoal()
        {
            var s = Screen(Data());
            Assert.AreEqual(HomeText.State.NoGoal, s.Shown);
            Assert.IsFalse(Shown(s, "week-count"));
            Assert.IsTrue(Shown(s, "week-set"));
            Assert.AreEqual("목표 정하기", Text(s, "week-set-text"));
            Assert.AreEqual("주 1–7회", Text(s, "week-left"));
            Assert.AreEqual("목표가 없어도 달릴 수 있어요", Text(s, "week-msg"));
            Assert.AreEqual(0, s.Root.Q<HomeOrbit>().Target, "빈 궤도");
        }

        // ---------- 캐릭터 말풍선(프로토 padPose·CHAR_SAY, 첫 이용은 "안녕하세요!") ----------
        [Test]
        public void CharacterLines()
        {
            var now = new DateTime(2026, 12, 3, 21, 0, 0, DateTimeKind.Local);
            HomeData At(DateTime last, int? target = 3, int done = 1)
            {
                var h = Data(target, done);
                h.RecentRuns = new List<RunSummary> { new RunSummary { StartedAt = last.ToUniversalTime() } };
                return h;
            }
            Assert.AreEqual("안녕하세요!", HomeText.Say(Data(3, 0, runs: false), now));
            Assert.AreEqual("이번 주 목표 달성!", HomeText.Say(At(now.AddDays(-1), 3, 3), now));
            Assert.AreEqual("오늘 잘 달렸어요!", HomeText.Say(At(now.AddHours(-3)), now));
            Assert.AreEqual("기다리고 있었어요", HomeText.Say(At(now.AddDays(-4)), now));
            Assert.AreEqual("준비됐어요!", HomeText.Say(At(now.AddDays(-2)), now));
            Assert.AreEqual("안녕하세요!", HomeText.Say(At(now.AddDays(-2), null), now), "목표 없음");

            Assert.AreEqual(HomeText.Greet, HomeText.EnterLine(Data(runs: false), greeted: false, celebratedCycle: ""));
            Assert.IsNull(HomeText.EnterLine(Data(runs: false), greeted: true, celebratedCycle: ""), "인사는 한 번");
            var done = Data(3, 3);
            done.WeeklyGoal.CycleStart = new DateTime(2026, 11, 30);
            Assert.AreEqual(HomeText.Celebrate, HomeText.EnterLine(done, true, "2026-11-23"));
            Assert.IsNull(HomeText.EnterLine(done, true, "2026-11-30"), "축하는 그 주기에 한 번");
            Assert.IsNull(HomeText.EnterLine(Data(3, 1), false, ""));
        }

        [Test]
        public void StartButtonWorksBeforeHomeLoads()
        {
            var s = new HomeScreen();
            s.Create(null);
            Assert.AreEqual(HomeText.Start, Text(s, "start-text"));
            Assert.IsTrue(Shown(s, "start"));
            Assert.IsFalse(Shown(s, "week") || Shown(s, "plate"), "받기 전엔 공통 칸(스켈레톤·실패)·무대·달리기 시작만");
            Assert.IsNotNull(s.Root.Q("stage-img"), "무대 그림 칸");
            Assert.IsFalse(s.Stage.Has3D, "EditMode에선 3D를 만들지 않음");
        }

        // 프로토 12/03: 홈·코스 목록도 다른 탭과 같은 우주 바탕(bg_base). 홈 v2 시험(계획 0092)은 은하수 하늘 바탕
        [Test]
        public void HomeAndCoursesUseBaseBackground()
        {
            Assert.AreEqual(HomeScreen.UseV2 ? "app-root--home-v2" : SpaceArt.RootClass, new HomeScreen().RootClass);
            Assert.AreEqual(SpaceArt.RootClass, new CourseListScreen().RootClass);
            Assert.AreEqual(SpaceArt.CourseDetailRootClass, new CourseDetailScreen("crs").RootClass);
        }

        // 계획 0092: 무대 자리 값을 StageLayout으로 옮겨도 V1 아바타 절두체는 예전 식(상자 가운데 기준)과 같음
        [Test]
        public void StageV1FrustumMatchesOldFormula()
        {
            var l = StageLayout.V1;
            float near = 1f, far = 60f, half = near * UnityEngine.Mathf.Tan(l.FullFov * 0.5f * UnityEngine.Mathf.Deg2Rad);
            float u0 = l.AvatarBox.xMin / l.Box, u1 = l.AvatarBox.xMax / l.Box;
            float v0 = 1f - l.AvatarBox.yMax / l.Box, v1 = 1f - l.AvatarBox.yMin / l.Box;
            var old = UnityEngine.Matrix4x4.Frustum(-half + 2f * half * u0, -half + 2f * half * u1, -half + 2f * half * v0, -half + 2f * half * v1, near, far);
            var now = HomeStage.SubFrustum(l, near, far);
            for (int i = 0; i < 16; i++) Assert.AreEqual(old[i], now[i], 1e-5f, "칸 " + i);
        }

        // 계획 0092: 별 반짝임·별똥별은 프로토 fx.css 키프레임과 같은 모양
        [Test]
        public void AmbientSkyFollowsProtoKeyframes()
        {
            // ambTw alternate: 0 → 1(d초) → 0(2d초)
            Assert.AreEqual(0f, AmbientSky.TwinkleLevel(0f, 4f, 0f), 1e-4f);
            Assert.AreEqual(1f, AmbientSky.TwinkleLevel(4f, 4f, 0f), 1e-4f);
            Assert.AreEqual(0.5f, AmbientSky.TwinkleLevel(2f, 4f, 0f), 1e-4f);
            Assert.AreEqual(0f, AmbientSky.TwinkleLevel(6f, 4f, 2f), 1e-4f, "음수 지연만큼 앞당김");
            // ambShoot: 0% 안 보임 → 1% 다 보임 → 8% 끝까지 날며 사라짐 → 쉼
            Assert.AreEqual(new UnityEngine.Vector2(0f, 0f), AmbientSky.ShootAt(0f));
            Assert.AreEqual(1f, AmbientSky.ShootAt(0.01f).y, 1e-4f);
            Assert.AreEqual(0.5f, AmbientSky.ShootAt(0.04f).x, 1e-4f);
            Assert.AreEqual(new UnityEngine.Vector2(1f, 0f), AmbientSky.ShootAt(0.5f));

            var sky = new AmbientSky(92, 20, 3, 2);
            Assert.AreEqual(22, sky.childCount);
            Assert.AreEqual(3, sky.Query(className: "amb-star-big").ToList().Count);
            Assert.AreEqual(2, sky.Query(className: "amb-shoot").ToList().Count);
            Assert.AreEqual(UnityEngine.UIElements.PickingMode.Ignore, sky.pickingMode, "누르기를 가로채지 않음");
        }

        // ---------- 코스(C-01·C-02 글자) ----------
        [Test]
        public void CourseCardTexts()
        {
            Assert.AreEqual("한 바퀴 6.7km · 3D 루프 · 5구간", CourseText.CardMeta(6671));
            Assert.AreEqual("지금 12명", CourseText.LiveCount(12));
            Assert.AreEqual("6.7", CourseText.KmNumber(6671));
            var friends = Friends(3);
            friends[2].CourseId = "crs_other";
            Assert.AreEqual(2, CourseText.FriendsOn(friends, "crs_lake_loop"));
            Assert.AreEqual(0, CourseText.FriendsOn(null, "crs_lake_loop"));
            var runners = CourseParts.Runners(12);
            Assert.AreEqual(3, runners.childCount, "얼굴 둘 + \"+10\"");
            Assert.AreEqual("+10", ((Label)runners[2]).text);
            Assert.AreEqual(0, CourseParts.Runners(0).childCount);
            Assert.AreEqual(0, CourseParts.SpaceThumb(0).childCount, "아무도 없으면 LIVE 없음");
        }
    }
}
