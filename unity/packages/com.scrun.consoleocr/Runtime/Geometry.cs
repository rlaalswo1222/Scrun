using System;
using System.Collections.Generic;

namespace Scrun.ConsoleOcr
{
    internal struct PointF
    {
        public float X, Y;
        public PointF(float x, float y) { X = x; Y = y; }
    }

    internal struct RotatedRect
    {
        public PointF Center;
        public float Width, Height, Angle; // Angle: 도
    }

    // 글자 찾기 후처리(DBPostProcess)가 쓰는 OpenCV·pyclipper 도형 계산을 옮긴 것.
    internal static class Geometry
    {
        // ---- cv2.findContours(RETR_LIST, CHAIN_APPROX_SIMPLE) — OpenCV 5.x imgproc/src/contours_new.cpp 옮김 ----
        // 둘레에 0을 한 칸 두르고 왼→오, 위→아래로 훑으며 바깥 경계(0→1)·구멍 경계(1 이상→0)를 따라간다.
        // 점 순서·시작점이 같아야 뒤 볼록 껍질 시작점(→ minAreaRect의 float 오차)까지 같아짐.
        // RETR_LIST 결과 순서는 찾은 순서의 거꾸로(트리에 자식을 앞에 붙임).
        static readonly int[] CdX = { 1, 1, 0, -1, -1, -1, 0, 1 };   // chainCodeDeltas
        static readonly int[] CdY = { 0, -1, -1, -1, 0, 1, 1, 1 };
        const sbyte Mask8Right = unchecked((sbyte)0x80), Mask8New = 0x02;

        public static List<int[]> FindContours(byte[] mask, int w, int h, int maxContours)
        {
            int W2 = w + 2, H2 = h + 2;
            var img = new sbyte[W2 * H2];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (mask[y * w + x] != 0) img[(y + 1) * W2 + x + 1] = 1;
            var found = new List<int[]>();
            int width = W2 - 1, height = H2 - 1;
            int px = 1, py = 1;
            while (true)
            {
                // ContourScanner_::findNext
                int x = px, y = py;
                int prev = img[y * W2 + x - 1];
                bool got = false;
                for (; y < height && !got; y++)
                {
                    int p = 0;
                    for (; x < width; x++)
                    {
                        for (; x < width && (p = img[y * W2 + x]) == prev; x++) { }   // findNextX
                        if (x >= width) break;
                        bool isHole;
                        if (prev == 0 && p == 1) isHole = false;
                        else if (p == 0 && prev >= 1) isHole = true;   // prev가 오른쪽 표시(음수)·0이면 아님
                        else { prev = p; continue; }
                        int sx = x - (isHole ? 1 : 0);
                        found.Add(FetchContour(img, W2, sx, y, isHole));
                        px = x + 1;
                        py = y;
                        got = true;
                        break;
                    }
                    if (got) break;
                    x = 1;
                    prev = 0;
                }
                if (!got) break;
            }
            found.Reverse();
            if (found.Count > maxContours) found.RemoveRange(maxContours, found.Count - maxContours);
            return found;
        }

        // icvFetchContourEx<schar>(nbd = MASK8_NEW, isDirect = false: 방향이 바뀌는 점만)
        static int[] FetchContour(sbyte[] img, int step, int sx, int sy, bool isHole)
        {
            var pts = new List<int>();
            int i0 = sy * step + sx, i1, i3, i4 = 0;
            int ptX = sx - 1, ptY = sy - 1;   // 둘레 한 칸 빼기(offset −1, −1)
            int sEnd = isHole ? 0 : 4, s = sEnd;
            do
            {
                s = (s - 1) & 7;
                i1 = i0 + CdX[s] + CdY[s] * step;
            } while (img[i1] == 0 && s != sEnd);
            if (s == sEnd)
            {
                img[i0] = (sbyte)(Mask8New | Mask8Right);
                return new[] { ptX, ptY };
            }
            i3 = i0;
            int prevS = s ^ 4;
            while (true)
            {
                sEnd = s;
                s = Math.Min(s, 15);
                while (s < 15)
                {
                    ++s;
                    i4 = i3 + CdX[s & 7] + CdY[s & 7] * step;
                    if (img[i4] != 0) break;
                }
                s &= 7;
                if ((uint)(s - 1) < (uint)sEnd) img[i3] = (sbyte)(Mask8New | Mask8Right);
                else if (img[i3] == 1) img[i3] = Mask8New;
                if (s != prevS)
                {
                    pts.Add(ptX);
                    pts.Add(ptY);
                }
                prevS = s;
                ptX += CdX[s];
                ptY += CdY[s];
                if (i4 == i0 && i3 == i1) break;
                i3 = i4;
                s = (s + 4) & 7;
            }
            return pts.ToArray();
        }

