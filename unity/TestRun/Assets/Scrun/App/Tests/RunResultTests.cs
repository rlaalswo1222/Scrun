using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine.UIElements;

namespace Scrun.App.Tests
{
    // 계획 0051: 운동 결과(E-12·E-14)·인증 후 반영(E-11)·레벨업(E-13)·대조(E-15) 글자와 계산, 화면 칸
    public class RunResultTests
    {
        static RunRewards Rewards(int before, int after, int lvBefore, int lvAfter, int? remaining = 6980) => new RunRewards
        {
            XpBeforeM = before, XpAfterM = after, LevelBefore = lvBefore, LevelAfter = lvAfter, LeveledUp = lvAfter > lvBefore,
            OutfitStageAfter = lvAfter, NextLevelRemainingM = remaining,
            WeeklyGoal = new WeeklyGoalReflect { Counted = true, DoneCount = 3, TargetCount = 3 },
        };

        [Test]
        public void DistanceAndUnitFollowVerification()
        {
            Assert.AreEqual("3.02", RunResultText.BigKm(3029), "버림(목록·피드와 같게)");
            Assert.IsNull(RunResultText.UnitNote("VERIFIED"));
            Assert.AreEqual("센서 값", RunResultText.UnitNote("UNVERIFIED"), "E-14(숫자 아래 줄)");
            Assert.AreEqual(("인증 완료", true), RunResultText.Chip("VERIFIED"));
            Assert.AreEqual(("미인증", false), RunResultText.Chip("UNVERIFIED"));
            Assert.AreEqual(("인증 대기", false), RunResultText.Chip("PENDING"));
        }

        [Test]
        public void GoalPaceAndCompanions()
        {
            Assert.AreEqual("3.0km", RunResultText.Goal(new RunGoalBody { Type = "DISTANCE", Value = 3000 }));
            Assert.AreEqual("30분", RunResultText.Goal(new RunGoalBody { Type = "TIME", Value = 1800 }));
            Assert.AreEqual("없음", RunResultText.Goal(new RunGoalBody { Type = "NONE" }));
            Assert.AreEqual("9'30\"", RunResultText.Pace(570));
            Assert.AreEqual("-", RunResultText.Pace(null));

            Assert.IsNull(RunResultText.CompanionLine(new List<Companion>()), "혼자 달리면 줄 숨김");
            var three = new List<Companion>
            {
                new Companion { Nickname = "", Kind = "BOT" },
                new Companion { Nickname = "러너2", Kind = "RUNNER" },
                new Companion { Nickname = "비락식혜", Kind = "FRIEND" },
            };
            Assert.AreEqual("비락식혜 외 2명", RunResultText.CompanionLine(three), "친구 먼저, Figma E-12");
            Assert.AreEqual("러너2", RunResultText.CompanionLine(new List<Companion> { three[1] }));
        }

        [Test]
        public void WeeklyAndLevelLines()
        {
            var r = Rewards(1000, 4020, 1, 2);
            Assert.AreEqual("3 / 3회 달성", RunResultText.Weekly(r.WeeklyGoal));
            Assert.AreEqual("2 / 3회", RunResultText.Weekly(new WeeklyGoalReflect { DoneCount = 2, TargetCount = 3 }));
            Assert.IsNull(RunResultText.Weekly(new WeeklyGoalReflect { DoneCount = 1 }), "주간 목표가 없으면 카드 숨김");
            Assert.AreEqual("Lv.1 → Lv.2 레벨업!", RunResultText.LevelLine(r));
            Assert.AreEqual("Lv.2", RunResultText.LevelLine(Rewards(4000, 5000, 2, 2)));
            Assert.AreEqual("경험치 +3.02km", RunResultText.XpGain(r));
            Assert.AreEqual("다음 Lv.3까지 7.0km", RunResultText.NextLevel(r), "남은 거리는 올림(마이 탭과 같게)");
            Assert.AreEqual("러닝복을 모두 모았어요", RunResultText.NextLevel(Rewards(100000, 101000, 6, 6, null)));
        }

