using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Scrun.ConsoleOcr;
using Unity.InferenceEngine;
using UnityEngine;
using Debug = UnityEngine.Debug;
using OcrImage = Scrun.ConsoleOcr.Image;

namespace Scrun.App
{
    // 폰이 계기판 사진을 읽는다(ADR-0016, 계획 0089). 넣는 것은 서버로 보낼 그 JPEG 바이트(VerifyPhotos.PrepareAsync) —
    // 서버가 같은 바이트를 뒤에서 다시 읽어 대조하므로 입력이 같아야 같은 값이 나온다.
    public interface IPhoneReader : IDisposable
    {
        string ModelVersion { get; }   // 서버로 보내는 modelVersion
        Task PrepareAsync();           // 모델 올리기·예열(인증 화면에 들어올 때 미리). 여러 번 불러도 한 번만
        Task<PhoneRead> ReadAsync(IReadOnlyList<MultipartBody.FilePart> photos);
    }

    public static class PhoneReaders
    {
        // 에디터는 기본이 가짜 읽기(가짜 카메라 사진은 진짜 계기판이 아님). Fake Native 창에서 진짜 읽기로 바꿀 수 있음
        public static IPhoneReader Create() =>
            Application.isEditor && !FakeNative.Config.cameraRealReader ? new FakePhoneReader() : (IPhoneReader)new DevicePhoneReader();
    }

    // 에디터·시험용: 사진 내용은 보지 않고 파일 이름으로 값을 정한다. 서버 가짜 엔진(backend core/ocr.FakeOcr)과 같은 약속이라
    // 뒤 검증(로컬 서버 OCR_ENGINE=fake)도 같은 값을 읽음: `d3120_t1080` → 3120 m·1080초, `unsupported` → 읽을 수 없는 계기판,
    // 그 밖(`blur`·`corrupt` 등) → 못 읽음
    public sealed class FakePhoneReader : IPhoneReader
    {
        static readonly Regex Name = new Regex(@"d(\d{1,6})_t(\d{1,6})");
        readonly int delayMs;

        public FakePhoneReader(int delayMs = 600) => this.delayMs = delayMs;   // "읽는 중" 화면이 보일 만큼

        public string ModelVersion => "fake";

        public Task PrepareAsync() => Task.CompletedTask;

        public async Task<PhoneRead> ReadAsync(IReadOnlyList<MultipartBody.FilePart> photos)
        {
            if (delayMs > 0) await Task.Delay(delayMs);
            return ReadNames(photos);
        }

        public static PhoneRead ReadNames(IReadOnlyList<MultipartBody.FilePart> photos)
        {
            foreach (var p in photos)
            {
                var m = Name.Match(p.FileName ?? "");
                if (m.Success)
                    return new PhoneRead
                    {
                        Status = PhoneReadStatus.Read, DistanceM = int.Parse(m.Groups[1].Value), DurationS = int.Parse(m.Groups[2].Value),
                        PhotosRead = 1,
                    };
            }
            foreach (var p in photos)
                if ((p.FileName ?? "").Contains("unsupported"))
                    return new PhoneRead { Status = PhoneReadStatus.Unsupported, PhotosRead = photos.Count };
            return new PhoneRead { Status = PhoneReadStatus.Unreadable, PhotosRead = photos.Count };
        }

        public void Dispose() { }
    }

    // 진짜 읽기: 패키지 com.scrun.consoleocr(서버와 같은 모델 셋·규칙, CPU 백엔드 — 서버와 같은 값을 확인한 조건).
    // 모델은 저장소에 그대로 넣은 ONNX(Assets/Scrun/App/ConsoleOcr/Models)를 Resources의 ConsoleOcrModels 에셋 하나가
    // 참조한다: 모델·사전을 짝지어 한 번에 넘기고(다른 사전이 섞이지 않게), 화면에 들어올 때 Resources.LoadAsync로
    // 메인 스레드를 덜 막으며 올린다. 모델 파일은 Resources 밖이라 이 에셋을 통해서만 빌드에 들어감.
    // 화면 멈춤: 사진 풀기는 메인 스레드(Texture2D)에서 장마다 프레임을 넘기며, 앞뒤 처리는 백그라운드 스레드, 모델은
    // 메인 스레드에서 Schedule만 하고 비동기로 기다린다(ConsoleReader.ReadAsync). 첫 읽기 준비(Burst·버퍼)는 PrepareAsync의 예열로
    public sealed class DevicePhoneReader : IPhoneReader
    {
        public const string ModelsResource = "ConsoleOcr/ConsoleOcrModels";

        readonly SynchronizationContext main;
        ConsoleReader reader;
        Task prepare;
        int reading;          // 읽는 중이면 Dispose를 읽기 뒤로 미룸
        bool disposed;
        string version = "unknown";

        // 노트북·아이폰 시간 재기(로그·개발 빌드 사진 기록)
        public double LoadSeconds { get; private set; }
        public double WarmupSeconds { get; private set; }

