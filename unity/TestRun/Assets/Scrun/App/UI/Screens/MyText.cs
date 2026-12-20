using System;
using System.Globalization;

namespace Scrun.App
{
    // 마이 탭(H-01·H-04·H-09·H-10·H-11, 계획 0049) 글자. Figma 문구 그대로인 것과 Figma에 없어 임시로 쓴 것(상준 확인)을 나눠 적는다.
    public static class MyText
    {
        // 계정 삭제 확인 시트(계획 0058, Figma에 없어 임시 · 상준 확인). G-11 친구 삭제 시트와 같은 모양
        public const string DeleteTitle = "계정을 삭제할까요?";
        public const string DeleteBody = "러닝 기록·인증·레벨·친구·주간 목표·보정값이 모두 지워지고 되돌릴 수 없어요.";
        public const string DeleteKakao = "카카오 연결도 끊겨요. 같은 카카오 계정으로 다시 가입하면 새 계정으로 시작해요.";
        public const string DeleteConfirm = "계정 삭제";
        public const string Deleted = "계정을 삭제했어요."; // 로그인 화면 안내

        // 아직 없는 기능(계획 0049 정할 것 1 나): 메뉴·칸은 보이고 누르면 이 안내
        public const string SoonTitle = "준비 중이에요";                                 // 임시
        public const string SoonBody = "곧 쓸 수 있게 만들고 있어요.";                     // 임시
        public const string Soon = "준비 중";                                          // 메뉴 오른쪽 설명(임시)
        // 속도 계산 방식(계획 0060, 개발 빌드에서만 보이는 실험 메뉴라 상준 확인 불필요)
        public const string SpeedMethodTitle = "속도 계산 방식(실험)";
        public const string SpeedMethodSub = "개발 빌드에서만 보여요";
        public const string SpeedMethodInfo =
            "달리기 속도를 어떻게 계산할지 골라요. 새 두 방식은 에어팟을 끼고 다시 보정해야 적용되고, 그 전엔 기본과 같아요. " +
            "달리는 중 화면 아래 개발 표시에 세 방식 값이 같이 보여요.";

        // 러닝복 세트(BL-34 ②, Figma H-04 "[세트 구성: 💡 제안, 팀 확인]"). 단계 = 서버 progress.outfitStage(1–6)
        static readonly string[] Outfits = { "기본 러닝복", "기능성 세트", "스포츠 세트", "퍼포먼스 세트", "레이스 세트", "엘리트 세트" };

        // 레벨 표(H-04)의 각 레벨 시작 거리(km). 서버 GROWTH_LEVEL_M(기본 3·10·25·50·100 km, BL-34 ③ 11/06 확정)과 같게:
        // 서버 임계값을 바꾸면 여기도(지금 레벨·다음 레벨까지는 서버 값을 그대로 씀)
        public static readonly int[] LevelStartKm = { 0, 3, 10, 25, 50, 100 };

        public static string Outfit(int stage) => Outfits[Math.Max(1, Math.Min(Outfits.Length, stage)) - 1];

        public static string Level(int level) => "Lv." + Math.Max(1, level);

        // H-01 "다음 레벨까지 5.6km", 마지막 레벨이면 Figma H-05 "러닝복 완성"(임시)
        public static string NextLevel(int? remainingM) =>
            remainingM.HasValue ? "다음 레벨까지 " + KmLeft(remainingM.Value) : "러닝복을 모두 모았어요";

        // 4.4km(누적 거리·남은 거리): 소수 한 자리, 버림(올려 보이면 아직 안 된 레벨이 된 것처럼 보임)
        public static string Km(int meters) =>
            (Math.Floor(Math.Max(0, meters) / 100.0) / 10.0).ToString("0.0", CultureInfo.InvariantCulture) + "km";

        // 남은 거리는 올림(50 m 남았는데 "0.0km"면 이미 된 것처럼 보임)
        public static string KmLeft(int meters) =>
            (Math.Ceiling(Math.Max(0, meters) / 100.0) / 10.0).ToString("0.0", CultureInfo.InvariantCulture) + "km";

