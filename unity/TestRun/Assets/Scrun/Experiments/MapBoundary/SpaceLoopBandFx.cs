using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Scrun
{
    // 경계 섞임 띠(안 A, 11/28 상준 결정 "섞임 띠 + 열린 문")의 보조 연출. 팀 코드와 별개(실험 폴더).
    //  - 구름 덩이(puffs): 바위 섬·절벽 밑단이 구름 바다와 칼같이 잘려 보이지 않게, 크레이터 가장자리로 구름이 넘어오게.
    //    정이십면체를 한 번 나눈 둥근 덩이를 메쉬 하나로(맵 SL_Hard, 정점 색) → 그리기 1번
    //  - 오로라 옅게(auroraFade): 재질 이름이 SL_Aurora인 렌더러의 세기를 러너 맵 위치에 따라 줄임(얼음 → 달, "오로라는 위로 옅어지며 끄기")
    // 메쉬는 실행·편집 때 만들고 장면 파일에는 저장하지 않음
    [ExecuteAlways]
    public class SpaceLoopBandFx : MonoBehaviour
    {
        [System.Serializable] public struct Puff { public Vector3 center; public float radius; public Color color; }
        public Material puffMat;                 // SL_Hard
        public List<Puff> puffs = new List<Puff>();
        public RunnerController runner;
        public bool auroraFade;
        public float fadeStart = 2280f, fadeEnd = 2385f;   // 맵 위 거리: 이 사이에서 세기 1 → 0

        const HideFlags Temp = HideFlags.DontSaveInEditor;
        GameObject built; Mesh mesh;
        readonly List<Renderer> auroras = new List<Renderer>();
        MaterialPropertyBlock mpb;
        static readonly int Intensity = Shader.PropertyToID("_Intensity");

        void OnEnable() { if (!runner) runner = FindAnyObjectByType<RunnerController>(); Build(); }
        void OnDisable() { Clear(); SetAurora(1f); }

        public void Build()
        {
            Clear();
            if (puffMat && puffs.Count > 0)
            {
                built = new GameObject("BuiltPuffs") { hideFlags = Temp };
                built.transform.SetParent(transform, false);
                var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
                var ico = Sphere();
                // 덩이 하나 = 큰 공 1 + 작은 공 3–4(뭉게구름), 밑은 평평하게(공 하나는 풍선처럼 매끈해 보였음, 11/29)
                int seed = 0;
                foreach (var p in puffs)
                {
                    int lumps = 4 + (seed % 2);
                    float baseY = p.center.y - p.radius * 0.30f;
                    for (int k = 0; k < lumps; k++)
                    {
                        seed++;
                        float a = Hash(seed) * Mathf.PI * 2f, rr = k == 0 ? 1f : 0.55f + 0.2f * Hash(seed + 7);
                        var off = k == 0 ? Vector3.zero : new Vector3(Mathf.Cos(a) * 0.75f, 0.05f + 0.25f * Hash(seed + 3), Mathf.Sin(a) * 0.6f) * p.radius;
                        var ctr = p.center + off; float pr = p.radius * rr;
                        int b = v.Count;
                        foreach (var q in ico.verts)
                        {
                            var w = ctr + Vector3.Scale(q, new Vector3(pr * 1.15f, pr * 0.8f, pr * 1.05f));
                            if (w.y < baseY) w.y = baseY + (w.y - baseY) * 0.15f;   // 밑면 눌러 평평하게
                            v.Add(transform.InverseTransformPoint(w)); c.Add(p.color);
                        }
                        foreach (var i in ico.tris) t.Add(b + i);
                    }
                }
                mesh = new Mesh { name = "BandPuffs", hideFlags = Temp };
                if (v.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(v); mesh.SetColors(c); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
                built.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = built.AddComponent<MeshRenderer>(); r.sharedMaterial = puffMat; r.shadowCastingMode = ShadowCastingMode.Off;
            }
            auroras.Clear();
            if (auroraFade)
                foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Include))
                    foreach (var m in r.sharedMaterials) if (m && m.name.StartsWith("SL_Aurora")) { auroras.Add(r); break; }
            UpdateFx();
        }

        void LateUpdate() => UpdateFx();

        public void UpdateFx() => UpdateFx(runner ? runner.TrackDistance : 0f);

        // 배치 촬영처럼 러너를 순간 이동할 때는 거리를 직접 넘김
        public void UpdateFx(float d)
        {
            if (!auroraFade || auroras.Count == 0) return;
            float lap = runner && runner.Track ? runner.Track.LapLength : 3000f;
            d = Mathf.Repeat(d, lap);
            SetAurora(1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(fadeStart, fadeEnd, d)));
        }

        void SetAurora(float k)
        {
            mpb ??= new MaterialPropertyBlock();
            foreach (var r in auroras)
            {
                if (!r) continue;
                if (k >= 0.999f) { r.SetPropertyBlock(null); continue; }
                float baseI = r.sharedMaterial && r.sharedMaterial.HasProperty(Intensity) ? r.sharedMaterial.GetFloat(Intensity) : 1f;
                r.GetPropertyBlock(mpb); mpb.SetFloat(Intensity, baseI * k); r.SetPropertyBlock(mpb);
            }
        }

        void Clear()
        {
            if (mesh) { if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh); }
            if (built) { if (Application.isPlaying) Destroy(built); else DestroyImmediate(built); }
            var old = transform.Find("BuiltPuffs"); if (old) DestroyImmediate(old.gameObject);
        }

        static float Hash(int i) { float x = Mathf.Sin(i * 12.9898f) * 43758.5453f; return x - Mathf.Floor(x); }

        struct Ico { public List<Vector3> verts; public List<int> tris; }

        // 정이십면체를 한 번 나눈 단위 구(80면)
        static Ico Sphere()
        {
            float g = (1f + Mathf.Sqrt(5f)) / 2f;
            var vs = new List<Vector3> { new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0), new Vector3(0, -1, g), new Vector3(0, 1, g), new Vector3(0, -1, -g), new Vector3(0, 1, -g), new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1) };
            for (int i = 0; i < vs.Count; i++) vs[i] = vs[i].normalized;
            int[] f = { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
            var tris = new List<int>(); var mid = new Dictionary<long, int>();
            System.Func<int, int, int> M = (a, b) =>
            {
                long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                if (mid.TryGetValue(key, out int idx)) return idx;
                vs.Add(((vs[a] + vs[b]) * 0.5f).normalized); mid[key] = vs.Count - 1; return vs.Count - 1;
            };
            for (int k = 0; k < f.Length; k += 3)
            {
                int a = f[k], b = f[k + 1], c = f[k + 2];
                int ab = M(a, b), bc = M(b, c), ca = M(c, a);
                int[] nt = { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca };
                for (int q = 0; q < nt.Length; q += 3)
                {
                    // 바깥에서 볼 때 앞면(Cross가 바깥 쪽)이 되게
                    var p0 = vs[nt[q]]; var p1 = vs[nt[q + 1]]; var p2 = vs[nt[q + 2]];
                    if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), p0 + p1 + p2) >= 0f) { tris.Add(nt[q]); tris.Add(nt[q + 1]); tris.Add(nt[q + 2]); }
                    else { tris.Add(nt[q]); tris.Add(nt[q + 2]); tris.Add(nt[q + 1]); }
                }
            }
            return new Ico { verts = vs, tris = tris };
        }
    }
}
