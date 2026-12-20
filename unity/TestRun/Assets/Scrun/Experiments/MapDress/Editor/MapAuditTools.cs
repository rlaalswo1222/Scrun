using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Scrun.Experiments.EditorTools
{
    // 맵 어색한 곳 전수 검사(12/01 상준 "나무나 오두막이 공중에 떠 있는데 왜이래, 다른 데 부자연스러운 거 없는지 전부 검토").
    //  Kit 물체(프리팹 원본이 SpaceLoop/Kit)마다 바닥 꼭짓점 아래로 광선을 쏴 받쳐 주는 면까지 틈을 잼(다른 물체·땅·물 모두 받침으로 침).
    //  배치 도구의 땅 높이(BoundaryTunnelTools.GroundY)는 "3m 안 가장 낮은 땅 꼭짓점"이라 꼭짓점이 듬성한 비탈·물가에서 틀어졌고,
    //  "위에 얹기"(onTop)는 받침의 테두리 상자 꼭대기(봉우리·난간 끝)에 놓아 실제 윗면보다 떴음 → 광선이 실제 면
    //  달 크레이터(SpaceLoopCraters)는 12/04부터 구워 둔 땅이라 그대로 잼(굽지 않은 장면이면 잴 때 파서 잼). 일부러 뜬 것(FloatMotion·움직이는 것, 비행선·해파리·드론·구름 위 발판)은 따로 표시만
    public static class MapAuditTools
    {
        static readonly string[] Floaters = { "SKY05_airship", "S1_jellyfish", "V5_drone", "M2_floating_rock", "SKY02_platform" };

        public class Item
        {
            public string path, asset, support, note; public float s, d, z, minGap, medGap, p30, height, under, voidFrac, noneFrac; public Vector3 bottom; public GameObject go; public bool intended;
        }

        static string PathOf(Transform t) { string p = t.name; for (var q = t.parent; q; q = q.parent) p = q.name + "/" + p; return p; }

        public static bool NonSupport(Renderer r)
        {
            string n = r.name;
            if (n.Contains("Shaft") || n.Contains("Cloud") || n.Contains("Mist") || n.Contains("Fog") || n.Contains("Aurora") || n.Contains("Haze") || n.Contains("Glow") || n.Contains("Puff") || n.Contains("Baked_") || n.Contains("Sky")) return true;
            var m = r.sharedMaterial; if (!m) return true;
            if (m.renderQueue >= 2500) return true;   // 반투명
            if (Moves(r.transform)) return true;   // 움직이는 것만 빼고, 떠다니는 발판(FloatMotion)은 위에 얹힌 것의 받침이라 넣음
            return false;
        }

        // 실제로 자리가 바뀌는 연출만(발광 숨쉬기·제자리 돌기만 하는 바위섬·접시는 받침으로 침, 12/01 바위섬을 빼서 오두막·나무를 물 위로 잘못 쟀음)
        public static bool Moves(Transform t)
        {
            var m = t.GetComponentInParent<SpaceLoopMover>(); if (!m) return false;
            return (m.path != null && m.path.Count > 1) || m.bob > 0f;
        }

        // 잴 동안만: 모든 구간·경계를 켜고, 크레이터를 파고, 받침 면에 충돌체를 붙임
        public class Session : System.IDisposable
        {
            public readonly List<GameObject> kits = new List<GameObject>();
            readonly Dictionary<Collider, GameObject> owner = new Dictionary<Collider, GameObject>();
            readonly List<MeshCollider> added = new List<MeshCollider>();
            readonly List<(GameObject g, bool was)> roots = new List<(GameObject, bool)>();
            readonly bool back; readonly SpaceLoopCraters craters;

            public Session()
            {
                foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
                    if (t.parent == null && (t.name.StartsWith("Zone_") || t.name.StartsWith("Boundary_"))) { roots.Add((t.gameObject, t.gameObject.activeSelf)); t.gameObject.SetActive(true); }
                craters = Object.FindAnyObjectByType<SpaceLoopCraters>(FindObjectsInactive.Include);
                if (craters) craters.Carve();
                back = Physics.queriesHitBackfaces; Physics.queriesHitBackfaces = true;
                foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
                {
                    var go = t.gameObject; if (!PrefabUtility.IsAnyPrefabInstanceRoot(go)) continue;
                    var src = PrefabUtility.GetCorrespondingObjectFromSource(go); if (!src) continue;
                    if (!AssetDatabase.GetAssetPath(src).Contains("/SpaceLoop/Kit/")) continue;
                    kits.Add(go);
                }
                var kitSet = new HashSet<GameObject>(kits);
                // 꺼진 물체에도 붙여 둠(잴 동안 켜지는 것이 있었음: 바위섬 바위가 받침에서 빠져 오두막·나무가 물 위로 쟀음)
                foreach (var mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
                {
                    if (!mr.enabled || NonSupport(mr)) continue;
                    var mf = mr.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh || mr.GetComponent<Collider>()) continue;
                    var mc = mr.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; added.Add(mc);
                    GameObject kroot = null; for (var q = mr.transform; q; q = q.parent) if (kitSet.Contains(q.gameObject)) { kroot = q.gameObject; break; }
                    owner[mc] = kroot;
                }
                Physics.SyncTransforms();
            }

            // 세션을 연 뒤에 새로 놓은 물체도 받침·검사 대상으로(배치 도구가 하나씩 놓으면서 씀)
            public void Add(GameObject go)
            {
                if (!kits.Contains(go)) kits.Add(go);
                foreach (var mr in go.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (!mr.enabled || NonSupport(mr)) continue;
                    var mf = mr.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh || mr.GetComponent<Collider>()) continue;
                    var mc = mr.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; added.Add(mc); owner[mc] = go;
                }
                Physics.SyncTransforms();
            }

            public void Dispose()
            {
                foreach (var mc in added) if (mc) Object.DestroyImmediate(mc);
                Physics.queriesHitBackfaces = back;
                if (craters) craters.Restore();
                foreach (var (g, was) in roots) if (g) g.SetActive(was);
            }

            // p 아래(위 3m까지) 받침 면 높이. 3m 넘게 묻혔으면 위 면 중 가장 낮은 것
            public bool noWater;   // 고칠 때: 물은 받침으로 치지 않음(바위섬 위 물체가 물로 내려가지 않게)
            static bool IsWater(Collider c) => c.name.StartsWith("SL_Lake") || c.name.StartsWith("SL_Water") || c.name.StartsWith("SL_Sea");

            public bool Support(Vector3 p, GameObject self, out float y, out string name)
            {
                var hits = Physics.RaycastAll(new Ray(p + Vector3.up * 80f, Vector3.down), 400f);
                float best = float.NaN, lowAbove = float.NaN; name = "";
                foreach (var h in hits)
                {
                    if (self && owner.TryGetValue(h.collider, out var ow) && ow == self) continue;
                    if (noWater && IsWater(h.collider)) continue;
                    if (h.point.y > p.y + 3f) { if (float.IsNaN(lowAbove) || h.point.y < lowAbove) lowAbove = h.point.y; continue; }
                    if (float.IsNaN(best) || h.point.y > best) { best = h.point.y; name = h.collider.name; }
                }
                if (!float.IsNaN(best)) { y = best; return true; }
                if (!float.IsNaN(lowAbove)) { y = lowAbove; name = "(묻힘)"; return true; }
                y = p.y; return false;
            }

            // 카메라에서 물체의 점까지 가리는 것 없이 보이는지(처음 맞은 것이 그 물체)
            public bool SeenFrom(Vector3 cam, Vector3 target, GameObject go)
            {
                var dir = target - cam; float dist = dir.magnitude; if (dist < 0.5f) return true;
                if (!Physics.Raycast(cam, dir / dist, out var h, dist + 0.5f)) return true;
                if (owner.TryGetValue(h.collider, out var ow) && ow == go) return true;
                return h.distance > dist - 0.6f;   // 물체 바로 앞 면은 물체 것으로 침
            }

            // 받침 물체(바위섬 등)의 윗면에서 가장 평평하고 높은 곳: 테두리 상자 위로 0.4m 격자 광선, 그 물체에 맞은 높이 − 주변 높낮이 차
            public bool TopOf(GameObject rock, out Vector3 best)
            {
                best = Vector3.zero; Physics.SyncTransforms();
                var rs = rock.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) return false;
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                var pts = new List<Vector3>();
                for (float x = b.min.x; x <= b.max.x; x += 0.4f)
                    for (float z = b.min.z; z <= b.max.z; z += 0.4f)
                    {
                        float top = float.NaN;
                        foreach (var h in Physics.RaycastAll(new Ray(new Vector3(x, b.max.y + 5f, z), Vector3.down), b.size.y + 10f))
                            if (owner.TryGetValue(h.collider, out var ow) && ow == rock && (float.IsNaN(top) || h.point.y > top)) top = h.point.y;
                        if (!float.IsNaN(top)) pts.Add(new Vector3(x, top, z));
                    }
                if (pts.Count == 0) return false;
                float bestScore = float.MinValue;
                foreach (var p in pts)
                {
                    float lo = p.y, hi = p.y;
                    foreach (var q in pts) if ((q.x - p.x) * (q.x - p.x) + (q.z - p.z) * (q.z - p.z) < 1.44f) { lo = Mathf.Min(lo, q.y); hi = Mathf.Max(hi, q.y); }
                    float score = p.y - 0.6f * (hi - lo);
                    if (score > bestScore) { bestScore = score; best = p; }
                }
                return true;
            }

            public Item Measure(GameObject go)
            {
                Physics.SyncTransforms();
                var rs = go.GetComponentsInChildren<MeshRenderer>(false).Where(r => r.enabled && (!r.name.Contains("_LOD") || r.name.Contains("_LOD0"))).ToList();
                if (rs.Count == 0) return null;
                var it = new Item { go = go, path = PathOf(go.transform), asset = AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(go)).Split('/')[^2] };
                it.intended = go.GetComponentInParent<FloatMotion>() || go.GetComponentInChildren<FloatMotion>() || Moves(go.transform) || Floaters.Any(f => it.asset.StartsWith(f));
                var ws = new List<Vector3>();
                foreach (var r in rs) { var vs = r.GetComponent<MeshFilter>().sharedMesh.vertices; var tr = r.transform; int step = Mathf.Max(1, vs.Length / 4000); for (int i = 0; i < vs.Length; i += step) ws.Add(tr.TransformPoint(vs[i])); }
                float minY = ws.Min(v => v.y), maxY = ws.Max(v => v.y); it.height = maxY - minY;
                float band = Mathf.Max(0.15f, 0.04f * it.height);
                var bottom = ws.Where(v => v.y < minY + band).ToList();
                if (bottom.Count > 80) { var sel = new List<Vector3>(); for (int i = 0; i < 80; i++) sel.Add(bottom[i * bottom.Count / 80]); bottom = sel; }
                var gaps = new List<float>(); var sup = new Dictionary<string, int>(); int voids = 0, nones = 0;
                foreach (var v in bottom)
                {
                    // 바로 아래에 아무것도 없으면(골짜기 끝·허공) 빈 곳으로 셈
                    bool below = false;
                    foreach (var h in Physics.RaycastAll(new Ray(v + Vector3.up * 0.05f, Vector3.down), 400f)) { if (owner.TryGetValue(h.collider, out var ow) && ow == go) continue; if (noWater && IsWater(h.collider)) continue; below = true; break; }
                    if (!below) voids++;
                    if (!Support(v, go, out float y, out string bn)) { gaps.Add(99f); nones++; continue; }
                    gaps.Add(v.y - y); sup[bn] = sup.TryGetValue(bn, out var c0) ? c0 + 1 : 1;
                }
                it.voidFrac = voids / (float)bottom.Count;   // 바로 아래가 빔(묻힌 바닥도 여기 듦)
                it.noneFrac = nones / (float)bottom.Count;   // 위아래 어디에도 면이 없음(진짜 허공)
                gaps.Sort(); it.minGap = gaps[0]; it.medGap = gaps[gaps.Count / 2]; it.p30 = gaps[(int)(gaps.Count * 0.3f)];
                it.under = gaps.Count(g => g > 0.3f) / (float)gaps.Count;
                it.support = sup.Count > 0 ? sup.OrderByDescending(kv => kv.Value).First().Key : "(아래 없음)";
                var bc = Vector3.zero; foreach (var v in bottom) bc += v; it.bottom = bc / bottom.Count;
                MapCleanupTools.Locate(it.bottom, out it.s, out it.d, out it.z);
                return it;
            }
        }

        public static List<Item> Run(out string log)
        {
            var items = new List<Item>();
            using (var ses = new Session()) foreach (var go in ses.kits) { var it = ses.Measure(go); if (it != null) items.Add(it); }
            log = "Kit 물체 " + items.Count + "개 검사(크레이터 판 땅 기준)";
            return items;
        }

        // 보고: 뜬 것(바닥 어디도 안 닿음: 가장 작은 틈 > 0.3m), 반쯤 뜬 것(바닥 절반 넘게 0.3m 위, 가운데 틈 > 0.5m), 깊이 묻힌 것
        public static string Classify(Item it)
        {
            if (it.intended) return null;
            if (it.minGap > 0.3f) return "뜸";
            if (it.under > 0.5f && it.medGap > 0.5f) return "반쯤 뜸";
            if (it.medGap < -Mathf.Max(1.5f, it.height * 0.33f)) return "깊이 묻힘";
            return null;
        }

        public static string Report(List<Item> items, out List<Item> flagged)
        {
            flagged = new List<Item>();
            foreach (var it in items) { it.note = Classify(it); if (it.note != null) flagged.Add(it); }
            flagged.Sort((a, b) => b.medGap.CompareTo(a.medGap));
            var sb = new System.Text.StringBuilder("어색한 곳 " + flagged.Count + "개 (일부러 뜬 것 " + items.Count(i => i.intended) + "개 제외)\n");
            foreach (var it in flagged) sb.Append(Line(it) + "\n");
            return sb.ToString();
        }

        public static string Line(Item it) =>
            it.note + " | s" + it.s.ToString("0000") + " d" + it.d.ToString("+0;-0") + " | 틈 최소 " + it.minGap.ToString("0.00") + " 가운데 " + it.medGap.ToString("0.00") + "m, 뜬 바닥 " + (it.under * 100).ToString("0") + "%, 높이 " + it.height.ToString("0.0") + "m | 받침 " + it.support + " | " + it.path;
    }
}
