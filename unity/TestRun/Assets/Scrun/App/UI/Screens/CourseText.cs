using System;
using System.Globalization;

namespace Scrun.App
{
    // 코스 화면 문구(Figma C-01·C-02·I-11 기준, 상준 문구 확정 전까지 임시). 화면 코드와 떼어 테스트한다.
    public static class CourseText
    {
        // 서버 오류 코드(계획 0021, PR #30 feat/course-api)
        public const string CalibrationRequired = "CALIBRATION_REQUIRED";
        public const string CourseFull = "COURSE_FULL";
        public const string CourseNotFound = "COURSE_NOT_FOUND";

        // 실사 영상 코스(자리만, 아직 달릴 수 없음) → 목록에서 뺀다
        public const string VideoType = "VIDEO";

        // 기록 상세 "이 기록으로 고스트 달리기"로 왔을 때 C-01 안내(계획 0053, 임시 문구 상준 확인)
        public const string GhostLead = "고른 기록이 고스트로 함께 달려요. 코스를 골라 주세요";

        // 6671 → "6.7km", 1050 → "1.1km"(0.05는 올림. float로 나누면 1.0499…가 돼 내려가던 것)
        public static string Km(int meters) =>
            (Math.Round(meters / 100.0, MidpointRounding.AwayFromZero) / 10).ToString("0.0", CultureInfo.InvariantCulture) + "km";

        // 기본 그림의 첫 글자. 이모지·조합 문자도 한 글자로(Substring(0, 1)은 반쪽만 잘라 깨짐)
        public static string Initial(string name) =>
            string.IsNullOrEmpty(name) ? "" : StringInfo.GetNextTextElement(name);

        // 코스 카드: "한 바퀴 6.7km". 달리는 맵 윗줄의 "한 바퀴 3.0km · 우주 루프"는 12/06 민재 결정으로 뺌(계획 0104)
        public static string Lap(int meters) => "한 바퀴 " + Km(meters);

        // 상세 "코스 길이" 칸 숫자(단위 km는 옆 글자): "6.7"
        public static string KmNumber(int meters) => Km(meters).Replace("km", "");

        // 지금 달리는 친구 중 이 코스에 있는 사람 수
        public static int FriendsOn(System.Collections.Generic.IEnumerable<RunningFriend> running, string courseId)
        {
            int n = 0;
            if (running != null) foreach (var f in running) if (f != null && f.CourseId == courseId) n++;
            return n;
        }

        // 우주 시안 C-01·C-02(계획 0062): 카드 줄 "한 바퀴 6.7km · 3D 루프 · 5구간", 그림 위 "지금 12명", 구간 행성 이름(시안 그대로)
        public static string CardMeta(int meters) => $"{Lap(meters)} · 3D 루프 · {Zones.Length}구간";
        public static string LiveCount(int count) => $"지금 {System.Math.Max(0, count)}명";
        public static readonly string[] Zones = { "구름 위", "화성", "숲 호수", "얼음", "달 기지" };

        // 지금 달리는 사람 칩: "지금 3명 달리는 중"
        public static string RunningNow(int count) =>
            count <= 0 ? "지금 달리는 사람 없음" : $"지금 {count}명 달리는 중";

        // 상세의 "달리는 러너" 칸: "3명"
        public static string PeopleCount(int count) => $"{(count < 0 ? 0 : count)}명";

        public const string Empty = "지금 달릴 수 있는 코스가 없어요";

