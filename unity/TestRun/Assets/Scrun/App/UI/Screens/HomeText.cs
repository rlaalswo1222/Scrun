using System;
using System.Collections.Generic;
using System.Linq;

namespace Scrun.App
{
    // 홈 B-01–B-04 상태 고르기와 글자(계획 0057 → 0091 PR 3 프로토 12/03 "지구 위 러닝머신" 홈). 화면 없이 EditMode로 확인한다.
    // 큰 제목은 없어지고(화면 낭독기용 이름만) 이번 주 궤도 카드 한 줄·캐릭터 말풍선이 상태를 말한다. 문구는 프로토 home.js 그대로,
    // 프로토와 다르게 둔 것은 그 줄에 적음(상준 확인 표는 계획 0091)
    public static class HomeText
    {
        public enum State
        {
            First,    // B-04 끝낸 러닝이 하나도 없음(미인증 포함, 계획 0057 정할 것 4 가)
            NoGoal,   // B-02 기록은 있고 주간 목표 없음
            Progress, // B-01 목표를 덜 채움
            Done,     // B-03 채운 횟수 ≥ 목표
        }

        public static State Pick(HomeData h)
        {
            if (h?.RecentRuns == null || h.RecentRuns.Count == 0) return State.First;
            if (!WeeklyGoalText.HasGoal(h.WeeklyGoal)) return State.NoGoal;
            return h.WeeklyGoal.DoneCount >= h.WeeklyGoal.TargetCount ? State.Done : State.Progress;
        }

        public const string ScreenName = "홈";
        public const string Start = "달리기 시작";
        public const string FailTitle = "홈을 불러오지 못했어요"; // 프로토에 없음(앱 공통 상태 칸)

        // ---- 이번 주 궤도 카드 ----
        public const string WeekLabel = "이번 주 목표";
        public const string EmptyRange = "주 1–7회";
        public const string EmptySet = "목표 정하기";
        public const string EmptyMsg = "목표가 없어도 달릴 수 있어요";

        // 주간 목표에 세는 러닝(서버 growth.py counts_weekly: 인증 완료 + 공식 시간 5분 이상)
        public const int WeeklyMinS = 300;

        // 서버 daysLeft(오늘 포함, 목표가 있으면 1–7). 없으면 비움(앱이 지어내지 않음)
        public static string DaysLeft(WeeklyGoal g) => g?.DaysLeft is int d ? $"{d}일 남음" : "";

        public const string DefaultName = "러너"; // 닉네임을 못 받았을 때

        // "2" + "/3회"
        public static string CountDone(WeeklyGoal g) => Math.Max(0, g?.DoneCount ?? 0).ToString();
        public static string CountTarget(WeeklyGoal g) => $"/{g?.TargetCount ?? 0}회";

        public static string WeekMessage(WeeklyGoal g, bool ranToday)
        {
            int n = g?.TargetCount ?? 0, done = g?.DoneCount ?? 0, left = Math.Max(0, n - done);
            if (done >= n) return "이번 주 목표를 채웠어요";
            if (ranToday) return $"오늘 달렸어요. {left}번 더 달리면 목표 달성";
            return left == 1 ? "오늘 달리면 목표 달성" : $"{left}번 더 달리면 목표 달성";
        }

        // 오늘(폰 시간대) 주간 목표에 세는 러닝을 했는지. 홈 응답의 최근 기록 3개로만 봄: 오늘 그 뒤에 짧은·미인증 러닝을 3번 넘게 하면
        // 놓침(서버가 판정 필드를 주면 그것으로, 계획 0091 PR 3 표)
        public static bool RanToday(IEnumerable<RunSummary> recent, DateTime nowLocal) =>
            (recent ?? Enumerable.Empty<RunSummary>()).Any(r => r != null && RunResultText.IsVerified(r.Verification)
                && r.DurationS >= WeeklyMinS && r.StartedAt.ToLocalTime().Date == nowLocal.Date);

        // ---- 이름판 ----
        // "다음 옷까지 0.4km"(레벨마다 러닝복 한 벌, BL-34), 마지막이면 "모든 러닝복을 모았어요"
        public static string NextOutfit(Progress p) =>
            p?.NextLevelRemainingM is int m ? "다음 옷까지 " + MyText.KmLeft(m) : "모든 러닝복을 모았어요";

        // 레벨 막대 0–1: 이번 레벨 시작부터 다음 레벨까지 중 얼마나. 마지막 레벨이면 가득
        public static float LevelFill(Progress p)
        {
            if (p == null) return 0f;
            if (p.NextLevelAtM is not int next) return 1f;
            int start = LevelStart(p);
            if (next <= start) return 1f;
            return Math.Max(0f, Math.Min(1f, (p.XpM - start) / (float)(next - start)));
        }

        static int LevelStart(Progress p)
        {
            var starts = p.LevelStartsM;
            int i = p.Level - 1;
            if (starts != null && i >= 0 && i < starts.Count) return starts[i];
            i = Math.Max(0, Math.Min(MyText.LevelStartKm.Length - 1, i));
            return MyText.LevelStartKm[i] * 1000;
        }

        // ---- 캐릭터 말풍선(누르면 한마디, 프로토 CHAR_SAY·padPose) ----
        // 첫 이용은 프로토에서 '손 흔들기' 자세라 "오늘 잘 달렸어요!"가 나오는데 달린 적이 없어 맞지 않음 → "안녕하세요!"
        public static string Say(HomeData h, DateTime nowLocal)
        {
            var s = Pick(h);
            if (s == State.First) return "안녕하세요!";
            if (s == State.Done) return Celebrate;
            var last = h.RecentRuns.Where(r => r != null).Select(r => r.StartedAt.ToLocalTime()).DefaultIfEmpty(DateTime.MinValue).Max();
            if (last.Date == nowLocal.Date) return "오늘 잘 달렸어요!";
            if (last != DateTime.MinValue && nowLocal - last > TimeSpan.FromDays(3)) return "기다리고 있었어요";
            return s == State.Progress ? "준비됐어요!" : "안녕하세요!";
        }

        // 들어올 때 한 번: 첫 이용이면 인사(이 기기·계정에 한 번), 이번 주 목표를 처음 채웠으면 축하(그 주기에 한 번). 없으면 null
        public const string Greet = "반가워요! 같이 달려요";
        public const string Celebrate = "이번 주 목표 달성!";

        public static string EnterLine(HomeData h, bool greeted, string celebratedCycle) => Pick(h) switch
        {
            State.First when !greeted => Greet,
            State.Done when CycleKey(h.WeeklyGoal) != celebratedCycle => Celebrate,
            _ => null,
        };

        public static string CycleKey(WeeklyGoal g) => g?.CycleStart?.ToString("yyyy-MM-dd") ?? "";
    }
}
