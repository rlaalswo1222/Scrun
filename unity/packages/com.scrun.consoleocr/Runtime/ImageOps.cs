using System;

namespace Scrun.ConsoleOcr
{
    internal enum Interp { Linear, Area }

    // 서버가 쓰는 OpenCV 그림 처리(8비트)를 같은 계산으로 옮긴 것. OpenCV 4.x/5.x imgproc의 고정소수점·반올림 규칙을 따른다
    // (cv2.resize·warpPerspective·copyMakeBorder, np.rot90). 픽셀이 조금 달라도 글자 찾기 문턱(0.3)이 갈리면 상자가 바뀌므로 최대한 같게.
    internal static class ImageOps
    {
        const int ResizeCoefBits = 11, ResizeCoefScale = 1 << ResizeCoefBits; // INTER_RESIZE_COEF_*
        internal const double DblEpsilon = 2.220446049250313e-16;           // C DBL_EPSILON(C# double.Epsilon과 다름)

        // cvRound(double·float): 가장 가까운 짝수 쪽(SSE cvtsd2si)
        internal static int Round(double v) => (int)Math.Round(v, MidpointRounding.ToEven);
        static short SatShort(double v) => (short)Math.Max(short.MinValue, Math.Min(short.MaxValue, Round(v)));
        static byte SatByte(int v) => (byte)(v < 0 ? 0 : v > 255 ? 255 : v);
        static byte SatByte(float v) => SatByte(Round(v));
        static int FloorF(float v) => (int)Math.Floor(v);

        // cv2.resize(src, (dw, dh), interpolation) — hal::resize의 갈래 고르기
        public static Mat8 Resize(Mat8 src, int dw, int dh, Interp interp)
        {
            if (dw == src.W && dh == src.H) return src.Clone();
            double invSx = (double)dw / src.W, invSy = (double)dh / src.H;
            double sx = 1.0 / invSx, sy = 1.0 / invSy;
            int isx = Round(sx), isy = Round(sy);
            bool areaFast = Math.Abs(sx - isx) < DblEpsilon && Math.Abs(sy - isy) < DblEpsilon;
            if (interp == Interp.Linear && areaFast && isx == 2 && isy == 2) interp = Interp.Area;
            if (interp == Interp.Area && sx >= 1 && sy >= 1)
                return areaFast ? ResizeAreaFast(src, dw, dh, isx, isy) : ResizeArea(src, dw, dh, sx, sy);
            return ResizeLinear(src, dw, dh, sx, sy, invSx, invSy, interp == Interp.Area);
        }

