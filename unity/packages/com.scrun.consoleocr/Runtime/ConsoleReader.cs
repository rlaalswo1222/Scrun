using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Unity.InferenceEngine;

namespace Scrun.ConsoleOcr
{
    // 계기판 사진 → 거리·시간(서버 backend/app/console_ocr와 같은 결과를 내도록 옮김, 계획 0089 3단계·ADR-0016).
    // 모델 셋: PP-OCRv5 글자 찾기(ch_PP-OCRv5_det_mobile), 한국어 인식(korean_PP-OCRv5_rec_mobile), 우리 YOLOX 7세그먼트.
    // recKeys: 인식 모델 ONNX 메타데이터 "character"(Unity 추론 패키지는 메타데이터를 안 읽어 따로 넣음,
    // 패키지 Data/korean_PP-OCRv5_rec_mobile_keys.txt). 앱은 모델 셋·사전을 ConsoleOcrModels 하나로 넘긴다.
    // 한 객체는 한 번에 한 읽기만(Read·ReadAsync·Warmup을 겹쳐 부르지 않음).
    public sealed class ConsoleReader : IDisposable
    {
        public const string PackageVersion = "0.2.0";   // package.json version과 같게(서버로 보내는 modelVersion에 들어감)
        const int AgreeStop = 2;   // pool.AGREE_STOP: 같은 값으로 읽힌 사진이 이만큼이면 나머지는 안 읽음

        readonly ModelRunner det, rec, seg;
        readonly RapidOcr ocr;
        readonly SegReader segReader;
        readonly bool preferSeg;
        bool disposed;

        public ConsoleReader(ModelAsset detModel, ModelAsset recModel, ModelAsset segModel, string recKeys,
                             BackendType backend = BackendType.CPU, bool preferSeg = true, int detSide = FieldRules.DetSide)
        {
            if (string.IsNullOrEmpty(recKeys)) throw new ArgumentException("인식 사전(recKeys)이 비었음");
            // ONNX 메타데이터를 splitlines()한 목록을 줄마다 저장한 파일. 끝 줄바꿈·윈도 줄바꿈은 무시
            var keys = recKeys.Replace("\r\n", "\n").TrimEnd('\n').Split('\n');
            try
            {
                det = new ModelRunner(detModel, backend, "det");
                rec = new ModelRunner(recModel, backend, "rec");
                seg = new ModelRunner(segModel, backend, "yolox");
            }
            catch
            {
                Dispose();
                throw;
            }
            ocr = new RapidOcr(det, rec, keys, detSide);
            segReader = new SegReader(seg);
            this.preferSeg = preferSeg;
        }

        internal List<OcrLine> LastLines;   // 마지막 사진의 RapidOCR 출력(시험용)

        // 모델 입력을 바깥으로(서버 입력과 비교하는 시험용)
        internal void SetInputTap(Action<string, int[], float[]> tap)
        {
            det.OnInput = tap;
            rec.OnInput = tap;
            seg.OnInput = tap;
        }

        public ConsoleReader(ConsoleOcrModels models, BackendType backend = BackendType.CPU)
            : this(Need(models).Det, models.Rec, models.Seg, models.RecKeys != null ? models.RecKeys.text : null, backend) { }

        static ConsoleOcrModels Need(ConsoleOcrModels m) => m != null ? m : throw new ArgumentNullException(nameof(m));

        // 앞뒤 처리는 백그라운드 스레드에서, 모델은 mainThread(Unity 메인 스레드의 SynchronizationContext)에서 돌린다
        // (ModelRunner 설명). 메인 스레드는 모델 한 번에 Schedule·결과 복사만큼만 막힘 → 읽는 동안 화면이 움직임.
        // 메인 스레드에서 불러야 하고(await 뒤 결과도 메인으로), 메인 스레드를 막고 기다리면(.Result) 서로 기다려 멈춘다
        public Task<ConsoleReadResult> ReadAsync(IReadOnlyList<Image> photos, SynchronizationContext mainThread) =>
            OffMain(mainThread, () => Read(photos));

        // 첫 읽기 준비(모델마다 한 번씩 작은 입력으로 돌림: Burst 작업·버퍼 준비). 인증 화면에 들어올 때 미리.
        // 인식 사전과 인식 모델 출력 칸 수가 맞는지도 여기서 본다(안 맞으면 InvalidOperationException)
        public Task WarmupAsync(SynchronizationContext mainThread) => OffMain(mainThread, () => { Warmup(); return 0; });

