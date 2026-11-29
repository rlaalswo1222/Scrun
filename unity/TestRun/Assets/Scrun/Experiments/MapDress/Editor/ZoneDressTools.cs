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
            string log = PreviewAll();
            var scene = EditorSceneManager.GetActiveScene(); EditorSceneManager.MarkSceneDirty(scene);
            return (EditorSceneManager.SaveScene(scene) ? "저장함 " : "저장 실패 ") + scene.path + " : " + log;
        }

        public static string RemoveAll()
        {
            int n = 0;
            for (int z = 1; z <= 4; z++) { var zr = ZoneRoot(z); var d = zr ? zr.Find("Dress_Z" + z) : null; if (d) { Object.DestroyImmediate(d.gameObject); n++; } }
            return "꾸미기 " + n + "구간 뺌(저장 전)";
        }

        public static string PreviewAll()
        {
            string log = "";
            for (int z = 1; z <= 4; z++) log += Preview(z) + " / ";
            return log;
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