        // resizeGeneric_ + HResizeLinear<uchar,int,short> + VResizeLinear<uchar,...> 특수화(정수 11비트 계수)
        static Mat8 ResizeLinear(Mat8 src, int dw, int dh, double scaleX, double scaleY, double invSx, double invSy, bool areaMode)
        {
            int cn = src.C, sw = src.W, sh = src.H;
            var xofs = new int[dw];
            var alpha = new short[dw * 2];
            int xmax = dw;
            for (int dx = 0; dx < dw; dx++)
            {
                float fx;
                int sxi;
                if (!areaMode)
                {
                    fx = (float)((dx + 0.5) * scaleX - 0.5);
                    sxi = FloorF(fx);
                    fx -= sxi;
                }
                else
                {
                    sxi = (int)Math.Floor(dx * scaleX);
                    fx = (float)((dx + 1) - (sxi + 1) * invSx);
                    fx = fx <= 0 ? 0f : fx - FloorF(fx);
                }
                if (sxi < 0) { fx = 0; sxi = 0; }
                if (sxi + 1 >= sw)
                {
                    xmax = Math.Min(xmax, dx);
                    if (sxi >= sw - 1) { fx = 0; sxi = sw - 1; }
                }
                xofs[dx] = sxi;
                alpha[dx * 2] = SatShort((1f - fx) * ResizeCoefScale);
                alpha[dx * 2 + 1] = SatShort(fx * ResizeCoefScale);
            }
            var yofs = new int[dh];
            var beta = new short[dh * 2];
            for (int dy = 0; dy < dh; dy++)
            {
                float fy;
                int syi;
                if (!areaMode)
                {
                    fy = (float)((dy + 0.5) * scaleY - 0.5);
                    syi = FloorF(fy);
                    fy -= syi;
                }
                else
                {
                    syi = (int)Math.Floor(dy * scaleY);
                    fy = (float)((dy + 1) - (syi + 1) * invSy);
                    fy = fy <= 0 ? 0f : fy - FloorF(fy);
                }
                yofs[dy] = syi;
                beta[dy * 2] = SatShort((1f - fy) * ResizeCoefScale);
                beta[dy * 2 + 1] = SatShort(fy * ResizeCoefScale);
            }

            // 가로로 줄인 원본 줄(정수) 캐시: 세로 두 줄만 쓰므로 마지막 두 줄만 들고 있음
            int rowLen = dw * cn;
            var rows = new int[2][] { new int[rowLen], new int[rowLen] };
            var rowIdx = new[] { -1, -1 };
            int[] HRow(int sy)
            {
                for (int k = 0; k < 2; k++) if (rowIdx[k] == sy) return rows[k];
                int slot = rowIdx[0] == -1 || (rowIdx[1] != -1 && rowIdx[0] < rowIdx[1]) ? 0 : 1;
                var D = rows[slot];
                rowIdx[slot] = sy;
                int sBase = sy * sw * cn;
                for (int dx = 0; dx < dw; dx++)
                {
                    int s = sBase + xofs[dx] * cn, d = dx * cn;
                    if (dx < xmax)
                    {
                        int a0 = alpha[dx * 2], a1 = alpha[dx * 2 + 1];
                        for (int k = 0; k < cn; k++) D[d + k] = src.D[s + k] * a0 + src.D[s + cn + k] * a1;
                    }
                    else
                    {
                        for (int k = 0; k < cn; k++) D[d + k] = src.D[s + k] * ResizeCoefScale;
                    }
                }
                return D;
            }

            var dst = new Mat8(dw, dh, cn);
            for (int dy = 0; dy < dh; dy++)
            {
                int sy0 = Math.Min(Math.Max(yofs[dy], 0), sh - 1);
                int sy1 = Math.Min(Math.Max(yofs[dy] + 1, 0), sh - 1);
                var S0 = HRow(sy0);
                var S1 = HRow(sy1);
                int b0 = beta[dy * 2], b1 = beta[dy * 2 + 1];
                int o = dy * rowLen;
                for (int x = 0; x < rowLen; x++)
                {
                    int v = (((b0 * (S0[x] >> 4)) >> 16) + ((b1 * (S1[x] >> 4)) >> 16) + 2) >> 2;
                    dst.D[o + x] = SatByte(v);
                }
            }
            return dst;
        }

        // resizeAreaFast_(정수 배율). 2×2는 SIMD 갈래와 같은 (합 + 2) >> 2
        static Mat8 ResizeAreaFast(Mat8 src, int dw, int dh, int scaleX, int scaleY)
        {
            int cn = src.C, area = scaleX * scaleY;
            float scale = 1f / area;
            int sstep = src.W * cn, swidth = src.W * cn, dwidthElems = dw * cn;
            int dwidth1 = (src.W / scaleX) * cn;
            var dst = new Mat8(dw, dh, cn);
            bool fast2 = scaleX == 2 && scaleY == 2 && (cn == 1 || cn == 3 || cn == 4);
            var xofs = new int[dwidthElems];
            for (int dx = 0; dx < dwidthElems; dx++) xofs[dx] = (dx / cn) * scaleX * cn + dx % cn;
            var ofs = new int[area];
            for (int sy = 0, k = 0; sy < scaleY; sy++)
                for (int sx = 0; sx < scaleX; sx++) ofs[k++] = sy * sstep + sx * cn;
            for (int dy = 0; dy < dh; dy++)
            {
                int o = dy * dwidthElems;
                int sy0 = dy * scaleY;
                int w = sy0 + scaleY <= src.H ? dwidth1 : 0;
                if (sy0 >= src.H)
                {
                    for (int dx = 0; dx < dwidthElems; dx++) dst.D[o + dx] = 0;
                    continue;
                }
                int rowBase = sy0 * sstep;
                int x = 0;
                if (fast2)
                {
                    for (; x < w; x++)
                    {
                        int idx = rowBase + xofs[x];
                        dst.D[o + x] = (byte)((src.D[idx] + src.D[idx + cn] + src.D[idx + sstep] + src.D[idx + sstep + cn] + 2) >> 2);
                    }
                }
                for (; x < w; x++)
                {
                    int sBase = rowBase + xofs[x];
                    int sum = 0;
                    for (int k = 0; k < area; k++) sum += src.D[sBase + ofs[k]];
                    dst.D[o + x] = SatByte((float)((float)sum * scale));
                }
                for (; x < dwidthElems; x++)
                {
                    int sum = 0, count = 0, sx0 = xofs[x];
                    for (int sy = 0; sy < scaleY; sy++)
                    {
                        if (sy0 + sy >= src.H) break;
                        int sRow = (sy0 + sy) * sstep;
                        for (int sx = 0; sx < scaleX * cn; sx += cn)
                        {
                            if (sx0 + sx >= swidth) break;
                            sum += src.D[sRow + sx0 + sx];
                            count++;
                        }
                    }
                    dst.D[o + x] = count == 0 ? (byte)0 : SatByte((float)sum / count);
                }
            }
            return dst;
        }

