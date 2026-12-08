using NUnit.Framework;

namespace Scrun.App.Tests
{
    // 계획 0041(S6): 구간 알림 RunMoments, 끊김 안내 D-16
    public class RunHudS6Tests
    {
        static RunMoments Distance(int units) => new RunMoments(new RunGoal(GoalKind.Distance, units));
        static RunMoments Time(int minutes) => new RunMoments(new RunGoal(GoalKind.Time, minutes));

        [Test]
        public void HalfThenLast500mOncePerRun()
        {
            var m = Distance(30); // 3.0 km
            Assert.IsNull(m.Check(1400f, 500, null));
            Assert.AreEqual("절반 왔어요 · 1.5km", m.Check(1500f, 520, null));
            Assert.IsNull(m.Check(1600f, 560, null), "한 번만");
            Assert.IsNull(m.Check(2499f, 860, null));
            Assert.AreEqual("마지막 500m", m.Check(2500f, 870, null));
            Assert.IsNull(m.Check(2600f, 900, null), "한 번만");
        }

        [Test]
        public void LastMentionsTheNearestPersonWithin50m()
        {
            var m = Distance(30);
            m.Check(1500f, 0, null);
            Assert.AreEqual("마지막 500m · 하늘보리 님이 8m 뒤", m.Check(2500f, 0, ("하늘보리", -7.6f)));

            var far = Distance(30);
            far.Check(1500f, 0, null);
            Assert.AreEqual("마지막 500m", far.Check(2500f, 0, ("하늘보리", 51f)), "50m 넘으면 언급 안 함");

            var ahead = Distance(30);
            ahead.Check(1500f, 0, null);
            Assert.AreEqual("마지막 500m · 비락식혜 님이 3m 앞", ahead.Check(2500f, 0, ("비락식혜", 3f)));
        }

        [Test]
        public void TimeGoalUsesHalfTimeAndLastThreeMinutes()
        {
            var m = Time(30);
            Assert.IsNull(m.Check(0f, 899, null));
            Assert.AreEqual("절반 왔어요 · 15분", m.Check(0f, 900, null));
            Assert.IsNull(m.Check(0f, 1619, null));
            Assert.AreEqual("마지막 3분", m.Check(0f, 1620, null));

            var odd = Time(15);
            Assert.AreEqual("절반 왔어요 · 7분 30초", odd.Check(0f, 450, null));
        }

        [Test]
        public void ShortGoalSkipsLastAndJumpsGiveHalfFirst()
        {
            var oneKm = Distance(10); // 절반 500m = 마지막 500m → 마지막은 안 띄움
            Assert.AreEqual("절반 왔어요 · 0.5km", oneKm.Check(500f, 0, null));
            Assert.IsNull(oneKm.Check(800f, 0, null));

            var jump = Distance(30); // 한 번에 2.6 km로 뛰어도(끊겼다 이어짐) 절반 먼저, 다음에 마지막
            Assert.AreEqual("절반 왔어요 · 1.5km", jump.Check(2600f, 0, null));
            Assert.AreEqual("마지막 500m", jump.Check(2600f, 0, null));
        }

        [Test]
        public void NothingAfterTheGoal()
        {
            var m = Distance(30);
            Assert.IsNull(m.Check(3000f, 0, null), "목표 달성(D-19)이 맡음");
            Assert.IsNull(m.Check(3100f, 0, null));
        }

