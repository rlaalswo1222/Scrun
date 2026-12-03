using System;
using System.Collections.Generic;

namespace Scrun.App
{
    // 계기판 인증 화면의 단계(계획 0038, Figma E-02–E-10·I-06). 화면 이름은 Figma 번호.
    // 폰이 읽고 바로 인증(ADR-0016, 계획 0089): 읽기·다시 찍기·값 확인은 모두 폰, 서버는 "맞아요" 뒤 사진·값을 받아 대조만
    public enum VerifyStep
    {
        Guide,        // E-02 촬영 안내
        ConfirmLeave, // E-16 E-02·05b·07·09에서 뒤로: 인증을 그만둘지 묻기(미인증으로 저장됨). 아래엔 LeaveFrom 화면
        Camera,       // E-03 카메라(민재 Swift, ADR-0011) 열림
        Confirm,      // E-04 촬영 확인(사진만)
        Reading,      // E-05 화면을 빌려 "계기판 숫자를 읽는 중"(폰이 읽음, 계획 0089)
        ReadConfirm,  // E-05b 폰이 읽은 값 확인(계획 0045): 사진 + 거리·시간, 맞아요 / 틀렸어요(다시 찍기)
        Sending,      // E-05 인증 중(맞아요 뒤 사진·값을 서버로)
        Verified,     // E-06 인증 완료
        Unreadable,   // E-07 숫자를 읽지 못함(다시 찍기)
        Mismatch,     // E-08 계기판과 센서가 다름(맞아요 뒤 서버 판정, 다시 찍기 없음)
        Unsupported,  // E-09 이 계기판은 읽을 수 없음
        TimeOver,     // E-10 촬영 시간·인증 마감이 지남
        NoCamera,     // I-06 카메라 권한 거부
        Saving,       // 미인증으로 저장하는 중
        Done,         // 끝(인증 완료든 미인증 저장이든) → 화면을 닫음
    }

    // 실패를 흐름이 아는 만큼만(화면이 ApiException을 이걸로 바꿈)
    // Camera: 카메라를 못 엶. Retake: 서버가 이 사진을 못 쓴다고 함(다른 기록에 쓴 사진·말이 안 되는 값) → 다시 찍기.
    // ReadFailed: 폰 읽기 자체가 고장(모델을 못 올림 등, 사진 탓 아님) → E-04에서 다시 누르기
    public enum VerifyError { None, Network, Closed, Busy, NotFound, Other, Camera, Retake, ReadFailed }

    // 폰 읽기 결과(PhoneReader). 흐름은 상태·값만 본다
    public enum PhoneReadStatus { Read, Unreadable, Unsupported }

    public sealed class PhoneRead
    {
        public PhoneReadStatus Status;
        public int? DistanceM, DurationS;
        public double Seconds;          // 읽기에 걸린 시간(사진 풀기 포함)
        public double MainMaxSeconds;   // 메인 스레드를 한 번에 가장 길게 막은 시간(화면 끊김)
        public int PhotosRead;          // 실제로 읽은 장 수(같은 값 두 장이면 멈춤)
    }

    // 흐름 판단만(순수 C#, EditMode 테스트). 카메라·폰 읽기·서버·시계는 밖에서 결과만 넣는다(RunReadyFlow와 같은 방식)
    public sealed class VerifyFlow
    {
        // 못 읽어 다시 찍기 횟수(첫 장 뒤). 서버 정책 VerificationPolicy.max_retakes와 같은 값 — 폰이 셈(ADR-0016 결정 4)
        public const int MaxRetakes = 3;
        // 계기판에 뜰 수 있는 값인지(서버 core/verification.plausible, 평균 30 km/h 초과·0이면 잘못 읽음)
        public const double MaxSpeedKmh = 30.0;

