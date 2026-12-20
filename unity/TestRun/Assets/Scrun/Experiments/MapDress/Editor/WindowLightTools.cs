using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Scrun.Experiments.EditorTools
{
    // 밤 불빛(12/01 상준 "숲 호수 반사·오두막과 달 격납고 창 불빛", 맵 검토 docs/unity/space_loop_map_review_1201.md 4순위)
    //  창: 메쉬두 건물(유리 오두막·격납고·달 기지)은 텍스처가 조각나 창 자리를 그림에서 고를 수 없음 →
    //      길에서 건물 가운데로 광선을 쏴 맞은 벽면에 따뜻한 창 판(정점 색, Scrun/VertexEmissive)을 붙임. 건물마다 메쉬 하나, 건물 아래 WindowLights
    //      숲 오두막 창은 반사 레이어(SL_Reflect)에 둬 호수에 비침
    //  호수: 반사는 실행 중 SpaceLoopLakeReflection이 이미 그림(배치 사진에는 빠져 있었음). 물 위 안개가 반사에 한 번 더 덮여 뿌옇던 것을
    //      Scrun/Water _ReflectClear(안개 뒤에 반사 섞기)로. 원본 SL_Water는 그대로 두고 복사본 SL_Water_Lake를 호수에 끼움
    public static class WindowLightTools
    {
        const string WinMatPath = "Assets/Scrun/Experiments/MapDress/Materials/SL_WindowLight.mat";
        const string LakeMatPath = "Assets/Scrun/Experiments/MapDress/Materials/SL_Water_Lake.mat";
        public static float Intensity = 1.6f;   // 2.6이면 흰색으로 날아가 흰 판처럼 보였음

        // 이름, 창 수, 창 폭·높이(m), 사이, 높이 비율(건물 바닥 기준), 색, 격납고 문
        struct Kind { public string name; public int n; public float w, h, gap, y; public string col; public bool door; }
        static readonly Kind[] Kinds =
        {
            new Kind { name = "FOR06_glass_cabin", n = 4, w = 1.4f, h = 1.1f, gap = 0.45f, y = 0.42f, col = "#FF9A3D" },
            new Kind { name = "B2_hangar", n = 4, w = 0.9f, h = 0.5f, gap = 1.2f, y = 0.74f, col = "#FFC77E", door = true },
            new Kind { name = "B1_moon_habitat", n = 3, w = 1.2f, h = 0.8f, gap = 0.6f, y = 0.5f, col = "#FFD08C" },
        };
        static readonly List<GameObject> made = new List<GameObject>();
        static readonly List<(Renderer r, Material m)> swapped = new List<(Renderer, Material)>();

        static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }

        static Material WinMat()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(WinMatPath);
            if (!m)
            {
                var src = AssetDatabase.LoadAssetAtPath<Material>("Assets/Scrun/SpaceLoop/Materials/SL_WarmLamp.mat");
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(WinMatPath));
                m = new Material(src) { name = "SL_WindowLight" }; AssetDatabase.CreateAsset(m, WinMatPath);
            }
            m.SetFloat("_Intensity", Intensity); m.SetFloat("_FogAmount", 0.35f); EditorUtility.SetDirty(m); AssetDatabase.SaveAssets();
            return m;
        }

        public static string Preview() { Remove(); return Windows() + " / " + Lake(); }

        static string Windows()
        {
            // 메쉬두 건물은 면 방향이 안쪽으로 뒤집힌 곳이 있어, 광선이 바깥벽을 지나 안쪽 벽에 창을 붙였음 → 뒷면도 맞게
            bool back = Physics.queriesHitBackfaces; Physics.queriesHitBackfaces = true;
            try { return WindowsInner(); } finally { Physics.queriesHitBackfaces = back; }
        }

        static string WindowsInner()
        {
            var mat = WinMat(); string log = "", where = ""; int ok = 0, miss = 0;
            foreach (var tr in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            {
                Kind kind = default; bool found = false;
                foreach (var k in Kinds) if (tr.name == k.name || tr.name.StartsWith(k.name + "_")) { if (tr.name.Contains("_LOD")) break; kind = k; found = true; break; }
                if (!found || !tr.parent) continue;
                // LOD 단계마다 표면이 조금씩 달라(멀리서 보이는 LOD1이 창을 덮었음) 모든 단계에 쏴서 가장 바깥 면에 붙임
                var rs = new List<Renderer>(); foreach (var r in tr.GetComponentsInChildren<Renderer>(true)) if (r.name.Contains("_LOD") && r.GetComponent<MeshFilter>()) rs.Add(r);
                if (rs.Count == 0) continue;
                // 꺼진 구간 안이면 광선이 안 맞음 → 잴 때만 켬
                var root = tr; while (root.parent) root = root.parent; bool was = root.gameObject.activeSelf; root.gameObject.SetActive(true);
                var cols = new List<MeshCollider>();
                foreach (var r in rs) { var mf = r.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh) continue; var mc = r.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; cols.Add(mc); }
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                var go = Build(tr, kind, cols, b, mat, out string why);
                foreach (var mc in cols) Object.DestroyImmediate(mc);
                root.gameObject.SetActive(was);
                if (go) { made.Add(go); ok++; where += tr.name + " " + why + "; "; } else { miss++; log += tr.name + "(" + why + ") "; }
            }
            return "창 불빛 건물 " + ok + "곳" + (miss > 0 ? ", 못 붙임 " + miss + ": " + log : "") + " [" + where + "]";
        }

        static bool Cast(List<MeshCollider> cols, Ray ray, float dist, out RaycastHit best)
        {
            best = default; bool any = false;
            foreach (var mc in cols) if (mc.Raycast(ray, out var h, dist) && (!any || h.distance < best.distance)) { best = h; any = true; }
            return any;
        }

        static GameObject Build(Transform tr, Kind k, List<MeshCollider> cols, Bounds b, Material mat, out string why)
        {
            why = "";
            MapCleanupTools.Locate(b.center, out float s, out _, out _);
            var track = Object.FindAnyObjectByType<SplineTrack>(FindObjectsInactive.Include);
            var eye = track.GetPoint(Mathf.Repeat(s, track.LapLength)) + Vector3.up * 1.8f;
            // 비스듬한 지붕에 맞으면(법선이 거의 위) 더 낮게 다시 쏨
            RaycastHit hit = default; Vector3 n = Vector3.zero; bool got = false;
            foreach (var fy in new[] { k.y, 0.32f, 0.2f })
            {
                var aim = new Vector3(b.center.x, b.min.y + b.size.y * fy, b.center.z);
                if (!Cast(cols, new Ray(eye, (aim - eye).normalized), 500f, out hit)) continue;
                n = hit.normal; n.y = 0; if (n.sqrMagnitude >= 0.25f) { got = true; break; }
            }
            if (!got) { why = "벽 못 맞음"; return null; }
            n.Normalize(); if (Vector3.Dot(n, eye - hit.point) < 0) n = -n;
            var t = Vector3.Cross(Vector3.up, n).normalized;
            // 벽이 실제로 있는 높이(안테나·지붕 장비를 뺀 몸통): 맞은 자리에서 위아래로 벽면 쪽 광선을 쏴 같은 깊이로 맞는 구간
            float wallLo = float.MaxValue, wallHi = float.MinValue; float hitDepth = Vector3.Dot(hit.point, n);
            for (float yy = b.min.y + 0.2f; yy <= b.max.y; yy += 0.25f)
            {
                var o = hit.point + n * 6f; o.y = yy;
                if (Cast(cols, new Ray(o, -n), 12f, out var hv) && Mathf.Abs(Vector3.Dot(hv.point, n) - hitDepth) < 1.5f) { wallLo = Mathf.Min(wallLo, yy); wallHi = Mathf.Max(wallHi, yy); }
            }
            if (wallHi < wallLo) { wallLo = b.min.y; wallHi = b.max.y; }
            float wallH = wallHi - wallLo;
            float faceW = 2f * (Mathf.Abs(Vector3.Dot(new Vector3(b.extents.x, 0, 0), t)) + Mathf.Abs(Vector3.Dot(new Vector3(0, 0, b.extents.z), t)));
            var v = new List<Vector3>(); var c = new List<Color>(); var tri = new List<int>();
            var rects = new List<(float off, float y, float w, float h, Color col)>();
            int nWin = k.n; float span = nWin * k.w + (nWin - 1) * k.gap;
            if (span > faceW * 0.8f) { nWin = Mathf.Max(1, Mathf.FloorToInt((faceW * 0.8f + k.gap) / (k.w + k.gap))); span = nWin * k.w + (nWin - 1) * k.gap; }
            for (int i = 0; i < nWin; i++) rects.Add((-span / 2 + k.w / 2 + i * (k.w + k.gap), wallLo + wallH * k.y, k.w, Mathf.Min(k.h, wallH * 0.3f), Hex(k.col)));
            if (k.door)
            {
                // 격납고 문: 넓은 따뜻한 빛(안쪽 불빛), 바닥부터. 세로 문짝 3칸
                float dw = Mathf.Min(faceW * 0.45f, 9f), dh = Mathf.Min(wallH * 0.55f, 6f);
                rects.Add((0f, wallLo + 0.1f + dh / 2, dw, dh, Hex("#FFA54A")));
            }
            int placed = 0; var frame = new Color(0.10f, 0.09f, 0.08f);
            foreach (var rc in rects)
            {
                var p0 = hit.point + t * rc.off; p0.y = rc.y;
                if (!Cast(cols, new Ray(p0 + n * 6f, -n), 12f, out var h2)) continue;
                var ctr = h2.point + n * 0.08f;
                // 창틀(어두운 테) 뒤에 깔고, 유리는 칸으로 나눠 위가 조금 어둡게(안쪽 불빛이 아래에서 올라오는 느낌)
                Quad(v, c, tri, ctr, t, n, rc.w + 0.16f, rc.h + 0.16f, frame, frame);
                bool isDoor = rc.w > 3f; int panes = isDoor ? 3 : (rc.w > 1.2f ? 2 : 1); float gap = isDoor ? 0.14f : 0.07f;
                float pw = (rc.w - gap * (panes - 1)) / panes;
                for (int pi = 0; pi < panes; pi++)
                {
                    var pc = ctr + n * 0.02f + t * (-rc.w / 2 + pw / 2 + pi * (pw + gap));
                    var top = rc.col * (isDoor ? 0.5f : 0.72f); top.a = 1f;
                    Quad(v, c, tri, pc, t, n, pw, rc.h, rc.col, top);
                }
                placed++;
            }
            if (placed == 0) { why = "창 자리 못 맞음"; return null; }
            MapCleanupTools.Locate(hit.point, out float hs, out float hd, out float hz);
            why = "창 " + placed + "개 s" + (int)hs + " d" + hd.ToString("0.0") + " 벽 높이 " + wallH.ToString("0.0") + "m";
            var go = new GameObject("WindowLights"); go.transform.SetParent(tr, false);
            for (int i = 0; i < v.Count; i++) v[i] = go.transform.InverseTransformPoint(v[i]);
            var m = new Mesh { name = "WindowLights_" + tr.name };
            m.SetVertices(v); m.SetColors(c); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (k.name.StartsWith("FOR")) go.layer = LayerMask.NameToLayer("SL_Reflect");   // 호수에 비치게
            return go;
        }

        // 벽면(n 쪽을 봄)에 세운 사각형, 아래·위 색
        static void Quad(List<Vector3> v, List<Color> c, List<int> tri, Vector3 ctr, Vector3 t, Vector3 n, float w, float h, Color bottom, Color top)
        {
            var a = ctr - t * w / 2 - Vector3.up * h / 2; var bb = ctr + t * w / 2 - Vector3.up * h / 2;
            var cc = ctr + t * w / 2 + Vector3.up * h / 2; var d = ctr - t * w / 2 + Vector3.up * h / 2;
            int i0 = v.Count; v.Add(a); v.Add(bb); v.Add(cc); v.Add(d); c.Add(bottom); c.Add(bottom); c.Add(top); c.Add(top);
            bool flip = Vector3.Dot(Vector3.Cross(bb - a, cc - a), n) < 0;   // 앞면이 n을 보게
            if (!flip) { tri.Add(i0); tri.Add(i0 + 1); tri.Add(i0 + 2); tri.Add(i0); tri.Add(i0 + 2); tri.Add(i0 + 3); }
            else { tri.Add(i0); tri.Add(i0 + 2); tri.Add(i0 + 1); tri.Add(i0); tri.Add(i0 + 3); tri.Add(i0 + 2); }
        }

        static string Lake()
        {
            var lk = Object.FindAnyObjectByType<SpaceLoopLakeReflection>(FindObjectsInactive.Include); if (!lk) return "호수 반사 없음";
            var water = new SerializedObject(lk).FindProperty("water").objectReferenceValue as Renderer; if (!water) return "호수 없음";
            var src = water.sharedMaterial;
            var m = AssetDatabase.LoadAssetAtPath<Material>(LakeMatPath);
            if (!m) { System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(LakeMatPath)); m = new Material(src) { name = "SL_Water_Lake" }; AssetDatabase.CreateAsset(m, LakeMatPath); }
            // SetFloat만으로는 새 속성이 재질 파일에 안 남았음(12/01 저장 뒤 확인) → 저장된 속성 목록에 직접 넣음
            var so = new SerializedObject(m); var fl = so.FindProperty("m_SavedProperties.m_Floats"); bool found = false;
            for (int i = 0; i < fl.arraySize; i++) { var e = fl.GetArrayElementAtIndex(i); if (e.FindPropertyRelative("first").stringValue == "_ReflectClear") { e.FindPropertyRelative("second").floatValue = 1f; found = true; } }
            if (!found) { fl.InsertArrayElementAtIndex(fl.arraySize); var e = fl.GetArrayElementAtIndex(fl.arraySize - 1); e.FindPropertyRelative("first").stringValue = "_ReflectClear"; e.FindPropertyRelative("second").floatValue = 1f; }
            so.ApplyModifiedPropertiesWithoutUndo(); m.SetFloat("_ReflectClear", 1f); EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m);
            if (src != m) { swapped.Add((water, src)); water.sharedMaterial = m; }
            return "호수 반사 안개 뒤로(" + water.name + ")";
        }

        public static string Remove()
        {
            foreach (var g in made) if (g) Object.DestroyImmediate(g);
            foreach (var s in swapped) if (s.r) s.r.sharedMaterial = s.m;
            // 저장된 장면에 이미 있는 창 판도 미리보기 전에 지움(두 겹 방지)
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include)) if (t && t.name == "WindowLights" && t.parent) Object.DestroyImmediate(t.gameObject);
            int k = made.Count + swapped.Count; made.Clear(); swapped.Clear();
            return "밤 불빛 미리보기 되돌림 " + k;
        }

        public static string ApplyAndSave()
        {
            if (EditorApplication.isPlaying) return "재생 중에는 안 됨";
            string log = Preview(); made.Clear(); swapped.Clear();
            var scene = EditorSceneManager.GetActiveScene(); EditorSceneManager.MarkSceneDirty(scene);
            return (EditorSceneManager.SaveScene(scene) ? "저장함 " : "저장 실패 ") + scene.path + " : " + log;
        }
    }
}
