using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Scrun.Experiments.EditorTools
{
    // 구간 배경 꾸미기(11/30 상준 "배경 꾸미기부터", 계획 0088 2단계). 한 바퀴 사진에서 빈 곳(art/review_1130/lap)과 땅 단면(배치 profile)을 보고 정함.
    //  - Kit 에셋만. 구간 뿌리(Zone_Z?_*) 아래 Dress_Z? 로 넣어 스트리머가 구간을 켜고 끌 때 같이 켜지고 꺼짐
    //  - 화성: 62m 아래 협곡 바닥에서 솟은 바위 첨탑, 길 옆 선반의 작은 돌, 건너편 가장자리 기지
    //  - 숲: 호수에 솟은 이끼 바위·바위섬, 호수 위 빛나는 해파리
    //  - 얼음: 매끈한 왼쪽 얼음 벽 앞에 얼음 절벽 조각, 벽 밑 얼음 덩이·눈 더미, 오른쪽 눈밭(크레바스 너머)에 얼음 덩이·동굴·연구 돔
    //  - 달: 바위 흩뿌리기, 빈 2800m 뒤에 작은 기지(거주동·태양판·안테나·짐)
    // 자리는 정해진 씨앗으로 흩뿌려 매번 같음. 저장은 Apply…And Save만(상준 확인 뒤)
    public static class ZoneDressTools
    {
        public struct Item { public string a; public float s, d, h, yaw, sc; public bool ground, onTop; public string mode; }

        static readonly string[] Labels = { "Sky", "Mars", "Forest", "Ice", "Moon" };

        static Transform ZoneRoot(int z)
        {
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
                if (t.parent == null && t.name.StartsWith("Zone_Z" + z + "_")) return t;
            return null;
        }

        static void Add(List<Item> l, string a, float s, float d, float h, float yaw, float sc, bool ground = true, string mode = null, bool onTop = false)
            => l.Add(new Item { a = a, s = s, d = d, h = h, yaw = yaw, sc = sc, ground = ground, mode = mode, onTop = onTop });

        // 띠 안에 흩뿌리기. 같은 목록의 앞 물건과 gap m 안이면 건너뜀(최대 n×6번 시도)
        static void Scatter(List<Item> l, System.Random r, string[] assets, float s0, float s1, float d0, float d1, int n, float sc0, float sc1, float gap, bool ground = true, float h = 0f, string mode = null)
        {
            int placed = 0, tries = 0;
            while (placed < n && tries++ < n * 6)
            {
                float s = Mathf.Lerp(s0, s1, (float)r.NextDouble()), d = Mathf.Lerp(d0, d1, (float)r.NextDouble());
                bool near = false;
                foreach (var it in l) if (!it.onTop && Mathf.Abs(it.s - s) < gap && Mathf.Abs(it.d - d) < gap) { near = true; break; }
                if (near) continue;
                Add(l, assets[r.Next(assets.Length)], s, d, h, (float)r.NextDouble() * 360f, Mathf.Lerp(sc0, sc1, (float)r.NextDouble()), ground, mode);
                placed++;
            }
        }

        public static List<Item> Items(int z)
        {
            var l = new List<Item>(); var r = new System.Random(1130 + z);
            switch (z)
            {
                case 1:   // 화성 600–1200m: 오른쪽 d 10–190은 62m 아래 협곡 바닥, d 200 넘어 건너편 가장자리(+4), 왼쪽 d −10…−15 좁은 선반 뒤 55m 벽
                    Scatter(l, r, new[] { "MARS08_spire" }, 640f, 1160f, 45f, 175f, 10, 2.2f, 3.3f, 40f);
                    Add(l, "MARS01_arch", 905f, 120f, 0f, 0f, 3.2f);
                    Scatter(l, r, new[] { "MARS03_mesa" }, 660f, 1150f, 205f, 240f, 4, 0.3f, 0.45f, 60f);
                    Add(l, "MARS06_station", 800f, 212f, 0f, -90f, 1.4f); Add(l, "B6_dish", 818f, 220f, 0f, 30f, 1.2f); Add(l, "MARS06_station", 1060f, 215f, 0f, -80f, 1.2f);
                    Scatter(l, r, new[] { "MARS04_boulder_c", "MARS04_boulder_c", "MARS04_boulder_a" }, 640f, 1170f, -13f, -10f, 24, 0.5f, 1.6f, 6f);
                    break;
                case 2:   // 숲 1200–1800m: 오른쪽은 호수(물 높이 −1, 바닥 −2…−5), 왼쪽은 나무 많은 언덕
                    Scatter(l, r, new[] { "FOR05_mossy_rock_a", "FOR05_mossy_rock_b" }, 1230f, 1770f, 14f, 50f, 16, 1.6f, 2.8f, 14f, true, 0f, "Glow");
                    // 바위섬: 호수 가운데는 땅 메쉬가 없어(단면 '.') 길 높이 −6m에서 세움(물 높이 −1 위로 5–7m)
                    // 밤이라 멀면 실루엣만 보여(11/30) 가깝게, 이끼 바위 빛줄·버섯·해파리는 발광을 세게(Glow)
                    Add(l, "FOR05_mossy_rock_a", 1380f, 58f, -6f, 30f, 4.5f, false, "Glow"); Add(l, "FOR01_giant_tree", 1380f, 58f, 0f, 0f, 0.35f, true, null, true);
                    Add(l, "FOR05_mossy_rock_a", 1560f, 66f, -6f, 120f, 5.0f, false, "Glow"); Add(l, "F2_mushroom_a", 1560f, 66f, 0f, 0f, 1.0f, true, "Glow", true);
                    Add(l, "FOR05_mossy_rock_a", 1690f, 52f, -6f, 200f, 4.0f, false, "Glow"); Add(l, "FOR06_glass_cabin", 1690f, 52f, 0f, -70f, 0.9f, true, null, true);
                    Scatter(l, r, new[] { "S1_jellyfish" }, 1240f, 1760f, 20f, 60f, 8, 1.4f, 2.2f, 30f, false, 4f, "Glow");
                    break;
                case 3:   // 얼음 1800–2400m: 왼쪽 d −10…−20 벽면, 그 뒤 +36–45 얼음 고원. 오른쪽 d 10–20 크레바스(−48), d 30 넘어 눈밭(0…+8)
                    // 왼쪽 벽 앞 얼음 절벽은 뺌: 벽이 굽은 곳에서 벽면에 박힌 조각처럼 떠 보였음(11/30, 두 번 시도). 매끈한 벽은 재질(셰이더) 일로 남김
                    // 오른쪽 눈밭에 큰 얼음 절벽 무리(지금 2250m 절벽처럼)
                    Add(l, "ICE01_ice_cliff", 1900f, 120f, 0f, 70f, 0.9f); Add(l, "ICE01_ice_cliff", 2150f, 95f, 0f, 110f, 0.75f); Add(l, "ICE01_ice_cliff", 2330f, 140f, 0f, 80f, 0.8f);
                    Scatter(l, r, new[] { "ICE05_ice_chunk_c", "ICE05_ice_chunk_b", "ICE05_ice_chunk_a" }, 1830f, 2370f, -13f, -10.5f, 18, 0.5f, 1.2f, 7f);
                    Scatter(l, r, new[] { "ICE05_ice_chunk_a", "ICE05_ice_chunk_b" }, 1830f, 2370f, 35f, 190f, 18, 0.9f, 2.2f, 25f);
                    Add(l, "ICE03_ice_cave", 2060f, 120f, 0f, -100f, 1.2f); Add(l, "ICE06_research_dome", 1960f, 95f, 0f, -90f, 0.9f); Add(l, "ICE06_research_dome", 2260f, 150f, 0f, -60f, 0.8f);
                    // 11/30 2차(상준 "에셋이 빈 부분"): 2000–2300m 오른쪽 눈밭이 여전히 비어 보여 작은 연구 기지 + 중간 거리 얼음 절벽 무리
                    Add(l, "ICE06_research_dome", 2120f, 62f, 0f, -80f, 0.7f); Add(l, "B5_antenna_tower", 2132f, 70f, 0f, 0f, 0.7f);
                    for (int k = 0; k < 3; k++) Add(l, "B7_solar_panel", 2104f + k * 7f, 52f, 0f, 90f, 1.0f);
                    Add(l, "B10_crate_a", 2112f, 46f, 0f, 30f, 1.2f); Add(l, "B10_crate_c", 2114f, 47.5f, 0f, 80f, 1.2f); Add(l, "V1_rover", 2140f, 54f, 0f, 200f, 1.0f);
                    Add(l, "ICE01_ice_cliff", 2010f, 80f, 0f, 100f, 0.55f); Add(l, "ICE01_ice_cliff", 2030f, 92f, 0f, 60f, 0.45f);
                    Add(l, "ICE01_ice_cliff", 2210f, 75f, 0f, 120f, 0.5f); Add(l, "ICE01_ice_cliff", 2290f, 110f, 0f, 90f, 0.65f);
                    break;
                case 4:   // 달 2400–3000m: 거의 평평(0), 왼쪽 d −100 넘어 오르막
                    Scatter(l, r, new[] { "L1_lunar_rock_a", "L1_lunar_rock_c", "L1_lunar_rock_c" }, 2430f, 2970f, 12f, 150f, 22, 0.8f, 2.6f, 18f, true, 0f, "MoonGrey");   // 그림이 거의 검어 밝게
                    Scatter(l, r, new[] { "L1_lunar_rock_a", "L1_lunar_rock_c", "L1_lunar_rock_c" }, 2430f, 2970f, -150f, -12f, 22, 0.8f, 2.6f, 18f, true, 0f, "MoonGrey");
                    // 빈 2800m 뒤 작은 기지(오른쪽)와 장비(왼쪽)
                    Add(l, "B1_moon_habitat", 2815f, 62f, 0f, -90f, 1.0f); Add(l, "B3_corridor", 2815f, 48f, 0f, 0f, 1.0f);
                    for (int k = 0; k < 4; k++) Add(l, "B7_solar_panel", 2790f + k * 8f, 34f, 0f, 90f, 1.0f);
                    Add(l, "B6_dish", 2840f, 80f, 0f, 200f, 1.2f); Add(l, "B5_antenna_tower", 2860f, 60f, 0f, 0f, 0.8f);
                    Add(l, "B10_crate_a", 2828f, 40f, 0f, 20f, 1.2f); Add(l, "B10_crate_b", 2830f, 41.5f, 0f, 70f, 1.2f); Add(l, "B11_equipment_a", 2834f, 38f, 0f, 0f, 1.2f);
                    Add(l, "V1_rover", 2880f, -26f, 0f, 150f, 1.1f); Add(l, "B11_equipment_c", 2886f, -22f, 0f, 30f, 1.2f); Add(l, "B10_crate_a", 2890f, -24f, 0f, 0f, 1.2f);
                    Add(l, "B6_dish", 2760f, -55f, 0f, 120f, 1.0f);
                    // 11/30 2차(상준 "에셋이 빈 부분"): 2750–2950m 중간 거리가 평평한 회색뿐 → 왼쪽 착륙장(착륙선·로켓·격납고·연결 통로), 오른쪽 태양판 줄, 지평선 큰 바위 언덕
                    Add(l, "V2_lander", 2920f, -70f, 0f, 30f, 1.3f); Add(l, "B2_hangar", 2900f, -105f, 0f, 90f, 0.9f);
                    Add(l, "B3_corridor", 2885f, -78f, 0f, 90f, 1.2f); Add(l, "B1_moon_habitat", 2868f, -84f, 0f, 0f, 1.0f);
                    Add(l, "A1_bollard_light", 2905f, -55f, 0f, 0f, 1.6f); Add(l, "A1_bollard_light", 2935f, -55f, 0f, 0f, 1.6f); Add(l, "A1_bollard_light", 2905f, -85f, 0f, 0f, 1.6f); Add(l, "A1_bollard_light", 2935f, -85f, 0f, 0f, 1.6f);
                    for (int k = 0; k < 6; k++) Add(l, "B7_solar_panel", 2880f + k * 9f, 58f, 0f, 90f, 1.1f);
                    for (int k = 0; k < 6; k++) Add(l, "B7_solar_panel", 2880f + k * 9f, 66f, 0f, 90f, 1.1f);
                    Add(l, "B6_dish", 2950f, 90f, 0f, 160f, 1.3f);
                    Add(l, "L1_lunar_rock_a", 2780f, 130f, -1f, 20f, 4.5f, true, "MoonGrey"); Add(l, "L1_lunar_rock_a", 2810f, 150f, -1f, 140f, 5.5f, true, "MoonGrey");
                    Add(l, "L1_lunar_rock_a", 2950f, -140f, -1f, 80f, 5f, true, "MoonGrey"); Add(l, "L1_lunar_rock_a", 2700f, -120f, -1f, 200f, 4f, true, "MoonGrey");
                    break;
            }
            return l;
        }

        [MenuItem("Scrun/Experiments/Map Dress/Preview All Zones (no save)")]
        public static void PreviewMenu() { Debug.Log("[꾸미기] " + PreviewAll()); }
        [MenuItem("Scrun/Experiments/Map Dress/Remove All Zones (no save)")]
        public static void RemoveMenu() { Debug.Log("[꾸미기] " + RemoveAll()); }
        [MenuItem("Scrun/Experiments/Map Dress/Apply All Zones And Save")]
        public static void ApplyMenu() { Debug.Log("[꾸미기] " + ApplyAndSave()); }

        public static string ApplyAndSave()
        {
            if (EditorApplication.isPlaying) return "재생 중에는 안 됨";
            string log = PreviewAll(false);
            log += IceWallApply() + " / " + MoonGroundApply() + " / " + PlanetsApply() + " / " + BakeCraters() + " / ";
            var scene = EditorSceneManager.GetActiveScene(); EditorSceneManager.MarkSceneDirty(scene);
            return (EditorSceneManager.SaveScene(scene) ? "저장함 " : "저장 실패 ") + scene.path + " : " + log;
        }

        public static string RemoveAll()
        {
            int n = 0;
            var cr = Object.FindAnyObjectByType<SpaceLoopCraters>(FindObjectsInactive.Include); if (cr) { if (!UnbakeCraters(cr)) return "멈춤: 구운 달 땅을 원래대로 못 되돌림(원래 메쉬 없음)"; cr.Restore(); Object.DestroyImmediate(cr.gameObject); }
            IceWallPreview(false); MoonGroundPreview(false); PlanetsPreview(false);
            for (int z = 1; z <= 4; z++) { var zr = ZoneRoot(z); var d = zr ? zr.Find("Dress_Z" + z) : null; if (d) { Object.DestroyImmediate(d.gameObject); n++; } }
            return "꾸미기 " + n + "구간 뺌(저장 전)";
        }

        // carve: 크레이터를 지금 파서 보여 줌(찍기용). 저장할 때는 false로 만든 뒤 BakeCraters가 구워 끼움
        public static string PreviewAll(bool carve = true)
        {
            // 구운 달 땅을 먼저 원래대로(꾸미기·크레이터 자리를 평평한 원래 땅에서 정해야 매번 같음)
            //  미리보기 뒤 그냥 저장하면 굽지 않은 장면이 되는데, 그 장면은 폰 빌드가 멈춰서 알 수 있음(CraterBakeBuildCheck)
            if (!UnbakeCraters(Object.FindAnyObjectByType<SpaceLoopCraters>(FindObjectsInactive.Include))) return "멈춤: 구운 달 땅을 원래대로 못 되돌림(원래 메쉬 없음)";
            string log = "";
            for (int z = 1; z <= 4; z++) log += Preview(z) + " / ";
            log += IceWallPreview(true) + " / " + MoonGroundPreview(true) + " / " + PlanetsPreview(true) + " / ";
            log += BuildCraters(carve);
            return log;
        }

        // ---------- 얼음 벽(11/30 상준 "얼음벽 재질") ----------
        // 왼쪽 큰 얼음 벽은 얼음 구간 땅(SL_Ground_Z3_Ice)의 가파른 비탈이라 정점 색 한 가지 + 옅은 바위 결(0.32)뿐이라 매끈했음.
        // 셰이더(Scrun/Stylized)에 이미 있는 기능만 켬: 높이 방향 지층 띠(_StrataStrength, 가파른 면만) + 바위 결·노멀은 가파른 면에만 진하게(_RockSteep)
        // 평평한 눈밭은 바위 결이 빠지는 대신 옅은 무늬(_DetailMap2 = 같은 바위 그림, xz 투영)
        const string IceMat = "Assets/Scrun/SpaceLoop/Materials/SL_Ground_Z3_Ice.mat";
        const string IceWallCopy = "Assets/Scrun/Experiments/MapDress/Materials/SL_Ground_Z3_Ice_Wall.mat";
        const string IceStrataTex = "Assets/Scrun/Experiments/MapDress/Textures/SL_IceStrata.png";

        static void SetIceWall(Material m)
        {
            var imp = AssetImporter.GetAtPath(IceStrataTex) as TextureImporter;
            if (imp && (imp.sRGBTexture || imp.anisoLevel != 4))
            {
                imp.sRGBTexture = false; imp.wrapMode = TextureWrapMode.Repeat; imp.anisoLevel = 4; imp.mipmapEnabled = true;
                imp.SaveAndReimport();
            }
            m.SetTexture("_DetailMap", AssetDatabase.LoadAssetAtPath<Texture2D>(IceStrataTex));
            m.SetFloat("_StrataStrength", 1.0f); m.SetFloat("_StrataScale", 0.012f);     // 층 그림 한 장 ≈ 83m 높이 → 층 0.5–4m(0.06이면 0.1–0.7m라 멀리서 뭉개졌음)
            // 바위 결은 약하고 크게: 0.55·노멀 1.4로 진하게 하면 촘촘한 노이즈가 층을 덮어 자갈벽처럼 보였음(11/30 icedbg)
            m.SetFloat("_RockSteep", 0.35f); m.SetFloat("_RockStrength", 0.22f); m.SetFloat("_RockScale", 0.045f); m.SetFloat("_RockNormalStrength", 0.55f);
            m.SetTexture("_DetailMap2", m.GetTexture("_RockMap")); m.SetFloat("_DetailScale2", 0.05f); m.SetFloat("_DetailStrength2", 0.15f);
        }

        // 땅은 이름이 같은 조각 여러 개(SL_Ground)라 전부
        static List<Renderer> Grounds(int z)
        {
            var l = new List<Renderer>(); var zr = ZoneRoot(z); if (!zr) return l;
            foreach (Transform ch in zr) if (ch.name.StartsWith("SL_Ground")) { var r = ch.GetComponent<Renderer>(); if (r) l.Add(r); }
            return l;
        }

        // 미리보기: 원래 재질은 그대로 두고 복사본을 만들어 땅 렌더러에만 끼움(배치가 끝날 때 바뀐 재질 파일이 저장되는 걸 피하려고)
        public static string IceWallPreview(bool on)
        {
            var rs = Grounds(3); var orig = AssetDatabase.LoadAssetAtPath<Material>(IceMat);
            if (rs.Count == 0 || !orig) return "얼음 땅 없음";
            if (!on) { foreach (var r in rs) if (r.sharedMaterial && r.sharedMaterial.name.EndsWith("_Wall")) r.sharedMaterial = orig; return "얼음 벽 원래대로"; }
            var copy = AssetDatabase.LoadAssetAtPath<Material>(IceWallCopy);
            if (!copy)
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(IceWallCopy)); AssetDatabase.Refresh();
                copy = new Material(orig); AssetDatabase.CreateAsset(copy, IceWallCopy);
            }
            copy.CopyPropertiesFromMaterial(orig); SetIceWall(copy); EditorUtility.SetDirty(copy);
            foreach (var r in rs) if (r.sharedMaterial == orig) r.sharedMaterial = copy;
            return "얼음 벽 미리보기(복사본 재질, 땅 조각 " + rs.Count + ")";
        }

        // 저장: 원래 얼음 땅 재질 값을 바꾸고 렌더러는 원래 재질로
        public static string IceWallApply()
        {
            var orig = AssetDatabase.LoadAssetAtPath<Material>(IceMat); if (!orig) return "얼음 재질 없음";
            SetIceWall(orig); EditorUtility.SetDirty(orig); AssetDatabase.SaveAssets();
            foreach (var r in Grounds(3)) if (r.sharedMaterial && r.sharedMaterial.name.EndsWith("_Wall")) r.sharedMaterial = orig;
            return "얼음 벽 재질 저장(" + IceMat + ")";
        }

        // ---------- 움직이는 연출(11/30 상준 "움직이는 연출부터") ----------
        // 구간마다 작은 움직임 + 큰 장면 하나. Kit 모델에 SpaceLoopMover를 붙여 구간 뿌리 아래 Movers_Z?에(구간과 같이 켜지고 꺼짐)
        //  구름: 길 위를 가로지르는 비행선(왕복), 러너를 앞질러 날아가는 드론 셋(100m)
        //  화성: 건너편 가장자리 기지에 내려앉는 화물 로켓(700m에서 시작), 협곡 바닥 탐사차(왕복)
        //  숲: 호수 해파리 무리가 물에서 떠오름(1470m), 해파리·발광 바위 숨쉬기
        //  얼음: 눈밭 탐사차(왕복), 연구 기지 위를 도는 드론
        //  달: 길 오른쪽 발사대 로켓 이륙(2510m에서 시작, 260m 앞), 착륙장에 내려앉는 착륙선(2830m), 접시 안테나 회전, 탐사차(왕복)
        public static string BuildMovers()
        {
            var track = Object.FindAnyObjectByType<SplineTrack>(); if (!track) return "코스 없음";
            float lap = track.LapLength; int n = 0;
            for (int z = 0; z <= 4; z++) { var zr = ZoneRoot(z); var old = zr ? zr.Find("Movers_Z" + z) : null; if (old) Object.DestroyImmediate(old.gameObject); }
            Transform Root(int z) { var zr = ZoneRoot(z); var t = new GameObject("Movers_Z" + z).transform; t.SetParent(zr, false); return t; }
            Vector3 P(int z, float s, float d, float h, bool ground = true)
            {
                s = Mathf.Repeat(s, lap); var p = track.GetPoint(s) + track.GetRight(s) * d;
                if (ground && BoundaryTunnelTools.GroundY(z, p, out float gy)) p.y = gy;
                return p + Vector3.up * h;
            }
            GameObject Kit(string a, Transform parent, Vector3 pos, float yaw, float sc, string mode)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Scrun/SpaceLoop/Kit/" + a + "/" + a + ".fbx");
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f)); go.transform.localScale = Vector3.one * sc;
                BoundaryTunnelTools.KitMaterial(go, a, mode);
                var b = BoundaryTunnelTools.Bounds(go); go.transform.position += Vector3.up * (pos.y - b.min.y);   // 밑면을 pos 높이에
                n++; return go;
            }
            SpaceLoopMover M(GameObject go) { var m = go.AddComponent<SpaceLoopMover>(); return m; }
            List<Vector3> Along(int z, float s0, float s1, float d, float h, float step, bool ground)
            { var l = new List<Vector3>(); for (float s = s0; s <= s1 + 0.01f; s += step) l.Add(P(z, s, d, h, ground)); return l; }
            List<Vector3> Circle(Vector3 c, float r, int k) { var l = new List<Vector3>(); for (int i = 0; i <= k; i++) { float a = i / (float)k * Mathf.PI * 2f; l.Add(c + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r)); } return l; }
            float Ht(GameObject go) => BoundaryTunnelTools.Bounds(go).size.y;

            // --- 구름 0–600 ---
            var r0 = Root(0);
            {
                var a = Kit("SKY05_airship", r0, P(0, 260, -260, 30, false), 0f, 1.0f, "White");
                var m = M(a); m.kind = SpaceLoopMover.Kind.Loop; m.speed = 6f; m.pingPong = true; m.bob = 1.5f; m.bobPeriod = 9f;
                m.path = new List<Vector3> { P(0, 250, -280, 34, false), P(0, 270, 0, 38, false), P(0, 300, 280, 34, false) };
                for (int i = 0; i < 3; i++)
                {
                    var dr = Kit("V5_drone", r0, P(0, 102, -4f + 4f * i, 5f, false), 0f, 3f, null);
                    var md = M(dr); md.kind = SpaceLoopMover.Kind.Trigger; md.triggerAt = 100f; md.duration = 11f; md.startDelay = i * 0.5f; md.ease = SpaceLoopMover.Ease.InOut; md.bob = 0.4f; md.bobPeriod = 2.5f; md.phase = i;
                    var path = new List<Vector3>();
                    for (float s = 102f; s <= 300f; s += 12f) { float f = (s - 102f) / 198f; path.Add(P(0, s, (-4f + 4f * i) * (1f - f) + (i - 1) * 25f * f * f, 5f + 22f * f * f, false)); }
                    md.path = path;
                }
            }
            // --- 화성 600–1200 ---
            var r1 = Root(1);
            {
                // 협곡 바닥(길 오른쪽 70m, 62m 아래)에 내려앉는 화물 로켓: 길보다 70m 위에서 10초, 끝으로 갈수록 느리게
                // (건너편 가장자리 212m에 두니 안개·거리 때문에 안 보였음, 11/30)
                // 발사대·탑은 바닥에 서 있고, 몸체만 내려와 탑 옆 자리에 앉음
                var pad = P(1, 830, 70, 0); var prot = Quaternion.Euler(0f, 200f, 0f);
                var padGo = KitPart("V3_rocket", r1, false, pad, prot, 1.5f);
                var pb = BoundaryTunnelTools.Bounds(padGo); padGo.transform.position += Vector3.up * (pad.y - pb.min.y); n++;
                var rest = padGo.transform.position;
                var rk = KitPart("V3_rocket", r1, true, rest + Vector3.up * 132f, prot, 1.5f); n++;
                var m = M(rk); m.kind = SpaceLoopMover.Kind.Trigger; m.triggerAt = 700f; m.duration = 10f; m.ease = SpaceLoopMover.Ease.Out; m.upright = true; m.hideBefore = true;
                m.path = new List<Vector3> { rest + Vector3.up * 132f, rest }; m.flame = Flame(rk, 1.0f);
                // 0단계(로켓이 내려오기 전): 하늘 위에 떠 있지 않게 시작 위치에 둠, 끝나면 패드 위에 서 있음
                var rv = Kit("V1_rover", r1, P(1, 700, 78, 0), 0f, 1.6f, "MarsRed");
                var mr = M(rv); mr.kind = SpaceLoopMover.Kind.Loop; mr.speed = 5f; mr.pingPong = true; mr.path = Along(1, 700, 1000, 78, 0f, 10f, true);
            }
            // --- 숲 1200–1800 ---
            var r2 = Root(2);
            {
                var rnd = new System.Random(1470);
                for (int i = 0; i < 6; i++)
                {
                    float s = 1520f + i * 9f + (float)rnd.NextDouble() * 6f, d = 24f + (float)rnd.NextDouble() * 22f;
                    var j = Kit("S1_jellyfish", r2, P(2, s, d, -9f, false), (float)rnd.NextDouble() * 360f, 1.4f + (float)rnd.NextDouble() * 0.8f, "GlowFull");   // 물(높이 −1) 아래에서 시작, 몸 전체가 빛남
                    var m = M(j); m.kind = SpaceLoopMover.Kind.Trigger; m.triggerAt = 1470f; m.duration = 9f; m.startDelay = i * 0.7f; m.ease = SpaceLoopMover.Ease.Out; m.faceAlong = false;
                    m.path = new List<Vector3> { j.transform.position, j.transform.position + Vector3.up * (15f + (float)rnd.NextDouble() * 6f) };
                    m.bob = 0.8f; m.bobPeriod = 5f + i; m.phase = i * 1.3f; m.pulse = 0.5f; m.pulsePeriod = 3f + i * 0.4f;
                }
                // 꾸미기에 있던 해파리·발광 바위·버섯도 숨쉬기
                var dz = ZoneRoot(2) ? ZoneRoot(2).Find("Dress_Z2") : null;
                if (dz) foreach (Transform c in dz)
                {
                    if (!(c.name.StartsWith("S1_jellyfish") || c.name.StartsWith("FOR05") || c.name.StartsWith("F2_"))) continue;
                    var m = (c.TryGetComponent<SpaceLoopMover>(out var em) ? em : c.gameObject.AddComponent<SpaceLoopMover>());
                    m.kind = SpaceLoopMover.Kind.Loop; m.path = new List<Vector3>(); m.pulse = 0.4f; m.pulsePeriod = 4f; m.phase = c.GetSiblingIndex() * 0.7f;
                    if (c.name.StartsWith("S1_jellyfish")) { m.bob = 1.0f; m.bobPeriod = 7f; }
                }
            }
            // --- 얼음 1800–2400 ---
            var r3 = Root(3);
            {
                var rv = Kit("V1_rover", r3, P(3, 2080, 45, 0), 0f, 1.8f, null);   // 85m는 거의 안 보였음
                var m = M(rv); m.kind = SpaceLoopMover.Kind.Loop; m.speed = 4f; m.pingPong = true; m.path = Along(3, 2080, 2250, 45, 0f, 10f, true);
                // 큰 장면: 2230m 길 오른쪽 얼음 절벽 조각이 러너가 60m 앞에 오면 길 쪽으로 넘어지며 크레바스(길 오른쪽 10–20m, 48m 아래)로 무너져 내림
                {
                    float sc0 = 2230f; var fwd = track.GetForward(sc0); var right = track.GetRight(sc0);
                    // 34m·0.42배는 크레바스 둑 뒤로 떨어져 "사라지는" 것처럼만 보였음 → 26m·0.6배, 난간 바로 옆 크레바스로 넘어지며 떨어짐
                    var basep = P(3, sc0, 27f, 0f);
                    var ch = Kit("ICE01_ice_cliff", r3, basep, Quaternion.LookRotation(fwd, Vector3.up).eulerAngles.y, 0.6f, null);
                    var mc = M(ch); mc.kind = SpaceLoopMover.Kind.Trigger; mc.triggerAt = 2165f; mc.duration = 6.5f; mc.startDelay = 0.8f; mc.ease = SpaceLoopMover.Ease.In; mc.faceAlong = false; mc.hideAfter = true;
                    var p0 = ch.transform.position;
                    mc.path = new List<Vector3> { p0, p0 - right * 4f + Vector3.up * 0.3f, p0 - right * 9f + Vector3.down * 8f, p0 - right * 12f + Vector3.down * 60f };
                    mc.tumbleAxis = Vector3.forward; mc.tumbleDeg = 80f;
                }
                var c = P(3, 2125, 64, 14f);
                for (int i = 0; i < 2; i++)
                {
                    var dr = Kit("V5_drone", r3, c, 0f, 3f, null);
                    var md = M(dr); md.kind = SpaceLoopMover.Kind.Loop; md.speed = 5f; md.pingPong = false; md.path = Circle(c + Vector3.up * i * 3f, 12f + i * 5f, 24); md.bob = 0.5f; md.bobPeriod = 3f;
                }
            }
            // --- 달 2400–3000 ---
            var r4 = Root(4);
            {
                // 발사대 로켓: 2770m 길 오른쪽 50m. 러너가 2600m(170m 앞)에 오면 16초 동안 300m 위로(점점 빠르게, 조금 기울며)
                // 발사대·탑은 그대로 서 있고 몸체만 이륙(로켓 모델이 한 메쉬라 처음엔 탑째 날아갔음)
                var pad = P(4, 2770, 50, 0); var prot = Quaternion.Euler(0f, 160f, 0f);
                var padGo = KitPart("V3_rocket", r4, false, pad, prot, 1.6f);
                var pb = BoundaryTunnelTools.Bounds(padGo); padGo.transform.position += Vector3.up * (pad.y - pb.min.y); n++;
                var rk = KitPart("V3_rocket", r4, true, padGo.transform.position, prot, 1.6f); n++;
                var m = M(rk); m.kind = SpaceLoopMover.Kind.Trigger; m.triggerAt = 2510f; m.duration = 14f; m.startDelay = 1f;   // 2600m(170m 앞)에서 시작하니 빨라질 때 화면 위로 잘려서, 260m 앞에서 이륙
                m.ease = SpaceLoopMover.Ease.In; m.upright = true; m.tilt = 10f; m.hideAfter = true;   // 리뷰: 이 줄이 위 주석 안에 붙어 실행되지 않았음
                m.path = new List<Vector3> { rk.transform.position, rk.transform.position + Vector3.up * 120f + track.GetForward(2770) * 10f, rk.transform.position + Vector3.up * 320f + track.GetForward(2770) * 60f };
                m.flame = Flame(rk, 1.2f);
                // 착륙선: 2925m 길 왼쪽 32m(착륙장과 길 사이) 위 45m에서 10초(62m에 두니 카메라 시야 끝이라 안 보였음)
                var lpad = P(4, 2925, -32, 0);   // 러너보다 85m 앞에서 시작해 화면 가운데 쪽에 오래 보이게
                var ld = Kit("V2_lander", r4, lpad + Vector3.up * 45f, 30f, 1.3f, null);
                var ml = M(ld); ml.kind = SpaceLoopMover.Kind.Trigger; ml.triggerAt = 2840f; ml.duration = 10f; ml.ease = SpaceLoopMover.Ease.Out; ml.upright = false; ml.faceAlong = false; ml.hideBefore = true;
                ml.path = new List<Vector3> { lpad + Vector3.up * 45f, lpad }; ml.flame = Flame(ld, 0.7f);
                var rv = Kit("V1_rover", r4, P(4, 2600, 32, 0), 0f, 1.1f, null);
                var mr = M(rv); mr.kind = SpaceLoopMover.Kind.Loop; mr.speed = 3f; mr.pingPong = true; mr.path = Along(4, 2600, 2700, 32, 0f, 8f, true);
                var dz = ZoneRoot(4) ? ZoneRoot(4).Find("Dress_Z4") : null;
                if (dz) foreach (Transform c in dz)
                    if (c.name.StartsWith("B6_dish")) { var md = (c.TryGetComponent<SpaceLoopMover>(out var em) ? em : c.gameObject.AddComponent<SpaceLoopMover>()); md.kind = SpaceLoopMover.Kind.Loop; md.path = new List<Vector3>(); md.spin = 6f; }
            }
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            return "움직임 " + n + "개";
        }

        // Kit 로켓(V3_rocket)은 몸체 + 발사탑 + 받침대가 한 메쉬라(조각 451개) 그대로 움직이면 탑째 날아감(11/30).
        // 이어진 삼각형 무리 중 가장 큰 것(몸체 원통, 키 37m) 둘레 4.5m 안·폭 7m 아래·받침대 위(y 4.5 넘음)인 무리 = 몸체, 나머지 = 발사대·탑
        // FBX 좌표계 그대로 두 메쉬로 나눠 에셋으로 저장(장면이 참조) → 같은 자리에 두면 원래 모습과 같음
        static Mesh PartMesh(string asset, bool body)
        {
            string dir = "Assets/Scrun/Experiments/MapDress/Meshes/", path = dir + asset + (body ? "_body" : "_pad") + ".asset";
            var cached = AssetDatabase.LoadAssetAtPath<Mesh>(path); if (cached) return cached;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Scrun/SpaceLoop/Kit/" + asset + "/" + asset + ".fbx");
            var src = prefab.GetComponentInChildren<MeshFilter>().sharedMesh;
            var v = src.vertices; int n = v.Length;
            var key = new Dictionary<Vector3Int, int>(); var rep = new int[n];
            for (int i = 0; i < n; i++) { var k = Vector3Int.RoundToInt(v[i] * 1000f); if (!key.TryGetValue(k, out int r0)) { key[k] = i; r0 = i; } rep[i] = r0; }
            var par = new int[n]; for (int i = 0; i < n; i++) par[i] = i;
            int F(int x) { while (par[x] != x) { par[x] = par[par[x]]; x = par[x]; } return x; }
            var all = new List<int>(); for (int sm = 0; sm < src.subMeshCount; sm++) all.AddRange(src.GetTriangles(sm));
            for (int i = 0; i < all.Count; i += 3) { int a = F(rep[all[i]]), b = F(rep[all[i + 1]]), c = F(rep[all[i + 2]]); if (a != b) par[a] = b; b = F(b); if (F(c) != b) par[F(c)] = b; }
            var gb = new Dictionary<int, Bounds>(); var gc = new Dictionary<int, int>();
            for (int i = 0; i < n; i++) { int g = F(rep[i]); if (!gb.ContainsKey(g)) { gb[g] = new Bounds(v[i], Vector3.zero); gc[g] = 0; } var bb = gb[g]; bb.Encapsulate(v[i]); gb[g] = bb; gc[g]++; }
            int main = -1; foreach (var kv in gc) if (main < 0 || kv.Value > gc[main]) main = kv.Key;
            var axis = new Vector2(gb[main].center.x, gb[main].center.z);
            var isBody = new HashSet<int>();
            foreach (var kv in gb)
            {
                var b = kv.Value; var c2 = new Vector2(b.center.x, b.center.z);
                if (Vector2.Distance(c2, axis) < 4.5f && b.size.x < 7f && b.size.z < 7f && b.center.y > 4.5f) isBody.Add(kv.Key);
            }
            var map = new Dictionary<int, int>(); var nv = new List<Vector3>(); var nn = new List<Vector3>(); var nt = new List<Vector4>(); var nu = new List<Vector2>(); var ncol = new List<Color>();
            var sn = src.normals; var st = src.tangents; var su = src.uv; var sc = src.colors;
            var m = new Mesh { name = asset + (body ? "_body" : "_pad") };
            var subs = new List<List<int>>();
            for (int sm = 0; sm < src.subMeshCount; sm++)
            {
                var tl = new List<int>(); var tri = src.GetTriangles(sm);
                for (int i = 0; i < tri.Length; i += 3)
                {
                    if (isBody.Contains(F(rep[tri[i]])) != body) continue;
                    for (int k = 0; k < 3; k++)
                    {
                        int o = tri[i + k];
                        if (!map.TryGetValue(o, out int ni)) { ni = nv.Count; map[o] = ni; nv.Add(v[o]); if (sn.Length == n) nn.Add(sn[o]); if (st.Length == n) nt.Add(st[o]); if (su.Length == n) nu.Add(su[o]); if (sc.Length == n) ncol.Add(sc[o]); }
                        tl.Add(ni);
                    }
                }
                subs.Add(tl);
            }
            if (nv.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(nv); if (nn.Count == nv.Count) m.SetNormals(nn); if (nt.Count == nv.Count) m.SetTangents(nt); if (nu.Count == nv.Count) m.SetUVs(0, nu); if (ncol.Count == nv.Count) m.SetColors(ncol);
            m.subMeshCount = subs.Count; for (int i = 0; i < subs.Count; i++) m.SetTriangles(subs[i], i);
            m.RecalculateBounds();
            System.IO.Directory.CreateDirectory(dir); AssetDatabase.Refresh(); AssetDatabase.CreateAsset(m, path);
            return m;
        }

        // Kit을 놓고 LOD0 메쉬만 몸체/발사대 메쉬로 바꿈(LOD1 이하·LODGroup은 뺌)
        static GameObject KitPart(string asset, Transform parent, bool body, Vector3 pos, Quaternion rot, float sc)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Scrun/SpaceLoop/Kit/" + asset + "/" + asset + ".fbx");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = asset + (body ? "_body" : "_pad");
            go.transform.SetPositionAndRotation(pos, rot); go.transform.localScale = Vector3.one * sc;
            var lg = go.GetComponentInChildren<LODGroup>(); if (lg) Object.DestroyImmediate(lg);
            bool first = true;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (first) { mf.sharedMesh = PartMesh(asset, body); first = false; }
                else mf.gameObject.SetActive(false);
            }
            BoundaryTunnelTools.KitMaterial(go, asset, null);
            return go;
        }

        // 로켓·착륙선 불꽃: 아래로 갈수록 투명해지는 빛 원뿔(입자 아님), 맵 SL_Shaft(정점 색·알파 빛). 메쉬는 에셋으로 저장(장면이 참조)
        static Transform Flame(GameObject host, float size)
        {
            const string path = "Assets/Scrun/Experiments/MapDress/Meshes/Flame.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!mesh)
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)); AssetDatabase.Refresh();
                mesh = new Mesh { name = "Flame" };
                var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>(); int seg = 12;
                for (int ring = 0; ring <= 4; ring++)
                {
                    float f = ring / 4f, rad = Mathf.Lerp(0.5f, 0.05f, f * f), y = -f;
                    var col = Color.Lerp(new Color(1f, 0.95f, 0.8f, 0.95f), new Color(1f, 0.45f, 0.12f, 0f), f);
                    for (int i = 0; i < seg; i++) { float a = i / (float)seg * Mathf.PI * 2f; v.Add(new Vector3(Mathf.Cos(a) * rad, y, Mathf.Sin(a) * rad)); c.Add(col); }
                }
                for (int ring = 0; ring < 4; ring++) for (int i = 0; i < seg; i++)
                { int i0 = ring * seg + i, i1 = ring * seg + (i + 1) % seg; t.AddRange(new[] { i0, i1, i0 + seg, i1, i1 + seg, i0 + seg }); }
                mesh.SetVertices(v); mesh.SetColors(c); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh, path);
            }
            var b = BoundaryTunnelTools.Bounds(host);
            var go = new GameObject("Flame"); go.transform.SetParent(host.transform, true);
            go.transform.position = new Vector3(b.center.x, b.min.y + 0.2f, b.center.z); go.transform.rotation = Quaternion.identity;
            float w = Mathf.Min(b.size.x, b.size.z) * 0.3f * size, h = b.size.y * 0.85f * size;   // 0.45·0.55는 넓은 빛 기둥처럼 보였음
            var ls = host.transform.lossyScale; go.transform.localScale = new Vector3(w / ls.x, h / ls.y, w / ls.z);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Scrun/SpaceLoop/Materials/SL_Shaft.mat");
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            go.SetActive(false);
            return go.transform;
        }

        // ---------- 배경 행성 표면 지도(11/30 상준 "배경 행성도 퀄리티") ----------
        // 행성은 정점 색(화소가 적어 얼룩무늬)이나 수식 띠뿐이었음 → 2048x1024 표면 지도(파이썬으로 그림, 지어낸 무늬)를 Scrun/Planet의 _UseTex로 입힘
        public static readonly (string mat, string tex, float detail, float spin)[] PlanetMaps =
        {
            ("SLP_Z0_Sky_Planet", "SLP_GiantCream", 0.12f, 0f),
            ("SLP_Z1_Mars_Planet", "SLP_GiantTeal", 0.12f, 0.3f),
            ("SLP_Z2_Forest_MoonA", "SLP_MoonA", 0.08f, 0f),
            ("SLP_Z2_Forest_MoonB", "SLP_MoonB", 0.08f, 0.2f),
            ("SLP_Z3_Ice_GasGiant", "SLP_GiantIce", 0.12f, 0f),
            ("SLP_Z4_Moon_Planet", "SLP_Home", 0f, 0.15f),
        };
        const string PlanetTexDir = "Assets/Scrun/Experiments/MapDress/Textures/Planets/";
        const string PlanetCopyDir = "Assets/Scrun/Experiments/MapDress/Materials/Planets/";

        static void SetPlanet(Material m, string tex, float detail, float spin)
        {
            string path = PlanetTexDir + tex + ".png";
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp && (imp.wrapModeV != TextureWrapMode.Clamp || imp.maxTextureSize != 2048))
            { imp.wrapModeU = TextureWrapMode.Repeat; imp.wrapModeV = TextureWrapMode.Clamp; imp.maxTextureSize = 2048; imp.anisoLevel = 2; imp.mipmapEnabled = true; imp.SaveAndReimport(); }
            m.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(path));
            m.SetFloat("_UseTex", 1f); m.SetFloat("_Detail", detail); m.SetFloat("_TexSpin", spin);
        }

        public static List<Renderer> Planets()
        {
            var l = new List<Renderer>();
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include))
            {
                var m = r.sharedMaterial; if (!m) continue;
                foreach (var pm in PlanetMaps) if (m.name == pm.mat || m.name == pm.mat + "_Tex") { l.Add(r); break; }
            }
            return l;
        }

        public static string PlanetsPreview(bool on)
        {
            int n = 0;
            foreach (var r in Planets())
            {
                var pm = System.Array.Find(PlanetMaps, x => r.sharedMaterial.name.StartsWith(x.mat));
                var orig = AssetDatabase.LoadAssetAtPath<Material>("Assets/Scrun/SpaceLoop/Materials/" + pm.mat + ".mat"); if (!orig) continue;
                if (!on) { r.sharedMaterial = orig; n++; continue; }
                string cp = PlanetCopyDir + pm.mat + "_Tex.mat";
                var copy = AssetDatabase.LoadAssetAtPath<Material>(cp);
                if (!copy) { System.IO.Directory.CreateDirectory(PlanetCopyDir); AssetDatabase.Refresh(); copy = new Material(orig); AssetDatabase.CreateAsset(copy, cp); }
                copy.CopyPropertiesFromMaterial(orig); SetPlanet(copy, pm.tex, pm.detail, pm.spin); EditorUtility.SetDirty(copy);
                r.sharedMaterial = copy; n++;
            }
            return "행성 " + n + "개 " + (on ? "표면 지도 미리보기(복사본)" : "원래대로");
        }

        public static string PlanetsApply()
        {
            int n = 0;
            foreach (var pm in PlanetMaps)
            {
                var orig = AssetDatabase.LoadAssetAtPath<Material>("Assets/Scrun/SpaceLoop/Materials/" + pm.mat + ".mat"); if (!orig) continue;
                SetPlanet(orig, pm.tex, pm.detail, pm.spin); EditorUtility.SetDirty(orig); n++;
            }
            AssetDatabase.SaveAssets();
            PlanetsPreview(false);
            return "행성 재질 " + n + "개 저장";
        }

        // ---------- 달 땅 반복 무늬 깨기(11/30) ----------
        // 달 땅 바위 결(3면 투영, 3.3m 한 장)이 위에서 보면 바둑판처럼 반복됨 → 같은 바위 그림을 77m 크기로 한 번 더 곱해(_DetailMap2) 큰 명암 변화
        const string MoonMat = "Assets/Scrun/SpaceLoop/Materials/SL_Ground_Z4_Moon.mat";
        const string MoonCopy = "Assets/Scrun/Experiments/MapDress/Materials/SL_Ground_Z4_Moon_Var.mat";
        static void SetMoon(Material m) { m.SetTexture("_DetailMap2", m.GetTexture("_RockMap")); m.SetFloat("_DetailScale2", 0.013f); m.SetFloat("_DetailStrength2", 0.35f); }
        public static string MoonGroundPreview(bool on)
        {
            var rs = Grounds(4); var orig = AssetDatabase.LoadAssetAtPath<Material>(MoonMat);
            if (rs.Count == 0 || !orig) return "달 땅 없음";
            if (!on) { foreach (var r in rs) if (r.sharedMaterial && r.sharedMaterial.name.EndsWith("_Var")) r.sharedMaterial = orig; return "달 땅 원래대로"; }
            var copy = AssetDatabase.LoadAssetAtPath<Material>(MoonCopy);
            if (!copy) { System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(MoonCopy)); AssetDatabase.Refresh(); copy = new Material(orig); AssetDatabase.CreateAsset(copy, MoonCopy); }
            copy.CopyPropertiesFromMaterial(orig); SetMoon(copy); EditorUtility.SetDirty(copy);
            foreach (var r in rs) if (r.sharedMaterial == orig) r.sharedMaterial = copy;
            return "달 땅 미리보기(복사본 재질, 땅 조각 " + rs.Count + ")";
        }
        public static string MoonGroundApply()
        {
            var orig = AssetDatabase.LoadAssetAtPath<Material>(MoonMat); if (!orig) return "달 재질 없음";
            SetMoon(orig); EditorUtility.SetDirty(orig); AssetDatabase.SaveAssets();
            foreach (var r in Grounds(4)) if (r.sharedMaterial && r.sharedMaterial.name.EndsWith("_Var")) r.sharedMaterial = orig;
            return "달 땅 재질 저장(" + MoonMat + ")";
        }

        // ---------- 달 크레이터(11/30 상준 "달 크레이터") ----------
        // 자리: 정해진 씨앗으로 후보를 뽑고 길(|d| − 1.35R ≥ 11), 달 구간의 건물·소품(맵 Kit, Dress_Z4, 경계 꾸미기), 다른 크레이터를 피함.
        // 땅 격자가 길 가까이 촘촘(옆 1–2.5m, 30m 넘어 4–10m)하고 앞뒤 2m라 길에서 18–70m 안에 둠
        public static string BuildCraters(bool carve)
        {
            var zr = ZoneRoot(4); var track = Object.FindAnyObjectByType<SplineTrack>();
            var gT = zr ? zr.Find("SL_Ground") : null;
            var mfs = new List<MeshFilter>();
            if (zr) foreach (Transform ch in zr) if (ch.name.StartsWith("SL_Ground")) { var f = ch.GetComponent<MeshFilter>(); if (f) mfs.Add(f); }
            if (!zr || !track || mfs.Count == 0) return "달 땅 없음";
            var old = Object.FindAnyObjectByType<SpaceLoopCraters>(FindObjectsInactive.Include); if (old) { if (!UnbakeCraters(old)) return "멈춤: 구운 달 땅을 원래대로 못 되돌림(원래 메쉬 없음)"; old.Restore(); Object.DestroyImmediate(old.gameObject); }
            var obstacles = new List<Bounds>();
            void AddObs(Transform root)
            {
                if (!root) return;
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.name.StartsWith("SL_Ground")) continue;
                    var b = r.bounds; if (b.size.x > 150f || b.size.z > 150f) continue;   // 하늘·먼 능선·구간 전체 메쉬
                    obstacles.Add(b);
                }
            }
            AddObs(zr);
            foreach (var n in new[] { "Boundary_2400", "Boundary_0000" }) { var go = GameObject.Find(n); if (go) AddObs(go.transform); }
            var list = new List<SpaceLoopCraters.Crater>(); var rnd = new System.Random(4401); float lap = track.LapLength;
            int tries = 0;
            // 11/30 2차(상준 "달리는 화면에서 더 잘 보이게"): 달리는 카메라는 높이 2.2m라 40m 앞 크레이터는 지평선의 혹으로 눌림 →
            // 길 바로 옆 무리 24개(길에서 10–22m, 반지름 3–5m, 깊이·둔덕 크게, 둔덕 바깥이 길 가운데서 6m 밖 = 연석 밖)로 지나가며 내려다보게
            // + 먼 무리 6개(32–70m, 8–14m)는 지평선의 둔덕 혹
            int near = 0;
            // 달 구간 해(SpaceLoopAtmosphere: 진행 방향 기준 방위각·높이) → 크레이터 자리마다 해 쪽 수평 방향
            var atmo = Object.FindAnyObjectByType<SpaceLoopAtmosphere>(FindObjectsInactive.Include);
            float sunAz = atmo && atmo.zones != null && atmo.zones.Length > 4 ? atmo.zones[4].sunAzimuth : 55f;
            while (list.Count < 30 && tries++ < 2000)
            {
                bool wantNear = near < 24;
                float s = Mathf.Lerp(2440f, 2960f, (float)rnd.NextDouble());
                float side = rnd.NextDouble() < 0.5 ? -1f : 1f;
                float ad = wantNear ? Mathf.Lerp(10f, 22f, (float)rnd.NextDouble()) : Mathf.Lerp(32f, 70f, (float)rnd.NextDouble());
                float R = wantNear ? Mathf.Lerp(3f, 5f, (float)rnd.NextDouble()) : Mathf.Lerp(8f, 14f, (float)rnd.NextDouble());
                if (wantNear ? ad - 1.45f * R < 6f : ad - 1.35f * R < 11f) continue;
                var p = track.GetPoint(s) + track.GetRight(s) * (ad * side);
                if (!BoundaryTunnelTools.GroundY(4, p, out _)) continue;
                var c = new Vector2(p.x, p.z); bool bad = false;
                foreach (var b in obstacles)
                {
                    float dx = Mathf.Max(b.min.x - c.x, 0f, c.x - b.max.x), dz = Mathf.Max(b.min.z - c.y, 0f, c.y - b.max.z);
                    if (dx * dx + dz * dz < (1.45f * R + 1f) * (1.45f * R + 1f)) { bad = true; break; }
                }
                foreach (var o in list) if (Vector2.Distance(o.xz, c) < 1.45f * (o.radius + R)) { bad = true; break; }
                if (bad) continue;
                var sd = Quaternion.AngleAxis(-sunAz, Vector3.up) * track.GetForward(s); var sun = new Vector2(sd.x, sd.z).normalized;
                var cr = wantNear
                    ? new SpaceLoopCraters.Crater { xz = c, radius = R, depth = Mathf.Lerp(0.42f, 0.52f, (float)rnd.NextDouble()), rim = Mathf.Lerp(0.28f, 0.34f, (float)rnd.NextDouble()) }
                    : new SpaceLoopCraters.Crater { xz = c, radius = R, depth = Mathf.Lerp(0.32f, 0.40f, (float)rnd.NextDouble()), rim = Mathf.Lerp(0.20f, 0.26f, (float)rnd.NextDouble()) };
                cr.sun = sun; cr.seed = list.Count + 1;
                if (R > 8f) cr.peak = Mathf.Lerp(0.12f, 0.2f, (float)rnd.NextDouble());
                if (rnd.NextDouble() < 0.35) cr.rays = 9 + rnd.Next(5);
                list.Add(cr);
                if (wantNear) near++;
            }
            var goC = new GameObject("Craters_Z4"); goC.transform.SetParent(zr, false);
            var comp = goC.AddComponent<SpaceLoopCraters>(); comp.grounds = mfs; comp.craters = list;
            // 둔덕 바깥에 튀어나온 돌(크레이터마다 3–5개, 밝은 달 바위). 둔덕 높이만큼 올려 놓음
            var rock = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Scrun/SpaceLoop/Kit/L1_lunar_rock_c/L1_lunar_rock_c.fbx");
            int nRock = 0;
            if (rock)
                foreach (var c in list)
                {
                    int k = c.radius < 6f ? 2 + rnd.Next(2) : 3 + rnd.Next(3);
                    for (int i = 0; i < k; i++)
                    {
                        float a = (float)rnd.NextDouble() * Mathf.PI * 2f, rr = c.radius * Mathf.Lerp(1.25f, 1.7f, (float)rnd.NextDouble());
                        var p = new Vector3(c.xz.x + Mathf.Cos(a) * rr, 0f, c.xz.y + Mathf.Sin(a) * rr);
                        if (!BoundaryTunnelTools.GroundY(4, p, out float gy)) continue;
                        var go = (GameObject)PrefabUtility.InstantiatePrefab(rock, goC.transform);
                        go.transform.SetPositionAndRotation(new Vector3(p.x, gy, p.z), Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f));
                        go.transform.localScale = Vector3.one * Mathf.Lerp(0.4f, 0.9f, (float)rnd.NextDouble()) * Mathf.Clamp(c.radius / 6f, 0.6f, 1.4f);   // 작은 크레이터엔 작은 돌(1.0배 넘으면 검은 통나무처럼 보였음)
                        BoundaryTunnelTools.KitMaterial(go, "L1_lunar_rock_c", "MoonGrey");
                        var b = BoundaryTunnelTools.Bounds(go); go.transform.position += Vector3.up * (gy - b.min.y - 0.15f);
                        nRock++;
                    }
                }
            if (carve) comp.Carve();
            EditorSceneManager.MarkSceneDirty(goC.scene);
            string where = "";
            foreach (var c in list) { float bs = 0, bd = 1e9f; for (float s = 2400; s < 3000; s += 2f) { var q = track.GetPoint(s); float dd = Vector2.Distance(new Vector2(q.x, q.z), c.xz); if (dd < bd) { bd = dd; bs = s; } } where += (int)bs + "m·" + (int)bd + "m·R" + c.radius.ToString("F0") + " "; }
            return "달 크레이터 " + list.Count + "개(땅 조각 " + mfs.Count + "), 둔덕 돌 " + nRock + "(피한 물체 " + obstacles.Count + ")" + (carve ? " 파서 보임, 파인 꼭짓점 " + comp.Touched : " 저장 때 구움") + " [" + where + "]";
        }

        // 12/04(계획 0095): 달 땅 메쉬가 읽기 꺼짐이라 폰에서는 실행 중에 못 팜 → 판 메쉬를 에셋으로 굽고 땅에 끼움(화성 벽 MarsWallTools와 같은 방식).
        //  구운 메쉬도 읽기 끔(실행 중 꼭짓점을 읽는 코드가 없으니 CPU 사본을 안 남김). 원래 메쉬는 GUID·이름 문자열로만 기억.
        //  다시 구울 땐 같은 파일에 덮어씀(GUID가 그대로라 장면 diff가 안 생김)
        const string CraterMeshDir = "Assets/Scrun/Experiments/MapDress/Meshes/";
        const string CraterMeshPrefix = "SL_Ground_Z4_Craters";

        [MenuItem("Scrun/Experiments/Map Dress/Bake Moon Craters And Save")]
        public static void BakeCratersMenu()
        {
            var c = Object.FindAnyObjectByType<SpaceLoopCraters>(FindObjectsInactive.Include);
            bool wasBaked = c && c.baked;
            string log = BakeCraters();
            if (c && !c.baked && wasBaked) { Debug.LogError("[꾸미기] " + log); return; }
            var scene = EditorSceneManager.GetActiveScene(); EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("[꾸미기] " + log + " / " + (EditorSceneManager.SaveScene(scene) ? "저장함 " : "저장 실패 ") + scene.path);
        }

        public static string BakeCraters()
        {
            if (EditorApplication.isPlaying) return "재생 중에는 안 됨";
            var c = Object.FindAnyObjectByType<SpaceLoopCraters>(FindObjectsInactive.Include);
            if (!c) return "달 크레이터 없음";
            if (!UnbakeCraters(c)) return "굽기 멈춤: 원래 달 땅 메쉬가 없음(python unity/tools/spaceloop_fetch.py로 받은 뒤 다시)";
            c.Restore(); c.Carve();
            if (c.Done.Count == 0) return "굽기 안 함: 파인 땅 없음";
            System.IO.Directory.CreateDirectory(CraterMeshDir);
            var keep = new HashSet<string>(); int i = 0;
            foreach (var d in c.Done)
            {
                string path = CraterMeshDir + CraterMeshPrefix + (i == 0 ? "" : "_" + i) + ".asset";
                var original = d.original;
                d.carved.hideFlags = HideFlags.None;
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (mesh)
                {
                    EditorUtility.CopySerialized(d.carved, mesh);
                    d.mf.sharedMesh = mesh; Object.DestroyImmediate(d.carved);
                }
                else { AssetDatabase.CreateAsset(d.carved, path); mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path); d.mf.sharedMesh = mesh; }
                mesh.name = CraterMeshPrefix + (i == 0 ? "" : "_" + i);
                var so = new SerializedObject(mesh);
                so.FindProperty("m_IsReadable").boolValue = false; so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(mesh);
                c.bakedGrounds.Add(new SpaceLoopCraters.BakedGround { mf = d.mf, originalGuid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(original)), originalName = original.name });
                keep.Add(path); i++;
            }
            // 땅 조각 수가 줄었을 때 남은 옛 파일만 지움(이 이름으로 시작하는 것만)
            foreach (var g in AssetDatabase.FindAssets(CraterMeshPrefix, new[] { CraterMeshDir.TrimEnd('/') }))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                if (System.IO.Path.GetFileName(p).StartsWith(CraterMeshPrefix) && !keep.Contains(p)) AssetDatabase.DeleteAsset(p);
            }
            c.ForgetDone(); c.baked = true;
            EditorUtility.SetDirty(c); AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(c.gameObject.scene);
            BoundaryTunnelTools.ClearGroundCache();
            return "달 크레이터 구움: 메쉬 " + i + "개, 파인 꼭짓점 " + c.Touched;
        }

        // 구운 땅을 원래 메쉬로 되돌림(크레이터를 다시 만들거나 뺄 때). 원래 메쉬를 하나라도 못 찾으면 아무것도 안 바꾸고 false
        public static bool UnbakeCraters(SpaceLoopCraters c)
        {
            if (!c || !c.baked) return true;
            var found = new List<(MeshFilter mf, Mesh orig)>();
            foreach (var b in c.bakedGrounds)
            {
                if (!b.mf) continue;
                Mesh orig = null;
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(b.originalGuid)))
                    if (o is Mesh m && m.name == b.originalName) { orig = m; break; }
                if (!orig) { Debug.LogError("[크레이터] 원래 땅 메쉬를 못 찾아 되돌리지 않음: " + b.originalName + " (GUID " + b.originalGuid + ")"); return false; }
                found.Add((b.mf, orig));
            }
            foreach (var f in found) f.mf.sharedMesh = f.orig;
            c.bakedGrounds.Clear(); c.baked = false;
            EditorUtility.SetDirty(c); EditorSceneManager.MarkSceneDirty(c.gameObject.scene);
            BoundaryTunnelTools.ClearGroundCache();
            return true;
        }

        public static string Preview(int z)
        {
            var track = Object.FindAnyObjectByType<SplineTrack>(); var zr = ZoneRoot(z);
            if (!track || !zr) return "Z" + z + " 구간 뿌리 없음";
            var old = zr.Find("Dress_Z" + z); if (old) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject("Dress_Z" + z).transform; root.SetParent(zr, false);
            float lap = track.LapLength; GameObject last = null; int n = 0, skipped = 0, renderers = 0, voids = 0;
            var puffs = new List<SpaceLoopBandFx.Puff>();
            var ses = GroundPlace.Begin();   // 12/01: 땅·얹기를 실제 면 광선으로(예전 GroundY·테두리 상자 꼭대기는 비탈·물가·바위섬에서 떴음)
            try {
            foreach (var it in Items(z))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Scrun/SpaceLoop/Kit/" + it.a + "/" + it.a + ".fbx");
                if (!prefab) { Debug.LogWarning("[꾸미기] 에셋 없음 " + it.a); continue; }
                float s = Mathf.Repeat(it.s, lap);
                var p = track.GetPoint(s) + track.GetRight(s) * it.d;
                float baseY = p.y + it.h;
                if (it.onTop) { if (!last) { skipped++; continue; } baseY = BoundaryTunnelTools.Bounds(last).max.y - 0.1f; }
                else if (it.ground) { if (BoundaryTunnelTools.GroundY(z, p, out float gy)) baseY = gy + it.h; else { skipped++; continue; } }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
                go.name = it.a + "_" + (int)s;
                var rot = Quaternion.LookRotation(track.GetForward(s), Vector3.up) * Quaternion.Euler(0f, it.yaw, 0f);
                go.transform.SetPositionAndRotation(new Vector3(p.x, baseY, p.z), rot); go.transform.localScale = Vector3.one * it.sc;
                var b = BoundaryTunnelTools.Bounds(go);
                if (it.onTop) go.transform.position += new Vector3(last.transform.position.x - go.transform.position.x, 0f, last.transform.position.z - go.transform.position.z);
                if (b.size.y > 0f) go.transform.position += Vector3.up * (baseY - BoundaryTunnelTools.Bounds(go).min.y);
                if (it.onTop) GroundPlace.OnTop(ses, go, last);
                else if (it.ground && !GroundPlace.Snap(ses, go)) { Object.DestroyImmediate(go); voids++; skipped++; continue; }   // 크레바스·골 위
                else if (!it.ground) ses.Add(go);
                BoundaryTunnelTools.KitMaterial(go, it.a, it.mode);   // Kit FBX는 재질이 없어 Kit/<이름>/<이름>.mat을 붙임
                renderers += go.GetComponentsInChildren<Renderer>().Length;
                if (!it.onTop) last = go;
                n++;
            }
            } finally { ses.Dispose(); }
            // 얼음: 벽 밑·눈밭 눈 더미(구름 덩이와 같은 뭉게 모양, 흰 하늘색)
            if (z == 3)
            {
                var r = new System.Random(2030); var snow = new Color(0.90f, 0.95f, 1.0f);
                for (int k = 0; k < 30; k++)
                {
                    bool wall = k < 14;
                    float s = Mathf.Lerp(1830f, 2370f, (float)r.NextDouble());
                    float d = wall ? Mathf.Lerp(-13.5f, -10.5f, (float)r.NextDouble()) : Mathf.Lerp(35f, 180f, (float)r.NextDouble());
                    float rad = wall ? Mathf.Lerp(1.0f, 2.2f, (float)r.NextDouble()) : Mathf.Lerp(3f, 6.5f, (float)r.NextDouble());
                    var p = track.GetPoint(s) + track.GetRight(s) * d;
                    if (!BoundaryTunnelTools.GroundY(3, p, out float gy)) continue;
                    p.y = gy - rad * 0.4f;
                    puffs.Add(new SpaceLoopBandFx.Puff { center = p, radius = rad, color = snow });
                }
            }
            if (puffs.Count > 0)
            {
                var fxGo = new GameObject("Snow"); fxGo.transform.SetParent(root, false);
                var fx = fxGo.AddComponent<SpaceLoopBandFx>();
                fx.puffMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Scrun/SpaceLoop/Materials/SL_Cloud.mat");
                fx.puffs = puffs; fx.Build();
            }
            EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
            return "Z" + z + " " + Labels[z] + ": 물건 " + n + "(빠짐 " + skipped + (voids > 0 ? ", 골·허공 위라 뺌 " + voids : "") + "), 렌더러 " + renderers + (puffs.Count > 0 ? ", 눈 더미 " + puffs.Count : "");
        }
    }
}
