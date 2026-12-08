using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Scrun.App
{
    // 달리는 중 왼쪽 아래 미니맵(계획 0114에서 위에서 아래로, BL-12 ③, 계획 0041 → 0099 "내 주변 확대 + 전체 루프 작게").
    // 진행 방향이 늘 위인 확대 지도: 내 뒤 70 m부터 앞 230 m까지 코스를 구간 색으로 그리고, 사람마다 점·이름표(친구·바로 앞·바로 뒤),
    // 지도 밖 앞·뒤 한 명씩(친구 먼저)은 위·아래 가장자리에. 오른쪽 위 작은 칸에 루프 전체.
    // 코스 모양은 섬이 넘긴 RunLink.RouteShape(위에서 본 x·z, i번째 = i/개수 × 한 바퀴). 누구를 어디에 그릴지는 MinimapLayout.
    //   map.Set(shape, lap, myLapM, runners);   // 매 프레임
    public sealed class LoopMinimap : VisualElement
    {
        const float BehindM = MinimapLayout.BehindRangeM, AheadM = MinimapLayout.AheadRangeM;
        const float MeFromBottom = 44f;  // 내 화살표 자리(칸 아래에서 px). 아래에 뒤 범위 + 가장자리 줄 자리
        const float TopPad = 16f;        // 앞 AheadM이 닿는 위 여백(px)
        const float MeX = 0.42f;         // 내 화살표 가로 자리(왼쪽에서 비율, 오른쪽에 이름표 자리)
        const float TurnSec = 0.25f;     // 지도 돌기를 부드럽게(이만큼의 시간 상수)
        const float LabelGapPx = 13f;    // 이름표 줄 사이 최소
        const float LabelHalfPx = 8f;    // 이름표 높이 절반(가운데 y → 위 y)
        const float EdgeBandPx = 17f;    // 위·아래 가장자리 줄이 차지하는 높이
        const float LineStepM = 6f;      // 길을 이만큼마다 끊어 그림
        const float DotPx = 3.3f;        // 다른 사람 점 반지름(친구·사람·봇 같음)
        // 길 폭(px): 색 길 + 둘레 어두운 테. 7·12는 점보다 조금 넓어 길로 안 보였음(계획 0114)
        internal const float RoadPx = 16f, RoadOutlinePx = 22f;
        const float RoadHalfPx = RoadOutlinePx * 0.5f;     // 길 가운데에서 테 바깥까지
        const float BesideRoadPx = RoadHalfPx + 3f;        // 이름표·구간 이름이 길 가장자리 밖에서 시작하는 거리(길 가운데에서)
        const float TickDotPx = 1.6f;                      // 100 m 눈금 점 반지름(길이 넓어져 1.3에서 키움)

        static readonly Color Outline = new Color(0f, 0f, 0f, 0.45f);
        static readonly Color Ring = new Color32(11, 16, 32, 255);
        static readonly Color Tick = new Color32(11, 16, 32, 190);
        // 친구 노랑: USS .hud-mm-label--friend·.hud-mm-edge--friend와 같은 값(바꿀 때 셋 다)
        static readonly Color Friend = new Color32(255, 201, 61, 255);
        static readonly Color Person = Color.white;
        static readonly Color Bot = new Color32(154, 163, 184, 255);
        static readonly Color Me = new Color32(46, 115, 245, 255);
        static readonly Color MeHalo = new Color32(46, 115, 245, 77);
        // 구간 색: 구름 위·화성·숲 호수·얼음·달 기지(CourseText.Zones 순서). 상준이 UI Kit 값으로 맞춤
        static readonly Color[] ZoneColors =
        {
            new Color32(142, 197, 255, 255), new Color32(240, 122, 69, 255), new Color32(76, 208, 142, 255),
            new Color32(184, 240, 255, 255), new Color32(211, 211, 224, 255),
        };
        static readonly MinimapKind[] DrawOrder = { MinimapKind.Bot, MinimapKind.Person, MinimapKind.Friend }; // 친구가 맨 위

        readonly VisualElement canvas, inset;
        readonly MinimapLayout placer = new MinimapLayout();
        readonly string[] zoneNames = CourseText.Zones;
        readonly string startName; // 고리의 시작 = 첫 구간 시작: "출발 · 구름 위"
        readonly List<NameTag> tags = new List<NameTag>();
        readonly Label[] zoneLabels = new Label[3];
        readonly EdgeRow edgeAhead, edgeBehind;
        readonly List<(Vector2 at, MinimapKind kind)> dots = new List<(Vector2, MinimapKind)>();
        readonly List<float> ribbonM = new List<float>(); // Ribbon이 매 프레임 다시 씀(새로 만들지 않게)
        readonly List<(Vector2 at, int index, float gap)> pending = new List<(Vector2, int, float)>();
        readonly List<float> tagYs = new List<float>();

        Vector2[] shape;
        Vector2 min, max;
        float lap, me = float.NaN, lastMe = float.NaN;
        IReadOnlyList<MinimapRunner> runners = Array.Empty<MinimapRunner>();
        float heading = float.NaN; // 코스 진행 방향(월드 x·z 각도, 라디안), 부드럽게 따라감
        float lastTime;
        // 이번 그림의 변환(월드 → 칸): 내 월드 자리, 돌림, 배율, 내 화살표 화면 자리
        Vector2 meWorld, meScreen;
        float cos, sin, scale;
        bool ready;
        float tagTop, tagBottom;   // 이번 이름표 줄의 맨 위·맨 아래(가운데 y)
        int tagsUsed, zonesUsed;   // 이번 그림에 쓴 이름표·구간 이름 수(나머지는 숨김)

        // 사람 이름표 하나(다시 씀). 글자는 보이는 값이 바뀔 때만 새로 만듦(매 프레임 문자열을 만들지 않게)
        sealed class NameTag
        {
            public Label Label;
            public string Name;
            public int Key = int.MinValue;
            public bool Friend;
        }

        public LoopMinimap()
        {
            startName = "출발 · " + (zoneNames.Length > 0 ? zoneNames[0] : "");
            pickingMode = PickingMode.Ignore;
            AddToClassList("hud-mm");

            canvas = Layer("hud-mm-canvas");
            canvas.generateVisualContent += DrawMap;
            Add(canvas);

            for (int i = 0; i < zoneLabels.Length; i++) Add(zoneLabels[i] = Text("hud-mm-zone"));

            edgeAhead = new EdgeRow(up: true);
            edgeBehind = new EdgeRow(up: false);
            Add(edgeAhead.Row);
            Add(edgeBehind.Row);

            inset = Layer("hud-mm-inset");
            inset.generateVisualContent += DrawInset;
            Add(inset);

            RegisterCallback<GeometryChangedEvent>(_ => Recompute());
        }

        public bool HasShape => shape != null && shape.Length >= 2 && lap > 0f;

        int ZoneCount => Mathf.Max(1, zoneNames.Length);
        float ZoneLength => lap / ZoneCount;

        public void Set(Vector2[] routeShape, float lapM, float myLapM, IReadOnlyList<MinimapRunner> others)
        {
            if (!ReferenceEquals(routeShape, shape))
            {
                shape = routeShape;
                heading = float.NaN;
                if (shape != null && shape.Length > 0)
                {
                    min = max = shape[0];
                    foreach (var p in shape)
                    {
                        min = Vector2.Min(min, p);
                        max = Vector2.Max(max, p);
                    }
                }
            }
            lap = lapM;
            me = myLapM;
            runners = others ?? Array.Empty<MinimapRunner>();
            UpdateHeading();
            Recompute();
        }

        // 코스 진행 방향을 부드럽게 따라감. 처음·순간이동(50 m 넘게 뜀)이면 바로 맞춤
        void UpdateHeading()
        {
            float now = Time.unscaledTime;
            float dt = Mathf.Max(0f, now - lastTime);
            lastTime = now;
            if (!HasShape || float.IsNaN(me)) return;
            Vector2 dir = WorldAt(me + 15f) - WorldAt(me - 5f);
            if (dir.sqrMagnitude < 1e-6f) return;
            float target = Mathf.Atan2(dir.y, dir.x);
            bool jump = float.IsNaN(lastMe) || Mathf.Abs(LoopMath.Delta(lastMe, me, lap)) > 50f;
            lastMe = me;
            if (float.IsNaN(heading) || jump)
            {
                heading = target;
                return;
            }
            float diff = Mathf.DeltaAngle(heading * Mathf.Rad2Deg, target * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            heading += diff * (1f - Mathf.Exp(-dt / TurnSec));
        }

        // 코스 위 거리(m, 바퀴를 넘어도 됨) → 위에서 본 월드 x·z. 점 사이는 곧게 이음
        Vector2 WorldAt(float d)
        {
            float t = LoopMath.Wrap(d, lap) / lap * shape.Length;
            int i = Mathf.FloorToInt(t) % shape.Length;
            return Vector2.Lerp(shape[i], shape[(i + 1) % shape.Length], t - Mathf.Floor(t));
        }

        // 월드 → 칸: 내 자리를 meScreen에, 진행 방향을 위로
        Vector2 ToMap(Vector2 world)
        {
            Vector2 v = world - meWorld;
            float x = cos * v.x - sin * v.y, y = sin * v.x + cos * v.y;
            return new Vector2(meScreen.x + x * scale, meScreen.y - y * scale);
        }

        Vector2 MapAt(float d) => ToMap(WorldAt(d));

        void Recompute()
        {
            var r = contentRect;
            ready = HasShape && !float.IsNaN(me) && !float.IsNaN(heading) && r.width > 40f && r.height > MeFromBottom + TopPad + 20f;
            tagsUsed = zonesUsed = 0;
            dots.Clear();
            if (!ready)
            {
                HideUnused(false, false);
                canvas.MarkDirtyRepaint();
                inset.MarkDirtyRepaint();
                return;
            }

            meWorld = WorldAt(me);
            meScreen = new Vector2(r.width * MeX, r.height - MeFromBottom);
            scale = (meScreen.y - TopPad) / AheadM;
            float rot = Mathf.PI * 0.5f - heading; // 진행 방향 → 화면 위
            cos = Mathf.Cos(rot);
            sin = Mathf.Sin(rot);

            placer.Place(me, lap, runners);

            pending.Clear();
            foreach (var kind in DrawOrder)
            {
                for (int i = 0; i < placer.OnMap.Count; i++)
                {
                    var p = placer.OnMap[i];
                    if (runners[p.Index].Kind != kind) continue;
                    Vector2 at = MapAt(me + p.Gap);
                    dots.Add((at, kind));
                    if (p.HasLabel) pending.Add((at, p.Index, p.Gap));
                }
            }
            PlaceTags(r);
            PlaceZoneLabels();
            bool ahead = PlaceEdge(edgeAhead, placer.EdgeAhead, r, tagTop > EdgeBandPx);
            bool behind = PlaceEdge(edgeBehind, placer.EdgeBehind, r, tagBottom < r.height - EdgeBandPx);
            HideUnused(ahead, behind);

            canvas.MarkDirtyRepaint();
            inset.MarkDirtyRepaint();
        }

        // 이름표: 점 오른쪽, 위에서부터 겹치지 않게 아래로 밀고, 아래 가장자리 줄 자리를 넘으면 줄 전체를 위로
        void PlaceTags(Rect r)
        {
            pending.Sort((a, b) =>
            {
                int c = a.at.y.CompareTo(b.at.y);
                return c != 0 ? c : a.index.CompareTo(b.index);
            });
            tagYs.Clear();
            float lastY = float.NegativeInfinity;
            foreach (var t in pending)
            {
                lastY = Mathf.Max(t.at.y, lastY + LabelGapPx);
                tagYs.Add(lastY);
            }
            float maxY = r.height - EdgeBandPx - LabelHalfPx;
            float shift = pending.Count > 0 ? Mathf.Max(0f, lastY - maxY) : 0f;

            for (int i = 0; i < pending.Count; i++)
            {
                var (at, index, gap) = pending[i];
                var who = runners[index];
                var tag = TagAt(i);
                int key = MinimapLayout.TextKey(gap);
                if (!ReferenceEquals(tag.Name, who.Name) || tag.Key != key)
                {
                    tag.Name = who.Name;
                    tag.Key = key;
                    tag.Label.text = MinimapLayout.LabelText(who.Name, gap);
                }
                bool friend = who.Kind == MinimapKind.Friend;
                if (tag.Friend != friend)
                {
                    tag.Friend = friend;
                    tag.Label.EnableInClassList("hud-mm-label--friend", friend);
                }
                // 점 오른쪽. 오른쪽 위 작은 루프 칸에 가리면 점 왼쪽(너비는 지난 배치 값)
                float top = tagYs[i] - shift - LabelHalfPx, w = tag.Label.resolvedStyle.width, x = at.x + BesideRoadPx;
                if (!float.IsNaN(w) && top < inset.layout.yMax && x + w > inset.layout.xMin) x = at.x - BesideRoadPx - w;
                Show(tag.Label, x, top);
            }
            tagsUsed = pending.Count;
            tagTop = pending.Count > 0 ? tagYs[0] - shift : float.PositiveInfinity;
            tagBottom = pending.Count > 0 ? lastY - shift : float.NegativeInfinity;
        }

        NameTag TagAt(int i)
        {
            while (tags.Count <= i)
            {
                var l = Text("hud-mm-label");
                Insert(IndexOf(inset), l); // 작은 루프 칸 아래
                tags.Add(new NameTag { Label = l });
            }
            return tags[i];
        }

        // 구간 경계마다 구간 이름(길 왼쪽, 사람 이름표는 오른쪽), 출발점은 "출발 · 구름 위"
        void PlaceZoneLabels()
        {
            float zl = ZoneLength;
            float from = me - BehindM, to = me + AheadM;
            for (float m = Mathf.Ceil(from / zl) * zl; m <= to && zonesUsed < zoneLabels.Length; m += zl)
            {
                Vector2 at = MapAt(m);
                int z = ZoneOf(m + 1f);
                var l = zoneLabels[zonesUsed++];
                string name = z == 0 ? startName : zoneNames[z];
                if (l.text != name) l.text = name;
                // 너비는 지난 배치 값(글자가 바뀐 첫 프레임만 조금 어긋남)
                float w = l.resolvedStyle.width;
                Show(l, at.x - BesideRoadPx - (float.IsNaN(w) ? 0f : w), at.y - 7f);
            }
        }

        // 지도 밖 앞·뒤 한 명. room: 그 가장자리에 지도 위 이름표가 와 있지 않음(가까운 사람이 먼저)
        bool PlaceEdge(EdgeRow row, MinimapEdge edge, Rect r, bool room)
        {
            if (!edge.Has || !room) return false;
            row.Show(runners[edge.Index], edge.Gap, r.width * MeX);
            return true;
        }

        int ZoneOf(float d) => Mathf.Clamp((int)(LoopMath.Wrap(d, lap) / ZoneLength), 0, ZoneCount - 1);

        static Color ZoneColor(int z) => ZoneColors[z % ZoneColors.Length];

        static Color KindColor(MinimapKind k) => k == MinimapKind.Friend ? Friend : k == MinimapKind.Bot ? Bot : Person;

        void DrawMap(MeshGenerationContext ctx)
        {
            if (!ready) return;
            var p = ctx.painter2D;
            float from = me - BehindM - 40f, to = me + AheadM + 60f;

            // 길: 둘레 테(끝 둥글게) 위에 구간 색 띠
            Ribbon(p, from, to, Outline, RoadOutlinePx, true);
            float zl = ZoneLength;
            for (float m = Mathf.Floor(from / zl) * zl; m < to; m += zl)
                Ribbon(p, Mathf.Max(m, from), Mathf.Min(m + zl, to), ZoneColor(ZoneOf(m + 1f)), RoadPx, false);
            p.lineJoin = LineJoin.Round;

            // 100 m 눈금(구간 경계는 빼고)
            for (float m = Mathf.Ceil(from / 100f) * 100f; m < to; m += 100f)
            {
                float inZone = LoopMath.Wrap(m, zl);
                if (inZone < 5f || zl - inZone < 5f) continue;
                Dot(p, MapAt(m), TickDotPx, Tick);
            }
            // 출발·도착 선: 길을 가로지르는 흑백 체크
            for (float m = Mathf.Ceil(from / lap) * lap; m <= to; m += lap) StartLine(p, m);

            // 나: 반투명 원 + 위를 향한 화살표. 다른 사람 점은 그 위에(내 바로 앞뒤 사람이 화살표에 가리지 않게)
            Dot(p, meScreen, 9f, MeHalo);
            p.BeginPath();
            p.MoveTo(meScreen + new Vector2(0f, -9f));
            p.LineTo(meScreen + new Vector2(6.5f, 5.5f));
            p.LineTo(meScreen + new Vector2(0f, 2.8f));
            p.LineTo(meScreen + new Vector2(-6.5f, 5.5f));
            p.ClosePath();
            p.fillColor = Me;
            p.Fill();
            p.strokeColor = Color.white;
            p.lineWidth = 1.6f;
            p.Stroke();

            // 다른 사람: 작은 점(진짜 자리, 붙어 뛰면 겹쳐 보임). 크기는 모두 같고 색으로만 구분(12/05 민재)
            foreach (var (at, kind) in dots)
            {
                Dot(p, at, DotPx + 1.1f, Ring);
                Dot(p, at, DotPx, KindColor(kind));
            }
        }

        // 길 한 토막을 띠 모양 다각형 하나로 채움(계획 0114). 선(Stroke)으로 그리면 꺾는 곳마다 조각 끝의 흐린 가장자리(안티에일리어싱)가
        // 길을 가로지르는 실금으로 보였음(넓은 길·반투명 테에서 잘 보임). 꺾는 곳 안쪽 반지름이 길 폭 절반(11px)보다 작으면 안쪽이 접히지만,
        // 코스 굽이는 그보다 완만함. 끝 둥글게는 반원을 다각형에 넣음(따로 원을 채우면 반투명 테가 겹친 곳만 진해짐)
        void Ribbon(Painter2D p, float from, float to, Color color, float width, bool roundEnds)
        {
            if (to <= from) return;
            ribbonM.Clear();
            for (float m = from; m < to; m += LineStepM) ribbonM.Add(m);
            ribbonM.Add(to);
            int n = ribbonM.Count;
            float h = width * 0.5f;
            p.fillColor = color;
            p.BeginPath();
            Vector2 c0 = MapAt(from), l0 = LeftAt(from);
            p.MoveTo(c0 - l0 * h);
            if (roundEnds) Cap(p, c0, -l0, -TangentAt(from), h);
            p.LineTo(c0 + l0 * h);
            for (int i = 1; i < n; i++) p.LineTo(MapAt(ribbonM[i]) + LeftAt(ribbonM[i]) * h);
            Vector2 c1 = MapAt(to), l1 = LeftAt(to);
            if (roundEnds) Cap(p, c1, l1, TangentAt(to), h);
            p.LineTo(c1 - l1 * h);
            for (int i = n - 2; i >= 1; i--) p.LineTo(MapAt(ribbonM[i]) - LeftAt(ribbonM[i]) * h);
            p.ClosePath();
            p.Fill();
        }

        // 길 방향(화면). 이웃 점이 아니라 그 자리 앞뒤 0.5 m로 재서, 두 구간 띠가 만나는 끝의 방향이 같게(틈·겹침 없음)
        Vector2 TangentAt(float m)
        {
            var d = MapAt(m + 0.5f) - MapAt(m - 0.5f);
            return d.sqrMagnitude > 1e-8f ? d.normalized : Vector2.up;
        }

        Vector2 LeftAt(float m)
        {
            var t = TangentAt(m);
            return new Vector2(-t.y, t.x);
        }

        // 반원 끝: c + side·h에서 바깥(outward)을 지나 c − side·h 바로 앞까지의 점(양 끝 점은 부르는 쪽이 넣음)
        static void Cap(Painter2D p, Vector2 c, Vector2 side, Vector2 outward, float h)
        {
            const int Steps = 8;
            for (int k = 1; k < Steps; k++)
            {
                float a = Mathf.PI * k / Steps;
                p.LineTo(c + (side * Mathf.Cos(a) + outward * Mathf.Sin(a)) * h);
            }
        }

        void StartLine(Painter2D p, float m)
        {
            Vector2 a = MapAt(m), b = MapAt(m + 5f);
            Vector2 along = (b - a).sqrMagnitude > 1e-6f ? (b - a).normalized : Vector2.up;
            Vector2 n = new Vector2(-along.y, along.x);
            p.lineCap = LineCap.Butt;
            p.lineWidth = 3f;
            const int Cells = 4;
            const float Half = RoadHalfPx; // 길 폭 끝까지
            for (int i = 0; i < Cells; i++)
            {
                float s0 = -Half + 2f * Half * i / Cells, s1 = -Half + 2f * Half * (i + 1) / Cells;
                p.strokeColor = i % 2 == 0 ? Color.white : Ring;
                p.BeginPath();
                p.MoveTo(a + n * s0);
                p.LineTo(a + n * s1);
                p.Stroke();
            }
        }

        // 오른쪽 위 작은 칸: 루프 전체(위에서 본 그대로, +z가 위)와 내 자리만(12/05 민재: 다른 사람 점은 칸이 작아 어지러움)
        void DrawInset(MeshGenerationContext ctx)
        {
            if (!ready) return;
            var r = inset.contentRect;
            const float Pad = 5f;
            Vector2 size = max - min;
            float s = Mathf.Min((r.width - 2 * Pad) / Mathf.Max(1f, size.x), (r.height - 2 * Pad) / Mathf.Max(1f, size.y));
            Vector2 c = (min + max) * 0.5f, mid = r.center;
            Vector2 Fit(Vector2 w) => new Vector2(mid.x + (w.x - c.x) * s, mid.y - (w.y - c.y) * s);

            var p = ctx.painter2D;
            p.lineJoin = LineJoin.Round;
            p.strokeColor = Outline;
            p.lineWidth = 4.5f;
            p.BeginPath();
            p.MoveTo(Fit(shape[0]));
            for (int i = 1; i < shape.Length; i++) p.LineTo(Fit(shape[i]));
            p.ClosePath();
            p.Stroke();

            int zones = ZoneCount;
            p.lineWidth = 2.2f;
            for (int z = 0; z < zones; z++)
            {
                int i0 = z * shape.Length / zones, i1 = (z + 1) * shape.Length / zones;
                p.strokeColor = ZoneColor(z);
                p.BeginPath();
                p.MoveTo(Fit(shape[i0]));
                for (int i = i0 + 1; i <= i1; i++) p.LineTo(Fit(shape[i % shape.Length]));
                p.Stroke();
            }

            Vector2 mine = Fit(meWorld);
            Dot(p, mine, 3.2f, Color.white);
            Dot(p, mine, 2.2f, Me);
        }

        static void Dot(Painter2D p, Vector2 at, float r, Color color)
        {
            p.fillColor = color;
            p.BeginPath();
            p.Arc(at, r, Angle.Degrees(0f), Angle.Degrees(360f));
            p.ClosePath();
            p.Fill();
        }

        // 이번 그림에 안 쓴 글자만 숨김(쓴 것을 숨겼다 다시 켜면 매 프레임 배치를 다시 함)
        void HideUnused(bool ahead, bool behind)
        {
            for (int i = tagsUsed; i < tags.Count; i++) tags[i].Label.style.display = DisplayStyle.None;
            for (int i = zonesUsed; i < zoneLabels.Length; i++) zoneLabels[i].style.display = DisplayStyle.None;
            if (!ahead) edgeAhead.Hide();
            if (!behind) edgeBehind.Hide();
        }

        static void Show(VisualElement e, float x, float y)
        {
            e.style.translate = new Translate(x, y);
            e.style.display = DisplayStyle.Flex;
        }

        static VisualElement Layer(string cls)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.AddToClassList(cls);
            return e;
        }

        static Label Text(string cls)
        {
            var l = new Label { pickingMode = PickingMode.Ignore };
            l.AddToClassList(cls);
            l.style.display = DisplayStyle.None;
            return l;
        }

        // 위·아래 가장자리 줄: ▲/▼ 삼각형(글꼴에 없을 수 있어 직접 그림) + "상준 410m 앞"
        sealed class EdgeRow
        {
            public readonly VisualElement Row;
            readonly VisualElement tri;
            readonly Label text;
            string name;
            int key = int.MinValue;

            public EdgeRow(bool up)
            {
                Row = Layer("hud-mm-edge");
                Row.AddToClassList(up ? "hud-mm-edge--ahead" : "hud-mm-edge--behind");
                Row.style.display = DisplayStyle.None;
                tri = Layer("hud-mm-edge-tri");
                tri.generateVisualContent += ctx => DrawTriangle(ctx, up);
                Row.Add(tri);
                text = new Label { pickingMode = PickingMode.Ignore };
                text.AddToClassList("hud-mm-edge-text");
                Row.Add(text);
            }

            public void Show(MinimapRunner who, float gap, float x)
            {
                int k = MinimapLayout.TextKey(gap);
                if (!ReferenceEquals(name, who.Name) || key != k)
                {
                    name = who.Name;
                    key = k;
                    text.text = MinimapLayout.LabelText(who.Name, gap);
                }
                bool friend = who.Kind == MinimapKind.Friend;
                if (Row.ClassListContains("hud-mm-edge--friend") != friend)
                {
                    Row.EnableInClassList("hud-mm-edge--friend", friend);
                    tri.MarkDirtyRepaint(); // 삼각형 색은 글자색(USS)을 따라 다시 그림
                }
                Row.style.left = x;
                Row.style.display = DisplayStyle.Flex;
            }

            public void Hide() => Row.style.display = DisplayStyle.None;

            void DrawTriangle(MeshGenerationContext ctx, bool up)
            {
                var r = tri.contentRect;
                var p = ctx.painter2D;
                p.fillColor = tri.resolvedStyle.color;
                p.BeginPath();
                if (up)
                {
                    p.MoveTo(new Vector2(r.center.x, r.yMin));
                    p.LineTo(new Vector2(r.xMax, r.yMax));
                    p.LineTo(new Vector2(r.xMin, r.yMax));
                }
                else
                {
                    p.MoveTo(new Vector2(r.xMin, r.yMin));
                    p.LineTo(new Vector2(r.xMax, r.yMin));
                    p.LineTo(new Vector2(r.center.x, r.yMax));
                }
                p.ClosePath();
                p.Fill();
            }
        }
    }
}