        [Test]
        public void BarFillsWithinTheLevelAndToTheEndOnLevelUp()
        {
            // 레벨 경계 0·3·10·25·50·100 km(H-04, 서버 기본값)
            Assert.AreEqual(0.5f, RunResultText.Bar(1500, 1), 1e-4f);
            Assert.AreEqual(0f, RunResultText.Bar(3000, 2), 1e-4f);
            Assert.AreEqual(1f, RunResultText.Bar(120000, 6), "마지막 레벨은 가득");
            var up = RunResultText.BarRange(Rewards(1500, 4500, 1, 2));
            Assert.AreEqual((0.5f, 1f), up, "레벨업: 지난 레벨 칸을 끝까지 → E-13");
            var same = RunResultText.BarRange(Rewards(3000, 6500, 2, 2));
            Assert.AreEqual(0f, same.from, 1e-4f);
            Assert.AreEqual(0.5f, same.to, 1e-4f);
            // 서버가 임계값을 바꾸면(Lv.2 = 5 km) 그 값으로(progress.levelStartsM)
            var server = new List<int> { 0, 5000, 12000 };
            Assert.AreEqual(0.5f, RunResultText.Bar(2500, 1, server), 1e-4f);
            Assert.AreEqual(0.5f, RunResultText.Bar(8500, 2, server), 1e-4f);
            Assert.AreEqual(1f, RunResultText.Bar(13000, 3, server), "서버 표의 마지막 레벨");
        }

        [Test]
        public void MarksAndImpacts()
        {
            Assert.AreEqual("+1 · 총 3회", RunResultText.Marks(3));
            var p = new Progress
            {
                VerifiedCount = 3,
                Impacts = new List<Impact>
                {
                    new Impact { Name = "스파크", UnlockAtCount = 1, Unlocked = true },
                    new Impact { Name = "불꽃", UnlockAtCount = 5, Unlocked = false },
                },
            };
            Assert.AreEqual("다음 임팩트까지 인증 2회", RunResultText.NextImpact(p));
            p.Impacts[1].Unlocked = true;
            Assert.IsNull(RunResultText.NextImpact(p), "다 열었으면 줄 숨김");
            Assert.AreEqual("새 임팩트 해금: 스파크", RunResultText.ImpactUnlocked(p.Impacts[0]));
        }

        // F-03 속도 그래프 눈금(프로토 12/03 speedChart)
        [Test]
        public void GraphTicksAndSummary()
        {
            Assert.AreEqual("평균 9.1 · 최고 10.4 km/h", RunResultText.GraphSummary(9.06f, 10.44f));
            Assert.AreEqual(9f, RunResultText.Mean(new List<float> { 8, 9, 10 }));
            Assert.AreEqual(0f, RunResultText.Mean(null));

            var (bot, top) = RunResultText.GraphRange(new List<float> { 8.6f, 9.4f, 10.2f });
            Assert.AreEqual(8.35f, bot, 1e-4);
            Assert.AreEqual(10.45f, top, 1e-4);
            Assert.AreEqual(new[] { 9, 10 }, RunResultText.SpeedTicks(bot, top).ToArray(), "끝에서 0.1 안쪽 정수");
            Assert.AreEqual(0f, RunResultText.GraphRange(new List<float> { 0.1f, 9f }).bot, "0 아래로 안 감");
            Assert.AreEqual(new[] { 5, 10 }, RunResultText.SpeedTicks(0f, 12.25f).ToArray(), "벨트 출발(0)부터면 고른 간격으로 3개 이하");
            Assert.AreEqual(new[] { 9 }, RunResultText.SpeedTicks(8.75f, 9.55f).ToArray());

            // 가로축 = 실제 길이(계획 0093 4번, 아이폰 12/04: 18초 기록 끝이 "1분")
            string Labels(double s) => string.Join(",", RunResultText.TimeTicks(s).Select(x => x.label));
            Assert.AreEqual("0초,5초,10초,15초", Labels(18), "2분 미만은 초 눈금, 18초를 넘는 눈금 없음");
            Assert.AreEqual(15 / 18.0, RunResultText.TimeTicks(18)[3].at, 1e-9, "자리는 실제 길이에 대한 비율");
            Assert.AreEqual("0초,15초,30초,45초", Labels(59));
            Assert.AreEqual("0초,15초,30초,45초,60초", Labels(61));
            Assert.AreEqual("0초,30초,60초,90초", Labels(90));
            Assert.AreEqual("0분,1분,2분", Labels(120), "2분부터 분 눈금, 끝과 같으면 넣음");
            Assert.AreEqual("0분,2분,4분,6분,8분,10분", Labels(600));
            Assert.AreEqual("0분,10분,20분,30분", Labels(1979), "32:59 → 10분 간격");
            Assert.AreEqual(30 * 60 / 1979.0, RunResultText.TimeTicks(1979)[3].at, 1e-9);
            Assert.IsEmpty(RunResultText.TimeTicks(0));

            Assert.AreEqual(1, RunResultText.OutfitBefore(Rewards(0, 3000, 1, 2)));
            var capped = Rewards(0, 3000, 5, 6);
            capped.OutfitStageAfter = 4; // 서버 러닝복 단계 수가 레벨보다 적게 설정됨
            Assert.AreEqual(4, RunResultText.OutfitBefore(capped), "옛 옷도 같은 단계 수로 자름");
        }

