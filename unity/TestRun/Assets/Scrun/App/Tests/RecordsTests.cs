using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine.UIElements;

namespace Scrun.App.Tests
{
    // 계획 0053 → 0091 PR 4: 기록 탭(F-01 누적·달력)·기록 상세(F-03·F-04, RunResultScreen 상세 모양)·고스트로 달리기 연결
    public class RecordsTests
    {
        static readonly TimeZoneInfo Seoul = TimeZoneInfo.CreateCustomTimeZone("KST", TimeSpan.FromHours(9), "KST", "KST");

        static DateTime Utc(int y, int mo, int d, int h = 0, int mi = 0) => new DateTime(y, mo, d, h, mi, 0, DateTimeKind.Utc);

        static RunSummary Run(string id, DateTime startedUtc, int m, string verification, int s = 1800, int? pace = 600) => new RunSummary
        {
            RunId = id, StartedAt = startedUtc, DistanceM = m, DurationS = s, AvgPaceSPerKm = pace, Verification = verification,
        };

        // ---- 누적 기록 카드(계획 0091 PR 4, 프로토 12/03 .rc-sum) ----
        [Test]
        public void TotalsTexts()
        {
            Assert.AreEqual("12.3", RecordsText.TotalKm(12399), "소수 한 자리 버림");
            Assert.AreEqual("0.0", RecordsText.TotalKm(0));
            Assert.AreEqual("4<size=12>회</size>", RecordsText.Runs(4));
            Assert.AreEqual("1<size=12>시간</size> 5<size=12>분</size>", RecordsText.TotalTime(3900));
            Assert.AreEqual("59<size=12>분</size>", RecordsText.TotalTime(3599), "분은 버림(59분 59초가 60분이 되지 않게)");
            Assert.AreEqual("0<size=12>분</size>", RecordsText.TotalTime(0));
            Assert.AreEqual("10'00\"", RecordsText.AvgPace(3000, 1800));
            Assert.AreEqual("–", RecordsText.AvgPace(0, 0), "거리가 없으면 줄표");

            Assert.AreEqual(RecordsText.NoteNone, RecordsText.TotalsNote(0, new Progress()));
            Assert.AreEqual(RecordsText.NoteNone, RecordsText.TotalsNote(3, null), "progress를 못 받았으면 일반 안내");
            Assert.AreEqual("인증 완료 2회 · 8.4km만 레벨과 인증 마크에 반영돼요",
                            RecordsText.TotalsNote(3, new Progress { VerifiedCount = 2, XpM = 8460 }));
        }

        // ---- 달력 ----
        [Test]
        public void HeatLevelsFollowTheTeamSteps()
        {
            Assert.AreEqual(1, RecordsText.HeatLevel(0));
            Assert.AreEqual(1, RecordsText.HeatLevel(2499));
            Assert.AreEqual(2, RecordsText.HeatLevel(2500));
            Assert.AreEqual(2, RecordsText.HeatLevel(3499));
            Assert.AreEqual(3, RecordsText.HeatLevel(3500));
            Assert.AreEqual(3, RecordsText.HeatLevel(4999));
            Assert.AreEqual(4, RecordsText.HeatLevel(5000));
            Assert.AreEqual(4, RecordsText.HeatLevel(21000));
        }