        // ---- cv::convexHull(int 점, clockwise=false, returnPoints) — OpenCV 5.x geometry/src/convhull.cpp 옮김 ----
        static int Sign(long v) => v > 0 ? 1 : v < 0 ? -1 : 0;

        // Sklansky_<int, int64>
        static int Sklansky(int[] xy, int[] order, int start, int end, int[] stack, int so, int nsign, int sign2)
        {
            int incr = end > start ? 1 : -1;
            int pprev = start, pcur = pprev + incr, pnext = pcur + incr;
            int stacksize = 3;
            int X(int k) => xy[order[k] * 2];
            int Y(int k) => xy[order[k] * 2 + 1];
            if (start == end || (X(start) == X(end) && Y(start) == Y(end)))
            {
                stack[so] = start;
                return 1;
            }
            stack[so] = pprev;
            stack[so + 1] = pcur;
            stack[so + 2] = pnext;
            end += incr;
            while (pnext != end)
            {
                int cury = Y(pcur), nexty = Y(pnext), by = nexty - cury;
                if (Sign(by) != nsign)
                {
                    long ax = X(pcur) - X(pprev), ay = cury - Y(pprev);
                    long bx = X(pnext) - X(pcur);
                    long convexity = ay * bx - ax * by;
                    if (Sign(convexity) == sign2 && (ax != 0 || ay != 0))
                    {
                        pprev = pcur;
                        pcur = pnext;
                        pnext += incr;
                        stack[so + stacksize] = pnext;
                        stacksize++;
                    }
                    else
                    {
                        if (pprev == start)
                        {
                            pcur = pnext;
                            stack[so + 1] = pcur;
                            pnext += incr;
                            stack[so + 2] = pnext;
                        }
                        else
                        {
                            stack[so + stacksize - 2] = pnext;
                            pcur = pprev;
                            pprev = stack[so + stacksize - 4];
                            stacksize--;
                        }
                    }
                }
                else
                {
                    pnext += incr;
                    stack[so + stacksize - 1] = pnext;
                }
            }
            return --stacksize;
        }

        public static PointF[] ConvexHull(int[] xy)
        {
            int total = xy.Length / 2;
            if (total == 0) return new PointF[0];
            var order = new int[total];   // pointer[]: (x, y, 순번)으로 정렬
            for (int i = 0; i < total; i++) order[i] = i;
            Array.Sort(order, (a, b) =>
            {
                int c = xy[a * 2].CompareTo(xy[b * 2]);
                if (c != 0) return c;
                c = xy[a * 2 + 1].CompareTo(xy[b * 2 + 1]);
                return c != 0 ? c : a.CompareTo(b);
            });
            int minyInd = 0, maxyInd = 0;
            for (int i = 1; i < total; i++)
            {
                int y = xy[order[i] * 2 + 1];
                if (xy[order[minyInd] * 2 + 1] > y) minyInd = i;
                if (xy[order[maxyInd] * 2 + 1] < y) maxyInd = i;
            }
            var hull = new int[total];
            var stack = new int[total + 2];
            int nout = 0;
            if (xy[order[0] * 2] == xy[order[total - 1] * 2] && xy[order[0] * 2 + 1] == xy[order[total - 1] * 2 + 1])
            {
                hull[nout++] = 0;
            }
            else
            {
                int tlS = 0, tlCount = Sklansky(xy, order, 0, maxyInd, stack, tlS, -1, 1);
                int trS = tlCount, trCount = Sklansky(xy, order, total - 1, maxyInd, stack, trS, -1, -1);
                // clockwise = false → 위 절반 두 스택을 바꿈
                (tlS, trS) = (trS, tlS);
                (tlCount, trCount) = (trCount, tlCount);
                for (int i = 0; i < tlCount - 1; i++) hull[nout++] = stack[tlS + i];
                for (int i = trCount - 1; i > 0; i--) hull[nout++] = stack[trS + i];
                int stopIdx = trCount > 2 ? stack[trS + 1] : tlCount > 2 ? stack[tlS + tlCount - 2] : -1;

                int blS = 0, blCount = Sklansky(xy, order, 0, minyInd, stack, blS, 1, -1);
                int brS = blCount, brCount = Sklansky(xy, order, total - 1, minyInd, stack, brS, 1, 1);
                if (stopIdx >= 0)
                {
                    int checkIdx = blCount > 2 ? stack[blS + 1] : blCount + brCount > 2 ? stack[brS + 2 - blCount] : -1;
                    if (checkIdx == stopIdx || (checkIdx >= 0 && xy[order[checkIdx] * 2] == xy[order[stopIdx] * 2]
                                                && xy[order[checkIdx] * 2 + 1] == xy[order[stopIdx] * 2 + 1]))
                    {
                        blCount = Math.Min(blCount, 2);   // 모든 점이 한 줄
                        brCount = Math.Min(brCount, 2);
                    }
                }
                for (int i = 0; i < blCount - 1; i++) hull[nout++] = stack[blS + i];
                for (int i = brCount - 1; i > 0; i--) hull[nout++] = stack[brS + i];
                for (int i = 0; i < nout; i++) hull[i] = order[hull[i]];

                // 순번이 오름·내림차순이 되게 순환 이동
                if (nout >= 3)
                {
                    int minIdx = 0, maxIdx = 0, lt = 0, i;
                    for (i = 1; i < nout; i++)
                    {
                        int idx = hull[i];
                        lt += hull[i - 1] < idx ? 1 : 0;
                        if (lt > 1 && lt <= i - 2) break;
                        if (idx < hull[minIdx]) minIdx = i;
                        if (idx > hull[maxIdx]) maxIdx = i;
                    }
                    int mmdist = Math.Abs(maxIdx - minIdx);
                    if ((mmdist == 1 || mmdist == nout - 1) && (lt <= 1 || lt >= nout - 2))
                    {
                        bool ascending = (maxIdx + 1) % nout == minIdx;
                        int i0 = ascending ? minIdx : maxIdx, j = i0;
                        if (i0 > 0)
                        {
                            for (i = 0; i < nout; i++)
                            {
                                int curr = stack[i] = hull[j];
                                int nj = j + 1 < nout ? j + 1 : 0;
                                int next = hull[nj];
                                if (i < nout - 1 && ascending != (curr < next)) break;
                                j = nj;
                            }
                            if (i == nout) Array.Copy(stack, hull, nout);
                        }
                    }
                }
            }
            var res = new PointF[nout];
            for (int i = 0; i < nout; i++) res[i] = new PointF(xy[hull[i] * 2], xy[hull[i] * 2 + 1]);
            return res;
        }

