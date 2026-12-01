using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Scrun.Experiments.EditorTools
{
    // 맵 작은 정리 묶음(12/01 상준 "작은 정리 묶음 해줘", 맵 검토 docs/unity/space_loop_map_review_1201.md 2순위).
    //  Survey: 맵 거리 구간 안 렌더러를 이름·옆(d)·높이(z)·크기로 나열(무엇을 뺄지 찾기)
    //  Preview/Remove: 메모리에서만 숨기기·재질 바꾸기(장면 저장 안 함), ApplyAndSave: 같은 것을 장면에 저장
    public static class MapCleanupTools
    {
        static SplineTrack track; static Vector3[] P; static Vector3[] R;

        static void Sample()
        {
            track = Object.FindAnyObjectByType<SplineTrack>(FindObjectsInactive.Include);
            int n = Mathf.CeilToInt(track.LapLength) + 1; P = new Vector3[n]; R = new Vector3[n];
            for (int i = 0; i < n; i++) { float s = Mathf.Min(i, track.LapLength - 0.01f); P[i] = track.GetPoint(s); R[i] = track.GetRight(s); }
        }

        // 월드 점 → 맵 거리 s, 옆 d(+오른쪽), 길 기준 높이 z
        public static void Locate(Vector3 w, out float s, out float d, out float z)
        {
            if (P == null || !track) Sample();
            int best = 0; float bd = float.MaxValue;
            for (int i = 0; i < P.Length; i += 5) { float q = (P[i].x - w.x) * (P[i].x - w.x) + (P[i].z - w.z) * (P[i].z - w.z); if (q < bd) { bd = q; best = i; } }
            for (int i = Mathf.Max(0, best - 6); i <= Mathf.Min(P.Length - 1, best + 6); i++) { float q = (P[i].x - w.x) * (P[i].x - w.x) + (P[i].z - w.z) * (P[i].z - w.z); if (q < bd) { bd = q; best = i; } }
            s = best; var v = w - P[best]; d = v.x * R[best].x + v.z * R[best].z; z = w.y - P[best].y;
        }

        static string PathOf(Transform t) { string p = t.name; for (var q = t.parent; q; q = q.parent) p = q.name + "/" + p; return p; }

        public static string Survey(float s0, float s1, float maxD, string filter)
        {
            Sample();
            var streamer = Object.FindAnyObjectByType<SpaceLoopStreamer>(FindObjectsInactive.Include);
            if (streamer) streamer.SetEditorDistance((s0 + s1) * 0.5f);
            var rows = new List<(float s, string line)>();
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
            {
                if (!r.enabled || r is ParticleSystemRenderer) continue;
                var b = r.bounds; if (b.size.magnitude > 400f) continue;   // 구간 통째 메쉬(땅·길)는 빼고
                Locate(b.center, out float s, out float d, out float z);
                if (s < s0 || s > s1 || Mathf.Abs(d) > maxD) continue;
                string path = PathOf(r.transform);
                if (filter.Length > 0 && System.Array.TrueForAll(filter.Split(','), f => !path.Contains(f))) continue;
                rows.Add((s, "\n s" + s.ToString("0000") + " d" + d.ToString("+0;-0") + " z" + z.ToString("0") + " 크기" + b.size.ToString("F0") + " " + path + " [" + (r.sharedMaterial ? r.sharedMaterial.name : "?") + "]"));
            }
            rows.Sort((a, b) => a.s.CompareTo(b.s));
            string log = s0 + "–" + s1 + "m |d|<" + maxD + " 렌더러 " + rows.Count;
            foreach (var row in rows) log += row.line;
            return log;
        }

        // ── 정리 묶음 미리보기 ──
        //  clouds: 0m 경계 섞임 띠(Boundary_0000/BandFx)의 흰 구름 덩이 50개(2865–2968m, 11/29)를 뺌. 달 땅 위에서 베개처럼 보였음
        //  rocks : 화성 하늘에 뜬 바위(Zone_Z1_Mars/SL_Kit/M2_floating_rock 4개, 650–1060m 높이 22–37m) 숨김. 레퍼런스 협곡에는 없음
        //  shafts: 1000m 길을 가로지르는 반투명 빛기둥(Zone_Z1_Mars/SL_Shafts_Mars, 폭 250m) 숨김
        //  led   : 길 가장자리 촘촘한 LED(SpeedCues_Dense/*/LED, 1m마다, 11/27 속도감 시험)가 같은 자리의 원본 청록 LED(sl_track.py build_led, 6m마다)를 덮어
        //          길에 칠한 흰 점선처럼 보였음 → 4m마다 한 마디를 청록 빛 점(#1AA8FF 세기 1.8, 0.5m)으로, 나머지 흰 마디는 세기 6 → 1
        //          옅은 청록(#9FE3FF)은 맵 후처리(Neutral 톤 매핑, 블룸 문턱 1)에서 세기를 올려도 흰색으로 눌려 거의 안 보였음(A–D안 시험)
        public const string LedMatPath = "Assets/Scrun/Experiments/MapDress/Materials/SL_LED_Edge.mat";
        public static readonly Color LedColor = new Color(0x1A / 255f, 0xA8 / 255f, 1f);   // #1AA8FF
        static readonly List<(GameObject go, bool was)> hidden = new List<(GameObject, bool)>();
        static readonly List<(Renderer r, Material m)> swapped = new List<(Renderer, Material)>();
        static readonly List<(SpaceLoopBandFx fx, List<SpaceLoopBandFx.Puff> puffs)> puffBak = new List<(SpaceLoopBandFx, List<SpaceLoopBandFx.Puff>)>();

        static Transform Root(string prefix)
        {
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include)) if (t.parent == null && t.name.StartsWith(prefix)) return t;
            return null;
        }

        static void Hide(GameObject go) { hidden.Add((go, go.activeSelf)); go.SetActive(false); }

        // 세기: SL_LED는 6이라 폰 품질(HDR 꺼짐)에서 어떤 색이든 흰색으로 잘렸음 → 색이 남는 세기로
        public static Color LedTint = LedColor; public static float LedIntensity = 1.8f;
        public static int LedEvery = 4; public static float LedCyanLen = 0.5f;   // 0 = 마디 전부 색만 바꿈
        public static float WhiteIntensity = 1f;   // 나머지 흰 마디 세기(SL_LED 6). 낮추면 청록 빛 점이 돋보임
        public const string WhiteMatPath = "Assets/Scrun/Experiments/MapDress/Materials/SL_LED_EdgeWhite.mat";

        static Material WhiteMat(Material src)
        {
            if (WhiteIntensity >= 5.99f) return src;
            var m = AssetDatabase.LoadAssetAtPath<Material>(WhiteMatPath);
            if (!m) { m = new Material(src) { name = "SL_LED_EdgeWhite" }; AssetDatabase.CreateAsset(m, WhiteMatPath); }
            m.SetFloat("_Intensity", WhiteIntensity); EditorUtility.SetDirty(m); AssetDatabase.SaveAssets();
            return m;
        }
        static readonly List<GameObject> made = new List<GameObject>();

        // 길 위 평평한 사각형(SpaceLoopSpeedCues.Quad와 같은 모양, 위를 봄)
        static void Quad(List<Vector3> v, float s0, float s1, float d0, float d1, float h)
        {
            Vector3 Pt(float s, float d) { s = Mathf.Repeat(s, track.LapLength); return track.GetPoint(s) + track.GetRight(s) * d + Vector3.up * h; }
            if (d0 < d1) { v.Add(Pt(s0, d0)); v.Add(Pt(s1, d1)); v.Add(Pt(s0, d1)); v.Add(Pt(s0, d0)); v.Add(Pt(s1, d0)); v.Add(Pt(s1, d1)); }
            else { v.Add(Pt(s0, d0)); v.Add(Pt(s0, d1)); v.Add(Pt(s1, d1)); v.Add(Pt(s0, d0)); v.Add(Pt(s1, d1)); v.Add(Pt(s1, d0)); }
        }

        static GameObject MakeLed(Transform parent, string name, List<Vector3> v, Material mat)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            var m = new Mesh { name = parent.name + "_" + name };
            var tri = new int[v.Count]; var nrm = new Vector3[v.Count];
            for (int i = 0; i < v.Count; i++) { tri[i] = i; nrm[i] = Vector3.up; v[i] = go.transform.InverseTransformPoint(v[i]); }
            m.SetVertices(v); m.SetNormals(nrm); m.SetTriangles(tri, 0); m.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            return go;
        }

        static Material LedMat()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(LedMatPath);
            if (!m)
            {
                var src = AssetDatabase.LoadAssetAtPath<Material>("Assets/Scrun/SpaceLoop/Materials/SL_LED.mat");
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(LedMatPath));
                m = new Material(src) { name = "SL_LED_Edge" };
                AssetDatabase.CreateAsset(m, LedMatPath);
            }
            m.SetColor("_Color", LedTint); m.SetFloat("_Intensity", LedIntensity);
            EditorUtility.SetDirty(m); AssetDatabase.SaveAssets();
            return m;
        }

        public static string Preview(string whatList)
        {
            Remove();
            string log = "";
            // 옵션은 쉼표로 나눈 정확한 이름으로(예전엔 문자열 포함이라 "ledfbx"만 줘도 "led"가 같이 돌았음, 12/01 전반 세션 지적)
            var what = new HashSet<string>(whatList.Split(','));
            if (what.Contains("clouds"))
            {
                var b = Root("Boundary_0000"); var fx = b ? b.GetComponentInChildren<SpaceLoopBandFx>(true) : null;
                if (fx) { puffBak.Add((fx, new List<SpaceLoopBandFx.Puff>(fx.puffs))); log += "구름 덩이 " + fx.puffs.Count + "개 뺌 / "; fx.puffs = new List<SpaceLoopBandFx.Puff>(); fx.Build(); EditorUtility.SetDirty(fx); }
                else log += "0m 구름 덩이 없음 / ";
            }
            var mars = Root("Zone_Z1_");
            if (what.Contains("rocks") && mars)
            {
                int n = 0; var kit = mars.Find("SL_Kit");
                if (kit) foreach (Transform c in kit) if (c.name.StartsWith("M2_floating_rock") && c.gameObject.activeSelf) { Hide(c.gameObject); n++; }
                log += "뜬 바위 " + n + "개 숨김 / ";
            }
            if (what.Contains("shafts") && mars)
            {
                var sh = mars.Find("SL_Shafts_Mars"); if (sh && sh.gameObject.activeSelf) { Hide(sh.gameObject); log += "화성 빛기둥 숨김 / "; }
            }
            if (what.Contains("led"))
            {
                var cues = Root("SpeedCues_Dense"); var mat = LedMat(); int n = 0;
                if (cues && LedEvery <= 0) foreach (var r in cues.GetComponentsInChildren<MeshRenderer>(true)) if (r.name == "LED") { swapped.Add((r, r.sharedMaterial)); r.sharedMaterial = mat; n++; }
                if (cues && LedEvery > 0)
                {
                    // 1m 마디 중 LedEvery마다 하나만 청록으로 빛나게(레퍼런스는 4–5m마다 빛 점), 나머지는 원래 흰 마디 그대로(속도감 11/27)
                    if (P == null || !track) Sample();
                    foreach (Transform ch in cues)
                    {
                        var led = ch.Find("LED"); if (!led || !int.TryParse(ch.name.Replace("Cues_", ""), out int c0)) continue;
                        if (ch.Find("LED_Cyan")) continue;   // 이미 저장된 장면에 다시 돌릴 때 두 겹이 되지 않게
                        float s0 = c0, s1 = Mathf.Min(track.LapLength, s0 + 100f);
                        var w = new List<Vector3>(); var c = new List<Vector3>();
                        for (float s = s0 + 0.2f; s < s1; s += 1f)
                        {
                            bool cyan = Mathf.RoundToInt(s - 0.2f) % LedEvery == 0;
                            foreach (var sg in new[] { -1f, 1f })
                                if (cyan) Quad(c, s + 0.1f, s + 0.1f + LedCyanLen, sg * 3.62f, sg * 3.78f, 0.034f); else Quad(w, s, s + 0.6f, sg * 3.62f, sg * 3.78f, 0.032f);
                        }
                        Hide(led.gameObject);
                        made.Add(MakeLed(ch, "LED_White", w, WhiteMat(led.GetComponent<MeshRenderer>().sharedMaterial)));
                        made.Add(MakeLed(ch, "LED_Cyan", c, mat));
                        n++;
                    }
                }
                log += "가장자리 LED " + n + "덩어리 색 #" + ColorUtility.ToHtmlStringRGB(LedTint) + " 세기 " + LedIntensity + (LedEvery > 0 ? " " + LedEvery + "m마다, 흰 마디 세기 " + WhiteIntensity : " 전부") + " / ";
            }
            if (what.Contains("ledfbx"))
            {
                // 맵 원본 LED(구간마다 SL_LED, sl_track.py build_led: 6m마다 1.3m)가 1m 흰 마디 밑에 같은 자리로 깔려 있어
                //  군데군데 마디가 길게 이어 붙어 보였음(12/01 상준 "LED가 겹쳐져서 이상한 곳") → 원본을 끄고 촘촘한 한 겹만
                int n = 0;
                foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
                {
                    if (t.parent == null || t.parent.parent != null || !t.parent.name.StartsWith("Zone_Z") || t.name != "SL_LED" || !t.gameObject.activeSelf) continue;
                    Hide(t.gameObject); n++;
                }
                log += "원본 가장자리 LED " + n + "구간 끔 / ";
            }
            if (mars) EditorSceneManager.MarkSceneDirty(mars.gameObject.scene);
            return log;
        }

        public static string Remove()
        {
            foreach (var h in hidden) if (h.go) h.go.SetActive(h.was);
            foreach (var s in swapped) if (s.r) s.r.sharedMaterial = s.m;
            foreach (var p in puffBak) if (p.fx) { p.fx.puffs = p.puffs; p.fx.Build(); }
            foreach (var g in made) if (g) Object.DestroyImmediate(g);
            int k = hidden.Count + swapped.Count + puffBak.Count + made.Count;
            hidden.Clear(); swapped.Clear(); puffBak.Clear(); made.Clear();
            return "정리 미리보기 되돌림 " + k;
        }

        public static string ApplyAndSave(string what)
        {
            if (EditorApplication.isPlaying) return "재생 중에는 안 됨";
            string log = Preview(what);
            hidden.Clear(); swapped.Clear(); puffBak.Clear(); made.Clear();   // 저장할 것이라 되돌리지 않음
            var scene = EditorSceneManager.GetActiveScene(); EditorSceneManager.MarkSceneDirty(scene);
            return (EditorSceneManager.SaveScene(scene) ? "저장함 " : "저장 실패 ") + scene.path + " : " + log;
        }
    }
}
