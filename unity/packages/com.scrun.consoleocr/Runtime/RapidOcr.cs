using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace Scrun.ConsoleOcr
{
    // RapidOCR ResizeImgError: 긴 변 2000으로 줄이면 한 변이 0이 되는 극단 비율 사진. ConsoleReader가 그 장을 못 읽음으로
    internal sealed class ExtremeRatioException : InvalidOperationException
    {
        public ExtremeRatioException() : base("ResizeImgError: 사진 비율이 너무 극단적임") { }
    }

    // 글자 영역 하나: 원본 사진 좌표 네 점(왼쪽 위부터 시계 방향), 인식 글자·점수
    internal sealed class OcrLine
    {
        public float[] Box;   // x0, y0, x1, y1, x2, y2, x3, y3
        public string Text;
        public double Score;
    }

    // RapidOCR 3.10.0 RapidOCR.__call__ 중 서버(field.ConsoleReader params)가 실제로 타는 길만:
    // preprocess_img → detect_and_crop(위아래 채우기·TextDetector·get_rotate_crop_image) → recognize_txt(use_cls=False)
    // → build_final_output(map_boxes_to_original, 빈 글자 빼기, filter_by_text_score).
    // 설정은 rapidocr/config.yaml + ConsoleReader params(Det 긴 변 960 "max", text_score 0.3).
    internal sealed class RapidOcr
    {
        // Global
        const int MinSideLen = 30, MaxSideLen = 2000, MinHeight = 30;
        const double WidthHeightRatio = 8;
        const double TextScore = 0.3;
        // Det(DBPostProcess)
        const float Thresh = 0.3f;
        const double BoxThresh = 0.5, UnclipRatio = 1.6;
        const int MaxCandidates = 1000, MinSize = 3;
        const int BoxSortYThreshold = 10;   // ch_ppocr_det _BOX_SORT_Y_THRESHOLD
        // Rec
        const int RecH = 48, RecW = 320, RecBatch = 6;

        readonly ModelRunner det, rec;
        readonly int detLimitSide;
        readonly string[] chars;   // CTCLabelDecode.character: "blank" + 사전 + " "

        public double DetSeconds, RecSeconds;
        public int DetBoxes;

        public RapidOcr(ModelRunner det, ModelRunner rec, string[] keys, int detLimitSide)
        {
            this.det = det;
            this.rec = rec;
            this.detLimitSide = detLimitSide;
            chars = new string[keys.Length + 2];
            chars[0] = "blank";
            Array.Copy(keys, 0, chars, 1, keys.Length);
            chars[chars.Length - 1] = " ";
        }

        // 인식 모델 출력 칸 수(마지막 차원)가 "blank" + 사전 + " "와 같은지. 다르면 엉뚱한 글자·범위 밖(리뷰)
        public void CheckKeys(int[] recOutShape)
        {
            int c = recOutShape[recOutShape.Length - 1];
            if (c != chars.Length)
                throw new InvalidOperationException($"인식 사전({chars.Length - 2}자)과 인식 모델 출력({c}칸)이 짝이 안 맞음");
        }

        public List<OcrLine> Run(Mat8 ori)
        {
            DetSeconds = RecSeconds = 0;
            DetBoxes = 0;
            // preprocess_img → resize_image_within_bounds(30, 2000). 짧은 변을 늘리면 비율을 덮어씀(원본 그대로)
            var img = ori;
            double ratioH = 1.0, ratioW = 1.0;
            if (Math.Max(img.H, img.W) > MaxSideLen) img = ReduceMaxSide(img, MaxSideLen, out ratioH, out ratioW);
            if (Math.Min(img.H, img.W) < MinSideLen) img = IncreaseMinSide(img, MinSideLen, out ratioH, out ratioW);

            // apply_vertical_padding: 너무 낮거나(높이 30 이하) 아주 긴(가로 > 세로 × 8) 그림은 위아래 검은 칸
            int padTop = 0;
            if (img.H <= MinHeight || (double)img.W / img.H > WidthHeightRatio)
            {
                int newH = Math.Max((int)(img.W / WidthHeightRatio), MinHeight) * 2;
                padTop = (int)(Math.Abs(newH - img.H) / 2.0);
                img = ImageOps.PadVertical(img, padTop, padTop);
            }

            var sw = Stopwatch.StartNew();
            var boxes = Detect(img);
            DetSeconds = sw.Elapsed.TotalSeconds;
            DetBoxes = boxes.Count;
            var result = new List<OcrLine>();
            if (boxes.Count == 0) return result;   // RapidOCRError("The text detection result is empty") → 빈 결과

            var crops = new List<Mat8>(boxes.Count);
            foreach (var b in boxes) crops.Add(RotateCrop(img, b));
            sw.Restart();
            var recRes = Recognize(crops);
            RecSeconds = sw.Elapsed.TotalSeconds;

            for (int i = 0; i < boxes.Count; i++)
            {
                // map_boxes_to_original: 채운 만큼 빼고 비율을 곱함(float32), 0·가로·세로로 자름
                var b = boxes[i];
                var o = new float[8];
                for (int k = 0; k < 4; k++)
                {
                    float x = b[k * 2], y = (float)(b[k * 2 + 1] - padTop);
                    x = (float)(x * (float)ratioW);   // numpy 2: float32 배열 × 파이썬 float = float32끼리 곱
                    y = (float)(y * (float)ratioH);
                    if (x < 0) x = 0;
                    if (y < 0) y = 0;
                    if (x > ori.W) x = ori.W;
                    if (y > ori.H) y = ori.H;
                    o[k * 2] = x;
                    o[k * 2 + 1] = y;
                }
                var (text, score) = recRes[i];
                if (text.Trim().Length == 0) continue;     // 빈 글자 빼기(v.strip())
                if (score < TextScore) continue;            // filter_by_text_score
                result.Add(new OcrLine { Box = o, Text = text, Score = score });
            }
            return result;
        }

        static int Round32(int v) => (int)(Math.Round(v / 32.0, MidpointRounding.ToEven) * 32);

        // utils/process_img.reduce_max_side
        static Mat8 ReduceMaxSide(Mat8 img, int maxSide, out double ratioH, out double ratioW)
        {
            int h = img.H, w = img.W;
            double ratio = 1.0;
            if (Math.Max(h, w) > maxSide) ratio = h > w ? (double)maxSide / h : (double)maxSide / w;
            int rh = Round32((int)(h * ratio)), rw = Round32((int)(w * ratio));
            if (rw <= 0 || rh <= 0) throw new ExtremeRatioException();
            var r = ImageOps.Resize(img, rw, rh, Interp.Linear);
            ratioH = (double)h / rh;
            ratioW = (double)w / rw;
            return r;
        }

        // utils/process_img.increase_min_side
        static Mat8 IncreaseMinSide(Mat8 img, int minSide, out double ratioH, out double ratioW)
        {
            int h = img.H, w = img.W;
            double ratio = 1.0;
            if (Math.Min(h, w) < minSide) ratio = h < w ? (double)minSide / h : (double)minSide / w;
            int rh = Round32((int)(h * ratio)), rw = Round32((int)(w * ratio));
            if (rw <= 0 || rh <= 0) throw new ExtremeRatioException();
            var r = ImageOps.Resize(img, rw, rh, Interp.Linear);
            ratioH = (double)h / rh;
            ratioW = (double)w / rw;
            return r;
        }

        // ---- ch_ppocr_det.TextDetector ----
        List<float[]> Detect(Mat8 img)
        {
            var boxes = new List<float[]>();
            // DetPreProcess.resize(limit_type "max")
            int h = img.H, w = img.W;
            double ratio = Math.Max(h, w) > detLimitSide ? (h > w ? (double)detLimitSide / h : (double)detLimitSide / w) : 1.0;
            int rh = Round32((int)(h * ratio)), rw = Round32((int)(w * ratio));
            if (rw <= 0 || rh <= 0) return boxes;
            var resized = ImageOps.Resize(img, rw, rh, Interp.Linear);
            // normalize: (x(float32) × (1/255)(float32) − 0.5) / 0.5 — 뺄셈·나눗셈은 numpy에서 float64
            float s = (float)(1.0 / 255.0);
            int plane = rh * rw;
            var x = new float[3 * plane];
            for (int i = 0; i < plane; i++)
                for (int c = 0; c < 3; c++)
                {
                    float t = (float)(resized.D[i * 3 + c] * s);
                    x[c * plane + i] = (float)(((double)t - 0.5) / 0.5);
                }
            var pred = det.Run(new[] { 1, 3, rh, rw }, x, out var shape);
            int ph = shape[2], pw = shape[3];
            boxes.AddRange(DbPostProcess(pred, pw, ph, w, h, out _));
            return SortBoxes(boxes);
        }

        // DBPostProcess.__call__(+ filter_det_res): 확률 지도(pw×ph) → 글자 찾기 입력 그림(w×h) 좌표 상자(정수 값)와 점수
        internal static List<float[]> DbPostProcess(float[] pred, int pw, int ph, int w, int h, out List<double> scores)
        {
            var boxes = new List<float[]>();
            scores = new List<double>();

            // DBPostProcess: 문턱 → 2×2 팽창(왼쪽·위로 한 칸) → 윤곽
            var seg = new byte[ph * pw];
            for (int i = 0; i < ph * pw; i++) seg[i] = pred[i] > Thresh ? (byte)1 : (byte)0;
            var mask = new byte[ph * pw];
            for (int yy = 0; yy < ph; yy++)
                for (int xx = 0; xx < pw; xx++)
                {
                    int v = seg[yy * pw + xx];
                    if (xx > 0) v |= seg[yy * pw + xx - 1];
                    if (yy > 0)
                    {
                        v |= seg[(yy - 1) * pw + xx];
                        if (xx > 0) v |= seg[(yy - 1) * pw + xx - 1];
                    }
                    mask[yy * pw + xx] = (byte)v;
                }
            var contours = Geometry.FindContours(mask, pw, ph, MaxCandidates);
            var scored = new List<(float[] box, double score)>();
            foreach (var contour in contours)
            {
                var pts = Geometry.MiniBox(contour, out float sside);
                if (sside < MinSize) continue;
                double score = Geometry.BoxScoreFast(pred, pw, ph, pts);
                if (BoxThresh > score) continue;
                var expanded = Geometry.Unclip(pts, UnclipRatio);
                var box = Geometry.MiniBox(expanded, out sside);
                if (sside < MinSize + 2) continue;
                var ib = new float[8];
                for (int k = 0; k < 4; k++)
                {
                    float bx = (float)((float)(box[k].X / (float)pw) * (float)w);
                    float by = (float)((float)(box[k].Y / (float)ph) * (float)h);
                    ib[k * 2] = (int)Math.Min(Math.Max(Math.Round((double)bx, MidpointRounding.ToEven), 0), w);
                    ib[k * 2 + 1] = (int)Math.Min(Math.Max(Math.Round((double)by, MidpointRounding.ToEven), 0), h);
                }
                scored.Add((ib, score));
            }
            // filter_det_res: 시계 방향 정렬 → 그림 안으로 자름 → 3픽셀 이하 버림
            foreach (var (b0, sc) in scored)
            {
                var b = OrderClockwise(b0);
                for (int k = 0; k < 4; k++)
                {
                    b[k * 2] = (int)Math.Min(Math.Max(b[k * 2], 0), w - 1);
                    b[k * 2 + 1] = (int)Math.Min(Math.Max(b[k * 2 + 1], 0), h - 1);
                }
                int rw2 = (int)Norm(b[0] - b[2], b[1] - b[3]);
                int rh2 = (int)Norm(b[0] - b[6], b[1] - b[7]);
                if (rw2 <= 3 || rh2 <= 3) continue;
                boxes.Add(b);
                scores.Add(sc);
            }
            return boxes;
        }

        static double Norm(float dx, float dy) => (float)Math.Sqrt((double)dx * dx + (double)dy * dy);

        // DBPostProcess.order_points_clockwise(imutils): x로 정렬(4개라 안정) → 왼쪽 둘·오른쪽 둘을 y로
        static float[] OrderClockwise(float[] p)
        {
            var idx = new[] { 0, 1, 2, 3 };
            StableSort(idx, i => p[i * 2]);
            var left = new[] { idx[0], idx[1] };
            var right = new[] { idx[2], idx[3] };
            StableSort(left, i => p[i * 2 + 1]);
            StableSort(right, i => p[i * 2 + 1]);
            int tl = left[0], bl = left[1], tr = right[0], br = right[1];
            return new[] { p[tl * 2], p[tl * 2 + 1], p[tr * 2], p[tr * 2 + 1], p[br * 2], p[br * 2 + 1], p[bl * 2], p[bl * 2 + 1] };
        }

        static void StableSort(int[] a, Func<int, float> key)
        {
            for (int i = 1; i < a.Length; i++)
            {
                int t = a[i];
                int j = i - 1;
                while (j >= 0 && key(a[j]) > key(t)) { a[j + 1] = a[j]; j--; }
                a[j + 1] = t;
            }
        }

        // TextDetector.sorted_boxes: 왼쪽 위 y로 안정 정렬 → 이웃 y 차가 10 이상이면 다음 줄 → (줄, x)로 안정 정렬
        static List<float[]> SortBoxes(List<float[]> boxes)
        {
            var byY = new List<float[]>(boxes);
            StableSortList(byY, b => b[1]);
            var lineIds = new int[byY.Count];
            for (int i = 1; i < byY.Count; i++)
                lineIds[i] = lineIds[i - 1] + ((float)(byY[i][1] - byY[i - 1][1]) >= BoxSortYThreshold ? 1 : 0);
            var order = new int[byY.Count];
            for (int i = 0; i < order.Length; i++) order[i] = i;
            // lexsort((x, line)): 줄 먼저, 같으면 x, 같으면 원래 순서
            Array.Sort(order, (a, b) =>
            {
                int c = lineIds[a].CompareTo(lineIds[b]);
                if (c != 0) return c;
                c = byY[a][0].CompareTo(byY[b][0]);
                return c != 0 ? c : a.CompareTo(b);
            });
            var res = new List<float[]>(byY.Count);
            foreach (int i in order) res.Add(byY[i]);
            return res;
        }

        static void StableSortList(List<float[]> list, Func<float[], float> key)
        {
            var idx = new int[list.Count];
            for (int i = 0; i < idx.Length; i++) idx[i] = i;
            var copy = list.ToArray();
            Array.Sort(idx, (a, b) =>
            {
                int c = key(copy[a]).CompareTo(key(copy[b]));
                return c != 0 ? c : a.CompareTo(b);
            });
            for (int i = 0; i < idx.Length; i++) list[i] = copy[idx[i]];
        }

        // utils/process_img.get_rotate_crop_image: 네 점 → 곧은 사각형(INTER_CUBIC, BORDER_REPLICATE), 세로로 길면 90° 돌림
        static Mat8 RotateCrop(Mat8 img, float[] p)
        {
            int cw = (int)Math.Max(Norm(p[0] - p[2], p[1] - p[3]), Norm(p[4] - p[6], p[5] - p[7]));
            int ch = (int)Math.Max(Norm(p[0] - p[6], p[1] - p[7]), Norm(p[2] - p[4], p[3] - p[5]));
            var std = new float[] { 0, 0, cw, 0, cw, ch, 0, ch };
            var M = ImageOps.GetPerspectiveTransform(p, std);
            var dst = ImageOps.WarpPerspectiveCubic(img, M ?? new double[] { 1, 0, 0, 0, 1, 0, 0, 0, 1 }, cw, ch);
            if (dst.H * 1.0 / dst.W >= 1.5) dst = ImageOps.Rot90(dst);
            return dst;
        }

        // ---- ch_ppocr_rec.TextRecognizer ----
        // 가로세로비로 정렬 → 6장씩 묶어 묶음 안 가장 긴 비율로 가로를 맞춤(높이 48, 오른쪽 0 채움) → CTC 풀기
        (string, double)[] Recognize(List<Mat8> crops)
        {
            int n = crops.Count;
            var ratios = new double[n];
            for (int i = 0; i < n; i++) ratios[i] = crops[i].W / (double)crops[i].H;
            var indices = new int[n];
            for (int i = 0; i < n; i++) indices[i] = i;
            Array.Sort(indices, (a, b) =>
            {
                int c = ratios[a].CompareTo(ratios[b]);
                return c != 0 ? c : a.CompareTo(b);
            });
            var res = new (string, double)[n];
            for (int i = 0; i < n; i++) res[i] = ("", 0.0);
            for (int beg = 0; beg < n; beg += RecBatch)
            {
                int end = Math.Min(n, beg + RecBatch), cnt = end - beg;
                double maxWh = (double)RecW / RecH;
                for (int ino = beg; ino < end; ino++)
                {
                    var c = crops[indices[ino]];
                    maxWh = Math.Max(maxWh, c.W * 1.0 / c.H);
                }
                int imgW = (int)(RecH * maxWh);
                int plane = RecH * imgW;
                var x = new float[cnt * 3 * plane];   // 0 = 채운 칸
                for (int ino = beg; ino < end; ino++)
                {
                    var c = crops[indices[ino]];
                    double ratio = c.W / (double)c.H;
                    int rwCeil = (int)Math.Ceiling(RecH * ratio);
                    int resizedW = rwCeil > imgW ? imgW : rwCeil;
                    var r = ImageOps.Resize(c, resizedW, RecH, Interp.Linear);
                    int bo = (ino - beg) * 3 * plane;
                    for (int yy = 0; yy < RecH; yy++)
                        for (int xx = 0; xx < resizedW; xx++)
                            for (int ch = 0; ch < 3; ch++)
                            {
                                float v = r.D[(yy * resizedW + xx) * 3 + ch] / 255f;
                                v -= 0.5f;
                                v /= 0.5f;
                                x[bo + ch * plane + yy * imgW + xx] = v;
                            }
                }
                var preds = rec.Run(new[] { cnt, 3, RecH, imgW }, x, out var shape);
                CheckKeys(shape);
                int T = shape[1], C = shape[2];
                for (int b = 0; b < cnt; b++)
                    res[indices[beg + b]] = Decode(preds, b, T, C);
            }
            return res;
        }

        // CTCLabelDecode(remove_duplicate=True): 칸마다 가장 큰 글자, 앞 칸과 같으면·빈칸(0)이면 뺌.
        // 점수 = round(평균(round(확률, 5)), 5), 글자가 없으면 0
        (string, double) Decode(float[] p, int b, int T, int C)
        {
            var sb = new System.Text.StringBuilder();
            double sum = 0;
            int count = 0, prev = -1;
            for (int t = 0; t < T; t++)
            {
                int off = (b * T + t) * C, best = 0;
                float bv = p[off];
                for (int c = 1; c < C; c++)
                    if (p[off + c] > bv) { bv = p[off + c]; best = c; }
                bool keep = (t == 0 || best != prev) && best != 0;
                prev = best;
                if (!keep) continue;
                sb.Append(chars[best]);
                sum += Math.Round((double)bv, 5, MidpointRounding.ToEven);
                count++;
            }
            double score = count == 0 ? 0.0 : Math.Round(sum / count, 5, MidpointRounding.ToEven);
            return (sb.ToString(), score);
        }
    }
}
