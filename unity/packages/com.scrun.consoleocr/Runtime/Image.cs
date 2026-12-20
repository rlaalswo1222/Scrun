using System;

namespace Scrun.ConsoleOcr
{
    public enum PixelFormat
    {
        Bgr24,  // 서버(cv2.imdecode)와 같은 순서
        Rgb24,
        Rgba32, // Texture2D.LoadImage 뒤 GetRawTextureData·GetPixels32
        Bgra32,
    }

    // 계기판 사진 한 장(디코드는 바깥에서). 안에서는 서버와 같은 BGR 3채널·위 줄부터로 바꿔 둔다.
    // 서버 pool.serve는 cv2.imdecode(IMREAD_COLOR)라 JPEG EXIF 방향을 돌려 놓는다 — 앱이 방향 태그 없는 사진을 넘기거나 미리 돌려야 같음.
    public sealed class Image
    {
        public const long MaxPixels = 50_000_000; // pool.MAX_PIXELS: 넘으면 서버는 "못 엶"(None)

        public int Width { get; }
        public int Height { get; }
        internal readonly Mat8 Mat;   // TooLarge면 null

        // pixels: 줄마다 빈틈없이(stride = width × 채널). bottomUp: Texture2D 원시 데이터처럼 아래 줄부터.
        public Image(byte[] pixels, int width, int height, PixelFormat format = PixelFormat.Bgr24, bool bottomUp = false)
        {
            if (pixels == null) throw new ArgumentNullException(nameof(pixels));
            if (width <= 0 || height <= 0) throw new ArgumentException("크기가 0인 사진");
            Width = width;
            Height = height;
            // 너무 큰 사진은 BGR로 바꾸지 않음(48 MP면 146 MB를 새로 잡게 됨, 리뷰). 읽기는 "못 엶"으로 넘김
            if (TooLarge) return;
            int cn = format == PixelFormat.Rgba32 || format == PixelFormat.Bgra32 ? 4 : 3;
            if (pixels.Length < (long)width * height * cn) throw new ArgumentException("픽셀 수가 가로×세로보다 적음");
            if (format == PixelFormat.Bgr24 && !bottomUp)
            {
                Mat = new Mat8(width, height, 3, (byte[])pixels.Clone());
                return;
            }
            var bgr = new byte[width * height * 3];
            bool rgbOrder = format == PixelFormat.Rgb24 || format == PixelFormat.Rgba32;
            for (int y = 0; y < height; y++)
            {
                int sy = bottomUp ? height - 1 - y : y;
                int s = sy * width * cn, d = y * width * 3;
                for (int x = 0; x < width; x++, s += cn, d += 3)
                {
                    if (rgbOrder)
                    {
                        bgr[d] = pixels[s + 2];
                        bgr[d + 1] = pixels[s + 1];
                        bgr[d + 2] = pixels[s];
                    }
                    else
                    {
                        bgr[d] = pixels[s];
                        bgr[d + 1] = pixels[s + 1];
                        bgr[d + 2] = pixels[s + 2];
                    }
                }
            }
            Mat = new Mat8(width, height, 3, bgr);
        }

        public bool TooLarge => (long)Width * Height > MaxPixels;
    }

    // 8비트 그림(채널 섞어 놓기, 위 줄부터). OpenCV Mat(CV_8UC1·3)에 해당.
    internal sealed class Mat8
    {
        public readonly int W, H, C;
        public readonly byte[] D;

        public Mat8(int w, int h, int c) : this(w, h, c, new byte[w * h * c]) { }

        public Mat8(int w, int h, int c, byte[] d)
        {
            W = w;
            H = h;
            C = c;
            D = d;
        }

        public Mat8 Clone() => new Mat8(W, H, C, (byte[])D.Clone());

        // img[y0:y1, x0:x1] 복사(numpy 자르기는 보기지만 읽기만 하므로 복사해도 같음)
        public Mat8 Crop(int x0, int y0, int x1, int y1)
        {
            int w = Math.Max(0, x1 - x0), h = Math.Max(0, y1 - y0);
            var m = new Mat8(w, h, C);
            for (int y = 0; y < h; y++)
                Buffer.BlockCopy(D, ((y0 + y) * W + x0) * C, m.D, y * w * C, w * C);
            return m;
        }
    }
}
