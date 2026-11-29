using System.Collections.Generic;
using UnityEngine;

namespace Scrun
{
    // 달 구간 크레이터(11/30 상준 "달 크레이터 해줘", 계획 0088). 달 땅 메쉬(Zone_Z4_*/SL_Ground)를 실행할 때 복사해 파냄:
    //  안쪽은 그릇 모양으로 낮추고(깊이 = 반지름 × depth), 가장자리는 둥글게 솟게(rim), 그릇 안은 조금 어둡게·가장자리는 조금 밝게(정점 색).
    //  장면 파일에는 원래 땅 메쉬 그대로 두고(자리 목록만 저장), 실행 중에만 바꾼 복사본을 씀 → 맵 원본·장면이 안 바뀜.
    //  자리는 편집기 도구(ZoneDressTools.BuildCraters)가 길·건물·소품을 피해 정해 둠
    public class SpaceLoopCraters : MonoBehaviour
    {
        [System.Serializable] public struct Crater { public Vector2 xz; public float radius, depth, rim; }

        public MeshFilter ground;
        public List<Crater> craters = new List<Crater>();

        Mesh original, carved;
        public int Touched { get; private set; }   // 파인 꼭짓점 수(확인용)

        void Awake() { if (Application.isPlaying) Carve(); }
        void OnDestroy() { Restore(); }

        public void Carve()
        {
            if (!ground || craters.Count == 0) return;
            if (carved) Restore();
            original = ground.sharedMesh; if (!original) return;
            carved = Instantiate(original); carved.name = original.name + "_Craters"; carved.hideFlags = HideFlags.DontSave;
            var t = ground.transform;
            var vs = carved.vertices; var cs = carved.colors; bool hasColor = cs != null && cs.Length == vs.Length;
            var touched = new bool[vs.Length];
            for (int i = 0; i < vs.Length; i++)
            {
                var w = t.TransformPoint(vs[i]);
                float dy = 0f, shade = 1f;
                foreach (var c in craters)
                {
                    float r = Vector2.Distance(new Vector2(w.x, w.z), c.xz) / c.radius;
                    if (r > 1.45f) continue;
                    // 그릇: 가운데 −depth, 가장자리 0 / 둘레 언덕: r=1에서 rim, 1.45에서 0
                    float bowl = r < 1f ? -c.depth * c.radius * (1f - r * r) : 0f;
                    float rim = c.rim * c.radius * Mathf.Exp(-Mathf.Pow((r - 1f) / 0.2f, 2f));
                    dy += bowl + rim;
                    // 그릇 안은 어둡게(가운데 0.62), 둔덕 꼭대기는 밝게(1.15) → 낮은 카메라에서도 둥근 자국이 읽힘(11/30 첫 시도는 위에서만 겨우 보였음)
                    shade *= r < 1f ? Mathf.Lerp(0.62f, 0.9f, r * r) : 1f + 0.15f * Mathf.Exp(-Mathf.Pow((r - 1.05f) / 0.15f, 2f));
                    touched[i] = true;
                }
                if (!touched[i]) continue;
                w.y += dy; vs[i] = t.InverseTransformPoint(w);
                if (hasColor) { var col = cs[i]; cs[i] = new Color(col.r * shade, col.g * shade, col.b * shade, col.a); }
            }
            var keepNormals = original.normals;
            carved.vertices = vs; if (hasColor) carved.colors = cs;
            carved.RecalculateNormals();
            // 파낸 곳 말고는 원래 법선 그대로(청크 경계·길가 부드러움 유지)
            var nn = carved.normals;
            for (int i = 0; i < nn.Length && i < keepNormals.Length; i++) if (!touched[i]) nn[i] = keepNormals[i];
            carved.normals = nn; carved.RecalculateBounds();
            int k = 0; foreach (var b in touched) if (b) k++; Touched = k;
            ground.sharedMesh = carved;
        }

        public void Restore()
        {
            if (ground && original) ground.sharedMesh = original;
            if (carved) { if (Application.isPlaying) Destroy(carved); else DestroyImmediate(carved); }
            carved = null;
        }
    }
}
