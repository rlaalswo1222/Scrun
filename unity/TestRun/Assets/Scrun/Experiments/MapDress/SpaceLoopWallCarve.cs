using System.Collections.Generic;
using UnityEngine;

namespace Scrun
{
    // 화성 왼쪽 지층 벽 깎기(12/01 상준 "화성 벽부터", 맵 검토 docs/unity/space_loop_map_review_1201.md 1순위).
    //  벽(Zone_Z1_*/SL_StrataWalls)은 Blender sl_mars.py strata_wall로 1.5m마다 만든 가로 지층 띠라, 620–1180m 내내 평평한 벽이 이어졌음.
    //  벽 메쉬를 복사해 세로 골(벽 속으로 파임)과 버팀 바위(길 쪽으로 나옴)를 번갈아 깎고, 골 안은 어둡게(정점 색) 칠함.
    //  벽 FBX(SpaceLoop_Z1_Mars.fbx)는 읽기 꺼짐(isReadable 0)이라 폰에서 실행 중엔 못 깎음 → 편집기 도구(MarsWallTools)가 깎은 메쉬를
    //  Experiments/MapDress/Meshes/에 구워 장면 벽에 끼움(baked). 맵 원본 FBX는 안 바뀌고, 원래 메쉬는 originals에 남겨 되돌릴 수 있음.
    //  골 자리는 MarsWallTools가 벽에 붙은 시설·유리·처마를 피해 정함
    public class SpaceLoopWallCarve : MonoBehaviour
    {
        // depth: + = 벽 속으로 파인 골(m), − = 길 쪽으로 나온 버팀 바위. width: 길 방향 반폭(가우스, m)
        [System.Serializable] public struct Feature { public float s, width, depth; }

        public List<MeshFilter> walls = new List<MeshFilter>();
        public List<Feature> features = new List<Feature>();
        public Track track;
        public float sMin = 600f, sMax = 1200f;
        public float minD = 8.5f;     // 길 가운데에서 이보다 가까이 나오지 않음(난간 6m + 어깨)
        public float fullHeight = 45f; // 이 높이(길 기준)에서 골이 가장 넓고 깊음
        public bool baked;              // 구운 메쉬가 이미 끼워져 있음(실행 중 다시 깎지 않음)
        public List<Mesh> originals = new List<Mesh>();   // 굽기 전 원래 벽 메쉬(되돌리기용)

        readonly List<(MeshFilter mf, Mesh original, Mesh carved)> done = new List<(MeshFilter, Mesh, Mesh)>();
        public List<(MeshFilter mf, Mesh original, Mesh carved)> Done => done;
        public int Touched { get; private set; }

        void Awake() { if (Application.isPlaying && !baked) Carve(); }
        void OnDestroy() { Restore(); }

        // 맵 거리 1m마다 길 점·오른쪽 방향(xz)
        Vector2[] P, R; float[] Y; float s0;

        void Sample()
        {
            if (!track) track = FindAnyObjectByType<Track>();
            s0 = sMin - 40f; int n = Mathf.CeilToInt(sMax + 40f - s0) + 1;
            P = new Vector2[n]; R = new Vector2[n]; Y = new float[n];
            for (int i = 0; i < n; i++)
            {
                float s = s0 + i; var p = track.GetPoint(s); var r = track.GetRight(s);
                P[i] = new Vector2(p.x, p.z); R[i] = new Vector2(r.x, r.z).normalized; Y[i] = p.y;
            }
        }

        int Nearest(Vector2 q)
        {
            int best = 0; float bd = float.MaxValue;
            for (int i = 0; i < P.Length; i += 6) { float d = (P[i] - q).sqrMagnitude; if (d < bd) { bd = d; best = i; } }
            int a = Mathf.Max(0, best - 8), b = Mathf.Min(P.Length - 1, best + 8);
            for (int i = a; i <= b; i++) { float d = (P[i] - q).sqrMagnitude; if (d < bd) { bd = d; best = i; } }
            return best;
        }

