using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Scrun
{
    // 우주 루프 경계 문턱 "궤도 링 터널"(11/28 상준 결정: 링 뼈대 + 구간 재질, 검토 문서 art/review_1127/map_enrich 7장). 팀 코드와 별개(실험 폴더).
    //  - 로고 C를 감싼 궤도 링 모양 고리 ringCount개를 spacing m 간격으로. 가운데는 길 위 centerHeight(아래쪽은 땅에 묻힘)
    //  - v2(11/28 "다듬고 넓혀 줘"): 그리기 호출을 줄이려고 링·바깥 궤도 고리·구간 장식은 정점 색 메쉬 하나(맵 SL_Hard, 손그림풍 조명),
    //    빛 띠·벽 빛줄·결정·유도등은 정점 색 발광 메쉬 하나(맵 SL_LightVC). 구간 차이는 정점 색으로 → 터널 하나 그리기 5번(링·빛·판·출구 빛·번짐)
    //  - 링 사이 반투명 판: 짙은 남색이면 배관 속처럼 답답해서 밝은 회색, 벽에 빛줄 3개를 출구 색으로 이어 "빛 쪽으로 달리는" 느낌
    //  - 출구 빛: 가운데가 밝고 가장자리로 옅어지는 원판 + 더하기 번짐. 러너가 깊이 들어가면 걷힘 → 다음 구간이 켜지는 순간이 안 보임
    //  - 구간 장식(accent): 구름 감김 / 붉은 바위 + 청록 결정 / 이끼 → 서리·고드름 / 에어록 유도등
    // 메쉬·물체는 실행·편집 때 만들고 장면 파일에는 저장하지 않음(DontSaveInEditor)
    [ExecuteAlways]
    public class SpaceLoopBoundaryTunnel : MonoBehaviour
    {
        public enum Accent { None, CloudWrap, RockCrystal, MossFrost, Airlock }

        [SerializeField] Track track;
        [SerializeField] RunnerController runner;
        [Header("모양")]
        public float startDistance = 575f;      // 첫 링(맵 위 거리)
        public int ringCount = 7;
        public float spacing = 5f;
        // 600m·0m에는 맵 메쉬에 합쳐진 옛 링 게이트(길 가운데 기준 반지름 9m 반원 + 8m 빛 관)가 있어 따로 끌 수 없음 →
        // 그 안쪽에 들어가게(링 바깥 꼭대기 ≈ 7.85m). 다섯 곳 모두 같은 크기. 옛 게이트를 빼면 radius 7 · centerHeight 3까지 키울 수 있음
        public float radius = 6.4f;
        public float centerHeight = 1.0f;
        public float tubeRadial = 0.45f, tubeDepth = 1.0f;
        public float orbitRadius = 7.6f, orbitTilt = 24f;
        public Accent accent = Accent.None;
        // 안 A "열린 문"(11/28 상준: 터널은 다음 구간을 멀리서 못 봄): 판·출구 빛·벽 빛줄 없이 링만
        public bool skin = true, exitGlow = true;
        [Header("색(들어가는 쪽 → 나오는 쪽)")]
        public Color ringIn = new Color(0.90f, 0.91f, 0.93f), ringOut = new Color(0.52f, 0.22f, 0.12f);
        public Color lightIn = new Color(1.0f, 0.97f, 0.92f), lightOut = new Color(1.0f, 0.48f, 0.16f);
        public float glowFadeStart = 588f, glowFadeEnd = 601f;
        [Header("재질(편집 도구가 넣음): 링 = SL_Hard, 빛 = SL_LightVC")]
        public Material ringMat, lightMat, skinMat, glowMat;

        const HideFlags Temp = HideFlags.DontSaveInEditor;
        readonly List<Object> temps = new List<Object>();
        GameObject built;
        Material glowInst, haloInst;

        public float EndDistance => startDistance + (ringCount - 1) * spacing;

        void OnEnable()
        {
            if (!track) track = FindAnyObjectByType<SplineTrack>();
            if (!runner) runner = FindAnyObjectByType<RunnerController>();
            Build();
        }

        void OnDisable() => Clear();

        void LateUpdate()
        {
            UpdateGlow();
            if (Application.isPlaying) UpdateNear();
        }

        // 리뷰(#166, 민재): 경계 묶음은 장면 최상위라 SpaceLoopStreamer가 끄지 않음(ADR-0013 "지금 구간 + 이웃만 켬").
        // 실행 중에는 러너가 이 경계 앞 NearBefore m ~ 뒤 NearAfter m 안일 때만 터널 메쉬·꾸미기(Dressing)·BandFx를 켬.
        // 꾸미기·섞임 띠는 경계 앞 150m, 소품은 경계 뒤 70m까지 있어 그보다 넉넉히. 편집 중에는 항상 켜 둠
        const float NearBefore = 220f, NearAfter = 150f;
        bool? nearShown;

        void UpdateNear()
        {
            if (!runner || !track) return;
            float lap = track.LapLength;
            float mid = (startDistance + EndDistance) * 0.5f;
            float delta = Mathf.Repeat(runner.TrackDistance - mid + lap * 0.5f, lap) - lap * 0.5f;   // 경계 가운데 기준(0/3000m 이음 포함)
            bool near = delta > -NearBefore && delta < NearAfter;
            if (nearShown == near) return;
            nearShown = near;
            if (built) built.SetActive(near);
            foreach (Transform child in transform)
                if (child.gameObject != built) child.gameObject.SetActive(near);
        }

        class MB
        {
            public readonly List<Vector3> v = new List<Vector3>(); public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<Color> c = new List<Color>(); public readonly List<int> t = new List<int>();
            public void Tri(int a, int b, int d) { t.Add(a); t.Add(b); t.Add(d); }
        }

        const float LightK = 0.32f;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");   // 매 프레임 부르므로 문자열 대신 ID
        public int DrawCalls => built ? built.GetComponentsInChildren<MeshRenderer>().Length : 0;

        public void Build()
        {
            Clear();
            if (!track) track = FindAnyObjectByType<SplineTrack>();
            if (!track || !ringMat || !lightMat || !skinMat || !glowMat) return;
            built = new GameObject("Built") { hideFlags = Temp };
            built.transform.SetParent(transform, false);
            var solid = new MB(); var lights = new MB();
            var rnd = new System.Random(Mathf.RoundToInt(startDistance));
            for (int i = 0; i < ringCount; i++)
            {
                float t = ringCount > 1 ? (float)i / (ringCount - 1) : 0f;
                var fr = Frame(startDistance + i * spacing);
                var rc = Color.Lerp(ringIn, ringOut, t);
                Ring(solid, fr, radius, radius + tubeRadial, tubeDepth, 64, rc);
                // SL_LightVC 세기 4라 정점 색을 0.32배로(그대로면 하얗게 날아가 구간 색이 안 보였음)
                Ring(lights, fr, radius - 0.08f, radius + 0.01f, tubeDepth * 0.35f, 64, Color.Lerp(lightIn, lightOut, t) * LightK);
                if (i == 0 || i == ringCount - 1 || i == ringCount / 2)   // 바깥 궤도 고리(로고처럼 기울임)
                    Ring(solid, fr * Matrix4x4.Rotate(Quaternion.Euler(0f, orbitTilt * (i % 2 == 0 ? 1f : -1f), 12f)), orbitRadius, orbitRadius + 0.16f, 0.22f, 72, rc * 1.05f);
                AccentAt(solid, lights, fr, i, t, rnd);
            }
            if (skin) WallStrips(lights);
            Part("Rings", Finish(solid, "TunnelRings"), ringMat, ShadowCastingMode.On);
            Part("Lights", Finish(lights, "TunnelLights"), lightMat, ShadowCastingMode.Off);
            if (skin) Part("Skin", Keep(SkinMesh()), skinMat, ShadowCastingMode.On);
            if (!exitGlow) return;
            var grad = RadialTexture();
            glowInst = Keep(new Material(glowMat) { name = "ExitGlow (inst)" }); glowInst.SetTexture("_BaseMap", grad);
            haloInst = Keep(new Material(glowMat) { name = "ExitHalo (inst)" }); haloInst.SetTexture("_BaseMap", grad);
            haloInst.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); haloInst.SetFloat("_DstBlend", (float)BlendMode.One);
            PartAt("ExitGlow", Keep(DiscMesh(radius - 0.05f, 48)), glowInst, Frame(EndDistance + 0.6f));
            PartAt("ExitHalo", Keep(DiscMesh(radius * 1.45f, 48)), haloInst, Frame(EndDistance + 0.9f));
            UpdateGlow();
        }

        public void UpdateGlow()
        {
            if (!glowInst) return;
            float lap = track ? track.LapLength : 3000f;
            float d = runner ? Mathf.Repeat(runner.TrackDistance, lap) : 0f;
            if (d < glowFadeStart - lap * 0.5f) d += lap;   // 0m 경계(2975–3005m)는 결승선을 넘으면 0으로 돌아감
            float a = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(glowFadeStart, glowFadeEnd, d));
            var c = Color.Lerp(lightOut, Color.white, 0.35f) * 1.4f; c.a = 0.97f * a;   // 1보다 큰 색 → 블룸으로 번짐
            glowInst.SetColor(BaseColorId, c);
            var h = Color.Lerp(lightOut, Color.white, 0.2f); h.a = 0.45f * a;
            haloInst.SetColor(BaseColorId, h);
        }

        public void Clear()
        {
            foreach (var o in temps) if (o) Kill(o);
            temps.Clear();
            if (built) Kill(built);
            var old = transform.Find("Built"); if (old) Kill(old.gameObject);
            glowInst = haloInst = null;
        }

        static void Kill(Object o) { if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }
        T Keep<T>(T o) where T : Object { o.hideFlags = Temp; temps.Add(o); return o; }

        Matrix4x4 Frame(float s)
        {
            float sm = Mathf.Repeat(s, track.LapLength);
            var p = track.GetPoint(sm); var f = track.GetForward(sm);
            return Matrix4x4.TRS(p + Vector3.up * centerHeight, Quaternion.LookRotation(f, Vector3.up), Vector3.one);
        }

        Mesh Finish(MB b, string name)
        {
            var m = new Mesh { name = name };
            if (b.v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(b.v); m.SetNormals(b.n); m.SetColors(b.c); m.SetTriangles(b.t, 0); m.RecalculateBounds();
            return Keep(m);
        }

        void Part(string name, Mesh mesh, Material mat, ShadowCastingMode shadows)
        {
            var go = new GameObject(name) { hideFlags = Temp };
            go.transform.SetParent(built.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = shadows;
        }

        void PartAt(string name, Mesh mesh, Material mat, Matrix4x4 m)
        {
            var go = new GameObject(name) { hideFlags = Temp };
            go.transform.SetParent(built.transform, false);
            go.transform.SetPositionAndRotation(m.GetColumn(3), m.rotation);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off;
        }

        Vector3 L(Vector3 world) => transform.InverseTransformPoint(world);
        Vector3 LN(Vector3 world) => transform.InverseTransformDirection(world).normalized;

        // 노멀 쪽에서 볼 때 앞면이 되게 감기
        void Quad(MB b, Vector3 a, Vector3 bb, Vector3 c, Vector3 d, Vector3 nrm, Color col)
        {
            int i = b.v.Count;
            b.v.Add(L(a)); b.v.Add(L(bb)); b.v.Add(L(c)); b.v.Add(L(d));
            var ln = LN(nrm); for (int k = 0; k < 4; k++) { b.n.Add(ln); b.c.Add(col); }
            if (Vector3.Dot(Vector3.Cross(bb - a, c - a), nrm) >= 0f) { b.Tri(i, i + 1, i + 2); b.Tri(i, i + 2, i + 3); }
            else { b.Tri(i, i + 2, i + 1); b.Tri(i, i + 3, i + 2); }
        }

        // 길을 가로지르는 고리(프레임의 xy 평면), 단면 사각형
        void Ring(MB b, Matrix4x4 fr, float r0, float r1, float depth, int seg, Color col)
        {
            float hz = depth * 0.5f;
            var zf = Vector3.forward * hz;
            for (int k = 0; k < seg; k++)
            {
                float a0 = 2f * Mathf.PI * k / seg, a1 = 2f * Mathf.PI * (k + 1) / seg;
                var d0 = new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0f); var d1 = new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0f);
                Quad(b, fr.MultiplyPoint3x4(d0 * r1 - zf), fr.MultiplyPoint3x4(d1 * r1 - zf), fr.MultiplyPoint3x4(d1 * r1 + zf), fr.MultiplyPoint3x4(d0 * r1 + zf), fr.MultiplyVector((d0 + d1).normalized), col);
                Quad(b, fr.MultiplyPoint3x4(d0 * r0 + zf), fr.MultiplyPoint3x4(d1 * r0 + zf), fr.MultiplyPoint3x4(d1 * r0 - zf), fr.MultiplyPoint3x4(d0 * r0 - zf), fr.MultiplyVector(-(d0 + d1).normalized), col);
                Quad(b, fr.MultiplyPoint3x4(d0 * r0 - zf), fr.MultiplyPoint3x4(d1 * r0 - zf), fr.MultiplyPoint3x4(d1 * r1 - zf), fr.MultiplyPoint3x4(d0 * r1 - zf), fr.MultiplyVector(Vector3.back), col);
                Quad(b, fr.MultiplyPoint3x4(d0 * r1 + zf), fr.MultiplyPoint3x4(d1 * r1 + zf), fr.MultiplyPoint3x4(d1 * r0 + zf), fr.MultiplyPoint3x4(d0 * r0 + zf), fr.MultiplyVector(Vector3.forward), col);
            }
        }

        // 덩어리(구름·바위·이끼): 정이십면체를 늘이고 꼭짓점을 조금씩 흔든 것
        void Blob(MB b, Vector3 center, Vector3 size, Color col, System.Random rnd, float jag, bool smooth)
        {
            float g = (1f + Mathf.Sqrt(5f)) / 2f;
            var vs = new[] { new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0), new Vector3(0, -1, g), new Vector3(0, 1, g), new Vector3(0, -1, -g), new Vector3(0, 1, -g), new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1) };
            int[] f = { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
            var noise = new float[vs.Length]; for (int k = 0; k < vs.Length; k++) noise[k] = 1f + jag * ((float)rnd.NextDouble() - 0.5f);
            for (int k = 0; k < f.Length; k += 3)
            {
                var p = new Vector3[3];
                for (int q = 0; q < 3; q++) p[q] = center + Vector3.Scale(vs[f[k + q]].normalized * noise[f[k + q]], size);
                var fn = Vector3.Cross(p[1] - p[0], p[2] - p[0]).normalized;
                if (Vector3.Dot(fn, (p[0] + p[1] + p[2]) / 3f - center) < 0f) { var tmp = p[1]; p[1] = p[2]; p[2] = tmp; fn = -fn; }
                int i = b.v.Count;
                for (int q = 0; q < 3; q++) { b.v.Add(L(p[q])); b.n.Add(LN(smooth ? (p[q] - center) : fn)); b.c.Add(col); }
                // Unity 앞면은 바깥에서 볼 때 시계 방향: Cross(b-a, c-a)가 노멀 쪽이면 (a, b, c)
                b.Tri(i, i + 1, i + 2);
            }
        }

        // 뾰족한 육각기둥(결정·고드름): basePos에서 dir 방향으로 길이 len
        void Spike(MB b, Vector3 basePos, Vector3 dir, float rad, float len, Color col)
        {
            dir.Normalize();
            var s1 = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.right : Vector3.up).normalized; var s2 = Vector3.Cross(dir, s1);
            var tip = basePos + dir * len; var mid = basePos + dir * len * 0.7f;
            for (int k = 0; k < 6; k++)
            {
                float a0 = Mathf.PI * k / 3f, a1 = Mathf.PI * (k + 1) / 3f;
                var o0 = (s1 * Mathf.Cos(a0) + s2 * Mathf.Sin(a0)) * rad; var o1 = (s1 * Mathf.Cos(a1) + s2 * Mathf.Sin(a1)) * rad;
                var nrm = (o0 + o1).normalized;
                Quad(b, basePos + o0, basePos + o1, mid + o1, mid + o0, nrm, col);
                var p0 = mid + o0; var p1 = mid + o1;
                var tn = Vector3.Cross(p1 - p0, tip - p0).normalized; if (Vector3.Dot(tn, nrm) < 0f) tn = -tn;
                int i = b.v.Count;
                b.v.Add(L(p0)); b.v.Add(L(p1)); b.v.Add(L(tip)); for (int q = 0; q < 3; q++) { b.n.Add(LN(tn)); b.c.Add(col); }
                if (Vector3.Dot(Vector3.Cross(p1 - p0, tip - p0), tn) >= 0f) b.Tri(i, i + 1, i + 2); else b.Tri(i, i + 2, i + 1);
            }
        }

        void Box(MB b, Vector3 c, Vector3 right, Vector3 fwd, Vector3 size, Color col)
        {
            right.Normalize(); fwd.Normalize(); var upv = Vector3.Cross(fwd, right).normalized;
            if (Vector3.Dot(upv, Vector3.up) < 0f) upv = -upv;
            Vector3[] ax = { right * size.x * 0.5f, upv * size.y * 0.5f, fwd * size.z * 0.5f };
            for (int k = 0; k < 3; k++)
                for (int sg = -1; sg <= 1; sg += 2)
                {
                    var d = ax[k] * sg; var e1 = ax[(k + 1) % 3]; var e2 = ax[(k + 2) % 3]; var fc = c + d;
                    Quad(b, fc - e1 - e2, fc + e1 - e2, fc + e1 + e2, fc - e1 + e2, d.normalized, col);
                }
        }

        Vector3 OnRing(Matrix4x4 fr, float aDeg, float r) { float a = aDeg * Mathf.Deg2Rad; return fr.MultiplyPoint3x4(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f)); }
        float GroundAngle(float r) => Mathf.Asin(Mathf.Clamp(-centerHeight / r, -1f, 1f)) * Mathf.Rad2Deg;   // 오른쪽 땅에 닿는 각(음수)

        void AccentAt(MB solid, MB lights, Matrix4x4 fr, int i, float t, System.Random rnd)
        {
            float g0 = GroundAngle(radius);
            var up = Vector3.up; var fwd = fr.MultiplyVector(Vector3.forward);
            switch (accent)
            {
                case Accent.CloudWrap:   // 0m: 구름 쪽(나오는 쪽) 링 바깥을 흰 구름이 감쌈
                    if (t < 0.45f) break;
                    for (int k = 0; k < 7; k++)
                    {
                        float a = Mathf.Lerp(g0 + 8f, 180f - g0 - 8f, (k + (float)rnd.NextDouble() * 0.6f) / 7f);
                        var c = OnRing(fr, a, radius + tubeRadial + 0.5f);
                        float s = 0.9f + 0.9f * (float)rnd.NextDouble() * t;
                        Blob(solid, c, new Vector3(s * 1.3f, s * 0.8f, s * 1.1f), new Color(0.97f, 0.98f, 1f), rnd, 0.15f, true);
                    }
                    break;
                case Accent.RockCrystal: // 1200m: 붉은 바위가 링 바깥 아래쪽을 덮고(들어가는 쪽 링), 안쪽 벽 밑에 청록 결정
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float a = side > 0 ? g0 + 12f : 180f - g0 - 12f;
                        float s = 0.55f + 0.3f * (float)rnd.NextDouble();
                        if (t < 0.7f) Blob(solid, OnRing(fr, a, radius + tubeRadial + 0.35f), new Vector3(s * 1.4f, s, s * 1.2f), Color.Lerp(new Color(0.55f, 0.26f, 0.15f), new Color(0.40f, 0.22f, 0.17f), t), rnd, 0.55f, false);
                        if (t > 0.3f)
                        {
                            var right = fr.MultiplyVector(Vector3.right) * side;
                            var bp = fr.MultiplyPoint3x4(new Vector3(side * 5.4f, -centerHeight, 0f));
                            for (int q = 0; q < 3; q++)
                                Spike(lights, bp + right * (0.25f * q) + fwd * (q - 1) * 0.5f, (up + right * (0.35f + 0.15f * q)).normalized, 0.16f + 0.04f * q, 0.9f + 0.5f * (float)rnd.NextDouble(), new Color(0.2f, 0.95f, 0.85f) * 0.45f);
                        }
                    }
                    break;
                case Accent.MossFrost:   // 1800m: 들어가는 쪽 링은 이끼 덩이, 나오는 쪽은 서리 덩이 + 꼭대기에 고드름
                    for (int k = 0; k < 6; k++)
                    {
                        float a = Mathf.Lerp(g0 + 6f, 180f - g0 - 6f, (k + (float)rnd.NextDouble()) / 6f);
                        float s = 0.35f + 0.25f * (float)rnd.NextDouble();
                        var col = t < 0.5f ? Color.Lerp(new Color(0.22f, 0.42f, 0.18f), new Color(0.35f, 0.55f, 0.25f), (float)rnd.NextDouble()) : new Color(0.88f, 0.94f, 1f);
                        Blob(solid, OnRing(fr, a, radius + tubeRadial), new Vector3(s * 1.5f, s, s * 1.2f), col, rnd, 0.3f, true);
                    }
                    if (t >= 0.5f)
                        for (int k = 0; k < 9; k++)
                        {
                            float a = Mathf.Lerp(35f, 145f, (k + 0.5f) / 9f);
                            Spike(solid, OnRing(fr, a, radius - 0.05f), -up, 0.08f + 0.04f * (float)rnd.NextDouble(), 0.5f + 0.7f * (float)rnd.NextDouble(), new Color(0.85f, 0.93f, 1f));
                        }
                    break;
                case Accent.Airlock:     // 2400m: 나오는 쪽 링에 주황 유도등(양쪽 벽 아래)과 마지막 링에 문틀 기둥
                    if (t < 0.4f) break;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var right = fr.MultiplyVector(Vector3.right) * side;
                        Box(lights, fr.MultiplyPoint3x4(new Vector3(side * 5.0f, -centerHeight + 0.5f, 0f)), right, fwd, new Vector3(0.12f, 0.18f, 1.2f), new Color(1f, 0.55f, 0.1f) * 0.45f);
                        if (i == ringCount - 1)
                            Box(solid, fr.MultiplyPoint3x4(new Vector3(side * 5.9f, -centerHeight + 2.6f, 0f)), right, fwd, new Vector3(0.7f, 5.2f, 1.4f), new Color(0.42f, 0.44f, 0.48f));
                    }
                    break;
            }
        }

        // 벽 빛줄 3개(양쪽 어깨·꼭대기): 들어가는 빛 색 → 출구 색
        void WallStrips(MB b)
        {
            float[] angs = { 32f, 90f, 148f };
            int rows = Mathf.Max(2, Mathf.CeilToInt(EndDistance - startDistance) + 1);
            foreach (var aDeg in angs)
                for (int j = 0; j < rows - 1; j++)
                {
                    float s0 = Mathf.Lerp(startDistance, EndDistance, (float)j / (rows - 1)), s1 = Mathf.Lerp(startDistance, EndDistance, (float)(j + 1) / (rows - 1));
                    var f0 = Frame(s0); var f1 = Frame(s1);
                    float r = radius - 0.02f, w = 0.07f, a = aDeg * Mathf.Deg2Rad;
                    var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f); var tan = new Vector3(-Mathf.Sin(a), Mathf.Cos(a), 0f);
                    Quad(b, f0.MultiplyPoint3x4(dir * r - tan * w), f0.MultiplyPoint3x4(dir * r + tan * w), f1.MultiplyPoint3x4(dir * r + tan * w), f1.MultiplyPoint3x4(dir * r - tan * w), f0.MultiplyVector(-dir), Color.Lerp(lightIn, lightOut, (float)j / (rows - 1)) * (LightK * 0.7f));
                }
        }

        // 링 사이 판: 땅 위 호를 길을 따라 1m씩, 양면
        Mesh SkinMesh()
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var tri = new List<int>();
            float r = radius + tubeRadial * 0.5f;
            float a0 = Mathf.Asin(Mathf.Clamp(-centerHeight / r, -1f, 1f));
            int arc = 40;
            int rows = Mathf.Max(2, Mathf.CeilToInt(EndDistance - startDistance) + 1);
            for (int j = 0; j < rows; j++)
            {
                var fr = Frame(Mathf.Lerp(startDistance, EndDistance, (float)j / (rows - 1)));
                for (int k = 0; k <= arc; k++)
                {
                    float a = Mathf.Lerp(a0, Mathf.PI - a0, (float)k / arc);
                    var local = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f);
                    v.Add(L(fr.MultiplyPoint3x4(local))); n.Add(LN(fr.MultiplyVector(-local.normalized)));
                }
            }
            int w = arc + 1;
            for (int j = 0; j < rows - 1; j++)
                for (int k = 0; k < arc; k++)
                {
                    int a = j * w + k, b = a + 1, c = a + w, d = c + 1;
                    tri.Add(a); tri.Add(c); tri.Add(b); tri.Add(b); tri.Add(c); tri.Add(d);
                    tri.Add(a); tri.Add(b); tri.Add(c); tri.Add(b); tri.Add(d); tri.Add(c);
                }
            var m = new Mesh { name = "TunnelSkin" };
            m.SetVertices(v); m.SetNormals(n); m.SetTriangles(tri, 0); m.RecalculateBounds();
            return m;
        }

        static Mesh DiscMesh(float r, int seg)
        {
            var v = new List<Vector3> { Vector3.zero }; var uv = new List<Vector2> { new Vector2(0.5f, 0.5f) }; var tri = new List<int>();
            for (int k = 0; k <= seg; k++) { float a = 2f * Mathf.PI * k / seg; v.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f)); uv.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f)); }
            for (int k = 1; k <= seg; k++) { tri.Add(0); tri.Add(k + 1); tri.Add(k); }
            var m = new Mesh { name = "ExitGlow" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        // 가운데 1 → 가장자리 0.25로 부드럽게 옅어지는 원(알파)
        Texture2D RadialTexture()
        {
            const int S = 64;
            var tex = Keep(new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "ExitGlowGrad" });
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float dx = (x + 0.5f) / S * 2f - 1f, dy = (y + 0.5f) / S * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d); a = a * a * (3f - 2f * a);
                    px[y * S + x] = new Color(1f, 1f, 1f, d < 1f ? Mathf.Lerp(0.25f, 1f, a) : 0f);
                }
            tex.SetPixels(px); tex.Apply();
            return tex;
        }
    }
}
