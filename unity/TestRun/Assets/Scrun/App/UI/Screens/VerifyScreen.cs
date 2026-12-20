using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;

namespace Scrun.App
{
    // 계기판 인증(계획 0038, Figma E-02·E-04–E-10·I-06). D-22 "계기판 촬영하기"에서 끝낸 기록 ID로 연다.
    // 흐름 판단은 VerifyFlow, 이 화면은 그리기·카메라(Native.Camera, E-03은 Swift)·폰 읽기(IPhoneReader)·서버 호출만.
    // 폰이 읽고 바로 인증(ADR-0016, 계획 0089): E-04 → 폰이 읽음 → E-05b 맞아요 → POST …/verification/device
    // 끝나면(인증 완료 "다음", 미인증으로 저장) onDone(인증 완료인지) → 코스 상세가 결과 화면으로(E-11·E-12·E-14, 계획 0051)
    public sealed class VerifyScreen : AppScreen
    {
        readonly string runId;
        readonly RunStatsBody sensor;
        readonly Action<bool> onDone;
        readonly VerifyFlow flow;

        CameraShot shot;           // 지금 들고 있는 사진(보내거나 버리면 null)
        List<MultipartBody.FilePart> parts;   // shot을 서버로 보낼 JPEG로 만든 것 = 폰이 읽은 바이트(맞아요면 그대로 보냄)
        IPhoneReader reader;       // 폰 읽기(에디터 기본은 파일 이름 가짜 읽기)
        VerifyPhotoLog photoLog;   // 개발 빌드: 마지막 사진·폰 값·서버 답 기록(계획 0085, 출시 빌드는 늘 null)
        Texture2D preview;          // E-04 미리보기
        IVisualElementScheduledItem ticker;
        IVisualElementScheduledItem spin;   // E-05 고리 돌리기(전엔 정지 그림이라 멈춘 것처럼 보임, 계획 0055)
        VisualElement spinner;
        bool busy, finished;
        VisualElement guide, leave, confirm, sending, read, result;
        Label navTitle, sendingTitle, sendingLead, chip, resultTitle, resultLead, confirmError, guideError, resultError, readError, readDistance, readTime;
        Button back, primary, secondary;
        VisualElement resultIcon, resultBody;
        Image photo;               // 사진 미리보기. E-04 칸과 E-05b 칸 사이를 옮겨 다님(Add가 옮김)
        VisualElement confirmPhotoBox, readPhotoBox;
        VerifyStep? shownResult;   // 상태 그림 움직임(튐·흔들림)을 이미 보인 결과 단계(다시 그려도 한 번만)

        // deadlineUtc: 종료 응답(RunSummary.VerificationDeadline)의 인증 마감. 폰이 읽는 동안 서버에 묻지 않으므로 남은 시간·E-10은
        // 이걸로 봄(모르면 null: 서버가 도착 시각으로 판단해 VERIFICATION_CLOSED)
        public VerifyScreen(string runId, RunStatsBody sensor, Action<bool> onDone, DateTime? deadlineUtc = null, IPhoneReader reader = null)
        {
            this.runId = runId;
            this.sensor = sensor;
            this.onDone = onDone;
            this.reader = reader;
            flow = new VerifyFlow(deadlineUtc);
        }

        internal VerifyFlow Flow => flow; // 테스트

        protected override string Uxml => "UI/Verify";
        public override bool HidesTabBar => true;

