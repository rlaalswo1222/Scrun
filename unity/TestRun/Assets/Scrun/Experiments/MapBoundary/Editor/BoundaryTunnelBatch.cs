using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace Scrun.Experiments.EditorTools
{
    // 경계 터널을 지금 / 터널 + 꾸미기 두 판으로 찍음(11/28 상준 "영상이나 화면으로 비교"). 에디터를 띄우지 않고 배치로:
    // BT_MODE=savehybrid|still|video BT_NAMES=1200,1800 … Unity -batchmode -projectPath … -executeMethod Scrun.Experiments.EditorTools.BoundaryTunnelBatch.Run -quit
    // 재생 대신 장면마다 러너를 옮기고(맵 위 거리), 달리기 동작을 Animator.Update로 진행, 스킨 메쉬를 구워 그림(배치에서는 스킨 메쉬가 안 그려짐).
    // 카메라는 FollowCamera와 같은 계산(부드럽게 따라가기·빨라지면 시야각 넓히기(계획 0107)는 빼고 장면 시야각). savehybrid만 장면을 저장하고, still·video는 찍은 뒤 그 경계를 빼고 저장하지 않음
    public static class BoundaryTunnelBatch
    {
        const float Fps = 24f;

        static string Env(string k, string d) => System.Environment.GetEnvironmentVariable(k) ?? d;

        public static void Run()
        {
            var mode = Env("BT_MODE", "still");
            EditorSceneManager.OpenScene("Assets/Scrun/Scenes/SpaceLoop.unity");
            if (mode == "savehybrid") { Debug.Log("[경계 배치] " + BoundaryTunnelTools.ApplyHybridAndSave(Env("BT_NAMES", "0000,0600,1200,1800,2400").Split(','))); return; }
            if (mode == "planets") { Debug.Log("[경계 배치] " + PlanetShots()); return; }
            if (mode == "icedbg") { Debug.Log("[경계 배치] " + IceDebug()); return; }
            if (mode == "craterdbg") { Debug.Log("[경계 배치] " + CraterDebug()); return; }
            if (mode == "look") { Debug.Log("[경계 배치] " + LookShots()); return; }
            if (mode == "dress") { Debug.Log("[경계 배치] " + DressShots()); return; }
            if (mode == "savecraters")
            {
                // 크레이터만 다시 정해 저장(11/30 3차). 꾸미기·재질은 건드리지 않음
                string l = ZoneDressTools.BuildCraters(false) + " / " + ZoneDressTools.BakeCraters();   // 12/04: 굽지 않으면 폰에서 안 파임(계획 0095)
                var sc = EditorSceneManager.GetActiveScene(); EditorSceneManager.MarkSceneDirty(sc);
                Debug.Log("[경계 배치] " + (EditorSceneManager.SaveScene(sc) ? "저장함 " : "저장 실패 ") + sc.path + " : " + l); return;
            }
            if (mode == "savedress") { Debug.Log("[경계 배치] " + ZoneDressTools.ApplyAndSave()); return; }
            if (mode == "profile") { Debug.Log("[경계 배치] " + Profile()); return; }
            if (mode == "res") { KeepQuality(() => Debug.Log("[경계 배치] " + ResCompare())); return; }
            if (mode == "lap") { KeepQuality(() => Debug.Log("[경계 배치] " + Lap())); return; }
            if (mode == "meshparts") { Debug.Log("[경계 배치] " + MeshParts(Env("BT_ASSET", "V3_rocket"))); return; }
            if (mode == "landspots") { KeepQuality(() => Debug.Log("[경계 배치] " + LandmarkSpots())); return; }
            if (mode == "movsaved") { KeepQuality(() => Debug.Log("[경계 배치] " + MoverSavedCheck())); return; }
            if (mode == "movers") { KeepQuality(() => Debug.Log("[경계 배치] " + MoverClips())); return; }
            if (mode == "savemovers")
            {
                string l = ZoneDressTools.BuildMovers();
                var sc = EditorSceneManager.GetActiveScene(); EditorSceneManager.MarkSceneDirty(sc);
                Debug.Log("[경계 배치] " + (EditorSceneManager.SaveScene(sc) ? "저장함 " : "저장 실패 ") + sc.path + " : " + l); return;
            }
            if (mode == "craters2") { KeepQuality(() => Debug.Log("[경계 배치] " + Craters2())); return; }
            if (mode == "lapsaved") { KeepQuality(() => { var cr = Object.FindAnyObjectByType<SpaceLoopCraters>(FindObjectsInactive.Include); if (cr) cr.Carve(); Debug.Log("[경계 배치] 저장 장면 크레이터 " + (cr ? cr.craters.Count + "개 파인 꼭짓점 " + cr.Touched : "없음")); Debug.Log("[경계 배치] " + Lap()); if (cr) cr.Restore(); }); return; }
            if (mode == "lapfx") { KeepQuality(() => { Debug.Log("[경계 배치] " + ZoneDressTools.PreviewAll(true)); Debug.Log("[경계 배치] " + Lap()); var cr = Object.FindAnyObjectByType<SpaceLoopCraters>(FindObjectsInactive.Include); if (cr) cr.Restore(); ZoneDressTools.IceWallPreview(false); ZoneDressTools.MoonGroundPreview(false); ZoneDressTools.PlanetsPreview(false); }); return; }
            if (mode == "nomesa") { KeepQuality(() => Debug.Log("[경계 배치] " + NoMesaShots())); return; }
            if (mode == "lmsurvey") { Debug.Log("[경계 배치] " + LandmarkTools.SetupKit() + LandmarkTools.Survey()); return; }
            if (mode == "lmshots") { KeepQuality(() => Debug.Log("[경계 배치] " + LandmarkShots())); return; }
            if (mode == "savelandmarks") { Debug.Log("[경계 배치] " + LandmarkTools.ApplyAndSave()); return; }
            if (mode == "lmside") { KeepQuality(() => Debug.Log("[경계 배치] " + LandmarkSide())); return; }
            if (mode == "lmvideo") { KeepQuality(() => Debug.Log("[경계 배치] " + LandmarkVideo())); return; }
            if (mode == "lmground") { KeepQuality(() => Debug.Log("[경계 배치] " + LandmarkGround())); return; }
            if (mode == "wallshots") { KeepQuality(() => Debug.Log("[경계 배치] " + WallShots())); return; }
            if (mode == "savemarswall") { Debug.Log("[경계 배치] " + MarsWallTools.ApplyAndSave()); return; }
            if (mode == "wallvideo") { KeepQuality(() => Debug.Log("[경계 배치] " + WallVideo())); return; }
            if (mode == "lmwall") { Debug.Log("[경계 배치] " + WallDistance(float.Parse(Env("BT_S0", "620")), float.Parse(Env("BT_S1", "1180")))); return; }
            if (mode == "cleansurvey") { foreach (var rg in Env("BT_RANGES", "2840-3000,650-1050").Split(',')) { var a = rg.Split('-'); Debug.Log("[경계 배치] " + MapCleanupTools.Survey(float.Parse(a[0]), float.Parse(a[1]), float.Parse(Env("BT_D", "200")), Env("BT_F", ""))); } return; }
            if (mode == "cleanshots") { KeepQuality(() => Debug.Log("[경계 배치] " + CleanShots())); return; }
            if (mode == "cleanvideo") { KeepQuality(() => Debug.Log("[경계 배치] " + CleanVideo())); return; }
            if (mode == "savecleanup") { if (ColorUtility.TryParseHtmlString(Env("BT_LEDC", "#1AA8FF"), out var lc0)) MapCleanupTools.LedTint = lc0; MapCleanupTools.LedIntensity = float.Parse(Env("BT_LEDI", "1.8")); MapCleanupTools.LedEvery = int.Parse(Env("BT_LEDN", "4")); MapCleanupTools.WhiteIntensity = float.Parse(Env("BT_LEDW", "1")); Debug.Log("[경계 배치] " + MapCleanupTools.ApplyAndSave(Env("BT_WHAT", "clouds,rocks,shafts,led,ledfbx"))); return; }
            if (mode == "iceprofile") { Debug.Log("[경계 배치] " + IceCrevasseTools.Profile(Env("BT_SPOTS", "1950,2100,2250"))); return; }
            if (mode == "iceshots") { KeepQuality(() => Debug.Log("[경계 배치] " + IceShots())); return; }
            if (mode == "savecrevasse") { Debug.Log("[경계 배치] " + IceCrevasseTools.ApplyAndSave()); return; }
            if (mode == "lakeshots") { KeepQuality(() => Debug.Log("[경계 배치] " + LakeShots())); return; }
            if (mode == "savenight") { Debug.Log("[경계 배치] " + WindowLightTools.ApplyAndSave()); return; }
            if (mode == "bldgshots") { KeepQuality(() => Debug.Log("[경계 배치] " + BuildingShots())); return; }
            if (mode == "audit") { KeepQuality(() => Debug.Log("[경계 배치] " + AuditShots())); return; }
            if (mode == "groundfix") { KeepQuality(() => Debug.Log("[경계 배치] " + GroundFixShots())); return; }
            if (mode == "saveground") { Debug.Log("[경계 배치] " + GroundFixTools.ApplyAndSave()); return; }
            if (mode == "rockdbg") { Debug.Log("[경계 배치] " + GroundFixTools.DebugRock(Env("BT_NAME", "FOR05_mossy_rock_a_1690"))); return; }
            if (mode == "groundview") { KeepQuality(() => { QualitySettings.SetQualityLevel(0, true); var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../art/review_1201/groundfix")); var r = Setup(12f); var lk = Object.FindAnyObjectByType<SpaceLoopLakeReflection>(FindObjectsInactive.Include); var spots = Env("BT_SPOTS", "1350,1530,1655,1900,2280,2700").Split(','); for (int pass = 0; pass < 2; pass++) { if (pass == 1) GroundFixTools.Preview(out _); Pose(r, float.Parse(spots[0]), 0f); Render(r.cam, 320, 148, Path.Combine(dir, "_warm.png")); foreach (var x in spots) { float s = float.Parse(x); Pose(r, s, 0.11f); LakeReflect(lk); Render(r.cam, 1278, 589, Path.Combine(dir, (pass == 0 ? "view_now_" : "view_fix_") + ((int)s).ToString("0000") + ".png")); } } GroundFixTools.Remove(); Shader.SetGlobalFloat("_ScrunReflectOn", 0f); Debug.Log("[경계 배치] 달리는 화면 전후 → " + dir); }); return; }
            if (mode == "placecheck")
            {
                // 광선 방식 배치 도구 확인(12/01): 꾸미기(구간 0–4)·경계 꾸미기(5곳)를 메모리에서 다시 놓고 전수 검사. 저장 안 함
                string plog = "";
                for (int z = 0; z <= 4; z++) plog += ZoneDressTools.Preview(z) + " / ";
                foreach (var h in BoundaryTunnelTools.Hybrids) plog += h.name + " " + BoundaryTunnelTools.PreviewH(h.name).Split('→')[^1] + " / ";
                var items = MapAuditTools.Run(out string alog);
                int dressN = 0, bad = 0; var sbp = new System.Text.StringBuilder();
                foreach (var it in items)
                {
                    if (!(it.path.Contains("/Dress_Z") || it.path.Contains("/Dressing/"))) continue;
                    dressN++; var note = MapAuditTools.Classify(it);
                    if (note == "뜸" || note == "반쯤 뜸") { bad++; it.note = note; sbp.Append(MapAuditTools.Line(it) + "\n"); }
                }
                var dirp = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../art/review_1201/audit")); Directory.CreateDirectory(dirp);
                File.WriteAllText(Path.Combine(dirp, "placecheck.txt"), plog + "\n꾸미기 물체 " + dressN + "개 중 뜸·반쯤 뜸 " + bad + "\n" + sbp);
                Debug.Log("[경계 배치] " + plog + " → 꾸미기 물체 " + dressN + "개 중 뜸·반쯤 뜸 " + bad);
                return;
            }
            if (mode == "visaudit") { KeepQuality(() => Debug.Log("[경계 배치] " + VisAudit())); return; }
            if (mode == "spotfix") { KeepQuality(() => Debug.Log("[경계 배치] " + SpotFix(false))); return; }
            if (mode == "savespots") { Debug.Log("[경계 배치] " + SpotFix(true)); return; }
            if (mode == "onespot") { KeepQuality(() => Debug.Log("[경계 배치] " + OneSpot(false))); return; }
            if (mode == "saveonespot") { Debug.Log("[경계 배치] " + OneSpot(true)); return; }
            if (mode == "hidekit")
            {
                // 어울리지 않는 Kit 물체 숨기기(12/01 상준 "숲 오두막, 오히려 없는 게 나을 정도로 뜬금없음"). 지우지 않고 꺼서 되돌릴 수 있게.
                //  BT_NAME(정확한 이름), BT_UNDER(부모 이름, 기본 SL_Kit), BT_SAVE=1이면 저장
                string nm = Env("BT_NAME", "FOR06_glass_cabin"), under = Env("BT_UNDER", "SL_Kit"); int n = 0; string where = "";
                foreach (var x in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
                    if (x.name == nm && x.parent && x.parent.name == under && x.gameObject.activeSelf) { x.gameObject.SetActive(false); n++; MapCleanupTools.Locate(x.position, out float hs, out float hd, out _); where += (int)hs + "m 옆 " + hd.ToString("+0;-0") + "m "; }
                string res = nm + " " + n + "개 숨김(" + where + ")";
                if (Env("BT_SAVE", "0") == "1") { var sc = EditorSceneManager.GetActiveScene(); EditorSceneManager.MarkSceneDirty(sc); res = (EditorSceneManager.SaveScene(sc) ? "저장함 " : "저장 실패 ") + res; }
                Debug.Log("[경계 배치] " + res); return;
            }
            if (mode == "verify") { Debug.Log("[경계 배치] " + VerifySaved()); return; }
            // save600·saveall(옛 안 저장)은 뺌: 합친 안의 섞임 값을 덮어씀(리뷰 #166). 저장은 savehybrid
            if (mode == "size") { Debug.Log("[경계 배치] " + SizeCompare()); return; }
            if (mode == "diag") { Debug.Log("[경계 배치] " + Diag()); return; }
            if (mode == "hybrid") { foreach (var nm in Env("BT_NAMES", "0600,1200,1800,2400,0000").Split(',')) Debug.Log("[경계 배치] " + HybridShots(nm, Env("BT_VIDEO", "0") == "1")); return; }
            if (mode == "sizes") { Debug.Log("[경계 배치] " + BoundaryTunnelTools.Sizes(Env("BT_ASSETS", "MARS03_mesa").Split(','))); return; }
            if (mode == "probe") { Debug.Log("[경계 배치] " + Probe(float.Parse(Env("BT_AT", "565")))); return; }
            if (mode == "plans") { Debug.Log("[경계 배치] " + BoundaryTunnelTools.Sizes(new[] { "MARS03_mesa", "MARS02_cliff", "M2_floating_rock", "MARS04_boulder_a" })); Debug.Log("[경계 배치] " + Plans(Env("BT_VIDEO", "0") == "1")); return; }
            float kmh = float.Parse(Env("BT_KMH", "12"));
            foreach (var name in Env("BT_NAMES", "0000,1200,1800,2400").Split(','))
            {
                var sp = System.Array.Find(BoundaryTunnelTools.Specs, x => x.name == name);
                if (sp == null) continue;
                if (mode == "still") Debug.Log("[경계 배치] " + Shoot(sp, kmh));
                else Debug.Log("[경계 배치] " + Video(sp, float.Parse(Env("BT_BEFORE", "70")), float.Parse(Env("BT_AFTER", "35")), kmh));
            }
        }

        class Rig
        {
            public SplineTrack track; public RunnerController runner; public SpaceLoopStreamer streamer; public SpaceLoopAtmosphere atmo;
            public Camera cam; public float dist = 4.6f, hgt = 2.2f, ahead = 10f, lookH = 1.2f;
            public Animator an; public System.Collections.Generic.List<(SkinnedMeshRenderer smr, Mesh mesh, Transform t)> baked = new System.Collections.Generic.List<(SkinnedMeshRenderer, Mesh, Transform)>();
        }

        static Rig rig;

        static Rig Setup(float kmh)
        {
            if (rig != null) { rig.an.SetFloat(AvatarGaitDriver.SpeedParam, kmh); return rig; }
            var r = new Rig
            {
                track = Object.FindAnyObjectByType<SplineTrack>(), runner = Object.FindAnyObjectByType<RunnerController>(),
                streamer = Object.FindAnyObjectByType<SpaceLoopStreamer>(), atmo = Object.FindAnyObjectByType<SpaceLoopAtmosphere>(), cam = Camera.main,
            };
            var fc = r.cam.GetComponent<FollowCamera>();
            if (fc) { var so = new SerializedObject(fc); r.dist = so.FindProperty("distance").floatValue; r.hgt = so.FindProperty("height").floatValue; r.ahead = so.FindProperty("lookAhead").floatValue; r.lookH = so.FindProperty("lookHeight").floatValue; }
            var d = r.runner.GetComponentInChildren<AvatarGaitDriver>();
            r.an = d ? d.GetComponent<Animator>() : r.runner.GetComponentInChildren<Animator>();
            r.an.cullingMode = AnimatorCullingMode.AlwaysAnimate; r.an.applyRootMotion = false;
            foreach (var smr in r.an.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!smr.enabled || !smr.gameObject.activeInHierarchy) continue;
                var go = new GameObject("Baked_" + smr.name);
                go.AddComponent<MeshFilter>().sharedMesh = new Mesh(); go.AddComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials;
                r.baked.Add((smr, go.GetComponent<MeshFilter>().sharedMesh, go.transform)); smr.enabled = false;
            }
            r.an.Rebind(); r.an.SetFloat(AvatarGaitDriver.SpeedParam, kmh); r.an.Play("Run", 0, 0f); r.an.Update(0f);
            return rig = r;
        }

        static void Pose(Rig r, float s, float dt)
        {
            s = Mathf.Repeat(s, r.track.LapLength);
            r.runner.TeleportTrack(s);
            if (dt > 0f) r.an.Update(dt);
            foreach (var b in r.baked) { b.smr.BakeMesh(b.mesh, true); b.t.SetPositionAndRotation(b.smr.transform.position, b.smr.transform.rotation); }
            r.streamer.SetEditorDistance(s); r.atmo.SetPreviewDistance(s);
            foreach (var tun in Object.FindObjectsByType<SpaceLoopBoundaryTunnel>()) tun.UpdateGlow();
            foreach (var fx in Object.FindObjectsByType<SpaceLoopBandFx>()) fx.UpdateFx(s);
            var p = r.track.GetPoint(Mathf.Repeat(s - r.dist, r.track.LapLength)) + Vector3.up * r.hgt;
            p.y = Mathf.Max(p.y, r.runner.transform.position.y + r.hgt * 0.8f);
            var at = r.track.GetPoint(Mathf.Repeat(s + r.ahead, r.track.LapLength)) + Vector3.up * r.lookH;
            r.cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(at - p, Vector3.up));
        }

        static string OutDir(string name, string sub)
        {
            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../art/review_1127/map_enrich/boundary_" + name, sub));
            Directory.CreateDirectory(dir); return dir;
        }

        // 정지 장면: 경계 기준 −80 … +40m
        static string Shoot(BoundaryTunnelTools.Spec sp, float kmh)
        {
            var dir = OutDir(sp.name, "still"); var r = Setup(kmh);
            float[] rel = { -80f, -55f, -40f, -28f, -18f, -8f, 3f, 18f, 40f };
            string log = "";
            for (int pass = 0; pass < 2; pass++)
            {
                string info = pass == 0 ? BoundaryTunnelTools.Remove(sp.name) : BoundaryTunnelTools.Preview(sp.name);
                Pose(r, sp.at + rel[0], 0f); Render(r.cam, 320, 148, Path.Combine(dir, "_warm.png"));   // 첫 그림은 조명이 덜 준비돼 빨갛게 나옴
                foreach (var d in rel)
                {
                    Pose(r, sp.at + d, 0.11f);
                    Render(r.cam, 960, 443, Path.Combine(dir, (pass == 0 ? "now" : "tunnel") + "_" + (d >= 0 ? "p" : "m") + Mathf.Abs(d).ToString("000") + ".png"));
                }
                log += info + " / ";
                if (pass == 1) log += DrawCalls(sp.name) + " / ";
            }
            BoundaryTunnelTools.Remove(sp.name);
            return sp.name + "m 정지 " + rel.Length * 2 + "장 → " + dir + " : " + log;
        }

        // 늘어나는 그리기: 터널(링·빛·판·출구 빛·번짐) + 꾸미기 렌더러·재질 칸 수(SRP 배처로 같은 셰이더끼리는 싸게 묶임)
        // 600m 섞임 띠 메사 빼기 비교(11/30 상준 "메사 빼기"): 저장 장면 그대로 / 표에서 메사 뺀 것 → art/review_1130/nomesa/{now,nomesa}_s.png. 저장 안 함
        static string NoMesaShots()
        {
            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../art/review_1130/nomesa")); Directory.CreateDirectory(dir);
            var r = Setup(12f);
            float[] spots = { 380f, 430f, 480f, 530f, 575f };
            string log = "";
            for (int pass = 0; pass < 2; pass++)
            {
                if (pass == 1) log += BoundaryTunnelTools.PreviewH("0600") + " / ";
                int m = 0; var root = GameObject.Find("Boundary_0600");
                if (root) foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("MARS03_mesa") || t.name.StartsWith("MARS04_boulder")) m++;
                log += (pass == 0 ? "저장 장면" : "뺀 것") + ": 0600 메사·바위 " + m + "개, " + DrawCalls("0600") + " / ";
                Pose(r, spots[0], 0f); Render(r.cam, 320, 148, Path.Combine(dir, "_warm.png"));
                foreach (var s in spots) { Pose(r, s, 0.11f); Render(r.cam, 1278, 589, Path.Combine(dir, (pass == 0 ? "now_" : "nomesa_") + ((int)s).ToString("0000") + ".png")); }
            }
            return log + dir;
        }

        // 랜드마크 비교(12/01): 저장 장면 그대로 / 랜드마크 놓은 것, 랜드마크마다 다가가는 4곳 → art/review_1201/landmarks/{now,lm}_<이름>_<s>.png. 저장 안 함
        //  BT_LM=이름 일부(쉼표)로 몇 개만
        static string LandmarkShots()
        {
            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../art/review_1201/landmarks")); Directory.CreateDirectory(dir);
            var r = Setup(12f);
            string only = Env("BT_LM", "");
            var shots = new System.Collections.Generic.List<(string n, float s)>();
            foreach (var it in LandmarkTools.Items)
            {
                if (only.Length > 0 && System.Array.TrueForAll(only.Split(','), o => !it.asset.Contains(o))) continue;
                float[] rel = it.asset.StartsWith("MOON") ? new[] { -320f, -220f, -120f, -40f } : it.asset.StartsWith("FOR") ? new[] { -140f, -90f, -45f, -15f } : it.asset.StartsWith("MARS") ? new[] { -60f, -25f, 10f, 50f } : new[] { -110f, -55f, -25f, -8f };
                foreach (var d in rel) shots.Add((it.asset, it.s + d));
            }
            string log = LandmarkTools.SetupKit() + " / ";
            for (int pass = 0; pass < 2; pass++)
            {
                if (pass == 1) log += LandmarkTools.Preview() + " / " + LandmarkTools.Clearance() + " / ";
                Pose(r, shots[0].s, 0f); Render(r.cam, 320, 148, Path.Combine(dir, "_warm.png"));
                foreach (var sh in shots) { Pose(r, sh.s, 0.11f); Render(r.cam, 1278, 589, Path.Combine(dir, (pass == 0 ? "now_" : "lm_") + sh.n + "_" + ((int)sh.s).ToString("0000") + ".png")); }
            }
            LandmarkTools.Remove();
            return log + dir;
        }

        // 랜드마크 달리는 영상(12/01 상준 "퀄리티 측면에서 어색하지 않은지 영상으로"): 폰 품질, 12 km/h 실제 빠르기, 초당 24장, 움직이는 연출·크레이터 포함
        //  → art/review_1201/lmvideo/<장면>/f_####.png. 장면 저장 안 함
        static string LandmarkVideo()
        {
            QualitySettings.SetQualityLevel(0, true);
            string log = LandmarkTools.SetupKit() + LandmarkTools.Preview() + " / ";
            var cr = Object.FindAnyObjectByType<SpaceLoopCraters>(FindObjectsInactive.Include); if (cr) cr.Carve();
            var r = Setup(12f); float fps = float.Parse(Env("BT_FPS", "24")), v = 12f / 3.6f * r.runner.WorldScale;
            var clips = new (string n, float s0, float s1)[] { ("1_sky_station", 250f, 372f), ("2_forest_tree", 1420f, 1540f), ("3_ice_wave", 2000f, 2092f), ("4_moon_telescope", 2490f, 2690f) };
            var only = Env("BT_CLIPS", "");
            foreach (var c in clips)
            {
                if (only.Length > 0 && !only.Contains(c.n)) continue;
                var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../art/review_1201/lmvideo", c.n)); Directory.CreateDirectory(dir);
                foreach (var f in Directory.GetFiles(dir, "f_*.png")) File.Delete(f);
                var movers = Object.FindObjectsByType<SpaceLoopMover>(FindObjectsInactive.Include);
                foreach (var m in movers) { m.ResetMover(); if (m.kind == SpaceLoopMover.Kind.Loop) m.Tick(45f, c.s0); }
                Pose(r, c.s0, 0f); Render(r.cam, 320, 148, Path.Combine(dir, "_warm.png"));
                int n = Mathf.CeilToInt((c.s1 - c.s0) / v * fps);
                for (int i = 0; i < n; i++)
                {
                    float s = c.s0 + v * i / fps, dt = i == 0 ? 0f : 1f / fps;
                    Pose(r, s, dt);
                    foreach (var m in movers) if (m && m.gameObject.activeInHierarchy) m.Tick(dt, s);
                    Render(r.cam, 960, 443, Path.Combine(dir, "f_" + i.ToString("0000") + ".png"));
                }
                log += c.n + " " + n + "장 / ";
            }
            if (cr) cr.Restore();
            LandmarkTools.Remove();
            return log + "속도 " + v.ToString("F2") + "m/s(세계 배율 " + r.runner.WorldScale + ")";
        }

        // 화성 벽 깎기 비교(12/01 상준 "화성 벽부터"): 저장 장면 그대로 / 골·버팀 바위 깎은 것, 달리는 화면 650–1150m 50m마다 + 벽 정면(길 오른쪽 가장자리에서 벽 쪽) 3곳
        //  → art/review_1201/marswall/{now,wall}_<s>.png, face_{now,wall}_<s>.png. 저장 안 함
        static string WallShots()
        {
            QualitySettings.SetQualityLevel(0, true);
            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../art/review_1201/marswall")); Directory.CreateDirectory(dir);
            var r = Setup(12f); var t = r.track; string log = "";
            var spots = new System.Collections.Generic.List<float>(); for (float s = 650f; s <= 1150f; s += 50f) spots.Add(s);
            float[] faces = { 790f, 930f, 1060f };
            for (int pass = 0; pass < 2; pass++)
            {
                if (pass == 1) log += MarsWallTools.Preview() + " / ";
                string tag = pass == 0 ? "now" : "wall";
                Pose(r, spots[0], 0f); Render(r.cam, 320, 148, Path.Combine(dir, "_warm.png"));
                foreach (var s in spots) { Pose(r, s, 0.11f); Render(r.cam, 960, 443, Path.Combine(dir, tag + "_" + ((int)s).ToString("0000") + ".png")); }
                foreach (var s in faces)
                {
                    Pose(r, s, 0f);
                    var p = t.GetPoint(s) + t.GetRight(s) * 5f + Vector3.up * 2.2f;
                    var look = t.GetPoint(s + 25f) - t.GetRight(s + 25f) * 12f + Vector3.up * 14f;
                    r.cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(look - p, Vector3.up));
                    Render(r.cam, 960, 443, Path.Combine(dir, "face_" + tag + "_" + ((int)s).ToString("0000") + ".png"));
                }
            }
            MarsWallTools.Remove();
            return log + dir;
        }

        // 작은 정리 묶음 비교(12/01 상준 "작은 정리 묶음 해줘"): 저장 장면 그대로 / 정리한 것(BT_WHAT), 폰 품질 → art/review_1201/cleanup/{now,clean}_<s>.png. 저장 안 함
        static string CleanShots()
        {
            QualitySettings.SetQualityLevel(0, true);
            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../art/review_1201/cleanup")); Directory.CreateDirectory(dir);
            var r = Setup(12f); string log = "";
            if (ColorUtility.TryParseHtmlString(Env("BT_LEDC", "#1AA8FF"), out var lc)) MapCleanupTools.LedTint = lc;
            MapCleanupTools.LedIntensity = float.Parse(Env("BT_LEDI", "1.8")); MapCleanupTools.LedEvery = int.Parse(Env("BT_LEDN", "4")); MapCleanupTools.WhiteIntensity = float.Parse(Env("BT_LEDW", "1"));
            string pre = Env("BT_TAG", "clean");
            var spots = new System.Collections.Generic.List<float>();
            foreach (var t in Env("BT_SPOTS", "2850,2880,2910,2940,640,740,900,990,1040,300,1500,2100,2700").Split(',')) spots.Add(float.Parse(t));
            for (int pass = 0; pass < 2; pass++)
            {
                if (pass == 1) log += MapCleanupTools.Preview(Env("BT_WHAT", "clouds,rocks,shafts,led,ledfbx")) + " / ";
                string tag = pass == 0 ? "now" : pre;
                if (pass == 0 && Env("BT_SKIPNOW", "0") == "1") continue;
                Pose(r, spots[0], 0f); Render(r.cam, 320, 148, Path.Combine(dir, "_warm.png"));
                foreach (var s in spots) { Pose(r, s, 0.11f); Render(r.cam, 1278, 589, Path.Combine(dir, tag + "_" + ((int)s).ToString("0000") + ".png")); }
            }
            log += MapCleanupTools.Remove();
            return log + " → " + dir;
        }

        // 작은 정리 묶음 달리는 영상(12/01): 정리한 것(BT_WHAT, LED는 BT_LEDC/I/N/W), 폰 품질, 12 km/h 실제 빠르기, 구간 BT_SEGS → art/review_1201/cleanvideo/f_####.png. 저장 안 함
        static string CleanVideo()
        {
            QualitySettings.SetQualityLevel(0, true);
            if (ColorUtility.TryParseHtmlString(Env("BT_LEDC", "#1AA8FF"), out var lc)) MapCleanupTools.LedTint = lc;
            MapCleanupTools.LedIntensity = float.Parse(Env("BT_LEDI", "1.8")); MapCleanupTools.LedEvery = int.Parse(Env("BT_LEDN", "4")); MapCleanupTools.WhiteIntensity = float.Parse(Env("BT_LEDW", "1"));
            string log = MapCleanupTools.Preview(Env("BT_WHAT", "clouds,rocks,shafts,led,ledfbx")) + " / ";
            if (Env("BT_ICE", "0") == "1") log += IceCrevasseTools.Preview() + " / ";
            bool night = Env("BT_NIGHTLIGHT", "0") == "1"; if (night) log += WindowLightTools.Preview() + " / ";
            var lake = Object.FindAnyObjectByType<SpaceLoopLakeReflection>(FindObjectsInactive.Include);
            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../art/review_1201/cleanvideo")); Directory.CreateDirectory(dir);
            foreach (var f in Directory.GetFiles(dir, "f_*.png")) File.Delete(f);
            var r = Setup(12f); float fps = 24f, v = 12f / 3.6f * r.runner.WorldScale; int i = 0;
            var movers = Object.FindObjectsByType<SpaceLoopMover>(FindObjectsInactive.Include);
            foreach (var seg in Env("BT_SEGS", "2800-2990,940-1070").Split(','))
            {
                var a = seg.Split('-'); float s0 = float.Parse(a[0]), s1 = float.Parse(a[1]);
                foreach (var m in movers) { m.ResetMover(); if (m.kind == SpaceLoopMover.Kind.Loop) m.Tick(45f, s0); }
                Pose(r, s0, 0f); Render(r.cam, 320, 148, Path.Combine(dir, "_warm.png"));
                int n = Mathf.CeilToInt((s1 - s0) / v * fps);
                for (int k = 0; k < n; k++, i++)
                {
                    float s = s0 + v * k / fps, dt = k == 0 ? 0f : 1f / fps;
                    Pose(r, s, dt);
                    foreach (var m in movers) if (m && m.gameObject.activeInHierarchy) m.Tick(dt, s);
                    LakeReflect(lake);   // 실행 중처럼 호수 거울 반사
                    Render(r.cam, 960, 443, Path.Combine(dir, "f_" + i.ToString("0000") + ".png"));
                }
                log += seg + "m " + n + "장 / ";
            }
            MapCleanupTools.Remove(); IceCrevasseTools.Remove(); if (night) WindowLightTools.Remove();
            Shader.SetGlobalFloat("_ScrunReflectOn", 0f);
            return log + dir;
        }

        // 얼음 크레바스 비교(12/01 상준 "얼음 크레바스 해줘"): 저장 장면 그대로 / 겉면 씌운 것, 달리는 화면 + 건너편 벽 보기 → art/review_1201/crevasse/{now,skin}_*.png. 저장 안 함
        static string IceShots()
        {
            QualitySettings.SetQualityLevel(0, true);
            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../art/review_1201/crevasse")); Directory.CreateDirectory(dir);
            var r = Setup(12f); var t = r.track; string log = "";
            IceCrevasseTools.Relief = float.Parse(Env("BT_RELIEF", "1.1")); IceCrevasseTools.GlowMix = float.Parse(Env("BT_GLOW", "0.35"));
            var spots = new System.Collections.Generic.List<float>();
            foreach (var x in Env("BT_SPOTS", "1880,1960,2040,2120,2200,2280,2340").Split(',')) spots.Add(float.Parse(x));
            float[] faces = { 1990f, 2150f, 2290f };
            string pre = Env("BT_TAG", "skin");
            for (int pass = 0; pass < 2; pass++)
            {
                if (pass == 0 && Env("BT_SKIPNOW", "0") == "1") continue;
                if (pass == 1) log += IceCrevasseTools.Preview() + " / ";
                string tag = pass == 0 ? "now" : pre;
                Pose(r, spots[0], 0f); Render(r.cam, 320, 148, Path.Combine(dir, "_warm.png"));
                foreach (var s in spots) { Pose(r, s, 0.11f); Render(r.cam, 1278, 589, Path.Combine(dir, tag + "_" + ((int)s).ToString("0000") + ".png")); }
                foreach (var s in faces)
                {
                    // 길 오른쪽 난간 옆 눈높이에서 비스듬히 앞쪽 건너편 벽을 봄
                    Pose(r, s, 0f);
                    var p = t.GetPoint(s) + t.GetRight(s) * 4.2f + Vector3.up * 1.7f;
                    var look = t.GetPoint(s + 30f) + t.GetRight(s + 30f) * 16f + Vector3.up * -3f;
                    r.cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(look - p, Vector3.up));
                    Render(r.cam, 1278, 589, Path.Combine(dir, "face_" + tag + "_" + ((int)s).ToString("0000") + ".png"));
                }
            }
            log += IceCrevasseTools.Remove();
            return log + " → " + dir;
        }

        // 숲 호수 반사 확인(12/01 상준 "숲 호수 반사"): 배치 촬영은 재생 중이 아니라 SpaceLoopLakeReflection(LateUpdate)이 안 돌아 반사가 빠졌음.
        //  거울 카메라를 손으로 한 번 돌리고 찍음(BT_REFL=0이면 반사 없이) → art/review_1201/lake/<tag>_<s>.png. 저장 안 함
        static System.Reflection.MethodInfo lakeUpdate; static System.Reflection.FieldInfo lakeCam;
        public static void LakeReflect(SpaceLoopLakeReflection lk)
        {
            if (!lk) return;
            var bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            lakeUpdate ??= typeof(SpaceLoopLakeReflection).GetMethod("LateUpdate", bf); lakeCam ??= typeof(SpaceLoopLakeReflection).GetField("reflCam", bf);
            lakeUpdate.Invoke(lk, null);
            var c = lakeCam.GetValue(lk) as Camera; if (c && c.enabled) c.Render();
        }

        static string LakeShots()
        {
            QualitySettings.SetQualityLevel(0, true);
            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../art/review_1201/lake")); Directory.CreateDirectory(dir);
            var r = Setup(12f); string tag = Env("BT_TAG", "refl"); bool refl = Env("BT_REFL", "1") == "1";
            var lk = Object.FindAnyObjectByType<SpaceLoopLakeReflection>(FindObjectsInactive.Include);
            string pre = Env("BT_NIGHT", "0") == "1" ? WindowLightTools.Preview() + " / " : "";
            var spots = new System.Collections.Generic.List<float>();
            foreach (var x in Env("BT_SPOTS", "1260,1340,1420,1500,1580,1660,1740").Split(',')) spots.Add(float.Parse(x));
            Pose(r, spots[0], 0f); if (refl) LakeReflect(lk); Render(r.cam, 320, 148, Path.Combine(dir, "_warm.png"));
            foreach (var s in spots) { Pose(r, s, 0.11f); if (refl) LakeReflect(lk); Render(r.cam, 1278, 589, Path.Combine(dir, tag + "_" + ((int)s).ToString("0000") + ".png")); }
            Shader.SetGlobalFloat("_ScrunReflectOn", 0f);
            if (pre.Length > 0) WindowLightTools.Remove();
            return pre + (lk ? "호수 반사 " + (refl ? "켬" : "끔") : "호수 반사 컴포넌트 없음") + " → " + dir;
        }

        // 건물 보기(12/01 창 불빛): 이름에 BT_NAMES(쉼표) 중 하나가 든 물체마다 길에서(가장 가까운 맵 거리 −BT_BACK m, 눈높이 2.5m) 건물 가운데를 봄
        //  → art/review_1201/windows/<BT_TAG>_<이름>_<s>.png. BT_WIN=1이면 창 불빛 미리보기(WindowLightTools)를 켜고. 저장 안 함
        static string BuildingShots()
        {
            QualitySettings.SetQualityLevel(0, true);
            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../art/review_1201/windows")); Directory.CreateDirectory(dir);
            var r = Setup(12f); var t = r.track; string tag = Env("BT_TAG", "now"); float back = float.Parse(Env("BT_BACK", "30"));
            string log = Env("BT_WIN", "0") == "1" ? WindowLightTools.Preview() + " / " : "";
            var lk = Object.FindAnyObjectByType<SpaceLoopLakeReflection>(FindObjectsInactive.Include);
            var names = Env("BT_NAMES", "FOR06_glass_cabin,B2_hangar,B1_moon_habitat").Split(',');
            var targets = new System.Collections.Generic.List<(string n, Vector3 c, float s)>();
            foreach (var tr in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            {
                if (System.Array.TrueForAll(names, n => tr.name != n && !tr.name.StartsWith(n + "_"))) continue;
                if (tr.name.Contains("_LOD")) continue;
                var rs = tr.GetComponentsInChildren<Renderer>(true); if (rs.Length == 0) continue;
                var b = rs[0].bounds; foreach (var x in rs) b.Encapsulate(x.bounds);
                MapCleanupTools.Locate(b.center, out float s, out float d, out _);
                targets.Add((tr.name, b.center, s));
            }
            if (targets.Count > 0) { Pose(r, targets[0].s - back, 0f); Render(r.cam, 320, 148, Path.Combine(dir, "_warm.png")); }   // 첫 그림은 땅이 덜 준비돼 검게 나옴
            foreach (var g in targets)
            {
                float s0 = g.s - back;
                Pose(r, s0, 0.05f); LakeReflect(lk);
                var p = t.GetPoint(Mathf.Repeat(s0, t.LapLength)) + Vector3.up * 2.5f;
                r.cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(g.c - p, Vector3.up));
                Render(r.cam, 1278, 589, Path.Combine(dir, tag + "_" + g.n + "_" + ((int)g.s).ToString("0000") + ".png"));
                if (Env("BT_PERP", "0") == "1")
                {
                    // 바로 옆(같은 맵 거리)에서 건물을 똑바로 봄
                    Pose(r, g.s, 0f);
                    var pp = t.GetPoint(Mathf.Repeat(g.s, t.LapLength)) + Vector3.up * 2.5f;
                    r.cam.transform.SetPositionAndRotation(pp, Quaternion.LookRotation(g.c - pp, Vector3.up));
                    Render(r.cam, 960, 443, Path.Combine(dir, "perp_" + tag + "_" + g.n + "_" + ((int)g.s).ToString("0000") + ".png"));
                }
                log += g.n + "@" + (int)g.s + " ";
            }
            if (Env("BT_WIN", "0") == "1") WindowLightTools.Remove();
            Shader.SetGlobalFloat("_ScrunReflectOn", 0f);
            return log + "→ " + dir;
        }

        // 어색한 곳 전수 검사(12/01): MapAuditTools 보고서 + 걸린 물체마다 옆에서 밑동 사진 → art/review_1201/audit/. 저장 안 함
        static string AuditShots()
        {
            QualitySettings.SetQualityLevel(0, true);
            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../art/review_1201/audit")); Directory.CreateDirectory(dir);
            foreach (var f in Directory.GetFiles(dir, "a_*.png")) File.Delete(f);
            var r = Setup(12f); var t = r.track;
            var items = MapAuditTools.Run(out string log);
            string rep = MapAuditTools.Report(items, out var flagged);
            var sb = new System.Text.StringBuilder(rep + "\n일부러 뜬 것(참고):\n");
            foreach (var it in items) if (it.intended) sb.Append("  s" + it.s.ToString("0000") + " d" + it.d.ToString("+0;-0") + " 틈 " + it.medGap.ToString("0.0") + " " + it.path + "\n");
            File.WriteAllText(Path.Combine(dir, "report.txt"), sb.ToString());
            int n = 0, max = int.Parse(Env("BT_MAXSHOTS", "60"));
            if (flagged.Count > 0) { Pose(r, flagged[0].s, 0f); Render(r.cam, 320, 148, Path.Combine(dir, "_warm.png")); }
            foreach (var it in flagged)
            {
                if (n >= max) break;
                Pose(r, it.s, 0f);
                var rp = t.GetPoint(Mathf.Repeat(it.s, t.LapLength));
                var dirToRoad = rp - it.bottom; dirToRoad.y = 0; if (dirToRoad.sqrMagnitude < 1f) dirToRoad = -t.GetForward(Mathf.Repeat(it.s, t.LapLength)); dirToRoad.Normalize();
                // 옆에서 밑동 높이로 봐야 틈이 보임
                float dist = Mathf.Clamp(it.height * 1.6f, 7f, 50f);
                var side = Vector3.Cross(Vector3.up, dirToRoad).normalized;
                var cam = it.bottom + (dirToRoad * 0.8f + side * 0.6f).normalized * dist + Vector3.up * Mathf.Clamp(it.height * 0.2f, 0.8f, 6f);
                r.cam.transform.SetPositionAndRotation(cam, Quaternion.LookRotation(it.bottom + Vector3.up * it.height * 0.25f - cam, Vector3.up));
                Render(r.cam, 640, 295, Path.Combine(dir, "a_" + n.ToString("00") + "_" + ((int)it.s).ToString("0000") + "_" + it.go.name + ".png"));
                n++;
            }
            return log + " / " + rep.Split('\n')[0] + " / 사진 " + n + "장 → " + dir;
        }

        // 뜬 물체 바로잡기 비교(12/01): 고친 물체마다 같은 자리에서 전·후 → art/review_1201/groundfix/{b,a}_NN_*.png + fixes.txt. 저장 안 함
        static string GroundFixShots()
        {
            QualitySettings.SetQualityLevel(0, true);
            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../art/review_1201/groundfix")); Directory.CreateDirectory(dir);
            foreach (var f in Directory.GetFiles(dir, "*.png")) File.Delete(f);
            var r = Setup(12f); var t = r.track;
            var fixes = GroundFixTools.Preview(out string log);
            var sb = new System.Text.StringBuilder(log + "\n");
            foreach (var fx in fixes) sb.Append((fx.how ?? "") + "\n   전: " + MapAuditTools.Line(fx.before) + (fx.after != null ? "\n   후: " + MapAuditTools.Line(fx.after) : "") + "\n");
            File.WriteAllText(Path.Combine(dir, "fixes.txt"), sb.ToString());
            var cams = new System.Collections.Generic.List<(Vector3 cam, Vector3 look, float s)>();
            foreach (var fx in fixes)
            {
                var it = fx.before; var rp = t.GetPoint(Mathf.Repeat(it.s, t.LapLength));
                var dirToRoad = rp - it.bottom; dirToRoad.y = 0; if (dirToRoad.sqrMagnitude < 1f) dirToRoad = -t.GetForward(Mathf.Repeat(it.s, t.LapLength)); dirToRoad.Normalize();
                var side = Vector3.Cross(Vector3.up, dirToRoad).normalized; float dist = Mathf.Clamp(it.height * 1.6f, 7f, 50f);
                // 옮긴 것은 전·후가 다 보이게 조금 더 멀리
                if (fx.how != null && fx.how.Contains("옮김")) dist = Mathf.Max(dist, 18f);
                var cam = it.bottom + (dirToRoad * 0.8f + side * 0.6f).normalized * dist + Vector3.up * Mathf.Clamp(it.height * 0.2f, 0.8f, 6f);
                cams.Add((cam, it.bottom + Vector3.up * it.height * 0.25f, it.s));
            }
            if (cams.Count > 0) { Pose(r, cams[0].s, 0f); Render(r.cam, 320, 148, Path.Combine(dir, "_warm.png")); }
            for (int pass = 1; pass >= 0; pass--)   // 먼저 고친 뒤(a), 되돌리고 고치기 전(b)
            {
                for (int i = 0; i < cams.Count; i++)
                {
                    Pose(r, cams[i].s, 0f);
                    r.cam.transform.SetPositionAndRotation(cams[i].cam, Quaternion.LookRotation(cams[i].look - cams[i].cam, Vector3.up));
                    Render(r.cam, 640, 295, Path.Combine(dir, (pass == 1 ? "a_" : "b_") + i.ToString("00") + "_" + ((int)cams[i].s).ToString("0000") + "_" + fixes[i].before.go.name + ".png"));
                }
                if (pass == 1) GroundFixTools.Remove();
            }
            return log + " → " + dir;
        }

        // 길에서 보이는가 검사(12/01 상준 "오두막이 저렇게 숨겨져 있으면, 에셋을 적절한 위치에 두는 것도 중요").
        //  러너 따라가는 카메라를 10m마다 놓고(물체 250m 앞부터 20m 지날 때까지), 물체가 화면에서 차지하는 높이 비율 × 가려지지 않은 점 비율.
        //  가장 잘 보일 때 값(peak)과 잘 보이는 장면 수(높이 3% 넘고 절반 넘게 안 가려짐) → art/review_1201/audit/visibility.txt
        static readonly string[] Heroes = { "cabin", "habitat", "hangar", "dome", "station", "corridor", "rover", "lander", "dish", "antenna", "telescope", "rocket", "MARS06", "arch", "ice_cave", "canopy_tree", "giant_tree", "overhang", "SKY01", "SKY03", "MOON01" };
        static string VisAudit()
        {
            var r = Setup(12f); var t = r.track; var cam = r.cam;
            var rows = new System.Collections.Generic.List<(string line, bool hero, float peak, int good)>();
            using (var ses = new MapAuditTools.Session())
            {
                foreach (var go in ses.kits)
                {
                    var it = ses.Measure(go); if (it == null || it.intended) continue;
                    var rs = go.GetComponentsInChildren<Renderer>(); var b = rs[0].bounds; foreach (var x in rs) b.Encapsulate(x.bounds);
                    var pts = new System.Collections.Generic.List<Vector3> { b.center, b.center + Vector3.up * b.extents.y * 0.6f };
                    foreach (var sx in new[] { -0.6f, 0.6f }) foreach (var sz in new[] { -0.6f, 0.6f }) pts.Add(b.center + new Vector3(b.extents.x * sx, 0f, b.extents.z * sz));
                    float peak = 0f; int good = 0; float bestS = -1f;
                    for (float s = it.s - 250f; s <= it.s + 20f; s += 10f)
                    {
                        float sm = Mathf.Repeat(s, t.LapLength);
                        var p = t.GetPoint(Mathf.Repeat(sm - r.dist, t.LapLength)) + Vector3.up * r.hgt;
                        var at = t.GetPoint(Mathf.Repeat(sm + r.ahead, t.LapLength)) + Vector3.up * r.lookH;
                        cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(at - p, Vector3.up));
                        var vc = cam.WorldToViewportPoint(b.center); if (vc.z <= 0f || vc.x < -0.1f || vc.x > 1.1f || vc.y < -0.1f || vc.y > 1.1f) continue;
                        var top = cam.WorldToViewportPoint(new Vector3(b.center.x, b.max.y, b.center.z)); var bot = cam.WorldToViewportPoint(new Vector3(b.center.x, b.min.y, b.center.z));
                        float h = Mathf.Clamp01(Mathf.Abs(top.y - bot.y));
                        int seen = 0; foreach (var q in pts) if (ses.SeenFrom(p, q, go)) seen++;
                        float vis = h * seen / pts.Count;
                        if (vis > peak) { peak = vis; bestS = sm; }
                        if (h > 0.03f && seen * 2 > pts.Count) good++;
                    }
                    bool hero = System.Array.Exists(Heroes, k => go.name.Contains(k));
                    rows.Add(((hero ? "★ " : "  ") + "최대 " + (peak * 100f).ToString("0.0") + "% 잘 보임 " + good + "장 | s" + it.s.ToString("0000") + " d" + it.d.ToString("+0;-0") + " 높이 " + it.height.ToString("0") + "m" + (bestS >= 0 ? " (가장 잘 보이는 곳 " + (int)bestS + "m)" : "") + " | " + it.path, hero, peak, good));
                }
            }
            rows.Sort((a, c) => a.peak.CompareTo(c.peak));
            var sb = new System.Text.StringBuilder("길에서 보이는가(러너 카메라 10m마다, 화면 높이 비율 × 안 가려진 비율). ★ = 건물·탈것·랜드마크\n\n[★ 잘 안 보이는 것]\n");
            foreach (var rw in rows) if (rw.hero && (rw.peak < 0.03f || rw.good < 2)) sb.Append(rw.line + "\n");
            sb.Append("\n[★ 전체]\n"); foreach (var rw in rows) if (rw.hero) sb.Append(rw.line + "\n");
            sb.Append("\n[그 밖에 거의 안 보이는 것(최대 1% 미만)]\n"); foreach (var rw in rows) if (!rw.hero && rw.peak < 0.01f) sb.Append(rw.line + "\n");
            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../art/review_1201/audit")); Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "visibility.txt"), sb.ToString());
            int heroes = rows.FindAll(x => x.hero).Count, hidden = rows.FindAll(x => x.hero && (x.peak < 0.03f || x.good < 2)).Count, tiny = rows.FindAll(x => !x.hero && x.peak < 0.01f).Count;
            return "물체 " + rows.Count + "개, 건물·탈것·랜드마크 " + heroes + "개 중 잘 안 보임 " + hidden + ", 그 밖에 거의 안 보임 " + tiny + " → " + dir;
        }

        // 숨은 건물·탈것 자리 옮기기(12/01 상준 "에셋을 적절한 위치에 두는 것도 중요"): 길에서 잘 안 보이는(최대 화면 높이 6% 미만) 건물·탈것을
        //  근처(앞뒤 60m, 양옆 12–90m)에서 평평하고, 물·크레바스·길이 아니고, 다른 물체와 안 겹치고, 길에서 오래 잘 보이는 자리로 옮겨 땅에 앉힘.
        //  save=false: 전·후 사진(art/review_1201/spots/), true: 장면 저장. 랜드마크 조각·연결 통로는 뺌
        static float VisScore(MapAuditTools.Session ses, Rig r, GameObject go, Bounds b, float s0, out float peak, out float bestS)
        {
            var t = r.track; var cam = r.cam; peak = 0f; bestS = -1f; float sum = 0f;
            var pts = new System.Collections.Generic.List<Vector3> { b.center, b.center + Vector3.up * b.extents.y * 0.6f };
            foreach (var sx in new[] { -0.6f, 0.6f }) foreach (var sz in new[] { -0.6f, 0.6f }) pts.Add(b.center + new Vector3(b.extents.x * sx, 0f, b.extents.z * sz));
            for (float s = s0 - 250f; s <= s0 + 20f; s += 10f)
            {
                float sm = Mathf.Repeat(s, t.LapLength);
                var p = t.GetPoint(Mathf.Repeat(sm - r.dist, t.LapLength)) + Vector3.up * r.hgt;
                var at = t.GetPoint(Mathf.Repeat(sm + r.ahead, t.LapLength)) + Vector3.up * r.lookH;
                cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(at - p, Vector3.up));
                var vc = cam.WorldToViewportPoint(b.center); if (vc.z <= 0f || vc.x < 0f || vc.x > 1f || vc.y < 0f || vc.y > 1f) continue;
                var top = cam.WorldToViewportPoint(new Vector3(b.center.x, b.max.y, b.center.z)); var bot = cam.WorldToViewportPoint(new Vector3(b.center.x, b.min.y, b.center.z));
                float h = Mathf.Clamp01(Mathf.Abs(top.y - bot.y)); int seen = 0; foreach (var q in pts) if (ses.SeenFrom(p, q, go)) seen++;
                float vis = h * seen / pts.Count; sum += Mathf.Min(vis, 0.12f);   // 너무 가까워 커지는 한 장보다 오래 보이는 쪽
                if (vis > peak) { peak = vis; bestS = sm; }
            }
            return sum;
        }

        static readonly System.Collections.Generic.List<(Transform t, Vector3 pos)> spotMoved = new System.Collections.Generic.List<(Transform, Vector3)>();
        static readonly System.Collections.Generic.List<GameObject> spotHidden = new System.Collections.Generic.List<GameObject>();
        static string SpotFix(bool save)
        {
            QualitySettings.SetQualityLevel(0, true);
            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../art/review_1201/spots")); Directory.CreateDirectory(dir);
            if (!save) foreach (var f in Directory.GetFiles(dir, "*.png")) File.Delete(f);
            var r = Setup(12f); var t = r.track; string log = ""; spotMoved.Clear(); spotHidden.Clear();
            var views = new System.Collections.Generic.List<(string n, float sOld, float sNew)>();
            using (var ses = GroundPlace.Begin())
            {
                var targets = new System.Collections.Generic.List<(GameObject go, MapAuditTools.Item it, float peak)>();
                foreach (var go in ses.kits)
                {
                    if (!System.Array.Exists(Heroes, k => go.name.Contains(k))) continue;
                    var it = ses.Measure(go); if (it == null || it.intended) continue;
                    var path = it.path; if (path.Contains("/Landmarks_") || path.Contains("/Movers_") || go.name.Contains("corridor") || path.StartsWith("Zone_Z0_") || path.StartsWith("Boundary_0000") || path.StartsWith("Boundary_0600")) continue;
                    if (go.name.Contains("giant_tree") || go.name.Contains("canopy_tree")) continue;   // 숲 나무는 서로 가리는 게 자연스러움(1차에 호숫가로 건너가 이상했음)
                    var rs = go.GetComponentsInChildren<Renderer>(); var b = rs[0].bounds; foreach (var x in rs) b.Encapsulate(x.bounds);
                    VisScore(ses, r, go, b, it.s, out float pk, out _);
                    bool asked = go.name == "FOR06_glass_cabin";   // 상준이 짚은 숲속 오두막(1480m, 나무에 가림)
                    if (pk < 0.03f || asked) targets.Add((go, it, pk));
                }
                // 같은 에셋이 근처(60m)에 잘 보이게 있으면 숨은 쪽은 옮기지 않고 숨김(화성 협곡 바닥 아치 900m ↔ 잘 보이는 아치 905m)
                var peaks = new System.Collections.Generic.Dictionary<GameObject, float>();
                foreach (var go in ses.kits)
                {
                    if (!System.Array.Exists(Heroes, k => go.name.Contains(k))) continue;
                    var it = ses.Measure(go); if (it == null) continue;
                    var rs = go.GetComponentsInChildren<Renderer>(); var b = rs[0].bounds; foreach (var x in rs) b.Encapsulate(x.bounds);
                    VisScore(ses, r, go, b, it.s, out float pk, out _); peaks[go] = pk;
                }
                // 다른 물체와 겹침: 바닥 위 상자(조금 줄임)가 땅·물·크레바스 겉면 말고 다른 것에 닿으면 겹침
                bool Overlaps(GameObject go, Bounds bb)
                {
                    var c = bb.center + Vector3.up * 0.6f; var e = bb.extents * 0.9f; e.y = Mathf.Max(0.2f, e.y - 0.6f);
                    foreach (var col in Physics.OverlapBox(c, e))
                    {
                        if (col.transform.IsChildOf(go.transform)) continue;
                        string n = col.name; if (n.StartsWith("SL_Ground") || n.StartsWith("SL_Lake") || n.StartsWith("CrevasseSkin") || n.StartsWith("SL_FarRidge")) continue;
                        return true;
                    }
                    return false;
                }
                foreach (var (go, it0, pk0) in targets)
                {
                    string asset = it0.asset; GameObject twin = null;
                    foreach (var kv in peaks) if (kv.Key != go && kv.Value >= 0.06f && kv.Key.name.StartsWith(asset) && Vector3.Distance(kv.Key.transform.position, go.transform.position) < 60f) twin = kv.Key;
                    if (twin) { spotHidden.Add(go); go.SetActive(false); log += go.name + " " + (int)it0.s + "m: 근처 " + twin.name + "가 잘 보여 숨김; "; continue; }
                    var start = go.transform.position; var rs = go.GetComponentsInChildren<Renderer>();
                    Bounds B() { var b = rs[0].bounds; foreach (var x in rs) b.Encapsulate(x.bounds); return b; }
                    var b0 = B(); float base0 = VisScore(ses, r, go, b0, it0.s, out _, out float bs0);
                    float minD = 14f + 1.2f * Mathf.Max(b0.extents.x, b0.extents.z);   // 큰 건 길에서 더 떨어지게(1차: 격납고·접시가 길 옆 12m에 붙었음)
                    float bestScore = base0 * 1.3f + 0.01f; Vector3 bestPos = start; float bestSNew = bs0;
                    for (float ds = -60f; ds <= 60f; ds += 6f)
                        for (float dd = minD; dd <= 90f; dd += 6f)
                            foreach (var side in new[] { -1f, 1f })
                            {
                                float s = Mathf.Repeat(it0.s + ds, t.LapLength); var rp = t.GetPoint(s) + t.GetRight(s) * (side * dd);
                                if (s > 1800f && s < 2425f && side > 0f && dd < 26f) continue;   // 크레바스
                                if (!ses.Support(rp + Vector3.up * 3f, go, out float gy, out string gn) || gn.StartsWith("SL_Lake")) continue;
                                go.transform.position = start + new Vector3(rp.x - it0.bottom.x, gy - it0.bottom.y, rp.z - it0.bottom.z); Physics.SyncTransforms();
                                var m = ses.Measure(go); if (m == null || m.noneFrac > 0.2f || m.medGap - m.minGap > Mathf.Max(0.8f, 0.2f * m.height)) continue;
                                var bb = B(); if (Overlaps(go, bb)) continue;
                                float sc = VisScore(ses, r, go, bb, s, out _, out float bsN) - 0.002f * Mathf.Abs(ds);
                                if (sc > bestScore) { bestScore = sc; bestPos = go.transform.position; bestSNew = bsN; }
                            }
                    go.transform.position = bestPos; Physics.SyncTransforms();
                    if (bestPos == start) { log += go.name + " 더 나은 자리 없음; "; continue; }
                    GroundPlace.Snap(ses, go);
                    spotMoved.Add((go.transform, start));
                    var mi = ses.Measure(go);
                    log += go.name + " " + (int)it0.s + "m d" + it0.d.ToString("+0;-0") + " → " + (int)mi.s + "m d" + mi.d.ToString("+0;-0") + " (보임 " + base0.ToString("0.00") + "→" + bestScore.ToString("0.00") + "); ";
                    views.Add((go.name, bs0 >= 0 ? bs0 : it0.s - 60f, bestSNew >= 0 ? bestSNew : mi.s - 60f));
                }
            }
            if (save)
            {
                // 재는 동안 카메라·러너를 옮기고 러너 모습을 굳힌 물체(Baked_)를 만들어서, 그대로 저장하면 그것까지 들어감(12/01 첫 저장에서 겪음)
                //  → 옮길 자리만 적어 두고 장면을 새로 열어 그 물체들에만 적용해 저장
                // SL_Kit 아래에는 이름이 같은 물체가 여럿이라 형제 순번까지 붙여 하나만 고름
                string Path0(Transform x) { string p = x.name + "#" + x.GetSiblingIndex(); for (var q = x.parent; q; q = q.parent) p = q.name + "#" + q.GetSiblingIndex() + "/" + p; return p; }
                var moves = new System.Collections.Generic.List<(string path, Vector3 pos, Quaternion rot)>(); var hides = new System.Collections.Generic.List<string>();
                foreach (var (tr, _) in spotMoved) if (tr) moves.Add((Path0(tr), tr.position, tr.rotation));
                foreach (var g in spotHidden) if (g) hides.Add(Path0(g.transform));
                spotMoved.Clear(); spotHidden.Clear(); rig = null;
                var path = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene().path;
                var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Single);
                var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include); int applied = 0;
                foreach (var x in all)
                {
                    string px = Path0(x);
                    foreach (var mv in moves) if (mv.path == px) { x.SetPositionAndRotation(mv.pos, mv.rot); applied++; }
                    if (hides.Contains(px)) { x.gameObject.SetActive(false); applied++; }
                }
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
                return (UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene) ? "저장함(새로 연 장면에 " + applied + "개 적용) " : "저장 실패 ") + log;
            }
            // 전·후: 새 자리를 가장 잘 보는 길 위치에서(전 = 원래 자리에 있을 때 같은 화면)
            if (views.Count > 0) { Pose(r, views[0].sNew, 0f); Render(r.cam, 320, 148, Path.Combine(dir, "_warm.png")); }
            var lk = Object.FindAnyObjectByType<SpaceLoopLakeReflection>(FindObjectsInactive.Include);
            for (int pass = 1; pass >= 0; pass--)
            {
                for (int i = 0; i < views.Count; i++) { Pose(r, views[i].sNew, 0.05f); LakeReflect(lk); Render(r.cam, 1278, 589, Path.Combine(dir, (pass == 1 ? "a_" : "b_") + i.ToString("00") + "_" + views[i].n + ".png")); }
                if (pass == 1) { foreach (var (tr, p) in spotMoved) if (tr) tr.position = p; foreach (var g in spotHidden) if (g) g.SetActive(true); Physics.SyncTransforms(); }
            }
            Shader.SetGlobalFloat("_ScrunReflectOn", 0f);
            File.WriteAllText(Path.Combine(dir, "spots.txt"), log.Replace("; ", "\n"));
            return "옮긴 것 " + views.Count + ": " + log + " → " + dir;
        }

        // 물체 하나를 넓은 범위에서 트인 자리로(12/01 상준 "숲 오두막 트인 곳으로 옮겨"). BT_SPOT_NAME(정확한 이름, SL_Kit 우선),
        //  BT_SPOT_S0–S1 맵 거리, 양옆 BT_SPOT_DMIN–DMAX. 창 불빛(WindowLights)이 있으면 창이 길을 보게 돌림.
        //  후보 5곳(서로 25m 넘게 떨어짐)을 각자 가장 잘 보이는 길 위치에서 찍음 → art/review_1201/onespot/. BT_SPOT_PICK으로 고름(기본 0 = 점수 1등)
        static void FaceRoad(GameObject go, Vector3 pivot, SplineTrack t)
        {
            var wl = go.transform.Find("WindowLights"); if (!wl) return;
            var mf = wl.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh) return;
            var nn = Vector3.zero; foreach (var nv in mf.sharedMesh.normals) nn += wl.TransformDirection(nv); nn.y = 0f; if (nn.sqrMagnitude < 1e-4f) return;
            MapCleanupTools.Locate(pivot, out float s, out _, out _);
            var rp = t.GetPoint(Mathf.Repeat(s + 25f, t.LapLength)) - pivot; rp.y = 0f;   // 조금 앞 길(달려오며 보이게)
            go.transform.RotateAround(pivot, Vector3.up, Vector3.SignedAngle(nn, rp, Vector3.up));
        }

        static string OneSpot(bool save)
        {
            QualitySettings.SetQualityLevel(0, true);
            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../art/review_1201/onespot")); Directory.CreateDirectory(dir);
            if (!save) foreach (var f in Directory.GetFiles(dir, "*.png")) File.Delete(f);
            string name = Env("BT_SPOT_NAME", "FOR06_glass_cabin"); float S0 = float.Parse(Env("BT_SPOT_S0", "1230")), S1 = float.Parse(Env("BT_SPOT_S1", "1780"));
            float DMIN = float.Parse(Env("BT_SPOT_DMIN", "12")), DMAX = float.Parse(Env("BT_SPOT_DMAX", "70")); int pick = int.Parse(Env("BT_SPOT_PICK", "0"));
            var r = Setup(12f); var t = r.track; string log = "";
            var cands = new System.Collections.Generic.List<(Vector3 pos, Quaternion rot, float score, float sBest, float s, float d)>();
            Vector3 startPos; Quaternion startRot; GameObject go = null; float baseScore, baseBest;
            using (var ses = GroundPlace.Begin())
            {
                foreach (var k in ses.kits) if (k.name == name && (!go || k.transform.parent.name == "SL_Kit")) go = k;
                if (!go) return "없음 " + name;
                startPos = go.transform.position; startRot = go.transform.rotation;
                var rs = go.GetComponentsInChildren<Renderer>();
                Bounds B() { var b = rs[0].bounds; foreach (var x in rs) b.Encapsulate(x.bounds); return b; }
                var it0 = ses.Measure(go); baseScore = VisScore(ses, r, go, B(), it0.s, out _, out baseBest);
                bool Overlaps(Bounds bb)
                {
                    var c = bb.center + Vector3.up * 0.6f; var e = bb.extents * 0.9f; e.y = Mathf.Max(0.2f, e.y - 0.6f);
                    foreach (var col in Physics.OverlapBox(c, e)) { if (col.transform.IsChildOf(go.transform)) continue; string n = col.name; if (n.StartsWith("SL_Ground") || n.StartsWith("SL_Lake") || n.StartsWith("CrevasseSkin") || n.StartsWith("SL_FarRidge")) continue; return true; }
                    return false;
                }
                float minD = Mathf.Max(DMIN, 10f + 1.2f * Mathf.Max(B().extents.x, B().extents.z));
                for (float s = S0; s <= S1; s += 6f)
                    for (float dd = minD; dd <= DMAX; dd += 5f)
                        foreach (var side in new[] { -1f, 1f })
                        {
                            var rp = t.GetPoint(s) + t.GetRight(s) * (side * dd);
                            if (!ses.Support(rp + Vector3.up * 3f, go, out float gy, out string gn) || gn.StartsWith("SL_Lake")) continue;
                            go.transform.SetPositionAndRotation(startPos, startRot);
                            var m0 = ses.Measure(go);
                            go.transform.position += new Vector3(rp.x - m0.bottom.x, gy - m0.bottom.y, rp.z - m0.bottom.z); Physics.SyncTransforms();
                            FaceRoad(go, rp, t); Physics.SyncTransforms();
                            var m = ses.Measure(go); if (m == null || m.noneFrac > 0.2f || m.medGap - m.minGap > Mathf.Max(0.8f, 0.2f * m.height)) continue;
                            var bb = B(); if (Overlaps(bb)) continue;
                            float sc = VisScore(ses, r, go, bb, s, out _, out float bsN);
                            cands.Add((go.transform.position, go.transform.rotation, sc, bsN, s, side * dd));
                        }
                cands.Sort((a, c) => c.score.CompareTo(a.score));
                var top = new System.Collections.Generic.List<(Vector3 pos, Quaternion rot, float score, float sBest, float s, float d)>();
                foreach (var c in cands) { bool far = true; foreach (var q in top) if (Vector3.Distance(q.pos, c.pos) < 25f) far = false; if (far) top.Add(c); if (top.Count >= 5) break; }
                cands = top;
                for (int i = 0; i < cands.Count; i++) log += "후보 " + i + ": " + (int)cands[i].s + "m 옆 " + cands[i].d.ToString("+0;-0") + "m 보임 " + cands[i].score.ToString("0.00") + "; ";
                log = "지금 " + (int)it0.s + "m 옆 " + it0.d.ToString("+0;-0") + "m 보임 " + baseScore.ToString("0.00") + "; " + log;
                if (cands.Count == 0) { go.transform.SetPositionAndRotation(startPos, startRot); return log + "후보 없음"; }
                // 고른 후보에 놓고 땅에 맞춤
                go.transform.SetPositionAndRotation(cands[Mathf.Min(pick, cands.Count - 1)].pos, cands[Mathf.Min(pick, cands.Count - 1)].rot); Physics.SyncTransforms();
                // 후보 점수를 잴 때 이미 땅 높이·평평함을 봤으니 옆으로 옮기지 않고 높이만 맞춤(Snap의 평평한 자리 찾기가 오두막을 나무 뒤로 8m 옮겼음)
                var mm = ses.Measure(go); go.transform.position -= Vector3.up * GroundPlace.Drop(go, mm); Physics.SyncTransforms();
                var mf2 = ses.Measure(go); log += "고른 후보 " + pick + " 놓은 자리 " + (int)mf2.s + "m 옆 " + mf2.d.ToString("+0.0;-0.0") + "m 틈 " + mf2.minGap.ToString("0.00") + "/" + mf2.medGap.ToString("0.00") + "; ";
            }
            var finalPos = go.transform.position; var finalRot = go.transform.rotation;
            if (save)
            {
                string Path0(Transform x) { string p = x.name + "#" + x.GetSiblingIndex(); for (var q = x.parent; q; q = q.parent) p = q.name + "#" + q.GetSiblingIndex() + "/" + p; return p; }
                string gp = Path0(go.transform); rig = null;
                var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene().path, UnityEditor.SceneManagement.OpenSceneMode.Single);
                int applied = 0; foreach (var x in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include)) if (Path0(x) == gp) { x.SetPositionAndRotation(finalPos, finalRot); applied++; }
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
                return (applied == 1 && UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene) ? "저장함(후보 " + pick + ") " : "저장 실패(" + applied + ") ") + log;
            }
            // 사진: 지금 자리(가장 잘 보이는 길 위치) + 후보마다
            var lk = Object.FindAnyObjectByType<SpaceLoopLakeReflection>(FindObjectsInactive.Include);
            if (Env("BT_SPOT_VIEWS", "").Length > 0)
            {
                // 고른 후보로 놓은 상태에서 길 여러 곳 + 바로 옆
                go.transform.SetPositionAndRotation(finalPos, finalRot);
                foreach (var sv in Env("BT_SPOT_VIEWS", "").Split(',')) { float s = float.Parse(sv); Pose(r, s, 0.05f); LakeReflect(lk); LakeReflect(lk); Render(r.cam, 1278, 589, Path.Combine(dir, "pick" + pick + "_" + (int)s + ".png")); }
                MapCleanupTools.Locate(finalPos, out float fs, out _, out _);
                Pose(r, fs, 0f); var pp = t.GetPoint(Mathf.Repeat(fs - 12f, t.LapLength)) + Vector3.up * 2f; var rsF = go.GetComponentsInChildren<Renderer>(); var bF = rsF[0].bounds; foreach (var x in rsF) bF.Encapsulate(x.bounds);
                r.cam.transform.SetPositionAndRotation(pp, Quaternion.LookRotation(bF.center - pp, Vector3.up)); Render(r.cam, 1278, 589, Path.Combine(dir, "pick" + pick + "_near.png"));
                go.transform.SetPositionAndRotation(startPos, startRot); Shader.SetGlobalFloat("_ScrunReflectOn", 0f);
                return log + " → 고른 후보 " + pick + " 사진";
            }
            Pose(r, baseBest >= 0 ? baseBest : 1440f, 0f); Render(r.cam, 320, 148, Path.Combine(dir, "_warm.png"));
            go.transform.SetPositionAndRotation(startPos, startRot);
            Pose(r, baseBest >= 0 ? baseBest : 1440f, 0.05f); LakeReflect(lk); Render(r.cam, 1278, 589, Path.Combine(dir, "now.png"));
            for (int i = 0; i < cands.Count; i++)
            {
                go.transform.SetPositionAndRotation(cands[i].pos, cands[i].rot);
                float sv = cands[i].sBest >= 0 ? cands[i].sBest : cands[i].s - 60f;
                Pose(r, sv, 0.05f); LakeReflect(lk); Render(r.cam, 1278, 589, Path.Combine(dir, "c" + i + "_" + (int)sv + ".png"));
            }
            go.transform.SetPositionAndRotation(startPos, startRot);
            Shader.SetGlobalFloat("_ScrunReflectOn", 0f);
            File.WriteAllText(Path.Combine(dir, "candidates.txt"), log.Replace("; ", "\n"));
            return log + " → " + dir;
        }

        // 화성 벽 깎기 달리는 영상(12/01): 폰 품질, 12 km/h 실제 빠르기, 초당 24장, 움직이는 연출 포함 → art/review_1201/wallvideo/f_####.png. 저장 안 함
        static string WallVideo()
        {
            QualitySettings.SetQualityLevel(0, true);
            string log = MarsWallTools.Preview() + " / ";
            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../art/review_1201/wallvideo")); Directory.CreateDirectory(dir);
            foreach (var f in Directory.GetFiles(dir, "f_*.png")) File.Delete(f);
            var r = Setup(12f); float fps = 24f, v = 12f / 3.6f * r.runner.WorldScale;
            float s0 = float.Parse(Env("BT_S0", "680")), s1 = float.Parse(Env("BT_S1", "1120"));
            var movers = Object.FindObjectsByType<SpaceLoopMover>(FindObjectsInactive.Include);
            foreach (var m in movers) { m.ResetMover(); if (m.kind == SpaceLoopMover.Kind.Loop) m.Tick(45f, s0); }
            Pose(r, s0, 0f); Render(r.cam, 320, 148, Path.Combine(dir, "_warm.png"));
            int n = Mathf.CeilToInt((s1 - s0) / v * fps);
            for (int i = 0; i < n; i++)
            {
                float s = s0 + v * i / fps, dt = i == 0 ? 0f : 1f / fps;
                Pose(r, s, dt);
                foreach (var m in movers) if (m && m.gameObject.activeInHierarchy) m.Tick(dt, s);
                Render(r.cam, 960, 443, Path.Combine(dir, "f_" + i.ToString("0000") + ".png"));
            }
            MarsWallTools.Remove();
            return log + n + "장";
        }

        // 랜드마크 밑 땅·물(12/01 상준 "호숫가 나무가 떠 있음"): 자리 둘레 격자에서 위에서 아래로 쏴 맞은 것(구간 메쉬, 랜드마크 빼고)과 높이(길 기준),
        //  그리고 놓은 랜드마크의 가장 낮은 점들 → 밑동 낮은 각도 사진 art/review_1201/landmarks/ground_<이름>_<a|b>.png
        static string LandmarkGround()
        {
            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../art/review_1201/landmarks")); Directory.CreateDirectory(dir);
            var r = Setup(12f); var t = r.track; string only = Env("BT_LM", "FOR03");
            string log = LandmarkTools.SetupKit() + LandmarkTools.Preview() + " / ";
            foreach (var it in LandmarkTools.Items)
            {
                if (System.Array.TrueForAll(only.Split(','), o => !it.asset.Contains(o))) continue;
                Pose(r, it.s, 0f);
                float roadY = t.GetPoint(it.s).y;
                var added = new System.Collections.Generic.List<MeshCollider>();
                foreach (var mr in Object.FindObjectsByType<MeshRenderer>())
                {
                    if (!mr.enabled || !mr.gameObject.activeInHierarchy || mr.GetComponent<Collider>()) continue;
                    var mf = mr.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh) continue;
                    var mc = mr.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; added.Add(mc);
                }
                Physics.SyncTransforms();
                log += "\n[" + it.asset + "] 격자(행 = 길 방향 s, 열 = 옆 d), 값 = 맨 위 맞은 것 높이(길 기준)·이름 앞 글자, 랜드마크는 'L'";
                log += "\n      d:"; for (float dd = it.d - 15f; dd <= it.d + 15.1f; dd += 3f) log += dd.ToString("F0").PadLeft(9);
                for (float ds = -15f; ds <= 15.1f; ds += 3f)
                {
                    log += "\n s" + (it.s + ds).ToString("F0") + ":";
                    for (float dd = it.d - 15f; dd <= it.d + 15.1f; dd += 3f)
                    {
                        var p = t.GetPoint(it.s + ds) + t.GetRight(it.s + ds) * dd + Vector3.up * 80f;
                        var hits = Physics.RaycastAll(p, Vector3.down, 200f);
                        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                        string cell = "-";
                        string lm = "", gr = "";
                        foreach (var h in hits)
                        {
                            bool isLm = false; for (var q = h.collider.transform; q; q = q.parent) if (q.name.StartsWith("Landmarks_Z")) isLm = true;
                            if (isLm) { if (lm == "") lm = "L" + (h.point.y - roadY).ToString("F0"); continue; }
                            if (gr == "") gr = (h.point.y - roadY).ToString("F1") + h.collider.name.Replace("SL_", "").Substring(0, 2);
                        }
                        cell = (gr == "" ? "-" : gr) + (lm != "" ? "/" + lm : "");
                        log += cell.PadLeft(9);
                    }
                }
                foreach (var c in added) if (c) Object.DestroyImmediate(c);
                // 낮은 각도 사진: 길에서(밑동 높이 2m) / 호수 쪽 옆에서
                var baseP = t.GetPoint(it.s) + t.GetRight(it.s) * it.d + Vector3.up * 1f;
                var views = new[] { ("a", t.GetPoint(it.s - 28f) + t.GetRight(it.s - 28f) * (it.d * 0.3f) + Vector3.up * 2.5f), ("b", baseP + t.GetForward(it.s) * 30f + t.GetRight(it.s) * 6f + Vector3.up * 3f) };
                foreach (var v in views)
                {
                    r.cam.transform.SetPositionAndRotation(v.Item2, Quaternion.LookRotation(baseP + Vector3.up * 3f - v.Item2, Vector3.up));
                    Render(r.cam, 960, 443, Path.Combine(dir, "ground_" + it.asset + "_" + v.Item1 + ".png"));
                }
            }
            LandmarkTools.Remove();
            return log;
        }

        // 랜드마크 옆모습(자리 확인용): 길 건너 공중에서 랜드마크 쪽을 봄, 뒤 30m 위에서도 → art/review_1201/landmarks/side_<이름>_<a|b>.png
        static string LandmarkSide()
        {
            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../art/review_1201/landmarks")); Directory.CreateDirectory(dir);
            var r = Setup(12f); string only = Env("BT_LM", "MARS09");
            string log = LandmarkTools.SetupKit() + LandmarkTools.Preview() + " / ";
            foreach (var it in LandmarkTools.Items)
            {
                if (System.Array.TrueForAll(only.Split(','), o => !it.asset.Contains(o))) continue;
                Pose(r, it.s, 0f);
                var t = r.track; Vector3 p0 = t.GetPoint(it.s), rt = t.GetRight(it.s), fw = t.GetForward(it.s);
                var look = p0 + rt * (it.d * 0.4f) + Vector3.up * 12f;
                var views = new[] { ("a", look - rt * Mathf.Sign(it.d) * 75f + Vector3.up * 8f), ("b", look - fw * 70f - rt * Mathf.Sign(it.d) * 20f + Vector3.up * 4f) };
                foreach (var v in views)
                {
                    r.cam.transform.SetPositionAndRotation(v.Item2, Quaternion.LookRotation(look - v.Item2, Vector3.up));
                    Render(r.cam, 960, 443, Path.Combine(dir, "side_" + it.asset + "_" + v.Item1 + ".png"));
                }
            }
            LandmarkTools.Remove();
            return log + dir;
        }

        // 길 옆 벽까지 거리(랜드마크 자리 찾기): 길 가운데 2m·8m 높이에서 왼쪽·오른쪽으로 쏴 처음 맞는 것까지(구간 땅·벽만)
        static string WallDistance(float s0, float s1)
        {
            var r = Setup(12f); var t = r.track; string log = "";
            var added = new System.Collections.Generic.List<MeshCollider>();
            for (float s = s0; s <= s1; s += 20f)
            {
                Pose(r, s, 0f);
                foreach (var mr in Object.FindObjectsByType<MeshRenderer>())
                {
                    if (!mr.enabled || !mr.gameObject.activeInHierarchy || mr.GetComponent<Collider>()) continue;
                    if (!(mr.name.StartsWith("SL_Ground") || mr.name.StartsWith("SL_StrataWalls") || mr.name.StartsWith("SL_Canyon"))) continue;
                    var mf = mr.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh) continue;
                    var mc = mr.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; added.Add(mc);
                }
                Physics.SyncTransforms();
                log += "\n" + s + "m";
                foreach (var hgt in new[] { 2f, 8f, 16f })
                    foreach (var side in new[] { -1f, 1f })
                    {
                        var p = t.GetPoint(s) + Vector3.up * hgt; var dir = t.GetRight(s) * side;
                        log += (side < 0 ? " 왼" : " 오") + hgt + "m:" + (Physics.Raycast(p, dir, out var hit, 200f) ? hit.distance.ToString("F0") + "(" + hit.collider.name + ")" : "-");
                    }
            }
            foreach (var c in added) if (c) Object.DestroyImmediate(c);
            return log;
        }

        static string DrawCalls(string name)
        {
            var root = GameObject.Find("Boundary_" + name); if (!root) return "그리기 ?";
            int tunnel = 0, dress = 0, dressSub = 0;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
            {
                bool inTunnel = r.transform.parent && r.transform.parent.name == "Built";
                if (inTunnel) tunnel++; else { dress++; dressSub += r.sharedMaterials.Length; }
            }
            return "그리기 터널 " + tunnel + " + 꾸미기 " + dress + "개(재질 칸 " + dressSub + ")";
        }

        // 옛 게이트가 없다면(맵 원본 sl_props.py _ring_gate 제거) 키울 수 있는 크기 비교: 1200m(옛 게이트 없음)에서 지금 크기 / 제안 크기
        public static string SizeCompare()
        {
            var sp = System.Array.Find(BoundaryTunnelTools.Specs, x => x.name == "1200");
            var dir = OutDir("size", "still"); var r = Setup(12f);
            BoundaryTunnelTools.Preview(sp.name);
            var tun = GameObject.Find("Boundary_" + sp.name).GetComponent<SpaceLoopBoundaryTunnel>();
            float[] rel = { -45f, -28f, -12f };
            Pose(r, sp.at + rel[0], 0f); Render(r.cam, 320, 148, Path.Combine(dir, "_warm.png"));
            for (int pass = 0; pass < 2; pass++)
            {
                if (pass == 1) { tun.radius = 7f; tun.centerHeight = 3f; tun.tubeRadial = 0.6f; tun.orbitRadius = 8.4f; tun.Build(); }
                foreach (var d in rel) { Pose(r, sp.at + d, 0.11f); Render(r.cam, 960, 443, Path.Combine(dir, (pass == 0 ? "now_size" : "big_size") + "_m" + Mathf.Abs(d).ToString("000") + ".png")); }
            }
            BoundaryTunnelTools.Remove(sp.name);
            return "크기 비교 → " + dir;
        }

        // 떠 있는 화성 절벽 자리 보기: 왼쪽 멀리·위에서(구간 켜는 거리 520m 기준)
        static string Diag()
        {
            var dir = OutDir("plans", "diag"); var r = Setup(12f);
            BoundaryTunnelTools.Remove("0600");
            Pose(r, 520f, 0f); Render(r.cam, 320, 148, Path.Combine(dir, "_warm.png"));
            var t = r.track; float s = 590f;
            var c = t.GetPoint(s); var right = t.GetRight(s); var fwd = t.GetForward(s);
            var views = new (string n, Vector3 pos, Vector3 at)[] {
                ("left", c - right * 110f + Vector3.up * 8f - fwd * 10f, c - right * 15f),
                ("top", c + Vector3.up * 160f - fwd * 40f, c - right * 10f),
                ("back", c - fwd * 70f - right * 20f + Vector3.up * 4f, c - right * 18f + fwd * 10f),
            };
            r.cam.fieldOfView = 50f;
            foreach (var v in views) { r.cam.transform.SetPositionAndRotation(v.pos, Quaternion.LookRotation(v.at - v.pos, Vector3.up)); Render(r.cam, 960, 540, Path.Combine(dir, v.n + ".png")); }
            // 거리 눈금: 길 왼쪽 30m에 10m마다 표시 기둥(그림에서 거리 읽기)
            return "진단 → " + dir;
        }

        // 화면 한 점에 보이는 게 맵의 어떤 덩어리인지(11/29 상준 "절벽 같은 처리는 어떻게"): 안 A 상태로 러너를 s에 두고, 켜진 메쉬마다 임시 충돌체를 붙여 화면 격자로 광선
        static string Probe(float s)
        {
            var r = Setup(12f);
            if (Env("BT_PREVIEWA", "1") == "1") BoundaryTunnelTools.PreviewA();
            Pose(r, s, 0f);
            r.cam.aspect = 960f / 443f;
            var added = new System.Collections.Generic.List<Collider>();
            foreach (var mr in Object.FindObjectsByType<MeshRenderer>())
            {
                if (!mr.enabled || !mr.gameObject.activeInHierarchy || mr.GetComponent<Collider>()) continue;
                var mf = mr.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh) continue;
                var mc = mr.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; added.Add(mc);
            }
            Physics.SyncTransforms();
            var seen = new System.Collections.Generic.Dictionary<string, int>();
            string log = "s=" + s + " ";
            float y0 = float.Parse(Env("BT_PY0", "0.95")), y1 = float.Parse(Env("BT_PY1", "0.3")), x1 = float.Parse(Env("BT_PX1", "0.45"));
            for (float y = y0; y > y1; y -= 0.1f)
                for (float x = 0.03f; x < x1; x += 0.08f)
                {
                    var ray = r.cam.ViewportPointToRay(new Vector3(x, y, 0f));
                    if (!Physics.Raycast(ray, out var hit, 5000f)) { log += "\n(" + x.ToString("F2") + "," + y.ToString("F2") + ") 하늘"; continue; }
                    var t = hit.collider.transform; string path = t.name; for (var p = t.parent; p; p = p.parent) path = p.name + "/" + path;
                    var mr = hit.collider.GetComponent<MeshRenderer>();
                    string key = path + " [" + (mr && mr.sharedMaterial ? mr.sharedMaterial.name + " / " + mr.sharedMaterial.shader.name : "?") + "] 크기 " + mr.bounds.size.ToString("F0") + " 중심 " + mr.bounds.center.ToString("F0");
                    log += "\n(" + x.ToString("F2") + "," + y.ToString("F2") + ") " + hit.distance.ToString("F0") + "m " + key;
                }
            foreach (var c in added) Object.DestroyImmediate(c);
            if (Env("BT_PREVIEWA", "1") == "1") BoundaryTunnelTools.RemoveA();
            return log;
        }

        // 합친 안 비교(11/29 상준 "링 v2 + 섞임 띠 합치기"): 지금 / 합친 안, 경계 200m 앞부터 50m 뒤까지. 정지 8곳 또는 영상
        static string HybridShots(string name, bool video)
        {
            var sp = System.Array.Find(BoundaryTunnelTools.Specs, x => x.name == name); if (sp == null) return "없는 경계 " + name;
            var dir = OutDir(name, video ? "hybrid_video" : "hybrid_still"); var r = Setup(12f);
            float[] rel = { -200f, -150f, -100f, -50f, -20f, 0f, 20f, 50f };
            float fps = float.Parse(Env("BT_FPS", "24"));   // 한 장에 0.6초쯤 걸려 5곳 영상은 12장/초로(11/29)
            float v = 12f / 3.6f * r.runner.WorldScale; int n = Mathf.CeilToInt(250f / v * fps);
            string log = "";
            for (int pass = 0; pass < 2; pass++)
            {
                log += (pass == 0 ? BoundaryTunnelTools.Remove(name) : BoundaryTunnelTools.PreviewH(name)) + " / ";
                string tag = pass == 0 ? "now" : "hybrid";
                r.an.Play("Run", 0, 0f); r.an.Update(0f);
                Pose(r, sp.at - 200f, 0f); Render(r.cam, 320, 148, Path.Combine(dir, "_warm.png"));
                if (!video)
                    foreach (var d in rel) { Pose(r, sp.at + d, 0.11f); Render(r.cam, 960, 443, Path.Combine(dir, tag + "_" + (d >= 0 ? "p" : "m") + Mathf.Abs(d).ToString("000") + ".png")); }
                else
                    for (int i = 0; i < n; i++) { Pose(r, sp.at - 200f + v * i / fps, i == 0 ? 0f : 1f / fps); Render(r.cam, 960, 443, Path.Combine(dir, tag + "_" + i.ToString("0000") + ".png")); }
            }
            log += DrawCalls(name);
            BoundaryTunnelTools.Remove(name);
            return name + "m 합친 안 " + (video ? n + "장 × 2" : rel.Length + "곳 × 2") + " → " + dir + " : " + log;
        }

        // 구간 꾸미기 비교(11/30): 지금 / 꾸민 것, 구간마다 100m 간격 6곳 → art/review_1130/dress/{now,dress}_s.png
        static string DressShots()
        {
            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../art/review_1130/dress")); Directory.CreateDirectory(dir);
            var r = Setup(12f);
            var spots = new System.Collections.Generic.List<float>();
            var list = Env("BT_SPOTS", "");
            if (list.Length > 0) foreach (var t in list.Split(',')) spots.Add(float.Parse(t));
            else for (float s = 650f; s < 3000f; s += 100f) if (Mathf.Repeat(s, 600f) > 20f) spots.Add(s);
            string log = "";
            for (int pass = 0; pass < 2; pass++)
            {
                log += (pass == 0 ? ZoneDressTools.RemoveAll() : ZoneDressTools.PreviewAll()) + " / ";
                Pose(r, spots[0], 0f); Render(r.cam, 320, 148, Path.Combine(dir, "_warm.png"));
                foreach (var s in spots) { Pose(r, s, 0.11f); Render(r.cam, 1278, 589, Path.Combine(dir, (pass == 0 ? "now_" : "dress_") + ((int)s).ToString("0000") + ".png")); }
            }
            ZoneDressTools.RemoveAll();
            return "꾸미기 비교 " + spots.Count + "곳 → " + dir + " : " + log;
        }

        // 배경 행성 비교(11/30): 행성마다 그 구간 가운데에서 러너 카메라 자리로 가까이(행성이 화면 60%쯤) + 러너 화면 한 장, 지금/표면 지도
        static string PlanetShots()
        {
            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../art/review_1130/planets")); Directory.CreateDirectory(dir);
            var r = Setup(12f); string log = "";
            var ps = ZoneDressTools.Planets();
            for (int pass = 0; pass < 2; pass++)
            {
                if (pass == 1) log += ZoneDressTools.PlanetsPreview(true) + " / ";
                Pose(r, 300f, 0f); Render(r.cam, 320, 148, Path.Combine(dir, "_warm.png"));
                foreach (var pr in ps)
                {
                    string nm = pr.sharedMaterial.name.Replace("_Tex", "");
                    int z = nm.Contains("_Z") ? nm[nm.IndexOf("_Z") + 2] - '0' : 0;
                    float s = z * 600f + 330f;
                    r.cam.fieldOfView = 60f; Pose(r, s, 0.11f);
                    Render(r.cam, 960, 443, Path.Combine(dir, (pass == 0 ? "now_" : "tex_") + nm + "_run.png"));
                    var b = pr.bounds; var cp = r.cam.transform.position; float dist = Vector3.Distance(cp, b.center);
                    r.cam.fieldOfView = Mathf.Clamp(2f * Mathf.Atan(b.extents.magnitude * 0.8f / dist) * Mathf.Rad2Deg, 2f, 60f);
                    r.cam.transform.rotation = Quaternion.LookRotation(b.center - cp, Vector3.up);
                    Render(r.cam, 600, 600, Path.Combine(dir, (pass == 0 ? "now_" : "tex_") + nm + ".png"));
                    if (pass == 0) log += nm + " " + b.size.magnitude.ToString("F0") + "m @" + dist.ToString("F0") + "m / ";
                }
            }
            r.cam.fieldOfView = 60f;
            ZoneDressTools.PlanetsPreview(false);
            return "행성 비교 " + ps.Count + " → " + dir + " : " + log;
        }

        // 얼음 벽 층 띠가 안 보여 확인(11/30): 2150m에서 (a) 지금 재질 복사본 그대로 (b) 바위 결 끔 + 층만 (c) 층 그림 텍스처 정보
        static string IceDebug()
        {
            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../art/review_1130/look/dbg")); Directory.CreateDirectory(dir);
            var r = Setup(12f); Pose(r, 2150f, 0f); Render(r.cam, 320, 148, Path.Combine(dir, "_warm.png"));
            ZoneDressTools.IceWallPreview(true);
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Scrun/Experiments/MapDress/Materials/SL_Ground_Z3_Ice_Wall.mat");
            var tex = mat.GetTexture("_DetailMap") as Texture2D;
            string info = "DetailMap " + (tex ? tex.name + " " + tex.format + " " + tex.width + "x" + tex.height + " srgb?" + GraphicsFormatUtility.IsSRGBFormat(tex.graphicsFormat) : "없음") + ", 지층 " + mat.GetFloat("_StrataStrength") + "/" + mat.GetFloat("_StrataScale") + ", 키워드 " + string.Join(",", mat.shaderKeywords);
            Pose(r, 2150f, 0.11f); Render(r.cam, 1278, 589, Path.Combine(dir, "ice_a.png"));
            mat.SetFloat("_RockStrength", 0f); mat.SetFloat("_RockNormalStrength", 0f); mat.SetFloat("_DetailStrength2", 0f);
            Render(r.cam, 1278, 589, Path.Combine(dir, "ice_b.png"));
            mat.SetFloat("_StrataStrength", 0f);
            Render(r.cam, 1278, 589, Path.Combine(dir, "ice_c.png"));
            ZoneDressTools.IceWallPreview(false);
            return info;
        }

        // Kit 메쉬가 몇 덩어리(서로 이어진 삼각형 무리)로 되어 있는지: 로켓에서 발사탑을 뗄 수 있는지 보려고(11/30)
        static string MeshParts(string asset)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Scrun/SpaceLoop/Kit/" + asset + "/" + asset + ".fbx");
            var mf = go.GetComponentInChildren<MeshFilter>(); var m = mf.sharedMesh;
            var v = m.vertices; var tri = m.triangles; int n = v.Length;
            // 같은 자리 꼭짓점 합치기(UV 이음매로 갈라진 것) 후 삼각형으로 이어진 무리
            var key = new System.Collections.Generic.Dictionary<Vector3Int, int>(); var rep = new int[n];
            for (int i = 0; i < n; i++) { var k = Vector3Int.RoundToInt(v[i] * 1000f); if (!key.TryGetValue(k, out int r0)) { key[k] = i; r0 = i; } rep[i] = r0; }
            var par = new int[n]; for (int i = 0; i < n; i++) par[i] = i;
            int F(int x) { while (par[x] != x) { par[x] = par[par[x]]; x = par[x]; } return x; }
            void U(int a, int b) { a = F(a); b = F(b); if (a != b) par[a] = b; }
            for (int i = 0; i < tri.Length; i += 3) { U(rep[tri[i]], rep[tri[i + 1]]); U(rep[tri[i]], rep[tri[i + 2]]); }
            var groups = new System.Collections.Generic.Dictionary<int, Bounds>(); var cnt = new System.Collections.Generic.Dictionary<int, int>();
            for (int i = 0; i < n; i++) { int g = F(rep[i]); if (!groups.ContainsKey(g)) { groups[g] = new Bounds(v[i], Vector3.zero); cnt[g] = 0; } var b = groups[g]; b.Encapsulate(v[i]); groups[g] = b; cnt[g]++; }
            var list = new System.Collections.Generic.List<(int g, Bounds b, int c)>(); foreach (var kv in groups) list.Add((kv.Key, kv.Value, cnt[kv.Key]));
            list.Sort((a, b) => b.c.CompareTo(a.c));
            string log = asset + " 꼭짓점 " + n + ", 덩어리 " + list.Count + ", 메쉬 경계 " + m.bounds.size.ToString("F2") + " : ";
            for (int i = 0; i < Mathf.Min(12, list.Count); i++) log += "[" + list[i].c + " 중심" + list[i].b.center.ToString("F2") + " 크기" + list[i].b.size.ToString("F2") + "] ";
            return log;
        }

        // 랜드마크 자리표시(11/30 상준 "랜드마크 에셋"): 만들 에셋 크기대로 주황 상자를 세워, 다가가는 달리는 화면 3장씩. 장면 저장 안 함
        //  상자: (이름, s, 옆 d(+오른쪽), 길 위 높이 h(아래 면), 길 방향 폭 w, 높이 hh, 옆 깊이 dd)
        static string LandmarkSpots()
        {
            QualitySettings.SetQualityLevel(0, true);
            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../art/review_1130/landmarks")); Directory.CreateDirectory(dir);
            var r = Setup(12f); var t = r.track;
            var cr = Object.FindAnyObjectByType<SpaceLoopCraters>(FindObjectsInactive.Include); if (cr) cr.Carve();
            var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit")); mat.SetColor("_BaseColor", new Color(1f, 0.45f, 0.1f));
            var edge = new Material(Shader.Find("Universal Render Pipeline/Unlit")); edge.SetColor("_BaseColor", new Color(1f, 0.85f, 0.2f));
            var boxes = new (string n, float s, float d, float h, float w, float hh, float dd)[] {
                ("L1_sky_station", 330f, -27f, -2f, 30f, 18f, 14f),
                ("L2_mars_overhang", 880f, -21f, 0f, 30f, 25f, 10f), ("L2_mars_overhang", 880f, -9f, 19f, 30f, 6f, 14f),
                ("L3_forest_tree", 1450f, -14f, 0f, 4f, 14f, 4f), ("L3_forest_tree", 1450f, -8f, 13f, 24f, 6f, 26f),
                ("L4_ice_wave", 2080f, -19f, 0f, 30f, 22f, 8f), ("L4_ice_wave", 2080f, -6f, 17f, 30f, 5f, 26f),
                ("L5_moon_telescope", 2660f, 110f, 0f, 6f, 25f, 6f), ("L5_moon_telescope", 2660f, 110f, 22f, 40f, 6f, 40f),
            };
            var made = new System.Collections.Generic.List<GameObject>();
            foreach (var b in boxes)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(go.GetComponent<Collider>());
                go.name = "Spot_" + b.n; go.GetComponent<MeshRenderer>().sharedMaterial = b.n.EndsWith("telescope") && b.h > 1f ? edge : mat;
                var fwd = t.GetForward(b.s); var p = t.GetPoint(b.s) + t.GetRight(b.s) * b.d;
                int z = Mathf.Clamp((int)(b.s / 600f), 0, 4); if (b.h <= 0.01f && BoundaryTunnelTools.GroundY(z, p, out float gy)) p.y = gy;
                go.transform.SetPositionAndRotation(p + Vector3.up * (b.h + b.hh / 2f), Quaternion.LookRotation(fwd, Vector3.up));
                go.transform.localScale = new Vector3(b.dd, b.hh, b.w);
                made.Add(go);
            }
            var shots = new (string n, float s)[] { ("L1_sky_station", 250f), ("L1_sky_station", 300f), ("L2_mars_overhang", 790f), ("L2_mars_overhang", 850f), ("L3_forest_tree", 1380f), ("L3_forest_tree", 1430f),
                ("L4_ice_wave", 2000f), ("L4_ice_wave", 2055f), ("L5_moon_telescope", 2560f), ("L5_moon_telescope", 2630f) };
            Pose(r, 250f, 0f); Render(r.cam, 320, 148, Path.Combine(dir, "_warm.png"));
            foreach (var sh in shots) { Pose(r, sh.s, 0.11f); Render(r.cam, 960, 443, Path.Combine(dir, sh.n + "_" + ((int)sh.s).ToString("0000") + ".png")); }
            foreach (var go in made) Object.DestroyImmediate(go);
            if (cr) cr.Restore();
            return "랜드마크 자리 " + shots.Length + "장 → " + dir;
        }

        // 저장된 장면의 움직임 그대로(다시 만들지 않고) 몇 장: 달 이륙·화성 착륙·얼음 무너짐 한가운데
        static string MoverSavedCheck()
        {
            QualitySettings.SetQualityLevel(0, true);
            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../art/review_1130/movers_saved")); Directory.CreateDirectory(dir);
            var movers = Object.FindObjectsByType<SpaceLoopMover>(FindObjectsInactive.Include);
            var r = Setup(12f); float fps = 12f, v = 12f / 3.6f * r.runner.WorldScale; string log = "저장된 움직임 " + movers.Length + "개 / ";
            var shots = new (string n, float s0, float sec)[] { ("mars", 690f, 4f), ("ice", 2150f, 7.5f), ("moon", 2490f, 11f) };
            foreach (var c in shots)
            {
                foreach (var m in movers) { m.ResetMover(); if (m.kind == SpaceLoopMover.Kind.Loop) m.Tick(45f, c.s0); }
                Pose(r, c.s0, 0f); Render(r.cam, 320, 148, Path.Combine(dir, "_warm.png"));
                int n = Mathf.CeilToInt(c.sec * fps);
                for (int i = 0; i < n; i++) { float s = c.s0 + v * i / fps, dt = i == 0 ? 0f : 1f / fps; Pose(r, s, dt); foreach (var m in movers) if (m && m.gameObject.activeInHierarchy) m.Tick(dt, s); }
                Render(r.cam, 960, 443, Path.Combine(dir, c.n + ".png"));
            }
            return log;
        }

        // 움직이는 연출 장면별 짧은 영상(11/30): 러너가 12 km/h × 배율로 달리며 초당 12장, 움직이는 것은 Tick을 직접 부름
        //  → art/review_1130/movers/<장면>/f_####.png (크레이터도 실행처럼 파서)
        static string MoverClips()
        {
            QualitySettings.SetQualityLevel(0, true);
            string log = ZoneDressTools.BuildMovers() + " / ";
            var cr = Object.FindAnyObjectByType<SpaceLoopCraters>(FindObjectsInactive.Include); if (cr) cr.Carve();
            var r = Setup(12f); float fps = 12f, v = 12f / 3.6f * r.runner.WorldScale;
            var clips = new (string n, float s0, float sec)[] {
                ("0_cloud_drones", 80f, 12f), ("0_cloud_airship", 215f, 8f), ("1_mars_landing", 690f, 11f), ("2_forest_jelly", 1460f, 12f),
                ("3_ice_rover", 2060f, 8f), ("3_ice_calving", 2150f, 12f), ("4_moon_launch", 2490f, 20f), ("4_moon_lander", 2830f, 12f) };
            var only = Env("BT_CLIPS", "");
            foreach (var c in clips)
            {
                if (only.Length > 0 && !only.Contains(c.n)) continue;
                var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../art/review_1130/movers", c.n)); Directory.CreateDirectory(dir);
                foreach (var f in Directory.GetFiles(dir, "f_*.png")) File.Delete(f);
                var movers = Object.FindObjectsByType<SpaceLoopMover>(FindObjectsInactive.Include);
                foreach (var m in movers) { m.ResetMover(); if (m.kind == SpaceLoopMover.Kind.Loop) m.Tick(45f, c.s0); }   // 왕복하는 것은 45초 앞서 돌려 둠(경로 가운데쯤)
                Pose(r, c.s0, 0f); Render(r.cam, 320, 148, Path.Combine(dir, "_warm.png"));
                int n = Mathf.CeilToInt(c.sec * fps);
                for (int i = 0; i < n; i++)
                {
                    float s = c.s0 + v * i / fps, dt = i == 0 ? 0f : 1f / fps;
                    Pose(r, s, dt);
                    foreach (var m in movers) if (m && m.gameObject.activeInHierarchy) m.Tick(dt, s);
                    Render(r.cam, 960, 443, Path.Combine(dir, "f_" + i.ToString("0000") + ".png"));
                }
                log += c.n + " " + n + "장 / ";
            }
            if (cr) cr.Restore();
            return log;
        }

        // 크레이터 2차 비교(11/30 "달리는 화면에서 더 잘 보이게"): 저장된 크레이터(파서) / 새로 정한 크레이터(파서), 2460–2940m 60m마다, 폰 품질
        static string Craters2()
        {
            QualitySettings.SetQualityLevel(0, true);
            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../art/review_1130/craters2")); Directory.CreateDirectory(dir);
            var r = Setup(12f); string log = "";
            var g = GameObject.Find("Zone_Z4_Moon"); var gr = g ? g.transform.Find("SL_Ground")?.GetComponent<Renderer>() : null;
            if (gr) log += "달 땅 그림자 드리움 " + gr.shadowCastingMode + " 받음 " + gr.receiveShadows + " / ";
            var spots = new System.Collections.Generic.List<float>(); var sl = Env("BT_SPOTS", ""); if (sl.Length > 0) foreach (var t in sl.Split(',')) spots.Add(float.Parse(t)); else for (float s = 2460f; s < 2960f; s += 60f) spots.Add(s);
            for (int pass = 0; pass < 2; pass++)
            {
                var cr = Object.FindAnyObjectByType<SpaceLoopCraters>(FindObjectsInactive.Include);
                if (pass == 0) { if (cr) cr.Carve(); log += "저장된 크레이터 " + (cr ? cr.craters.Count : 0) + " / "; }
                else { if (cr) cr.Restore(); log += ZoneDressTools.BuildCraters(true) + " / "; }
                Pose(r, spots[0], 0f); Render(r.cam, 320, 148, Path.Combine(dir, "_warm.png"));
                foreach (var s in spots) { Pose(r, s, 0.11f); Render(r.cam, 1278, 589, Path.Combine(dir, (pass == 0 ? "old_" : "new_") + ((int)s).ToString("0000") + ".png")); }
            }
            var c2 = Object.FindAnyObjectByType<SpaceLoopCraters>(FindObjectsInactive.Include); if (c2) c2.Restore();
            return log;
        }

        // 크레이터가 안 보여 확인(11/30): 2550m 길 위 높은 곳에서 오른쪽·왼쪽 비스듬히 내려다보기, 파기 전/후
        static string CraterDebug()
        {
            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../art/review_1130/look/dbg")); Directory.CreateDirectory(dir);
            var r = Setup(12f); Pose(r, 2550f, 0f);
            var t = r.track; float s0 = 2560f; var c = t.GetPoint(s0); var right = t.GetRight(s0); var fwd = t.GetForward(s0);
            var views = new (string n, Vector3 pos, Vector3 at)[] {
                ("right", c + Vector3.up * 30f - fwd * 20f, c + right * 35f + fwd * 10f),
                ("left", c + Vector3.up * 30f - fwd * 20f, c - right * 30f + fwd * 0f),
            };
            r.cam.fieldOfView = 60f; string log = "";
            for (int pass = 0; pass < 2; pass++)
            {
                if (pass == 1) log += ZoneDressTools.BuildCraters(true);   // 달 땅 재질은 11/30 저장됨
                Render(r.cam, 320, 148, Path.Combine(dir, "_warm.png"));
                foreach (var v in views) { r.cam.transform.SetPositionAndRotation(v.pos, Quaternion.LookRotation(v.at - v.pos, Vector3.up)); Render(r.cam, 960, 540, Path.Combine(dir, (pass == 0 ? "a_" : "b_") + v.n + ".png")); }
            }
            var cr = Object.FindAnyObjectByType<SpaceLoopCraters>(FindObjectsInactive.Include); if (cr) cr.Restore();
            return log;
        }

        // 얼음 벽·달 크레이터 비교(11/30): 저장된 장면 그대로 / + 얼음 벽 재질(복사본) + 크레이터(파서) → art/review_1130/look/{now,look}_s.png
        static string LookShots()
        {
            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../art/review_1130/look")); Directory.CreateDirectory(dir);
            var r = Setup(12f);
            var spots = new System.Collections.Generic.List<float>();
            var list = Env("BT_SPOTS", "1850,1950,2050,2150,2250,2350,2450,2550,2650,2750,2850,2950");
            foreach (var t in list.Split(',')) spots.Add(float.Parse(t));
            string log = "";
            for (int pass = 0; pass < 2; pass++)
            {
                if (pass == 1) log += ZoneDressTools.IceWallPreview(true) + " / " + ZoneDressTools.MoonGroundPreview(true) + " / " + ZoneDressTools.BuildCraters(true) + " / ";
                Pose(r, spots[0], 0f); Render(r.cam, 320, 148, Path.Combine(dir, "_warm.png"));
                foreach (var s in spots) { Pose(r, s, 0.11f); Render(r.cam, 1278, 589, Path.Combine(dir, (pass == 0 ? "now_" : "look_") + ((int)s).ToString("0000") + ".png")); }
            }
            var cr = Object.FindAnyObjectByType<SpaceLoopCraters>(FindObjectsInactive.Include); if (cr) cr.Restore();
            ZoneDressTools.IceWallPreview(false); ZoneDressTools.MoonGroundPreview(false);
            return "얼음 벽·크레이터 비교 " + spots.Count + "곳 → " + dir + " : " + log;
        }

        // 구간 땅 높이 단면(11/30 배경 꾸미기 자리 찾기): s마다 옆 거리 d(−150…+250, 10m)에서 땅 높이 − 길 높이. '.' = 땅 없음, '~' = 물 아래
        static string Profile()
        {
            var track = Object.FindAnyObjectByType<SplineTrack>(); float lap = track.LapLength;
            var water = new System.Collections.Generic.List<Bounds>();
            foreach (var mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
                if (mr.sharedMaterial && mr.sharedMaterial.name.Contains("Water")) water.Add(mr.bounds);
            var sb = new System.Text.StringBuilder("\n물 " + water.Count + "개: ");
            foreach (var b in water) sb.Append("y" + b.max.y.ToString("F1") + " 크기" + b.size.ToString("F0") + " ");
            sb.Append("\nd: "); for (int d = -150; d <= 250; d += 10) sb.Append(d.ToString().PadLeft(5));
            for (float s = 0; s < lap; s += 50f)
            {
                int zone = Mathf.Clamp((int)(s / (lap / 5f)), 0, 4);
                var c = track.GetPoint(s); var right = track.GetRight(s);
                sb.Append("\n" + ((int)s).ToString().PadLeft(4) + " Z" + zone + " ");
                for (int d = -150; d <= 250; d += 10)
                {
                    var p = c + right * d;
                    bool wet = false; foreach (var b in water) if (p.x > b.min.x && p.x < b.max.x && p.z > b.min.z && p.z < b.max.z) { wet = true; break; }
                    if (!BoundaryTunnelTools.GroundY(zone, p, out float gy)) { sb.Append("    ."); continue; }
                    float dh = gy - c.y;
                    string v = (wet && dh < 0 ? "~" : "") + Mathf.RoundToInt(dh);
                    sb.Append(v.PadLeft(5));
                }
            }
            return sb.ToString();
        }

        // 품질 단계를 바꾸면 끝날 때 ProjectSettings/QualitySettings.asset에 저장됨(11/30: m_CurrentQuality 1→0, URP가 Mobile 단계 antiAliasing 0→4로 씀).
        // 바꾸기 전 값으로 되돌림
        static void KeepQuality(System.Action body)
        {
            int prev = QualitySettings.GetQualityLevel();
            var qs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0];
            var so = new SerializedObject(qs); var arr = so.FindProperty("m_QualitySettings");
            var aa = new int[arr.arraySize]; for (int i = 0; i < aa.Length; i++) aa[i] = arr.GetArrayElementAtIndex(i).FindPropertyRelative("antiAliasing").intValue;
            try { body(); }
            finally
            {
                QualitySettings.SetQualityLevel(prev, false);
                so.Update(); arr = so.FindProperty("m_QualitySettings");
                for (int i = 0; i < aa.Length && i < arr.arraySize; i++) arr.GetArrayElementAtIndex(i).FindPropertyRelative("antiAliasing").intValue = aa[i];
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        // 맵 한 바퀴 찍기(11/30 상준 "에셋·배경 꾸미기·해상도 개선" 진단): 저장된 장면 그대로, 품질 단계(BT_Q 0=Mobile 1=PC), 크기(BT_W×BT_H), 간격(BT_STEP m) 또는 지점(BT_SPOTS)
        //  → art/<BT_OUT>/lap_<s>.png
        static string Lap()
        {
            int q = int.Parse(Env("BT_Q", "0")); QualitySettings.SetQualityLevel(q, true);
            int w = int.Parse(Env("BT_W", "1278")), h = int.Parse(Env("BT_H", "589"));
            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../art", Env("BT_OUT", "review_1130/lap"))); Directory.CreateDirectory(dir);
            var r = Setup(12f);
            var spots = new System.Collections.Generic.List<float>();
            var list = Env("BT_SPOTS", "");
            if (list.Length > 0) foreach (var t in list.Split(',')) spots.Add(float.Parse(t));
            else { float step = float.Parse(Env("BT_STEP", "100")); for (float s = 0; s < r.track.LapLength; s += step) spots.Add(s); }
            Pose(r, spots[0], 0f); Render(r.cam, 320, 148, Path.Combine(dir, "_warm.png"));
            foreach (var s in spots) { Pose(r, s, 0.11f); Render(r.cam, w, h, Path.Combine(dir, "lap_" + ((int)s).ToString("0000") + ".png")); }
            return "한 바퀴 " + spots.Count + "장 품질 " + QualitySettings.names[q] + " " + w + "×" + h + " → " + dir;
        }

        // 화질 비교(11/30): 아이폰 15 가로 2556×1179 기준. 지금 = Mobile 단계(렌더 배율 0.8 → 작게 그려 파이썬에서 늘림, 비등방 필터 텍스처별(길은 꺼짐), 그림자 1024 한 단·딱딱)
        //  고친 것 = 배율 1.0, 비등방 필터 강제, 그림자 2048 두 단·부드럽게. URP 에셋은 메모리 복제본만 바꾸고 끝나면 되돌림(파일 안 바뀜)
        static string ResCompare()
        {
            QualitySettings.SetQualityLevel(0, true);
            int w = 2556, h = 1179;
            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../art/review_1130/res")); Directory.CreateDirectory(dir);
            var r = Setup(12f);
            var spots = new System.Collections.Generic.List<float>();
            foreach (var t in Env("BT_SPOTS", "150,700,1450,2000,2650").Split(',')) spots.Add(float.Parse(t));
            var orig = QualitySettings.renderPipeline; var origAniso = QualitySettings.anisotropicFiltering;
            string log = "";
            try
            {
                for (int pass = 0; pass < 2; pass++)
                {
                    if (pass == 1)
                    {
                        var clone = Object.Instantiate(orig);
                        var so = new SerializedObject(clone);
                        so.FindProperty("m_MainLightShadowmapResolution").intValue = 2048;
                        so.FindProperty("m_ShadowCascadeCount").intValue = 2;
                        so.FindProperty("m_SoftShadowsSupported").boolValue = true;
                        so.ApplyModifiedPropertiesWithoutUndo();
                        QualitySettings.renderPipeline = clone;
                        QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
                    }
                    float k = pass == 0 ? 0.8f : 1f;
                    Pose(r, spots[0], 0f); Render(r.cam, 320, 148, Path.Combine(dir, "_warm.png"));
                    foreach (var s in spots) { Pose(r, s, 0.11f); Render(r.cam, Mathf.RoundToInt(w * k), Mathf.RoundToInt(h * k), Path.Combine(dir, (pass == 0 ? "now_" : "fix_") + ((int)s).ToString("0000") + ".png")); }
                }
                log = "화질 비교 " + spots.Count + "곳 → " + dir;
            }
            finally { QualitySettings.renderPipeline = orig; QualitySettings.anisotropicFiltering = origAniso; }
            return log;
        }

        // 저장된 장면을 그대로 열어(미리보기·빼기 없이) 경계마다 몇 곳 찍기: 저장 뒤 링·꾸미기가 실제로 나오는지
        static string VerifySaved()
        {
            var dir = OutDir("saved", "still"); var r = Setup(12f);
            float[] rel = { -60f, -20f, -8f, 15f };
            string log = "";
            foreach (var sp in BoundaryTunnelTools.Specs)
            {
                var root = GameObject.Find("Boundary_" + sp.name);
                var tun = root ? root.GetComponent<SpaceLoopBoundaryTunnel>() : null;
                var fx = root ? root.GetComponentInChildren<SpaceLoopBandFx>() : null;
                log += sp.name + ": 뿌리 " + (root ? "있음" : "없음") + ", 링 " + (tun ? tun.ringCount + "개 " + tun.DrawCalls + "번" : "-") + ", 구름 덩이 " + (fx ? fx.puffs.Count.ToString() : "-") + " / ";
                Pose(r, sp.at + rel[0], 0f); Render(r.cam, 320, 148, Path.Combine(dir, "_warm.png"));
                foreach (var d in rel) { Pose(r, sp.at + d, 0.11f); Render(r.cam, 960, 443, Path.Combine(dir, sp.name + "_" + (d >= 0 ? "p" : "m") + Mathf.Abs(d).ToString("000") + ".png")); }
            }
            var atmo = Object.FindAnyObjectByType<SpaceLoopAtmosphere>();
            if (atmo && atmo.edges != null) foreach (var e in atmo.edges) log += "하늘 구간" + e.zone + " " + e.center + "±" + e.half + " / ";
            return "저장 장면 확인 → " + dir + " : " + log;
        }

        // 600m 방향 비교(11/28): 링 터널(저장된 그대로) / 지금(터널 뺌) / 안 A(섞임 띠 + 열린 문). 400–650m
        static string Plans(bool video)
        {
            var dir = OutDir("plans", video ? "video" : "still"); var r = Setup(12f);
            float[] spots = { 400f, 450f, 500f, 550f, 580f, 600f, 620f, 650f };
            float v = 12f / 3.6f * r.runner.WorldScale; int n = Mathf.CeilToInt(250f / v * Fps);
            string[] tags = { "tunnel", "now", "planA" };
            string log = "";
            for (int pass = 0; pass < 3; pass++)
            {
                // 장면에 저장된 600m 터널은 v1(재질 칸 이름이 바뀌어 v2 코드에서는 링을 안 만듦) → 비교에는 v2 터널을 다시 넣음
                if (pass == 0) log += BoundaryTunnelTools.Preview("0600") + " / ";
                if (pass == 1) log += BoundaryTunnelTools.Remove("0600") + " / ";
                if (pass == 2) log += BoundaryTunnelTools.PreviewA() + " / ";
                r.an.Play("Run", 0, 0f); r.an.Update(0f);
                Pose(r, 400f, 0f); Render(r.cam, 320, 148, Path.Combine(dir, "_warm.png"));
                if (!video)
                    foreach (var s in spots) { Pose(r, s, 0.11f); Render(r.cam, 960, 443, Path.Combine(dir, tags[pass] + "_" + ((int)s).ToString("0000") + ".png")); }
                else
                    for (int i = 0; i < n; i++) { Pose(r, 400f + v * i / Fps, i == 0 ? 0f : 1f / Fps); Render(r.cam, 960, 443, Path.Combine(dir, tags[pass] + "_" + i.ToString("0000") + ".png")); }
            }
            BoundaryTunnelTools.RemoveA();
            return "600m 방향 비교 " + (video ? n + "장 × 3" : spots.Length + "곳 × 3") + " → " + dir + " : " + log;
        }

        static string Video(BoundaryTunnelTools.Spec sp, float before, float after, float kmh)
        {
            var dir = OutDir(sp.name, "video"); var r = Setup(kmh);
            float v = kmh / 3.6f * r.runner.WorldScale;         // 맵 위 속도(세계 배율 포함)
            float s0 = sp.at - before;
            int n = Mathf.CeilToInt((before + after) / v * Fps);
            for (int pass = 0; pass < 2; pass++)
            {
                if (pass == 0) BoundaryTunnelTools.Remove(sp.name); else BoundaryTunnelTools.Preview(sp.name);
                r.an.Play("Run", 0, 0f); r.an.Update(0f);
                Pose(r, s0, 0f); Render(r.cam, 320, 148, Path.Combine(dir, "_warm.png"));
                for (int i = 0; i < n; i++)
                {
                    Pose(r, s0 + v * i / Fps, i == 0 ? 0f : 1f / Fps);
                    Render(r.cam, 960, 443, Path.Combine(dir, (pass == 0 ? "now" : "tunnel") + "_" + i.ToString("0000") + ".png"));
                }
            }
            BoundaryTunnelTools.Remove(sp.name);
            return sp.name + "m 영상 " + n + " × 2 (" + (sp.at - before) + "–" + (sp.at + after) + "m, 실제 " + kmh + " km/h × 배율 " + r.runner.WorldScale + ") → " + dir;
        }

        static void Render(Camera c, int w, int h, string path)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var old = c.targetTexture; c.targetTexture = rt; c.Render(); c.targetTexture = old;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply(); RenderTexture.active = null;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex); rt.Release(); Object.DestroyImmediate(rt);
        }
    }
}