        [Test]
        public void DownsampleAverages()
        {
            var speeds = new List<float>();
            for (int i = 0; i < 240; i++) speeds.Add(i < 120 ? 6f : 12f);
            var d = RunResultText.Downsample(speeds, 120);
            Assert.AreEqual(120, d.Count);
            Assert.AreEqual(6f, d[0]);
            Assert.AreEqual(12f, d[119]);
            Assert.AreEqual(3, RunResultText.Downsample(new List<float> { 1, 2, 3 }, 120).Count, "적으면 그대로");
        }

        [Test]
        public void ResultScreenShowsVerifiedAndUnverified()
        {
            var s = new RunResultScreen("run_1");
            s.Create(null);
            bool Shown(string n) => s.Root.Q(n).style.display != DisplayStyle.None;
            Assert.IsTrue(Shown("records"), "기록 탭(F-01, 계획 0053)으로");
            var d = new RunDetail
            {
                RunId = "run_1", StartedAt = new DateTime(2026, 11, 3, 22, 40, 0, DateTimeKind.Utc), DistanceM = 3020, DurationS = 1721,
                AvgPaceSPerKm = 570, Verification = "VERIFIED", Shared = true, Goal = new RunGoalBody { Type = "DISTANCE", Value = 3000 },
                Sensor = new RunStatsBody { DistanceM = 3020, DurationS = 1721 }, Console = new RunStatsBody { DistanceM = 3000, DurationS = 1720 },
                SpeedSeries = new SpeedSeriesBody { IntervalS = 10, SpeedsKmh = new List<float> { 8, 9, 10, 9 } },
                Companions = new List<Companion> { new Companion { Nickname = "비락식혜", Kind = "FRIEND" } },
            };
            s.Show(d);
            Assert.AreEqual("3.02", s.Root.Q<Label>("km").text);
            Assert.AreEqual("인증 완료", s.Root.Q<Label>("chip-text").text);
            Assert.AreEqual("3.0km", s.Root.Q<Label>("goal").text);
            Assert.IsTrue(Shown("companions") && Shown("share"));
            Assert.AreEqual("비", s.Root.Q("companion-heads")[0].Q<Label>().text);

            // 봇은 속도계 머리(계획 0093 3번: 봇 이름이 다 "페이스 …"라 첫 글자 머리가 모두 "페")
            d.Companions.Add(new Companion { Nickname = "페이스 6:40", Kind = "BOT" });
            d.Companions.Add(new Companion { Nickname = "페이스 7:30", Kind = "BOT" });
            s.Show(d);
            var heads = s.Root.Q("companion-heads");
            Assert.AreEqual(3, heads.childCount);
            Assert.IsFalse(heads[0].ClassListContains("fr-head--bot"), "친구 먼저");
            Assert.IsTrue(heads[1].ClassListContains("fr-head--bot") && heads[2].ClassListContains("fr-head--bot"));
            Assert.IsNull(heads[1].Q<Label>(), "글자 없음");
            d.Companions.RemoveRange(1, 2);
            Assert.IsFalse(Shown("note"));
            Assert.IsFalse(Shown("unit-note"), "인증 완료면 숫자 아래 줄 없음");
            Assert.IsFalse(Shown("graph-card"), "E-12엔 속도 그래프 없음(12/2 상준)");
            Assert.IsNull(s.Root.Q("compare"), "E-15 대조 없음");
            Assert.AreEqual(RunResultText.ShareTitle, s.Root.Q<Label>("share-title").text);
            Assert.IsTrue(s.Root.Q("share-switch").ClassListContains("my-switch--on"));

            d.Verification = "UNVERIFIED";
            d.Console = null;
            d.Companions.Clear();
            s.Show(d);
            Assert.AreEqual("센서 값", s.Root.Q<Label>("unit-note").text, "E-14(숫자 아래 줄)");
            Assert.IsTrue(Shown("unit-note"));
            Assert.AreEqual(RunResultText.UnverifiedNote, s.Root.Q<Label>("note").text);
            Assert.IsFalse(Shown("companions"));

            d.Verification = "PENDING";
            s.Show(d);
            Assert.IsFalse(Shown("note"), "인증 대기는 아직 인증할 수 있어 '반영되지 않아요' 안내 없음");
        }