        protected override void OnCreate()
        {
            back = Q<Button>("back");
            back.clicked += () => Back();
            navTitle = Q<Label>("nav-title");
            guide = Q<VisualElement>("guide");
            leave = Q<VisualElement>("leave");
            confirm = Q<VisualElement>("confirm");
            sending = Q<VisualElement>("sending");
            spinner = sending.Q(className: "verify-spinner");
            sendingTitle = Q<Label>("sending-title");
            sendingLead = Q<Label>("sending-lead");
            read = Q<VisualElement>("read");
            result = Q<VisualElement>("result");
            photo = new Image { scaleMode = ScaleMode.ScaleAndCrop };
            photo.AddToClassList("verify-photo-img");
            confirmPhotoBox = Q<VisualElement>("photo");
            readPhotoBox = Q<VisualElement>("read-photo");
            confirmPhotoBox.Add(photo);
            readError = Q<Label>("read-error");
            readDistance = Q<Label>("read-distance");
            readTime = Q<Label>("read-time");
            Q<Button>("read-yes").clicked += () => ConfirmRead(true);
            Q<Button>("read-no").clicked += () => ConfirmRead(false);
            confirmError = Q<Label>("confirm-error");
            guideError = Q<Label>("guide-error");
            resultError = Q<Label>("result-error");
            resultIcon = Q<VisualElement>("result-icon");
            resultTitle = Q<Label>("result-title");
            resultLead = Q<Label>("result-lead");
            resultBody = Q<VisualElement>("result-body");
            chip = Q<Label>("result-chip");
            primary = Q<Button>("primary");
            secondary = Q<Button>("secondary");
            primary.clicked += () => OnButton(true);
            secondary.clicked += () => OnButton(false);
            Q<Button>("open-camera").clicked += OpenCamera;
            Q<Button>("send").clicked += Send;
            Q<Button>("retake").clicked += OpenCamera;
            Q<Button>("leave-save").clicked += SaveUnverified;
            Q<Button>("leave-stay").clicked += () => Back();
            Q<Label>("leave-text").text = LeaveText;
            reader ??= PhoneReaders.Create();
            Prepare();
            Render();
        }

        protected internal override void OnShow()
        {
            ticker ??= Root.schedule.Execute(Tick).Every(500);
            ticker.Resume();
            SetSpinning(flow.Step == VerifyStep.Sending || flow.Step == VerifyStep.Reading);
            Native.Permissions.Changed += OnPermissionChanged;
        }

        protected internal override void OnHide()
        {
            ticker?.Pause();
            SetSpinning(false);
            Native.Permissions.Changed -= OnPermissionChanged;
        }

        protected internal override void OnDestroy()
        {
            OnHide();
            DropPhoto();
            reader?.Dispose(); // 읽는 중이면 읽기가 끝난 뒤 정리(DevicePhoneReader)
            reader = null;
        }

        protected internal override bool OnBack()
        {
            Back();
            return true;
        }

        void Back()
        {
            if (busy) return;
            if (flow.Step == VerifyStep.Confirm) DropPhoto();
            flow.Back();
            Render();
        }

        void Tick()
        {
            var before = flow.Step;
            flow.Tick(DateTime.UtcNow);
            if (flow.Step != before)
            {
                DropPhoto();
                Render();
            }
            else if (chip.IsVisible()) UpdateChip(); // 남은 시간만 바뀜(화면 전체를 다시 그리지 않음)
        }

        // I-06에서 설정 앱으로 가서 카메라를 켜고 돌아오면 안내로(다시 "카메라 열기")
        void OnPermissionChanged(PermissionKind kind, PermissionStatus status)
        {
            if (kind == PermissionKind.Camera && status == PermissionStatus.Granted && flow.Step == VerifyStep.NoCamera)
            {
                flow.Back();
                Render();
            }
        }

        // ---------- 카메라(E-03, Swift) ----------
        async void OpenCamera()
        {
            if (busy) return;
            if (flow.Step == VerifyStep.Confirm) DropPhoto(); // E-04 "다시 촬영": 지금 사진은 버림
            if (!flow.OpenCamera(DateTime.UtcNow))
            {
                Render();
                return;
            }
            busy = true;
            Render();
            CameraShot got;
            try
            {
                got = await Native.Camera.ShootAsync(new CameraShootOptions());
            }
            catch (Exception e)
            {
                Debug.LogWarning("[인증] 카메라를 열지 못함: " + e.Message);
                got = new CameraShot { Outcome = CameraOutcome.Unavailable };
            }
            busy = false;
            if (Root.panel == null) // 그사이 화면을 떠남
            {
                Native.Camera.Discard(got);
                return;
            }
            if (got.Outcome == CameraOutcome.Taken && got.Photos.Count > 0) SetPhoto(got);
            else Native.Camera.Discard(got);
            flow.CameraDone(got.Outcome == CameraOutcome.Taken && got.Photos.Count == 0 ? CameraOutcome.Unavailable : got.Outcome);
            Render();
        }

