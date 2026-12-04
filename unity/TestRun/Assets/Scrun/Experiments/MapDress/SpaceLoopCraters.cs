using System.Collections.Generic;
using UnityEngine;

namespace Scrun
{
    // 달 구간 크레이터(11/30 상준 "달 크레이터 해줘", 계획 0088). 달 땅 메쉬(Zone_Z4_*/SL_Ground)를 실행할 때 복사해 파냄:
    //  안쪽은 그릇 모양으로 낮추고(깊이 = 반지름 × depth), 가장자리는 둥글게 솟게(rim), 그릇 안은 조금 어둡게·가장자리는 조금 밝게(정점 색).
    //  자리는 편집기 도구(ZoneDressTools.BuildCraters)가 길·건물·소품을 피해 정해 둠. 맵 원본 메쉬는 안 바뀜(복사본을 팜).
    //  12/04(계획 0095): 처음엔 실행할 때(Awake) 팠는데, 달 땅 메쉬(Zone_Z4_Moon_SL_Ground_Up.asset)가 읽기 꺼짐(isReadable 0)이라
    //  폰에서는 "Not allowed to access vertices/colors" 오류만 나고 크레이터가 하나도 안 생겼음(에디터는 읽기가 꺼져도 읽혀서 안 보였음)
    //  → 화성 벽(SpaceLoopWallCarve)처럼 편집기 도구(ZoneDressTools.BakeCraters)가 판 메쉬를 Experiments/MapDress/Meshes/에 구워 땅에 끼움(baked).
    //  원래 땅 메쉬는 GUID 문자열로만 기억(참조로 들면 폰 빌드에 땅이 두 벌 실림). 굽지 않은 채 저장하면 폰 빌드가 멈춤(CraterBakeBuildCheck)
    public class SpaceLoopCraters : MonoBehaviour
    {
        // sun: 그 자리에서 해가 있는 쪽(수평, 정규화). 0이면 그림자 안 구움(1차 저장분). peak: 가운데 봉우리(반지름 비율). rays: 밝은 방사 줄 수(0 = 없음)
        [System.Serializable] public struct Crater { public Vector2 xz; public float radius, depth, rim; public Vector2 sun; public float peak; public int rays; public int seed; }

        // 달 땅은 이름이 같은 조각(SL_Ground) 여러 개로 나뉘어 있음 → 모두 받음(11/30: 첫 조각만 파서 길 가까운 크레이터가 안 보였음)
        public List<MeshFilter> grounds = new List<MeshFilter>();
        public MeshFilter ground;   // 옛 필드(1차 저장분). grounds가 비어 있으면 이것만
        public List<Crater> craters = new List<Crater>();

        // 구운 땅 하나: 구운 메쉬가 끼워진 곳과, 되돌릴 원래 메쉬(에셋 GUID + 메쉬 이름, 편집기에서만 씀)
        [System.Serializable] public struct BakedGround { public MeshFilter mf; public string originalGuid, originalName; }
        public bool baked;
        public List<BakedGround> bakedGrounds = new List<BakedGround>();

        readonly List<(MeshFilter mf, Mesh original, Mesh carved)> done = new List<(MeshFilter, Mesh, Mesh)>();
        public List<(MeshFilter mf, Mesh original, Mesh carved)> Done => done;
        [SerializeField, HideInInspector] int touched;
        public int Touched { get => touched; private set => touched = value; }   // 파인 꼭짓점 수(확인용, 구운 뒤에도 남음)

        void Awake() { if (Application.isPlaying && !baked) Carve(); }
        void OnDestroy() { Restore(); }

        public void ForgetDone() { done.Clear(); }   // 구운 뒤: 지울 때 원래 메쉬로 되돌리지 않게

        public void Carve()
        {
            if (baked || craters.Count == 0) return;   // 구운 땅은 이미 파여 있음(다시 파면 두 번 파임)
            if (done.Count > 0) Restore();
            var list = new List<MeshFilter>(grounds); if (list.Count == 0 && ground) list.Add(ground);
            Touched = 0;
            foreach (var mf in list) if (mf && mf.sharedMesh) CarveOne(mf);
        }