        // C-03 보정 필요 시트(프로토 calibSheet 제목, 나머지는 앱 보정 사실대로)
        public const string CalibTitle = "먼저 속도 보정이 필요해요";
        public const string CalibOnce = "헬스장마다 처음 한 번만 하면 돼요.";
        // "처음 보는 곳이에요" 시트(계획 0115): 아는 헬스장들과 200 m 넘게 떨어진 곳에서 입장
        public const string NewPlaceTitle = "처음 보는 곳이에요";
        public const string NewPlaceBody = "러닝머신이 바뀌면 속도가 틀릴 수 있어요.\n여기서 한 번 보정하면 다음부터는 이곳 값을 써요.";
        public const string NewPlaceCalibrate = "여기서 보정하기";
        public const string NewPlaceSame = "전에 보정한 곳이에요";
        public const string NewPlaceNote = "위치는 헬스장 구분에만 쓰고 이 폰에만 저장해요";
        // 계기판과 계속 어긋날 때 한 번(계획 0116). 조금씩 맞추는 건 묻지 않고(몰래), 크게 어긋날 때만 보정을 권함
        public const string RecalibrateTitle = "속도를 다시 맞춰 볼까요?";
        public const string RecalibrateBody = "최근 달리기에서 앱 거리와 러닝머신 계기판 거리가 계속 차이 났어요.\n다시 보정하면 더 정확해져요.";
        public const string RecalibrateGo = "다시 보정하기";
        public const string RecalibrateLater = "이대로 달리기";
        public const string CalibMount = "폰을 계기판 위에 가로로 올려 둔 채 진행해요";
        public const string Close = "닫기";

        // 이 코스를 지금 달리는 친구(이름 있는 사람만, 받은 순서)
        public static System.Collections.Generic.List<RunningFriend> FriendsOnCourse(System.Collections.Generic.IEnumerable<RunningFriend> running, string courseId)
        {
            var list = new System.Collections.Generic.List<RunningFriend>();
            if (running != null) foreach (var f in running) if (f != null && f.CourseId == courseId && !string.IsNullOrEmpty(f.Nickname)) list.Add(f);
            return list;
        }

        // 코스 카드 친구 줄(프로토 12/01 홈에서 옮김): "지민 · 하준 달리는 중", 셋 이상이면 "지민 · 하준 외 1명 달리는 중"
        public static string FriendsRunning(System.Collections.Generic.IReadOnlyList<RunningFriend> list)
        {
            if (list == null || list.Count == 0) return "";
            var names = list.Count == 1 ? list[0].Nickname : list[0].Nickname + " · " + list[1].Nickname;
            return (list.Count > 2 ? $"{names} 외 {list.Count - 2}명" : names) + " 달리는 중";
        }

        // I-07 네트워크 없음(BL-26 ③, 계획 0041): 혼자 달리는 맵이 없어 네트워크 없이는 입장 못 함. Figma 문구 그대로
        public const string NoNetworkTitle = "인터넷에 연결되어 있지 않아요";
        public const string NoNetworkBody = "공동 맵에 입장하려면 네트워크 연결이 필요해요.";
        public const string NoNetworkNav = "인터넷 없음";                 // 프로토 offline 제목(위 막대)
        public const string NoNetworkStill = "아직 연결되지 않았어요";     // 다시 시도했는데 아직 망이 없을 때(프로토는 토스트, 앱엔 토스트가 없어 그 아래 한 줄)
        public const string Retry = "다시 시도";

        // 앱에 맵이 없는 코스(서버에 새 코스가 생겼는데 앱이 옛 버전, 계획 0097)
        public const string NoMapTitle = "앱을 업데이트해 주세요";
        public const string NoMapBody = "이 코스는 새 버전의 앱에서 달릴 수 있어요.";

        // 입장·상세 실패 중 화면이 직접 안내하는 것(제목, 본문). 나머지(네트워크 등)는 null → 공통 안내(Feedback)
        public static (string title, string body)? Failure(string code)
        {
            switch (code)
            {
                case CalibrationRequired:
                    return ("속도 보정이 먼저 필요해요", "처음 한 번 러닝머신에서 속도를 맞춰야 맵에 들어갈 수 있어요.");
                case CourseFull: // I-11
                    return ("지금은 이 코스가 가득 찼어요", "잠시 후 다시 입장하거나 다른 코스를 선택해 주세요.");
                case CourseNotFound:
                    return ("코스를 찾을 수 없어요", "지금은 달릴 수 없는 코스예요. 다른 코스를 선택해 주세요.");
                default:
                    return null;
            }
        }
    }
}
