using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Scrun.Experiments.EditorTools
{
    // 화성 왼쪽 지층 벽 깎기(12/01 상준 "화성 벽부터", 맵 검토 1순위). 런타임 컴포넌트 SpaceLoopWallCarve를 구간 뿌리 아래 WallCarve_Z1에 두고
    //  골·버팀 바위 자리를 정해 미리보기(메모리에서 깎음). 저장할 때는 깎은 메쉬를 Experiments/MapDress/Meshes/에 구워 끼움(벽 FBX가 읽기 꺼짐이라).
    //  깊은 골 밑에는 떨어진 바위(MARS04 Kit)를 WallTalus_Z1로
    public static class MarsWallTools
    {
        const float S0 = 600f, S1 = 1200f;
        const string MeshDir = "Assets/Scrun/Experiments/MapDress/Meshes/";

        static Transform Zone()
        {
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
                if (t.parent == null && t.name.StartsWith("Zone_Z1_")) return t;
            return null;
        }

        static List<MeshFilter> Walls(Transform z)
        {
            var l = new List<MeshFilter>();
            foreach (var mf in z.GetComponentsInChildren<MeshFilter>(true)) if (mf.name.StartsWith("SL_StrataWalls") && mf.sharedMesh) l.Add(mf);
            return l;
        }

        // 피할 자리: 벽 쪽에 붙은 시설·유리·불빛·결정(옆 6–32m, 높이 45m 아래), 처마 두 곳(sl_mars.py overhang 706·1138), 경계 40m
        static string BusyLog = "";
        static bool[] Busy(Transform z, SpaceLoopWallCarve c, float wallSide)
        {
            BusyLog = "";
            var busy = new bool[(int)(S1 - S0) + 1];
            void Mark(float a, float b) { for (int i = Mathf.Max(0, (int)(a - S0)); i <= Mathf.Min(busy.Length - 1, (int)(b - S0)); i++) busy[i] = true; }
            Mark(S0, S0 + 32f); Mark(S1 - 32f, S1); Mark(696f, 716f); Mark(1122f, 1154f);   // 경계 링 터널, 처마 가운데(넓게 잡으니 골 자리가 47%만 남았음)
            foreach (var mf in z.GetComponentsInChildren<MeshFilter>(true))
            {
                string n = mf.name;
                // 길가 가로등(SL_Lights)·LED·결정은 벽면이 아니라 길가라 뺌(넣으니 47%가 막혔음)
                if (!(n.StartsWith("SL_Facilities") || n.StartsWith("SL_Glass")) || !mf.sharedMesh) continue;
                int before = 0; foreach (var bb in busy) if (bb) before++;
                var vs = mf.sharedMesh.vertices; var t = mf.transform;
                for (int i = 0; i < vs.Length; i += 3)
                {
                    if (!c.Locate(t.TransformPoint(vs[i]), out float s, out float d, out float zz)) continue;
                    // 벽면에 붙은 것만(길에서 9.5m 넘게, 높이 3m 위): 발치를 따라 이어지는 배관·길가 LED·가로등까지 잡으면 600m가 다 빠졌음
                    if (Mathf.Sign(d) != wallSide || Mathf.Abs(d) < 10.5f || Mathf.Abs(d) > 32f || zz < 3f || zz > 45f) continue;
                    Mark(s - 4f, s + 4f);
                }
                int after = 0; foreach (var bb in busy) if (bb) after++;
                BusyLog += n + " +" + (after - before) + "m ";
            }
            return busy;
        }

        static bool Free(bool[] busy, float a, float b)
        {
            for (int i = Mathf.Max(0, (int)(a - S0)); i <= Mathf.Min(busy.Length - 1, (int)(b - S0)); i++) if (busy[i]) return false;
            return true;
        }

        public static string Preview()
        {
            Remove();
            var z = Zone(); if (!z) return "화성 구간 뿌리 없음";
            var walls = Walls(z); if (walls.Count == 0) return "지층 벽 없음";
            var go = new GameObject("WallCarve_Z1"); go.transform.SetParent(z, false);
            var c = go.AddComponent<SpaceLoopWallCarve>();
            c.track = Object.FindAnyObjectByType<Track>(FindObjectsInactive.Include); c.walls = walls; c.sMin = S0; c.sMax = S1;
            // 벽이 길 어느 쪽인지(정점 옆 d 부호 다수결)
            int neg = 0, pos = 0;
            foreach (var mf in walls) { var vs = mf.sharedMesh.vertices; for (int i = 0; i < vs.Length; i += 50) if (c.Locate(mf.transform.TransformPoint(vs[i]), out _, out float d, out _)) { if (d < 0) neg++; else pos++; } }
            float side = neg >= pos ? -1f : 1f;
            var busy = Busy(z, c, side); int nb = 0; foreach (var bb in busy) if (bb) nb++;
            // 골(+)과 버팀 바위(−)를 번갈아, 사이 11–22m(같은 종류끼리 22–44m)
            var rnd = new System.Random(1201); float s = S0 + 38f; bool recess = true; int skipped = 0;
            while (s < S1 - 34f)
            {
                double r = rnd.NextDouble();
                // 1차(골 2.5–5.5m, 폭 4–9m)는 50m 벽을 비스듬히 보면 묻혀 거의 안 보였음 → 골 4.5–9m·폭 5–11m, 버팀 바위 2–3.5m
                float w = recess ? 5f + 6f * (float)r : 7f + 6f * (float)r;
                float dep = recess ? 4.5f + 4.5f * (float)rnd.NextDouble() : -(2.0f + 1.5f * (float)rnd.NextDouble());
                if (Free(busy, s - 1.2f * w, s + 1.2f * w)) c.features.Add(new SpaceLoopWallCarve.Feature { s = s, width = w, depth = dep }); else skipped++;
                s += 11f + 11f * (float)rnd.NextDouble(); recess = !recess;
            }
            c.Carve();
            int verts = 0; foreach (var mf in walls) verts += mf.sharedMesh.vertexCount;
            string log = "피할 자리 " + (100 * nb / busy.Length) + "%(" + BusyLog + "), 벽 메쉬 " + walls.Count + "개 꼭짓점 " + verts + ", 골·버팀 " + c.features.Count + "개(시설 자리라 뺀 것 " + skipped + "), 움직인 꼭짓점 " + c.Touched;
            log += " / " + Talus(z, c, walls, side);
            EditorSceneManager.MarkSceneDirty(z.gameObject.scene);
            return log;
        }

        // 깊은 골(3m 넘게) 밑 어깨에 떨어진 바위 2–3개: 벽 발치(높이 0–3m 벽 꼭짓점 중 길에 가장 가까운 것)에서 길 쪽 1–2.5m, 난간(7.2m) 밖
        static string Talus(Transform z, SpaceLoopWallCarve c, List<MeshFilter> walls, float side)
        {
            var root = new GameObject("WallTalus_Z1").transform; root.SetParent(z, false);
            var foot = new Dictionary<int, float>();
            foreach (var mf in walls)
            {
                var vs = mf.sharedMesh.vertices; var t = mf.transform;
                for (int i = 0; i < vs.Length; i++)
                {
                    if (!c.Locate(t.TransformPoint(vs[i]), out float s, out float d, out float zz) || zz < -0.5f || zz > 3f || Mathf.Sign(d) != side) continue;
                    int k = Mathf.RoundToInt(s); float a = Mathf.Abs(d);
                    if (!foot.TryGetValue(k, out float cur) || a < cur) foot[k] = a;
                }
            }
            var track = c.track; var rnd = new System.Random(77); int n = 0;
            string[] kit = { "MARS04_boulder_a", "MARS04_boulder_c", "MARS04_boulder_c" };
            foreach (var f in c.features)
            {
                if (f.depth < 5f) continue;
                int cnt = 2 + rnd.Next(2);
                for (int k = 0; k < cnt; k++)
                {
                    float s = f.s + (float)(rnd.NextDouble() * 2 - 1) * f.width * 0.6f;
                    if (!foot.TryGetValue(Mathf.RoundToInt(s), out float fd)) continue;
                    float ad = Mathf.Max(7.4f, fd - 1f - 1.5f * (float)rnd.NextDouble());
                    var a = kit[rnd.Next(kit.Length)];
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Scrun/SpaceLoop/Kit/" + a + "/" + a + ".fbx"); if (!prefab) continue;
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root); go.name = a + "_" + (int)s;
                    var p = track.GetPoint(s) + track.GetRight(s) * (side * ad);
                    go.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f));
                    go.transform.localScale = Vector3.one * (0.6f + 0.8f * (float)rnd.NextDouble());
                    var b = new Bounds(go.transform.position, Vector3.zero); bool first = true;
                    foreach (var rr in go.GetComponentsInChildren<Renderer>()) { if (first) { b = rr.bounds; first = false; } else b.Encapsulate(rr.bounds); }
                    float gy = p.y; if (BoundaryTunnelTools.GroundY(1, p, out float g) && Mathf.Abs(g - p.y) < 3f) gy = g;
                    go.transform.position += Vector3.up * (gy - 0.25f - b.min.y);
                    BoundaryTunnelTools.KitMaterial(go, a, null);
                    n++;
                }
            }
            return "골 밑 바위 " + n + "개";
        }

        public static string Remove()
        {
            var z = Zone(); if (!z) return "";
            var t = z.Find("WallCarve_Z1");
            if (t)
            {
                var c = t.GetComponent<SpaceLoopWallCarve>();
                if (c)
                {
                    c.Restore();
                    if (c.baked) foreach (var mf in c.walls) RestoreFromSource(mf);
                }
                Object.DestroyImmediate(t.gameObject);
            }
            var tl = z.Find("WallTalus_Z1"); if (tl) Object.DestroyImmediate(tl.gameObject);
            return "벽 깎기 뺌(저장 전)";
        }

        // 구운 벽을 FBX 원본(프리팹 원본) 메쉬로 되돌림. 원래 메쉬를 장면에 들고 있지 않아 폰 빌드에 두 벌 안 실림
        static void RestoreFromSource(MeshFilter mf)
        {
            if (!mf) return;
            var src = PrefabUtility.GetCorrespondingObjectFromSource(mf);
            if (src && src.sharedMesh) mf.sharedMesh = src.sharedMesh;
            else Debug.LogWarning("[벽 깎기] 원본 메쉬를 못 찾음: " + mf.name);
        }

        // 저장: 깎은 메쉬를 에셋으로 굽고 벽에 끼움
        public static string ApplyAndSave()
        {
            if (EditorApplication.isPlaying) return "재생 중에는 안 됨";
            string log = Preview();
            var z = Zone(); var c = z.Find("WallCarve_Z1").GetComponent<SpaceLoopWallCarve>();
            Directory.CreateDirectory(MeshDir); int i = 0;
            foreach (var d in c.Done)
            {
                string path = MeshDir + "SL_StrataWalls_Z1_Carved" + (i == 0 ? "" : "_" + i) + ".asset";
                if (AssetDatabase.LoadAssetAtPath<Mesh>(path)) AssetDatabase.DeleteAsset(path);
                d.carved.hideFlags = HideFlags.None;
                AssetDatabase.CreateAsset(d.carved, path);
                d.mf.sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                i++;
            }
            c.ForgetDone(); c.baked = true; EditorUtility.SetDirty(c); AssetDatabase.SaveAssets();
            var scene = EditorSceneManager.GetActiveScene(); EditorSceneManager.MarkSceneDirty(scene);
            return (EditorSceneManager.SaveScene(scene) ? "저장함 " : "저장 실패 ") + scene.path + " : 구운 메쉬 " + i + "개 / " + log;
        }
    }
}