        void CarveOne(MeshFilter mf)
        {
            var original = mf.sharedMesh;
            // 폰 빌드에서 읽기 꺼진 메쉬는 꼭짓점이 없음 → 오류 대신 건너뜀(구워 두지 않은 장면만 해당)
            if (!Application.isEditor && !original.isReadable) { Debug.LogWarning("[크레이터] 굽지 않은 땅이라 못 팜: " + original.name); return; }
            // 이 조각 범위에 크레이터가 없으면 건드리지 않음
            var wb = mf.GetComponent<Renderer>() ? mf.GetComponent<Renderer>().bounds : new Bounds(mf.transform.position, Vector3.one * 1e5f);
            bool any = false;
            foreach (var c in craters)
            {
                float m = c.radius * (c.rays > 0 ? 3f : 1.45f);
                if (c.xz.x + m > wb.min.x && c.xz.x - m < wb.max.x && c.xz.y + m > wb.min.z && c.xz.y - m < wb.max.z) { any = true; break; }
            }
            if (!any) return;
            var carved = Instantiate(original); carved.name = original.name + "_Craters"; carved.hideFlags = HideFlags.DontSave;
            var t = mf.transform;
            var vs = carved.vertices; var cs = carved.colors; bool hasColor = cs != null && cs.Length == vs.Length;
            var touched = new bool[vs.Length]; int k = 0;
            for (int i = 0; i < vs.Length; i++)
            {
                var w = t.TransformPoint(vs[i]);
                float dy = 0f, shade = 1f;
                foreach (var c in craters)
                {
                    var dv = (new Vector2(w.x, w.z) - c.xz) / c.radius; float r = dv.magnitude;
                    float reach = c.rays > 0 ? 3f : 1.45f;
                    if (r > reach) continue;
                    if (r <= 1.45f)
                    {
                        // 그릇: 가운데 −depth, 가장자리 0 / 둘레 언덕: r=1에서 rim, 1.45에서 0 / 큰 것은 가운데 봉우리
                        float bowl = r < 1f ? -c.depth * c.radius * (1f - r * r) : 0f;
                        float rim = c.rim * c.radius * Mathf.Exp(-Mathf.Pow((r - 1f) / 0.18f, 2f));
                        float peak = c.peak > 0f ? c.peak * c.radius * Mathf.Exp(-Mathf.Pow(r / 0.2f, 2f)) : 0f;
                        dy += bowl + rim + peak;
                        // 그릇 안은 어둡게(가운데 0.4), 둔덕 꼭대기는 밝게(1.25) → 달리는 카메라(2.2m)에서도 둥근 테가 읽힘
                        shade *= r < 1f ? Mathf.Lerp(0.5f, 0.85f, r * r) : 1f + 0.25f * Mathf.Exp(-Mathf.Pow((r - 1.04f) / 0.14f, 2f));
                        // 낮은 해(20°)의 그림자를 구움: 해 쪽 안벽은 해를 등져 짙은 반달 그림자, 반대쪽 안벽은 해를 받아 밝게, 바깥 비탈도 해 쪽은 밝게
                        if (c.sun.sqrMagnitude > 0.5f && r > 0.01f)
                        {
                            float toward = Vector2.Dot(dv / r, c.sun);   // +1 = 해 쪽
                            if (r < 1f) shade *= Mathf.Lerp(1.2f, 0.55f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.25f, 0.45f, toward * Mathf.Sqrt(r))));   // 0.42는 새까만 구멍처럼 보였음
                            else shade *= 1f + 0.12f * toward * Mathf.Exp(-Mathf.Pow((r - 1.1f) / 0.2f, 2f));
                            if (c.peak > 0f && r < 0.35f) shade *= Mathf.Lerp(1f, 1f + 0.3f * Mathf.Clamp(-toward, -0.6f, 1f), 1f - r / 0.35f);
                        }
                    }
                    // 밝은 방사 줄(갓 생긴 크레이터): 둔덕 밖 1.1–3R, 줄마다 각도 무작위
                    if (c.rays > 0 && r > 1.1f)
                    {
                        float ang = Mathf.Atan2(dv.y, dv.x), m = 0f;
                        for (int k2 = 0; k2 < c.rays; k2++)
                        {
                            float a0 = Hash(c.seed * 31 + k2) * Mathf.PI * 2f, wdt = 0.06f + 0.08f * Hash(c.seed * 17 + k2);
                            float da = Mathf.DeltaAngle(ang * Mathf.Rad2Deg, a0 * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                            m = Mathf.Max(m, Mathf.Exp(-Mathf.Pow(da / wdt, 2f)));
                        }
                        shade *= 1f + 0.28f * m * (1f - Mathf.InverseLerp(1.1f, 3f, r));
                    }
                    touched[i] = true;
                }
                if (!touched[i]) continue;
                k++;
                w.y += dy; vs[i] = t.InverseTransformPoint(w);
                if (hasColor) { var col = cs[i]; cs[i] = new Color(col.r * shade, col.g * shade, col.b * shade, col.a); }
            }
            if (k == 0) { if (Application.isPlaying) Destroy(carved); else DestroyImmediate(carved); return; }
            var keepNormals = original.normals;
            carved.vertices = vs; if (hasColor) carved.colors = cs;
            carved.RecalculateNormals();
            // 파낸 곳 말고는 원래 법선 그대로(청크 경계·길가 부드러움 유지)
            var nn = carved.normals;
            for (int i = 0; i < nn.Length && i < keepNormals.Length; i++) if (!touched[i]) nn[i] = keepNormals[i];
            carved.normals = nn; carved.RecalculateBounds();
            mf.sharedMesh = carved; done.Add((mf, original, carved)); Touched += k;
        }

        static float Hash(int i) { float x = Mathf.Sin(i * 12.9898f) * 43758.5453f; return x - Mathf.Floor(x); }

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
