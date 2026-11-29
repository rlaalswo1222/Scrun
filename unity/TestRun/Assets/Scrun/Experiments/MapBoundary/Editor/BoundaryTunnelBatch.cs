using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Scrun.Experiments.EditorTools
{
    // 경계 터널을 지금 / 터널 + 꾸미기 두 판으로 찍음(11/28 상준 "영상이나 화면으로 비교"). 에디터를 띄우지 않고 배치로:
    // BT_MODE=save600|still|video BT_NAMES=1200,1800 … Unity -batchmode -projectPath … -executeMethod Scrun.Experiments.EditorTools.BoundaryTunnelBatch.Run -quit
    // 재생 대신 장면마다 러너를 옮기고(맵 위 거리), 달리기 동작을 Animator.Update로 진행, 스킨 메쉬를 구워 그림(배치에서는 스킨 메쉬가 안 그려짐).
    // 카메라는 FollowCamera와 같은 계산(부드럽게 따라가기는 뺌). save600만 장면을 저장하고, still·video는 찍은 뒤 그 경계를 빼고 저장하지 않음
    public static class BoundaryTunnelBatch
    {
        const float Fps = 24f;

        static string Env(string k, string d) => System.Environment.GetEnvironmentVariable(k) ?? d;

        public static void Run()
        {
            var mode = Env("BT_MODE", "still");
            EditorSceneManager.OpenScene("Assets/Scrun/Scenes/SpaceLoop.unity");
            if (mode == "save600") { Debug.Log("[경계 배치] " + BoundaryTunnelTools.ApplyAndSave(new[] { "0600" })); return; }
            if (mode == "savehybrid") { Debug.Log("[경계 배치] " + BoundaryTunnelTools.ApplyHybridAndSave(Env("BT_NAMES", "0000,0600,1200,1800,2400").Split(','))); return; }
            if (mode == "verify") { Debug.Log("[경계 배치] " + VerifySaved()); return; }
            if (mode == "saveall") { Debug.Log("[경계 배치] " + BoundaryTunnelTools.ApplyAndSave(new[] { "0000", "0600", "1200", "1800", "2400" })); return; }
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
            BoundaryTunnelTools.PreviewA();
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
            for (float y = 0.95f; y > 0.3f; y -= 0.1f)
                for (float x = 0.03f; x < 0.45f; x += 0.06f)
                {
                    var ray = r.cam.ViewportPointToRay(new Vector3(x, y, 0f));
                    if (!Physics.Raycast(ray, out var hit, 5000f)) { log += "\n(" + x.ToString("F2") + "," + y.ToString("F2") + ") 하늘"; continue; }
                    var t = hit.collider.transform; string path = t.name; for (var p = t.parent; p; p = p.parent) path = p.name + "/" + path;
                    var mr = hit.collider.GetComponent<MeshRenderer>();
                    string key = path + " [" + (mr && mr.sharedMaterial ? mr.sharedMaterial.name + " / " + mr.sharedMaterial.shader.name : "?") + "] 크기 " + mr.bounds.size.ToString("F0") + " 중심 " + mr.bounds.center.ToString("F0");
                    log += "\n(" + x.ToString("F2") + "," + y.ToString("F2") + ") " + hit.distance.ToString("F0") + "m " + key;
                }
            foreach (var c in added) Object.DestroyImmediate(c);
            BoundaryTunnelTools.RemoveA();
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
