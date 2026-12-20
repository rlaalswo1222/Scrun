using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine.UIElements;

namespace Scrun.App
{
    // 기록 탭 첫 화면 F-01(계획 0053 → 0091 PR 4, 상준 프로토 12/03 records.js "누적 카드 + 달력").
    //  - 누적 기록: GET /users/me/progress의 totals(끝낸 러닝 전부, 목록과 같은 공식 값) + 인증 완료 횟수·경험치로 안내 한 줄
    //  - 달력: 처음엔 마지막 기록이 있는 달(totals.lastStartedAt, 없으면 이번 달). ‹ ›로 첫 기록 달부터 이번 달까지.
    //    그 달 기록은 GET /runs?month= 를 끝 쪽까지(한 달 20개 넘으면 이어 받음). 날짜 칸 색 = 그날 거리 4단계, 인증 완료가 없는 날은 점선
    //  - 고른 날(처음은 그 달 마지막으로 달린 날)의 기록 줄 → F-03(RunResultScreen.Detail)
    // 기록이 없어도 누적 카드(0)와 이번 달 달력(빈 화면·달리기 시작 없음, 12/03 상준). 보일 때마다 조용히 새로, 처음만 스켈레톤
    public sealed class RecordsScreen : AppScreen
    {
        ScrollView scroll;
        VisualElement body; // 제목·당김 안내·상태 칸 아래 본문(받는 중·실패엔 이것만 숨김, 제목은 남음)
        StateView state;
        Label totalKm, totalRuns, totalTime, totalPace, totalsNote, monthTitle, monthSum, dayTitle, dayTotal, monthEmpty;
        Button prev, next;
        VisualElement grid, dayHead, dayRuns;
        PullToRefresh pull;

        Progress progress;
        (int year, int month) ym;
        bool picked;          // 사람이 달을 옮겼음(다시 보일 때 마지막 기록 달로 되돌리지 않음)
        int? selectedDay;     // 고른 날(1–31), 없으면 그 달 마지막으로 달린 날
        readonly Dictionary<string, List<RunSummary>> months = new Dictionary<string, List<RunSummary>>();
        bool loading, loaded;
        int seq;              // 달을 빨리 옮기면 늦게 온 옛 응답을 버림

        protected override string Uxml => "UI/Records";

        // 테스트
        internal (int year, int month) Month => ym;
        internal int? SelectedDay => selectedDay;

        protected override void OnCreate()
        {
            scroll = Q<ScrollView>("scroll");
            body = Q<VisualElement>("body");
            state = new StateView(Q<VisualElement>("state"), SkeletonKind.Cards, "기록을 불러오지 못했어요", body);
            Q<Label>("title").text = RecordsText.Title;
            Q<Label>("totals-title").text = RecordsText.TotalsTitle;
            Q<Label>("runs-key").text = RecordsText.RunsKey;
            Q<Label>("time-key").text = RecordsText.TimeKey;
            Q<Label>("pace-key").text = RecordsText.PaceKey;
            totalKm = Q<Label>("total-km");
            totalRuns = Q<Label>("total-runs");
            totalTime = Q<Label>("total-time");
            totalPace = Q<Label>("total-pace");
            totalsNote = Q<Label>("totals-note");
            monthTitle = Q<Label>("month-title");
            monthSum = Q<Label>("month-sum");
            prev = Q<Button>("prev");
            next = Q<Button>("next");
            prev.clicked += () => Move(-1);
            next.clicked += () => Move(1);
            grid = Q<VisualElement>("grid");
            dayHead = Q<VisualElement>("day-head");
            dayTitle = Q<Label>("day-title");
            dayTotal = Q<Label>("day-total");
            dayRuns = Q<VisualElement>("day-runs");
            monthEmpty = Q<Label>("month-empty");
            monthEmpty.text = RecordsText.MonthEmpty;
            BuildWeekdays(Q<VisualElement>("weekdays"));
            BuildLegend(Q<VisualElement>("legend"));
            pull = new PullToRefresh(scroll, Q<Label>("pull"), () => Load(fromPull: true));

            ym = RecordsText.MonthOf(DateTime.UtcNow);
            body.SetVisible(false);
        }