        [Test]
        public void MonthDaysGroupRunsByMyLocalDay()
        {
            var runs = new List<RunSummary>
            {
                Run("a", Utc(2026, 11, 30, 16), 3000, "VERIFIED"),     // 서울 12/1 01시 → 12월 1일
                Run("b", Utc(2026, 12, 3, 10, 12), 2000, "UNVERIFIED", 1815, 565), // 서울 12/3 19:12
                Run("c", Utc(2026, 12, 3, 1), 4200, "PENDING"),        // 서울 12/3 10시(먼저 달림)
                Run("d", Utc(2026, 12, 9, 2), 2600, "UNVERIFIED"),
                Run("x", Utc(2026, 11, 30, 14), 9000, "VERIFIED"),     // 서울 11/30 23시 → 버림
                Run("y", Utc(2026, 12, 31, 15), 9000, "VERIFIED"),     // 서울 1/1 0시 → 버림
            };
            var days = RecordsText.MonthDays(2026, 12, runs, Seoul);
            Assert.AreEqual(31, days.Count);
            Assert.AreEqual(1, days[0].Runs.Count);
            Assert.AreEqual(1, days[0].Verified);
            Assert.IsFalse(days[0].AllUnverified);

            var d3 = days[2];
            Assert.AreEqual(new[] { "c", "b" }, d3.Runs.ConvertAll(r => r.RunId).ToArray(), "그날 안에선 시작 순");
            Assert.AreEqual(6200, d3.Meters);
            Assert.IsTrue(d3.AllUnverified, "인증 대기·미인증만 → 점선");
            Assert.IsTrue(days[8].AllUnverified);
            Assert.IsFalse(days[30].HasRuns, "다른 달로 넘어간 기록은 버림");

            Assert.AreEqual("러닝 <b>4</b>회 · <b>11.8</b>km · 인증 완료 <b>1</b>회", RecordsText.MonthSummary(days));
            Assert.AreEqual(9, RecordsText.DefaultDay(days), "그 달 마지막으로 달린 날");
            Assert.IsNull(RecordsText.DefaultDay(RecordsText.MonthDays(2026, 12, null, Seoul)));

            Assert.AreEqual("12월 3일 (목) · 2회", RecordsText.DayTitle(d3));
            Assert.AreEqual("6.2<size=13>km</size>", RecordsText.DayTotal(d3));
            Assert.AreEqual("12월 1일 (화)", RecordsText.DayTitle(days[0]), "한 번이면 횟수 없음");
            Assert.AreEqual("", RecordsText.DayTotal(days[0]), "한 번이면 아래 줄과 같아 뺌");
            Assert.AreEqual("오후 7:12 · 30:15 · 9'25\"/km", RecordsText.RowDetail(runs[1], Seoul));
            Assert.AreEqual("오전 10:00 · 30:00 · 10'00\"/km", RecordsText.RowDetail(runs[2], Seoul));

            Assert.AreEqual(2, RecordsText.LeadBlanks(2026, 12), "2026년 12월 1일은 화요일(일요일 시작)");
            Assert.AreEqual("2026년 12월", RecordsText.MonthTitle(2026, 12));
            Assert.AreEqual("2026-01", RecordsText.MonthParam(2026, 1));
        }

        [Test]
        public void MonthMovesBetweenTheFirstRunAndNow()
        {
            var now = Utc(2026, 12, 3, 3);
            var totals = new RunTotals { Runs = 5, FirstStartedAt = Utc(2026, 9, 30, 16), LastStartedAt = Utc(2026, 11, 30, 16) };
            Assert.AreEqual((2026, 12), RecordsText.DefaultMonth(totals, now, Seoul), "마지막 기록(서울 12/1)이 있는 달");
            Assert.AreEqual((2026, 11), RecordsText.DefaultMonth(new RunTotals { LastStartedAt = Utc(2026, 11, 20) }, now, Seoul));
            Assert.AreEqual((2026, 12), RecordsText.DefaultMonth(null, now, Seoul), "옛 서버·기록 없음이면 이번 달");

            Assert.IsTrue(RecordsText.CanGoPrev((2026, 11), totals, now, Seoul));
            Assert.IsFalse(RecordsText.CanGoPrev((2026, 10), totals, now, Seoul), "첫 기록(서울 10/1)이 있는 달까지");
            Assert.IsFalse(RecordsText.CanGoPrev((2026, 12), new RunTotals(), now, Seoul), "기록이 없으면 이번 달에서 못 감");
            Assert.IsTrue(RecordsText.CanGoNext((2026, 11), now, Seoul));
            Assert.IsFalse(RecordsText.CanGoNext((2026, 12), now, Seoul), "이번 달 뒤로는 못 감");

            Assert.AreEqual((2025, 12), RecordsText.Shift((2026, 1), -1));
            Assert.AreEqual((2027, 1), RecordsText.Shift((2026, 12), 1));
        }

        static bool Shown(AppScreen s, string name) => s.Root.Q(name).style.display != DisplayStyle.None;