        void SetPhoto(CameraShot s)
        {
            DropPhoto();
            shot = s;
            try
            {
                preview = new Texture2D(2, 2);
                preview.LoadImage(File.ReadAllBytes(s.Photos[0].Path)); // 자동 노출 장(브래킷 첫 장)
                photo.image = preview;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[인증] 미리보기를 못 읽음: " + e.Message);
            }
        }

        void DropPhoto()
        {
            if (shot != null) Native.Camera.Discard(shot); // 사진은 앱 임시 폴더에만, 끝나면 지움(BL-17 ③과 같은 방향)
            shot = null;
            parts = null;
            photo.image = null;
            if (preview != null) UnityEngine.Object.Destroy(preview);
            preview = null;
        }

        // ---------- 폰 읽기(ADR-0016, 계획 0089) ----------
        // 모델 올리기·예열은 화면에 들어올 때 미리(첫 장 준비 몇 초를 "읽는 중"에 보태지 않게). 실패해도 읽을 때 다시 해 봄
        async void Prepare()
        {
            try
            {
                await reader.PrepareAsync();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[인증] 폰 읽기 준비 실패(읽을 때 다시 해 봄): " + e.Message);
            }
        }

        // E-04 "이 사진으로 인증" → 폰이 읽음(E-05 "읽는 중") → E-05b(읽음) 또는 E-07·09(못 읽음)
        async void Send()
        {
            if (busy || shot == null || !flow.StartRead()) return;
            busy = true;
            photoLog = null; // 이전 사진 기록에 이번 결과가 붙지 않게(리뷰)
            Render();
            try
            {
                // 서버로 보낼 바이트 그대로 읽음(서버가 같은 바이트를 다시 읽어 검증). 에디터는 파일 이름에 가짜 읽기 값을 붙임
                parts = await VerifyPhotos.PrepareAsync(shot, sensor, Application.isEditor ? FakeNative.Config.cameraOcr : (FakeOcrResult?)null);
                var evs = VerifyPhotos.SendOrder(shot.Photos).ConvertAll(p => p.ExposureBias); // parts와 같은 순서
                photoLog = VerifyPhotoLog.Begin(runId, parts, evs, sensor, DateTime.UtcNow); // 개발 빌드만 남김
                var r = await reader.ReadAsync(parts);
                photoLog?.Phone(r, reader.ModelVersion);
                Debug.Log($"[인증] 폰 읽기 {r.Status} {r.DistanceM} m·{r.DurationS}초, {r.Seconds:0.00}초, 메인 최대 {r.MainMaxSeconds * 1000:0}ms, {r.PhotosRead}장");
                flow.PhoneDone(r);
            }
            catch (Exception e) // 사진 파일을 못 읽음·모델 고장 등(사진 탓이 아님) → E-04에서 다시 누르기
            {
                Debug.LogWarning("[인증] 폰이 사진을 읽지 못함: " + e);
                photoLog?.Failed("폰 읽기 " + e.GetType().Name + ": " + e.Message, DateTime.UtcNow);
                flow.PhoneFailed();
            }
            finally
            {
                busy = false;
            }
            if (Root.panel == null) // 그사이 화면을 떠남
            {
                DropPhoto();
                return;
            }
            if (flow.Step != VerifyStep.ReadConfirm && flow.Step != VerifyStep.Confirm) DropPhoto(); // 못 읽음 → 다시 찍기
            Render();
            if (flow.Step == VerifyStep.Saving) await SaveNow(); // 다시 찍기를 다 씀 → 저절로 미인증 저장
        }