        // ---- cv::minAreaRect — OpenCV 5.x geometry/src/rotcalipers.cpp 옮김(float 식을 한 단계씩 float로 끊음) ----
        public static RotatedRect MinAreaRect(int[] xy)
        {
            var hp = ConvexHull(xy);
            int n = hp.Length;
            var box = new RotatedRect();
            double angle = -Math.PI / 2;   // 회전 없는 상자·점 하나의 기본 각
            if (n > 2)
            {
                var o = RotatingCalipers(hp);   // out[0] 꼭짓점, out[1]·out[2] 두 변
                box.Center.X = F(o[0] + F(F(o[2] + o[4]) * 0.5f));
                box.Center.Y = F(o[1] + F(F(o[3] + o[5]) * 0.5f));
                box.Width = (float)Math.Sqrt((double)o[4] * o[4] + (double)o[5] * o[5]);
                box.Height = (float)Math.Sqrt((double)o[2] * o[2] + (double)o[3] * o[3]);
                if (o[2] == 0f && o[3] > 0f) (box.Width, box.Height) = (box.Height, box.Width);
                else angle = -Math.Atan2(o[2], o[3]);
            }
            else if (n == 2)
            {
                box.Center.X = F(F(hp[0].X + hp[1].X) * 0.5f);
                box.Center.Y = F(F(hp[0].Y + hp[1].Y) * 0.5f);
                double dx = hp[0].X - hp[1].X, dy = hp[0].Y - hp[1].Y;
                box.Width = 0;
                box.Height = (float)Math.Sqrt(dx * dx + dy * dy);
                if (dx == 0) (box.Width, box.Height) = (box.Height, box.Width);
                else if (dy < 0)
                {
                    angle = Math.Atan2(dy, dx);
                    (box.Width, box.Height) = (box.Height, box.Width);
                }
                else if (dy > 0) angle = -Math.Atan2(dx, dy);
            }
            else if (n == 1)
            {
                box.Center = hp[0];
            }
            box.Angle = (float)(angle * 180 / Math.PI);
            return box;
        }

        // float로 한 번 담아 반올림(Mono는 float 식을 넓은 정밀도로 계산할 수 있음 → C++ SSE float와 같게)
        static float F(double v) => (float)v;

        // firstVecIsRight: rotate90CW(v1)·v2 < 0
        static bool FirstVecIsRight(float ax, float ay, float bx, float by) => F(F(ay * bx) + F(-ax * by)) < 0;