        [Test]
        public void DetailShowsSpeedGraphWithAxes()
        {
            var s = RunResultScreen.Detail("run_1");
            s.Create(null);
            bool Shown(string n) => s.Root.Q(n).style.display != DisplayStyle.None;
            var speeds = new List<float>();
            for (int i = 0; i < 60; i++) speeds.Add(i < 6 ? i * 1.5f : 9f + (i % 10) * 0.1f);
            s.Show(new RunDetail
            {
                RunId = "run_1", StartedAt = new DateTime(2026, 11, 3, 22, 40, 0, DateTimeKind.Utc), DistanceM = 3020, DurationS = 1800,
                Verification = "UNVERIFIED", SpeedSeries = new SpeedSeriesBody { IntervalS = 30, SpeedsKmh = speeds },
            });
            Assert.IsTrue(Shown("graph-card"));
            Assert.AreEqual(RunResultText.GraphTitle, s.Root.Q<Label>("graph-title").text);
            Assert.AreEqual(RunResultText.GraphNote, s.Root.Q<Label>("graph-note").text);
            var g = s.Root.Q<SpeedGraph>();
            Assert.AreEqual(RunResultText.GraphSummary(g.Avg, g.Max), s.Root.Q<Label>("graph-sum").text);
            Assert.AreEqual(9.9f, g.Max, 1e-4);
            var xs = s.Root.Q("graph-x");
            Assert.AreEqual(new[] { "0분", "10분", "20분", "30분" }, xs.Children().Select(l => ((Label)l).text).ToArray(), "60칸 × 30초 = 30분");
            Assert.AreEqual(RunResultText.DetailUnverifiedNote, s.Root.Q<Label>("note").text, "F-04 안내는 상세 문구");
            Assert.IsTrue(s.Root.Q("note").ClassListContains("rr-note--detail"));

            s.Show(new RunDetail { RunId = "run_1", StartedAt = DateTime.UtcNow, DistanceM = 0, DurationS = 30, Verification = "VERIFIED" });
            Assert.IsFalse(Shown("graph-card"), "속도 기록이 없으면 그래프 카드 숨김");
            Assert.IsFalse(Shown("note"));
        }