        // E-05b 맞아요(true) → 사진·폰 값을 서버로, 틀렸어요(false) → 시도로 남기고 바로 카메라(E-03, 횟수 안 씀)
        async void ConfirmRead(bool correct)
        {
            if (busy || !flow.AnswerRead(correct)) return;
            photoLog?.Confirm(correct); // "맞아요"면 폰이 읽은 값이 정답, "틀렸어요"면 오독(계획 0085)
            if (!correct)
            {
                DropPhoto();
                Render();
                OpenCamera();
                return;
            }
            busy = true;
            Render();
            try
            {
                var r = await Api.Runs.VerifyDeviceAsync(runId, parts, flow.DeviceBody(Application.version, reader.ModelVersion));
                photoLog?.Answer(r, DateTime.UtcNow);
                flow.Answer(r);
            }
            catch (ApiException e)
            {
                photoLog?.Failed("보내기 " + e.Failure + ": " + e.Message, DateTime.UtcNow);
                flow.Failed(ErrorOf(e));
                if (e.Failure == ApiFailure.NotLoggedIn) Feedback.Handle(e);
            }
            finally
            {
                busy = false;
            }
            if (flow.Step != VerifyStep.ReadConfirm) DropPhoto(); // 실패해 E-05b에 남으면 같은 사진·값을 다시 보냄
            if (Root.panel != null) Render();
            if (flow.Step == VerifyStep.Done) Finish();
        }

        async void SaveUnverified()
        {
            if (busy) return;
            if (!flow.SaveUnverified())
            {
                if (flow.Step == VerifyStep.Done) Finish();
                return;
            }
            await SaveNow();
        }

        // skip(이유·시도 내역)을 보냄. 그만둠·시간 초과·촬영 없이, 다시 찍기를 다 쓴 저절로 저장
        async Task SaveNow()
        {
            busy = true;
            Render();
            try
            {
                flow.Answer(await Api.Runs.SaveUnverifiedAsync(runId, flow.SavingReason, flow.RecentAttempts));
            }
            catch (ApiException e)
            {
                flow.Failed(ErrorOf(e));
                if (e.Failure == ApiFailure.NotLoggedIn) Feedback.Handle(e);
                else Feedback.ShowError("미인증으로 저장하지 못했어요", Feedback.Describe(e).body, e.RequestId, SaveUnverified);
            }
            finally
            {
                busy = false;
            }
            if (Root.panel != null) Render();
            if (flow.Step == VerifyStep.Done) Finish();
        }

        internal static VerifyError ErrorOf(ApiException e)
        {
            if (e.Failure == ApiFailure.Network) return VerifyError.Network;
            switch (e.Code)
            {
                case "VERIFICATION_CLOSED": return VerifyError.Closed;
                case "SERVICE_UNAVAILABLE": return VerifyError.Busy;
                case "VALIDATION_ERROR": return VerifyError.Retake; // 사진·값을 서버가 받지 않음(같은 걸 다시 보내도 같음) → 다시 찍기
                case "RUN_NOT_FOUND": return VerifyError.NotFound;
                default: return VerifyError.Other;
            }
        }

        // 맞아요 보내기 503: 서버 전체가 붐빔(BUSY·DB_BUSY 등). 사진 탓이 아니라 같은 사진을 잠시 뒤 다시 보내면 됨(계획 0077, 문구 11/26 민재, 상준 확인 전)
        internal const string SendBusyText = "사진 확인이 잠시 안 돼요. 그대로 다시 보내 주세요.";

        // E-05b 맞아요 보내기 실패 문구(사진·값은 그대로, 다시 누름)
        internal static string SendErrorText(VerifyError e) => e switch
        {
            VerifyError.Network => "인터넷 연결을 확인하고 다시 눌러 주세요. 사진은 그대로 있어요.",
            VerifyError.Busy => SendBusyText,
            _ => "인증을 보내지 못했어요. 다시 눌러 주세요.",
        };

        // E-04: 폰 읽기 고장(모델을 못 올림 등, 사진 탓 아님)
        internal const string ReadFailedText = "계기판을 읽지 못했어요. 다시 눌러 주세요.";
        // E-02: 서버가 이 사진을 받지 않음(다른 기록에 쓴 사진 등)
        // E-16(프로토 12/03 exitSheet). 인증은 서버 마감(verification_deadline) 전에만 받음
        internal const string LeaveText = "지금 나가면 이 기록은 미인증으로 저장돼요.\n계기판 인증은 운동 직후에만 할 수 있어요.";
        internal const string RetakeText = "이 사진으로는 인증할 수 없어요. 계기판을 다시 찍어 주세요.";

