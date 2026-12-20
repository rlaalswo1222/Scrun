using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;

namespace Scrun.App
{
    // I-04 운동 중 앱 종료 → 세션 복구(계획 0052·0057, BL-37 → 0091 PR 3 프로토 12/03 home.js recoverSheet). 앱을 켠 뒤 홈에 처음 왔을 때
    // 한 번 묻는다(계정마다). 폰 진행 기록(ActiveRunStore)과 서버 GET /runs/active 중 RunRecovery.Pick이 고른 러닝을 홈 아래 바텀 시트로:
    //   "복구하고 인증하기" → 남은 시계열 + 종료 → E-01(RecoveredRunScreen)
    //   "미인증으로 저장"   → 남은 시계열 + 종료 → 인증 건너뛰기 → E-14 결과(RunResultScreen). 버리기는 없음(프로토 12/03, 달린 기록은 남김)
    // 바깥·뒤로 → 시트만 닫고 다음에 홈에 올 때 다시 물음(프로토도 홈을 다시 그리면 다시 뜸). 보내는 중엔 안 닫힘.
    // 모양은 공용 시트(FriendParts.Sheet, Friends.uss). 홈은 OnShow에서 CheckOnShow(this)만 부른다
    public static class RecoveryPrompt
    {
        static string checkedFor;      // 이번 실행에서 물어본 계정(못 물었으면 null로 되돌려 다음에 다시)
        static RecoveredRun waiting;   // 홈이 안 보였거나 시트를 닫았으면 다음에 홈에 올 때 띄움
        static string waitingFor;      // waiting을 찾은 계정(다른 계정으로 바뀌면 버림, 리뷰)
        static bool working;
        static FriendParts.Sheet sheet; // 지금 떠 있는 시트(홈 Root에 붙음)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            checkedFor = null;
            waiting = null;
            waitingFor = null;
            working = false;
            sheet = null;
        }

        // 테스트
        internal static bool IsOpen => Open;
        internal static RecoveredRun Waiting => waiting;
        internal static void ResetForTest() => ResetStatics();

        // 홈 OnShow. 물어볼 게 없으면 지금처럼 남긴 기록 보내기만
        public static void CheckOnShow(AppScreen home, Action flushPending)
        {
            string uid = RunRecordUploader.TokenSubject(Api.Session.AccessToken);
            if (waiting != null)
            {
                var r = waiting;
                bool mine = uid != null && uid == waitingFor;
                waiting = null;
                waitingFor = null;
                if (mine && StillOpen(r))
                {
                    Show(home, r, uid);
                    return;
                }
            }
            if (uid == null || uid == checkedFor)
            {
                flushPending?.Invoke();
                return;
            }
            checkedFor = uid;
            Check(home, uid, flushPending);
        }

        // 기다리는 사이 그 러닝이 정상으로 끝났으면(폰 기록이 지워짐·새 달리기가 덮어씀) 묻지 않음
        static bool StillOpen(RecoveredRun r) =>
            !r.FromPhone || ActiveRunStore.Default.Load()?.Start?.ClientRunId == r.ClientRunId;

