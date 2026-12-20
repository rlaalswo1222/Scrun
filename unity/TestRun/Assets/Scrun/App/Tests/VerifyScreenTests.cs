using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using NUnit.Framework;
using UnityEngine.UIElements;

namespace Scrun.App.Tests
{
    // 계기판 인증 화면·사진 올리기 조각(계획 0038)
    public class VerifyScreenTests
    {
        [Test]
        public void Uxml_has_every_named_element_and_opens_on_guide()
        {
            var s = new VerifyScreen("run_1", new RunStatsBody { DistanceM = 3000, DurationS = 1000 }, null);
            s.Create(null); // UXML에 이름이 없으면 Q가 바로 예외
            bool Shown(string n) => s.Root.Q(n).style.display != DisplayStyle.None;
            Assert.IsTrue(Shown("guide"));
            foreach (var n in new[] { "leave", "confirm", "sending", "read", "result" }) Assert.IsFalse(Shown(n), n);
            // E-05b(계획 0045) 모양: 지환이 연결할 이름들
            foreach (var n in new[] { "read-photo", "read-distance", "read-time", "read-error", "read-yes", "read-no" }) Assert.IsNotNull(s.Root.Q(n), n);
            Assert.AreEqual("계기판 인증", s.Root.Q<Label>("nav-title").text);
        }

        static ApiException E503(string details) => ApiReasonTests.E503(details);

        // 맞아요 보내기 503은 이유가 무엇이든 같은 사진을 다시 보내라는 한 문구(계획 0077). 서버가 OCR을 기다리지 않아 시간 초과는 없음
        [TestCase("{\"reason\":\"BUSY\"}")]
        [TestCase("{\"reason\":\"DB_BUSY\"}")]
        [TestCase(null)]
        public void Send_503_says_send_again(string details)
        {
            var kind = VerifyScreen.ErrorOf(E503(details));
            Assert.AreEqual(VerifyError.Busy, kind);
            Assert.AreEqual(VerifyScreen.SendBusyText, VerifyScreen.SendErrorText(kind));
            StringAssert.DoesNotContain("찍어", VerifyScreen.SendErrorText(kind)); // 사진 탓이 아님 → 다시 찍기 안내가 아님
        }

        [Test]
        public void Validation_error_means_retake()   // 다른 기록 사진·말이 안 되는 값: 같은 걸 다시 보내도 같음
        {
            var e = new ApiException(ApiFailure.Server, "x", 400, "VALIDATION_ERROR");
            Assert.AreEqual(VerifyError.Retake, VerifyScreen.ErrorOf(e));
            StringAssert.Contains("다시 찍어", VerifyScreen.RetakeText);
        }

        [Test]
        public void Photos_go_zero_ev_first()
        {
            CameraPhoto P(float ev, string path) => new CameraPhoto { ExposureBias = ev, Path = path };
            var order = VerifyPhotos.SendOrder(new[] { P(-3f, "a"), P(0f, "b"), P(-1.5f, "c"), P(0f, "d") });
            CollectionAssert.AreEqual(new[] { "b", "d", "c", "a" }, order.Select(p => p.Path).ToArray());
        }

        [TestCase(3000, "3.00km")]
        [TestCase(3120, "3.12km")]
        [TestCase(520, "0.52km")]
        [TestCase(3129, "3.12km")] // HUD·결과와 같게 10 m 아래 버림
        public void Km(int m, string text) => Assert.AreEqual(text, VerifyScreen.FormatKm(m));

        [Test]
        public void Km_uses_dot_in_comma_locale()
        {
            var saved = System.Globalization.CultureInfo.CurrentCulture;
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
            try { Assert.AreEqual("3.12km", VerifyScreen.FormatKm(3120)); }
            finally { System.Globalization.CultureInfo.CurrentCulture = saved; }
        }

        [Test]
        public void Jpeg_size_is_read_from_header_and_small_photos_pass_untouched()
        {
            var tex = new UnityEngine.Texture2D(64, 48, UnityEngine.TextureFormat.RGB24, false);
            byte[] jpg;
            try { jpg = UnityEngine.ImageConversion.EncodeToJPG(tex, 80); }
            finally { UnityEngine.Object.DestroyImmediate(tex); }
            Assert.AreEqual((64, 48), VerifyPhotos.JpegSize(jpg));
            Assert.AreSame(jpg, VerifyPhotos.Shrink(jpg)); // 긴 변 2048 이하 → 디코딩·재압축 없이 그대로
            Assert.IsNull(VerifyPhotos.JpegSize(new byte[] { 1, 2, 3, 4 }));
            Assert.IsNull(VerifyPhotos.JpegSize(new byte[] { 0xFF, 0xD8, 0xFF, 0xD9 }));
        }