        [Test]
        public void RunDistanceGoesOutAndComesBack()
        {
            Assert.AreEqual("{\"type\":\"state\",\"d\":10,\"v\":9,\"running\":true,\"run\":2400.1}",
                RealtimeMessages.State(new MyRunState(10f, 9f, true, 2400.06f)));
            Assert.AreEqual("{\"type\":\"state\",\"d\":10,\"v\":0,\"running\":false}",
                RealtimeMessages.State(new MyRunState(10f, 0f, false)), "달리기 전엔 run 없음");

            double now = 0;
            var room = new RunTogetherRoom(() => now);
            room.Apply("{\"type\":\"welcome\",\"you\":\"me\",\"courseLengthM\":1000,\"runners\":[" +
                       "{\"userId\":\"a\",\"nickname\":\"비락식혜\",\"d\":100,\"v\":9,\"running\":true,\"run\":2400}," +
                       "{\"userId\":\"bot_1\",\"nickname\":\"페이스 6:40\",\"d\":90,\"v\":9,\"running\":true,\"bot\":true}]}");
            Assert.AreEqual(2400f, room.Runners[0].RunDistanceM);
            Assert.IsNull(room.Runners[1].RunDistanceM);

            var person = RunnerTagsView.CardText(room.Runners[0], 88f, 1000f, now);
            Assert.AreEqual(("비락식혜", (string)null, (string)null, "12m 앞", "2.40km"), person);
            var bot = RunnerTagsView.CardText(room.Runners[1], 98f, 1000f, now);
            Assert.AreEqual("BOT", bot.badge);
            Assert.AreEqual("8m 뒤", bot.gap);
            Assert.IsNull(bot.dist, "봇은 거리 없음");
        }

        // 계획 0059: 서버가 welcome·joined에 실은 level → 이름표·카드 "Lv.N". 봇·옛 서버·이상한 값은 칩 없음
        [Test]
        public void LevelComesWithRunnerAndShowsAsChip()
        {
            double now = 0;
            var room = new RunTogetherRoom(() => now);
            room.Apply("{\"type\":\"welcome\",\"you\":\"me\",\"courseLengthM\":1000,\"runners\":[" +
                       "{\"userId\":\"a\",\"nickname\":\"비락식혜\",\"d\":100,\"v\":9,\"running\":true,\"level\":3}," +
                       "{\"userId\":\"b\",\"nickname\":\"하늘보리\",\"d\":50,\"v\":9,\"running\":true}," +
                       "{\"userId\":\"c\",\"nickname\":\"이상한값\",\"d\":60,\"v\":9,\"running\":true,\"level\":\"3\"}," +
                       "{\"userId\":\"bot_1\",\"nickname\":\"페이스 6:40\",\"d\":90,\"v\":9,\"running\":true,\"bot\":true,\"level\":2}]}");
            Assert.AreEqual(4, room.Runners.Count, "level 모양이 달라도 메시지는 버리지 않음");
            Assert.AreEqual("Lv.3", RunnerTagsView.LevelText(room.Runners[0]));
            Assert.IsNull(RunnerTagsView.LevelText(room.Runners[1]), "옛 서버(레벨 없음)");
            Assert.IsNull(RunnerTagsView.LevelText(room.Runners[2]), "숫자가 아니면 모르는 것으로");
            Assert.IsNull(RunnerTagsView.LevelText(room.Runners[3]), "봇은 레벨 없음");

            // joined가 겹쳐 늦게 와도 레벨을 채움
            room.Apply("{\"type\":\"joined\",\"runner\":{\"userId\":\"b\",\"nickname\":\"하늘보리\",\"d\":51,\"v\":9,\"running\":true,\"level\":1}}");
            Assert.AreEqual("Lv.1", RunnerTagsView.LevelText(room.Runners[1]));

            // 다시 붙어 welcome으로 이미 아는 사람을 받아도 새 레벨(그 사이 맵 밖에서 인증하고 다시 입장, 리뷰)
            room.Apply("{\"type\":\"welcome\",\"you\":\"me\",\"courseLengthM\":1000,\"runners\":[" +
                       "{\"userId\":\"a\",\"nickname\":\"비락식혜\",\"d\":100,\"v\":9,\"running\":true,\"level\":4}," +
                       "{\"userId\":\"b\",\"nickname\":\"하늘보리\",\"d\":50,\"v\":9,\"running\":true,\"level\":3000000000}]}");
            Assert.AreEqual(2, room.Runners.Count, "int 범위 밖 레벨이 와도 메시지를 버리지 않음");
            Assert.AreEqual("Lv.4", RunnerTagsView.LevelText(room.Runners[0]));
            Assert.AreEqual("Lv.1", RunnerTagsView.LevelText(room.Runners[1]), "이상한 값은 무시하고 아는 값 유지");
        }