        public VerifyStep Step { get; private set; } = VerifyStep.Guide;
        public VerificationResult Result { get; private set; } // 마지막 서버 답(E-06·E-08 표, 저장 결과)
        public PhoneRead Read { get; private set; }            // E-05b에 보일 폰 값(맞아요를 보내는 동안도)
        public VerifyError Error { get; private set; }         // 마지막 실패(화면 안내용). 다음 동작에서 지움
        public DateTime? Deadline { get; private set; }        // 인증 마감(UTC, 서버가 종료 응답에 준 것). 모르면 null(서버가 판단)
        public string SavingReason { get; private set; }       // 미인증 저장 이유(SKIPPED·TIMEOUT·RETAKE_GIVEN_UP)

        // 이번 기록의 폰 시도(맞아요 전): 틀렸어요·못 읽음·읽을 수 없는 계기판. device·skip에 같이 보냄
        readonly List<DeviceAttempt> attempts = new List<DeviceAttempt>();
        public IReadOnlyList<DeviceAttempt> Attempts => attempts;

        // 서버로 보내는 시도 내역: 최근 MaxSentAttempts개(서버 MAX_ATTEMPTS와 같게, 틀렸어요는 횟수를 안 세 끝없이 늘 수 있음)
        public const int MaxSentAttempts = 20;
        public List<DeviceAttempt> RecentAttempts =>
            attempts.GetRange(Math.Max(0, attempts.Count - MaxSentAttempts), Math.Min(attempts.Count, MaxSentAttempts));

        int failures;   // 못 읽은 시도 수(틀렸어요는 안 셈, 계획 0045)

        // 남은 다시 찍기(E-07·09 "다시 촬영 (남은 n번)"). 첫 실패 뒤 MaxRetakes, 다 쓰면 0(서버 옛 흐름과 같은 수)
        public int RetakesLeft => Math.Max(0, MaxRetakes + 1 - failures);

        // 다시 찍기로 돌아갈 화면(카메라에서 취소하면 여기로)
        VerifyStep before = VerifyStep.Guide;

        // 다시 찍기를 다 써 저절로 미인증으로 저장 중·저장함: 저장 뒤에도 E-07·09를 "확인"으로 보여 줌
        bool exhausted;

        public bool HasPhoto { get; private set; }

        // 틀렸어요 → 화면이 바로 카메라(E-03)를 엶(계획 0045)
        public bool Rejected { get; private set; }

        public VerifyFlow(DateTime? deadlineUtc = null)
        {
            Deadline = deadlineUtc?.ToUniversalTime();
        }

        // 서버가 이미 정함(인증 완료·미인증으로 저장됨) — 더 보낼 것 없음
        public bool Saved => Result != null && (Result.Status == VerifyStatus.Verified || Result.Status == VerifyStatus.Unverified);

        // 결과 화면에서 다시 찍을 수 있는지(폰이 못 읽었고 횟수가 남음)
        public bool CanRetake => !Saved && !exhausted && (Shown == VerifyStep.Unreadable || Shown == VerifyStep.Unsupported) && RetakesLeft > 0;

        // 뒤로 → E-16을 여는 화면. E-07·09는 서버가 이미 정했으면(계기판 판정·다시 찍기를 다 써 저장) 이어 갈 인증이 없어 안 엶("확인"으로만)
        public bool CanLeave => Shown == VerifyStep.Guide || Shown == VerifyStep.ReadConfirm ||
                                (Shown == VerifyStep.Unreadable || Shown == VerifyStep.Unsupported) && !Saved && !exhausted;

        // E-02 "카메라 열기", E-04·07·09 "다시 촬영"
        public bool OpenCamera(DateTime nowUtc)
        {
            if (Step != VerifyStep.Guide && Step != VerifyStep.Confirm && !(IsRetakeScreen && CanRetake)) return false;
            if (PastDeadline(nowUtc)) return ToTimeOver();
            before = Step == VerifyStep.Confirm ? before : Step;
            Error = VerifyError.None;
            Rejected = false;
            Step = VerifyStep.Camera;
            return true;
        }