        static float[] RotatingCalipers(PointF[] p)
        {
            int n = p.Length;
            var invLen = new float[n];
            var vx = new float[n];
            var vy = new float[n];
            int left = 0, bottom = 0, right = 0, top = 0;
            var seq = new int[4];
            float minarea = float.MaxValue, baseA, baseB = 0;
            PointF pt0 = p[0];
            float leftX = pt0.X, rightX = pt0.X, topY = pt0.Y, bottomY = pt0.Y;
            for (int i = 0; i < n; i++)
            {
                if (pt0.X < leftX) { leftX = pt0.X; left = i; }
                if (pt0.X > rightX) { rightX = pt0.X; right = i; }
                if (pt0.Y > topY) { topY = pt0.Y; top = i; }
                if (pt0.Y < bottomY) { bottomY = pt0.Y; bottom = i; }
                PointF pt = p[i + 1 < n ? i + 1 : 0];
                double dx = F(pt.X - pt0.X), dy = F(pt.Y - pt0.Y);
                vx[i] = (float)dx;
                vy[i] = (float)dy;
                invLen[i] = (float)(1.0 / Math.Sqrt(dx * dx + dy * dy));
                pt0 = pt;
            }
            baseA = 1f;   // minAreaRect가 orientation 1(clockwise = false)을 넘김
            seq[0] = bottom;
            seq[1] = right;
            seq[2] = top;
            seq[3] = left;
            int bufLeft = 0, bufBottom = 0;
            float bufA = 0, bufWidth = 0, bufB = 0, bufHeight = 0;
            var rx = new float[4];
            var ry = new float[4];
            for (int k = 0; k < n; k++)
            {
                rx[0] = vx[seq[0]]; ry[0] = vy[seq[0]];
                rx[1] = vy[seq[1]]; ry[1] = -vx[seq[1]];   // rotate90CW
                rx[2] = -vx[seq[2]]; ry[2] = -vy[seq[2]];  // rotate180
                rx[3] = -vy[seq[3]]; ry[3] = vx[seq[3]];   // rotate90CCW
                int main = 0;
                for (int i = 1; i < 4; i++)
                    if (FirstVecIsRight(rx[i], ry[i], rx[main], ry[main])) main = i;
                int pi = seq[main];
                float leadX = F(vx[pi] * invLen[pi]), leadY = F(vy[pi] * invLen[pi]);
                switch (main)
                {
                    case 0: baseA = leadX; baseB = leadY; break;
                    case 1: baseA = leadY; baseB = -leadX; break;
                    case 2: baseA = -leadX; baseB = -leadY; break;
                    default: baseA = -leadY; baseB = leadX; break;
                }
                seq[main] += 1;
                if (seq[main] == n) seq[main] = 0;

                float ddx = F(p[seq[1]].X - p[seq[3]].X), ddy = F(p[seq[1]].Y - p[seq[3]].Y);
                float width = F(F(ddx * baseA) + F(ddy * baseB));
                ddx = F(p[seq[2]].X - p[seq[0]].X);
                ddy = F(p[seq[2]].Y - p[seq[0]].Y);
                float height = F(F(-ddx * baseB) + F(ddy * baseA));
                float area = F(width * height);
                if (area <= minarea)
                {
                    minarea = area;
                    bufLeft = seq[3];
                    bufA = baseA;
                    bufWidth = width;
                    bufB = baseB;
                    bufHeight = height;
                    bufBottom = seq[0];
                }
            }
            float A1 = bufA, B1 = bufB, A2 = -bufB, B2 = bufA;
            float C1 = F(F(A1 * p[bufLeft].X) + F(p[bufLeft].Y * B1));
            float C2 = F(F(A2 * p[bufBottom].X) + F(p[bufBottom].Y * B2));
            float idet = F(1f / F(F(A1 * B2) - F(A2 * B1)));
            float px = F(F(F(C1 * B2) - F(C2 * B1)) * idet);
            float py = F(F(F(A1 * C2) - F(A2 * C1)) * idet);
            return new[] { px, py, F(A1 * bufWidth), F(B1 * bufWidth), F(A2 * bufHeight), F(B2 * bufHeight) };
        }

        // cv::RotatedRect::points (cv2.boxPoints) — core/src/types.cpp
        public static PointF[] BoxPoints(RotatedRect r)
        {
            double ang = r.Angle * Math.PI / 180.0;
            float b = F((float)Math.Cos(ang) * 0.5f);
            float a = F((float)Math.Sin(ang) * 0.5f);
            float ah = F(a * r.Height), aw = F(a * r.Width), bh = F(b * r.Height), bw = F(b * r.Width);
            var pt = new PointF[4];
            pt[0].X = F(F(r.Center.X - ah) - bw);
            pt[0].Y = F(F(r.Center.Y + bh) - aw);
            pt[1].X = F(F(r.Center.X + ah) - bw);
            pt[1].Y = F(F(r.Center.Y - bh) - aw);
            pt[2].X = F(F(r.Center.X + ah) + bw);
            pt[2].Y = F(F(r.Center.Y - bh) + aw);
            pt[3].X = F(F(r.Center.X - ah) + bw);
            pt[3].Y = F(F(r.Center.Y + bh) + aw);
            return pt;
        }


