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
            log += IceWallApply() + " / " + MoonGroundApply() + " / " + PlanetsApply() + " / ";
            var scene = EditorSceneManager.GetActiveScene(); EditorSceneManager.MarkSceneDirty(scene);
            return (EditorSceneManager.SaveScene(scene) ? "저장함 " : "저장 실패 ") + scene.path + " : " + log;
        }

        public static string RemoveAll()
        {
            int n = 0;
            var cr = Object.FindAnyObjectByType<SpaceLoopCraters>(FindObjectsInactive.Include); if (cr) { cr.Restore(); Object.DestroyImmediate(cr.gameObject); }
            IceWallPreview(false); MoonGroundPreview(false); PlanetsPreview(false);
            for (int z = 1; z <= 4; z++) { var zr = ZoneRoot(z); var d = zr ? zr.Find("Dress_Z" + z) : null; if (d) { Object.DestroyImmediate(d.gameObject); n++; } }
            return "꾸미기 " + n + "구간 뺌(저장 전)";
        }

        // carve: 크레이터를 지금 파서 보여 줌(찍기용). 저장할 때는 false(장면엔 원래 땅 메쉬, 실행 때 파냄)
        public static string PreviewAll(bool carve = true)
        {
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
            var old = Object.FindAnyObjectByType<SpaceLoopCraters>(FindObjectsInactive.Include); if (old) { old.Restore(); Object.DestroyImmediate(old.gameObject); }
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
            return "달 크레이터 " + list.Count + "개(땅 조각 " + mfs.Count + "), 둔덕 돌 " + nRock + "(피한 물체 " + obstacles.Count + ")" + (carve ? " 파서 보임, 파인 꼭짓점 " + comp.Touched : " 실행 때 파냄") + " [" + where + "]";
        }

        public static string Preview(int z)
        {
            var track = Object.FindAnyObjectByType<SplineTrack>(); var zr = ZoneRoot(z);
            if (!track || !zr) return "Z" + z + " 구간 뿌리 없음";
            var old = zr.Find("Dress_Z" + z); if (old) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject("Dress_Z" + z).transform; root.SetParent(zr, false);
            float lap = track.LapLength; GameObject last = null; int n = 0, skipped = 0, renderers = 0;
            var puffs = new List<SpaceLoopBandFx.Puff>();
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
                BoundaryTunnelTools.KitMaterial(go, it.a, it.mode);   // Kit FBX는 재질이 없어 Kit/<이름>/<이름>.mat을 붙임
                renderers += go.GetComponentsInChildren<Renderer>().Length;
                if (!it.onTop) last = go;
                n++;
            }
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
            return "Z" + z + " " + Labels[z] + ": 물건 " + n + "(빠짐 " + skipped + "), 렌더러 " + renderers + (puffs.Count > 0 ? ", 눈 더미 " + puffs.Count : "");
        }
    }
}