        // 계획 0101: 보이는 속도는 1 km/h 어림. 지금 숫자에서 0.6 넘게 벗어날 때만 바꿔 경계에서 깜빡이지 않음
        [Test]
        public void ApproxSpeedRoundsAndHoldsNearTheEdge()
        {
            Assert.AreEqual(9, ApproxSpeed.Next(null, 9.4f, true));
            Assert.AreEqual(10, ApproxSpeed.Next(null, 9.5f, true), "처음엔 반올림(.5 올림)");
            Assert.AreEqual(9, ApproxSpeed.Next(9, 9.6f, true), "9에서 0.6까지는 9 그대로");
            Assert.AreEqual(10, ApproxSpeed.Next(9, 9.61f, true));
            Assert.AreEqual(10, ApproxSpeed.Next(10, 9.4f, true), "내려올 때도 0.6까지는 10");
            Assert.AreEqual(9, ApproxSpeed.Next(10, 9.39f, true));
            Assert.AreEqual(12, ApproxSpeed.Next(9, 12.2f, true), "크게 바뀌면 바로 반올림 값");
            Assert.AreEqual(1, ApproxSpeed.Next(null, 0.4f, true), "움직이는데 0은 아님");
        }

        [Test]
        public void ApproxSpeedIsStoppedBelowTheGaitThreshold()
        {
            Assert.IsNull(ApproxSpeed.Next(9, 9f, false), "running=false");
            Assert.IsNull(ApproxSpeed.Next(9, 0.2f, true), "아바타가 서는 문턱(RunnerGait.StopKmh)보다 느림");
            Assert.IsNull(ApproxSpeed.Next(9, float.NaN, true));
            Assert.IsNull(ApproxSpeed.Next(9, float.PositiveInfinity, true));
            Assert.AreEqual("약 9 km/h", ApproxSpeed.Text(9));
            Assert.AreEqual("멈춤", ApproxSpeed.Text(null));
        }

        // 사람마다 한 곳에서 1초에 한 번만 바꾸고, 바뀐 때만 true(이름표·카드는 이 값을 읽기만)
        [Test]
        public void TrackerChangesAtMostOncePerSecond()
        {
            var t = new ApproxSpeedTracker();
            Assert.IsNull(t.Kmh);
            Assert.IsTrue(t.Update(9f, true, 0f));
            Assert.AreEqual(9, t.Kmh);
            Assert.IsFalse(t.Update(12f, true, 0.5f), "1초 안엔 안 바뀜");
            Assert.AreEqual(9, t.Kmh);
            Assert.IsTrue(t.Update(12f, true, 1f));
            Assert.AreEqual(12, t.Kmh);
            Assert.IsFalse(t.Update(12.3f, true, 2f), "숫자가 같으면 false");
            Assert.IsTrue(t.Update(12f, false, 3f));
            Assert.IsNull(t.Kmh, "멈춤");
        }

        // 내 HUD 카드 셋째 칸: "약" + 숫자, 멈추면 "0"만
        [Test]
        public void MySpeedCellShowsApproxOrZero()
        {
            Assert.AreEqual((true, "9"), RunHudView.SpeedParts(9));
            Assert.AreEqual((false, "0"), RunHudView.SpeedParts(null));
        }

