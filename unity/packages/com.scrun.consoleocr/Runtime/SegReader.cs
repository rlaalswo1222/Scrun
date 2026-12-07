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
        // seg.drop_ghosts(12/08): 꺼진 자리 "8"·켜진 숫자 안의 가짜 숫자 거르기. 값은 seg.py와 같게
        internal const double GhostRatio = 0.4;     // GHOST_RATIO
        internal const double GhostMinTop = 60.0;   // GHOST_MIN_TOP
        const float OverlapX = 0.5f;                // OVERLAP_X(넘파이 2는 파이썬 float × float32 = float32)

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

        // seg._chroma95: 상자(반올림해 그림 안으로 자름) 안 채도(가장 밝은 채널 − 가장 어두운 채널)의 95번째 백분위
        internal static double Chroma95(Mat8 img, float x0f, float y0f, float x1f, float y1f)
        {
            int x0 = Math.Max(0, (int)Math.Round((double)x0f, MidpointRounding.ToEven));
            int y0 = Math.Max(0, (int)Math.Round((double)y0f, MidpointRounding.ToEven));
            int x1 = Math.Min(img.W, (int)Math.Round((double)x1f, MidpointRounding.ToEven));
            int y1 = Math.Min(img.H, (int)Math.Round((double)y1f, MidpointRounding.ToEven));
            if (x1 <= x0 || y1 <= y0) return 0.0;
            var v = new int[(x1 - x0) * (y1 - y0)];
            int n = 0;
            for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                {
                    int o = (y * img.W + x) * img.C;
                    int b = img.D[o], g = img.D[o + 1], r = img.D[o + 2];
                    v[n++] = Math.Max(b, Math.Max(g, r)) - Math.Min(b, Math.Min(g, r));
                }
            return Percentile(v, 95);
        }

        // np.percentile(정수 배열, q) 기본(linear): 자리 = (n − 1) × q/100, 두 값 사이를 numpy _lerp와 같은 식으로
        internal static double Percentile(int[] v, double q)
        {
            Array.Sort(v);
            double idx = (v.Length - 1) * (q / 100.0);
            int lo = (int)Math.Floor(idx);
            int hi = Math.Min(lo + 1, v.Length - 1);
            double t = idx - lo;
            double a = v[lo], diff = v[hi] - v[lo];
            return t >= 0.5 ? v[hi] - diff * (1 - t) : a + diff * t;
        }

        // seg.drop_ghosts: 1) 점수 높은 순으로, 숫자 상자가 남긴 숫자와 가로로 자기 폭의 절반 넘게 겹치면 버림(켜진 "0"의
        // 세로 획을 "1"로 한 번 더 읽음) 2) 글자마다 채도를 재 가장 선명한 숫자의 GhostRatio보다 흐리면 버림(꺼진 획이 비친 "8").
        // 가장 선명한 숫자가 GhostMinTop보다 흐리면(흰 LED·LCD) 2는 안 함. 남은 상자는 원래 순서대로
        static List<Det> DropGhosts(List<Det> dets, Mat8 img)
        {
            if (dets.Count == 0) return dets;
            var isDigit = new bool[dets.Count];
            for (int i = 0; i < dets.Count; i++) isDigit[i] = dets[i].Cls != Dot && dets[i].Cls != Colon && dets[i].Cls != Dash;
            var order = new int[dets.Count];
            for (int i = 0; i < order.Length; i++) order[i] = i;
            StableSortDesc(order, i => dets[i].Score);   // np.argsort(-점수, kind="stable")
            var keep = new List<int>();
            foreach (int i in order)
            {
                var d = dets[i];
                bool fake = false;
                if (isDigit[i])
                    foreach (int k in keep)
                    {
                        if (!isDigit[k]) continue;
                        float over = (float)(Math.Min(d.X1, dets[k].X1) - Math.Max(d.X0, dets[k].X0));
                        if (over > (float)(OverlapX * (float)(d.X1 - d.X0))) { fake = true; break; }
                    }
                if (!fake) keep.Add(i);
            }
            var chroma = new Dictionary<int, double>();
            double top = 0.0;
            foreach (int i in keep)
            {
                chroma[i] = Chroma95(img, dets[i].X0, dets[i].Y0, dets[i].X1, dets[i].Y1);
                if (isDigit[i]) top = Math.Max(top, chroma[i]);
            }
            if (top >= GhostMinTop) keep = keep.FindAll(i => chroma[i] >= GhostRatio * top);
            keep.Sort();
            var res = new List<Det>(keep.Count);
            foreach (int i in keep) res.Add(dets[i]);
            return res;
        }

        // OnnxReader.read
        public string Read(Mat8 img) => ReadText(DropGhosts(Detect(img), img));

        // 시험용: 상자(x0, y0, x1, y1, 점수, 분류 번호)로 read_text(drop_ghosts(…)) — 서버 tests/test_console_seg.py와 같은 경우
        internal static string ReadBoxes(float[][] boxes, Mat8 img, bool dropGhosts = true)
        {
            var dets = new List<Det>(boxes.Length);
            foreach (var b in boxes) dets.Add(new Det { X0 = b[0], Y0 = b[1], X1 = b[2], Y1 = b[3], Score = b[4], Cls = (int)b[5] });
            return ReadText(dropGhosts ? DropGhosts(dets, img) : dets);
        }

        internal static int ClassOf(string c) => Array.IndexOf(Classes, c);
    }
}