        public DevicePhoneReader()
        {
            main = SynchronizationContext.Current ?? throw new InvalidOperationException("메인 스레드에서 만들어야 함");
        }

        public string ModelVersion => version;

        public Task PrepareAsync() => prepare ??= Prepare();

        async Task Prepare()
        {
            var sw = Stopwatch.StartNew();
            var req = Resources.LoadAsync<ConsoleOcrModels>(ModelsResource);
            while (!req.isDone) await Task.Yield();
            var models = req.asset as ConsoleOcrModels;
            if (models == null || !models.Complete) throw new InvalidOperationException("계기판 읽기 모델 에셋이 없음: " + ModelsResource);
            version = models.Version;
            if (disposed) return;
            reader = new ConsoleReader(models, BackendType.CPU);   // 서버와 같은 값을 확인한 백엔드(계획 0089 2단계)
            LoadSeconds = sw.Elapsed.TotalSeconds;
            sw.Restart();
            reading++;
            try
            {
                await reader.WarmupAsync(main);   // 인식 사전·모델 짝도 여기서 확인
            }
            catch
            {
                reader.Dispose();
                reader = null;
                throw;
            }
            finally
            {
                reading--;
                if (disposed) Free();
            }
            WarmupSeconds = sw.Elapsed.TotalSeconds;
            Debug.Log($"[폰 읽기] 준비 {LoadSeconds:0.00}초 + 예열 {WarmupSeconds:0.00}초 ({version})");
        }

        public async Task<PhoneRead> ReadAsync(IReadOnlyList<MultipartBody.FilePart> photos)
        {
            if (disposed) throw new ObjectDisposedException(nameof(DevicePhoneReader));
            var sw = Stopwatch.StartNew();
            try
            {
                await PrepareAsync();
            }
            catch
            {
                prepare = null; // 다음에 다시 올려 봄(일시적인 실패일 수 있음)
                throw;
            }
            if (disposed) throw new ObjectDisposedException(nameof(DevicePhoneReader));
            reading++;
            try
            {
                double mainMax = 0;
                var images = new List<OcrImage>(photos.Count);
                foreach (var p in photos)
                {
                    var t = Stopwatch.StartNew();
                    images.Add(ConsolePhoto.Decode(p.Data));   // 못 열면 null → 읽기는 "못 엶"
                    mainMax = Math.Max(mainMax, t.Elapsed.TotalSeconds);
                    await Task.Yield();   // 장마다 프레임을 넘김
                }
                var r = await reader.ReadAsync(images, main);
                int read = 0;
                foreach (var ph in r.Photos)
                    if (ph != null)
                    {
                        read++;
                        if (ph.Stats != null) mainMax = Math.Max(mainMax, ph.Stats.MainMaxSeconds);
                    }
                return new PhoneRead
                {
                    Status = r.Status == ReadStatus.READ ? PhoneReadStatus.Read
                           : r.Status == ReadStatus.UNSUPPORTED ? PhoneReadStatus.Unsupported : PhoneReadStatus.Unreadable,
                    DistanceM = r.DistanceM,
                    DurationS = r.DurationS,
                    Seconds = sw.Elapsed.TotalSeconds,
                    MainMaxSeconds = mainMax,
                    PhotosRead = read,
                };
            }
            finally
            {
                reading--;
                if (disposed) Free();
            }
        }

        public void Dispose()
        {
            disposed = true;
            Free();
        }

        void Free()
        {
            if (reading > 0) return; // 읽는 중(백그라운드 스레드가 모델을 쓰는 중) → 끝나면 finally에서
            reader?.Dispose();
            reader = null;
        }
    }

    // 서버로 보내는 JPEG → 읽기 입력. 서버(pool.serve)는 cv2.imdecode(IMREAD_COLOR)라 EXIF 방향 태그를 픽셀에 돌려 놓고,
    // Unity LoadImage는 태그를 안 봄. 아이폰 사진은 Swift(ScrunCamera.upright)가 픽셀을 세우고 메타데이터 없이 다시 써서 태그가
    // 없음(= 1). 그래도 태그가 있는 JPEG(세우기 실패로 원본을 쓴 경우 등)가 오면 서버와 같게 여기서 돌린다.
    // 디코드는 대조 실행기(ParityRunner)와 같은 길(RGBA32 LoadImage → GetPixels32, 아래 줄부터) — 서버 픽셀과 같음을 확인한 길
    public static class ConsolePhoto
    {
        public static OcrImage Decode(byte[] jpeg)
        {
            if (jpeg == null || jpeg.Length == 0) return null;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!tex.LoadImage(jpeg, false)) return null;
                int w = tex.width, h = tex.height;
                if ((long)w * h > OcrImage.MaxPixels) return new OcrImage(Array.Empty<byte>(), w, h); // 서버처럼 "못 엶"(픽셀은 안 꺼냄)
                var px = tex.GetPixels32();
                var rgba = new byte[px.Length * 4];
                for (int i = 0; i < px.Length; i++)
                {
                    rgba[i * 4] = px[i].r;
                    rgba[i * 4 + 1] = px[i].g;
                    rgba[i * 4 + 2] = px[i].b;
                    rgba[i * 4 + 3] = px[i].a;
                }
                int orientation = ExifOrientation(jpeg);
                if (orientation <= 1 || orientation > 8)
                    return new OcrImage(rgba, w, h, Scrun.ConsoleOcr.PixelFormat.Rgba32, bottomUp: true);
                var (data, ow, oh) = Orient(FlipRows(rgba, w, h), w, h, orientation);
                return new OcrImage(data, ow, oh, Scrun.ConsoleOcr.PixelFormat.Rgba32);
            }
            finally
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(tex);
                else UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        // 아래 줄부터(Texture2D) → 위 줄부터
        static byte[] FlipRows(byte[] rgba, int w, int h)
        {
            var d = new byte[rgba.Length];
            int row = w * 4;
            for (int y = 0; y < h; y++) Buffer.BlockCopy(rgba, (h - 1 - y) * row, d, y * row, row);
            return d;
        }