        // DBPostProcess.get_mini_boxes: x로 안정 정렬 → 왼쪽 위·오른쪽 위·오른쪽 아래·왼쪽 아래, 짧은 변
        public static PointF[] MiniBox(int[] xy, out float sside)
        {
            var rect = MinAreaRect(xy);
            var pts = BoxPoints(rect);
            var sorted = new List<PointF>(pts);
            // 파이썬 sorted(key=x[0])는 안정 정렬
            for (int i = 1; i < 4; i++)
            {
                var t = sorted[i];
                int j = i - 1;
                while (j >= 0 && sorted[j].X > t.X) { sorted[j + 1] = sorted[j]; j--; }
                sorted[j + 1] = t;
            }
            int i1, i2, i3, i4;
            if (sorted[1].Y > sorted[0].Y) { i1 = 0; i4 = 1; } else { i1 = 1; i4 = 0; }
            if (sorted[3].Y > sorted[2].Y) { i2 = 2; i3 = 3; } else { i2 = 3; i3 = 2; }
            sside = Math.Min(rect.Width, rect.Height);
            return new[] { sorted[i1], sorted[i2], sorted[i3], sorted[i4] };
        }

        // ---- DBPostProcess.unclip: shapely 넓이·둘레 → pyclipper(Clipper 6.4) JT_ROUND·ET_CLOSEDPOLYGON 바깥 늘리기 ----
        // pyclipper는 실수 좌표를 0 쪽으로 버려 정수로 받는다. Execute 끝의 합치기(union)는 볼록 다각형에선 겹친 점·일직선 점을 빼고
        // 맨 위(y 최소, 같으면 x 최대) 점 다음부터 내보낸다(11/30 무작위 상자 3천 개로 pyclipper 1.4와 점 순서까지 같음 확인).
        // 순서가 같아야 뒤 convexHull 시작점·minAreaRect float 오차까지 같아짐.
        public static int[] Unclip(PointF[] box, double unclipRatio)
        {
            int n = box.Length;
            double area = 0, length = 0;
            {
                // GEOS Area::ofRing(닫힌 고리) — 첫 점 기준 x
                var rx = new double[n + 1];
                var ry = new double[n + 1];
                for (int i = 0; i < n; i++) { rx[i] = box[i].X; ry[i] = box[i].Y; }
                rx[n] = rx[0];
                ry[n] = ry[0];
                double x0 = rx[0], sum = 0;
                for (int i = 1; i < n; i++)
                {
                    double x = rx[i] - x0, y1 = ry[i + 1], y2 = ry[i - 1];
                    sum += x * (y2 - y1);
                }
                area = Math.Abs(sum / 2.0);
                for (int i = 0; i < n; i++)
                {
                    double dx = rx[i + 1] - rx[i], dy = ry[i + 1] - ry[i];
                    length += Math.Sqrt(dx * dx + dy * dy);
                }
            }
            double delta = area * unclipRatio / length;

            // AddPath: 정수로, 연속 중복 점 빼기, 가장 아래(y 최대, 같으면 x 최소) 점
            var path = new List<long[]>(n);
            int highI = n - 1;
            var src = new long[n][];
            for (int i = 0; i < n; i++) src[i] = new[] { (long)box[i].X, (long)box[i].Y };
            while (highI > 0 && src[0][0] == src[highI][0] && src[0][1] == src[highI][1]) highI--;
            path.Add(src[0]);
            for (int i = 1; i <= highI; i++)
                if (path[path.Count - 1][0] != src[i][0] || path[path.Count - 1][1] != src[i][1]) path.Add(src[i]);
            if (path.Count < 3) return new int[0];
            // FixOrientations: 넓이가 음수(Orientation false)면 뒤집기
            {
                double a = 0;
                for (int i = 0, j = path.Count - 1; i < path.Count; j = i, i++)
                    a += ((double)path[j][0] + path[i][0]) * ((double)path[j][1] - path[i][1]);
                if (-a * 0.5 < 0) path.Reverse();
            }
            // DoOffset
            const double arcTol = 0.25, twoPi = Math.PI * 2;
            double yTol = arcTol > Math.Abs(delta) * arcTol ? Math.Abs(delta) * arcTol : arcTol;
            double steps = Math.PI / Math.Acos(1 - yTol / Math.Abs(delta));
            if (steps > Math.Abs(delta) * Math.PI) steps = Math.Abs(delta) * Math.PI;
            double sin = Math.Sin(twoPi / steps), cos = Math.Cos(twoPi / steps), stepsPerRad = steps / twoPi;
            if (delta < 0) sin = -sin;
            int len = path.Count;
            var nx = new double[len];
            var ny = new double[len];
            for (int j = 0; j < len; j++)
            {
                var p1 = path[j];
                var p2 = path[(j + 1) % len];
                if (p1[0] == p2[0] && p1[1] == p2[1]) { nx[j] = 0; ny[j] = 0; continue; }
                double ddx = p2[0] - p1[0], ddy = p2[1] - p1[1];
                double f = 1 * 1.0 / Math.Sqrt(ddx * ddx + ddy * ddy);
                ddx *= f;
                ddy *= f;
                nx[j] = ddy;
                ny[j] = -ddx;
            }
            var outPts = new List<int>();
            void Push(long x, long y) { outPts.Add((int)x); outPts.Add((int)y); }
            long R(double v) => v < 0 ? (long)(v - 0.5) : (long)(v + 0.5);
            int k = len - 1;
            for (int j = 0; j < len; j++)
            {
                double sinA = nx[k] * ny[j] - nx[j] * ny[k];
                var sp = path[j];
                if (Math.Abs(sinA * delta) < 1.0)
                {
                    double cosA = nx[k] * nx[j] + ny[j] * ny[k];
                    if (cosA > 0)
                    {
                        Push(R(sp[0] + nx[k] * delta), R(sp[1] + ny[k] * delta));
                        k = j;
                        continue;
                    }
                }
                else if (sinA > 1.0) sinA = 1.0;
                else if (sinA < -1.0) sinA = -1.0;

                if (sinA * delta < 0)
                {
                    Push(R(sp[0] + nx[k] * delta), R(sp[1] + ny[k] * delta));
                    Push(sp[0], sp[1]);
                    Push(R(sp[0] + nx[j] * delta), R(sp[1] + ny[j] * delta));
                }
                else
                {
                    // DoRound
                    double a = Math.Atan2(sinA, nx[k] * nx[j] + ny[k] * ny[j]);
                    int st = Math.Max((int)R(stepsPerRad * Math.Abs(a)), 1);
                    double X = nx[k], Y = ny[k];
                    for (int i = 0; i < st; i++)
                    {
                        Push(R(sp[0] + X * delta), R(sp[1] + Y * delta));
                        double X2 = X;
                        X = X * cos - sin * Y;
                        Y = X2 * sin + Y * cos;
                    }
                    Push(R(sp[0] + nx[j] * delta), R(sp[1] + ny[j] * delta));
                }
                k = j;
            }
            // 합치기 정리: 겹친 점·일직선 점 빼기 → 맨 위 점 다음부터
            var poly = new List<(int x, int y)>();
            for (int i = 0; i < outPts.Count; i += 2) poly.Add((outPts[i], outPts[i + 1]));
            bool changed = true;
            while (changed && poly.Count > 2)
            {
                changed = false;
                for (int i = 0; i < poly.Count; i++)
                {
                    var a = poly[(i - 1 + poly.Count) % poly.Count];
                    var b = poly[i];
                    var c = poly[(i + 1) % poly.Count];
                    if (b == a || (long)(b.x - a.x) * (c.y - a.y) - (long)(b.y - a.y) * (c.x - a.x) == 0)
                    {
                        poly.RemoveAt(i);
                        changed = true;
                        break;
                    }
                }
            }
            if (poly.Count == 0) return new int[0];
            int top = 0;
            for (int i = 1; i < poly.Count; i++)
                if (poly[i].y < poly[top].y || (poly[i].y == poly[top].y && poly[i].x > poly[top].x)) top = i;
            var res = new int[poly.Count * 2];
            for (int i = 0; i < poly.Count; i++)
            {
                var q = poly[(top + 1 + i) % poly.Count];
                res[i * 2] = q.x;
                res[i * 2 + 1] = q.y;
            }
            return res;
        }