        [Test]
        public void OfflineResultUsesThisPhone()
        {
            var session = new RunSession(RunGoal.Default(GoalKind.Distance), () => 0);
            session.Start(0f);
            session.Finish(1200f, 9f);
            var s = RunResultScreen.Offline(session);
            s.Create(null);
            Assert.AreEqual(RunResultText.OfflineNote, s.Root.Q<Label>("note").text);
            Assert.AreEqual(DisplayStyle.None, s.Root.Q("share").style.display.value, "서버에 없어 공유 못 함");
            Assert.AreEqual(DisplayStyle.None, s.Root.Q("graph-card").style.display.value);
        }

        [Test]
        public void RewardsScreenShowsLevelUp()
        {
            var s = new RunRewardsScreen("run_1");
            s.Create(null);
            s.Show(Rewards(1500, 4520, 1, 2), new Progress { VerifiedCount = 1, Impacts = new List<Impact>() });
            bool Shown(string n) => s.Root.Q(n).style.display != DisplayStyle.None;
            Assert.AreEqual("3 / 3회 달성", s.Root.Q<Label>("weekly-text").text);
            Assert.AreEqual(3, s.Root.Q("weekly-dots").childCount);
            Assert.AreEqual("Lv.1 → Lv.2 레벨업!", s.Root.Q<Label>("level-line").text);
            Assert.IsTrue(Shown("outfit-before"), "레벨업이면 러닝복 전후");
            Assert.AreEqual("Lv.2 기능성 세트", s.Root.Q<Label>("outfit-after-name").text);
            Assert.AreEqual("+1 · 총 1회", s.Root.Q<Label>("marks").text);
            Assert.IsFalse(Shown("levelup"), "E-13은 바가 찬 뒤");
            Assert.AreEqual("기능성 세트", s.Root.Q<Label>("levelup-outfit").text);

            s.Show(Rewards(3000, 6500, 2, 2), new Progress { VerifiedCount = 2 });
            Assert.IsFalse(Shown("outfit-before"), "그대로면 지금 러닝복만");
        }

        // E-13 색종이(프로토 verify.js levelUp conf 식)
        [Test]
        public void ConfettiPiecesFollowThePrototype()
        {
            var p0 = LevelUpFx.Piece(0);
            Assert.AreEqual((20f, 60f, 6f, 6f * 1.8f, false, 0f), (p0.x, p0.y, p0.w, p0.h, p0.round, p0.delay));
            var p1 = LevelUpFx.Piece(1);
            Assert.AreEqual((73f, 157f, 9f, 9f, true), (p1.x, p1.y, p1.w, p1.h, p1.round));
            Assert.AreEqual(0.3f, p1.delay, 1e-5);
            Assert.AreNotEqual(p0.color, p1.color);
            Assert.AreEqual(p0.color, LevelUpFx.Piece(4).color, "네 가지 색을 돌아가며");
        }

        // E-11: 레벨업일 때만 저절로 E-13, 손대면 멈춤. "운동 결과 보기"는 레벨업이면 E-13을 거침
        [Test]
        public void RewardsAutoAdvanceOnlyOnLevelUpAndStopsOnTouch()
        {
            var up = new RunRewardsScreen("run_1");
            up.Create(null);
            up.Show(Rewards(1500, 4520, 1, 2), new Progress { VerifiedCount = 1 });
            up.Animate();
            Assert.IsTrue(up.AutoPending, "레벨업이면 바가 찬 뒤 저절로 E-13");
            Assert.IsTrue(up.NextGoesToLevelUp, "운동 결과 보기 → E-13");
            up.Halt();
            Assert.IsFalse(up.AutoPending, "손대면 저절로 넘김 멈춤");
            up.Animate();
            Assert.IsFalse(up.AutoPending, "다시 보여도 멈춘 채");

            var same = new RunRewardsScreen("run_2");
            same.Create(null);
            same.Show(Rewards(3000, 6500, 2, 2), new Progress { VerifiedCount = 2 });
            same.Animate();
            Assert.IsFalse(same.AutoPending, "레벨업이 아니면 저절로 넘기지 않음");
            Assert.IsFalse(same.NextGoesToLevelUp, "바로 E-12");
        }
    }
}
