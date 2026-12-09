using System;
using System.Collections.Generic;

namespace Scrun.App
{
    // 서버 요청·응답 모양(필드 이름은 JSON에서 camelCase로 바뀜). 기준은 backend/app/schemas, docs/api/openapi.json.
    // 서버 모양을 바꾸면 여기도 같이 바꾼다.

    public sealed class LoginResult
    {
        public bool IsNewUser { get; set; }      // true면 가입 화면으로(그때는 SignupToken만 있음)
        public string AccessToken { get; set; }
        public string RefreshToken { get; set; }
        public int? ExpiresInS { get; set; }
        public string SignupToken { get; set; }
    }

    public sealed class TokenPair
    {
        public string AccessToken { get; set; }
        public string RefreshToken { get; set; }
        public int ExpiresInS { get; set; }
    }

    public sealed class Agreement
    {
        public string AgreementId { get; set; }
        public string Title { get; set; }
        public bool Required { get; set; }
        public string Version { get; set; }
        public string Url { get; set; } // 약관 본문 주소
    }

    public sealed class SignupRequest
    {
        public List<string> AgreedIds { get; set; } = new List<string>();
        public string Nickname { get; set; }
        public int HeightCm { get; set; }  // 100–230
        public int WeightKg { get; set; }  // 20–250
        public string Timezone { get; set; } = "Asia/Seoul";
        public string DeviceId { get; set; } // 비우면 ApiClient가 이 기기 값으로 채움
    }

    // GET·PUT /v1/users/me/calibration (계획 0023). points는 보여 주기용 요약, model은 보정점 원본(서버는 해석 안 함)
    public sealed class CalibrationSummaryPoint
    {
        public float SpeedKmh { get; set; }
        public string Gait { get; set; }  // WALK / RUN
        public int DurationS { get; set; } // 잰 시간(버린 앞 시간 제외)
    }

    public sealed class CalibrationUpload
    {
        public List<CalibrationSummaryPoint> Points { get; set; } = new List<CalibrationSummaryPoint>();
        public Newtonsoft.Json.Linq.JToken Model { get; set; }
        public string Device { get; set; } // 폰 기종(예: iPhone15,4). 바뀌면 재보정 안내(ADR-0005 3번)
        public string PlaceId { get; set; } // 폰이 만든 헬스장 ID(계획 0115, 좌표는 안 보냄). null = 장소 모름
    }

    public sealed class CalibrationRecord
    {
        public List<CalibrationSummaryPoint> Points { get; set; }
        public Newtonsoft.Json.Linq.JToken Model { get; set; }
        public string Device { get; set; }
        public string PlaceId { get; set; } // 계획 0115. 장소 없이 올린 보정은 null
        public DateTime? CreatedAt { get; set; }
    }

    // GET /v1/users/me. 화면에 쓰는 것만(키·몸무게 등은 필요할 때 더함)
    public sealed class Me
    {
        public string UserId { get; set; }
        public string Nickname { get; set; }
        public string FriendCode { get; set; } // 친구 코드 8글자(G-05, 계획 0044)
        public int HeightCm { get; set; }     // 마이 프로필 편집(H-11, 계획 0049)
        public int WeightKg { get; set; }
    }

    // PATCH /v1/users/me: 보낸 칸만 바뀜(null 칸은 안 보냄, ApiClient가 null을 빼고 보냄)
    public sealed class MeUpdate
    {
        public string Nickname { get; set; }
        public int? HeightCm { get; set; }
        public int? WeightKg { get; set; }
    }

    // GET·PATCH /v1/users/me/settings(H-10, 계획 0049)
    public sealed class UserSettings
    {
        public bool FeedShareDefault { get; set; } // 새 기록을 친구 피드에 공유할지 기본값
    }

