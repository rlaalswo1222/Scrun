using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Scrun.Experiments.EditorTools
{
    // 구간 랜드마크(12/01, 상준이 GPT → 메쉬두로 만든 5개, 요청서 docs/unity/space_loop_landmarks_1130.md, 계획 0088)
    //  - Kit/<이름>/ 에 FBX(LOD0–2)·텍스처(art/map/space_loop/scripts/landmark_proc.py로 정리). 재질 <이름>.mat은 SetupKit이 만듦
    //  - 구간 뿌리(Zone_Z?_*) 아래 Landmarks_Z? 로 넣어 스트리머가 구간을 켜고 끌 때 같이 켜지고 꺼짐
    //  - 방향은 메쉬에서 구함: 윗부분(위 40%) 무게중심 − 밑동(아래 12%) 무게중심 = 튀어나온 쪽(덮인 절벽·얼음 파도·수관·접시)
    //    그 쪽을 face 방향(길 쪽 / 길 쪽+다가오는 러너 쪽)으로 돌리고, 밑동 가운데를 자리(s, d)에 놓음
    public static class LandmarkTools
    {
        public enum Face { Road, RoadBack, Along }

        // asset, 맵 위 거리 s, 옆 d(+오른쪽), 높이 h(Ground면 땅 기준, 아니면 길 기준, 밑면), 더 돌릴 각도, face, 땅에 붙일지, 같은 자리에서 숨길 것(이름 앞부분)
        public struct Item
        {
            public string asset; public float s, d, h, yawAdd, scale; public Face face; public bool ground, off; public string[] hide; public Color tint;
            public float isletTop, rootSink;
            public Color glow;   // a > 0이면 <이름>_Emission.png를 이 색(세기 포함)으로 발광
            public string detailNormal; public float detailTile, detailScale;   // 가까이서 흐린 큰 물건에 세밀 노멀(URP Lit 디테일)
            public (string a, float ds, float d, float h, float yaw, float sc, string mode)[] extras;   // 곁들이 Kit(길 기준 자리: 맵 거리 차 ds, 옆 d, 밑면 높이 h(그 자리 땅이 길 ±3m 안이면 땅 기준), 길 방향 기준 돌림, 재질 변형)   // 0이 아니면 밑에 이끼 바위섬(Islet)을 만들고 윗면을 길 기준 isletTop에, 뿌리를 rootSink만큼 묻음
        }

        public static Item[] Items =
        {
            // 330m 왼쪽(요청서 자리)은 옛 흰 상자 건물(구간 메쉬에 합쳐져 숨길 수 없음) 뒤라 310m에서야 보였음 → 오른쪽 트인 구름 바다로
            // 12/01 "더 다듬기": 아래 철골이 허공에 떠 보였음 → 2.5m 내려 유리창 띠를 길 높이에, 철골은 구름 쪽으로. 길 난간에서 관제동까지 유리 통로(B3_corridor 10m) 두 칸
            // 2차 다듬기: 통로 두 칸 이음매에 끝 고리 둘이 벌어져 끊겨 보였고 길 쪽 끝이 난간에서 떨어져 있었음 → 1.2m 겹치고 난간(6.5m)에서 시작, 관제동을 0.7m 당김.
            new Item { asset = "SKY03_station_wing", s = 350f, d = 31.3f, h = -6.5f, scale = 1.2f, face = Face.Along, ground = false,
                extras = new[] { ("B3_corridor", 0f, 11.5f, -0.2f, 90f, 1f, (string)null), ("B3_corridor", 0f, 20.3f, -0.2f, 90f, 1f, (string)null) } },   // 통로 모델은 긴 쪽이 Z라 90° 돌려 길을 가로지르게
            // (화성 덮인 절벽 MARS09) 화성 벽(SL_StrataWalls)은 620–1180m 내내 길 왼쪽 11–14m, 오른쪽은 협곡이라 기둥이 설 땅이 없음(12/01 배치 lmwall).
            // 880m 왼쪽 벽에 붙이면(기둥은 벽 속, 선반만 길 위 9–13m) 매끈한 밑면이 벽에 한쪽만 붙어 뜬 바위로 보였음
            // 협곡 건너편 땅(오른쪽 195m, 690m, 높이 80m)은 안개 너머라 안 보였음 → 12/01 상준 "화성은 빼줘": 표에서 뺌, Kit은 art/assets_in/landmarks/kit_unused/로
            // 왼쪽은 기존 나무 터널(1340–1490m) 속이라 안 보였음(1450·1500m 왼쪽 둘 다) → 오른쪽, 트인 호수·달 하늘에 실루엣.
            // 수관 긴 쪽(1.87배)을 길로 돌려 길 위를 덮게, 높이 21m
            // 12/01 상준 "호숫가 나무가 떠 있음": 오른쪽 8m부터 호수(물 −1m)인데 GroundY가 물속 바닥(−4.5m)을 땅으로 읽어 물 한가운데 섰음
            // → 근처 바위섬(ZoneDressTools 숲, FOR05 이끼 바위 4–5배를 −6m에서 세움)과 같은 방식으로 밑에 섬을 만들고 뿌리를 그 위에 묻음
            // 처음(윗면 +0.8, 뿌리 1.6m 묻음)엔 뿌리 끝이 물 위에 펼쳐져 여전히 떠 보였음 → 바위 윗면 +1.5, 나무 밑 −2.2(뿌리 끝은 물속, 줄기 둘레로 바위가 드러남)
            // 12/01 "더 다듬기": 밤이라 수관 아랫면이 검게 꺼졌고 주변(빛나는 버섯·바위)과 달리 빛이 없었음 → 잎에만 아주 옅은 청록 발광(_Emission.png = 초록 잎 가림 × 밝기 × 청록)
            new Item { asset = "FOR03_canopy_tree_a", s = 1530f, d = 18f, scale = 1.4f, yawAdd = 90f, face = Face.Road, ground = false, isletTop = 1.5f, rootSink = 3.7f, glow = new Color(0.45f, 0.45f, 0.45f, 1f) },
            // 왼쪽 18–24m가 37m 얼음 벽 비탈. 기둥을 비탈 속에 묻으면 말린 부분만 벽 위에 떠 보였음 → 기둥 앞면이 벽 밑(−10m)에 서고
            // 말린 끝(밑 0.46배 = 11m)이 길 건너(+8m)까지: 높이 24m
            // 12/01 영상 점검: 밑동이 흘러내린 발가락처럼 보이고 벽보다 하얘 눈 조각 같았음 → 1.5m 묻고 벽 쪽 푸른색으로
            // 2차 다듬기: 뒤 얼음 벽은 반짝이는 결이 또렷한데 파도는 매끈한 플라스틱 같았고 가까이서 흐렸음(2K를 40m에) → 바위 노멀을 세밀 노멀로 8번 반복
            new Item { asset = "ICE02_ice_overhang", s = 2080f, d = -19.6f, h = -1.5f, scale = 1.091f, face = Face.Road, ground = false, tint = new Color(0.82f, 0.93f, 1.08f),
                detailNormal = "Assets/Scrun/ThirdParty/PolyHaven/Textures/rock_boulder_dry/rock_boulder_dry_nor_gl_1k.jpg", detailTile = 8f, detailScale = 0.7f,
                // 3차 다듬기: 밑동이 눈밭에 그냥 꽂혀 보였음 → 발치(난간 −6m과 벽 사이 어깨)에 떨어진 얼음 덩어리
                extras = new[] { ("ICE05_ice_chunk_a", -13f, -9.5f, -0.4f, 20f, 0.9f, (string)null), ("ICE05_ice_chunk_b", -6f, -8.6f, -0.3f, 140f, 1.1f, (string)null),
                                 ("ICE05_ice_chunk_c", -2f, -7.6f, -0.2f, 70f, 1.6f, (string)null), ("ICE05_ice_chunk_a", 5f, -9.8f, -0.5f, 250f, 1.2f, (string)null),
                                 ("ICE05_ice_chunk_c", 10f, -8.0f, -0.2f, 300f, 1.9f, (string)null), ("ICE05_ice_chunk_b", 16f, -9.2f, -0.3f, 190f, 0.9f, (string)null) } },
            // 2660m 오른쪽 110m는 2460m 지평선에선 보였지만 곧 로켓 탑 뒤로 사라졌음 → 2780m 오른쪽 100m(달려가는 앞쪽에 오래 보이게), 접시는 길·다가오는 쪽으로
            new Item { asset = "MOON01_radio_telescope", s = 2780f, d = 100f, h = -0.5f, scale = 1f, face = Face.RoadBack, ground = true },   // 2차 다듬기에서 꼭대기 항공 장애등을 시험했다가 뺌(가장 높은 점이 접시 뒤라 안 보였고, 관제동에선 레이돔 위 검붉은 뚜껑처럼 보였음)
        };

        const string Kit = "Assets/Scrun/SpaceLoop/Kit/";

        static Transform ZoneRoot(int z)
        {
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
                if (t.parent == null && t.name.StartsWith("Zone_Z" + z + "_")) return t;
            return null;
        }

        static int ZoneOf(float s, float lap) => Mathf.Clamp((int)(Mathf.Repeat(s, lap) / (lap / 5f)), 0, 4);

        // ---------- Kit 가져오기 설정·재질 ----------
        public static string SetupKit()
        {
            string log = "";
            foreach (var it in Items) log += SetupKit(it.asset) + " / ";
            AssetDatabase.SaveAssets();
            return log;
        }

        static string SetupKit(string n)
        {
            string dir = Kit + n + "/";
            var mi = AssetImporter.GetAtPath(dir + n + ".fbx") as ModelImporter;
            if (!mi) return n + " FBX 없음";
            bool re = false;
            if (mi.materialImportMode != ModelImporterMaterialImportMode.None) { mi.materialImportMode = ModelImporterMaterialImportMode.None; re = true; }
            if (mi.importAnimation) { mi.importAnimation = false; re = true; }
            if (re) mi.SaveAndReimport();
            Tex(dir + n + "_BaseColor.jpg", false, true);
            bool hasN = Tex(dir + n + "_Normal.jpg", true, false);
            bool hasMS = Tex(dir + n + "_MetalSmooth.png", false, false);
            string mp = dir + n + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (!mat) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, mp); }
            var bc = AssetDatabase.LoadAssetAtPath<Texture2D>(dir + n + "_BaseColor.jpg");
            mat.SetTexture("_BaseMap", bc); mat.SetTexture("_MainTex", bc);
            var tint = Color.white; foreach (var it in Items) if (it.asset == n && it.tint.a > 0f) tint = it.tint;   // 구간 벽 색에 맞춤(화성 절벽은 벽보다 붉어 따로 떠 보였음)
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_GlossyReflections", 0f); mat.SetFloat("_EnvironmentReflections", 1f);
            if (hasN) { mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(dir + n + "_Normal.jpg")); mat.SetFloat("_BumpScale", 1f); mat.EnableKeyword("_NORMALMAP"); }
            if (hasMS)
            {
                mat.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(dir + n + "_MetalSmooth.png"));
                mat.SetFloat("_SmoothnessTextureChannel", 0f); mat.SetFloat("_Smoothness", 0.7f); mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            else { mat.SetFloat("_Metallic", 0f); mat.SetFloat("_Smoothness", 0.3f); }
            var glow = Color.clear; foreach (var it in Items) if (it.asset == n && it.glow.a > 0f) glow = it.glow;
            if (glow.a > 0f && Tex(dir + n + "_Emission.png", false, true))
            {
                mat.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(dir + n + "_Emission.png"));
                mat.SetColor("_EmissionColor", new Color(glow.r, glow.g, glow.b, 1f)); mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            else { mat.DisableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", Color.black); }
            Item me = default; foreach (var it in Items) if (it.asset == n) me = it;
            var dn = string.IsNullOrEmpty(me.detailNormal) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(me.detailNormal);
            if (dn)
            {
                mat.SetTexture("_DetailNormalMap", dn); mat.SetFloat("_DetailNormalMapScale", me.detailScale);
                mat.SetTexture("_DetailAlbedoMap", null); mat.SetFloat("_DetailAlbedoMapScale", 1f);
                mat.SetTextureScale("_DetailAlbedoMap", Vector2.one * me.detailTile);   // URP Lit 디테일 UV는 _DetailAlbedoMap_ST를 씀
                mat.EnableKeyword("_DETAIL_MULX2");
            }
            else { mat.SetTexture("_DetailNormalMap", null); mat.DisableKeyword("_DETAIL_MULX2"); }
            EditorUtility.SetDirty(mat);
            return n + " 재질" + (hasN ? "+노멀" : "") + (hasMS ? "+금속매끈" : "");
        }

        static bool Tex(string path, bool normal, bool srgb)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter; if (!ti) return false;
            bool re = false;
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (ti.textureType != type) { ti.textureType = type; re = true; }
            if (!normal && ti.sRGBTexture != srgb) { ti.sRGBTexture = srgb; re = true; }
            if (ti.maxTextureSize != 2048) { ti.maxTextureSize = 2048; re = true; }
            if (re) ti.SaveAndReimport();
            return true;
        }

        // ---------- 메쉬 모양(돌리기 전): 밑동 가운데, 튀어나온 쪽, 크기 ----------
        public struct Shape { public Vector3 baseC, lean, size; public float minY; }

        public static Shape Measure(GameObject prefab)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); go.transform.localScale = Vector3.one;
            var pts = new List<Vector3>();
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                if (!mf.name.EndsWith("_LOD0") || !mf.sharedMesh) continue;
                foreach (var v in mf.sharedMesh.vertices) pts.Add(mf.transform.TransformPoint(v));
            }
            Object.DestroyImmediate(go);
            var sh = new Shape();
            if (pts.Count == 0) return sh;
            Vector3 mn = pts[0], mx = pts[0];
            foreach (var p in pts) { mn = Vector3.Min(mn, p); mx = Vector3.Max(mx, p); }
            float H = mx.y - mn.y;
            Vector3 top = Vector3.zero, bot = Vector3.zero; int nt = 0, nb = 0;
            foreach (var p in pts)
            {
                if (p.y > mn.y + 0.6f * H) { top += p; nt++; }
                if (p.y < mn.y + 0.12f * H) { bot += p; nb++; }
            }
            top /= Mathf.Max(1, nt); bot /= Mathf.Max(1, nb);
            sh.baseC = new Vector3(bot.x, 0f, bot.z); sh.lean = new Vector3(top.x - bot.x, 0f, top.z - bot.z); sh.size = mx - mn; sh.minY = mn.y;
            return sh;
        }

        // ---------- 놓기·빼기·저장 ----------
        public static readonly List<GameObject> Hidden = new List<GameObject>();

        public static string Preview()
        {
            Remove();
            var track = Object.FindAnyObjectByType<SplineTrack>(FindObjectsInactive.Include);
            float lap = track.LapLength; string log = "";
            foreach (var it in Items)
            {
                if (it.off) { log += it.asset + " 꺼 둠 / "; continue; }
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Kit + it.asset + "/" + it.asset + ".fbx");
                if (!prefab) { log += it.asset + " 없음 / "; continue; }
                int z = ZoneOf(it.s, lap); var zr = ZoneRoot(z); if (!zr) { log += "구간 뿌리 없음 Z" + z + " / "; continue; }
                var parent = zr.Find("Landmarks_Z" + z); if (!parent) { parent = new GameObject("Landmarks_Z" + z).transform; parent.SetParent(zr, false); }
                var sh = Measure(prefab);
                Vector3 fwd = track.GetForward(it.s), right = track.GetRight(it.s);
                Vector3 spot = track.GetPoint(it.s) + right * it.d;
                float roadY = track.GetPoint(it.s).y;
                // 돌리기
                float aLean = sh.lean.sqrMagnitude > 1e-4f ? Mathf.Atan2(sh.lean.x, sh.lean.z) * Mathf.Rad2Deg : 0f;
                Vector3 want = it.face == Face.Road ? -Mathf.Sign(it.d) * right : it.face == Face.RoadBack ? (-Mathf.Sign(it.d) * right - fwd * 0.6f).normalized : fwd;
                float aWant = Mathf.Atan2(want.x, want.z) * Mathf.Rad2Deg;
                float yaw = it.face == Face.Along ? aWant - 90f + it.yawAdd : aWant - aLean + it.yawAdd;
                var rot = Quaternion.Euler(0f, yaw, 0f);
                // 높이: 땅(밑동 자리의 구간 땅) 또는 길 기준
                float baseY = roadY + it.h;
                if (it.ground && BoundaryTunnelTools.GroundY(z, spot, out float gy)) baseY = gy + it.h;
                if (it.isletTop != 0f)
                {
                    // 이끼 바위섬: 큰 바위 하나(폭 18m) + 호수 쪽 작은 바위 둘, 윗면만 물 위로(밑은 물속 깊이)
                    var parts = new (string a, Vector3 off, float sc, float top, float yaw)[] {
                        ("FOR05_mossy_rock_a", Vector3.zero, 5.2f, it.isletTop, 40f),
                        ("FOR05_mossy_rock_b", fwd * 9f + right * Mathf.Sign(it.d) * 6f, 6.0f, it.isletTop - 1.2f, 110f),
                        ("FOR05_mossy_rock_b", -fwd * 9f + right * Mathf.Sign(it.d) * 4f, 5.0f, it.isletTop - 1.5f, 250f),
                        ("FOR05_mossy_rock_a", -right * Mathf.Sign(it.d) * 8f + fwd * 2f, 2.6f, it.isletTop - 1.6f, 170f) };   // 길 쪽 물가와 이어지게
                    foreach (var pt in parts)
                    {
                        var rp = AssetDatabase.LoadAssetAtPath<GameObject>(Kit + pt.a + "/" + pt.a + ".fbx"); if (!rp) continue;
                        var rg = (GameObject)PrefabUtility.InstantiatePrefab(rp, parent); rg.name = it.asset + "_Islet_" + pt.a;
                        rg.transform.SetPositionAndRotation(spot + pt.off, Quaternion.Euler(0f, pt.yaw, 0f)); rg.transform.localScale = Vector3.one * pt.sc;
                        var bb = new Bounds(rg.transform.position, Vector3.zero); foreach (var rr in rg.GetComponentsInChildren<Renderer>()) bb.Encapsulate(rr.bounds);
                        rg.transform.position += new Vector3(spot.x + pt.off.x - bb.center.x, roadY + pt.top - bb.max.y, spot.z + pt.off.z - bb.center.z);
                        BoundaryTunnelTools.KitMaterial(rg, pt.a, "Glow");   // 근처 바위섬과 같은 재질(이끼 빛줄)
                    }
                    baseY = roadY + it.isletTop - it.rootSink;
                }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                go.name = it.asset;
                float sc = it.scale > 0f ? it.scale : 1f;
                var pos = new Vector3(spot.x, baseY - sh.minY * sc, spot.z) - rot * (sh.baseC * sc);
                go.transform.SetPositionAndRotation(pos, rot); go.transform.localScale = Vector3.one * sc;
                var mat = AssetDatabase.LoadAssetAtPath<Material>(Kit + it.asset + "/" + it.asset + ".mat");
                foreach (var r in go.GetComponentsInChildren<Renderer>(true)) { r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; }
                // LOD: 크게 보이는 랜드마크라 화면 높이 30%까지 LOD0, 8%까지 LOD1, 1.2% 아래면 안 그림
                var lg = go.GetComponent<LODGroup>();
                if (lg)
                {
                    var lods = lg.GetLODs(); float[] th = { 0.3f, 0.08f, 0.012f };
                    for (int i = 0; i < lods.Length && i < th.Length; i++) lods[i].screenRelativeTransitionHeight = th[i];
                    lg.SetLODs(lods); lg.RecalculateBounds();
                }
                // 곁들이 Kit(관제동 유리 통로 등): 밑면을 길 기준 h에
                if (it.extras != null)
                    foreach (var ex in it.extras)
                    {
                        var ep = AssetDatabase.LoadAssetAtPath<GameObject>(Kit + ex.a + "/" + ex.a + ".fbx"); if (!ep) continue;
                        float es = it.s + ex.ds;
                        var eg = (GameObject)PrefabUtility.InstantiatePrefab(ep, parent); eg.name = it.asset + "_" + ex.a;
                        eg.transform.SetPositionAndRotation(track.GetPoint(es) + track.GetRight(es) * ex.d, Quaternion.LookRotation(track.GetForward(es), Vector3.up) * Quaternion.Euler(0f, ex.yaw, 0f));
                        eg.transform.localScale = Vector3.one * ex.sc;
                        var eb = new Bounds(eg.transform.position, Vector3.zero); bool first = true;
                        foreach (var rr in eg.GetComponentsInChildren<Renderer>()) { if (first) { eb = rr.bounds; first = false; } else eb.Encapsulate(rr.bounds); }
                        float ey = track.GetPoint(es).y;
                        if (BoundaryTunnelTools.GroundY(z, eg.transform.position, out float egy) && Mathf.Abs(egy - ey) < 3f) ey = egy;
                        eg.transform.position += Vector3.up * (ey + ex.h - eb.min.y);
                        BoundaryTunnelTools.KitMaterial(eg, ex.a, ex.mode);
                    }
                // 같은 자리 옛 물건 숨기기
                if (it.hide != null)
                    foreach (var t in zr.GetComponentsInChildren<Transform>(true))
                        foreach (var pre in it.hide)
                            if (t.name.StartsWith(pre) && t.gameObject.activeSelf && Vector3.Distance(t.position, spot) < 45f) { t.gameObject.SetActive(false); Hidden.Add(t.gameObject); }
                log += it.asset + " Z" + z + " 크기 " + (sh.size * (it.scale > 0f ? it.scale : 1f)).ToString("F0") + " 돌림 " + yaw.ToString("F0") + "° 밑 " + (baseY - roadY).ToString("F1") + "m(길 기준) / ";
            }
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            return log;
        }

        public static string Remove()
        {
            int n = 0;
            for (int z = 0; z <= 4; z++) { var zr = ZoneRoot(z); var t = zr ? zr.Find("Landmarks_Z" + z) : null; if (t) { Object.DestroyImmediate(t.gameObject); n++; } }
            foreach (var g in Hidden) if (g) g.SetActive(true);
            Hidden.Clear();
            return "랜드마크 " + n + "구간 뺌(저장 전)";
        }

        public static string ApplyAndSave()
        {
            if (EditorApplication.isPlaying) return "재생 중에는 안 됨";
            string log = SetupKit() + Preview();
            Hidden.Clear();   // 숨긴 옛 물건은 숨긴 채 저장
            var scene = EditorSceneManager.GetActiveScene(); EditorSceneManager.MarkSceneDirty(scene);
            return (EditorSceneManager.SaveScene(scene) ? "저장함 " : "저장 실패 ") + scene.path + " : " + log;
        }

        // ---------- 확인: 길 위 덮인 높이(길 가운데·좌우 4m에서 위로 쏨), 그리기 수 ----------
        public static string Clearance()
        {
            var track = Object.FindAnyObjectByType<SplineTrack>(FindObjectsInactive.Include);
            var added = new List<MeshCollider>(); string log = "";
            for (int z = 0; z <= 4; z++)
            {
                var zr = ZoneRoot(z); var lr = zr ? zr.Find("Landmarks_Z" + z) : null; if (!lr) continue;
                foreach (var mf in lr.GetComponentsInChildren<MeshFilter>(true)) if (mf.name.EndsWith("_LOD0")) { var c = mf.gameObject.AddComponent<MeshCollider>(); c.sharedMesh = mf.sharedMesh; added.Add(c); }
            }
            Physics.SyncTransforms();
            var streamer = Object.FindAnyObjectByType<SpaceLoopStreamer>(FindObjectsInactive.Include);
            foreach (var it in Items)
            {
                if (streamer) { streamer.SetEditorDistance(it.s); Physics.SyncTransforms(); }
                float lo = 999f, hi = 0f; int cover = 0, tot = 0;
                for (float ds = -20f; ds <= 20f; ds += 2f)
                    foreach (var dd in new[] { -4f, 0f, 4f })
                    {
                        tot++;
                        var p = track.GetPoint(it.s + ds) + track.GetRight(it.s + ds) * dd + Vector3.up * 0.3f;
                        if (Physics.Raycast(p, Vector3.up, out var hit, 80f) && hit.collider is MeshCollider mc && added.Contains(mc))
                        { cover++; lo = Mathf.Min(lo, hit.distance + 0.3f); hi = Mathf.Max(hi, hit.distance + 0.3f); }
                    }
                int rends = 0; var t = FindPlaced(it.asset); if (t) rends = t.GetComponentsInChildren<Renderer>(true).Length;
                log += it.asset + ": 길 위 덮음 " + cover + "/" + tot + (cover > 0 ? " 높이 " + lo.ToString("F1") + "–" + hi.ToString("F1") + "m" : "") + ", 렌더러 " + rends + "(LOD 3단계 중 1개만 그림) / ";
            }
            foreach (var c in added) Object.DestroyImmediate(c);
            return log;
        }

        static Transform FindPlaced(string asset)
        {
            for (int z = 0; z <= 4; z++) { var zr = ZoneRoot(z); var lr = zr ? zr.Find("Landmarks_Z" + z) : null; var t = lr ? lr.Find(asset) : null; if (t) return t; }
            return null;
        }

        // ---------- 자리 조사: 땅 단면(옆 −60–60m)과 가까운 물건 ----------
        public static string Survey()
        {
            var track = Object.FindAnyObjectByType<SplineTrack>(FindObjectsInactive.Include);
            float lap = track.LapLength; string log = "";
            foreach (var it in Items)
            {
                int z = ZoneOf(it.s, lap); var zr = ZoneRoot(z);
                float roadY = track.GetPoint(it.s).y;
                log += "\n[" + it.asset + " s" + it.s + " Z" + z + " 길 높이 " + roadY.ToString("F1") + "] 땅(옆 d: 길 기준 높이) ";
                for (float d = -60f; d <= 60f; d += 6f)
                {
                    var p = track.GetPoint(it.s) + track.GetRight(it.s) * d;
                    log += d.ToString("F0") + ":" + (BoundaryTunnelTools.GroundY(z, p, out float gy) ? (gy - roadY).ToString("F0") : "-") + " ";
                }
                if (!zr) continue;
                var spot = track.GetPoint(it.s) + track.GetRight(it.s) * it.d;
                var seen = new HashSet<string>();
                foreach (var r in zr.GetComponentsInChildren<Renderer>(true))
                {
                    if (Vector3.Distance(r.bounds.center, spot) > 40f && !r.bounds.Contains(spot)) continue;
                    string path = r.name; for (var p = r.transform.parent; p && p != zr; p = p.parent) path = p.name + "/" + path;
                    if (seen.Add(path) && seen.Count < 14) log += "\n   " + path + " 크기 " + r.bounds.size.ToString("F0") + " 중심(길 기준 높이) " + (r.bounds.center.y - roadY).ToString("F0");
                }
            }
            return log;
        }
    }
}