        public void CameraDone(CameraOutcome outcome)
        {
            if (Step != VerifyStep.Camera) return;
            switch (outcome)
            {
                case CameraOutcome.Taken:
                    HasPhoto = true;
                    Step = VerifyStep.Confirm;
                    break;
                case CameraOutcome.TimedOut: // E-03 남은 시간(0:45) 끝 → E-10
                    ToTimeOver();
                    break;
                case CameraOutcome.NoPermission:
                    Step = VerifyStep.NoCamera;
                    break;
                case CameraOutcome.Unavailable:
                    Error = VerifyError.Camera;
                    Step = before;
                    break;
                default: // 취소(X) → 열기 전 화면
                    Step = before;
                    break;
            }
        }

        // E-04 "이 사진으로 인증" → 폰이 읽음
        public bool StartRead()
        {
            if (Step != VerifyStep.Confirm || !HasPhoto) return false;
            Error = VerifyError.None;
            Read = null;
            Step = VerifyStep.Reading;
            return true;
        }

        // 폰 읽기 끝. 거리·시간을 읽었고 말이 되는 값이면 E-05b, 아니면 시도로 남기고 E-07·09(다 썼으면 저절로 미인증 저장)
        public void PhoneDone(PhoneRead r)
        {
            if (Step != VerifyStep.Reading || r == null) return;
            if (r.Status == PhoneReadStatus.Read && r.DistanceM.HasValue && r.DurationS.HasValue && Plausible(r.DistanceM.Value, r.DurationS.Value))
            {
                Read = r;
                Step = VerifyStep.ReadConfirm; // 사진은 맞아요·틀렸어요까지 들고 있음(E-05b에 보여 주고 맞아요면 보냄)
                return;
            }
            bool unsupported = r.Status == PhoneReadStatus.Unsupported;
            attempts.Add(new DeviceAttempt
            {
                DistanceM = r.DistanceM, DurationS = r.DurationS, // 말이 안 되는 값으로 읽힌 것도 남김(오독 기록)
                Answer = unsupported ? DeviceAttempt.Unsupported : DeviceAttempt.Unreadable,
            });
            HasPhoto = false;
            var screen = unsupported ? VerifyStep.Unsupported : VerifyStep.Unreadable;
            bool usedUp = failures >= MaxRetakes;
            failures++;
            if (!usedUp)
            {
                Step = screen;
                return;
            }
            // 다시 찍기를 다 씀 → 저절로 미인증 저장(서버 옛 흐름이 바로 UNVERIFIED였던 것과 같게). 저장 뒤엔 이 화면을 "확인"으로
            exhausted = true;
            savingFrom = screen;
            SavingReason = "RETAKE_GIVEN_UP";
            Step = VerifyStep.Saving;
        }

        // 폰 읽기가 고장(사진 탓이 아님) → E-04에 그대로, 다시 누를 수 있게
        public void PhoneFailed()
        {
            if (Step != VerifyStep.Reading) return;
            Error = VerifyError.ReadFailed;
            Step = VerifyStep.Confirm;
        }

        // E-05b "맞아요, 인증하기"(true) → 보내기, "틀렸어요, 다시 찍기"(false) → 시도로 남기고 바로 카메라(횟수 안 씀).
        // 값은 고칠 수 없음(BL-17 ④)
        public bool AnswerRead(bool correct)
        {
            if (Step != VerifyStep.ReadConfirm || Read == null) return false;
            Error = VerifyError.None;
            if (correct)
            {
                Step = VerifyStep.Sending;
                return true;
            }
            attempts.Add(new DeviceAttempt { DistanceM = Read.DistanceM, DurationS = Read.DurationS, Answer = DeviceAttempt.Wrong });
            Read = null;
            HasPhoto = false;
            before = VerifyStep.Guide; // 다시 찍다 취소하면 안내로
            Step = VerifyStep.Guide;
            Rejected = true;
            return true;
        }

        // 맞아요 뒤 보낼 read 칸(서버 DeviceRead)
        public DeviceReadBody DeviceBody(string appVersion, string modelVersion) => Read == null ? null : new DeviceReadBody
        {
            DistanceM = Read.DistanceM.Value,
            DurationS = Read.DurationS.Value,
            Attempts = RecentAttempts,
            AppVersion = appVersion,
            ModelVersion = modelVersion,
        };