        // 폰 시간대 그 달 d일 h시(테스트가 어느 시간대에서 돌든 같은 날에 들어가게)
        static DateTime LocalUtc(int y, int mo, int d, int h) => new DateTime(y, mo, d, h, 0, 0, DateTimeKind.Local).ToUniversalTime();

        [Test]
        public void ScreenShowsTotalsCalendarAndThePickedDay()
        {
            var s = new RecordsScreen();
            s.Create(null);
            Assert.IsFalse(Shown(s, "body"), "받기 전엔 본문 안 보임");
            Assert.IsTrue(Shown(s, "title"), "제목은 처음부터(스크롤 안 맨 위, QA 0096 #14)");

            var nowLocal = DateTime.Now;
            int y = nowLocal.Year, m = nowLocal.Month;
            var runs = new List<RunSummary>
            {
                Run("a", LocalUtc(y, m, 1, 9), 5200, "VERIFIED"),
                Run("b", LocalUtc(y, m, 1, 20), 1200, "UNVERIFIED"),
                Run("u", LocalUtc(y, m, 2, 9), 2600, "PENDING"),
            };
            var p = new Progress
            {
                VerifiedCount = 1, XpM = 5200,
                Totals = new RunTotals { Runs = 3, DistanceM = 9000, DurationS = 5400, FirstStartedAt = runs[0].StartedAt, LastStartedAt = runs[2].StartedAt },
            };
            s.Show(p, (y, m), runs);
            Assert.IsTrue(Shown(s, "body"));
            Assert.AreEqual("9.0", s.Root.Q<Label>("total-km").text);
            Assert.AreEqual(RecordsText.Runs(3), s.Root.Q<Label>("total-runs").text);
            Assert.AreEqual(RecordsText.TotalTime(5400), s.Root.Q<Label>("total-time").text);
            Assert.AreEqual("10'00\"", s.Root.Q<Label>("total-pace").text);
            Assert.AreEqual(RecordsText.TotalsNote(3, p), s.Root.Q<Label>("totals-note").text);
            Assert.AreEqual(RecordsText.MonthTitle(y, m), s.Root.Q<Label>("month-title").text);
            Assert.IsFalse(s.Root.Q<Button>("prev").enabledSelf, "첫 기록이 이번 달이면 이전 달 없음");
            Assert.IsFalse(s.Root.Q<Button>("next").enabledSelf);
            Assert.AreEqual(7, s.Root.Q("weekdays").childCount);

            var grid = s.Root.Q("grid");
            Assert.AreEqual(RecordsText.LeadBlanks(y, m) + DateTime.DaysInMonth(y, m), grid.childCount);
            var day1 = s.Root.Q("day-1").Q(className: "rc-cal-day");
            var day2 = s.Root.Q("day-2").Q(className: "rc-cal-day");
            Assert.IsNull(s.Root.Q("day-3"), "기록 없는 날은 누를 수 없음");
            Assert.IsTrue(day1.ClassListContains("rc-cal-day--lv4"), "6.4km → 4단계");
            Assert.IsFalse(day1.ClassListContains("rc-cal-day--unv"));
            Assert.IsNull(day1.Q<DashedBox>());
            Assert.IsTrue(day2.ClassListContains("rc-cal-day--lv2") && day2.ClassListContains("rc-cal-day--unv"));
            Assert.IsNotNull(day2.Q<DashedBox>(), "인증 완료가 없는 날은 점선");

            // 처음은 그 달 마지막으로 달린 날(2일)
            Assert.AreEqual(2, s.SelectedDay);
            Assert.IsTrue(day2.ClassListContains("rc-cal-day--on"));
            Assert.AreEqual(1, s.Root.Q("day-runs").childCount);
            var pending = s.Root.Q("run-u");
            Assert.AreEqual("인증 대기", pending.Q<Label>(className: "fr-chip-text").text);
            Assert.IsFalse(pending.Q(className: "fr-chip").ClassListContains("rr-chip--warn"), "대기는 회색");
            Assert.IsFalse(Shown(s, "month-empty"));

            s.SelectDay(1);
            Assert.AreEqual(1, s.SelectedDay);
            Assert.IsTrue(s.Root.Q("day-1").Q(className: "rc-cal-day").ClassListContains("rc-cal-day--on"));
            Assert.AreEqual(2, s.Root.Q("day-runs").childCount);
            Assert.IsTrue(s.Root.Q("day-runs")[0].ClassListContains("rc-run--first"));
            Assert.IsNotNull(s.Root.Q("run-a").Q(className: "rc-run-badge"), "인증 완료는 마크");
            Assert.IsNull(s.Root.Q("run-a").Q(className: "fr-chip"));
            Assert.IsTrue(s.Root.Q("run-b").Q(className: "fr-chip").ClassListContains("rr-chip--warn"), "미인증은 경고 칩");
            Assert.AreEqual("6.4<size=13>km</size>", s.Root.Q<Label>("day-total").text, "여러 번이면 그날 합");

            // 기록이 하나도 없어도 빈 화면이 아니라 누적 0 + 이번 달 달력 + 안내 한 줄
            s.Show(new Progress(), (y, m), new List<RunSummary>());
            Assert.IsTrue(Shown(s, "body"));
            Assert.AreEqual("0.0", s.Root.Q<Label>("total-km").text);
            Assert.AreEqual("–", s.Root.Q<Label>("total-pace").text);
            Assert.AreEqual(RecordsText.NoteNone, s.Root.Q<Label>("totals-note").text);
            Assert.IsNull(s.SelectedDay);
            Assert.IsTrue(Shown(s, "month-empty"));
            Assert.IsFalse(Shown(s, "day-head"));
            Assert.AreEqual(0, s.Root.Q("day-runs").childCount);
        }

