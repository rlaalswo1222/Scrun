using System;
using System.Collections.Generic;

namespace Scrun.ConsoleOcr
{
    // backend/app/console_ocr/seg.py: 7세그먼트 칸 하나 읽기(YOLOX-Nano). 입력은 학습과 같은 letterbox(가로 320 × 세로 160,
    // 회색 114, BGR 0–255). 출력 [1, N, 5 + 13] → 점수 = 물체 × 분류 → 겹침 정리(cv2.dnn.NMSBoxes) → read_text 규칙.
    internal sealed class SegReader
    {
        static readonly string[] Classes = { "0", "1", "2", "3", "4", "5", "6", "7", "8", "9", "-", ".", ":" };
        const int Dash = 10, Dot = 11, Colon = 12;
        internal const int InH = 160, InW = 320;
        const float ReadConf = 0.4f;   // READ_CONF(파이썬 0.4를 float32 배열과 비교 → 0.4f)
        const float NmsIou = 0.5f;

        readonly ModelRunner model;

        public SegReader(ModelRunner model) { this.model = model; }

        // seg.letterbox (흔들기 없음)
        static Mat8 Letterbox(Mat8 img, out double r, out int ox, out int oy)
        {
            int h = img.H, w = img.W;
            r = Math.Min((double)InH / h, (double)InW / w);
            int nh = Math.Max(1, (int)Math.Round(h * r, MidpointRounding.ToEven));
            int nw = Math.Max(1, (int)Math.Round(w * r, MidpointRounding.ToEven));
            var canvas = new Mat8(InW, InH, 3);
            for (int i = 0; i < canvas.D.Length; i++) canvas.D[i] = 114;
            oy = (InH - nh) / 2;
            ox = (InW - nw) / 2;
            var resized = ImageOps.Resize(img, nw, nh, r < 1 ? Interp.Area : Interp.Linear);
            for (int y = 0; y < nh; y++)
                Buffer.BlockCopy(resized.D, y * nw * 3, canvas.D, ((oy + y) * InW + ox) * 3, nw * 3);
            return canvas;
        }

        struct Det { public float X0, Y0, X1, Y1, Score; public int Cls; }

        // OnnxReader.detect(conf=READ_CONF): 원래 그림 좌표 상자
        List<Det> Detect(Mat8 img)
        {
            var canvas = Letterbox(img, out double r, out int ox, out int oy);
            int plane = InH * InW;
            var x = new float[3 * plane];
            for (int i = 0; i < plane; i++)
                for (int c = 0; c < 3; c++) x[c * plane + i] = canvas.D[i * 3 + c];
            var o = model.Run(new[] { 1, 3, InH, InW }, x, out var shape);
            int n = shape[1], d = shape[2];
            var cand = new List<Det>();
            for (int a = 0; a < n; a++)
            {
                int off = a * d, cls = 0;
                float best = o[off + 5];
                for (int c = 1; c < d - 5; c++)
                    if (o[off + 5 + c] > best) { best = o[off + 5 + c]; cls = c; }
                float score = (float)(o[off + 4] * best);
                if (!(score >= ReadConf)) continue;
                float cx = o[off], cy = o[off + 1], bw = o[off + 2], bh = o[off + 3];
                cand.Add(new Det
                {
                    X0 = (float)(cx - (float)(bw / 2f)), Y0 = (float)(cy - (float)(bh / 2f)),
                    X1 = (float)(cx + (float)(bw / 2f)), Y1 = (float)(cy + (float)(bh / 2f)),
                    Score = score, Cls = cls,
                });
            }
            // cv2.dnn.NMSBoxes(xywh, 점수, 0.4, 0.5): 점수 > 문턱(엄격), 점수 내림차순 안정 정렬, IoU ≤ 0.5면 남김(분류 상관없이)
            var order = new List<int>();
            for (int i = 0; i < cand.Count; i++) if (cand[i].Score > ReadConf) order.Add(i);
            var sorted = new int[order.Count];
            order.CopyTo(sorted);
            StableSortDesc(sorted, i => cand[i].Score);
            var keep = new List<int>();
            foreach (int idx in sorted)
            {
                bool ok = true;
                for (int k = 0; k < keep.Count && ok; k++)
                    ok = Overlap(cand[idx], cand[keep[k]]) <= NmsIou;
                if (ok) keep.Add(idx);
            }
            float rf = (float)r;
            var res = new List<Det>(keep.Count);
            foreach (int idx in keep)
            {
                var b = cand[idx];
                res.Add(new Det
                {
                    X0 = (float)((float)(b.X0 - ox) / rf), Y0 = (float)((float)(b.Y0 - oy) / rf),
                    X1 = (float)((float)(b.X1 - ox) / rf), Y1 = (float)((float)(b.Y1 - oy) / rf),
                    Score = b.Score, Cls = b.Cls,
                });
            }
            return res;
        }