        protected internal override void OnShow() => Load();

        // 누적(progress)과 보일 달을 같이. 처음만 스켈레톤(실패하면 그 자리), 다시 보이면 지금 화면을 둔 채 조용히
        async void Load(bool fromPull = false)
        {
            if (loading) return;
            loading = true;
            int my = ++seq;
            if (fromPull) pull.Busy(true);
            if (!loaded) ShowCached();
            Progress gotProgress = null;
            List<RunSummary> gotMonth = null;
            (int year, int month) target = ym;
            Func<Task> work = async () =>
            {
                gotProgress = await Api.Users.ProgressAsync();
                if (!picked) target = RecordsText.DefaultMonth(gotProgress.Totals, DateTime.UtcNow);
                gotMonth = await MonthRuns(target);
            };
            bool ok = loaded
                ? await Feedback.Run(work, () => Load(fromPull), e => e.Failure != ApiFailure.NotLoggedIn && Nav?.Current != this, overlay: false)
                : await Feedback.Load(state, false, work, () => Load(), null, () => my == seq);
            loading = false;
            pull.Busy(false);
            if (Root.panel == null || !ok) return;
            if (my == seq) Show(gotProgress, target, gotMonth);
            else // 그새 달을 옮겼음: 그 달은 FetchMonth가 맡고, 누적·받은 달만 반영
            {
                progress = gotProgress;
                months[RecordsText.MonthParam(target.year, target.month)] = gotMonth;
                RenderTotals();
                RenderMonth();
            }
        }

        // 앱을 다시 켰을 때: 지난 응답(누적·그 달 첫 쪽)으로 먼저(계획 0074 A)
        void ShowCached()
        {
            var p = Api.Users.CachedProgress();
            if (p == null) return;
            var target = picked ? ym : RecordsText.DefaultMonth(p.Totals, DateTime.UtcNow);
            var page = Api.Runs.CachedList(RecordsText.MonthParam(target.year, target.month));
            if (page == null) return;
            Show(p, target, page.Items ?? new List<RunSummary>());
            state.Clear();
        }

        // 그 달 기록 전부(최신순 20개씩)
        static async Task<List<RunSummary>> MonthRuns((int year, int month) m)
        {
            var all = new List<RunSummary>();
            string cursor = null, month = RecordsText.MonthParam(m.year, m.month);
            for (int i = 0; i < 50; i++) // 한 달 1000개에서 멈춤(무한 반복 방지)
            {
                var page = await Api.Runs.ListAsync(cursor, month);
                all.AddRange(page.Items ?? new List<RunSummary>());
                cursor = page.NextCursor;
                if (cursor == null) break;
            }
            return all;
        }

        // 받은 값으로 그림(테스트도 이걸로)
        internal void Show(Progress p, (int year, int month) month, List<RunSummary> runs)
        {
            progress = p ?? new Progress();
            if (ym != month) selectedDay = null;
            ym = month;
            months[RecordsText.MonthParam(ym.year, ym.month)] = runs ?? new List<RunSummary>();
            loaded = true;
            state.Clear();
            body.SetVisible(true);
            RenderTotals();
            RenderMonth();
        }

        void RenderTotals()
        {
            var t = progress.Totals ?? new RunTotals();
            totalKm.text = RecordsText.TotalKm(t.DistanceM);
            totalRuns.text = RecordsText.Runs(t.Runs);
            totalTime.text = RecordsText.TotalTime(t.DurationS);
            totalPace.text = RecordsText.AvgPace(t.DistanceM, t.DurationS);
            totalsNote.text = RecordsText.TotalsNote(t.Runs, progress);
        }

