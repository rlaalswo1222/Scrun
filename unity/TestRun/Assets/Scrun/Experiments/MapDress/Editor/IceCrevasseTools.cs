using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Scrun.Experiments.EditorTools
{
    // 얼음 크레바스 깊이(12/01 상준 "얼음 크레바스 해줘", 맵 검토 docs/unity/space_loop_map_review_1201.md 3순위).
    //  크레바스는 얼음 구간 땅(Zone_Z3_Ice/SL_Ground)의 길 오른쪽 골(Blender sl_terrain.py h_ice, 깊이 48m).
    //  길 눈높이에서는 건너편 벽 윗부분만 보이는데 벽 전체가 같은 밝은 파랑(c_ice)이라 운하처럼 보였음.
    //  땅 메쉬는 꼭짓점이 듬성해(벽 48m가 삼각형 1–2개) 색·모양을 바꿀 수 없어서, 벽 앞에 얇은 얼음 절벽 겉면을 새로 씌움:
    //   건너편 벽 = 눈 덮인 처마 + 세로 얼음 기둥 + 아래로 갈수록 짙어지는 색, 가까운 쪽 가장자리 = 눈 처마(길 옆 파란 띠를 덮음)
    //  땅 모양은 아래로 쏜 광선으로 1m마다 단면을 재서 따라감. 재질은 얼음 땅과 같은 것(SL_Ground_Z3_Ice), 메쉬 하나 → 그리기 1번
    public static class IceCrevasseTools
    {
        const float S0 = 1800f, S1 = 2400f;
        static SplineTrack track; static Vector2[] P, R; static float[] Y; static float sBase;

        static void Sample()
        {
            track = Object.FindAnyObjectByType<SplineTrack>(FindObjectsInactive.Include);
            sBase = S0 - 60f; int n = Mathf.CeilToInt(S1 + 60f - sBase) + 1;
            P = new Vector2[n]; R = new Vector2[n]; Y = new float[n];
            for (int i = 0; i < n; i++)
            {
                float s = Mathf.Repeat(sBase + i, track.LapLength); var p = track.GetPoint(s); var r = track.GetRight(s);
                P[i] = new Vector2(p.x, p.z); R[i] = new Vector2(r.x, r.z).normalized; Y[i] = p.y;
            }
        }

        static bool Locate(Vector3 w, out float s, out float d, out float z)
        {
            var q = new Vector2(w.x, w.z); int best = 0; float bd = float.MaxValue;
            for (int i = 0; i < P.Length; i += 6) { float e = (P[i] - q).sqrMagnitude; if (e < bd) { bd = e; best = i; } }
            for (int i = Mathf.Max(0, best - 8); i <= Mathf.Min(P.Length - 1, best + 8); i++) { float e = (P[i] - q).sqrMagnitude; if (e < bd) { bd = e; best = i; } }
            s = sBase + best; d = Vector2.Dot(q - P[best], R[best]); z = w.y - Y[best];
            return best > 0 && best < P.Length - 1;
        }

        static Transform Zone()
        {
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include)) if (t.parent == null && t.name.StartsWith("Zone_Z3_")) return t;
            return null;
        }

        static List<MeshFilter> Grounds(Transform z)
        {
            var l = new List<MeshFilter>();
            foreach (Transform ch in z) if (ch.name.StartsWith("SL_Ground")) { var mf = ch.GetComponent<MeshFilter>(); if (mf && mf.sharedMesh) l.Add(mf); }
            return l;
        }

        // 단면: s 근처(±0.6m) 땅 꼭짓점을 옆(d) 순으로 높이·색
        public static string Profile(string spots)
        {
            var z = Zone(); if (!z) return "얼음 구간 없음"; Sample();
            var gs = Grounds(z); string log = "땅 조각 " + gs.Count;
            foreach (var mf in gs) log += " [" + mf.sharedMesh.name + " 꼭짓점 " + mf.sharedMesh.vertexCount + " 색 " + (mf.sharedMesh.colors.Length > 0) + " uv2 " + (mf.sharedMesh.uv2.Length > 0) + "]";
            foreach (var sp in spots.Split(','))
            {
                float s0 = float.Parse(sp); var rows = new List<(float d, string line)>();
                foreach (var mf in gs)
                {
                    var vs = mf.sharedMesh.vertices; var cs = mf.sharedMesh.colors; var t = mf.transform;
                    for (int i = 0; i < vs.Length; i++)
                    {
                        if (!Locate(t.TransformPoint(vs[i]), out float s, out float d, out float zz) || Mathf.Abs(s - s0) > 0.6f || Mathf.Abs(d) > 32f) continue;
                        rows.Add((d, "\n  d" + d.ToString("+0.0;-0.0") + " z" + zz.ToString("0.0") + (cs.Length > 0 ? " #" + ColorUtility.ToHtmlStringRGB(cs[i]) : "")));
                    }
                }
                rows.Sort((a, b) => a.d.CompareTo(b.d));
                log += "\n s" + s0 + " 꼭짓점 " + rows.Count; foreach (var r in rows) log += r.line;
            }
            return log;
        }
        // ── 겉면 ──
        const string MeshPath = "Assets/Scrun/Experiments/MapDress/Meshes/SL_IceCrevasse_Z3.asset";
        const string Name = "CrevasseSkin_Z3";
        // 길 눈높이에서는 건너편 벽 윗부분 3–4m만 보여서, 그 안에서 눈 처마 → 처마 밑 그늘 → 짙은 남색으로 빨리 어두워져야 깊어 보임
        //  (1차: 5m 아래까지 밝은 파랑이라 여전히 얕은 물길처럼 보였음)
        static readonly float[] FarZ = { 0.6f, 0.05f, -0.35f, -0.9f, -1.6f, -2.5f, -3.6f, -5f, -7f, -9.5f, -13f, -18f, -25f, -34f };
        //  (2차: 처마 밑부터 짙게 했는데도 하늘빛 주변광·반짝임·안개가 띄워 밝은 파랑으로 보였음 → 더 짙게 + 반짝임 없는 재질 복사본)
        static readonly string[] FarC = { "#F2F7FC", "#E6F2FA", "#4F8FC8", "#2A62A8", "#1A4588", "#11336B", "#0C2753", "#091F44", "#081A3A", "#071733", "#06142D", "#051127", "#040F22", "#040D1E" };
        public static float Relief = 2.2f, GlowMix = 0.6f;
        const string SkinMatPath = "Assets/Scrun/Experiments/MapDress/Materials/SL_IceCrevasse.mat";

        // 얼음 땅 재질 복사본: 반짝임·하늘 반사·테두리 빛을 꺼서 골 안이 밝게 뜨지 않게(바위 결·지층 띠는 그대로)
        static Material SkinMat(Material src)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(SkinMatPath);
            if (!m) { System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(SkinMatPath)); m = new Material(src) { name = "SL_IceCrevasse" }; AssetDatabase.CreateAsset(m, SkinMatPath); }
            m.CopyPropertiesFromMaterial(src);
            m.SetFloat("_SpecStrength", 0f); m.SetFloat("_EnvReflect", 0f); m.SetFloat("_RimStrength", 0f); m.SetFloat("_Wrap", 0.2f);
            EditorUtility.SetDirty(m); AssetDatabase.SaveAssets();
            return m;
        }

        struct Cut { public bool ok; public float dn, df, hmin; public float[] h; }
        const float D0 = 5f, D1 = 30f, DStep = 0.5f;

        static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
        static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

        // 1m마다 아래로 쏜 광선으로 땅 높이(길 기준)
        static Cut Measure(MeshCollider[] cols, float s)
        {
            int n = Mathf.RoundToInt((D1 - D0) / DStep) + 1; var c = new Cut { h = new float[n] };
            var p0 = track.GetPoint(s); var r = track.GetRight(s);
            for (int i = 0; i < n; i++)
            {
                var o = p0 + r * (D0 + i * DStep) + Vector3.up * 80f; float best = float.NaN;
                foreach (var mc in cols) if (mc.Raycast(new Ray(o, Vector3.down), out var hit, 200f)) { float hh = hit.point.y - p0.y; if (float.IsNaN(best) || hh > best) best = hh; }
                c.h[i] = best;
            }
            int im = -1; float hm = 0f;
            for (int i = 0; i < n; i++) { float d = D0 + i * DStep; if (d < 7f || d > 28f || float.IsNaN(c.h[i])) continue; if (im < 0 || c.h[i] < hm) { hm = c.h[i]; im = i; } }
            c.hmin = hm; if (im < 0 || hm > -4f) return c;
            int a = im; while (a > 0 && !float.IsNaN(c.h[a - 1]) && c.h[a] < -0.5f) a--;
            int b = im; while (b < n - 1 && !float.IsNaN(c.h[b + 1]) && c.h[b] < -0.5f) b++;
            c.dn = Cross(c, a, a + 1, -0.5f); c.df = Cross(c, b - 1, b, -0.5f);
            c.ok = c.df - c.dn > 3f; return c;
        }

        static float Cross(Cut c, int i, int j, float z)
        {
            float hi = c.h[i], hj = c.h[j]; float t = Mathf.Approximately(hi, hj) ? 0.5f : Mathf.Clamp01((z - hi) / (hj - hi));
            return D0 + (i + t) * DStep;
        }

        // 건너편(+d) 벽에서 높이 z를 지나는 옆 위치
        static float FarD(Cut c, float z)
        {
            float best = 1e9f; int bi = 0;
            for (int i = 0; i < c.h.Length; i++) { float d = D0 + i * DStep; if (d < c.dn || d > c.df + 1f || float.IsNaN(c.h[i])) continue; if (c.h[i] < best) { best = c.h[i]; bi = i; } }
            z = Mathf.Max(z, best + 0.5f);
            for (int i = bi; i < c.h.Length - 1; i++) if (!float.IsNaN(c.h[i + 1]) && c.h[i] <= z && c.h[i + 1] >= z) return Cross(c, i, i + 1, z);
            return c.df;
        }

        static float NearD(Cut c, float z)
        {
            float best = 1e9f; int bi = 0;
            for (int i = 0; i < c.h.Length; i++) { float d = D0 + i * DStep; if (d < c.dn - 1f || d > c.df || float.IsNaN(c.h[i])) continue; if (c.h[i] < best) { best = c.h[i]; bi = i; } }
            z = Mathf.Max(z, best + 0.5f);
            for (int i = bi; i > 0; i--) if (!float.IsNaN(c.h[i - 1]) && c.h[i] <= z && c.h[i - 1] >= z) return Cross(c, i - 1, i, z);
            return c.dn;
        }

        static float GroundAt(Cut c, float d) { int i = Mathf.Clamp(Mathf.RoundToInt((d - D0) / DStep), 0, c.h.Length - 1); return float.IsNaN(c.h[i]) ? 0f : c.h[i]; }

        // 세로 얼음 기둥: 0(골) – 1(튀어나온 기둥), 폭 2–5m
        static float Column(float s)
        {
            // 능선 모양(1 − |2a − 1|)으로 날 선 기둥, 폭 2–5m
            float a = Mathf.PerlinNoise(s * 0.27f, 0.37f), b = Mathf.PerlinNoise(s * 0.83f, 4.1f);
            float ridge = 1f - Mathf.Abs(2f * a - 1f);
            return Mathf.Clamp01(Smooth(ridge * 1.3f - 0.2f) * 0.8f + b * 0.3f);
        }

        public static string Preview()
        {
            Remove();
            var z = Zone(); if (!z) return "얼음 구간 없음"; Sample();
            var gs = Grounds(z); var cols = new List<MeshCollider>();
            bool wasActive = z.gameObject.activeSelf; z.gameObject.SetActive(true);   // 꺼진 구간은 광선이 안 맞음 → 잴 때만 켜고 되돌림(장면 저장에 안 남게)
            foreach (var mf in gs) { var mc = mf.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; cols.Add(mc); }
            var cuts = new List<(float s, Cut c)>();
            for (float s = S0 + 5f; s <= S1 - 5f; s += 1f) cuts.Add((s, Measure(cols.ToArray(), s)));
            foreach (var mc in cols) Object.DestroyImmediate(mc);
            z.gameObject.SetActive(wasActive);

            var v = new List<Vector3>(); var col = new List<Color>(); var tri = new List<int>();
            int farRows = FarZ.Length + 1, nearRows = 5; int strips = 0, okCount = 0; float minDn = 99f, maxDf = 0f, deep = 0f;
            int prevFar = -1, prevNear = -1;
            foreach (var (s, c) in cuts)
            {
                if (!c.ok) { prevFar = prevNear = -1; continue; }
                okCount++; minDn = Mathf.Min(minDn, c.dn); maxDf = Mathf.Max(maxDf, c.df); deep = Mathf.Min(deep, c.hmin);
                var p0 = track.GetPoint(s); var r = track.GetRight(s); float colv = Column(s), jag = Mathf.PerlinNoise(s * 0.5f, 9.3f);
                // 건너편 벽: 처마 뒤 눈 → 처마(길 쪽으로 나옴) → 기둥 진 얼음 벽(아래로 짙어짐)
                int baseFar = v.Count;
                float behind = c.df + 1.4f; v.Add(p0 + r * behind + Vector3.up * (GroundAt(c, behind) + 0.12f)); col.Add(Hex(FarC[0]));
                for (int k = 0; k < FarZ.Length; k++)
                {
                    float zz = FarZ[k]; float d;
                    // (3차: 가장자리가 반듯하고 벽이 매끈한 띠라 여전히 수로 같았음 → 처마·벽을 기둥 따라 들쭉날쭉, 기둥은 처마 바로 밑부터)
                    if (k == 0) { d = c.df - 0.8f - 1.1f * colv - 0.4f * jag; zz += 0.5f * colv; }   // 눈 처마: 기둥 위는 더 나오고 높게
                    else if (k == 1) d = c.df - 0.7f - 1.0f * colv - 0.35f * jag;
                    else if (k == 2) d = c.df - 0.1f - 0.6f * colv;                                  // 처마 밑으로 들어가 그늘
                    else
                    {
                        float w = Smooth((-zz - 0.2f) / 0.8f);
                        d = FarD(c, zz) - 0.3f - Relief * colv * w;
                        zz = Mathf.Max(zz, c.hmin + 0.5f);
                    }
                    v.Add(p0 + r * d + Vector3.up * zz);
                    var cc = Hex(FarC[k]);
                    if (k >= 3)
                    {
                        cc *= 0.65f + 0.9f * colv;   // 튀어나온 기둥은 밝게, 골은 어둡게
                        // 기둥 사이 골에 옅은 청록 얼음 빛(레퍼런스: 깊은 곳 얼음이 안에서 빛남)
                        float glow = Mathf.Pow(1f - colv, 2.5f) * Smooth((-zz - 0.4f) / 0.8f) * (1f - Smooth((-zz - 5f) / 4f));
                        cc = Color.Lerp(cc, new Color(0.55f, 0.92f, 1f), GlowMix * glow);
                    }
                    cc.a = 1f; col.Add(cc);
                }
                // 가까운 쪽 가장자리: 길 옆 눈 → 처마(골 쪽으로 나옴) → 짧은 얼음 벽
                int baseNear = v.Count;
                float n0 = Mathf.Max(6.3f, c.dn - 2.6f), n1 = Mathf.Max(6.4f, c.dn - 1.1f);
                v.Add(p0 + r * n0 + Vector3.up * (GroundAt(c, n0) + 0.1f)); col.Add(Hex("#EEF5FB"));
                v.Add(p0 + r * n1 + Vector3.up * (GroundAt(c, n1) + 0.12f)); col.Add(Hex("#EEF5FB"));
                float njag = Mathf.PerlinNoise(s * 0.31f, 2.7f);
                v.Add(p0 + r * (c.dn + 0.1f + 0.9f * njag) + Vector3.up * (0.25f + 0.2f * njag)); col.Add(Hex("#E6F2FA"));   // 가까운 쪽 처마도 들쭉날쭉
                v.Add(p0 + r * (NearD(c, -0.6f) + 0.2f) + Vector3.up * -0.6f); col.Add(Hex("#5E9CD2"));
                v.Add(p0 + r * (NearD(c, -2.5f) + 0.25f) + Vector3.up * -2.5f); col.Add(Hex("#173F7A"));
                if (prevFar >= 0) { Strip(tri, prevFar, baseFar, farRows, false); Strip(tri, prevNear, baseNear, nearRows, true); strips++; }   // 가까운 쪽은 반대 면(골 쪽·위)을 봄
                prevFar = baseFar; prevNear = baseNear;
            }
            if (v.Count == 0) return "크레바스를 못 찾음";
            var go = new GameObject(Name); go.transform.SetParent(z, false);
            var m = new Mesh { name = "SL_IceCrevasse_Z3" };
            m.SetVertices(v); m.SetColors(col); m.SetTriangles(tri, 0);
            // 건너편 벽은 길 쪽을 봐야 함: 아니면 감는 방향 뒤집기(월드 좌표에서 보고 나서 구간 뿌리 기준으로 옮김)
            int fixedN = FaceCheck(m, track);
            var t = go.transform; for (int i = 0; i < v.Count; i++) v[i] = t.InverseTransformPoint(v[i]);
            m.SetVertices(v); m.RecalculateNormals(); m.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = gs.Count > 0 ? SkinMat(gs[0].GetComponent<MeshRenderer>().sharedMaterial) : null;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            EditorSceneManager.MarkSceneDirty(z.gameObject.scene);
            return "크레바스 " + okCount + "m(가까운 가장자리 " + minDn.ToString("0.0") + "m–건너편 " + maxDf.ToString("0.0") + "m, 가장 깊은 곳 " + deep.ToString("0") + "m), 겉면 꼭짓점 " + v.Count + " 삼각형 " + tri.Count / 3 + (fixedN > 0 ? ", 감는 방향 뒤집음" : "");
        }

        // 이웃한 두 단면(a, b)의 같은 줄끼리 사각형
        static void Strip(List<int> tri, int a, int b, int rows, bool flip)
        {
            for (int k = 0; k < rows - 1; k++)
            {
                if (!flip) { tri.Add(a + k); tri.Add(b + k); tri.Add(b + k + 1); tri.Add(a + k); tri.Add(b + k + 1); tri.Add(a + k + 1); }
                else { tri.Add(a + k); tri.Add(b + k + 1); tri.Add(b + k); tri.Add(a + k); tri.Add(a + k + 1); tri.Add(b + k + 1); }
            }
        }

        // 건너편 벽 가운데 삼각형 하나의 법선이 길 쪽(−오른쪽)을 보는지 보고 아니면 전부 뒤집음
        static int FaceCheck(Mesh m, Track tr)
        {
            var ts = m.triangles; var vs = m.vertices; if (ts.Length < 3) return 0;
            int k = (FarZ.Length / 2) * 6; if (k + 2 >= ts.Length) k = 0;
            var nrm = Vector3.Cross(vs[ts[k + 1]] - vs[ts[k]], vs[ts[k + 2]] - vs[ts[k]]);
            Locate(vs[ts[k]], out float s, out _, out _);
            if (Vector3.Dot(nrm, -tr.GetRight(Mathf.Repeat(s, tr.LapLength))) >= 0f) return 0;
            for (int i = 0; i < ts.Length; i += 3) { int x = ts[i + 1]; ts[i + 1] = ts[i + 2]; ts[i + 2] = x; }
            m.triangles = ts; return 1;
        }

        public static string Remove()
        {
            var z = Zone(); if (!z) return "";
            var t = z.Find(Name); if (t) { Object.DestroyImmediate(t.gameObject); return "겉면 뺌"; }
            return "";
        }

        public static string ApplyAndSave()
        {
            if (EditorApplication.isPlaying) return "재생 중에는 안 됨";
            string log = Preview();
            var go = Zone().Find(Name); if (!go) return "저장 실패: " + log;
            var mf = go.GetComponent<MeshFilter>();
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(MeshPath));
            if (AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath)) AssetDatabase.DeleteAsset(MeshPath);
            AssetDatabase.CreateAsset(mf.sharedMesh, MeshPath);
            // 실행 중 정점을 읽는 코드가 없으니 읽기 끔(켜 두면 폰에서 CPU 메모리에 사본이 하나 더 남음)
            var so = new SerializedObject(AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath));
            so.FindProperty("m_IsReadable").boolValue = false; so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            mf.sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
            var scene = EditorSceneManager.GetActiveScene(); EditorSceneManager.MarkSceneDirty(scene);
            return (EditorSceneManager.SaveScene(scene) ? "저장함 " : "저장 실패 ") + scene.path + " : " + log;
        }
    }
}