        // 서버 답(맞아요 보내기·미인증 저장)
        public void Answer(VerificationResult r)
        {
            if (Step != VerifyStep.Sending && Step != VerifyStep.Saving) return;
            bool saving = Step == VerifyStep.Saving;
            Result = r;
            if (saving)
            {
                // 다 써서 저절로 저장했으면 그 결과 화면(E-07·09, "확인"), 그 밖엔 화면을 닫음
                Step = exhausted ? savingFrom : VerifyStep.Done;
                return;
            }
            if (r.Status == VerifyStatus.Retake) // 다른 기록에 쓴 사진 → 다시 찍기(폰 시도가 아니라 횟수 안 셈)
            {
                ToRetake(VerifyError.Retake);
                return;
            }
            HasPhoto = false; // 보낸 사진은 버림(화면이 Discard)
            Read = null;
            Step = StepFor(r);
        }

        public void Failed(VerifyError e)
        {
            if (Step != VerifyStep.Sending && Step != VerifyStep.Saving) return;
            Error = e;
            if (e == VerifyError.Closed) // 마감이 지남(VERIFICATION_CLOSED)
            {
                HasPhoto = false;
                Read = null;
                Step = VerifyStep.TimeOver;
                return;
            }
            if (Step == VerifyStep.Sending)
            {
                if (e == VerifyError.Retake) ToRetake(e); // 서버가 이 사진·값을 받지 않음 → 같은 걸 다시 보내도 같음
                else Step = VerifyStep.ReadConfirm;      // 네트워크·붐빔 등 → E-05b에 그대로, 같은 사진·값을 다시 보냄
                return;
            }
            Step = savingFrom; // 저장하다 실패 → 저장을 누른(또는 저절로 저장한) 화면으로
        }

        VerifyStep savingFrom = VerifyStep.Guide;

        // 미인증으로 저장: E-07·09(그만둠), E-10(시간 초과), I-06·나가기 확인(촬영 없이).
        // 폰 시도가 있는데 I-06(다시 찍으려다 권한 거부)에서 저장하면 그만둔 것(RETAKE_GIVEN_UP, 시도 내역을 남김)
        public bool SaveUnverified()
        {
            string reason;
            // 폰 시도가 있으면(틀렸어요·못 읽음 뒤 안내 화면에서 나가기 포함) 그만둔 것(RETAKE_GIVEN_UP, 시도 내역을 남김, 리뷰)
            if (IsRetakeScreen || (Step == VerifyStep.NoCamera || Step == VerifyStep.ConfirmLeave) && attempts.Count > 0)
                reason = "RETAKE_GIVEN_UP";
            else if (Step == VerifyStep.TimeOver) reason = "TIMEOUT";
            else if (Step == VerifyStep.NoCamera || Step == VerifyStep.ConfirmLeave) reason = "SKIPPED";
            else return false;
            if (Saved)
            {
                Step = VerifyStep.Done; // 서버가 이미 정함(다시 찍기를 다 써 저장함·맞아요로 정함) → 보낼 것 없음
                return false;
            }
            savingFrom = Step;
            SavingReason = reason;
            Error = VerifyError.None;
            Step = VerifyStep.Saving;
            return true;
        }

        // E-06 "다음", 서버가 이미 정한 결과 화면(E-08, 다 써 저장한 E-07·09)의 "확인"
        public void Finish()
        {
            if (Saved) Step = VerifyStep.Done;
        }

        // E-16을 연 화면(시트 아래에 그대로 보임, "계속 인증하기"로 돌아감)
        public VerifyStep LeaveFrom { get; private set; } = VerifyStep.Guide;

        // 화면에 보이는 단계(E-16 시트를 열었으면 그 아래 화면)
        public VerifyStep Shown => Step == VerifyStep.ConfirmLeave ? LeaveFrom : Step;