        // 계획 0100·0101: 이름표 둘째 줄. 보이는 정수끼리 비교해 다르면 ▲▼, 같으면 없음
        [Test]
        public void TagSpeedComparesShownNumbers()
        {
            Assert.AreEqual("약 10 km/h ▲", RunnerTagsView.SpeedText(10, 9));
            Assert.AreEqual("약 8 km/h ▼", RunnerTagsView.SpeedText(8, 9));
            Assert.AreEqual("약 9 km/h", RunnerTagsView.SpeedText(9, 9));
            Assert.AreEqual("약 9 km/h ▲", RunnerTagsView.SpeedText(9, null), "내가 멈췄으면 달리는 사람은 ▲");
            Assert.AreEqual("멈춤", RunnerTagsView.SpeedText(null, 9));
        }

        // 계획 0103: 레벨 칩 색 = 러닝복 단계(6벌), 넘으면 엘리트, 모르면 없음
        [Test]
        public void LevelChipColorFollowsOutfitStage()
        {
            Assert.AreEqual(1, RunnerTagsView.LevelColor(1));
            Assert.AreEqual(4, RunnerTagsView.LevelColor(4));
            Assert.AreEqual(6, RunnerTagsView.LevelColor(9), "Lv.7 이상은 엘리트 색");
            Assert.AreEqual(1, RunnerTagsView.LevelColor(0), "이상한 값은 Lv.1");
            Assert.IsNull(RunnerTagsView.LevelColor(null));
        }

        // 계획 0105: 머리 위 이름표는 HUD 카드 자리를 피함(카드에 깔려 가려지던 것). 카드 위 끝에 걸치면 한 칸 위로, 카드 안 깊이면 숨김
        [Test]
        public void TagAvoidsHudCards()
        {
            var mapCard = new UnityEngine.Rect(16, 208, 224, 152); // 왼쪽 아래 미니맵 카드(층 좌표, y는 아래로)
            var taken = new System.Collections.Generic.List<UnityEngine.Rect> { mapCard };

            var free = new UnityEngine.Rect(400, 200, 80, 30);
            Assert.AreEqual(free, RunnerTagsView.TagSpot(free, taken), "카드와 안 겹치면 머리 위 그대로");

            var edge = new UnityEngine.Rect(60, 193, 80, 30); // 아래 15px가 카드에 걸침
            var moved = RunnerTagsView.TagSpot(edge, taken);
            Assert.IsNotNull(moved, "한 칸 위로 피함");
            Assert.LessOrEqual(moved.Value.yMax, mapCard.yMin, "카드 위로 올라감");
            Assert.AreEqual(edge.x, moved.Value.x);

            Assert.IsNull(RunnerTagsView.TagSpot(new UnityEngine.Rect(60, 240, 80, 30), taken), "카드 안 깊이면 숨김");

            // 위 카드(계획 0114: 앞뒤 간격·거리 카드가 위로): 아래 끝에 걸치면 위로 비켜도 계속 겹쳐 숨김(머리를 가리게 아래로는 안 내림)
            var statsCard = new UnityEngine.Rect(500, 16, 200, 70);
            taken.Add(statsCard);
            Assert.IsNull(RunnerTagsView.TagSpot(new UnityEngine.Rect(560, 75, 80, 30), taken), "위 카드 아래 끝에 걸치면 숨김");
            var below = new UnityEngine.Rect(560, 100, 80, 30);
            Assert.AreEqual(below, RunnerTagsView.TagSpot(below, taken), "위 카드 밑이면 그대로");
        }

        [Test]
        public void ReconnectingShowsBannerAndDimsOthers()
        {
            Assert.AreEqual("연결이 불안정해요 · 재연결 중…", RunHudView.NetText(RunTogetherStatus.Reconnecting, RunTogetherStop.None));
            Assert.IsTrue(RunHudView.OthersStale(RunTogetherStatus.Reconnecting));
            Assert.IsTrue(RunHudView.OthersStale(RunTogetherStatus.Stopped));
            Assert.IsFalse(RunHudView.OthersStale(RunTogetherStatus.Connected));
            Assert.IsNull(RunHudView.NetText(RunTogetherStatus.Connected, RunTogetherStop.None));
        }
    }
}