    // GET /v1/users/me/progress(H-01·H-04, 계획 0048·0049). 레벨·러닝복은 서버가 경험치(인증 완료 누적 거리)로 계산
    public sealed class Progress
    {
        public int Level { get; set; }
        public int XpM { get; set; }
        public int? NextLevelAtM { get; set; }        // 마지막 레벨이면 null
        public int? NextLevelRemainingM { get; set; }
        public int OutfitStage { get; set; }
        public int VerifiedCount { get; set; }
        public List<Impact> Impacts { get; set; } = new List<Impact>();
        public List<int> LevelStartsM { get; set; } = new List<int>(); // 레벨별 시작 경험치(m, 서버 설정). 결과 화면 경험치 바
        public RunTotals Totals { get; set; }                          // 기록 탭 누적 카드(계획 0091 PR 4). 옛 서버면 null
    }

    // 끝낸 러닝 전부(인증 완료·미인증·대기, GET /runs 목록과 같은 기록·같은 공식 값)의 합
    public sealed class RunTotals
    {
        public int Runs { get; set; }
        public int DistanceM { get; set; }
        public int DurationS { get; set; }
        public DateTime? FirstStartedAt { get; set; } // 기록이 없으면 null
        public DateTime? LastStartedAt { get; set; }
    }

    // 임팩트(인증 횟수로 자동 해금, BL-33·35)
    public sealed class Impact
    {
        public string ImpactId { get; set; }
        public string Name { get; set; }
        public int UnlockAtCount { get; set; }
        public bool Unlocked { get; set; }
    }

    // GET /v1/runs/{runId}/rewards(계획 0048·0051, E-11): 이번 운동이 레벨·주간 목표에 반영된 결과. 미인증이면 변화 없음
    public sealed class RunRewards
    {
        public int XpBeforeM { get; set; }
        public int XpAfterM { get; set; }
        public int LevelBefore { get; set; }
        public int LevelAfter { get; set; }
        public bool LeveledUp { get; set; }
        public int OutfitStageAfter { get; set; }
        public int? NextLevelRemainingM { get; set; }
        public List<Impact> ImpactsUnlocked { get; set; } = new List<Impact>();
        public WeeklyGoalReflect WeeklyGoal { get; set; }
    }

    public sealed class WeeklyGoalReflect
    {
        public bool Counted { get; set; }      // 이번 운동이 1회로 인정됐는지(인증 완료 + 3분 이상)
        public int DoneCount { get; set; }
        public int? TargetCount { get; set; }  // 주간 목표가 없으면 null
    }

    public sealed class NicknameCheck
    {
        public string Nickname { get; set; } // 서버가 정규화한 닉네임(가입 때 이대로 저장됨) → 화면에 이 값을 보여 줌
        public bool Available { get; set; }
        public string Reason { get; set; }   // INVALID(형식) / NOT_ALLOWED(금칙어) / DUPLICATED(중복) / null
    }

    // 코스(GET /v1/courses·/{courseId}, 계획 0021·PR #30). 코스 하나 = 맵 하나
    public class Course
    {
        public string CourseId { get; set; }     // crs_space_loop(지금 열린 코스는 이것 하나, 계획 0097). 코스 → 맵 씬은 MapLaunch.SceneOf
        public string Name { get; set; }
        public string Type { get; set; }         // LOOP_3D(실사 영상 VIDEO는 자리만)
        public int LengthM { get; set; }         // 한 바퀴 m
        public int RunnersNow { get; set; }      // 그 맵에 지금 있는 사람 수
        public string ThumbnailUrl { get; set; } // 없으면 null → 기본 그림
    }

    public sealed class CourseDetail : Course
    {
        public string Description { get; set; }
        public string Mood { get; set; }
        public int MaxRunnersPerMap { get; set; }
    }

    // 맵 입장(POST /v1/courses/{courseId}/entries) 응답
    public sealed class MapEntry
    {
        public string MapInstanceId { get; set; }  // 실시간 서버 방 ID로 씀(지금은 map_<courseId>)
        public string CourseId { get; set; }
        public float EntryPositionM { get; set; }  // 코스 시작점부터 m
        public RealtimeAccess Realtime { get; set; } // 실시간 서버(BL-25) 전에는 null
        public NearFriend NearFriend { get; set; }   // 같이 달리기로 들어왔을 때만(계획 0047), 일반 입장은 null
        public float DistanceTrim { get; set; } = 1f; // 거리 배율(계획 0116): 이 맵에 있는 동안 센서 속도에 곱함. 옛 서버는 없음 → 1
        public bool RecalibrateSuggested { get; set; } // 계기판과 계속 같은 방향으로 어긋남 → "다시 보정할까요?" 한 번(서버가 한 번만 줌)
    }