        struct Decimate { public int Di, Si; public float Alpha; }

        // computeResizeAreaTab
        static Decimate[] AreaTab(int ssize, int dsize, int cn, double scale)
        {
            var tab = new System.Collections.Generic.List<Decimate>(ssize * 2);
            for (int dx = 0; dx < dsize; dx++)
            {
                double fsx1 = dx * scale, fsx2 = fsx1 + scale;
                double cellWidth = Math.Min(scale, ssize - fsx1);
                int sx1 = (int)Math.Ceiling(fsx1), sx2 = (int)Math.Floor(fsx2);
                sx2 = Math.Min(sx2, ssize - 1);
                sx1 = Math.Min(sx1, sx2);
                if (sx1 - fsx1 > 1e-3)
                    tab.Add(new Decimate { Di = dx * cn, Si = (sx1 - 1) * cn, Alpha = (float)((sx1 - fsx1) / cellWidth) });
                for (int sx = sx1; sx < sx2; sx++)
                    tab.Add(new Decimate { Di = dx * cn, Si = sx * cn, Alpha = (float)(1.0 / cellWidth) });
                if (fsx2 - sx2 > 1e-3)
                    tab.Add(new Decimate { Di = dx * cn, Si = sx2 * cn, Alpha = (float)(Math.Min(Math.Min(fsx2 - sx2, 1.0), cellWidth) / cellWidth) });
            }
            return tab.ToArray();
        }

        // resizeArea_ (ResizeArea_Invoker, 실수 가중치). 곱·합마다 (float)로 끊음: Mono는 float 식을 더 넓은 정밀도로
        // 계산할 수 있어(11/30 YOLOX 입력에서 1 차이 몇 칸) C++(SSE float)처럼 한 단계씩 float로 반올림
        static Mat8 ResizeArea(Mat8 src, int dw, int dh, double scaleX, double scaleY)
        {
            int cn = src.C, width = dw * cn;
            var xtab = AreaTab(src.W, dw, cn, scaleX);
            var ytab = AreaTab(src.H, dh, 1, scaleY);
            var dst = new Mat8(dw, dh, cn);
            var buf = new float[width];
            var sum = new float[width];
            int prevDy = ytab[0].Di;
            for (int j = 0; j < ytab.Length; j++)
            {
                float beta = ytab[j].Alpha;
                int dy = ytab[j].Di, sy = ytab[j].Si;
                int sRow = sy * src.W * cn;
                Array.Clear(buf, 0, width);
                for (int k = 0; k < xtab.Length; k++)
                {
                    int sxn = sRow + xtab[k].Si, dxn = xtab[k].Di;
                    float a = xtab[k].Alpha;
                    for (int c = 0; c < cn; c++) buf[dxn + c] = (float)(buf[dxn + c] + (float)(src.D[sxn + c] * a));
                }
                if (dy != prevDy)
                {
                    int o = prevDy * width;
                    for (int dx = 0; dx < width; dx++)
                    {
                        dst.D[o + dx] = SatByte(sum[dx]);
                        sum[dx] = (float)(beta * buf[dx]);
                    }
                    prevDy = dy;
                }
                else
                {
                    for (int dx = 0; dx < width; dx++) sum[dx] = (float)(sum[dx] + (float)(beta * buf[dx]));
                }
            }
            {
                int o = prevDy * width;
                for (int dx = 0; dx < width; dx++) dst.D[o + dx] = SatByte(sum[dx]);
            }
            return dst;
        }