        [Test]
        public void Large_photo_is_shrunk_to_max_side()
        {
            var tex = new UnityEngine.Texture2D(3000, 1500, UnityEngine.TextureFormat.RGB24, false);
            byte[] jpg;
            try { jpg = UnityEngine.ImageConversion.EncodeToJPG(tex, 50); }
            finally { UnityEngine.Object.DestroyImmediate(tex); }
            Assert.AreEqual((VerifyPhotos.MaxSide, VerifyPhotos.MaxSide / 2), VerifyPhotos.JpegSize(VerifyPhotos.Shrink(jpg)));
        }

        [TestCase(1720, "28:40")]
        [TestCase(59, "0:59")]
        [TestCase(3725, "1:02:05")]
        public void Time(int s, string text) => Assert.AreEqual(text, VerifyScreen.FormatTime(s));

        [Test]
        public void File_names_carry_fake_ocr_only_in_editor_choice()
        {
            var sensor = new RunStatsBody { DistanceM = 3000, DurationS = 1000 };
            Assert.AreEqual("console_0_ev0.0.jpg", VerifyPhotos.FileName(0, 0f, sensor, null));
            Assert.AreEqual("console_2_ev-3.0.jpg", VerifyPhotos.FileName(2, -3f, sensor, FakeOcrResult.Match)); // 첫 장만
            Assert.AreEqual("console_0_ev0.0_d3000_t1040.jpg", VerifyPhotos.FileName(0, 0f, sensor, FakeOcrResult.Match));
            Assert.AreEqual("console_0_ev0.0_d3900_t1040.jpg", VerifyPhotos.FileName(0, 0f, sensor, FakeOcrResult.Mismatch));
            Assert.AreEqual("console_0_ev0.0_blur.jpg", VerifyPhotos.FileName(0, 0f, sensor, FakeOcrResult.Unreadable));
            Assert.AreEqual("console_0_ev0.0_unsupported.jpg", VerifyPhotos.FileName(0, 0f, sensor, FakeOcrResult.Unsupported));
        }

        [Test]
        public void Multipart_repeats_field_with_each_file()
        {
            var body = MultipartBody.Files("photos", new List<MultipartBody.FilePart>
            {
                new MultipartBody.FilePart("a.jpg", new byte[] { 0xFF, 0xD8, 0xFF }),
                new MultipartBody.FilePart("b\"\r\n.jpg", new byte[] { 1, 2 }),
            }, "B");
            Assert.AreEqual("multipart/form-data; boundary=B", body.ContentType);
            string text = Encoding.GetEncoding("ISO-8859-1").GetString(body.Bytes);
            Assert.AreEqual(2, text.Split("name=\"photos\"").Length - 1);
            StringAssert.Contains("filename=\"a.jpg\"", text);
            StringAssert.Contains("filename=\"b.jpg\"", text); // 따옴표·줄바꿈은 빠짐
            StringAssert.EndsWith("--B--\r\n", text);
            // 사진 바이트가 그대로 들어감
            var bytes = body.Bytes.ToList();
            int at = text.IndexOf("\r\n\r\n") + 4;
            Assert.AreEqual(new byte[] { 0xFF, 0xD8, 0xFF }, bytes.GetRange(at, 3).ToArray());
        }

        [Test]
        public void Multipart_adds_text_fields_after_files()
        {
            var body = MultipartBody.Files("photos", new List<MultipartBody.FilePart> { new MultipartBody.FilePart("a.jpg", new byte[] { 0xFF, 0xD8 }) },
                                           new[] { new KeyValuePair<string, string>("read", "{\"distanceM\":3120}") }, "B");
            string text = Encoding.UTF8.GetString(body.Bytes);
            StringAssert.Contains("Content-Disposition: form-data; name=\"read\"\r\nContent-Type: text/plain; charset=utf-8\r\n\r\n{\"distanceM\":3120}\r\n--B--\r\n", text);
            Assert.Less(text.IndexOf("name=\"photos\""), text.IndexOf("name=\"read\""));
        }

