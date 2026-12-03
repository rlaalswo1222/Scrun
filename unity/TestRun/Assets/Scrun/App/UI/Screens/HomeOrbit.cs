using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Scrun.App
{
    // 홈 이번 주 궤도 카드의 궤도(프로토 home.js orbitCard, 11/27 상준): 로고 C를 감싼 궤도를 얕은 호로 눕히고 목표 횟수(1–7)만큼 칸을 고르게 놓음.
    // 호 = 2차 곡선 (0,18)→(50,−2)→(100,18)(viewBox 100×24를 칸 크기로 늘림). 달린 칸 = 시안 점토 구슬(OrbDone.png), 다음 칸 = 시안 점선 고리,
    // 남은 칸 = 궤도 위 작은 점. 바탕 점선과 진행 선(마지막 달린 칸까지)은 양 끝 9%에서 흐려짐(프로토 마스크). 목표가 없으면 빈 궤도만
    public sealed class HomeOrbit : VisualElement
    {
        static readonly Color Base = new Color32(196, 186, 236, 115);   // rgb(196 186 236 / .45)
        static readonly Color Dot = new Color32(196, 186, 236, 128);    // / .5
        static readonly Color Hole = new Color32(24, 16, 60, 255);      // 칸 둘레(카드 밤 보라)
        static readonly Color Accent = new Color32(61, 217, 255, 255);  // --brand-accent

        int target, done;
        readonly VisualElement orbs;

        public HomeOrbit()
        {
            AddToClassList("hs-orbit");
            pickingMode = PickingMode.Ignore;
            orbs = new VisualElement { pickingMode = PickingMode.Ignore };
            orbs.style.position = Position.Absolute;
            orbs.style.left = 0; orbs.style.top = 0; orbs.style.right = 0; orbs.style.bottom = 0;
            Add(orbs);
            generateVisualContent += Draw;
            RegisterCallback<GeometryChangedEvent>(_ => PlaceOrbs());
        }

        internal int Target => target;
        internal int Done => done;

        // 홈 v2 시험(계획 0092): 호 대신 가운데 일직선. 점선·진행 선은 첫 칸부터 마지막 칸까지만(끝 흐림 없음), 남은 칸은 파란 구슬
        public bool Straight
        {
            get => straight;
            set { straight = value; PlaceOrbs(); MarkDirtyRepaint(); }
        }
        bool straight;
        static readonly Color Pending = new Color32(84, 140, 255, 255);   // 남은 칸(v2)
        static readonly Color Trail = new Color32(61, 217, 255, 150);     // 점선(v2)
        static readonly Color HoleV2 = new Color32(14, 20, 48, 255);      // 칸 둘레(v2 카드 남색)

        // target 0 = 목표 없음(빈 궤도)
        public void Set(int target, int done)
        {
            this.target = Math.Max(0, Math.Min(7, target));
            this.done = Math.Max(0, Math.Min(this.target, done));
            orbs.Clear();
            for (int i = 0; i < this.done; i++)
            {
                var o = new VisualElement { pickingMode = PickingMode.Ignore };
                o.AddToClassList("hs-orb");
                orbs.Add(o);
            }
            PlaceOrbs();
            MarkDirtyRepaint();
        }

        float CellSize => target <= 3 ? 30f : target <= 5 ? 26f : 22f;

        // 2차 곡선의 t → viewBox 좌표
        static Vector2 P(float t) => new Vector2(100f * t, (1 - t) * (1 - t) * 18f + 2f * (1 - t) * t * -2f + t * t * 18f);

        Vector2 ToPx(Vector2 v) => new Vector2(v.x / 100f * contentRect.width, v.y / 24f * contentRect.height);

        // 칸 i 가운데(px)
        Vector2 Cell(int i) => straight
            ? new Vector2((i + 0.5f) / Math.Max(1, target) * contentRect.width, contentRect.height * 0.5f)
            : ToPx(P((i + 0.5f) / Math.Max(1, target)));

        void PlaceOrbs()
        {
            float s = CellSize * 1.52f; // 그림은 칸보다 크게(프로토 152%)
            for (int i = 0; i < orbs.childCount; i++)
            {
                var c = Cell(i);
                var o = orbs[i];
                o.style.position = Position.Absolute;
                o.style.width = s;
                o.style.height = s;
                o.style.left = c.x - s / 2f;
                o.style.top = c.y - s / 2f;
            }
        }

        // 양 끝 9%에서 흐려지는 정도(프로토 mask linear-gradient(90deg, transparent, #000 9%, #000 91%, transparent))
        static float Fade(float x01) => Mathf.Clamp01(Mathf.Min(x01, 1f - x01) / 0.09f);

        void Draw(MeshGenerationContext mgc)
        {
            var r = contentRect;
            if (r.width < 4f || r.height < 4f) return;
            var p = mgc.painter2D;
            if (straight)
            {
                DrawStraight(p, r);
                return;
            }
            const int N = 160;
            var pts = new Vector2[N + 1];
            var len = new float[N + 1];
            for (int i = 0; i <= N; i++)
            {
                pts[i] = ToPx(P(i / (float)N));
                len[i] = i == 0 ? 0f : len[i - 1] + Vector2.Distance(pts[i - 1], pts[i]);
            }
            float total = len[N];

            // 바탕 점선: 길이의 2.2%마다 0.8% 점
            p.lineCap = LineCap.Round;
            p.lineWidth = 1.6f;
            float step = total * 0.022f, dash = Mathf.Max(0.6f, total * 0.008f);
            for (float d = 0; d < total; d += step)
            {
                var a = At(pts, len, d);
                var b = At(pts, len, Mathf.Min(total, d + dash));
                var c = Base;
                c.a *= Fade(a.x / r.width);
                if (c.a <= 0.01f) continue;
                p.strokeColor = c;
                p.BeginPath();
                p.MoveTo(a);
                p.LineTo(b);
                p.Stroke();
            }

            // 진행 선: 마지막 달린 칸 가운데까지(빛 한 겹 + 선)
            if (target > 0 && done > 0)
            {
                float upto = total * ArcFraction(pts, len, (done - 0.5f) / target);
                StrokeAlong(p, pts, len, upto, 6f, new Color(Accent.r, Accent.g, Accent.b, 0.22f), r.width);
                StrokeAlong(p, pts, len, upto, 2.2f, Accent, r.width);
            }

            // 칸: 다음 = 점선 고리, 남은 = 작은 점(둘레 3px 밤 보라)
            float s = CellSize;
            for (int i = done; i < target; i++)
            {
                var c = ToPx(P((i + 0.5f) / target));
                if (i == done)
                {
                    p.fillColor = Hole;
                    p.BeginPath();
                    p.Arc(c, s / 2f, 0f, 360f);
                    p.Fill();
                    p.strokeColor = Accent;
                    p.lineWidth = 1.5f;
                    p.lineCap = LineCap.Butt;
                    const int Dashes = 14;
                    for (int k = 0; k < Dashes; k++)
                    {
                        float a0 = k * 360f / Dashes;
                        p.BeginPath();
                        p.Arc(c, s / 2f - 0.75f, a0, a0 + 360f / Dashes * 0.55f);
                        p.Stroke();
                    }
                }
                else
                {
                    p.fillColor = Hole;
                    p.BeginPath();
                    p.Arc(c, 6.5f, 0f, 360f);
                    p.Fill();
                    p.fillColor = Dot;
                    p.BeginPath();
                    p.Arc(c, 3.5f, 0f, 360f);
                    p.Fill();
                }
            }
        }

        // v2: 첫 칸–마지막 칸 점선(목표 없으면 칸 폭 전체) → 달린 칸까지 시안 선 → 다음 칸 점선 고리·남은 칸 파란 구슬
        void DrawStraight(Painter2D p, Rect r)
        {
            float y = r.height * 0.5f;
            float x0 = target > 0 ? Cell(0).x : 4f, x1 = target > 0 ? Cell(target - 1).x : r.width - 4f;
            p.fillColor = Trail;
            for (float x = x0; x <= x1 + 0.1f; x += 7f)
            {
                p.BeginPath();
                p.Arc(new Vector2(x, y), 1.3f, 0f, 360f);
                p.Fill();
            }
            if (target > 0 && done > 1)
            {
                float xd = Cell(done - 1).x;
                foreach (var (w, c) in new[] { (6f, new Color(Accent.r, Accent.g, Accent.b, 0.22f)), (2.2f, Accent) })
                {
                    p.lineWidth = w;
                    p.lineCap = LineCap.Round;
                    p.strokeColor = c;
                    p.BeginPath();
                    p.MoveTo(new Vector2(x0, y));
                    p.LineTo(new Vector2(xd, y));
                    p.Stroke();
                }
            }
            float s = CellSize;
            for (int i = done; i < target; i++)
            {
                var c = Cell(i);
                if (i == done)
                {
                    p.fillColor = HoleV2;
                    p.BeginPath();
                    p.Arc(c, s / 2f, 0f, 360f);
                    p.Fill();
                    p.strokeColor = Accent;
                    p.lineWidth = 1.8f;
                    p.lineCap = LineCap.Butt;
                    const int Dashes = 14;
                    for (int k = 0; k < Dashes; k++)
                    {
                        float a0 = k * 360f / Dashes;
                        p.BeginPath();
                        p.Arc(c, s / 2f - 0.9f, a0, a0 + 360f / Dashes * 0.55f);
                        p.Stroke();
                    }
                }
                else
                {
                    p.fillColor = HoleV2;
                    p.BeginPath();
                    p.Arc(c, 8.5f, 0f, 360f);
                    p.Fill();
                    p.fillColor = Pending;
                    p.BeginPath();
                    p.Arc(c, 5.5f, 0f, 360f);
                    p.Fill();
                }
            }
        }

        // 곡선 t(0–1, x 기준과 같음)까지의 길이 비율
        static float ArcFraction(Vector2[] pts, float[] len, float t)
        {
            int n = pts.Length - 1;
            int i = Mathf.Clamp(Mathf.RoundToInt(t * n), 0, n);
            return len[n] <= 0 ? 0 : len[i] / len[n];
        }

        static Vector2 At(Vector2[] pts, float[] len, float d)
        {
            int i = Array.BinarySearch(len, d);
            if (i >= 0) return pts[i];
            i = ~i;
            if (i <= 0) return pts[0];
            if (i >= len.Length) return pts[len.Length - 1];
            float k = (d - len[i - 1]) / Mathf.Max(1e-4f, len[i] - len[i - 1]);
            return Vector2.Lerp(pts[i - 1], pts[i], k);
        }

        // 0부터 upto 길이까지 짧은 토막으로(토막마다 끝 흐림 알파)
        static void StrokeAlong(Painter2D p, Vector2[] pts, float[] len, float upto, float width, Color color, float w)
        {
            p.lineWidth = width;
            p.lineCap = LineCap.Round;
            for (int i = 1; i < pts.Length && len[i - 1] < upto; i++)
            {
                var b = len[i] <= upto ? pts[i] : At(pts, len, upto);
                var c = color;
                c.a *= Fade(pts[i - 1].x / w);
                if (c.a <= 0.01f) continue;
                p.strokeColor = c;
                p.BeginPath();
                p.MoveTo(pts[i - 1]);
                p.LineTo(b);
                p.Stroke();
            }
        }
    }
}