        // cv2.copyMakeBorder(img, top, bottom, 0, 0, BORDER_CONSTANT, 0) — RapidOCR add_round_letterbox
        public static Mat8 PadVertical(Mat8 src, int top, int bottom)
        {
            var dst = new Mat8(src.W, src.H + top + bottom, src.C);
            Buffer.BlockCopy(src.D, 0, dst.D, top * src.W * src.C, src.D.Length);
            return dst;
        }

        // np.rot90(img): 반시계 90°
        public static Mat8 Rot90(Mat8 src)
        {
            int w = src.W, h = src.H, cn = src.C;
            var dst = new Mat8(h, w, cn);
            for (int i = 0; i < w; i++)          // 새 줄 i = 원래 열 w-1-i
                for (int j = 0; j < h; j++)      // 새 열 j = 원래 줄 j
                {
                    int s = (j * w + (w - 1 - i)) * cn, d = (i * h + j) * cn;
                    for (int c = 0; c < cn; c++) dst.D[d + c] = src.D[s + c];
                }
            return dst;
        }

        // cv::getPerspectiveTransform(src, dst, DECOMP_LU): 8×8 연립(곱은 float 그대로) → hal::LU
        public static double[] GetPerspectiveTransform(float[] src, float[] dst)
        {
            var a = new double[64];
            var b = new double[8];
            for (int i = 0; i < 4; i++)
            {
                float sx = src[i * 2], sy = src[i * 2 + 1], dx = dst[i * 2], dy = dst[i * 2 + 1];
                a[i * 8 + 0] = a[(i + 4) * 8 + 3] = sx;
                a[i * 8 + 1] = a[(i + 4) * 8 + 4] = sy;
                a[i * 8 + 2] = a[(i + 4) * 8 + 5] = 1;
                a[i * 8 + 3] = a[i * 8 + 4] = a[i * 8 + 5] = a[(i + 4) * 8 + 0] = a[(i + 4) * 8 + 1] = a[(i + 4) * 8 + 2] = 0;
                a[i * 8 + 6] = (float)(-sx * dx);
                a[i * 8 + 7] = (float)(-sy * dx);
                a[(i + 4) * 8 + 6] = (float)(-sx * dy);
                a[(i + 4) * 8 + 7] = (float)(-sy * dy);
                b[i] = dx;
                b[i + 4] = dy;
            }
            if (!LuSolve(a, b, 8)) return null;
            return new[] { b[0], b[1], b[2], b[3], b[4], b[5], b[6], b[7], 1.0 };
        }

        // hal::LU64f(LUImpl): 부분 피벗 가우스 소거, eps = DBL_EPSILON*100
        static bool LuSolve(double[] A, double[] b, int m)
        {
            const double eps = DblEpsilon * 100;
            for (int i = 0; i < m; i++)
            {
                int k = i;
                for (int j = i + 1; j < m; j++)
                    if (Math.Abs(A[j * m + i]) > Math.Abs(A[k * m + i])) k = j;
                if (Math.Abs(A[k * m + i]) < eps) return false;
                if (k != i)
                {
                    for (int j = i; j < m; j++) (A[i * m + j], A[k * m + j]) = (A[k * m + j], A[i * m + j]);
                    (b[i], b[k]) = (b[k], b[i]);
                }
                double d = -1 / A[i * m + i];
                for (int j = i + 1; j < m; j++)
                {
                    double alpha = A[j * m + i] * d;
                    for (k = i + 1; k < m; k++) A[j * m + k] += alpha * A[i * m + k];
                    b[j] += alpha * b[i];
                }
            }
            for (int i = m - 1; i >= 0; i--)
            {
                double s = b[i];
                for (int k = i + 1; k < m; k++) s -= A[i * m + k] * b[k];
                b[i] = s / A[i * m + i];
            }
            return true;
        }

