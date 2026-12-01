using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Scrun.Experiments.EditorTools
{
    // 뜬 물체 바로잡기(12/01 상준 "나무나 오두막이 공중에 떠 있는데 왜이래"). MapAuditTools로 재고 고침:
    //  ① 뜬 것(바닥 어디도 안 닿음): 받침 면까지 내림(바닥 30%가 닿을 만큼, 가장 낮은 점보다 1m 넘게는 안 내림) + 조금 묻음. 물은 받침으로 안 침
    //  ② 얼음 크레바스 자리(1800–2425m 오른쪽 6–24m)에 놓여 골 위에 뜬 것: 건너편 눈밭(가장자리 + 2.5–5.5m)으로 옮겨 땅에 세움
    //  ③ 바위섬 위 물체가 바위 옆 물 위에 뜬 것(바위 모델 기준점이 가운데와 어긋남): 가까운 바위 윗면의 평평한 곳으로 옮겨 얹음
    //  하늘 구간(구름 위 세계)과 움직이는 것·일부러 뜬 것은 건드리지 않음
    public static class GroundFixTools
    {
        public class Fix { public MapAuditTools.Item before, after; public string how; }
        static readonly List<(Transform t, Vector3 pos)> moved = new List<(Transform, Vector3)>();

        // 묻는 깊이: 땅이면 크기에 따라 0.08–0.3m, 다른 물체(발판·바위) 위면 0.05m
        static float Sink(MapAuditTools.Item it) => it.support.StartsWith("SL_") ? Mathf.Clamp(0.03f * it.height, 0.08f, 0.3f) : 0.05f;

        static float Hash(string s) { unchecked { int h = 17; foreach (var ch in s) h = h * 31 + ch; return (h & 0xffff) / 65535f; } }

        public static List<Fix> Preview(out string log)
        {
            Remove();
            var fixes = new List<Fix>(); int skippedWater = 0; var track = Object.FindAnyObjectByType<SplineTrack>(FindObjectsInactive.Include);
            using (var ses = new MapAuditTools.Session())
            {
                ses.noWater = true;
                foreach (var go in ses.kits)
                {
                    var it = ses.Measure(go); if (it == null || it.intended) continue;
                    if (it.path.StartsWith("Zone_Z0_") || it.path.Contains("/Movers_")) continue;
                    var note = MapAuditTools.Classify(it);
                    // ③ 바위섬 위 물체가 물 위에 뜬 것: 바위 모델의 기준점이 바위 가운데와 어긋나 "위에 얹기"가 바위 옆 허공에 놓았음 → 가까운 바위 윗면 평평한 곳으로
                    ses.noWater = false; var wet = ses.Measure(go); ses.noWater = true;
                    if (wet != null && wet.minGap > 0.3f && wet.support.StartsWith("SL_Lake"))
                    {
                        GameObject rock = null; float rd = 15f;
                        foreach (var k in ses.kits)
                        {
                            if (k == go || !k.name.Contains("rock")) continue;
                            var krs = k.GetComponentsInChildren<Renderer>(); if (krs.Length == 0) continue;
                            var kb = krs[0].bounds; foreach (var x in krs) kb.Encapsulate(x.bounds);
                            float dd = Vector2.Distance(new Vector2(kb.center.x, kb.center.z), new Vector2(it.bottom.x, it.bottom.z));
                            if (dd < rd && kb.max.y < it.bottom.y + 1f) { rd = dd; rock = k; }
                        }
                        var fxw = new Fix { before = wet };
                        if (rock && ses.TopOf(rock, out var top))
                        {
                            moved.Add((go.transform, go.transform.position));
                            go.transform.position += new Vector3(top.x - it.bottom.x, 0f, top.z - it.bottom.z);
                            var m2 = ses.Measure(go);
                            go.transform.position -= Vector3.up * (Mathf.Min(m2.p30, m2.minGap + 0.3f) + 0.05f);
                            fxw.how = "물 위 → 바위섬(" + rock.name + ") 윗면으로 옮김 " + rd.ToString("0.0") + "m";
                            Physics.SyncTransforms(); ses.noWater = false; fxw.after = ses.Measure(go); ses.noWater = true; fxw.after.note = MapAuditTools.Classify(fxw.after);
                        }
                        else
                        {
                            string near = "";
                            foreach (var k in ses.kits)
                            {
                                if (k == go) continue; var krs = k.GetComponentsInChildren<Renderer>(); if (krs.Length == 0) continue;
                                var kb = krs[0].bounds; foreach (var x in krs) kb.Encapsulate(x.bounds);
                                float dd = Vector2.Distance(new Vector2(kb.center.x, kb.center.z), new Vector2(it.bottom.x, it.bottom.z));
                                if (dd < 30f)
                                {
                                    near += k.name + "(" + dd.ToString("0") + "m, 꼭대기 " + (kb.max.y - it.bottom.y).ToString("+0.0;-0.0") + " 바닥 " + (kb.min.y - it.bottom.y).ToString("+0.0;-0.0") + " [";
                                    foreach (var x in krs) near += x.name + ":" + x.GetType().Name + (x.enabled ? "" : "꺼짐") + (x.gameObject.activeInHierarchy ? "" : "숨김") + (x.GetComponent<Collider>() ? "충돌" : "충돌없음") + " q" + (x.sharedMaterial ? x.sharedMaterial.renderQueue : -1) + " 재질 " + (x.sharedMaterial ? x.sharedMaterial.name : "-") + " 받침제외 " + MapAuditTools.NonSupport(x) + " 움직임 " + (bool)x.GetComponentInParent<SpaceLoopMover>() + " 메쉬 " + (bool)(x.GetComponent<MeshFilter>() && x.GetComponent<MeshFilter>().sharedMesh) + " ";
                                    near += "]) ";
                                }
                            }
                            fxw.how = "물 위에 떴는데 받칠 바위 없음(그대로) 근처: " + near;
                        }
                        fixes.Add(fxw); continue;
                    }
                    bool crev = it.s > 1800f && it.s < 2425f && it.d > 6f && it.d < 24f && (it.under > 0.4f || it.medGap > 2.5f || it.voidFrac > 0.3f);
                    var fx = new Fix { before = it };
                    if (crev)
                    {
                        // 건너편 가장자리 찾기: 길 오른쪽으로 땅 높이를 따라가다 골(−5m 아래)을 지난 뒤 다시 땅(−0.8m 위)
                        float s = Mathf.Repeat(it.s, track.LapLength); var rp = track.GetPoint(s); var rr = track.GetRight(s); bool deep = false; float lip = -1f;
                        for (float d = 6f; d < 60f; d += 0.5f)
                        {
                            if (!ses.Support(rp + rr * d + Vector3.up * 2f, null, out float gy, out _)) continue;
                            float z = gy - rp.y; if (z < -5f) deep = true; else if (deep && z > -0.8f) { lip = d; break; }
                        }
                        if (lip < 0f) { fx.how = "크레바스 건너편 못 찾음(그대로)"; fixes.Add(fx); continue; }
                        float td = lip + 3.5f + 3f * Hash(go.name + it.s);   // 가장자리 비탈을 피해 조금 더 안쪽
                        var target = rp + rr * td;
                        moved.Add((go.transform, go.transform.position));
                        go.transform.position += new Vector3(target.x - it.bottom.x, 0f, target.z - it.bottom.z);
                        Physics.SyncTransforms();
                        var m = ses.Measure(go);
                        go.transform.position -= Vector3.up * (Mathf.Min(m.p30, m.minGap + 0.3f) + Sink(m));
                        fx.how = "크레바스 위 → 건너편 " + td.ToString("0.0") + "m로 옮김";
                    }
                    else if (note == "뜸" && it.minGap < 12f && it.support.Contains("rock") && !it.support.StartsWith("SL_"))
                    {
                        // 바위 위에 얹힌 것(바위섬 나무·버섯·오두막): 바위 봉우리 끝에 걸쳐 내리기만 하면 한쪽만 닿음 → 바위 윗면 평평한 곳으로 옮겨 얹음
                        GameObject rock = null; float rd = 20f;
                        foreach (var k in ses.kits)
                        {
                            if (k == go || !k.name.Contains("rock")) continue;
                            var krs = k.GetComponentsInChildren<Renderer>(); if (krs.Length == 0) continue;
                            var kb = krs[0].bounds; foreach (var x in krs) kb.Encapsulate(x.bounds);
                            float dd = Vector2.Distance(new Vector2(kb.center.x, kb.center.z), new Vector2(it.bottom.x, it.bottom.z));
                            if (dd < rd && kb.max.y < it.bottom.y + 1f) { rd = dd; rock = k; }
                        }
                        if (!rock || !ses.TopOf(rock, out var top)) { fx.how = "바위 위인데 바위 윗면 못 찾음(그대로)"; fixes.Add(fx); continue; }
                        moved.Add((go.transform, go.transform.position));
                        go.transform.position += new Vector3(top.x - it.bottom.x, 0f, top.z - it.bottom.z);
                        var m3 = ses.Measure(go);
                        go.transform.position -= Vector3.up * (Mathf.Min(m3.p30, m3.minGap + 0.3f) + 0.05f);
                        fx.how = "바위(" + rock.name + ") 윗면 평평한 곳으로 옮겨 얹음";
                    }
                    else if (note == "반쯤 뜸" && it.height < 12f && it.support.StartsWith("SL_") && Mathf.Min(it.p30, it.minGap + 0.3f) > 0.15f)
                    {
                        // 바닥 한두 점만 닿고 대부분 뜬 작은 물체(달 바위 등): 거대 바위 기둥·비탈에 박힌 것은 빼고
                        float drop = Mathf.Min(it.p30, it.minGap + 0.3f) + Sink(it);
                        moved.Add((go.transform, go.transform.position));
                        go.transform.position -= Vector3.up * drop;
                        fx.how = drop.ToString("0.00") + "m 내림(반쯤 뜸, 받침 " + it.support + ")";
                    }
                    else if (note == "뜸" && it.minGap < 12f)
                    {
                        if (it.minGap > 50f) { skippedWater++; fx.how = "아래가 물뿐(그대로)"; fixes.Add(fx); continue; }
                        float drop = Mathf.Min(it.p30, it.minGap + 0.3f) + Sink(it);
                        moved.Add((go.transform, go.transform.position));
                        go.transform.position -= Vector3.up * drop;
                        fx.how = drop.ToString("0.00") + "m 내림(받침 " + it.support + ")";
                    }
                    else continue;
                    Physics.SyncTransforms();
                    fx.after = ses.Measure(go); fx.after.note = MapAuditTools.Classify(fx.after);
                    fixes.Add(fx);
                }
            }
            int ok = 0; foreach (var f in fixes) if (f.after != null && f.after.note != "뜸") ok++;
            log = "고친 것 " + moved.Count + "개(다시 재서 안 뜬 것 " + ok + "), 그대로 둔 것 " + (fixes.Count - moved.Count);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            return fixes;
        }

        public static string DebugRock(string name)
        {
            GameObject go = null; foreach (var tr in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include)) if (tr.name == name) { go = tr.gameObject; break; }
            if (!go) return "없음 " + name;
            var root = go.transform; while (root.parent) root = root.parent; bool was = root.gameObject.activeSelf; root.gameObject.SetActive(true);
            string log = name + " 활성 " + go.activeInHierarchy + " ";
            foreach (var mr in go.GetComponentsInChildren<MeshRenderer>())
            {
                var mf = mr.GetComponent<MeshFilter>(); var mc = mr.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh;
                Physics.SyncTransforms();
                var b = mr.bounds;
                log += mr.name + " 메쉬 " + mf.sharedMesh.name + " 꼭짓점 " + mf.sharedMesh.vertexCount + " 읽기 " + mf.sharedMesh.isReadable + " 충돌 크기 " + mc.bounds.size.ToString("F1") + " 그림 크기 " + b.size.ToString("F1") + " 축척 " + mr.transform.lossyScale.ToString("F2");
                bool hit = mc.Raycast(new Ray(b.center + Vector3.up * (b.extents.y + 5f), Vector3.down), out var h, 100f);
                log += " 가운데 광선 " + (hit ? "맞음 " + (h.point.y - b.max.y).ToString("0.0") : "빗나감") + " / ";
                Object.DestroyImmediate(mc);
            }
            root.gameObject.SetActive(was);
            return log;
        }

        public static string Remove()
        {
            foreach (var (t, p) in moved) if (t) t.position = p;
            int n = moved.Count; moved.Clear();
            return "땅 맞춤 되돌림 " + n;
        }

        public static string ApplyAndSave()
        {
            if (EditorApplication.isPlaying) return "재생 중에는 안 됨";
            Preview(out string log); moved.Clear();
            var scene = EditorSceneManager.GetActiveScene(); EditorSceneManager.MarkSceneDirty(scene);
            return (EditorSceneManager.SaveScene(scene) ? "저장함 " : "저장 실패 ") + scene.path + " : " + log;
        }
    }
}