        static async void Check(AppScreen home, string uid, Action flushPending)
        {
            // 폰 기록은 서버를 기다리기 전에 읽음: 기다리는 사이 새로 달리기 시작하면 그 진행 기록을 복구 대상으로 착각함(리뷰)
            var local = ActiveRunStore.Default.Load();
            ActiveRun server = null;
            bool asked = false;
            try
            {
                server = await Api.Runs.GetActiveAsync();
                asked = true;
            }
            catch (ApiException e)
            {
                if (e.Failure == ApiFailure.NotLoggedIn)
                {
                    checkedFor = null;
                    Feedback.Handle(e);
                    return;
                }
                Debug.LogWarning("[복구] 끝나지 않은 러닝을 못 물음(폰 기록만 봄): " + e);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
            var c = RunRecovery.Pick(local, asked ? server : null, uid, DateTime.UtcNow);
            if (c.ClearPhone && local != null) ActiveRunStore.Default.Clear(local.Start.ClientRunId); // 그새 덮어쓴 새 기록은 그대로
            if (!asked && c.Run == null) checkedFor = null; // 연결이 안 돼 서버에 못 물음 → 다음에 홈에 올 때 다시
            flushPending?.Invoke(); // 마무리할 러닝과 남긴 기록은 clientRunId가 달라 같이 보내도 됨
            if (c.Run == null) return;
            if (!StillOpen(c.Run)) return;
            if (home.Root.panel == null || home.Nav?.Current != home || uid != RunRecordUploader.TokenSubject(Api.Session.AccessToken))
            {
                waiting = c.Run; // 기다리는 사이 다른 화면으로 감 → 홈에 다시 올 때(같은 계정·그 러닝이 아직 안 끝났을 때만)
                waitingFor = uid;
                return;
            }
            Show(home, c.Run, uid);
        }

        static bool Open => sheet?.Open == true;

        // 홈 뒤로 가기: 시트가 떠 있으면 닫기(다음에 홈에 올 때 다시), 보내는 중이면 막기만
        public static bool OnBack()
        {
            if (!Open) return false;
            if (!working) sheet.Close();
            return true;
        }

        internal static void Show(AppScreen home, RecoveredRun run, string uid)
        {
            if (working) return;
            Close(sheet); // 떠 있던 것을 바꿈(닫힘을 "고르지 않고 닫음"으로 세지 않게)
            var s = new FriendParts.Sheet(home.Root);
            sheet = s;
            s.Dim.name = "recover-sheet";
            s.Body.Add(Text(RecoveryText.Title, "fr-sheet-title"));
            s.Body.Add(Text(RecoveryText.Body(run.DistanceM, run.DurationS), "fr-sheet-body", "recover-stats"));
            s.Button(RecoveryText.Finish, "btn-primary", () => Finish(home, run, uid, verify: true), "recover-finish");
            s.Button(RecoveryText.SaveUnverified, "btn-ghost", () => Finish(home, run, uid, verify: false), "recover-unverified");
            // 고르지 않고 닫음(바깥·뒤로) → 다음에 홈에 올 때 다시. 고른 뒤·바꿀 땐 sheet를 먼저 비워 여기로 안 옴
            s.Closed += () =>
            {
                if (sheet != s) return;
                sheet = null;
                waiting = run;
                waitingFor = uid;
            };
        }

        // 고른 뒤 닫기(다시 묻지 않음)
        static void Close(FriendParts.Sheet s)
        {
            if (sheet == s) sheet = null;
            s?.Close();
        }

        static Label Text(string text, string cls, string name = null)
        {
            var l = UiExtensions.Text(text, cls);
            if (name != null) l.name = name;
            return l;
        }

        // 두 버튼 공통: 남은 시계열 + 종료. 실패 안내의 "다시 시도"는 같은 시트에서(시트는 그대로 떠 있음, 보내는 동안 바깥을 눌러도 안 닫힘)
        //   verify  → 인증 대기면 E-01(찍을 수 있음), 서버가 이미 미인증으로 닫았으면 E-01이 이유를 알림
        //   !verify → 인증 대기면 건너뛰기를 알리고(결과 화면이 그걸 기다린 뒤 불러옴) E-14
        static async void Finish(AppScreen home, RecoveredRun run, string uid, bool verify)
        {
            if (working || !Open) return;
            working = true;
            var mine = sheet;
            mine.Locked = true;
            RunRecovery.FinishResult r = default;
            bool ok;
            try
            {
                ok = await Feedback.Run(async () => r = await RunRecovery.FinishAsync(run, uid), () => Finish(home, run, uid, verify));
            }
            finally
            {
                working = false;
                mine.Locked = false;
            }
            if (!ok) return;
            if (waiting == run) // 이미 마무리함: 혹시 "다음에 다시"로 남은 것이 있으면 지움
            {
                waiting = null;
                waitingFor = null;
            }
            Close(mine);
            var nav = home.Nav;
            if (nav == null || home.Root.panel == null) return;
            switch (r.Outcome)
            {
                case RunRecovery.FinishOutcome.Saved when verify:
                    nav.Push(new RecoveredRunScreen(run, r.Summary));
                    break;
                case RunRecovery.FinishOutcome.Saved:
                    string id = r.Summary.RunId;
                    nav.Push(new RunResultScreen(id, r.Summary.Verification == VerifyStatus.Pending ? RecoveredRunScreen.SkipAsync(id) : null));
                    break;
                case RunRecovery.FinishOutcome.KeptLocal:
                    // 연결이 안 돼 폰에 남김(다음에 홈에서 보냄, 인증은 못 함) → 이 폰의 값으로 간이 결과(계획 0051 정할 것 1 가)
                    nav.Push(RunResultScreen.Offline(run.StartedAtUtc, run.FinishBody.Sensor.DistanceM, run.FinishBody.Sensor.DurationS,
                                                     run.Start?.Goal));
                    break;
                case RunRecovery.FinishOutcome.AlreadyClosed when r.RunId != null:
                    nav.Push(new RunResultScreen(r.RunId)); // 이미 끝난 기록(다른 값으로) → 그 결과
                    break;
                default:
                    Feedback.ShowError(RecoveryText.Title, RecoveryText.Rejected, r.Error?.RequestId);
                    break;
            }
        }
    }
}