        public void Warmup()
        {
            ThrowIfDisposed();
            det.Run(new[] { 1, 3, 64, 64 }, new float[3 * 64 * 64], out _);
            var p = rec.Run(new[] { 1, 3, 48, 320 }, new float[3 * 48 * 320], out var shape);
            ocr.CheckKeys(shape);
            seg.Run(new[] { 1, 3, SegReader.InH, SegReader.InW }, new float[3 * SegReader.InH * SegReader.InW], out _);
        }

        Task<T> OffMain<T>(SynchronizationContext mainThread, Func<T> work)
        {
            if (mainThread == null) throw new ArgumentNullException(nameof(mainThread));
            ThrowIfDisposed();
            return Task.Run(() =>
            {
                SetMain(mainThread);
                try
                {
                    return work();
                }
                catch (AggregateException e) when (e.InnerExceptions.Count == 1)
                {
                    throw e.InnerException;   // 메인 스레드에서 난 모델 오류를 그대로
                }
                finally
                {
                    SetMain(null);
                }
            });
        }

        void SetMain(SynchronizationContext main) => det.Main = rec.Main = seg.Main = main;

        void ThrowIfDisposed()
        {
            if (disposed) throw new ObjectDisposedException(nameof(ConsoleReader));
        }

        // 사진 묶음(앱이 0 EV를 먼저) → 한 결과. pool.read_job + core.ocr.combine 그대로:
        // 같은 값 두 장이면 멈춤, 읽힌 값이 갈리면 멈춤, 읽힌 사진 값이 모두 같을 때만 READ. null·5천만 픽셀 넘는 사진은 "못 엶"
        public ConsoleReadResult Read(IReadOnlyList<Image> photos)
        {
            ThrowIfDisposed();
            var res = new ConsoleReadResult();
            var agree = new Dictionary<(int, int), int>();
            for (int i = 0; i < photos.Count; i++)
            {
                var img = photos[i];
                if (img == null || img.TooLarge)
                {
                    res.Photos.Add(null);
                    continue;
                }
                PhotoRead r;
                try
                {
                    r = ReadPhoto(img);
                }
                catch (Exception e) when (!(e is ObjectDisposedException))
                {
                    r = new PhotoRead { Status = ReadStatus.UNREADABLE, Why = "읽기 오류: " + e.Message, Stats = new ReadStats() };
                }
                res.Photos.Add(r);
                if (r.Status == ReadStatus.READ && i + 1 < photos.Count)
                {
                    var key = (r.DistanceM.Value, r.DurationS.Value);
                    agree[key] = agree.TryGetValue(key, out int k) ? k + 1 : 1;
                    if (agree.Count > 1) break;           // 값이 갈림 → 남은 사진이 뭐든 다시 찍기
                    if (agree[key] >= AgreeStop) break;   // 같은 값 두 장
                }
            }
            // combine
            var opened = res.Photos.Where(p => p != null).ToList();
            res.Status = ReadStatus.UNREADABLE;
            if (opened.Count == 0)
            {
                res.NoPhotoOpened = true;   // 서버 BadPhoto
                return res;
            }
            var values = new HashSet<(int, int)>(opened.Where(p => p.Status == ReadStatus.READ)
                                                       .Select(p => (p.DistanceM.Value, p.DurationS.Value)));
            if (values.Count == 1)
            {
                var (d, t) = values.First();
                res.Status = ReadStatus.READ;
                res.DistanceM = d;
                res.DurationS = t;
            }
            return res;
        }