        // 뒤로(Esc·화면 뒤로 버튼). 처리했으면 true.
        // E-02 안내·E-05b 읽은 값·E-07 다시 찍기·E-09 못 읽는 계기판에서는 E-16 "인증을 그만둘까요?"(상준 프로토 12/03 exitSheet)
        public bool Back()
        {
            switch (Step)
            {
                case VerifyStep.Guide:
                case VerifyStep.ReadConfirm:
                case VerifyStep.Unreadable:
                case VerifyStep.Unsupported:
                    if (!CanLeave) return true; // 이미 저장된 결과 화면: 뒤로로 빠지지 않음
                    LeaveFrom = Step;
                    Step = VerifyStep.ConfirmLeave;
                    return true;
                case VerifyStep.ConfirmLeave: Step = LeaveFrom; return true;
                case VerifyStep.Confirm: // 이 사진은 버리고 안내(또는 다시 찍기 화면)로
                    HasPhoto = false;
                    Error = VerifyError.None;
                    Step = before;
                    return true;
                case VerifyStep.NoCamera: Step = before; return true;
                default: return true; // 읽는 중·보내는 중·E-06·08·10 결과 화면에선 뒤로로 빠지지 않음(버튼으로만, 프로토 noBack)
            }
        }

        // 시계(화면이 매초). 찍기 전·값 확인·다시 찍기 화면에서 마감이 지나면 E-10(그 위에 E-16을 열어 둬도). 읽는 중·보내는 중은 끝까지 기다림
        // (보내기는 서버가 도착 시각으로 판단, 읽기는 몇 초라 끝난 뒤 E-05b에서 봄)
        public void Tick(DateTime nowUtc)
        {
            var s = Shown;
            if ((IsRetake(s) && CanRetake || s == VerifyStep.Confirm || s == VerifyStep.Guide || s == VerifyStep.ReadConfirm) && PastDeadline(nowUtc))
                ToTimeOver();
        }

        // 남은 시간(초, 마감을 모르면 null)
        public int? SecondsLeft(DateTime nowUtc) =>
            Deadline.HasValue ? Math.Max(0, (int)Math.Ceiling((Deadline.Value - nowUtc).TotalSeconds)) : (int?)null;

        public static bool Plausible(int distanceM, int durationS) =>
            distanceM > 0 && durationS > 0 && distanceM <= MaxSpeedKmh / 3.6 * durationS;

        bool IsRetakeScreen => IsRetake(Step);

        static bool IsRetake(VerifyStep s) => s == VerifyStep.Unreadable || s == VerifyStep.Mismatch || s == VerifyStep.Unsupported;

        bool PastDeadline(DateTime nowUtc) => Deadline.HasValue && nowUtc >= Deadline.Value;

        bool ToTimeOver()
        {
            HasPhoto = false;
            Read = null;
            Step = VerifyStep.TimeOver;
            return false;
        }

        void ToRetake(VerifyError e)
        {
            Error = e;
            HasPhoto = false;
            Read = null;
            before = VerifyStep.Guide;
            Step = VerifyStep.Guide;
        }

        static VerifyStep StepFor(VerificationResult r)
        {
            if (r.Status == VerifyStatus.Verified) return VerifyStep.Verified;
            switch (r.Reason)
            {
                case VerifyReason.Mismatch: return VerifyStep.Mismatch;
                case VerifyReason.Unsupported: return VerifyStep.Unsupported;
                case VerifyReason.Timeout when r.Status == VerifyStatus.Unverified: return VerifyStep.TimeOver;
            }
            return VerifyStep.Done; // 그 밖의 미인증(이미 정해진 기록의 재시도 등) → 닫음
        }
    }

    // 서버 값 이름(문자열을 곳곳에 쓰지 않게)
    public static class VerifyStatus
    {
        public const string Verified = "VERIFIED", Unverified = "UNVERIFIED", Retake = "RETAKE_REQUIRED",
                            Pending = "PENDING"; // 기록 상태: 인증 대기(종료 뒤 마감 전)
    }

    public static class VerifyReason
    {
        public const string Mismatch = "MISMATCH", Unsupported = "UNSUPPORTED_CONSOLE", Timeout = "TIMEOUT";
    }
}