    // 같이 달리기 입장 응답의 친구. 3·2·1이 끝날 때 친구의 그때 위치 BehindM 뒤로 다시 맞춤
    public sealed class NearFriend
    {
        public string UserId { get; set; }
        public float BehindM { get; set; }
    }

    public sealed class RealtimeAccess
    {
        public string Url { get; set; }
        public string Token { get; set; }
    }

    // 주간 목표 진행(GET /v1/users/me/weekly-goal). 1회 = 인증 완료 + 3분 이상(서버 집계)
    // PUT /v1/users/me/weekly-goal 본문. 1–7회(서버 WeeklyGoalUpdate)
    public sealed class WeeklyGoalUpdate
    {
        public int TargetCount { get; set; }
    }

    // GET·PUT /v1/users/me/weekly-goal(계획 0054). 주기 = 설정한 날부터 7일(사용자 시간대), 1회 = 인증 완료 + 3분 이상
    public sealed class WeeklyGoal
    {
        public int? TargetCount { get; set; }     // 목표를 안 정했으면 null. 이번 주기 목표
        public DateTime? CycleStart { get; set; } // 이번 주기 첫날(날짜만)
        public DateTime? CycleEnd { get; set; }   // 마지막 날(포함)
        public int DoneCount { get; set; }
        public int? DaysLeft { get; set; }        // 오늘 포함
        public int? NextTargetCount { get; set; } // 변경 예약값(다음 주기부터)
        public bool RanToday { get; set; }        // 오늘(사용자 시간대) 끝난 러닝 중 1회로 인정된 것이 있는지(홈 "오늘 달렸어요", 계획 0097)
        public List<WeeklyGoalCycle> History { get; set; } = new List<WeeklyGoalCycle>(); // 이번 주기 앞 최대 7개, 옛 것부터
    }

    public sealed class WeeklyGoalCycle
    {
        public DateTime CycleStart { get; set; }
        public int TargetCount { get; set; }
        public int DoneCount { get; set; }
    }

    // 러닝 목표(POST /v1/runs의 goal). RunGoal.ToRequest()로 만든다
    public sealed class RunGoalBody
    {
        public string Type { get; set; }  // DISTANCE / TIME / NONE
        public int? Value { get; set; }   // DISTANCE면 m, TIME이면 초
    }

    // POST /v1/runs 요청(계획 0035). 고스트는 S7 BL-24
    public sealed class RunStartBody
    {
        public string ClientRunId { get; set; }   // 앱이 만든 ID(다시 보내도 기록 하나)
        public string MapInstanceId { get; set; } // 입장 응답의 mapInstanceId
        public RunGoalBody Goal { get; set; }
        public string GhostRunId { get; set; }
        public DateTime StartedAt { get; set; }   // UTC, 카운트다운이 끝난 시각
    }

    public sealed class RunStarted
    {
        public string RunId { get; set; }
        public string ClientRunId { get; set; }
        public DateTime StartedAt { get; set; }
    }

    // PUT /v1/runs/{runId}/samples(계획 0037): 달린 시간 기준 offsetS(일시정지 구간은 빠짐)부터 1초 간격 속도
    public sealed class RunSamplesBody
    {
        public double OffsetS { get; set; }
        public double IntervalS { get; set; }
        public float[] SpeedsKmh { get; set; }
    }

    public sealed class RunStatsBody
    {
        public int DistanceM { get; set; }
        public int DurationS { get; set; } // 일시정지를 뺀 달린 시간
    }

    // GET /v1/runs/active(I-04, 계획 0052). Run의 거리·시간은 서버에 올라온 시계열로 셈(마지막 1분 안쪽은 없음)
    public sealed class ActiveRun
    {
        public RunSummary Run { get; set; }
        public DateTime? RecoverableUntil { get; set; } // 마지막 갱신 + 24시간
        public DateTime? LastActiveAt { get; set; }     // 마지막 갱신(시작·시계열 올리기). 폰 기록이 없을 때 종료 시각
    }