        // E-05(읽는 중·보내는 중)가 보일 때만 돌림(다른 단계에선 멈춰 배터리를 안 씀, 리뷰). 한 바퀴 0.9초, 화면 시계 기준이라 프레임이 늦어도 속도는 같음
        void SetSpinning(bool on)
        {
            if (on)
            {
                spin ??= Root.schedule.Execute(Spin).Every(16);
                spin.Resume();
            }
            else spin?.Pause();
        }

        void Spin()
        {
            if (spinner == null) return;
            float deg = (Time.realtimeSinceStartup * 400f) % 360f;
            spinner.style.rotate = new Rotate(new Angle(deg, AngleUnit.Degree));
        }

        void Finish()
        {
            if (finished || Nav.Current != this) return;
            finished = true;
            DropPhoto();
            onDone?.Invoke(flow.Result?.Status == VerifyStatus.Verified);
        }

        // 결과 화면 버튼(위 = primary, 아래 = secondary). 단계마다 뜻이 다름(Figma)
        void OnButton(bool top)
        {
            switch (flow.Step)
            {
                case VerifyStep.Verified:
                    flow.Finish();
                    Finish();
                    break;
                case VerifyStep.Unreadable:
                case VerifyStep.Mismatch:
                    if (top && flow.CanRetake) OpenCamera();   // E-07·08: 다시 촬영 / 미인증으로 저장
                    else SaveUnverified();
                    break;
                case VerifyStep.Unsupported:
                    if (!top && flow.CanRetake) OpenCamera();  // E-09: 미인증으로 저장 / 다시 촬영
                    else SaveUnverified();
                    break;
                case VerifyStep.TimeOver:
                    SaveUnverified();
                    break;
                case VerifyStep.NoCamera:
                    if (top) Native.Permissions.OpenSettings(); // I-06: 설정 열기 / 미인증으로 저장
                    else SaveUnverified();
                    break;
            }
        }

        // ---------- 그리기 ----------
        void Render()
        {
            SetEnabled(!busy);
            // 카메라(Swift가 위를 덮음)·미인증 저장 중에는 직전 화면을 그대로 둠(버튼만 잠금)
            if (flow.Step == VerifyStep.Camera || flow.Step == VerifyStep.Saving || flow.Step == VerifyStep.Done) return;
            // E-16 나가기 확인은 연 화면(E-02·05b·07·09) 위 아래 시트(프로토 exitSheet). 아래 화면은 그대로 그림
            leave.SetVisible(flow.Step == VerifyStep.ConfirmLeave);
            var s = flow.Shown;
            guide.SetVisible(s == VerifyStep.Guide);
            confirm.SetVisible(s == VerifyStep.Confirm);
            // E-05: 폰이 읽는 중·맞아요를 보내는 중(문구만 다름, 상준이 다듬을 것)
            bool waiting = s == VerifyStep.Reading || s == VerifyStep.Sending;
            sending.SetVisible(waiting);
            SetSpinning(waiting && Nav?.Current == this);
            if (waiting)
            {
                sendingTitle.text = s == VerifyStep.Reading ? "계기판 숫자를 읽고 있어요" : "기록을 인증하고 있어요";
                sendingLead.text = "잠시만 기다려 주세요";
            }
            bool showRead = s == VerifyStep.ReadConfirm;
            read.SetVisible(showRead);
            var photoBox = showRead ? readPhotoBox : confirmPhotoBox;
            if (photo.parent != photoBox) photoBox.Add(photo);
            if (showRead)
            {
                var c = flow.Read;
                readDistance.text = c?.DistanceM == null ? "-" : FormatKm(c.DistanceM.Value);
                readTime.text = c?.DurationS == null ? "-" : FormatTime(c.DurationS.Value);
            }
            bool isResult = s >= VerifyStep.Verified && s <= VerifyStep.NoCamera;
            result.SetVisible(isResult);
            back.SetVisible(s == VerifyStep.Confirm || s == VerifyStep.NoCamera || flow.CanLeave);
            navTitle.text = s switch
            {
                VerifyStep.Confirm => "촬영 확인",
                VerifyStep.Reading => "인증 중",
                VerifyStep.Sending => "인증 중",
                VerifyStep.ReadConfirm => "읽은 값 확인",
                VerifyStep.Verified => "인증 결과",
                VerifyStep.Mismatch => flow.CanRetake ? "재촬영 필요" : "인증 결과",
                VerifyStep.Unreadable => "재촬영 필요",
                VerifyStep.Unsupported => "인증 불가",
                VerifyStep.TimeOver => "시간 초과",
                VerifyStep.NoCamera => "카메라 권한 거부",
                _ => "계기판 인증",
            };
            // 카메라를 못 엶: 안내(E-02)나 다시 찍기 화면(E-07·08·09)으로 돌아와 문구를 보여 줌
            const string cameraFailed = "카메라를 열지 못했어요. 다시 눌러 주세요.";
            guideError.SetVisible(s == VerifyStep.Guide && (flow.Error == VerifyError.Camera || flow.Error == VerifyError.Retake));
            guideError.text = flow.Error == VerifyError.Retake ? RetakeText : cameraFailed;
            readError.SetVisible(s == VerifyStep.ReadConfirm && flow.Error != VerifyError.None);
            readError.text = SendErrorText(flow.Error);
            resultError.SetVisible(isResult && flow.Error == VerifyError.Camera);
            resultError.text = cameraFailed;
            confirmError.SetVisible(s == VerifyStep.Confirm && flow.Error != VerifyError.None);
            confirmError.text = ReadFailedText;
            if (isResult) RenderResult(s);
            else shownResult = null;
        }