        // 사진 한 장(field.ConsoleReader.read)
        public PhotoRead ReadPhoto(Image img)
        {
            ThrowIfDisposed();
            if (img == null || img.TooLarge)
                return new PhotoRead { Status = ReadStatus.UNREADABLE, Why = "사진을 열 수 없음", Stats = new ReadStats() };
            var total = Stopwatch.StartNew();
            var stats = new ReadStats();
            det.MainSeconds = det.MainMaxSeconds = rec.MainSeconds = rec.MainMaxSeconds = seg.MainSeconds = seg.MainMaxSeconds = 0;
            List<Region> regs;
            try
            {
                regs = Regions(img.Mat, stats);
            }
            catch (ExtremeRatioException e)
            {
                // 극단 비율 사진(긴 변 2000으로 줄이면 한 변이 0, RapidOCR ResizeImgError) → 다시 찍기(리뷰).
                // 서버는 이때 그 장을 못 읽은 것으로 넘김(읽기 프로세스 오류) — 폰은 READ가 아니면 다시 찍으므로 결과가 같음
                return new PhotoRead { Status = ReadStatus.UNREADABLE, Why = e.Message, Stats = stats };
            }
            var nums = regs.Where(r => !string.IsNullOrEmpty(r.Number)).ToList();
            var labels = regs.Where(r => !string.IsNullOrEmpty(r.Kind) && string.IsNullOrEmpty(r.Number)).ToList();
            foreach (var r in nums)   // "3.12 km"처럼 단위가 붙은 숫자는 그 단위로
                if (r.Kind != null) { r.Name = r.Kind; r.How = "label"; }
            FieldRules.Pair(labels, nums.Where(r => string.IsNullOrEmpty(r.Name)).ToList());
            PhotoRead result;
            if (regs.Any(r => !string.IsNullOrEmpty(r.Kind)))   // 라벨이 있는 계기판은 라벨로만
                result = FieldRules.Decide(regs);
            else
            {
                foreach (var r in nums)   // 라벨이 하나도 없으면 형식 규칙(A)
                {
                    if (!string.IsNullOrEmpty(r.Name)) continue;
                    if (r.Number.Contains(":")) { r.Name = "time"; r.How = "rule"; }
                    else if (System.Text.RegularExpressions.Regex.IsMatch(r.Number, @"\A\d{1,3}\.\d\d\z")) { r.Name = "distance"; r.How = "rule"; }
                }
                result = FieldRules.Decide(regs);
            }
            stats.TotalSeconds = total.Elapsed.TotalSeconds;
            stats.MainSeconds = det.MainSeconds + rec.MainSeconds + seg.MainSeconds;
            stats.MainMaxSeconds = Math.Max(det.MainMaxSeconds, Math.Max(rec.MainMaxSeconds, seg.MainMaxSeconds));
            result.Stats = stats;
            return result;
        }

        // field.ConsoleReader.regions
        List<Region> Regions(Mat8 img, ReadStats stats)
        {
            var lines = ocr.Run(img);
            LastLines = lines;
            stats.DetSeconds = ocr.DetSeconds;
            stats.RecSeconds = ocr.RecSeconds;
            stats.Boxes = ocr.DetBoxes;
            var regs = new List<Region>(lines.Count);
            foreach (var l in lines)
            {
                var r = new Region(l.Box, l.Text, l.Score);
                r.Kind = FieldRules.LabelKind(r.Rec);
                regs.Add(r);
            }
            regs = FieldRules.MergeSplit(regs);
            var sw = new Stopwatch();
            foreach (var reg in regs)
            {
                string numRec = FieldRules.Number(reg.Rec);
                if (reg.Kind == null && FieldRules.IsWord(reg)) continue;   // 라벨·버튼·로고 낱말
                if (reg.Kind == null || !string.IsNullOrEmpty(numRec))      // 숫자가 보이는 영역만 7세그먼트로 다시 읽음
                {
                    sw.Restart();
                    reg.Seg = segReader.Read(Crop(img, reg));
                    stats.SegSeconds += sw.Elapsed.TotalSeconds;
                    stats.Segs++;
                    string plainRec = PyText.RemoveSpaces(reg.Rec);
                    reg.Agree = reg.Seg.Length > 0 && FieldRules.PlainTimeMatch(reg.Seg) && reg.Seg == plainRec;
                    string numSeg = FieldRules.NumMatch(reg.Seg) || reg.Agree ? reg.Seg : null;
                    var order = preferSeg ? new[] { numSeg, numRec } : new[] { numRec, numSeg };
                    reg.Cands = new List<string>();   // dict.fromkeys: 순서 지키며 중복 빼기
                    foreach (var c in order)
                        if (!string.IsNullOrEmpty(c) && !reg.Cands.Contains(c)) reg.Cands.Add(c);
                    reg.Number = reg.Cands.Count > 0 ? reg.Cands[0] : null;
                }
            }
            return regs;
        }

        // ConsoleReader._crop: 상자 + 숫자 높이 15%(가로는 세 배) 여유, 원본 사진에서
        static Mat8 Crop(Mat8 img, Region reg, double pad = 0.15)
        {
            double x0 = reg.X0, y0 = reg.Y0, x1 = reg.X1, y1 = reg.Y1;
            double h = y1 - y0;
            int cx0 = Math.Max(0, (int)(x0 - h * pad * 3)), cy0 = Math.Max(0, (int)(y0 - h * pad));
            int cx1 = Math.Min(img.W, (int)(x1 + h * pad * 3)), cy1 = Math.Min(img.H, (int)(y1 + h * pad));
            return img.Crop(cx0, cy0, cx1, cy1);
        }

        public void Dispose()
        {
            disposed = true;
            det?.Dispose();
            rec?.Dispose();
            seg?.Dispose();
        }
    }
}
