using UnityEngine;

namespace Scrun.Experiments.EditorTools
{
    // 배치 도구용 땅 맞추기(12/01 상준 "광선 방식으로 반영"). ZoneDressTools·BoundaryTunnelTools가 물체를 놓을 때 씀.
    //  예전: 땅 = "3m 안 가장 낮은 땅 꼭짓점"(GroundY), 위에 얹기 = 받침 테두리 상자 꼭대기 → 비탈·물가·바위섬에서 떴음
    //  지금: 실제 면에 광선(MapAuditTools.Session). 바닥 30%가 닿게 내리고(가장 낮은 점은 0.3m까지만 묻힘), 얹기는 받침 윗면의 평평한 곳으로.
    //        크레바스·골 위(아래가 비었거나 6m 넘게 빔)는 놓지 않음
    public static class GroundPlace
    {
        public static MapAuditTools.Session Begin() { var s = new MapAuditTools.Session(); s.noWater = true; return s; }

        static float Sink(MapAuditTools.Item it) => it.support.StartsWith("SL_") ? Mathf.Clamp(0.03f * it.height, 0.08f, 0.3f) : 0.05f;

        // 비탈·벽면에 걸려 한쪽만 닿으면(바닥 높낮이 차가 크면) 근처에서 가장 평평한 자리로 옮김: 자연물 3m, 건물·장비 8m 안, 길(옆 7m 안)은 피함
        //  (얼음 벽 발치에 흩뿌린 얼음 덩어리가 벽면에 붙어 바닥 대부분이 5–14m 떠 있었음)
        static MapAuditTools.Item Flatter(MapAuditTools.Session ses, GameObject go, MapAuditTools.Item it)
        {
            float spread = it.medGap - it.minGap;
            if (spread < Mathf.Max(0.5f, 0.25f * it.height)) return it;
            bool nat = IsNatural(go.name); float R = nat ? 3f : 8f, step = nat ? 1f : 2f;
            var start = go.transform.position; var best = start; float bestScore = spread; var bestIt = it;
            for (float dx = -R; dx <= R + 0.01f; dx += step)
                for (float dz = -R; dz <= R + 0.01f; dz += step)
                {
                    if (dx == 0f && dz == 0f) continue;
                    go.transform.position = start + new Vector3(dx, 0f, dz); Physics.SyncTransforms();
                    var m = ses.Measure(go); if (m == null || m.noneFrac > 0.3f || Mathf.Abs(m.d) < 7f) continue;
                    float score = (m.medGap - m.minGap) + 0.05f * Mathf.Sqrt(dx * dx + dz * dz);
                    if (score < bestScore) { bestScore = score; best = go.transform.position; bestIt = m; }
                }
            go.transform.position = best; Physics.SyncTransforms();
            return best == start ? it : ses.Measure(go);
        }

        static readonly string[] Natural = { "rock", "chunk", "crystal", "boulder", "spire", "cliff", "mesa", "arch", "mushroom" };
        public static bool IsNatural(string name) { foreach (var k in Natural) if (name.Contains(k)) return true; return false; }

        // 얼마나 내릴지: 바위·얼음 같은 자연물은 비탈 쪽을 묻어도 자연스러워 바닥 절반이 닿게(가장 낮은 점은 높이의 35%까지 묻힘),
        //  건물·장비는 바닥 30%가 닿게(가장 낮은 점은 0.3m까지만). 1차(모두 30%·0.3m)는 비탈에서 한쪽만 닿고 들렸음
        public static float Drop(GameObject go, MapAuditTools.Item it)
        {
            bool nat = IsNatural(go.name);
            return nat ? Mathf.Min(it.medGap, it.minGap + 0.35f * it.height) + Sink(it) : Mathf.Min(it.p30, it.minGap + 0.3f) + Sink(it);
        }

        // 땅에 맞춤. false면 골·허공 위라 놓지 말 것
        public static bool Snap(MapAuditTools.Session ses, GameObject go)
        {
            ses.Add(go);
            var it = ses.Measure(go); if (it == null) return true;
            if (it.noneFrac > 0.5f) return false;   // 아래위 어디에도 면이 없음
            it = Flatter(ses, go, it);
            go.transform.position -= Vector3.up * Drop(go, it);
            Physics.SyncTransforms();
            // 얼음 크레바스(1800–2425m 길 오른쪽 6–24m) 안으로 내려앉았으면 놓지 않음(골 바닥은 길에서 안 보임)
            var m = ses.Measure(go);
            if (m != null && m.s > 1800f && m.s < 2425f && m.d > 6f && m.d < 24f && m.z < -4f) return false;
            return true;
        }

        // 받침(support) 윗면의 평평하고 높은 곳으로 옮겨 얹음
        public static bool OnTop(MapAuditTools.Session ses, GameObject go, GameObject support)
        {
            ses.Add(go); if (support) ses.Add(support);
            if (!support || !ses.TopOf(support, out var top)) return Snap(ses, go);
            var it = ses.Measure(go); if (it == null) return true;
            go.transform.position += new Vector3(top.x - it.bottom.x, top.y + 0.5f - it.bottom.y, top.z - it.bottom.z);
            Physics.SyncTransforms();
            var m = ses.Measure(go);
            go.transform.position -= Vector3.up * (Mathf.Min(m.p30, m.minGap + 0.3f) + 0.05f);
            Physics.SyncTransforms();
            return true;
        }
    }
}
