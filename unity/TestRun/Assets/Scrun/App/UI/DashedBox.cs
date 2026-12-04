using UnityEngine;
using UnityEngine.UIElements;

namespace Scrun.App
{
    // 점선 둥근 네모 테두리(USS엔 점선 테두리가 없음). 기록 달력의 미인증 날·범례(프로토 outline: 1.5px dashed). 부모를 꽉 채워 위에 얹음.
    // Ellipse면 칸에 꽉 찬 타원(CSS border-radius: 50%, G-04 빈 자리), Fill은 테두리 안 채움(없으면 투명)
    public sealed class DashedBox : VisualElement
    {
        public Color Color = new Color32(169, 180, 211, 255); // --text-tertiary
        public float Width = 1.5f, Radius = 10f, Dash = 3f, Gap = 2.5f;
        public bool Ellipse;
        public Color Fill = Color.clear;

        public DashedBox()
        {
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = 0;
            style.top = 0;
            style.right = 0;
            style.bottom = 0;
            generateVisualContent += Draw;
        }

        void Draw(MeshGenerationContext mgc)
        {
            var r = contentRect;
            if (r.width < 2f || r.height < 2f) return;
            float h = Width / 2f, x0 = h, y0 = h, x1 = r.width - h, y1 = r.height - h;
            float rad = Mathf.Min(Radius - h, (x1 - x0) / 2f, (y1 - y0) / 2f);
            // 둘레를 따라 점(곧은 변 4 + 모서리 호 4)을 한 줄 경로로 만들어 그 길이를 점선으로 자름
            var path = new System.Collections.Generic.List<Vector2>();
            void Arc(Vector2 c, float a0, float a1)
            {
                const int N = 6;
                for (int i = 0; i <= N; i++)
                {
                    float a = Mathf.Deg2Rad * Mathf.Lerp(a0, a1, i / (float)N);
                    path.Add(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rad);
                }
            }
            if (Ellipse)
            {
                const int N = 48;
                Vector2 c = new Vector2((x0 + x1) / 2f, (y0 + y1) / 2f), half = new Vector2((x1 - x0) / 2f, (y1 - y0) / 2f);
                for (int i = 0; i < N; i++)
                {
                    float a = Mathf.PI * (1f + 2f * i / N); // 왼쪽 끝부터
                    path.Add(c + new Vector2(Mathf.Cos(a) * half.x, Mathf.Sin(a) * half.y));
                }
            }
            else
            {
                Arc(new Vector2(x0 + rad, y0 + rad), 180f, 270f);
                Arc(new Vector2(x1 - rad, y0 + rad), 270f, 360f);
                Arc(new Vector2(x1 - rad, y1 - rad), 0f, 90f);
                Arc(new Vector2(x0 + rad, y1 - rad), 90f, 180f);
            }
            path.Add(path[0]);

            var p = mgc.painter2D;
            if (Fill.a > 0f)
            {
                p.fillColor = Fill;
                p.BeginPath();
                p.MoveTo(path[0]);
                for (int i = 1; i < path.Count; i++) p.LineTo(path[i]);
                p.ClosePath();
                p.Fill();
            }
            p.strokeColor = Color;
            p.lineWidth = Width;
            p.lineCap = LineCap.Butt;
            bool on = true;
            float left = Dash;
            p.BeginPath();
            p.MoveTo(path[0]);
            for (int i = 1; i < path.Count; i++)
            {
                Vector2 a = path[i - 1], b = path[i];
                float len = Vector2.Distance(a, b), at = 0f;
                while (len - at > left)
                {
                    at += left;
                    var q = Vector2.Lerp(a, b, at / len);
                    if (on) p.LineTo(q); else p.MoveTo(q);
                    on = !on;
                    left = on ? Dash : Gap;
                }
                left -= len - at;
                if (on) p.LineTo(b); else p.MoveTo(b);
            }
            p.Stroke();
        }
    }
}