        // 월드 점 → 맵 거리 s, 옆 d(+오른쪽), 길 기준 높이 z (편집기 도구가 자리 고를 때도 씀)
        public bool Locate(Vector3 w, out float s, out float d, out float z)
        {
            if (P == null) Sample();
            var q = new Vector2(w.x, w.z); int j = Nearest(q);
            s = s0 + j; d = Vector2.Dot(q - P[j], R[j]); z = w.y - Y[j];
            return s >= sMin && s <= sMax;
        }

        public void ForgetDone() { done.Clear(); }   // 구운 뒤: 지울 때 원래 메쉬로 되돌리지 않게

        public float Amount(float s, float z)
        {
            float t = Mathf.Clamp01(z / fullHeight), amt = 0f;
            foreach (var f in features)
            {
                float wz = f.width * (f.depth > 0f ? 0.7f + 0.6f * t : 0.85f + 0.3f * t);   // 골은 위로 갈수록 넓게(V자)
                float u = (s - f.s) / wz; if (u * u > 9f) continue;
                float g = Mathf.Exp(-u * u);
                amt += f.depth * (f.depth > 0f ? 0.45f + 0.55f * t : 0.6f + 0.4f * t) * g;
            }
            // 벽 발치(길 높이 0.5–6m)는 덜 움직여 어깨·배관선이 이어지게
            return amt * Mathf.Lerp(0.3f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 6f, z)));
        }

        public void Carve()
        {
            if (features.Count == 0 || walls.Count == 0) return;
            if (done.Count > 0) Restore();
            Sample(); Touched = 0;
            foreach (var mf in walls) if (mf && mf.sharedMesh) CarveOne(mf);
        }

        void CarveOne(MeshFilter mf)
        {
            var original = mf.sharedMesh;
            var carved = Instantiate(original); carved.name = original.name + "_Carved"; carved.hideFlags = HideFlags.DontSave;
            var t = mf.transform; var vs = carved.vertices; var cs = carved.colors; bool hasColor = cs != null && cs.Length == vs.Length;
            int k = 0;
            for (int i = 0; i < vs.Length; i++)
            {
                var w = t.TransformPoint(vs[i]); var q = new Vector2(w.x, w.z);
                int j = Nearest(q); float s = s0 + j;
                if (s < sMin || s > sMax) continue;
                float d = Vector2.Dot(q - P[j], R[j]); if (Mathf.Abs(d) < 6f) continue;   // 길·난간은 건드리지 않음
                float side = Mathf.Sign(d), z = w.y - Y[j];
                float amt = Amount(s, z); if (Mathf.Abs(amt) < 0.02f) continue;
                float nd = d + side * amt;
                if (Mathf.Abs(nd) < minD) nd = side * Mathf.Max(minD, Mathf.Min(Mathf.Abs(d), minD));
                var off = R[j] * (nd - d);
                w.x += off.x; w.z += off.y; vs[i] = t.InverseTransformPoint(w); k++;
                if (hasColor)
                {
                    // 골 안은 그늘(최대 0.72), 버팀 바위 등은 조금 밝게
                    float sh = amt > 0f ? Mathf.Lerp(1f, 0.58f, Mathf.Clamp01(amt / 7f)) : Mathf.Lerp(1f, 1.1f, Mathf.Clamp01(-amt / 3f));   // 골 그늘이 옅으면 비스듬히 볼 때 안 읽혔음
                    var c = cs[i]; cs[i] = new Color(c.r * sh, c.g * sh, c.b * sh, c.a);
                }
            }
            if (k == 0) { if (Application.isPlaying) Destroy(carved); else DestroyImmediate(carved); return; }
            carved.vertices = vs; if (hasColor) carved.colors = cs;
            carved.RecalculateNormals(); carved.RecalculateBounds();   // 벽은 면마다 꼭짓점이 따로라(평면 음영) 다시 구해도 각진 면 그대로
            mf.sharedMesh = carved; done.Add((mf, original, carved)); Touched += k;
        }

        public void Restore()
        {
            foreach (var d in done)
            {
                if (d.mf && d.original) d.mf.sharedMesh = d.original;
                if (d.carved) { if (Application.isPlaying) Destroy(d.carved); else DestroyImmediate(d.carved); }
            }
            done.Clear();
        }
    }
}