        void SetEnabled(bool on)
        {
            foreach (var b in Root.Query<Button>().ToList()) b.SetEnabled(on);
        }

        void RenderResult(VerifyStep s)
        {
            var r = flow.Result;
            resultBody.Clear();
            resultIcon.ClearClassList();
            resultIcon.AddToClassList("verify-icon");
            resultTitle.EnableInClassList("vf-result-title--big", s == VerifyStep.Verified || s == VerifyStep.NoCamera);
            UpdateChip();
            secondary.SetVisible(true);
            switch (s)
            {
                case VerifyStep.Verified:
                    Head("verify-icon--ok", "인증 완료", "계기판과 센서 기록이 일치해요");
                    resultBody.Add(Stats(r?.Console));
                    Buttons("다음", null);
                    break;
                case VerifyStep.Unreadable:
                    Head("verify-icon--warn", "숫자를 읽지 못했어요", "다시 한번 촬영해 주세요");
                    resultBody.Add(Picture("ui-photo", "vf-glare")); // 반사로 가려진 예시(미리보기 E-07)
                    resultBody.Add(Tips("화면 반사가 없는 각도로 찍어요", "계기판 전체가 프레임 안에 들어오게 해요", "손떨림 없이 가까이에서 찍어요"));
                    Buttons(flow.CanRetake ? $"다시 촬영 (남은 {flow.RetakesLeft}번)" : flow.Saved ? "확인" : "미인증으로 저장",
                            flow.CanRetake ? "미인증으로 저장" : null);
                    break;
                case VerifyStep.Mismatch:
                    // 다시 찍을 수 있으면 아직 미인증이 아님(Figma E-08 제목은 다 쓴 뒤). 문구는 상준 확인
                    if (flow.CanRetake) Head("verify-icon--bad", "기록이 서로 달라요", "계기판을 다시 찍거나 미인증으로 저장할 수 있어요");
                    else Head("verify-icon--bad", "미인증 기록", "계기판과 센서 기록이 달라요");
                    resultBody.Add(Table(r));
                    resultBody.Add(Notice());
                    Buttons("확인", null); // 맞아요 뒤 서버 판정이라 다시 찍기 없음(계획 0045)
                    break;
                case VerifyStep.Unsupported:
                    Head("verify-icon--warn", "이 계기판은\n자동으로 읽을 수 없어요", "아날로그 계기판이거나\n숫자가 표시되지 않는 기종이에요");
                    resultBody.Add(Character());
                    Buttons(flow.CanRetake || !flow.Saved ? "미인증으로 저장" : "확인", flow.CanRetake ? $"다시 촬영 (남은 {flow.RetakesLeft}번)" : null);
                    break;
                case VerifyStep.TimeOver:
                    Head("verify-icon--clock", "촬영 시간이 지났어요", "제한 시간 안에 촬영하지 못해\n미인증 기록으로 저장돼요");
                    Buttons(flow.Saved ? "확인" : "미인증으로 저장", null);
                    break;
                case VerifyStep.NoCamera:
                    Head("verify-icon--camera", "카메라 권한이 필요해요", "계기판을 촬영해야 기록을 인증할 수 있어요\n(갤러리 사진은 사용할 수 없어요)");
                    resultBody.Add(Steps("설정 앱을 열어요", "SCRUN을 선택해요", "카메라를 켜요"));
                    Buttons("설정 열기", "미인증으로 저장");
                    break;
            }
            Animate(s);
        }