        // ---- DBPostProcess.box_score_fast: 상자를 cv2.fillPoly(8연결)로 칠한 칸의 확률 평균(cv2.mean) ----
        public static double BoxScoreFast(float[] pred, int w, int h, PointF[] box)
        {
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            foreach (var p in box)
            {
                minX = Math.Min(minX, p.X); maxX = Math.Max(maxX, p.X);
                minY = Math.Min(minY, p.Y); maxY = Math.Max(maxY, p.Y);
            }
            int xmin = Clamp((int)Math.Floor(minX), 0, w - 1), xmax = Clamp((int)Math.Ceiling(maxX), 0, w - 1);
            int ymin = Clamp((int)Math.Floor(minY), 0, h - 1), ymax = Clamp((int)Math.Ceiling(maxY), 0, h - 1);
            int mw = xmax - xmin + 1, mh = ymax - ymin + 1;
            var mask = new byte[mw * mh];
            var poly = new int[box.Length * 2];
            for (int i = 0; i < box.Length; i++)
            {
                poly[i * 2] = (int)(float)(box[i].X - xmin);      // astype(np.int32): 0 쪽으로 버림
                poly[i * 2 + 1] = (int)(float)(box[i].Y - ymin);
            }
            FillPoly(mask, mw, mh, poly);
            double sum = 0;
            int count = 0;
            for (int y = 0; y < mh; y++)
                for (int x = 0; x < mw; x++)
                    if (mask[y * mw + x] != 0)
                    {
                        sum += pred[(ymin + y) * w + xmin + x];
                        count++;
                    }
            return count == 0 ? 0 : sum / count;
        }

        static int Clamp(int v, int lo, int hi) => v < lo ? lo : v > hi ? hi : v;

