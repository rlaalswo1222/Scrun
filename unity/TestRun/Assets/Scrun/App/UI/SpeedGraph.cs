using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.UIElements.Experimental;

namespace Scrun.App
{
    // 기록 상세(F-03)의 "속도 변화" 그래프(계획 0051 → 0091 PR 4, 상준 프로토 12/03 records.js speedChart).
    // 하늘색 선(--text-brand) + 아래 옅은 채움(16%), 평균 점선, 오른쪽 km/h 눈금과 가로 눈금선, 아래 분 눈금.
    // 처음엔 선이 왼쪽부터 그려짐(Reveal). 글자(눈금 숫자)는 Label 자식, 선·면은 Painter2D
    //   graph.Set(detail.SpeedSeries.SpeedsKmh, seconds);
    public sealed class SpeedGraph : VisualElement
    {
        public const float AxisW = 24f;   // 오른쪽 눈금 숫자 칸(프로토 321 − 297)
        public const float TopPad = 8f;   // 위 "km/h" 자리(프로토 viewBox -8)
        const int MaxPoints = 120;
        static readonly Color Line = new Color32(125, 184, 255, 255);        // --text-brand
        static readonly Color Fill = new Color32(125, 184, 255, 41);         // --text-brand 16%
        static readonly Color Grid = new Color32(255, 255, 255, 20);         // 눈금선(유리 구분선 .08)
        static readonly Color AvgLine = new Color32(205, 212, 232, 255);     // --text-secondary

        readonly VisualElement plot, yLabels, xRow;
        List<float> points = new List<float>();
        List<int> ticks = new List<int>();
        float bot, top;
        float shown = 1f; // 선을 왼쪽부터 그린 비율(0–1)

        public float Avg { get; private set; }
        public float Max { get; private set; }
        public bool HasData => points.Count >= 2 && Max > 0f;

        public SpeedGraph()
        {
            pickingMode = PickingMode.Ignore;
            plot = new VisualElement { name = "graph-plot", pickingMode = PickingMode.Ignore };
            plot.AddToClassList("rr-graph-plot");
            plot.generateVisualContent += Draw;
            plot.RegisterCallback<GeometryChangedEvent>(_ => PlaceTicks());
            yLabels = new VisualElement { pickingMode = PickingMode.Ignore };
            yLabels.AddToClassList("rr-graph-ys");
            plot.Add(yLabels);
            Add(plot);
            xRow = new VisualElement { name = "graph-x", pickingMode = PickingMode.Ignore };
            xRow.AddToClassList("rr-graph-x");
            xRow.style.marginRight = AxisW;
            Add(xRow);
        }

        // 속도(칸마다 km/h)와 그 기록의 길이(초, 아래 분 눈금)
        public void Set(IReadOnlyList<float> speedsKmh, double seconds)
        {
            points = RunResultText.Downsample(speedsKmh, MaxPoints);
            Avg = RunResultText.Mean(speedsKmh);
            Max = 0f; // 최고는 원본 칸에서(줄이면 튄 값이 깎임). 평균도 원본
            if (speedsKmh != null) foreach (var v in speedsKmh) Max = Mathf.Max(Max, v);
            (bot, top) = RunResultText.GraphRange(points);
            ticks = RunResultText.SpeedTicks(bot, top);

            yLabels.Clear();
            yLabels.Add(UiExtensions.Text("km/h", "rr-graph-unit"));
            foreach (var v in ticks) yLabels.Add(UiExtensions.Text(v.ToString(), "rr-graph-y"));

            xRow.Clear();
            int minutes = RunResultText.GraphMinutes(seconds);
            var xs = RunResultText.MinuteTicks(minutes);
            for (int i = 0; i < xs.Count; i++)
            {
                var l = UiExtensions.Text(xs[i] + "분", "rr-graph-xl");
                double at = xs[i] / (double)minutes;
                l.style.left = Length.Percent((float)(at * 100.0));
                l.style.translate = new Translate(Length.Percent(i == 0 ? 0f : at > 0.9 ? -100f : -50f), 0f);
                xRow.Add(l);
            }
            PlaceTicks();
            plot.MarkDirtyRepaint();
        }