        // cv::invert(3×3, DECOMP_LU)의 닫힌 식
        static double[] Invert3(double[] m)
        {
            double d = m[0] * (m[4] * m[8] - m[5] * m[7]) - m[1] * (m[3] * m[8] - m[5] * m[6]) + m[2] * (m[3] * m[7] - m[4] * m[6]);
            if (d == 0) return new double[9];
            d = 1.0 / d;
            return new[]
            {
                (m[4] * m[8] - m[5] * m[7]) * d, (m[2] * m[7] - m[1] * m[8]) * d, (m[1] * m[5] - m[2] * m[4]) * d,
                (m[5] * m[6] - m[3] * m[8]) * d, (m[0] * m[8] - m[2] * m[6]) * d, (m[2] * m[3] - m[0] * m[5]) * d,
                (m[3] * m[7] - m[4] * m[6]) * d, (m[1] * m[6] - m[0] * m[7]) * d, (m[0] * m[4] - m[1] * m[3]) * d,
            };
        }

        // interpolateCubic(A = −0.75), float 계산
        static void CubicCoeffs(float x, out float c0, out float c1, out float c2, out float c3)
        {
            const float A = -0.75f;
            float x1 = x + 1f;
            float t = A * x1;
            t = t - 5f * A;
            t = t * x1;
            t = t + 8f * A;
            t = t * x1;
            c0 = t - 4f * A;
            t = (A + 2f) * x;
            t = t - (A + 3f);
            t = t * x;
            t = t * x;
            c1 = t + 1f;
            float y = 1f - x;
            t = (A + 2f) * y;
            t = t - (A + 3f);
            t = t * y;
            t = t * y;
            c2 = t + 1f;
            c3 = 1f - c0 - c1 - c2;
        }

        // cv2.warpPerspective(img, M, (w, h), flags=INTER_CUBIC, borderMode=BORDER_REPLICATE)
        // OpenCV 5.x는 고정소수점 표(1/32 픽셀)가 아니라 실수 좌표로 보간한다(11/30 cv2 5.1.0과 대조:
        // 1/32 표 방식은 회전 상자 한 칸에 1–2 차이가 1천여 개, 아래 방식은 0.01% 아래·전부 반올림 경계 ±1).
        // 좌표 = M⁻¹·(x, y, 1)을 double로 → float, 계수 float, 합은 double, 가장 가까운 짝수로 반올림.
        public static Mat8 WarpPerspectiveCubic(Mat8 src, double[] M, int dw, int dh)
        {
            var m = Invert3(M);
            int cn = src.C, sw = src.W, sh = src.H, sstep = sw * cn;
            var dst = new Mat8(dw, dh, cn);
            var xs = new int[4];
            var ys = new int[4];
            var cx = new float[4];
            var cy = new float[4];
            for (int y = 0; y < dh; y++)
                for (int x = 0; x < dw; x++)
                {
                    double W = m[6] * x + m[7] * y + m[8];
                    float X = (float)((m[0] * x + m[1] * y + m[2]) / W);
                    float Y = (float)((m[3] * x + m[4] * y + m[5]) / W);
                    float fx0 = (float)Math.Floor(X), fy0 = (float)Math.Floor(Y);
                    int x0 = (int)fx0, y0 = (int)fy0;
                    CubicCoeffs((float)(X - fx0), out cx[0], out cx[1], out cx[2], out cx[3]);
                    CubicCoeffs((float)(Y - fy0), out cy[0], out cy[1], out cy[2], out cy[3]);
                    for (int i = 0; i < 4; i++)
                    {
                        xs[i] = Math.Min(Math.Max(x0 - 1 + i, 0), sw - 1) * cn;   // BORDER_REPLICATE
                        ys[i] = Math.Min(Math.Max(y0 - 1 + i, 0), sh - 1) * sstep;
                    }
                    int d = (y * dw + x) * cn;
                    for (int k = 0; k < cn; k++)
                    {
                        double sum = 0;
                        for (int i = 0; i < 4; i++)
                            for (int j = 0; j < 4; j++)
                                sum += (double)cy[i] * cx[j] * src.D[ys[i] + xs[j] + k];
                        dst.D[d + k] = SatByte(Round(sum));
                    }
                }
            return dst;
        }
    }
}
