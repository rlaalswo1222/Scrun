using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Scrun.App.Tests
{
    // 계기판 인증 흐름(계획 0038, Figma E-02–E-10·I-06). 폰이 읽고 바로 인증(ADR-0016, 계획 0089).
    // 카메라·폰 읽기·서버·시계는 결과만 넣는다
    public class VerifyFlowTests
    {
        static readonly DateTime T0 = new DateTime(2026, 11, 17, 1, 0, 0, DateTimeKind.Utc);
        static readonly DateTime Deadline = T0.AddMinutes(10);

        static VerificationResult R(string status, string reason = null) => new VerificationResult
        {
            Status = status, Reason = reason,
            Console = status == VerifyStatus.Verified || reason == VerifyReason.Mismatch ? new RunStatsBody { DistanceM = 3120, DurationS = 1720 } : null,
            Sensor = new RunStatsBody { DistanceM = 3000, DurationS = 1000 },
            Comparison = new List<ComparisonRow>(),
        };

        static PhoneRead Read(int d = 3120, int t = 1720) => new PhoneRead { Status = PhoneReadStatus.Read, DistanceM = d, DurationS = t };
        static readonly PhoneRead Unreadable = new PhoneRead { Status = PhoneReadStatus.Unreadable };
        static readonly PhoneRead Unsupported = new PhoneRead { Status = PhoneReadStatus.Unsupported };

        static VerifyFlow AtConfirm(VerifyFlow f = null)
        {
            f ??= new VerifyFlow(Deadline);
            Assert.IsTrue(f.OpenCamera(T0));
            f.CameraDone(CameraOutcome.Taken);
            Assert.AreEqual(VerifyStep.Confirm, f.Step);
            return f;
        }

        static VerifyFlow PhoneSaid(PhoneRead r, VerifyFlow f = null)
        {
            f = AtConfirm(f);
            Assert.IsTrue(f.StartRead());
            Assert.AreEqual(VerifyStep.Reading, f.Step);
            f.PhoneDone(r);
            return f;
        }

        static VerifyFlow AtRead()
        {
            var f = PhoneSaid(Read());
            Assert.AreEqual(VerifyStep.ReadConfirm, f.Step);
            Assert.IsTrue(f.HasPhoto); // 맞아요·틀렸어요까지 사진을 들고 있음(맞아요면 그 바이트를 보냄)
            return f;
        }

        // ---- 폰 읽기 → E-05b → 맞아요 → 서버 ----
        [Test]
        public void Read_confirmed_sends_phone_value_then_verified()
        {
            var f = AtRead();
            Assert.AreEqual((3120, 1720), (f.Read.DistanceM.Value, f.Read.DurationS.Value));
            Assert.IsTrue(f.AnswerRead(true));
            Assert.AreEqual(VerifyStep.Sending, f.Step);
            var body = f.DeviceBody("0.9.0", "m1");
            Assert.AreEqual((3120, 1720, "0.9.0", "m1", 0), (body.DistanceM, body.DurationS, body.AppVersion, body.ModelVersion, body.Attempts.Count));
            f.Answer(R(VerifyStatus.Verified));
            Assert.AreEqual(VerifyStep.Verified, f.Step);
            Assert.IsFalse(f.HasPhoto);
            f.Finish();
            Assert.AreEqual(VerifyStep.Done, f.Step);
        }

        [Test]
        public void Confirmed_mismatch_is_final_E08_without_retake()
        {
            var f = AtRead();
            f.AnswerRead(true);
            f.Answer(R(VerifyStatus.Unverified, VerifyReason.Mismatch));
            Assert.AreEqual(VerifyStep.Mismatch, f.Step);
            Assert.IsTrue(f.Saved);
            Assert.IsFalse(f.CanRetake);
            Assert.IsFalse(f.OpenCamera(T0));
            Assert.IsFalse(f.SaveUnverified()); // "확인" → 이미 정해져 보낼 것 없음
            Assert.AreEqual(VerifyStep.Done, f.Step);
        }

        [Test]
        public void Wrong_goes_straight_to_camera_without_using_a_retake_and_is_sent_as_attempt()
        {
            var f = AtRead();
            Assert.IsTrue(f.AnswerRead(false));
            Assert.AreEqual(VerifyStep.Guide, f.Step);
            Assert.IsTrue(f.Rejected);          // 화면이 바로 카메라를 엶
            Assert.IsFalse(f.HasPhoto);
            Assert.AreEqual(VerifyFlow.MaxRetakes + 1, f.RetakesLeft); // 횟수 안 씀
            Assert.IsTrue(f.OpenCamera(T0));
            Assert.IsFalse(f.Rejected);
            f.CameraDone(CameraOutcome.Cancelled);
            Assert.AreEqual(VerifyStep.Guide, f.Step); // 다시 찍다 취소하면 안내로
            var a = f.Attempts.Single();
            Assert.AreEqual((3120, 1720, DeviceAttempt.Wrong), (a.DistanceM.Value, a.DurationS.Value, a.Answer));
            // 다음 사진을 맞아요 → 시도 내역이 같이 감
            PhoneSaid(Read(3000, 1040), f);
            f.AnswerRead(true);
            Assert.AreEqual(DeviceAttempt.Wrong, f.DeviceBody("v", "m").Attempts.Single().Answer);
        }

        [Test]
        public void Implausible_read_counts_as_unreadable()   // 서버 plausible과 같음: 평균 30 km/h 초과·0
        {
            var f = PhoneSaid(Read(20000, 600));
            Assert.AreEqual(VerifyStep.Unreadable, f.Step);
            var a = f.Attempts.Single();
            Assert.AreEqual((20000, DeviceAttempt.Unreadable), (a.DistanceM.Value, a.Answer)); // 오독 값도 남김
            Assert.IsTrue(VerifyFlow.Plausible(5000, 600));
            Assert.IsFalse(VerifyFlow.Plausible(5001, 600));
            Assert.IsFalse(VerifyFlow.Plausible(0, 600));
            Assert.IsFalse(PhoneSaid(new PhoneRead { Status = PhoneReadStatus.Read, DistanceM = 3000 }).Step == VerifyStep.ReadConfirm); // 한 칸만
        }

        // ---- 못 읽음·읽을 수 없는 계기판: 다시 찍기 횟수는 폰이 셈 ----
        [Test]
        public void Unreadable_and_unsupported_go_to_their_screen_and_can_retake()
        {
            var f = PhoneSaid(Unreadable);
            Assert.AreEqual(VerifyStep.Unreadable, f.Step);
            Assert.IsFalse(f.HasPhoto);
            Assert.IsTrue(f.CanRetake);
            Assert.AreEqual(VerifyFlow.MaxRetakes, f.RetakesLeft); // 첫 실패 뒤 3번(서버 옛 흐름과 같은 수)
            Assert.IsTrue(f.OpenCamera(T0));
            f.CameraDone(CameraOutcome.Taken);
            f.StartRead();
            f.PhoneDone(Unsupported);
            Assert.AreEqual(VerifyStep.Unsupported, f.Step);
            Assert.AreEqual(VerifyFlow.MaxRetakes - 1, f.RetakesLeft);
            CollectionAssert.AreEqual(new[] { DeviceAttempt.Unreadable, DeviceAttempt.Unsupported }, f.Attempts.Select(a => a.Answer).ToArray());
        }

        [Test]
        public void Retakes_used_up_saves_given_up_by_itself_then_shows_screen_with_ok()
        {
            var f = new VerifyFlow(Deadline);
            for (int i = 0; i < VerifyFlow.MaxRetakes; i++)
            {
                if (i == 0) PhoneSaid(Unreadable, f);
                else
                {
                    Assert.IsTrue(f.OpenCamera(T0));
                    f.CameraDone(CameraOutcome.Taken);
                    f.StartRead();
                    f.PhoneDone(Unreadable);
                }
                Assert.AreEqual(VerifyStep.Unreadable, f.Step);
            }
            Assert.AreEqual(1, f.RetakesLeft);
            Assert.IsTrue(f.OpenCamera(T0));
            f.CameraDone(CameraOutcome.Taken);
            f.StartRead();
            f.PhoneDone(Unsupported);   // 4번째도 못 읽음 → 저절로 미인증 저장
            Assert.AreEqual(VerifyStep.Saving, f.Step);
            Assert.AreEqual("RETAKE_GIVEN_UP", f.SavingReason);
            Assert.AreEqual(4, f.Attempts.Count);
            f.Answer(R(VerifyStatus.Unverified, VerifyReason.Unsupported)); // 서버: 마지막이 UNSUPPORTED → UNSUPPORTED_CONSOLE
            Assert.AreEqual(VerifyStep.Unsupported, f.Step);                  // 결과 화면을 "확인"으로
            Assert.IsTrue(f.Saved);
            Assert.IsFalse(f.CanRetake);
            Assert.IsFalse(f.SaveUnverified());
            Assert.AreEqual(VerifyStep.Done, f.Step);
        }

        [Test]
        public void Auto_save_failure_stays_on_screen_and_can_save_again()
        {
            var f = new VerifyFlow(Deadline);
            PhoneSaid(Unreadable, f);
            for (int i = 0; i < VerifyFlow.MaxRetakes; i++)
            {
                f.OpenCamera(T0);
                f.CameraDone(CameraOutcome.Taken);
                f.StartRead();
                f.PhoneDone(Unreadable);
            }
            Assert.AreEqual(VerifyStep.Saving, f.Step);
            f.Failed(VerifyError.Network);
            Assert.AreEqual(VerifyStep.Unreadable, f.Step);
            Assert.IsFalse(f.CanRetake);
            Assert.IsTrue(f.SaveUnverified());
            Assert.AreEqual("RETAKE_GIVEN_UP", f.SavingReason);
        }

        [TestCase(PhoneReadStatus.Unreadable, VerifyStep.Unreadable)]
        [TestCase(PhoneReadStatus.Unsupported, VerifyStep.Unsupported)]
        public void Give_up_saves_retake_given_up_with_attempts_then_done(PhoneReadStatus s, VerifyStep screen)
        {
            var f = PhoneSaid(new PhoneRead { Status = s });
            Assert.AreEqual(screen, f.Step);
            Assert.IsTrue(f.SaveUnverified());
            Assert.AreEqual("RETAKE_GIVEN_UP", f.SavingReason);
            Assert.AreEqual(1, f.Attempts.Count);
            f.Answer(R(VerifyStatus.Unverified, s == PhoneReadStatus.Unsupported ? VerifyReason.Unsupported : "RETAKE_GIVEN_UP"));
            Assert.AreEqual(VerifyStep.Done, f.Step);
        }

        [Test]
        public void Phone_reader_failure_stays_on_E04_to_try_again()
        {
            var f = AtConfirm();
            f.StartRead();
            f.PhoneFailed();
            Assert.AreEqual(VerifyStep.Confirm, f.Step);
            Assert.AreEqual(VerifyError.ReadFailed, f.Error);
            Assert.IsTrue(f.HasPhoto);
            Assert.AreEqual(0, f.Attempts.Count); // 사진 탓이 아님 → 시도 아님
            Assert.IsTrue(f.StartRead());
            Assert.AreEqual(VerifyError.None, f.Error);
        }

        // ---- 보내기 실패 ----
        [TestCase(VerifyError.Network)]
        [TestCase(VerifyError.Busy)]
        [TestCase(VerifyError.Other)]
        public void Send_failure_keeps_photo_and_value_on_E05b(VerifyError e)
        {
            var f = AtRead();
            f.AnswerRead(true);
            f.Failed(e);
            Assert.AreEqual(VerifyStep.ReadConfirm, f.Step);
            Assert.AreEqual(e, f.Error);
            Assert.IsTrue(f.HasPhoto);
            Assert.IsNotNull(f.Read);
            Assert.IsTrue(f.AnswerRead(true)); // 같은 사진·값을 다시 보냄
            Assert.AreEqual(VerifyError.None, f.Error);
        }

        [Test]
        public void Server_says_retake_drops_photo_and_goes_to_guide_without_using_a_retake()
        {
            var f = AtRead();
            f.AnswerRead(true);
            f.Answer(R(VerifyStatus.Retake)); // 다른 기록에 쓴 사진
            Assert.AreEqual(VerifyStep.Guide, f.Step);
            Assert.AreEqual(VerifyError.Retake, f.Error);
            Assert.IsFalse(f.HasPhoto);
            Assert.AreEqual(VerifyFlow.MaxRetakes + 1, f.RetakesLeft);
            var g = AtRead();
            g.AnswerRead(true);
            g.Failed(VerifyError.Retake); // VALIDATION_ERROR(말이 안 되는 값 등)
            Assert.AreEqual((VerifyStep.Guide, false), (g.Step, g.HasPhoto));
        }

        [Test]
        public void Server_closed_goes_E10()
        {
            var f = AtRead();
            f.AnswerRead(true);
            f.Failed(VerifyError.Closed);
            Assert.AreEqual(VerifyStep.TimeOver, f.Step);
            Assert.IsFalse(f.HasPhoto);
            Assert.IsTrue(f.SaveUnverified());
            Assert.AreEqual("TIMEOUT", f.SavingReason);
        }

        // ---- 마감(종료 응답의 마감, 서버에 묻지 않는 동안) ----
        [Test]
        public void Deadline_from_finish_is_known_before_any_server_answer()
        {
            var f = new VerifyFlow(Deadline);
            Assert.AreEqual(600, f.SecondsLeft(T0));
            f.Tick(Deadline.AddSeconds(-1));
            Assert.AreEqual(VerifyStep.Guide, f.Step);
            f.Tick(Deadline);
            Assert.AreEqual(VerifyStep.TimeOver, f.Step); // 찍기 전에도 마감이 지나면 E-10
            Assert.IsNull(new VerifyFlow().SecondsLeft(T0)); // 모르면 서버가 판단
        }

        [Test]
        public void Deadline_on_read_confirm_goes_E10_but_not_while_reading_or_sending()
        {
            var f = AtConfirm();
            f.StartRead();
            f.Tick(Deadline.AddSeconds(1));
            Assert.AreEqual(VerifyStep.Reading, f.Step); // 읽기는 몇 초 — 끝난 뒤 E-05b에서 봄
            f.PhoneDone(Read());
            f.Tick(Deadline.AddSeconds(1));
            Assert.AreEqual(VerifyStep.TimeOver, f.Step);
            Assert.IsFalse(f.HasPhoto);
            Assert.IsNull(f.Read);

            var g = AtRead();
            g.AnswerRead(true);
            g.Tick(Deadline.AddSeconds(1));
            Assert.AreEqual(VerifyStep.Sending, g.Step); // 보내기는 서버가 도착 시각으로 판단
        }

        [Test]
        public void Deadline_passes_on_retake_screen_goes_E10_and_retake_after_deadline_too()
        {
            var f = PhoneSaid(Unreadable);
            f.Tick(Deadline.AddSeconds(-30));
            Assert.AreEqual(VerifyStep.Unreadable, f.Step);
            Assert.AreEqual(30, f.SecondsLeft(Deadline.AddSeconds(-30)));
            Assert.IsFalse(f.OpenCamera(Deadline.AddSeconds(1)));
            Assert.AreEqual(VerifyStep.TimeOver, f.Step);
        }

        [Test]
        public void Camera_time_over_goes_E10_then_saves_timeout()
        {
            var f = new VerifyFlow(Deadline);
            f.OpenCamera(T0);
            f.CameraDone(CameraOutcome.TimedOut);
            Assert.AreEqual(VerifyStep.TimeOver, f.Step);
            Assert.IsTrue(f.SaveUnverified());
            Assert.AreEqual("TIMEOUT", f.SavingReason);
            f.Answer(R(VerifyStatus.Unverified, VerifyReason.Timeout));
            Assert.AreEqual(VerifyStep.Done, f.Step);
        }

        [Test]
        public void Save_failure_returns_to_screen_that_saved()
        {
            var f = PhoneSaid(Unreadable);
            f.SaveUnverified();
            f.Failed(VerifyError.Network);
            Assert.AreEqual(VerifyStep.Unreadable, f.Step);
            Assert.IsTrue(f.CanRetake);
        }

        // ---- 카메라·권한·뒤로 ----
        [Test]
        public void No_camera_permission_goes_I06_and_saves_skipped()
        {
            var f = new VerifyFlow(Deadline);
            f.OpenCamera(T0);
            f.CameraDone(CameraOutcome.NoPermission);
            Assert.AreEqual(VerifyStep.NoCamera, f.Step);
            Assert.IsTrue(f.SaveUnverified());
            Assert.AreEqual("SKIPPED", f.SavingReason);
        }

        [Test]
        public void No_permission_after_phone_attempts_saves_as_given_up_with_attempts()
        {
            var f = PhoneSaid(Unreadable);
            f.OpenCamera(T0);
            f.CameraDone(CameraOutcome.NoPermission);
            Assert.AreEqual(VerifyStep.NoCamera, f.Step);
            Assert.IsTrue(f.SaveUnverified());
            Assert.AreEqual("RETAKE_GIVEN_UP", f.SavingReason);
        }

        [Test]
        public void Leaving_after_wrong_answers_is_given_up_and_sends_recent_20_attempts()
        {
            // 틀렸어요는 횟수를 안 세 끝없이 늘 수 있음 → 서버 상한(20)을 넘지 않게 최근 것만, 안내에서 나가도 그만둔 것(리뷰 11/30)
            var f = AtRead();
            for (int i = 0; i < 25; i++)
            {
                Assert.IsTrue(f.AnswerRead(false));
                if (i < 24) PhoneSaid(Read(3000 + i, 1040), f);
            }
            Assert.AreEqual(25, f.Attempts.Count);
            Assert.AreEqual(VerifyFlow.MaxSentAttempts, f.RecentAttempts.Count);
            Assert.AreEqual(3000 + 23, f.RecentAttempts.Last().DistanceM, "가장 최근 것이 끝에");
            f.Back();
            Assert.AreEqual(VerifyStep.ConfirmLeave, f.Step);
            Assert.IsTrue(f.SaveUnverified());
            Assert.AreEqual("RETAKE_GIVEN_UP", f.SavingReason);
        }

        // E-16(프로토 12/03 exitSheet): E-05b·07·09에서도 뒤로 → 나가기 확인, "계속 인증하기"는 그 화면으로
        [Test]
        public void Back_on_read_and_retake_screens_asks_before_leaving()
        {
            var f = AtRead();
            f.Back();
            Assert.AreEqual(VerifyStep.ConfirmLeave, f.Step);
            Assert.AreEqual(VerifyStep.ReadConfirm, f.LeaveFrom);
            f.Back();
            Assert.AreEqual(VerifyStep.ReadConfirm, f.Step, "계속 인증하기 → 읽은 값 확인 그대로");
            Assert.IsTrue(f.HasPhoto, "사진·값을 버리지 않음");

            var u = PhoneSaid(Unreadable);
            Assert.AreEqual(VerifyStep.Unreadable, u.Step);
            u.Back();
            Assert.AreEqual(VerifyStep.ConfirmLeave, u.Step);
            u.Back();
            Assert.AreEqual(VerifyStep.Unreadable, u.Step);
            u.Back();
            Assert.IsTrue(u.SaveUnverified());
            Assert.AreEqual("RETAKE_GIVEN_UP", u.SavingReason, "폰 시도가 있으면 그만둔 것");

            var n = PhoneSaid(Unsupported);
            n.Back();
            Assert.AreEqual(VerifyStep.Unsupported, n.LeaveFrom);
            Assert.AreEqual(VerifyStep.Unsupported, n.Shown);
            Assert.IsTrue(n.CanRetake, "시트 아래 E-09는 다시 찍기가 남은 그대로");
            Assert.IsFalse(n.OpenCamera(T0), "시트가 열린 동안은 카메라를 안 엶");
            n.Tick(Deadline);
            Assert.AreEqual(VerifyStep.TimeOver, n.Step, "시트를 열어 둔 채 마감이 지나면 E-10");

            // 서버가 이미 정한 E-09(계기판 판정): 이어 갈 인증이 없어 E-16 없음
            var done = AtRead();
            Assert.IsTrue(done.AnswerRead(true));
            done.Answer(R(VerifyStatus.Unverified, VerifyReason.Unsupported));
            Assert.AreEqual(VerifyStep.Unsupported, done.Step);
            Assert.IsFalse(done.CanLeave);
            done.Back();
            Assert.AreEqual(VerifyStep.Unsupported, done.Step, "확인으로만 나감");
        }

        [Test]
        public void Back_on_guide_asks_before_leaving_unverified()
        {
            var f = new VerifyFlow(Deadline);
            f.Back();
            Assert.AreEqual(VerifyStep.ConfirmLeave, f.Step);
            f.Back();
            Assert.AreEqual(VerifyStep.Guide, f.Step);
            f.Back();
            Assert.IsTrue(f.SaveUnverified());
            Assert.AreEqual("SKIPPED", f.SavingReason);
        }

        [Test]
        public void Back_on_confirm_drops_photo_and_returns_to_retake_screen()
        {
            var f = PhoneSaid(Unreadable);
            f.OpenCamera(T0);
            f.CameraDone(CameraOutcome.Taken);
            f.Back();
            Assert.AreEqual(VerifyStep.Unreadable, f.Step);
            Assert.IsFalse(f.HasPhoto);
        }

        [Test]
        public void Camera_unavailable_returns_with_error()
        {
            var f = new VerifyFlow(Deadline);
            f.OpenCamera(T0);
            f.CameraDone(CameraOutcome.Unavailable);
            Assert.AreEqual((VerifyStep.Guide, VerifyError.Camera), (f.Step, f.Error));
            var g = PhoneSaid(Unsupported);
            g.OpenCamera(T0);
            g.CameraDone(CameraOutcome.Unavailable);
            Assert.AreEqual((VerifyStep.Unsupported, VerifyError.Camera), (g.Step, g.Error));
        }

        [Test]
        public void Reading_and_read_confirm_ignore_back_and_out_of_order_calls()
        {
            var f = AtConfirm();
            f.StartRead();
            f.Back();
            Assert.AreEqual(VerifyStep.Reading, f.Step);
            Assert.IsFalse(f.AnswerRead(true));
            f.Answer(R(VerifyStatus.Verified)); // 보내기 전 답은 무시
            Assert.AreEqual(VerifyStep.Reading, f.Step);
            f.PhoneDone(Read());
            f.Back();
            Assert.AreEqual(VerifyStep.ConfirmLeave, f.Step, "E-05b 뒤로는 E-16(프로토 12/03)");
            f.Back();
            Assert.AreEqual(VerifyStep.ReadConfirm, f.Step);
            f.PhoneDone(Unreadable); // 읽는 중이 아니면 무시
            Assert.AreEqual(VerifyStep.ReadConfirm, f.Step);
            Assert.IsFalse(f.StartRead());
        }
    }
}