    // POST /v1/runs/{runId}/finish
    public sealed class RunFinishBody
    {
        public DateTime EndedAt { get; set; } // UTC
        public RunStatsBody Sensor { get; set; }
        // 이 요청을 보낸 시각(앱 시계, 보낼 때마다 새로). 서버는 SentAt − EndedAt이 10분을 넘으면 인증 없이 바로 미인증(계획 0052)
        public DateTime? SentAt { get; set; }
    }

    // GET /v1/runs(최신순 20개씩, 계획 0043). 고스트 고르기(D-03, 계획 0050)에도 씀
    public sealed class RunListPage
    {
        public List<RunSummary> Items { get; set; } = new List<RunSummary>();
        public string NextCursor { get; set; }
    }

    // GET /v1/runs/{runId}/ghost(계획 0043·0050): 공식 거리·시간 + 1초 칸 속도
    public sealed class GhostTrackBody
    {
        public string RunId { get; set; }
        public int DistanceM { get; set; }
        public int DurationS { get; set; }
        public SpeedSeriesBody SpeedSeries { get; set; }
    }

    public sealed class SpeedSeriesBody
    {
        public double IntervalS { get; set; }
        public List<float> SpeedsKmh { get; set; } = new List<float>();
    }

    // 기록 요약(종료 응답 등). verification: PENDING(인증 대기)·VERIFIED·UNVERIFIED
    public class RunSummary
    {
        public string RunId { get; set; }
        public DateTime StartedAt { get; set; }
        public string CourseId { get; set; }
        public string CourseName { get; set; }
        public int DistanceM { get; set; }
        public int DurationS { get; set; }
        public int? AvgPaceSPerKm { get; set; }
        public string Verification { get; set; }
        public bool Shared { get; set; }
        public DateTime? VerificationDeadline { get; set; } // 인증 대기일 때 계기판 인증 마감(UTC). 폰이 읽는 동안 남은 시간·E-10(계획 0089)
    }

    // GET /v1/runs/{runId}(계획 0043·0051, E-12·F-03): 요약 + 목표·공식 값 출처·센서·계기판 값·그래프·함께 달린 러너
    public sealed class RunDetail : RunSummary
    {
        public RunGoalBody Goal { get; set; }
        public string OfficialSource { get; set; } // CONSOLE(계기판) / SENSOR
        public RunStatsBody Sensor { get; set; }
        public RunStatsBody Console { get; set; }  // 계기판에서 읽은 값(읽었을 때만)
        public SpeedSeriesBody SpeedSeries { get; set; }
        public List<Companion> Companions { get; set; } = new List<Companion>();
        public string GhostRunId { get; set; }
    }

    // 함께 달린 러너. kind: RUNNER·FRIEND·BOT
    public sealed class Companion
    {
        public string Nickname { get; set; }
        public string Kind { get; set; }
    }

    // ---- 계기판 인증(계획 0038, BL-16–18) ----

    // POST /v1/runs/{runId}/verification/device·skip 응답. status: VERIFIED(인증 완료, 저장)·UNVERIFIED(미인증, 저장)·
    // RETAKE_REQUIRED(아직 저장 안 됨, 다시 찍기: 다른 기록에 쓴 사진). reason: UNVERIFIED면 미인증 사유(MISMATCH E-08·
    // UNSUPPORTED_CONSOLE E-09·SKIPPED·TIMEOUT·RETAKE_GIVEN_UP)
    public sealed class VerificationResult
    {
        public string Status { get; set; }
        public string Reason { get; set; }
        public RunStatsBody Console { get; set; } // 계기판에서 읽은 값(없을 수 있음)
        public RunStatsBody Sensor { get; set; }
        public List<ComparisonRow> Comparison { get; set; } = new List<ComparisonRow>();
        public DateTime? RetakeDeadline { get; set; } // 다시 찍기일 때 마감(UTC)
        public int? RetakesLeft { get; set; }
    }