        // ‹ ›: 그 달을 받아 둔 적이 있으면 바로 그리고 조용히 새로, 없으면 빈 달력을 먼저 그린 뒤 받으면 채움
        internal void Move(int k)
        {
            var now = DateTime.UtcNow;
            if (k < 0 ? !RecordsText.CanGoPrev(ym, progress?.Totals, now) : !RecordsText.CanGoNext(ym, now)) return;
            picked = true;
            ym = RecordsText.Shift(ym, k);
            selectedDay = null;
            string key = RecordsText.MonthParam(ym.year, ym.month);
            if (!months.ContainsKey(key))
            {
                var cached = Api.Runs.CachedList(key);
                if (cached != null) months[key] = cached.Items ?? new List<RunSummary>();
            }
            RenderMonth();
            FetchMonth();
        }

        // 보이는 달을 새로 받음. 실패하면 안내창의 "다시 시도"로 같은 달을 다시(그새 다른 달로 옮겼으면 안 함)
        async void FetchMonth()
        {
            int my = ++seq;
            var target = ym;
            string key = RecordsText.MonthParam(target.year, target.month);
            List<RunSummary> got = null;
            bool ok = await Feedback.Run(async () => got = await MonthRuns(target), () => { if (ym == target) FetchMonth(); },
                                         e => my != seq || (e.Failure != ApiFailure.NotLoggedIn && Nav?.Current != this), overlay: false);
            if (!ok || my != seq || Root.panel == null || ym != target) return;
            months[key] = got;
            RenderMonth();
        }

        void RenderMonth()
        {
            var now = DateTime.UtcNow;
            monthTitle.text = RecordsText.MonthTitle(ym.year, ym.month);
            prev.SetEnabled(RecordsText.CanGoPrev(ym, progress?.Totals, now));
            next.SetEnabled(RecordsText.CanGoNext(ym, now));
            months.TryGetValue(RecordsText.MonthParam(ym.year, ym.month), out var runs);
            var days = RecordsText.MonthDays(ym.year, ym.month, runs);
            monthSum.text = RecordsText.MonthSummary(days);
            if (selectedDay == null || !days[selectedDay.Value - 1].HasRuns) selectedDay = RecordsText.DefaultDay(days);
            var today = RecordsText.MonthOf(now) == ym ? DateTime.Now.Day : 0;

            grid.Clear();
            for (int i = 0; i < RecordsText.LeadBlanks(ym.year, ym.month); i++) grid.Add(Cell());
            foreach (var d in days) grid.Add(DayCell(d, d.Date.Day == today));
            RenderDay(days);
        }

        static VisualElement Cell()
        {
            var c = new VisualElement { pickingMode = PickingMode.Ignore };
            c.AddToClassList("rc-cal-cell");
            return c;
        }

        // 날짜 칸: 기록 있는 날만 버튼(색 = 거리 단계, 점선 = 인증 완료 없음), 오늘은 옅은 고리, 고른 날은 흰 고리
        VisualElement DayCell(RecordsText.Day d, bool today)
        {
            var cell = Cell();
            var mark = new VisualElement { pickingMode = PickingMode.Ignore };
            mark.AddToClassList("rc-cal-day");
            mark.EnableInClassList("rc-cal-day--today", today);
            var num = UiExtensions.Text(d.Date.Day.ToString(), "rc-cal-num");
            num.pickingMode = PickingMode.Ignore;
            if (!d.HasRuns)
            {
                mark.Add(num);
                cell.Add(mark);
                return cell;
            }
            int day = d.Date.Day;
            var b = new Button(() => SelectDay(day)) { name = "day-" + day };
            b.AddToClassList("rc-cal-btn");
            mark.AddToClassList("rc-cal-day--has");
            mark.AddToClassList("rc-cal-day--lv" + RecordsText.HeatLevel(d.Meters));
            mark.EnableInClassList("rc-cal-day--unv", d.AllUnverified);
            mark.EnableInClassList("rc-cal-day--on", day == selectedDay);
            mark.Add(num);
            if (d.AllUnverified) mark.Add(new DashedBox { Radius = 10f });
            b.Add(mark);
            cell.Add(b);
            return cell;
        }

        internal void SelectDay(int day)
        {
            if (selectedDay == day) return;
            selectedDay = day;
            RenderMonth();
        }