        static void StableSortDesc(int[] a, Func<int, float> key)
        {
            for (int i = 1; i < a.Length; i++)
            {
                int t = a[i];
                int j = i - 1;
                while (j >= 0 && key(a[j]) < key(t)) { a[j + 1] = a[j]; j--; }
                a[j + 1] = t;
            }
        }

        // dnn rectOverlap(Rect2d): 1 − (float)jaccardDistance. 상자는 (x, y, 너비, 높이) = float32 값을 double로
        static float Overlap(Det a, Det b)
        {
            double ax = a.X0, ay = a.Y0, aw = (float)(a.X1 - a.X0), ah = (float)(a.Y1 - a.Y0);
            double bx = b.X0, by = b.Y0, bw = (float)(b.X1 - b.X0), bh = (float)(b.Y1 - b.Y0);
            double Aa = aw * ah, Ab = bw * bh;
            double dist;
            if (Aa + Ab <= ImageOps.DblEpsilon) dist = 0.0;
            else
            {
                double x1 = Math.Max(ax, bx), y1 = Math.Max(ay, by);
                double iw = Math.Min(ax + aw, bx + bw) - x1, ih = Math.Min(ay + ah, by + bh) - y1;
                double Aab = iw <= 0 || ih <= 0 ? 0 : iw * ih;
                dist = 1.0 - Aab / (Aa + Ab - Aab);
            }
            return 1f - (float)dist;
        }

        // seg.read_text(nms=False): 숫자 높이·윗줄·밑줄은 숫자 칸으로만, '.'은 아래쪽 40%만, 작은 글자(다른 줄) 버림, 가운데 x 순
        static string ReadText(List<Det> keep)
        {
            if (keep.Count == 0) return "";
            var digits = keep.FindAll(d => d.Cls != Dot && d.Cls != Colon && d.Cls != Dash);
            if (digits.Count > 0)
            {
                float tall = float.MinValue;
                var ys0 = new float[digits.Count];
                var ys1 = new float[digits.Count];
                for (int i = 0; i < digits.Count; i++)
                {
                    tall = Math.Max(tall, (float)(digits[i].Y1 - digits[i].Y0));
                    ys0[i] = digits[i].Y0;
                    ys1[i] = digits[i].Y1;
                }
                float bottom = Median(ys1), top = Median(ys0);
                var ok = new List<Det>();
                foreach (var d in keep)
                {
                    float h = (float)(d.Y1 - d.Y0);
                    if (d.Cls == Dot)
                    {
                        float cy = (float)((float)(d.Y0 + d.Y1) / 2f);
                        if (cy < (float)(top + (float)((float)(bottom - top) * 0.6f))) continue;   // 표시등 점
                    }
                    else if (d.Cls == Colon) { }
                    else if (d.Cls != Dash && h < (float)(tall * 0.6f)) continue;            // 작은 글자(다른 줄)
                    ok.Add(d);
                }
                keep = ok;
            }
            var idx = new int[keep.Count];
            for (int i = 0; i < idx.Length; i++) idx[i] = i;
            var centers = new float[keep.Count];
            for (int i = 0; i < keep.Count; i++) centers[i] = (float)((float)(keep[i].X0 + keep[i].X1) / 2f);
            for (int i = 1; i < idx.Length; i++)   // np.argsort(작은 배열 = 삽입 정렬, 안정)
            {
                int t = idx[i];
                int j = i - 1;
                while (j >= 0 && centers[idx[j]] > centers[t]) { idx[j + 1] = idx[j]; j--; }
                idx[j + 1] = t;
            }
            var sb = new System.Text.StringBuilder();
            foreach (int i in idx) sb.Append(Classes[keep[i].Cls]);
            return sb.ToString();
        }

        // np.median(float32): 가운데 값, 짝수면 두 값 평균(float32)
        static float Median(float[] v)
        {
            var s = (float[])v.Clone();
            Array.Sort(s);
            int n = s.Length;
            return n % 2 == 1 ? s[n / 2] : (float)((float)(s[n / 2 - 1] + s[n / 2]) / 2f);
        }

        // OnnxReader.read
        public string Read(Mat8 img) => ReadText(Detect(img));
    }
}