        // cv::fillPoly(lineType=8, shift=0) — OpenCV 5.x imgproc/src/drawing.cpp CollectPolyEdges·FillEdgeCollection 옮김:
        // 변마다 8연결 선(Line, 그림 밖은 clipLine으로 자름)을 긋고, 줄마다 활성 변 사이를 왼쪽 올림·오른쪽 내림으로 채움
        const int XyShift = 16;
        const long XyOne = 1L << XyShift;

        sealed class Edge { public int Y0, Y1; public long X, Dx; public Edge Next; }

        static void FillPoly(byte[] img, int w, int h, int[] v)
        {
            int count = v.Length / 2;
            var edges = new List<Edge>(count + 1);
            long p0x = (long)v[(count - 1) * 2] << XyShift, p0y = v[(count - 1) * 2 + 1];
            for (int i = 0; i < count; i++)
            {
                long p1x = (long)v[i * 2] << XyShift, p1y = v[i * 2 + 1];
                long c0y = p0y, c1y = p1y;
                long t0x = (p0x + (XyOne >> 1)) >> XyShift, t0y = p0y;
                long t1x = (p1x + (XyOne >> 1)) >> XyShift, t1y = p1y;
                Line(img, w, h, (int)t0x, (int)t0y, (int)t1x, (int)t1y);
                if ((ulong)t0x >= (ulong)w || (ulong)t1x >= (ulong)w || (ulong)t0y >= (ulong)h || (ulong)t1y >= (ulong)h)
                {
                    ClipLine(w, h, ref t0x, ref t0y, ref t1x, ref t1y);
                    if (t0y != t1y) { c0y = t0y; c1y = t1y; }
                }
                long c0x = t0x << XyShift, c1x = t1x << XyShift;
                if (p0y != p1y)
                {
                    var e = new Edge { Dx = (c1x - c0x) / (c1y - c0y) };
                    if (p0y < p1y) { e.Y0 = (int)p0y; e.Y1 = (int)p1y; e.X = c0x + (p0y - c0y) * e.Dx; }
                    else { e.Y0 = (int)p1y; e.Y1 = (int)p0y; e.X = c1x + (p1y - c1y) * e.Dx; }
                    edges.Add(e);
                }
                p0x = p1x;
                p0y = p1y;
            }
            FillEdgeCollection(img, w, h, edges);
        }

        static void FillEdgeCollection(byte[] img, int w, int h, List<Edge> edges)
        {
            int total = edges.Count;
            if (total < 2) return;
            int yMax = int.MinValue, yMin = int.MaxValue;
            long xMax = long.MinValue, xMin = long.MaxValue;
            const long delta = XyOne - 1;
            foreach (var e1 in edges)
            {
                long x1 = e1.X + (e1.Y1 - e1.Y0) * e1.Dx;
                yMin = Math.Min(yMin, e1.Y0);
                yMax = Math.Max(yMax, e1.Y1);
                xMin = Math.Min(xMin, Math.Min(e1.X, x1));
                xMax = Math.Max(xMax, Math.Max(e1.X, x1));
            }
            if (yMax < 0 || yMin >= h || xMax < 0 || xMin >= ((long)w << XyShift)) return;
            // CmpEdges: y0, x, dx 순(같은 값끼리 순서는 결과에 영향 없음)
            edges.Sort((a, b) => a.Y0 != b.Y0 ? a.Y0.CompareTo(b.Y0) : a.X != b.X ? a.X.CompareTo(b.X) : a.Dx.CompareTo(b.Dx));
            var tmp = new Edge { Y0 = int.MaxValue };
            edges.Add(tmp);   // 끝 표시
            var head = new Edge();   // tmp(활성 목록 머리)
            int idx = 0;
            Edge e = edges[idx];
            yMax = Math.Min(yMax, h);
            for (int y = e.Y0; y < yMax; y++)
            {
                Edge last, prelast, keepPrelast;
                bool draw = false;
                bool clipline = y < 0;
                prelast = head;
                last = head.Next;
                while (last != null || e.Y0 == y)
                {
                    if (last != null && last.Y1 == y)
                    {
                        prelast.Next = last.Next;   // 아래 끝에 닿은 변은 뺌
                        last = last.Next;
                        continue;
                    }
                    keepPrelast = prelast;
                    if (last != null && (e.Y0 > y || last.X < e.X))
                    {
                        prelast = last;
                        last = last.Next;
                    }
                    else if (idx < total)
                    {
                        prelast.Next = e;   // 위 끝에 닿은 변을 활성 목록에 넣음
                        e.Next = last;
                        prelast = e;
                        e = edges[++idx];
                    }
                    else break;

                    if (draw)
                    {
                        if (!clipline)
                        {
                            int x1, x2;
                            if (keepPrelast.X > prelast.X)
                            {
                                x1 = (int)((prelast.X + delta) >> XyShift);
                                x2 = (int)(keepPrelast.X >> XyShift);
                            }
                            else
                            {
                                x1 = (int)((keepPrelast.X + delta) >> XyShift);
                                x2 = (int)(prelast.X >> XyShift);
                            }
                            if (x1 < w && x2 >= 0)
                            {
                                if (x1 < 0) x1 = 0;
                                if (x2 >= w) x2 = w - 1;
                                for (int x = x1; x <= x2; x++) img[y * w + x] = 1;
                            }
                        }
                        keepPrelast.X += keepPrelast.Dx;
                        prelast.X += prelast.Dx;
                    }
                    draw = !draw;
                }
                // 활성 목록을 x로 거품 정렬
                keepPrelast = null;
                do
                {
                    prelast = head;
                    last = head.Next;
                    Edge lastExchange = null;
                    while (last != keepPrelast && last.Next != null)
                    {
                        var te = last.Next;
                        if (last.X > te.X)
                        {
                            prelast.Next = te;
                            last.Next = te.Next;
                            te.Next = last;
                            prelast = te;
                            lastExchange = prelast;
                        }
                        else
                        {
                            prelast = last;
                            last = te;
                        }
                    }
                    if (lastExchange == null) break;
                    keepPrelast = lastExchange;
                } while (keepPrelast != head.Next && keepPrelast != head);
            }
        }