        // EXIF 방향(1–8)대로 세운 그림(위 줄부터 RGBA). OpenCV ExifTransform과 같은 뜻:
        // 2 좌우 뒤집기, 3 180°, 4 위아래 뒤집기, 5 전치, 6 시계 90°, 7 반대 전치, 8 반시계 90°
        public static (byte[] data, int width, int height) Orient(byte[] src, int w, int h, int orientation)
        {
            bool swap = orientation >= 5;
            int ow = swap ? h : w, oh = swap ? w : h;
            var d = new byte[src.Length];
            for (int y = 0; y < oh; y++)
                for (int x = 0; x < ow; x++)
                {
                    int sx, sy;
                    switch (orientation)
                    {
                        case 2: sx = w - 1 - x; sy = y; break;
                        case 3: sx = w - 1 - x; sy = h - 1 - y; break;
                        case 4: sx = x; sy = h - 1 - y; break;
                        case 5: sx = y; sy = x; break;
                        case 6: sx = y; sy = h - 1 - x; break;
                        case 7: sx = w - 1 - y; sy = h - 1 - x; break;
                        case 8: sx = w - 1 - y; sy = x; break;
                        default: sx = x; sy = y; break;
                    }
                    Buffer.BlockCopy(src, (sy * w + sx) * 4, d, (y * ow + x) * 4, 4);
                }
            return (d, ow, oh);
        }

        // JPEG APP1 Exif의 IFD0 방향 태그(0x0112). 없거나 못 읽으면 1
        public static int ExifOrientation(byte[] b)
        {
            if (b == null || b.Length < 4 || b[0] != 0xFF || b[1] != 0xD8) return 1;
            int i = 2;
            while (i + 3 < b.Length)
            {
                if (b[i] != 0xFF) return 1;
                byte marker = b[i + 1];
                if (marker == 0xFF) { i++; continue; }
                if (marker == 0xD8 || marker == 0x01 || (marker >= 0xD0 && marker <= 0xD7)) { i += 2; continue; }
                if (marker == 0xD9 || marker == 0xDA) return 1; // 영상 데이터 전에 Exif가 없음
                int len = (b[i + 2] << 8) | b[i + 3];
                if (len < 2 || i + 2 + len > b.Length) return 1;
                if (marker == 0xE1 && len >= 8 && b[i + 4] == (byte)'E' && b[i + 5] == (byte)'x' && b[i + 6] == (byte)'i' &&
                    b[i + 7] == (byte)'f' && b[i + 8] == 0 && b[i + 9] == 0)
                    return TiffOrientation(b, i + 10, i + 2 + len);
                i += 2 + len;
            }
            return 1;
        }

        static int TiffOrientation(byte[] b, int tiff, int end)
        {
            if (tiff + 8 > end) return 1;
            bool le = b[tiff] == (byte)'I' && b[tiff + 1] == (byte)'I';
            bool be = b[tiff] == (byte)'M' && b[tiff + 1] == (byte)'M';
            if (!le && !be) return 1;
            int U16(int at) => at + 2 > end ? -1 : le ? b[at] | (b[at + 1] << 8) : (b[at] << 8) | b[at + 1];
            long U32(int at) => at + 4 > end ? -1 : le
                ? (long)(b[at] | (b[at + 1] << 8) | (b[at + 2] << 16)) | ((long)b[at + 3] << 24)
                : ((long)b[at] << 24) | (long)((b[at + 1] << 16) | (b[at + 2] << 8) | b[at + 3]);
            long ifd = U32(tiff + 4);
            if (ifd < 8 || tiff + ifd + 2 > end) return 1;
            int at0 = tiff + (int)ifd;
            int n = U16(at0);
            for (int k = 0; k < n; k++)
            {
                int e = at0 + 2 + k * 12;
                if (e + 12 > end) return 1;
                if (U16(e) != 0x0112) continue;
                int v = U16(e + 8);   // SHORT 하나는 값 칸 앞 2바이트
                return v >= 1 && v <= 8 ? v : 1;
            }
            return 1;
        }
    }
}