        [Test]
        public void DetailIsTheResultScreenWithBackAndGhost()
        {
            var detail = RunResultScreen.Detail("run_1");
            detail.Create(null);
            Assert.AreEqual(RecordsText.DetailTitle, detail.Root.Q<Label>("title").text);
            Assert.IsTrue(Shown(detail, "back") && Shown(detail, "ghost"));
            Assert.IsFalse(Shown(detail, "close") || Shown(detail, "home") || Shown(detail, "records"), "F-03엔 닫기·홈으로·기록 보기 없음");
            Assert.AreEqual(RecordsText.GhostButton, detail.Root.Q<Button>("ghost").text);
            Assert.IsFalse(detail.Root.Q<Button>("ghost").enabledSelf, "기록을 받기 전엔 넘길 게 없어 꺼 둠");
            detail.Show(new RunDetail { RunId = "run_1", StartedAt = Utc(2026, 11, 3), DistanceM = 3000, DurationS = 1800, Verification = "PENDING" });
            Assert.IsTrue(detail.Root.Q<Button>("ghost").enabledSelf);
            Assert.IsFalse(detail.Root.Q("chip").ClassListContains("rr-chip--warn"), "대기는 회색(목록과 같게)");

            var result = new RunResultScreen("run_1");
            result.Create(null);
            Assert.AreEqual("운동 결과", result.Root.Q<Label>("title").text);
            Assert.IsTrue(Shown(result, "close") && Shown(result, "home") && Shown(result, "records"), "E-12 기록 보기 켬");
            Assert.IsFalse(Shown(result, "back") || Shown(result, "ghost"));
        }

        sealed class TabRoot : AppScreen
        {
            readonly string label;
            public int Shows;
            public TabRoot(string label) => this.label = label;
            protected override string Uxml => "UI/Placeholder";
            protected internal override void OnShow() => Shows++;
            public override string ToString() => label;
        }

        static Navigator Tabs()
        {
            var tabBar = new VisualElement();
            foreach (var n in new[] { "home", "records", "friends", "me" }) tabBar.Add(new Button { name = "tab-" + n });
            return new Navigator(new VisualElement(), tabBar, t => new TabRoot(t.ToString()));
        }

        static RunResultScreen OfflineResult()
        {
            var session = new RunSession(RunGoal.Default(GoalKind.Distance), () => 0);
            session.Start(0f);
            session.Finish(1200f, 9f);
            return RunResultScreen.Offline(session); // 서버를 안 부르는 결과 화면(같은 GoHome·GoRecords)
        }