    // POST …/verification/device의 read 칸(서버 DeviceRead, ADR-0016): 폰이 읽고 사용자가 "맞아요"를 누른 값
    public sealed class DeviceReadBody
    {
        public int DistanceM { get; set; }
        public int DurationS { get; set; }
        public List<DeviceAttempt> Attempts { get; set; } = new List<DeviceAttempt>(); // 이 요청 전 시도들, 오래된 것부터
        public string AppVersion { get; set; }
        public string ModelVersion { get; set; }
    }

    // 맞아요 전 폰 시도 한 번(서버 DeviceAttempt): 폰이 읽은 값(못 읽었으면 null)과 끝(Answer)
    public sealed class DeviceAttempt
    {
        public const string Wrong = "WRONG", Unreadable = "UNREADABLE", Unsupported = "UNSUPPORTED";
        public int? DistanceM { get; set; }
        public int? DurationS { get; set; }
        public string Answer { get; set; }
    }

    // ---- 친구(계획 0044, BL-27·28) ----

    // 친구 한 명(GET /v1/friends 목록, POST /v1/friends 응답)
    public class Friend
    {
        public string UserId { get; set; }
        public string Nickname { get; set; }
        public int? Level { get; set; }            // 레벨 계산(BL-32) 전까지 null
        public int VerifiedCount { get; set; }     // 인증 마크 수
        public bool RunningNow { get; set; }
        public int? RunningDistanceM { get; set; } // 달리는 중이면 이번 러닝 거리
        public DateTime? LastRunAt { get; set; }   // 마지막 공유 러닝 종료 시각(UTC)
    }

    // 친구의 끝난 러닝 한 줄(피드·프로필). verification: PENDING(마크 없음)·VERIFIED·UNVERIFIED("미인증")
    public class FriendRun
    {
        public string RunId { get; set; }
        public DateTime StartedAt { get; set; }
        public DateTime EndedAt { get; set; }
        public string CourseId { get; set; }
        public string CourseName { get; set; }
        public int DistanceM { get; set; }
        public int DurationS { get; set; }
        public int? AvgPaceSPerKm { get; set; }
        public string Verification { get; set; }
    }

    public sealed class FeedItem : FriendRun
    {
        public string FeedId { get; set; }
        public string UserId { get; set; }
        public string Nickname { get; set; }
    }

    public sealed class FeedPage
    {
        public List<FeedItem> Items { get; set; } = new List<FeedItem>();
        public string NextCursor { get; set; } // 없으면 null
    }

    public sealed class FriendProfile : Friend
    {
        public int OutfitStage { get; set; }
        public List<FriendRun> RecentRuns { get; set; } = new List<FriendRun>();
    }

    // 지금 달리는 친구(GET /v1/friends/running)
    // GET /v1/home(B-01–B-04, 계획 0057). 각 칸은 따로 있는 API와 같은 값. RecentRuns가 비었으면 첫 이용(B-04)
    public sealed class HomeData
    {
        public string Nickname { get; set; }
        public WeeklyGoal WeeklyGoal { get; set; }
        public Progress Progress { get; set; }
        public List<RunningFriend> RunningFriends { get; set; } = new List<RunningFriend>();
        public List<RunSummary> RecentRuns { get; set; } = new List<RunSummary>();
        public List<Course> Courses { get; set; } = new List<Course>(); // 지금 달리는 사람 많은 순
    }

    public sealed class RunningFriend
    {
        public string UserId { get; set; }
        public string Nickname { get; set; }
        public string CourseId { get; set; }
        public string CourseName { get; set; }
        public int DistanceM { get; set; }       // 이번 러닝 거리
        public int? PaceSPerKm { get; set; }     // 지금 페이스(1 km/h 아래면 null)
    }

    // 대조 표 한 줄: item = distance·duration, diffRatio = (계기판 − 센서) / 계기판
    public sealed class ComparisonRow
    {
        public string Item { get; set; }
        public double? Console { get; set; }
        public double Sensor { get; set; }
        public double? DiffRatio { get; set; }
        public bool Ok { get; set; }
    }
}