        [Test]
        public void Device_upload_sends_photos_and_read_json()
        {
            var http = new FakeHttp();
            http.Handler = r => FakeHttp.Ok("{\"status\":\"VERIFIED\",\"reason\":null,\"console\":{\"distanceM\":3120,\"durationS\":1720}," +
                                            "\"sensor\":{\"distanceM\":3000,\"durationS\":1700},\"comparison\":[],\"rewards\":null}");
            var session = new Session(new MemorySecureStore());
            session.SetTokens("acc", "ref");
            var api = new RunsApi(new ApiClient(http, session, () => "http://x"));
            var read = new DeviceReadBody
            {
                DistanceM = 3120, DurationS = 1720, AppVersion = "0.9.0", ModelVersion = "m1",
                Attempts = new List<DeviceAttempt>
                {
                    new DeviceAttempt { Answer = DeviceAttempt.Unreadable },
                    new DeviceAttempt { DistanceM = 3900, DurationS = 1720, Answer = DeviceAttempt.Wrong },
                },
            };
            var saved = SynchronizationContext.Current; // await 뒤가 같은 줄에서 이어지게(ApiClientTests와 같게)
            SynchronizationContext.SetSynchronizationContext(null);
            VerificationResult r;
            try
            {
                r = api.VerifyDeviceAsync("run_1", new List<MultipartBody.FilePart> { new MultipartBody.FilePart("a.jpg", new byte[] { 0xFF, 0xD8 }) }, read)
                       .GetAwaiter().GetResult();
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(saved);
            }
            var sent = http.Sent.Single();
            Assert.AreEqual("http://x/v1/runs/run_1/verification/device", sent.Url);
            StringAssert.StartsWith("multipart/form-data; boundary=", sent.ContentType);
            Assert.AreEqual("Bearer acc", sent.Headers["Authorization"]);
            Assert.AreEqual(RunsApi.PhotoUploadTimeoutSeconds, sent.TimeoutSeconds);
            string text = Encoding.UTF8.GetString(sent.RawBody);
            // 서버 DeviceRead 모양(camelCase, 못 읽은 시도는 값 칸 없음)
            StringAssert.Contains("{\"distanceM\":3120,\"durationS\":1720,\"attempts\":[{\"answer\":\"UNREADABLE\"}," +
                                  "{\"distanceM\":3900,\"durationS\":1720,\"answer\":\"WRONG\"}],\"appVersion\":\"0.9.0\",\"modelVersion\":\"m1\"}", text);
            Assert.AreEqual((VerifyStatus.Verified, 3120), (r.Status, r.Console.DistanceM));
        }

        [Test]
        public void Skip_sends_reason_and_attempts()
        {
            var http = new FakeHttp();
            http.Handler = r => FakeHttp.Ok("{\"status\":\"UNVERIFIED\",\"reason\":\"UNSUPPORTED_CONSOLE\",\"sensor\":{\"distanceM\":3000,\"durationS\":1700},\"comparison\":[]}");
            var session = new Session(new MemorySecureStore());
            session.SetTokens("acc", "ref");
            var api = new RunsApi(new ApiClient(http, session, () => "http://x"));
            var saved = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            try
            {
                api.SaveUnverifiedAsync("run_1", "RETAKE_GIVEN_UP", new[] { new DeviceAttempt { Answer = DeviceAttempt.Unsupported } })
                   .GetAwaiter().GetResult();
                api.SaveUnverifiedAsync("run_1", "SKIPPED").GetAwaiter().GetResult();
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(saved);
            }
            Assert.AreEqual("{\"reason\":\"RETAKE_GIVEN_UP\",\"attempts\":[{\"answer\":\"UNSUPPORTED\"}]}", http.Sent[0].Body);
            Assert.AreEqual("{\"reason\":\"SKIPPED\",\"attempts\":[]}", http.Sent[1].Body);
        }

        // ---- 폰 읽기(계획 0089) ----
        [Test]
        public void Fake_phone_reader_reads_file_names_like_server_fake_ocr()
        {
            MultipartBody.FilePart P(string n) => new MultipartBody.FilePart(n, new byte[] { 0xFF, 0xD8 });
            var r = FakePhoneReader.ReadNames(new[] { P("console_0_ev0.0_d3120_t1080.jpg"), P("console_1_ev-1.5.jpg") });
            Assert.AreEqual((PhoneReadStatus.Read, 3120, 1080), (r.Status, r.DistanceM.Value, r.DurationS.Value));
            Assert.AreEqual(PhoneReadStatus.Unsupported, FakePhoneReader.ReadNames(new[] { P("console_0_ev0.0_unsupported.jpg") }).Status);
            Assert.AreEqual(PhoneReadStatus.Unreadable, FakePhoneReader.ReadNames(new[] { P("console_0_ev0.0_blur.jpg") }).Status);
            // 가짜 카메라 이름 규칙과 맞물림
            var sensor = new RunStatsBody { DistanceM = 3000, DurationS = 1000 };
            var named = FakePhoneReader.ReadNames(new[] { P(VerifyPhotos.FileName(0, 0f, sensor, FakeOcrResult.Mismatch)) });
            Assert.AreEqual((3900, 1040), (named.DistanceM.Value, named.DurationS.Value));
        }