        // cv::clipLine(Size2l, Point2l&, Point2l&)
        static bool ClipLine(long width, long height, ref long x1, ref long y1, ref long x2, ref long y2)
        {
            long right = width - 1, bottom = height - 1;
            if (width <= 0 || height <= 0) return false;
            int c1 = (x1 < 0 ? 1 : 0) + (x1 > right ? 2 : 0) + (y1 < 0 ? 4 : 0) + (y1 > bottom ? 8 : 0);
            int c2 = (x2 < 0 ? 1 : 0) + (x2 > right ? 2 : 0) + (y2 < 0 ? 4 : 0) + (y2 > bottom ? 8 : 0);
            if ((c1 & c2) == 0 && (c1 | c2) != 0)
            {
                long a;
                if ((c1 & 12) != 0)
                {
                    a = c1 < 8 ? 0 : bottom;
                    x1 += (long)((double)(a - y1) * (x2 - x1) / (y2 - y1));
                    y1 = a;
                    c1 = (x1 < 0 ? 1 : 0) + (x1 > right ? 2 : 0);
                }
                if ((c2 & 12) != 0)
                {
                    a = c2 < 8 ? 0 : bottom;
                    x2 += (long)((double)(a - y2) * (x2 - x1) / (y2 - y1));
                    y2 = a;
                    c2 = (x2 < 0 ? 1 : 0) + (x2 > right ? 2 : 0);
                }
                if ((c1 & c2) == 0 && (c1 | c2) != 0)
                {
                    if (c1 != 0)
                    {
                        a = c1 == 1 ? 0 : right;
                        y1 += (long)((double)(a - x1) * (y2 - y1) / (x2 - x1));
                        x1 = a;
                        c1 = 0;
                    }
                    if (c2 != 0)
                    {
                        a = c2 == 1 ? 0 : right;
                        y2 += (long)((double)(a - x2) * (y2 - y1) / (x2 - x1));
                        x2 = a;
                        c2 = 0;
                    }
                }
            }
            return (c1 | c2) == 0;
        }

        // cv::Line(8연결): LineIterator(leftToRight) — 그림 밖 끝점은 clipLine으로 자른 뒤 브레젠햄
        static void Line(byte[] img, int w, int h, int x0, int y0, int x1, int y1)
        {
            if ((uint)x0 >= (uint)w || (uint)x1 >= (uint)w || (uint)y0 >= (uint)h || (uint)y1 >= (uint)h)
            {
                long a0 = x0, b0 = y0, a1 = x1, b1 = y1;
                if (!ClipLine(w, h, ref a0, ref b0, ref a1, ref b1)) return;
                x0 = (int)a0; y0 = (int)b0; x1 = (int)a1; y1 = (int)b1;
            }
            int dx = x1 - x0, dy = y1 - y0;
            if (dx < 0) { dx = -dx; dy = -dy; x0 = x1; y0 = y1; }
            int sy = 1;
            if (dy < 0) { dy = -dy; sy = -1; }
            bool vert = dy > dx;
            int major = vert ? dy : dx, minor = vert ? dx : dy;
            int err = major - (minor + minor), plus = major + major, minus = -(minor + minor);
            int x = x0, y = y0;
            for (int i = 0; i <= major; i++)
            {
                img[y * w + x] = 1;
                bool m = err < 0;
                err += minus + (m ? plus : 0);
                if (vert) { y += sy; if (m) x += 1; }
                else { x += 1; if (m) y += sy; }
            }
        }
    }
}
