using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Scrun.Experiments.EditorTools
{
    // 우주 루프 경계 5곳 "궤도 링 터널"(11/28 상준 결정: 링 뼈대 + 구간 재질, 검토 문서 art/review_1127/map_enrich 7장).
    // 600m를 먼저 만들어 보고(11/28 "여기까지 반영") 같은 뼈대로 0·1200·1800·2400m. 경계마다 다른 것은 아래 표(링·빛 색, 앞뒤 꾸미기)뿐.
    //  - 터널: 경계 25m 앞부터 5m 뒤까지 링 7개(SpaceLoopBoundaryTunnel, 메쉬는 실행·편집 때 만들고 장면에는 저장 안 함)
    //  - 다음 구간은 터널 안(경계 15m 앞)부터 켬(SpaceLoopStreamer.enterPad), 하늘·안개·조명은 경계 22–2m 앞에서 바꾸고 50m 앞부터 25% 미리(SpaceLoopAtmosphere.edges)
    //  - 꾸미기: Kit 에셋만. (에셋, 경계 기준 거리, 옆(+오른쪽), 길 위 높이, 길 방향 기준 돌림°, 크기, 앞 물체 위에)
    // 메뉴 Scrun/Experiments/Map Boundary/…  저장은 "Apply … And Save"만 함
    public static class BoundaryTunnelTools
    {
        const string MatDir = "Assets/Scrun/Experiments/MapBoundary/";

        public class Spec
        {
            public string name; public int zone; public float at;
            public Color ringIn, ringOut, lightIn, lightOut;
            public float fxExitBefore = float.NaN;   // 앞 구간 연출을 경계 몇 m 앞에서 끌지(NaN = 그대로)
            public float rootsExitBefore = float.NaN; // 앞 구간 자체를 경계 몇 m 앞에서 끌지(얼음의 오로라)
            public SpaceLoopBoundaryTunnel.Accent accent;
            public float preAmount = 0.25f;           // 문 앞 50m에서 다음 구간 하늘·안개를 미리 섞는 양
            public (string a, float ds, float d, float h, float yaw, float sc, bool onTop)[] dress;
        }

        static Color C(float r, float g, float b) => new Color(r, g, b);

        public static readonly Spec[] Specs =
        {
            // 0m 달 → 구름(출발·결승): 흰 금속 + 브랜드 파랑 빛, 빛 남색 → 하늘색. 2960m 밤낮 급변
            new Spec { name = "0000", zone = 0, at = 3000f, accent = SpaceLoopBoundaryTunnel.Accent.CloudWrap, ringIn = C(0.86f, 0.88f, 0.92f), ringOut = C(0.93f, 0.94f, 0.96f), lightIn = C(0.16f, 0.24f, 0.75f), lightOut = C(0.45f, 0.78f, 1.0f),
                dress = new[] {
                    // 달 땅은 길보다 조금 낮아(1m 위에 놓으면 떠 보였음) 1–1.5m 내림
                    ("L1_lunar_rock_a", -46f, -10f, -1.0f, 30f, 1.0f, false), ("B7_solar_panel", -38f, -12f, -1.2f, 90f, 1.0f, false), ("L1_lunar_rock_c", -31f, 9f, -1.0f, 120f, 0.8f, false),
                    ("V2_lander", -60f, -24f, -1.5f, 40f, 0.8f, false),
                    ("SKY02_platform", 16f, 24f, -2.5f, 0f, 0.6f, false), ("B5_antenna_tower", 16f, 24f, 0f, 0f, 0.6f, true),
                    ("S1_jellyfish", 20f, -13f, 6f, 0f, 1.0f, false), ("S1_jellyfish", 34f, 11f, 9f, 60f, 0.8f, false),
                } },
            // 600m 구름 → 화성: 흰 금속 → 녹슨 금속, 빛 흰 → 노을 주황. 떠 있는 화성 절벽
            new Spec { name = "0600", zone = 1, at = 600f, preAmount = 0.35f, ringIn = C(0.90f, 0.91f, 0.93f), ringOut = C(0.52f, 0.22f, 0.12f), lightIn = C(1.0f, 0.97f, 0.92f), lightOut = C(1.0f, 0.48f, 0.16f),
                dress = new[] {
                    // 구름 쪽 떠 있는 바위는 뺌(짙은 회색이 구름 하늘에서 잔해처럼 보였음, 11/28). 대신 문 앞 50m 하늘·안개에 붉은 먼지 빛(preAmount 0.35)
                    ("SKY02_platform", -60f, 28f, -2.5f, 0f, 0.7f, false), ("B5_antenna_tower", -60f, 28f, 0f, 20f, 0.7f, true),
                    ("SKY02_platform", -44f, -30f, -3.0f, 40f, 0.7f, false), ("B7_solar_panel", -44f, -30f, 0f, 90f, 1.0f, true),
                    ("SKY02_platform", -29f, 15f, -1.2f, 0f, 0.45f, false), ("SKY06_crane_arm", -29f, 15f, 0f, -90f, 0.9f, true),
                    ("SKY02_platform", -29f, -15f, -1.2f, 0f, 0.45f, false), ("SKY06_crane_arm", -29f, -15f, 0f, 90f, 0.9f, true),
                    ("SKY02_platform", -80f, -60f, -7f, 0f, 1.0f, false), ("V3_rocket", -80f, -60f, 0f, 0f, 1.6f, true),
                    ("SKY05_airship", 0f, -30f, 16f, 30f, 0.8f, false),
                    ("M2_floating_rock", -3f, -22f, 10f, 0f, 0.8f, false),
                    ("MARS04_boulder_a", 12f, -7.6f, 0f, 30f, 0.6f, false),
                    ("M2_floating_rock", 19f, 16f, 5f, 0f, 0.8f, false), ("M2_floating_rock", 33f, 24f, 10f, 0f, 1.0f, false),
                } },
            // 1200m 화성 → 숲: 붉은 바위 링, 안쪽 청록 결정, 빛 주황 → 청록. 노을 → 밤
            new Spec { name = "1200", zone = 2, at = 1200f, accent = SpaceLoopBoundaryTunnel.Accent.RockCrystal, ringIn = C(0.50f, 0.24f, 0.14f), ringOut = C(0.30f, 0.20f, 0.16f), lightIn = C(1.0f, 0.52f, 0.18f), lightOut = C(0.15f, 0.95f, 0.85f),
                dress = new[] {
                    // 오른쪽은 호수라 땅 소품은 왼쪽에만
                    ("MARS04_boulder_a", -44f, -8f, 0f, 60f, 0.8f, false), ("FOR05_mossy_rock_a", -34f, -10f, 0f, 0f, 0.8f, false),
                    ("M3_crystal", -27f, -7.2f, 0f, 20f, 0.9f, false), ("M3_crystal", -24f, -10f, 0f, 200f, 0.7f, false),
                    ("FOR05_mossy_rock_b", 9f, -8f, 0f, 90f, 0.9f, false), ("F2_mushroom_a", 14f, -7.5f, 0f, 0f, 1.0f, false), ("F2_mushroom_b", 22f, -10.5f, 0f, 40f, 1.1f, false),
                    ("F2_mushroom_c", 30f, -8f, 0f, 80f, 0.9f, false),
                } },
            // 1800m 숲 → 얼음: 이끼 링 → 서리 링, 빛 초록 → 차가운 파랑. 반반 화면
            new Spec { name = "1800", zone = 3, at = 1800f, accent = SpaceLoopBoundaryTunnel.Accent.MossFrost, ringIn = C(0.26f, 0.40f, 0.22f), ringOut = C(0.82f, 0.90f, 0.98f), lightIn = C(0.40f, 1.0f, 0.50f), lightOut = C(0.50f, 0.78f, 1.0f),
                dress = new[] {
                    // 오른쪽은 호수·얼음 물이라 땅 소품은 왼쪽에만
                    ("FOR05_mossy_rock_c", -44f, -8f, 0f, 0f, 0.9f, false), ("FOR05_mossy_rock_a", -36f, -10.5f, 0f, 120f, 0.8f, false),
                    ("ICE05_ice_chunk_a", -34f, -9.5f, 0f, 0f, 0.45f, false), ("ICE05_ice_chunk_b", -32f, -7.5f, 0f, 90f, 0.4f, false),   // 터널 입구(−25m)에 붙이면 반투명 판 너머로 비침
                    ("ICE05_ice_chunk_c", 10f, -8f, 0f, 30f, 0.7f, false), ("ICE05_ice_chunk_a", 22f, -10.5f, 0f, 160f, 0.8f, false),
                    ("ICE06_research_dome", 70f, -34f, 0f, 0f, 0.6f, false),
                } },
            // 2400m 얼음 → 달: 얼음 링 → 기지 금속 에어록, 빛 파랑 → 주황 유도등. 오로라·눈은 터널 전에 끔
            new Spec { name = "2400", zone = 4, at = 2400f, accent = SpaceLoopBoundaryTunnel.Accent.Airlock, ringIn = C(0.72f, 0.86f, 0.96f), ringOut = C(0.46f, 0.48f, 0.52f), lightIn = C(0.50f, 0.80f, 1.0f), lightOut = C(1.0f, 0.55f, 0.10f),
                fxExitBefore = 28f, rootsExitBefore = 10f,
                dress = new[] {
                    ("ICE05_ice_chunk_b", -44f, -9.5f, 0f, 0f, 0.7f, false), ("ICE05_ice_chunk_c", -36f, -8f, 0f, 70f, 0.6f, false),
                    ("A1_bollard_light", -27f, 6.9f, 0f, 0f, 1.0f, false), ("A1_bollard_light", -27f, -6.9f, 0f, 0f, 1.0f, false),
                    ("L1_lunar_rock_a", 12f, -9f, 0f, 0f, 0.9f, false), ("B10_crate_a", 16f, 8f, 0f, 20f, 1.0f, false), ("B10_crate_b", 17.5f, 9.2f, 0f, 70f, 1.0f, false),
                    ("B2_hangar", 70f, 34f, 0f, -90f, 0.6f, false),
                } },
        };

        static Spec Find(string name) { foreach (var s in Specs) if (s.name == name) return s; return null; }
        static T FindObj<T>() where T : Object => Object.FindAnyObjectByType<T>(FindObjectsInactive.Include);

        [MenuItem("Scrun/Experiments/Map Boundary/Preview All 5 (no save)")]
        public static void PreviewAllMenu() { foreach (var s in Specs) Debug.Log("[경계] " + Preview(s.name)); }
        [MenuItem("Scrun/Experiments/Map Boundary/Remove All 5 (no save)")]
        public static void RemoveAllMenu() { foreach (var s in Specs) Debug.Log("[경계] " + Remove(s.name)); }
        [MenuItem("Scrun/Experiments/Map Boundary/Apply 600 And Save")]
        public static void Apply600Menu() { Debug.Log("[경계] " + ApplyAndSave(new[] { "0600" })); }
        [MenuItem("Scrun/Experiments/Map Boundary/Apply All 5 And Save")]
        public static void ApplyAllMenu() { Debug.Log("[경계] " + ApplyAndSave(new[] { "0000", "0600", "1200", "1800", "2400" })); }

        [MenuItem("Scrun/Experiments/Map Boundary/Preview Hybrid All 5 (no save)")]
        public static void PreviewHybridMenu() { foreach (var h in Hybrids) Debug.Log("[경계] " + PreviewH(h.name)); }
        [MenuItem("Scrun/Experiments/Map Boundary/Apply Hybrid All 5 And Save")]
        public static void ApplyHybridMenu() { Debug.Log("[경계] " + ApplyHybridAndSave(new[] { "0000", "0600", "1200", "1800", "2400" })); }

        // 합친 안 저장(상준 확인 뒤에만). 터널·구름 덩이 메쉬는 DontSaveInEditor라 장면에는 설정값만 들어감
        public static string ApplyHybridAndSave(string[] names)
        {
            if (EditorApplication.isPlaying) return "재생 중에는 안 됨";
            string log = "";
            foreach (var n in names) log += PreviewH(n) + " / ";
            var scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            bool ok = EditorSceneManager.SaveScene(scene);
            return (ok ? "저장함 " : "저장 실패 ") + scene.path + " : " + log;
        }

        // 옛 이름(600m 시안 때 배치가 부르던 것)
        public static string Preview() => Preview("0600");
        public static string Remove() => Remove("0600");

        public static string ApplyAndSave(string[] names)
        {
            if (EditorApplication.isPlaying) return "재생 중에는 안 됨";
            string log = "";
            foreach (var n in names) log += Preview(n) + " / ";
            var scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            bool ok = EditorSceneManager.SaveScene(scene);
            return (ok ? "저장함 " : "저장 실패 ") + scene.path + " : " + log;
        }

        public static string Preview(string name)
        {
            var sp = Find(name); if (sp == null) return "없는 경계 " + name;
            var track = FindObj<SplineTrack>(); var runner = FindObj<RunnerController>();
            var streamer = FindObj<SpaceLoopStreamer>(); var atmo = FindObj<SpaceLoopAtmosphere>();
            if (!track || !streamer || !atmo) return "SpaceLoop 장면을 열고 실행(코스·스트리머·대기 필요)";
            string rootName = "Boundary_" + sp.name;
            var root = GameObject.Find(rootName);
            if (!root) root = new GameObject(rootName);
            var tun = root.GetComponent<SpaceLoopBoundaryTunnel>();
            if (!tun) tun = root.AddComponent<SpaceLoopBoundaryTunnel>();
            var so = new SerializedObject(tun);
            so.FindProperty("track").objectReferenceValue = track; so.FindProperty("runner").objectReferenceValue = runner; so.ApplyModifiedProperties();
            tun.startDistance = sp.at - 25f;
            tun.ringIn = sp.ringIn; tun.ringOut = sp.ringOut; tun.lightIn = sp.lightIn; tun.lightOut = sp.lightOut;
            tun.glowFadeStart = sp.at - 12f; tun.glowFadeEnd = sp.at + 1f;
            // v2: 링·장식 = 맵 SL_Hard(정점 색), 빛 = 맵 SL_LightVC(정점 색 발광) → 터널 하나 그리기 5번
            tun.ringMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Scrun/SpaceLoop/Materials/SL_Hard.mat");
            tun.lightMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Scrun/SpaceLoop/Materials/SL_LightVC.mat");
            tun.skinMat = Mat(MatDir + "Tunnel_Skin.mat", "skin"); tun.glowMat = Mat(MatDir + "Tunnel_ExitGlow.mat", "glow");
            tun.accent = sp.accent;
            EditorUtility.SetDirty(tun);
            tun.Build();
            Undo.RecordObject(streamer, "enter pad"); streamer.SetEnterPad(sp.zone, 15f);
            int prev = (sp.zone + 4) % 5;
            if (!float.IsNaN(sp.fxExitBefore)) streamer.SetFxExitPad(prev, -sp.fxExitBefore, true);
            if (!float.IsNaN(sp.rootsExitBefore)) streamer.SetRootExitPad(prev, -sp.rootsExitBefore, true);
            EditorUtility.SetDirty(streamer);
            Undo.RecordObject(atmo, "edge");
            var list = new System.Collections.Generic.List<SpaceLoopAtmosphere.Edge>(atmo.edges ?? new SpaceLoopAtmosphere.Edge[0]);
            list.RemoveAll(e => e == null || e.zone == sp.zone);
            float at = sp.zone == 0 ? 0f : sp.at;   // 구간 0의 시작 경계는 0m(=3000m)
            list.Add(new SpaceLoopAtmosphere.Edge { zone = sp.zone, center = at - 10f, half = 12f, preStart = at - 50f, preAmount = sp.preAmount });
            atmo.edges = list.ToArray(); EditorUtility.SetDirty(atmo);
            int dressed = Dress(root.transform, track, sp);
            EditorSceneManager.MarkSceneDirty(root.scene);
            return sp.name + "m 터널(저장 전): 링 " + tun.ringCount + "개 " + tun.startDistance + "–" + tun.EndDistance + "m, 꾸미기 " + dressed;
        }

        public static string Remove(string name)
        {
            var sp = Find(name); if (sp == null) return "없는 경계 " + name;
            var root = GameObject.Find("Boundary_" + sp.name);
            if (root) Object.DestroyImmediate(root);
            var streamer = FindObj<SpaceLoopStreamer>(); var atmo = FindObj<SpaceLoopAtmosphere>();
            if (streamer) { streamer.SetEnterPad(sp.zone, -1f); if (!float.IsNaN(sp.fxExitBefore)) streamer.SetFxExitPad((sp.zone + 4) % 5, 0f, false); if (!float.IsNaN(sp.rootsExitBefore)) streamer.SetRootExitPad((sp.zone + 4) % 5, 0f, false); EditorUtility.SetDirty(streamer); }
            if (atmo && atmo.edges != null) { var l = new System.Collections.Generic.List<SpaceLoopAtmosphere.Edge>(atmo.edges); l.RemoveAll(e => e == null || e.zone == sp.zone); atmo.edges = l.ToArray(); EditorUtility.SetDirty(atmo); }
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            return sp.name + "m 터널·경계 설정 뺌(저장 전)";
        }

        // ---------- 안 A: 섞임 띠 + 열린 문(11/28 상준 "링 터널은 다음 구간을 멀리서 못 본다") ----------
        //  - 450–750m에서 하늘·안개·빛을 천천히(경계 ± 150m), 화성 구간은 예전처럼 150m 앞부터 켬(멀리서 보임)
        //  - 구름 사이 붉은 바위 섬이 450m부터 하나둘 → 점점 크고 많게, 경계 가까이는 구름 바다에서 솟은 절벽이 화성 절벽을 받침(떠 있는 절벽 해결)
        //  - 600m에 링 2개만(판·출구 빛 없음): 문 너머가 그대로 보임. 링·Kit 재질은 터널 v2 것을 그대로
        public static readonly Spec SpecA = new Spec
        {
            name = "0600", zone = 1, at = 600f,
            ringIn = C(0.90f, 0.91f, 0.93f), ringOut = C(0.62f, 0.30f, 0.16f), lightIn = C(1.0f, 0.97f, 0.92f), lightOut = C(1.0f, 0.48f, 0.16f),
            dress = new[] {
                // 구름 쪽 기지(흰 금속 + 파랑)
                ("SKY02_platform", -60f, 28f, -2.5f, 0f, 0.7f, false), ("B5_antenna_tower", -60f, 28f, 0f, 20f, 0.7f, true),
                ("SKY02_platform", -44f, -30f, -3.0f, 40f, 0.7f, false), ("B7_solar_panel", -44f, -30f, 0f, 90f, 1.0f, true),
                ("SKY02_platform", -80f, -60f, -7f, 0f, 1.0f, false), ("V3_rocket", -80f, -60f, 0f, 0f, 1.6f, true),
                ("SKY05_airship", -10f, -30f, 18f, 30f, 0.8f, false),
                // 바위 섬: 멀리·작게 → 가까이·크게(450 → 600m)
                ("M2_floating_rock", -148f, 45f, 2f, 0f, 0.7f, false), ("M2_floating_rock", -122f, -50f, 4f, 40f, 0.9f, false),
                // 메사(70m 탁자 바위)는 0.3–0.4배로 멀리(1배 근처는 다리 옆에 벽처럼 섰음)
                ("MARS03_mesa", -100f, 64f, -4f, 0f, 0.28f, false), ("M2_floating_rock", -84f, 36f, 6f, 80f, 1.1f, false),
                ("MARS03_mesa", -74f, -60f, -3f, 30f, 0.33f, false), ("MARS03_mesa", -56f, 48f, -2f, 60f, 0.38f, false), ("MARS04_boulder_a", -56f, 48f, 0f, 0f, 0.8f, true),
                ("MARS03_mesa", -40f, -36f, -3f, 10f, 0.32f, false), ("MARS03_mesa", -24f, -27f, -1.5f, 120f, 0.38f, false),
                ("MARS03_mesa", -26f, 36f, -2f, 200f, 0.4f, false), ("MARS04_boulder_c", -26f, 36f, 0f, 0f, 1.0f, true),
                // 떠 있던 화성 절벽(600m 링 문 바로 뒤 길 왼쪽 지층 벽의 앞 끝) 밑을 구름 바다에서 솟은 절벽 두 층으로 받침
                ("MARS02_cliff", -2f, -17f, -33f, 90f, 1.0f, false), ("MARS02_cliff", -2f, -17f, -17f, 90f, 1.0f, false),
                ("MARS02_cliff", 8f, -18f, -33f, 90f, 1.0f, false), ("MARS02_cliff", 8f, -18f, -17f, 90f, 1.0f, false),
                // 화성 쪽
                ("MARS04_boulder_a", 12f, -7.6f, 0f, 30f, 0.6f, false),
                ("M2_floating_rock", 19f, 16f, 5f, 0f, 0.8f, false), ("M2_floating_rock", 33f, 24f, 10f, 0f, 1.0f, false),
            },
        };

        public static string PreviewA()
        {
            Remove("0600");   // 저장된 링 터널은 메모리에서만 뺌(저장 안 함)
            var track = FindObj<SplineTrack>(); var runner = FindObj<RunnerController>();
            var streamer = FindObj<SpaceLoopStreamer>(); var atmo = FindObj<SpaceLoopAtmosphere>();
            var root = GameObject.Find("Boundary_0600_A"); if (!root) root = new GameObject("Boundary_0600_A");
            var tun = root.GetComponent<SpaceLoopBoundaryTunnel>(); if (!tun) tun = root.AddComponent<SpaceLoopBoundaryTunnel>();
            var so = new SerializedObject(tun);
            so.FindProperty("track").objectReferenceValue = track; so.FindProperty("runner").objectReferenceValue = runner; so.ApplyModifiedProperties();
            var sp = SpecA;
            tun.startDistance = 594f; tun.ringCount = 2; tun.spacing = 10f; tun.skin = false; tun.exitGlow = false; tun.accent = SpaceLoopBoundaryTunnel.Accent.None;
            tun.ringIn = sp.ringIn; tun.ringOut = sp.ringOut; tun.lightIn = sp.lightIn; tun.lightOut = sp.lightOut;
            tun.ringMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Scrun/SpaceLoop/Materials/SL_Hard.mat");
            tun.lightMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Scrun/SpaceLoop/Materials/SL_LightVC.mat");
            tun.skinMat = Mat(MatDir + "Tunnel_Skin.mat", "skin"); tun.glowMat = Mat(MatDir + "Tunnel_ExitGlow.mat", "glow");
            tun.Build();
            streamer.SetEnterPad(1, -1f);   // 화성은 예전처럼 150m 앞부터(멀리서 보임)
            var list = new System.Collections.Generic.List<SpaceLoopAtmosphere.Edge>(atmo.edges ?? new SpaceLoopAtmosphere.Edge[0]);
            list.RemoveAll(e => e == null || e.zone == 1);
            list.Add(new SpaceLoopAtmosphere.Edge { zone = 1, center = 600f, half = 150f, preStart = 450f, preAmount = 0f });
            atmo.edges = list.ToArray();
            int n = Dress(root.transform, track, sp);
            return "안 A(저장 전): 링 2개 594·604m, 하늘 450–750m, 화성 450m부터, 꾸미기 " + n;
        }

        public static string RemoveA()
        {
            var root = GameObject.Find("Boundary_0600_A"); if (root) Object.DestroyImmediate(root);
            var atmo = FindObj<SpaceLoopAtmosphere>();
            if (atmo && atmo.edges != null) { var l = new System.Collections.Generic.List<SpaceLoopAtmosphere.Edge>(atmo.edges); l.RemoveAll(e => e == null || e.zone == 1); atmo.edges = l.ToArray(); }
            return "안 A 뺌";
        }

        // ---------- 합친 안(11/29 상준 "링 v2 + 섞임 띠 합치기") ----------
        // 안 A는 다음 구간을 150m 앞부터 켜서 화성 땅·지층 벽의 잘린 끝이 그대로 보였음(probe: Zone_Z1_Mars/SL_Ground, SL_StrataWalls).
        // 그래서 다음 구간 지형은 링 v2 터널 안(경계 15m 앞)에서만 켜고, 멀리서 오는 느낌은 둘로 줌:
        //  - 하늘·안개·빛을 경계 ±150m에 걸쳐 천천히(경계에서 반쯤)
        //  - 앞 구간 마지막 150m에 다음 구간을 닮은 Kit 소품이 점점 많고 크게(구간 지형은 안 씀 → 잘린 면 없음)
        // 구름 덩이(바위 섬 밑단 가리기, 눈 더미, 달 위로 넘어오는 구름)와 오로라 옅게는 SpaceLoopBandFx
        public class Hybrid
        {
            public string name; public float half = 150f; public bool auroraFade; public bool islandSkirt;
            public (string a, float ds, float d, float h, float yaw, float sc, bool onTop)[] dress;
            public (float ds, float d, float h, float r, int n)[] clouds = new (float, float, float, float, int)[0];   // 구름 무리(경계 기준 거리, 옆, 높이, 퍼짐, 덩이 수)
            public (float ds, float d, float r)[] snow = new (float, float, float)[0];                                 // 길 옆 눈 더미
        }

        static readonly (string, float, float, float, float, float, bool)[] CloudBase0600 =
        {
            ("SKY02_platform", -60f, 28f, -2.5f, 0f, 0.7f, false), ("B5_antenna_tower", -60f, 28f, 0f, 20f, 0.7f, true),
            ("SKY02_platform", -44f, -30f, -3.0f, 40f, 0.7f, false), ("B7_solar_panel", -44f, -30f, 0f, 90f, 1.0f, true),
            ("SKY02_platform", -29f, 15f, -1.2f, 0f, 0.45f, false), ("SKY06_crane_arm", -29f, 15f, 0f, -90f, 0.9f, true),
            ("SKY02_platform", -29f, -15f, -1.2f, 0f, 0.45f, false), ("SKY06_crane_arm", -29f, -15f, 0f, 90f, 0.9f, true),
            ("SKY02_platform", -80f, -60f, -7f, 0f, 1.0f, false), ("V3_rocket", -80f, -60f, 0f, 0f, 1.6f, true),
            ("SKY05_airship", -10f, -30f, 18f, 30f, 0.8f, false),
        };

        static (string, float, float, float, float, float, bool)[] Cat(params (string, float, float, float, float, float, bool)[][] parts)
        {
            var l = new System.Collections.Generic.List<(string, float, float, float, float, float, bool)>();
            foreach (var p in parts) l.AddRange(p);
            return l.ToArray();
        }

        public static readonly Hybrid[] Hybrids =
        {
            // 600m 구름 → 화성: 480m부터 구름 바다에 낮은 붉은 탁자 바위 섬(윗면만 보이게, 밑단은 구름 덩이로), 머리 위 떠 있는 바위 없음
            // 섬 밑단은 구름 구간 구름 둑에 묻힘(따로 만든 구름 덩이는 풍선처럼 보여 뺌, 11/29)
            new Hybrid { name = "0600", dress = Cat(CloudBase0600, new[] {
                // 윗면을 길보다 5–11m 위에(길 높이 아래로 두면 구름 둑에 묻혀 안 보였음, 11/29). 높이 30m 탁자 바위 × 0.3–0.45 → 밑은 길보다 아래
                ("MARS03_mesa", -128f, 62f, 5.0f, 0f, 0.30f, false),
                ("MARS03_mesa", -106f, -58f, 6.0f, 40f, 0.34f, false),
                ("MARS03_mesa", -86f, 56f, 7.5f, 70f, 0.38f, false), ("MARS04_boulder_a", -86f, 56f, 0f, 0f, 1.0f, true),
                ("MARS03_mesa", -54f, -78f, 9.0f, 15f, 0.42f, false),   // −80m 로켓 받침(지름 25m)과 안 겹치게
                ("MARS03_mesa", -48f, 66f, 11.0f, 120f, 0.45f, false), ("MARS04_boulder_c", -48f, 66f, 0f, 0f, 2.0f, true),
                ("MARS04_boulder_a", 12f, -7.6f, 0f, 30f, 0.6f, false),
            }) },
            // 1200m 화성 → 숲: 붉은 땅에 이끼 바위·청록 결정·버섯·작은 나무가 점점 많게(오른쪽은 호수라 왼쪽만)
            new Hybrid { name = "1200", dress = new[] {
                ("FOR05_mossy_rock_b", -140f, -9f, 0f, 0f, 0.8f, false),
                ("M3_crystal", -118f, -8f, 0f, 30f, 0.6f, false),
                ("FOR05_mossy_rock_a", -100f, -10f, 0f, 60f, 0.7f, false),
                ("F2_mushroom_c", -86f, -8.5f, 0f, 0f, 0.5f, false),
                ("FOR01_giant_tree", -74f, -12f, 0f, 0f, 0.20f, false),
                ("FOR05_mossy_rock_b", -64f, -8f, 0f, 120f, 1.0f, false), ("F2_mushroom_b", -58f, -9.5f, 0f, 40f, 0.6f, false),
                ("M3_crystal", -50f, -7.4f, 0f, 200f, 0.8f, false),
                ("FOR01_giant_tree", -44f, -12.5f, 0f, 90f, 0.26f, false),
                ("FOR05_mossy_rock_a", -38f, -9f, 0f, 0f, 0.9f, false), ("F2_mushroom_a", -33f, -10.5f, 0f, 0f, 0.5f, false),
                ("M3_crystal", -29f, -7.2f, 0f, 20f, 0.9f, false),
                ("FOR05_mossy_rock_b", 9f, -8f, 0f, 90f, 0.9f, false), ("F2_mushroom_a", 14f, -7.5f, 0f, 0f, 1.0f, false), ("F2_mushroom_b", 22f, -10.5f, 0f, 40f, 1.1f, false),
                ("F2_mushroom_c", 30f, -8f, 0f, 80f, 0.9f, false),
            } },
            // 1800m 숲 → 얼음: 서리 앉은 작은 나무, 눈 더미, 낮은 얼음 바위 → 문 가까이 얼음 벽(왼쪽만)
            new Hybrid { name = "1800", dress = new[] {
                ("ICE05_ice_chunk_c", -140f, -8.5f, 0f, 0f, 0.8f, false),
                ("FOR01_giant_tree", -120f, -12f, 0f, 0f, 0.20f, false),
                ("ICE05_ice_chunk_a", -100f, -10f, 0f, 40f, 0.35f, false),
                ("FOR01_giant_tree", -82f, -13f, 0f, 60f, 0.24f, false),
                ("ICE05_ice_chunk_c", -70f, -8f, 0f, 90f, 1.1f, false), ("ICE05_ice_chunk_a", -60f, -11f, 0f, 0f, 0.5f, false),
                ("ICE01_ice_cliff", -48f, -17f, 0f, 90f, 0.28f, false),
                ("FOR01_giant_tree", -40f, -12f, 0f, 150f, 0.22f, false),
                ("ICE05_ice_chunk_a", -34f, -9.5f, 0f, 0f, 0.45f, false), ("ICE05_ice_chunk_b", -32f, -7.5f, 0f, 90f, 0.4f, false),
                ("ICE05_ice_chunk_c", 10f, -8f, 0f, 30f, 0.7f, false), ("ICE05_ice_chunk_a", 22f, -10.5f, 0f, 160f, 0.8f, false),
                ("ICE06_research_dome", 70f, -34f, 0f, 0f, 0.6f, false),
            },
                snow = new[] { (-130f, -9f, 1.0f), (-110f, -11f, 1.2f), (-95f, -8.5f, 1.0f), (-88f, -12f, 1.6f), (-75f, -9.5f, 1.4f), (-66f, -13f, 1.8f),
                               (-55f, -8.8f, 1.5f), (-50f, -11f, 2.0f), (-42f, -9f, 1.8f), (-36f, -12.5f, 2.2f), (-30f, -8.6f, 1.6f) } },
            // 2400m 얼음 → 달: 얼음 바위가 줄고 회색 달 바위가 늘며, 2340m부터 주황 유도등. 오로라는 2280–2385m에 옅어지며 꺼짐
            new Hybrid { name = "2400", auroraFade = true, dress = new[] {
                ("ICE05_ice_chunk_b", -150f, -9.5f, 0f, 0f, 0.6f, false), ("ICE05_ice_chunk_c", -125f, -8f, 0f, 70f, 0.9f, false),
                ("L1_lunar_rock_c", -140f, -9f, 0f, 0f, 1.0f, false),
                ("L1_lunar_rock_a", -110f, -11f, 0f, 40f, 0.5f, false), ("L1_lunar_rock_c", -90f, -8.5f, 0f, 90f, 1.3f, false),
                ("L1_lunar_rock_a", -72f, -10f, 0f, 0f, 0.7f, false), ("L1_lunar_rock_a", -55f, -12f, 0f, 120f, 0.9f, false),
                ("L1_lunar_rock_c", -48f, -8.4f, 0f, 10f, 1.5f, false), ("L1_lunar_rock_a", -38f, -10.5f, 0f, 200f, 1.0f, false),
                ("A1_bollard_light", -60f, 6.9f, 0f, 0f, 1.0f, false), ("A1_bollard_light", -60f, -6.9f, 0f, 0f, 1.0f, false),
                ("A1_bollard_light", -52f, 6.9f, 0f, 0f, 1.0f, false), ("A1_bollard_light", -52f, -6.9f, 0f, 0f, 1.0f, false),
                ("A1_bollard_light", -44f, 6.9f, 0f, 0f, 1.0f, false), ("A1_bollard_light", -44f, -6.9f, 0f, 0f, 1.0f, false),
                ("A1_bollard_light", -36f, 6.9f, 0f, 0f, 1.0f, false), ("A1_bollard_light", -36f, -6.9f, 0f, 0f, 1.0f, false),
                ("A1_bollard_light", -28f, 6.9f, 0f, 0f, 1.0f, false), ("A1_bollard_light", -28f, -6.9f, 0f, 0f, 1.0f, false),
                ("L1_lunar_rock_a", 12f, -9f, 0f, 0f, 0.9f, false), ("B10_crate_a", 16f, 8f, 0f, 20f, 1.0f, false), ("B10_crate_b", 17.5f, 9.2f, 0f, 70f, 1.0f, false),
                ("B2_hangar", 70f, 34f, 0f, -90f, 0.6f, false),
            } },
            // 0m 달 → 구름(출발·결승): 달 땅 위로 구름이 하나둘 넘어오다 점점 크게, 문 지나면 구름 기지
            new Hybrid { name = "0000", dress = new[] {
                ("V2_lander", -60f, -24f, -1.5f, 40f, 0.8f, false),
                ("L1_lunar_rock_a", -46f, -10f, -1.0f, 30f, 1.0f, false), ("B7_solar_panel", -38f, -12f, -1.2f, 90f, 1.0f, false), ("L1_lunar_rock_c", -31f, 9f, -1.0f, 120f, 0.8f, false),
                ("SKY02_platform", 16f, 24f, -2.5f, 0f, 0.6f, false), ("B5_antenna_tower", 16f, 24f, 0f, 0f, 0.6f, true),
                ("S1_jellyfish", 20f, -13f, 6f, 0f, 1.0f, false), ("S1_jellyfish", 34f, 11f, 9f, 60f, 0.8f, false),
            },
                // 덩이 밑이 달 땅에 묻히게 낮게(공중에 뜬 덩이는 밑면 그늘이 짙게 보였음)
                clouds = new[] { (-135f, -48f, 0.6f, 4f, 4), (-112f, 52f, 0.8f, 5f, 5), (-90f, -40f, 1.0f, 6f, 6), (-72f, 44f, 1.2f, 7f, 7),
                                 (-56f, -36f, 1.4f, 8f, 8), (-44f, 38f, 1.6f, 8f, 8), (-32f, -26f, 1.2f, 6f, 6), (-32f, 28f, 1.4f, 6f, 6) } },
        };

        static Hybrid FindH(string name) { foreach (var h in Hybrids) if (h.name == name) return h; return null; }

        public static string PreviewH(string name)
        {
            var sp = Find(name); var hy = FindH(name); if (sp == null || hy == null) return "없는 경계 " + name;
            string log = Preview(name);   // 링 v2 터널, 다음 구간은 터널 안 15m 앞부터
            var track = FindObj<SplineTrack>(); var runner = FindObj<RunnerController>(); var atmo = FindObj<SpaceLoopAtmosphere>();
            float at = sp.zone == 0 ? 0f : sp.at;
            var list = new System.Collections.Generic.List<SpaceLoopAtmosphere.Edge>(atmo.edges ?? new SpaceLoopAtmosphere.Edge[0]);
            list.RemoveAll(e => e == null || e.zone == sp.zone);
            list.Add(new SpaceLoopAtmosphere.Edge { zone = sp.zone, center = at, half = hy.half, preStart = at - hy.half, preAmount = 0f });
            atmo.edges = list.ToArray(); EditorUtility.SetDirty(atmo);
            var root = GameObject.Find("Boundary_" + sp.name).transform;
            var hs = new Spec { name = sp.name, zone = sp.zone, at = sp.at, dress = hy.dress };
            int n = Dress(root, track, hs);
            // 구름 덩이
            var puffs = new System.Collections.Generic.List<SpaceLoopBandFx.Puff>();
            var white = new Color(1f, 1f, 1f); var snowC = new Color(0.90f, 0.95f, 1.0f);
            float lap = track.LapLength;
            if (hy.islandSkirt)
                foreach (Transform c in root.Find("Dressing"))
                {
                    if (!c.name.StartsWith("MARS03_mesa")) continue;
                    var b = Bounds(c.gameObject); float rad = Mathf.Min(b.extents.x, b.extents.z);
                    float y = b.max.y - b.size.y * 0.78f;
                    for (int k = 0; k < 7; k++)
                    {
                        float a = k / 7f * Mathf.PI * 2f + rad;
                        float rr = rad * (0.42f + 0.12f * Mathf.Sin(k * 2.3f));
                        puffs.Add(new SpaceLoopBandFx.Puff { center = new Vector3(b.center.x + Mathf.Cos(a) * rad * 0.9f, y + Mathf.Sin(k * 1.7f) * rad * 0.06f, b.center.z + Mathf.Sin(a) * rad * 0.9f), radius = rr, color = white });
                    }
                }
            int seed = 0;
            foreach (var cl in hy.clouds)
            {
                float s = Mathf.Repeat(sp.at + cl.ds, lap);
                var p0 = track.GetPoint(s) + track.GetRight(s) * cl.d;
                if (GroundY(Zone(s, lap), p0, out float gy0)) p0.y = Mathf.Max(gy0, p0.y - 6f);
                p0 += Vector3.up * cl.h;
                for (int k = 0; k < cl.n; k++)
                {
                    seed++;
                    float u = Mathf.Sin(seed * 12.9898f) * 43758.5453f; u -= Mathf.Floor(u);
                    float v = Mathf.Sin(seed * 78.233f) * 12345.678f; v -= Mathf.Floor(v);
                    var off = track.GetForward(s) * (u - 0.5f) * cl.r * 1.6f + track.GetRight(s) * (v - 0.5f) * cl.r * 1.2f + Vector3.up * (u * v - 0.25f) * cl.r * 0.5f;
                    puffs.Add(new SpaceLoopBandFx.Puff { center = p0 + off, radius = cl.r * (0.35f + 0.25f * v), color = white });
                }
            }
            foreach (var sn in hy.snow)
            {
                float s = Mathf.Repeat(sp.at + sn.ds, lap);
                var p = track.GetPoint(s) + track.GetRight(s) * sn.d;
                if (GroundY(Zone(s, lap), p, out float gy)) p.y = gy;
                p += Vector3.down * sn.r * 0.4f;
                puffs.Add(new SpaceLoopBandFx.Puff { center = p, radius = sn.r, color = snowC });
            }
            var fxT = root.Find("BandFx"); var fxGo = fxT ? fxT.gameObject : new GameObject("BandFx");
            fxGo.transform.SetParent(root, false);
            var fx = fxGo.GetComponent<SpaceLoopBandFx>(); if (!fx) fx = fxGo.AddComponent<SpaceLoopBandFx>();
            fx.puffMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Scrun/SpaceLoop/Materials/SL_Cloud.mat");
            fx.puffs = puffs; fx.runner = runner; fx.auroraFade = hy.auroraFade; fx.Build();
            EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
            return log + " → 합친 안: 하늘 ±" + hy.half + "m, 꾸미기 " + n + ", 구름 덩이 " + puffs.Count + (hy.auroraFade ? ", 오로라 옅게" : "");
        }

        public static string Sizes(string[] assets)
        {
            string log = "";
            foreach (var a in assets)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Scrun/SpaceLoop/Kit/" + a + "/" + a + ".fbx");
                if (!prefab) { log += a + " 없음 / "; continue; }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab); var b = Bounds(go); Object.DestroyImmediate(go);
                log += a + " " + b.size.ToString("F1") + " / ";
            }
            return log;
        }

        static int Dress(Transform root, Track track, Spec sp)
        {
            var old = root.Find("Dressing"); if (old) Object.DestroyImmediate(old.gameObject);
            var oldPre = root.Find("PreMix"); if (oldPre) Object.DestroyImmediate(oldPre.gameObject);   // 600m 첫 시안의 떠 있는 바위(이제 표에 있음)
            var parent = new GameObject("Dressing").transform; parent.SetParent(root, false);
            GameObject last = null; int n = 0;
            float lap = track.LapLength;
            foreach (var it in sp.dress)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Scrun/SpaceLoop/Kit/" + it.a + "/" + it.a + ".fbx");
                if (!prefab) { Debug.LogWarning("[경계] 에셋 없음 " + it.a); continue; }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                float s = Mathf.Repeat(sp.at + it.ds, lap);
                go.name = it.a + "_" + ((int)s);
                var p = track.GetPoint(s) + track.GetRight(s) * it.d + Vector3.up * it.h;
                var rot = Quaternion.LookRotation(track.GetForward(s), Vector3.up) * Quaternion.Euler(0f, it.yaw, 0f);
                go.transform.SetPositionAndRotation(p, rot); go.transform.localScale = Vector3.one * it.sc;
                // 떠 있는 플랫폼(SKY02)은 아래로 매달린 부분이 커서 윗면을 h에 맞춤(밑면을 맞추면 길 위 하늘을 덮었음), 나머지는 밑면을 h에
                var b = Bounds(go);
                bool topAlign = it.a.Contains("platform") || it.a.Contains("mesa");   // 메사(탁자 바위)도 윗면을 h에(구름 바다에서 솟은 바위 섬)
                float baseY = it.onTop && last ? Bounds(last).max.y - 0.05f : p.y;
                // 길 옆 땅 소품(h 0)은 구간 땅 높이에(11/29: 숲·화성 땅이 길보다 높은 곳에서 묻혀 안 보였음)
                if (!it.onTop && !topAlign && Mathf.Abs(it.h) < 0.01f && GroundY(Zone(s, lap), p, out float gy)) baseY = gy;
                if (b.size.y > 0f) go.transform.position += Vector3.up * (topAlign ? baseY - b.max.y : baseY - b.min.y);
                Recolor(go, sp, it.a);
                if (!it.onTop) last = go;
                n++;
            }
            return n;
        }

        static int Zone(float s, float lap) => Mathf.Clamp((int)(Mathf.Repeat(s, lap) / (lap / 5f)), 0, 4);

        // 구간 땅 메쉬(Zone_Z?_*/SL_Ground*, 꺼져 있어도)의 가장 가까운 꼭짓점 높이. 땅은 2m 격자라 4m 안에서 찾음
        static readonly System.Collections.Generic.Dictionary<int, Vector3[]> groundCache = new System.Collections.Generic.Dictionary<int, Vector3[]>();
        public static bool GroundY(int zone, Vector3 p, out float y)
        {
            y = p.y;
            if (!groundCache.TryGetValue(zone, out var vs))
            {
                var l = new System.Collections.Generic.List<Vector3>();
                foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
                {
                    if (!t.name.StartsWith("SL_Ground") || !t.parent || !t.parent.name.StartsWith("Zone_Z" + zone + "_")) continue;
                    var mf = t.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh) continue;
                    foreach (var v in mf.sharedMesh.vertices) l.Add(t.TransformPoint(v));
                }
                groundCache[zone] = vs = l.ToArray();
            }
            // 3m 안 꼭짓점 중 가장 낮은 높이(가장 가까운 점은 비탈·벽 위 점일 때가 있어 소품이 떠 보였음, 11/29 2400m), 없으면 6m 안 가장 가까운 점
            float lowest = float.PositiveInfinity, best = 36f, nearY = p.y;
            foreach (var v in vs)
            {
                float dx = v.x - p.x, dz = v.z - p.z, d2 = dx * dx + dz * dz;
                if (d2 < 9f && v.y < lowest) lowest = v.y;
                if (d2 < best) { best = d2; nearY = v.y; }
            }
            if (!float.IsInfinity(lowest)) { y = lowest; return true; }
            if (best < 36f) { y = nearY; return true; }
            return false;
        }

        // Kit 소품 재질. Kit FBX는 재질을 안 들고 와(가져오기 설정 materialImportMode 0) 그대로 놓으면 질감 없는 기본 Lit 재질로 나옴
        // (11/30에 찾음: 그 전 경계 꾸미기가 전부 단색이었음). 맵처럼 Kit/<이름>/<이름>.mat을 붙이고, 구간 색이 필요할 때만 그 복사본(모드)을 씀:
        //  - White: 구름 쪽 기지 = 바탕 그림 빼고 흰 금속 + 브랜드 파랑 빛 / Frost: 얼음 쪽 나무에 옅은 하늘색
        //  복사본은 MapBoundary/Materials/Kit_<이름>_<모드>.mat
        static readonly string[] CloudKit = { "SKY02_platform", "B5_antenna_tower", "B7_solar_panel", "SKY06_crane_arm", "V3_rocket", "SKY05_airship" };
        static void Recolor(GameObject go, Spec sp, string asset)
        {
            string mode = null;
            if ((sp.name == "0600" || sp.name == "0000") && System.Array.IndexOf(CloudKit, asset) >= 0) mode = "White";
            else if (sp.name == "1800" && asset == "FOR01_giant_tree") mode = "Frost";   // 얼음 쪽으로 갈수록 서리 앉은 나무
            else if ((sp.name == "2400" || sp.name == "0000") && asset.StartsWith("L1_")) mode = "MoonGrey";   // 달 바위 그림이 거의 검어 눈·달 땅 위에서 검은 덩이로 보였음
            KitMaterial(go, asset, mode);
        }

        public static void KitMaterial(GameObject go, string asset, string mode)
        {
            var baseMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Scrun/SpaceLoop/Kit/" + asset + "/" + asset + ".mat");
            if (!baseMat) { Debug.LogWarning("[경계] Kit 재질 없음 " + asset); return; }
            var mat = mode == null ? baseMat : Variant(baseMat, mode, asset);
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
            }
        }

        public static Material Variant(Material src, string mode, string key)
        {
            string path = MatDir + "Materials/Kit_" + key + "_" + mode + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m) return m;
            m = new Material(src);
            if (mode == "White")
            {
                // 회색 바탕 그림 × 흰색은 회색 그대로라 바탕 그림을 빼고 흰 금속, 발광 그림(창·등)은 브랜드 파랑
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", null);
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", null);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0.90f, 0.91f, 0.94f));
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.35f);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.55f);
                if (m.HasProperty("_EmissionColor") && m.GetTexture("_EmissionMap") != null) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(0.184f, 0.435f, 0.894f) * 2.2f); }
            }
            else if (mode == "Lush")
            {
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0.76f, 1.10f, 0.76f));   // 잎·이끼 초록을 살림(1.25는 형광 연두로 보였음)
            }
            else if (mode == "MoonGrey")
            {
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(1.7f, 1.7f, 1.75f));   // 밝은 회색 달 바위
            }
            else if (mode == "Glow")
            {
                // 밤 숲에서 실루엣만 보였음: 발광을 켜고 세게(발광 그림이 있으면 그 무늬만, 없으면 전체가 옅게)
                if (m.HasProperty("_EmissionColor"))
                {
                    var e = m.GetColor("_EmissionColor"); bool map = m.HasProperty("_EmissionMap") && m.GetTexture("_EmissionMap") != null;
                    if (e.maxColorComponent < 0.05f || !m.IsKeywordEnabled("_EMISSION")) e = map ? Color.white : new Color(0.25f, 0.75f, 0.85f);
                    m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                    m.SetColor("_EmissionColor", e * (map ? 3f : 0.9f));
                }
            }
            else if (mode == "GlowFull")
            {
                // 몸 전체가 은은하게 빛남(밤 숲 해파리가 어두운 실루엣으로만 보였음): 발광 그림 빼고 청록 발광
                if (m.HasProperty("_EmissionColor"))
                {
                    m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                    if (m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", null);
                    m.SetColor("_EmissionColor", new Color(0.35f, 0.85f, 1.0f) * 1.6f);
                }
            }
            else if (mode == "Frost")
            {
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0.82f, 0.92f, 1.0f));   // 잎·줄기 그림 × 옅은 하늘색 = 서리
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", m.GetColor("_EmissionColor") * 0.5f);
            }
            else
            {
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(1.0f, 0.55f, 0.40f));   // 회색 바위 그림 × 붉은빛 = 화성 바위
            }
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        public static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b;
        }

        static Material Mat(string path, string kind)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m && kind == "skin")   // v2: 짙은 남색 → 밝은 회색(배관 속처럼 답답했음)
            {
                m.SetColor("_BaseColor", new Color(0.30f, 0.31f, 0.36f, 0.80f)); m.SetFloat("_Smoothness", 0.5f);
                m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(0.05f, 0.055f, 0.07f)); EditorUtility.SetDirty(m);
            }
            if (m) return m;
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            switch (kind)
            {
                case "band":
                    m = new Material(lit); m.EnableKeyword("_EMISSION"); m.SetFloat("_Smoothness", 0.2f); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; break;
                case "skin":
                    m = new Material(lit); Transparent(m); m.SetColor("_BaseColor", new Color(0.05f, 0.05f, 0.07f, 0.92f)); m.SetFloat("_Smoothness", 0.55f); m.SetFloat("_Cull", 0f); break;
                case "glow":
                    m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); Transparent(m); m.SetFloat("_Cull", 0f); break;
                default:
                    m = new Material(lit); m.SetFloat("_Metallic", 0.55f); m.SetFloat("_Smoothness", 0.45f); break;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static void Transparent(Material m)
        {
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f); m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent");
        }
    }
}