        // 눈금 숫자를 그 높이에(칸 크기가 정해진 뒤)
        void PlaceTicks()
        {
            float h = plot.contentRect.height;
            if (float.IsNaN(h) || h <= TopPad) return;
            for (int i = 0; i < ticks.Count; i++)
            {
                var l = yLabels[i + 1];
                l.style.top = Y(ticks[i], h) - 8f; // 숫자 가운데를 선에(글자 12px, 줄 높이 16)
            }
        }

        // 선이 왼쪽에서 오른쪽으로 그려짐(.25초 뒤 시작, .9초, cubic-bezier(.2, 0, 0, 1))
        public void Reveal(long delayMs = 250, int ms = 900)
        {
            shown = 0f;
            plot.MarkDirtyRepaint();
            schedule.Execute(() =>
                experimental.animation.Start(0f, 1f, ms, (e, t) =>
                {
                    shown = ScreenTransitions.CubicBezier(0.2f, 0f, 0f, 1f, t);
                    plot.MarkDirtyRepaint();
                }).Ease(Easing.Linear).OnCompleted(() =>
                {
                    shown = 1f;
                    plot.MarkDirtyRepaint();
                })).ExecuteLater(delayMs);
        }

        float Y(float v, float h) => TopPad + (top - v) / (top - bot) * (h - TopPad);

        void Draw(MeshGenerationContext ctx)
        {
            var r = plot.contentRect;
            float w = r.width - AxisW, h = r.height;
            if (!HasData || w <= 2f || h <= TopPad + 2f) return;
            var p = ctx.painter2D;

            // 가로 눈금선
            p.lineWidth = 1f;
            p.strokeColor = Grid;
            foreach (var v in ticks)
            {
                p.BeginPath();
                p.MoveTo(new Vector2(0f, Y(v, h)));
                p.LineTo(new Vector2(w, Y(v, h)));
                p.Stroke();
            }

            // 그린 비율까지의 점(마지막 점은 칸 사이를 이어 자름)
            float last = (points.Count - 1) * Mathf.Clamp01(shown);
            int whole = Mathf.FloorToInt(last);
            var pts = new List<Vector2>(whole + 2);
            for (int i = 0; i <= whole; i++) pts.Add(At(i, w, h));
            if (whole < points.Count - 1 && last > whole)
                pts.Add(Vector2.Lerp(At(whole, w, h), At(whole + 1, w, h), last - whole));

            if (pts.Count >= 2)
            {
                p.fillColor = Fill;
                p.BeginPath();
                p.MoveTo(new Vector2(pts[0].x, h));
                foreach (var pt in pts) p.LineTo(pt);
                p.LineTo(new Vector2(pts[pts.Count - 1].x, h));
                p.ClosePath();
                p.Fill();
            }

            // 평균 점선(4 4)
            p.lineWidth = 1.2f;
            p.strokeColor = AvgLine;
            p.lineCap = LineCap.Butt;
            float ya = Y(Avg, h);
            p.BeginPath();
            for (float x = 0f; x < w; x += 8f)
            {
                p.MoveTo(new Vector2(x, ya));
                p.LineTo(new Vector2(Mathf.Min(w, x + 4f), ya));
            }
            p.Stroke();

            if (pts.Count < 2) return;
            p.lineWidth = 2.4f;
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;
            p.strokeColor = Line;
            p.BeginPath();
            p.MoveTo(pts[0]);
            for (int i = 1; i < pts.Count; i++) p.LineTo(pts[i]);
            p.Stroke();
        }

        Vector2 At(int i, float w, float h) => new Vector2(w * i / (points.Count - 1), Y(points[i], h));
    }
}