        // EXIF 방향 태그가 있는 JPEG(Swift가 세우기에 실패한 경우 등)는 서버 cv2.imdecode처럼 돌려서 읽음
        [TestCase(1, 3, 2, new byte[] { 1, 2, 3, 4, 5, 6 })]
        [TestCase(2, 3, 2, new byte[] { 3, 2, 1, 6, 5, 4 })]
        [TestCase(3, 3, 2, new byte[] { 6, 5, 4, 3, 2, 1 })]
        [TestCase(4, 3, 2, new byte[] { 4, 5, 6, 1, 2, 3 })]
        [TestCase(5, 2, 3, new byte[] { 1, 4, 2, 5, 3, 6 })]
        [TestCase(6, 2, 3, new byte[] { 4, 1, 5, 2, 6, 3 })]
        [TestCase(7, 2, 3, new byte[] { 6, 3, 5, 2, 4, 1 })]
        [TestCase(8, 2, 3, new byte[] { 3, 6, 2, 5, 1, 4 })]
        public void Exif_orientation_turns_pixels_like_opencv(int o, int w, int h, byte[] expected)
        {
            // 3×2 그림(위 줄 1 2 3, 아래 줄 4 5 6), 한 픽셀 RGBA의 R에 번호
            var src = new byte[6 * 4];
            for (int i = 0; i < 6; i++) src[i * 4] = (byte)(i + 1);
            var (d, ow, oh) = ConsolePhoto.Orient(src, 3, 2, o);
            Assert.AreEqual((w, h), (ow, oh));
            CollectionAssert.AreEqual(expected, Enumerable.Range(0, 6).Select(i => d[i * 4]).ToArray());
        }

        [Test]
        public void Exif_orientation_is_read_from_app1_and_missing_means_upright()
        {
            byte[] Jpeg(bool little, int orientation)
            {
                var tiff = little
                    ? new byte[] { (byte)'I', (byte)'I', 42, 0, 8, 0, 0, 0, 1, 0, 0x12, 0x01, 3, 0, 1, 0, 0, 0, (byte)orientation, 0, 0, 0, 0, 0, 0, 0 }
                    : new byte[] { (byte)'M', (byte)'M', 0, 42, 0, 0, 0, 8, 0, 1, 0x01, 0x12, 0, 3, 0, 0, 0, 1, 0, (byte)orientation, 0, 0, 0, 0, 0, 0 };
                var app1 = new List<byte> { 0xFF, 0xE1 };
                int len = 2 + 6 + tiff.Length;
                app1.Add((byte)(len >> 8));
                app1.Add((byte)len);
                app1.AddRange(Encoding.ASCII.GetBytes("Exif"));
                app1.AddRange(new byte[] { 0, 0 });
                app1.AddRange(tiff);
                return new byte[] { 0xFF, 0xD8 }.Concat(app1).Concat(new byte[] { 0xFF, 0xDA, 0, 2, 0xFF, 0xD9 }).ToArray();
            }
            Assert.AreEqual(6, ConsolePhoto.ExifOrientation(Jpeg(true, 6)));
            Assert.AreEqual(8, ConsolePhoto.ExifOrientation(Jpeg(false, 8)));
            Assert.AreEqual(1, ConsolePhoto.ExifOrientation(new byte[] { 0xFF, 0xD8, 0xFF, 0xDA, 0, 2 }));
            Assert.AreEqual(1, ConsolePhoto.ExifOrientation(new byte[] { 1, 2, 3 }));
            // Unity가 만든 JPEG(앱이 줄여 다시 쓴 사진)엔 방향 태그가 없음
            var tex = new UnityEngine.Texture2D(8, 4, UnityEngine.TextureFormat.RGB24, false);
            try { Assert.AreEqual(1, ConsolePhoto.ExifOrientation(UnityEngine.ImageConversion.EncodeToJPG(tex, 80))); }
            finally { UnityEngine.Object.DestroyImmediate(tex); }
        }

        [Test]
        public void Decode_keeps_size_and_top_row_first()
        {
            var tex = new UnityEngine.Texture2D(16, 8, UnityEngine.TextureFormat.RGB24, false);
            byte[] png;
            try
            {
                var px = new UnityEngine.Color32[16 * 8];
                for (int i = 0; i < px.Length; i++) px[i] = i < 16 ? new UnityEngine.Color32(255, 0, 0, 255) : new UnityEngine.Color32(0, 0, 255, 255);
                tex.SetPixels32(px); // Texture2D는 아래 줄부터 → 첫 줄(빨강)이 그림 맨 아래
                tex.Apply();
                png = UnityEngine.ImageConversion.EncodeToPNG(tex);
            }
            finally { UnityEngine.Object.DestroyImmediate(tex); }
            var img = ConsolePhoto.Decode(png);
            Assert.AreEqual((16, 8), (img.Width, img.Height));
            Assert.IsNull(ConsolePhoto.Decode(new byte[] { 1, 2, 3 }));
        }
    }
}