        // H-04 줄 "Lv.2 · 기능성 세트 (3km)"
        public static string LevelRow(int level) => $"Lv.{level} · {Outfit(level)} ({LevelStartKm[Math.Max(1, Math.Min(LevelStartKm.Length, level)) - 1]}km)";

        // H-04 위 "누적 4.4km · 다음 레벨까지 5.6km"
        public static string LevelLead(Progress p) =>
            "누적 " + Km(p.XpM) + (p.NextLevelRemainingM.HasValue ? " · 다음 레벨까지 " + KmLeft(p.NextLevelRemainingM.Value) : "");

        // ---- H-01 마이(계획 0091 PR 5, 프로토 12/03 myMix) ----

        // 프로필 카드 아래 줄: 왼쪽 "누적 인증 9.6km", 오른쪽 "Lv.3까지 0.4km"(숫자 굵게) 또는 "최고 레벨"
        public static string XpTotal(Progress p) => "누적 인증 " + Km(p?.XpM ?? 0);

        public static string XpNext(Progress p) =>
            p?.NextLevelRemainingM is int left ? $"{Level(p.Level + 1)}까지 <b>{KmLeft(left)}</b>" : "최고 레벨";

        // 프로필 카드 막대: 이번 레벨 안에서 얼마나 왔는지(0–1). 경계는 서버 levelStartsM(없으면 앱 표), 마지막 레벨이면 가득
        public static float LevelProgress(Progress p)
        {
            if (p == null) return 0f;
            if (p.NextLevelAtM == null) return 1f;
            int lv = Math.Max(1, p.Level);
            int start = p.LevelStartsM != null && p.LevelStartsM.Count >= lv ? p.LevelStartsM[lv - 1]
                : LevelStartKm[Math.Min(LevelStartKm.Length, lv) - 1] * 1000;
            int end = p.NextLevelAtM.Value;
            return end <= start ? 1f : Math.Max(0f, Math.Min(1f, (p.XpM - start) / (float)(end - start)));
        }

        // "내 캐릭터" 러닝복 줄 "Lv.2 기능성 세트 착용 중"
        public static string Wearing(Progress p) => Level(p?.Level ?? 1) + " " + Outfit(p?.OutfitStage ?? 1) + " 착용 중";

        // 이번 주 목표 칸: 큰 숫자(목표를 넘겨도 목표까지, 프로토와 같음)·단위·아래 줄. 목표가 없으면 null
        public static string WeeklyDone(WeeklyGoal g) =>
            g?.TargetCount is int n ? Math.Min(Math.Max(0, g.DoneCount), n).ToString() : null;

        public static string WeeklyOf(WeeklyGoal g) => $"/{g?.TargetCount ?? 0}회";

        public static string WeeklyFoot(WeeklyGoal g) =>
            g?.NextTargetCount is int next ? $"다음 주부터 주 {next}회" : $"{Math.Max(1, g?.DaysLeft ?? 1)}일 남음";

        public const string WeeklyNone = "아직 없어요";
        public const string WeeklySet = "목표 정하기";
        public const string WeeklyFailed = "불러오지 못했어요"; // 못 받았고 지난 값도 없음(목표 없음과 다름). 눌러 H-07에서 다시

        // 인증 마크 칸: 다음 임팩트까지 막대(0–1)와 아래 줄. 서버 임팩트 목록이 비면(11/24 이후 정함) 막대 없이 마크가 쌓이는 방식만
        public static (float? bar, string foot) MarksProgress(Progress p)
        {
            int c = Math.Max(0, p?.VerifiedCount ?? 0);
            var list = p?.Impacts;
            if (list == null || list.Count == 0) return (null, MarksNoImpacts);
            int prev = 0;
            Impact next = null;
            foreach (var i in list) // 서버가 해금 횟수 순으로 줌
            {
                if (c >= i.UnlockAtCount) prev = Math.Max(prev, i.UnlockAtCount);
                else if (next == null || i.UnlockAtCount < next.UnlockAtCount) next = i;
            }
            if (next == null) return (1f, "임팩트를 모두 해금했어요");
            int span = next.UnlockAtCount - prev;
            return (span <= 0 ? 0f : Math.Max(0f, Math.Min(1f, (c - prev) / (float)span)), $"다음 임팩트까지 {next.UnlockAtCount - c}회");
        }