        // #94 리뷰: 기록 탭에서 시작한 고스트 달리기 → 홈으로 = 홈 탭 첫 화면(홈 탭에 열어 둔 화면이 있어도), 그 화면은 다시 보이지 않음
        [Test]
        public void HomeFromAGhostRunStartedInRecordsIsTheHomeRoot()
        {
            var nav = Tabs();
            nav.ShowTabs(AppTab.Home);
            var oldDetail = new TabRoot("홈 탭 코스 상세");
            nav.Push(oldDetail);                     // 홈 탭에 코스 상세를 열어 둔 채
            nav.SelectTab(AppTab.Records);
            nav.Push(new TabRoot("기록 상세"));
            nav.Push(new TabRoot("코스 목록(고스트)"));
            var result = OfflineResult();
            nav.Push(result);
            int before = oldDetail.Shows;
            result.GoHome();
            Assert.AreEqual(AppTab.Home, nav.CurrentTab);
            Assert.AreEqual("Home", nav.Current.ToString(), "옛 코스 상세가 아니라 홈 첫 화면");
            Assert.IsFalse(nav.CanPop);
            Assert.AreEqual(before, oldDetail.Shows, "정리될 옛 화면은 잠깐도 보이지 않음(요청을 보내지 않게)");
            nav.SelectTab(AppTab.Records);
            Assert.AreEqual("Records", nav.Current.ToString(), "결과까지 쌓였던 기록 탭도 목록으로");
        }

        [Test]
        public void SeeRecordsGoesToTheListEvenIfAnOldDetailWasOpen()
        {
            var tabBar = new VisualElement();
            foreach (var n in new[] { "home", "records", "friends", "me" }) tabBar.Add(new Button { name = "tab-" + n });
            var nav = new Navigator(new VisualElement(), tabBar, t => new TabRoot(t.ToString()));
            nav.ShowTabs(AppTab.Records);
            nav.Push(new TabRoot("옛 상세"));        // 기록 탭에서 상세를 열어 둔 채
            nav.SelectTab(AppTab.Home);
            var session = new RunSession(RunGoal.Default(GoalKind.Distance), () => 0);
            session.Start(0f);
            session.Finish(1200f, 9f);
            var result = RunResultScreen.Offline(session); // 서버를 안 부르는 결과 화면(같은 GoRecords)
            nav.Push(new TabRoot("코스 상세"));
            nav.Push(result);
            result.GoRecords();
            Assert.AreEqual(AppTab.Records, nav.CurrentTab);
            Assert.AreEqual("Records", nav.Current.ToString(), "옛 상세가 아니라 목록");
            Assert.IsFalse(nav.CanPop);
        }

        [Test]
        public void GhostFromRecordIsPickedInRunSetup()
        {
            var ghost = new RunSummary { RunId = "run_g", StartedAt = Utc(2026, 10, 5, 1), DistanceM = 5130, DurationS = 1880, Verification = "UNVERIFIED" };
            var host = new VisualElement();
            new RunSetupView(host, new CourseDetail { CourseId = "crs_space_loop", Name = "우주 루프" },
                             new RunSetupPrefs(new MemoryPrefs()), ghost);
            Assert.IsTrue(host.Q("ghost-switch").ClassListContains("ghost-switch--on"), "고스트가 켜진 채");
            Assert.IsTrue(host.Q("ghost-picked").IsVisible());
            Assert.AreEqual(MyText.DateWithDay(ghost.StartedAt) + " · 5.1km · 31:20", host.Q<Label>("ghost-summary").text);

            var list = new CourseListScreen(ghost);
            list.Create(null);
            Assert.AreEqual(CourseText.GhostLead, list.Root.Q<Label>("lead").text);
            Assert.IsTrue(Shown(list, "back"), "기록 탭에 쌓였을 땐 뒤로");
            var home = new CourseListScreen();
            home.Create(null);
            Assert.IsFalse(Shown(home, "back"), "홈 탭 C-01은 Figma대로 뒤로 없음");
        }
    }
}