        // 결과 단계에 처음 들어올 때만: 상태 그림이 튀어 들어오고(경고·오류는 한 번 흔들림) 둥실, 인증 완료는 글·값이 아래에서 올라옴(미리보기 st3d·rise)
        void Animate(VerifyStep s)
        {
            if (shownResult == s) return;
            shownResult = s;
            if (s == VerifyStep.TimeOver) UiMotion.Float(resultIcon);
            else UiMotion.StatusIn(resultIcon, shake: s != VerifyStep.Verified);
            if (s != VerifyStep.Verified) return;
            UiMotion.Rise(resultTitle);
            UiMotion.Rise(resultLead);
            UiMotion.Rise(resultBody, 450);
            // E-06은 2초 뒤 저절로 다음(E-11, 프로토 verified mount). 그새 "다음"을 눌렀거나 화면을 떠났으면 안 함
            Root.schedule.Execute(AutoNext).ExecuteLater(AutoNextMs);
        }

        internal const long AutoNextMs = 2000;

        internal void AutoNext()
        {
            if (busy || finished || flow.Step != VerifyStep.Verified || Nav?.Current != this) return;
            OnButton(true);
        }

        // 다시 찍기 화면(E-07·08·09)의 남은 시간 칩
        void UpdateChip()
        {
            var s = flow.Shown;
            int? left = flow.SecondsLeft(DateTime.UtcNow);
            chip.SetVisible(flow.CanRetake && left.HasValue && (s == VerifyStep.Unreadable || s == VerifyStep.Mismatch || s == VerifyStep.Unsupported));
            if (left.HasValue) chip.text = $"남은 시간 {left.Value / 60}:{left.Value % 60:00}";
        }

        void Head(string iconClass, string title, string lead)
        {
            resultIcon.AddToClassList(iconClass);
            resultTitle.text = title;
            resultLead.text = lead;
        }

        void Buttons(string top, string bottom)
        {
            primary.text = top;
            secondary.SetVisible(bottom != null);
            if (bottom != null) secondary.text = bottom;
        }

        // E-06: 계기판 거리·시간 카드 두 개
        static VisualElement Stats(RunStatsBody console)
        {
            var row = new VisualElement();
            row.AddToClassList("ui-stats");
            row.AddToClassList("vf-stats");
            var first = Stat("계기판 거리", console == null ? "-" : FormatKm(console.DistanceM));
            first.AddToClassList("ui-stat--first");
            row.Add(first);
            row.Add(Stat("계기판 시간", console == null ? "-" : FormatTime(console.DurationS)));
            return row;
        }

        static VisualElement Stat(string label, string value)
        {
            var card = new VisualElement();
            card.AddToClassList("ui-stat");
            card.Add(UiExtensions.Text(label, "ui-stat-key"));
            card.Add(UiExtensions.Text(value, "ui-stat-value"));
            return card;
        }