        void RenderDay(List<RecordsText.Day> days)
        {
            dayRuns.Clear();
            bool any = selectedDay != null;
            dayHead.SetVisible(any);
            monthEmpty.SetVisible(!any);
            if (!any) return;
            var d = days[selectedDay.Value - 1];
            dayTitle.text = RecordsText.DayTitle(d);
            dayTotal.text = RecordsText.DayTotal(d);
            foreach (var r in d.Runs) dayRuns.Add(Row(r));
            dayRuns[0].AddToClassList("rc-run--first"); // USS엔 :first-child가 없음
        }

        // 기록 줄: 거리(+ 인증 완료 표시) / 시각 · 시간 · 페이스, 인증 완료가 아니면 칩, 오른쪽 ›
        Button Row(RunSummary r)
        {
            var run = r;
            var row = new Button(() => Open(run)) { name = "run-" + r.RunId };
            row.AddToClassList("ui-card");
            row.AddToClassList("ui-card--tap");
            row.AddToClassList("rc-run");
            var text = new VisualElement { pickingMode = PickingMode.Ignore };
            text.AddToClassList("rc-run-text");
            var top = new VisualElement { pickingMode = PickingMode.Ignore };
            top.AddToClassList("rc-run-top");
            var km = UiExtensions.Text(FriendText.Km(r.DistanceM, unit: false) + "<size=14>km</size>", "rc-run-km");
            top.Add(km);
            bool verified = r.Verification == VerifyStatus.Verified;
            if (verified)
            {
                var badge = new VisualElement { pickingMode = PickingMode.Ignore };
                badge.AddToClassList("rc-run-badge");
                top.Add(badge);
            }
            text.Add(top);
            text.Add(UiExtensions.Text(RecordsText.RowDetail(r), "rc-run-detail"));
            row.Add(text);
            if (!verified)
            {
                var (label, _) = RunResultText.Chip(r.Verification);
                var chip = FriendParts.Chip(label, FriendParts.ChipKind.Gray);
                chip.EnableInClassList("rr-chip--warn", RunResultText.ChipWarn(r.Verification));
                row.Add(chip);
            }
            var chev = new VisualElement { pickingMode = PickingMode.Ignore };
            chev.AddToClassList("ui-chev");
            row.Add(chev);
            return row;
        }

        void Open(RunSummary r)
        {
            if (Nav.Current == this) Nav.Push(RunResultScreen.Detail(r.RunId));
        }

        static void BuildWeekdays(VisualElement row)
        {
            foreach (var w in RecordsText.Weekdays) row.Add(UiExtensions.Text(w, "rc-cal-wd"));
        }

        // "적게 ■■■■ 많이   ┅ 점선 = 미인증"
        static void BuildLegend(VisualElement row)
        {
            var heat = new VisualElement { pickingMode = PickingMode.Ignore };
            heat.AddToClassList("rc-lg-group");
            heat.Add(UiExtensions.Text(RecordsText.LegendFew, "rc-lg-text"));
            for (int lv = 1; lv <= 4; lv++)
            {
                var sq = new VisualElement { pickingMode = PickingMode.Ignore };
                sq.AddToClassList("rc-lg-sq");
                sq.AddToClassList("rc-cal-day--lv" + lv);
                sq.EnableInClassList("rc-lg-sq--first", lv == 1);
                sq.EnableInClassList("rc-lg-sq--last", lv == 4);
                heat.Add(sq);
            }
            heat.Add(UiExtensions.Text(RecordsText.LegendMany, "rc-lg-text"));
            row.Add(heat);
            var unv = new VisualElement { pickingMode = PickingMode.Ignore };
            unv.AddToClassList("rc-lg-group");
            var dash = new VisualElement { pickingMode = PickingMode.Ignore };
            dash.AddToClassList("rc-lg-sq");
            dash.AddToClassList("rc-lg-sq--unv");
            dash.Add(new DashedBox { Radius = 3f, Dash = 2f, Gap = 1.6f });
            unv.Add(dash);
            unv.Add(UiExtensions.Text(RecordsText.LegendUnverified, "rc-lg-text"));
            row.Add(unv);
        }
    }
}
