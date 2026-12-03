using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Scrun.App
{
    // 기록 탭 F-01(계획 0053 → 0091 PR 4, 상준 프로토 12/03 records.js) 글자와 계산. 화면 없이 EditMode로 확인한다.
    // 위 "누적 기록" 카드(서버 progress.totals, 끝낸 러닝 전부: 인증 완료·미인증·대기) + 달력 히트맵(GET /runs?month=) + 고른 날의 기록.
    // 시간대는 폰 시간대(TimeZoneInfo.Local). 서버의 month는 가입 때 보낸 사용자 시간대 기준이라, 폰 시간대를 바꾸지 않았으면 같다(가설)
    public static class RecordsText
    {
        public const string Title = "기록";
        public const string DetailTitle = "기록 상세";
        public const string GhostButton = "이 기록으로 고스트 달리기";

        // ---- 누적 기록 카드 ----
        public const string TotalsTitle = "누적 기록";
        public const string RunsKey = "러닝";
        public const string TimeKey = "총 시간";
        public const string PaceKey = "평균 페이스";
        public const string NoteNone = "러닝 뒤 계기판을 인증하면 레벨과 인증 마크에 반영돼요";

        // 큰 숫자 "12.3"(km는 옆 칸). 소수 한 자리 버림(합이 각 기록보다 커 보이지 않게)
        public static string TotalKm(int meters) => (Math.Floor(Math.Max(0, meters) / 100.0) / 10.0).ToString("0.0", CultureInfo.InvariantCulture);

        // 단위는 작게(프로토 <small>, UI Toolkit 리치 텍스트)
        const string Small = "<size=12>";
        public static string Runs(int n) => $"{Math.Max(0, n)}{Small}회</size>";

        // "1시간 5분" / "42분". 분은 버림(59분 30초가 "60분"이 되지 않게)
        public static string TotalTime(int seconds)
        {
            seconds = Math.Max(0, seconds);
            int h = seconds / 3600, m = seconds % 3600 / 60;
            return h > 0 ? $"{h}{Small}시간</size> {m}{Small}분</size>" : $"{m}{Small}분</size>";
        }

        // 평균 페이스 9'25", 거리가 0이면 "–"
        public static string AvgPace(int meters, int seconds) => FriendText.Pace(RunResultText.AvgPace(meters, seconds), unit: false) ?? "–";

        // "인증 완료 3회 · 8.4km만 레벨과 인증 마크에 반영돼요"(경험치 = 인증 완료 기록의 공식 거리 합)
        public static string TotalsNote(int runs, Progress p) =>
            runs > 0 && p != null ? $"인증 완료 {p.VerifiedCount}회 · {FriendText.KmShort(p.XpM)}만 레벨과 인증 마크에 반영돼요" : NoteNone;

        // ---- 달력 ----
        public const string MonthEmpty = "이 달에는 아직 기록이 없어요";
        public const string LegendFew = "적게";
        public const string LegendMany = "많이";
        public const string LegendUnverified = "점선 = 미인증";
        public static readonly string[] Weekdays = { "일", "월", "화", "수", "목", "금", "토" };

        // 거리 4단계(프로토 HEAT_STEPS, 팀 기준): 2.5km 미만 · 3.5 미만 · 5 미만 · 5km 이상. 코스 한 바퀴(3km 안팎)가 2단계
        public static readonly int[] HeatStepsM = { 2500, 3500, 5000 };
        public static int HeatLevel(int meters) => 1 + HeatStepsM.Count(t => meters >= t);

        public static string MonthTitle(int year, int month) => $"{year}년 {month}월";
        public static string MonthParam(int year, int month) => $"{year:0000}-{month:00}";

        // 그 달 1일 앞 빈칸 수(일요일 시작)
        public static int LeadBlanks(int year, int month) => (int)new DateTime(year, month, 1).DayOfWeek;

        public sealed class Day
        {
            public DateTime Date;      // 폰 시간대 그날
            public readonly List<RunSummary> Runs = new List<RunSummary>(); // 시작 순
            public int Meters;
            public int Verified;
            public bool HasRuns => Runs.Count > 0;
            public bool AllUnverified => HasRuns && Verified == 0; // 인증 완료가 하나도 없는 날 = 점선
        }

        // 그 달 날짜마다(1일 = [0]) 기록을 모음. 다른 달 기록은 버림(서버 month와 폰 시간대가 다를 때)
        public static List<Day> MonthDays(int year, int month, IEnumerable<RunSummary> runs, TimeZoneInfo zone = null)
        {
            int n = DateTime.DaysInMonth(year, month);
            var days = new List<Day>(n);
            for (int d = 1; d <= n; d++) days.Add(new Day { Date = new DateTime(year, month, d) });
            foreach (var r in (runs ?? Enumerable.Empty<RunSummary>()).Where(r => r != null).OrderBy(r => ToUtc(r.StartedAt)))
            {
                var t = Local(r.StartedAt, zone);
                if (t.Year != year || t.Month != month) continue;
                var day = days[t.Day - 1];
                day.Runs.Add(r);
                day.Meters += Math.Max(0, r.DistanceM);
                if (r.Verification == VerifyStatus.Verified) day.Verified++;
            }
            return days;
        }

        // "러닝 4회 · 12.3km · 인증 완료 3회"(숫자 굵게)
        public static string MonthSummary(IReadOnlyList<Day> days)
        {
            int runs = days.Sum(d => d.Runs.Count), meters = days.Sum(d => d.Meters), verified = days.Sum(d => d.Verified);
            return $"러닝 <b>{runs}</b>회 · <b>{TotalKm(meters)}</b>km · 인증 완료 <b>{verified}</b>회";
        }

        // 처음 고를 날: 그 달 마지막으로 달린 날(없으면 null)
        public static int? DefaultDay(IReadOnlyList<Day> days)
        {
            for (int i = days.Count - 1; i >= 0; i--) if (days[i].HasRuns) return i + 1;
            return null;
        }

        // "12월 3일 (수)", 두 번 넘게 달렸으면 " · 2회"
        public static string DayTitle(Day d) =>
            $"{d.Date.Month}월 {d.Date.Day}일 ({Weekdays[(int)d.Date.DayOfWeek]})" + (d.Runs.Count > 1 ? $" · {d.Runs.Count}회" : "");

        // 여러 번 달린 날만 오른쪽에 그날 합 "6.2km"(한 번이면 아래 줄과 같아 뺌)
        public static string DayTotal(Day d) => d.Runs.Count > 1 ? $"{TotalKm(d.Meters)}<size=13>km</size>" : "";

        // 기록 줄 아래 "오후 7:12 · 30:15 · 9'25"/km"
        public static string RowDetail(RunSummary r, TimeZoneInfo zone = null)
        {
            var t = Local(r.StartedAt, zone);
            int h12 = t.Hour % 12 == 0 ? 12 : t.Hour % 12;
            string pace = FriendText.Pace(r.AvgPaceSPerKm);
            return $"{(t.Hour < 12 ? "오전" : "오후")} {h12}:{t.Minute:00} · {FriendText.Duration(r.DurationS)}" + (pace != null ? " · " + pace : "");
        }

        // ---- 달 옮기기: 첫 기록이 있는 달부터 이번 달까지(프로토 monthBounds), 처음엔 마지막 기록이 있는 달 ----
        public static (int year, int month) MonthOf(DateTime utc, TimeZoneInfo zone = null)
        {
            var t = Local(utc, zone);
            return (t.Year, t.Month);
        }

        public static (int year, int month) DefaultMonth(RunTotals totals, DateTime nowUtc, TimeZoneInfo zone = null) =>
            MonthOf(totals?.LastStartedAt ?? nowUtc, zone);

        public static (int year, int month) Shift((int year, int month) ym, int k)
        {
            var t = new DateTime(ym.year, ym.month, 1).AddMonths(k);
            return (t.Year, t.Month);
        }

        static int Index((int year, int month) ym) => ym.year * 12 + ym.month - 1;

        // 이전 달: 그 달에 첫 기록보다 앞선 달이 아니어야(기록이 없으면 이번 달에서 못 감)
        public static bool CanGoPrev((int year, int month) ym, RunTotals totals, DateTime nowUtc, TimeZoneInfo zone = null)
        {
            var first = totals?.FirstStartedAt is DateTime f ? MonthOf(f, zone) : MonthOf(nowUtc, zone);
            return Index(ym) > Index(first);
        }

        public static bool CanGoNext((int year, int month) ym, DateTime nowUtc, TimeZoneInfo zone = null) =>
            Index(ym) < Index(MonthOf(nowUtc, zone));

        static DateTime Local(DateTime utc, TimeZoneInfo zone) => TimeZoneInfo.ConvertTimeFromUtc(ToUtc(utc), zone ?? TimeZoneInfo.Local);

        static DateTime ToUtc(DateTime t) =>
            t.Kind == DateTimeKind.Utc ? t : t.Kind == DateTimeKind.Local ? t.ToUniversalTime() : DateTime.SpecifyKind(t, DateTimeKind.Utc);
    }
}