        public const string MarksNoImpacts = "인증한 러닝마다 쌓여요"; // 임시(프로토는 임팩트 목록이 있음, 상준 확인)

        public const string ImpactSub = "인증 횟수로 해금하는 달리기 효과"; // H-04와 같은 문구
        public const string AppSettingsTitle = "알림 · 공개 · 계정";
        public const string AppSettingsSub = "친구 알림, 러닝 기록 공개, 로그아웃";

        // 설정 줄 "마지막 보정 11.13 (금) · 21일 전"(폰 시간대 날짜로 셈, 오늘이면 "오늘")
        public static string LastCalibrationAgo(DateTime? atUtc, DateTime nowUtc, TimeZoneInfo tz = null)
        {
            if (!atUtc.HasValue) return LastCalibration(null);
            var zone = tz ?? TimeZoneInfo.Local;
            var day = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(atUtc.Value, DateTimeKind.Utc), zone).Date;
            var today = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc), zone).Date;
            int days = Math.Max(0, (int)(today - day).TotalDays);
            return "마지막 보정 " + DateWithDay(atUtc.Value, zone) + " · " + (days == 0 ? "오늘" : $"{days}일 전");
        }

        // H-04 Lv.6 완성(프로토 levels lv >= 6). "이후 레벨은 배지 프레임" 문장은 뺌: 서버 레벨이 6에서 끝나 배지 프레임이 없음
        public const string CompleteChip = "완성";
        public static string CompleteTitle => Outfit(LevelStartKm.Length) + " 완성!";
        public const string CompleteBody = "러닝복 6세트를 모두 입었어요.";
        public const string StartRun = "달리기 시작";

        // H-01·H-09 "마지막 보정 11.01", H-09 값 "11.01 (토)". 폰 시간대 날짜. 보정이 없으면 "아직 안 했어요"(임시)
        public static string LastCalibration(DateTime? atUtc, TimeZoneInfo tz = null) =>
            atUtc.HasValue ? "마지막 보정 " + Date(atUtc.Value, tz) : "아직 보정하지 않았어요";

        public static string Date(DateTime atUtc, TimeZoneInfo tz = null) =>
            TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(atUtc, DateTimeKind.Utc), tz ?? TimeZoneInfo.Local).ToString("MM.dd", CultureInfo.InvariantCulture);

        public static string DateWithDay(DateTime atUtc, TimeZoneInfo tz = null)
        {
            var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(atUtc, DateTimeKind.Utc), tz ?? TimeZoneInfo.Local);
            return local.ToString("MM.dd", CultureInfo.InvariantCulture) + " (" + "일월화수목금토"[(int)local.DayOfWeek] + ")";
        }

        // H-10 연결 "이어폰 (AirPods)": 지금 상태
        public static string Headphones(HeadphoneStatus s, string name) => s switch
        {
            HeadphoneStatus.Connected => (string.IsNullOrEmpty(name) ? "이어폰" : name) + " 연결됨",
            HeadphoneStatus.ConnectedNoMotion => (string.IsNullOrEmpty(name) ? "이어폰" : name) + " 연결됨 · 움직임 센서 없음", // 임시
            _ => "연결 안 됨", // 임시
        };

        // H-11 안내. Figma "키·몸무게를 바꾸면 … 재보정하면 속도 추정이 더 정확해져요"는 지금 사실이 아님(속도 추정은 보정값만 쓰고
        // 키·몸무게는 안 씀, 계획 0049 정할 것 2) → 위 설명은 가입 화면과 같은 문구, 재보정 안내는 H-09 Figma 문구에서(상준 확인)
        public const string RecalibrateTitle = "속도가 맞지 않게 느껴지나요?";              // 임시
        public const string RecalibrateBody = "기기나 이어폰을 바꿨거나, 속도가 맞지 않는다고 느껴질 때 다시 보정해요"; // H-09 Figma 그대로(H-09·H-11 같이 씀)
    }
}