        // E-08: 항목·센서 추정·계기판·차이(거리·시간 두 줄. 종료 시각 줄은 뺌 — 계기판에 안 뜸, 11/17 결정)
        static VisualElement Table(VerificationResult r)
        {
            var t = new VisualElement();
            t.AddToClassList("ui-card");
            t.AddToClassList("vf-table");
            t.Add(Row("항목", "센서 추정", "계기판", "차이", "vf-row--head"));
            bool firstRow = true;
            foreach (var c in r?.Comparison ?? new List<ComparisonRow>())
            {
                bool dist = c.Item == "distance";
                string sensorText = dist ? FormatKm((int)c.Sensor) : FormatTime((int)c.Sensor);
                string consoleText = c.Console == null ? "-" : dist ? FormatKm((int)c.Console) : FormatTime((int)c.Console);
                string diff = c.Console == null ? "-" : dist ? FormatKm(Math.Abs((int)c.Console - (int)c.Sensor))
                                                              : FormatDiffSec(Math.Abs((int)c.Console - (int)c.Sensor));
                var row = Row(dist ? "거리" : "시간", sensorText, consoleText, diff, c.Ok ? null : "vf-row--bad");
                if (firstRow) row.AddToClassList("vf-row--first"); // 머리 바로 아래 줄은 구분선 없음(USS에 :first-child가 없음)
                firstRow = false;
                t.Add(row);
            }
            return t;
        }

        static VisualElement Row(string a, string b, string c, string d, string cls)
        {
            var row = new VisualElement();
            row.AddToClassList("vf-row");
            if (cls != null) row.AddToClassList(cls);
            foreach (var s in new[] { a, b, c }) row.Add(UiExtensions.Text(s, "vf-cell"));
            row[0].AddToClassList("vf-cell--item");
            var diff = UiExtensions.Text(d, "vf-cell");
            diff.AddToClassList("vf-cell--diff");
            row.Add(diff);
            return row;
        }

        static VisualElement Notice()
        {
            var box = new VisualElement();
            box.AddToClassList("ui-card");
            box.AddToClassList("ui-card--warn");
            box.AddToClassList("vf-notice");
            var title = UiExtensions.Text("미인증으로 저장하면", "ui-sm-strong");
            title.AddToClassList("ui-cw");
            box.Add(title);
            var text = UiExtensions.Text("기록은 남지만\n주간 목표와 인증 마크에는 반영되지 않아요.", "ui-sm");
            text.AddToClassList("vf-notice-text");
            box.Add(text);
            return box;
        }

        static VisualElement Tips(params string[] lines)
        {
            var box = new VisualElement();
            box.AddToClassList("ui-card");
            box.AddToClassList("vf-tips");
            foreach (var l in lines)
            {
                var row = new VisualElement();
                row.AddToClassList("vf-tip");
                if (box.childCount == 0) row.AddToClassList("vf-tip--first");
                var check = new VisualElement();
                check.AddToClassList("vf-check");
                row.Add(check);
                var text = UiExtensions.Text(l, "ui-sm");
                text.AddToClassList("vf-tip-text");
                row.Add(text);
                box.Add(row);
            }
            return box;
        }

        static VisualElement Steps(params string[] lines)
        {
            var box = new VisualElement();
            box.AddToClassList("ui-card");
            box.AddToClassList("vf-steps");
            for (int i = 0; i < lines.Length; i++)
            {
                var row = new VisualElement();
                row.AddToClassList("vf-step");
                if (i > 0) row.AddToClassList("vf-step--next");
                row.Add(UiExtensions.Text((i + 1).ToString(), "ui-num-badge"));
                var text = UiExtensions.Text(lines[i], "ui-text");
                text.AddToClassList("vf-step-text");
                row.Add(text);
                box.Add(row);
            }
            return box;
        }

        // E-09: 유리 칸 안 갸웃하는 포즈(미리보기 pose_puzzled)
        static VisualElement Character()
        {
            var box = Picture("ui-ill", "vf-ill");
            box.Add(Picture("vf-pose"));
            return box;
        }

        static VisualElement Picture(params string[] classes)
        {
            var el = new VisualElement { pickingMode = PickingMode.Ignore };
            foreach (var c in classes) el.AddToClassList(c);
            return el;
        }

        // 달리기 HUD·결과와 같은 글자(10 m 아래 버림, 로케일과 무관하게 점)
        public static string FormatKm(int meters) => RunSession.DistanceText(meters) + "km";
        public static string FormatTime(int sec) => sec >= 3600 ? $"{sec / 3600}:{sec / 60 % 60:00}:{sec % 60:00}" : $"{sec / 60}:{sec % 60:00}";
        static string FormatDiffSec(int sec) => sec < 60 ? sec + "초" : FormatTime(sec);
    }
}
