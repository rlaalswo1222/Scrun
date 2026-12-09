using System.Collections.Generic;
using Scrun.App;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Scrun
{
    // 고스트 빛 발자국(12/02 상준 확정, docs/unity/ghost_look_1202.md). 몸은 우윳빛 유리 Scrun/GhostGlass(앱 RunnerGhost.mat, SpaceLoopAppSetup.MakeBody가 입힘).
    // 발이 땅에 닿을 때마다 그 자리에 운동화 밑창 모양 빛(Scrun/GhostPrint)을 남기고 footLife초 동안 사라짐 → 내 앞길에 지난 기록이 찍힘.
    //  - 밑창 크기는 기준 아바타에서 잰 값을 발목→발가락 뼈 길이 비율로 맞추고, 발끝이 향한 쪽으로 놓고, 왼발·오른발은 거울(_Side)
    //  - 몸이 카메라 가까이에서 사라지는 거리(몸 재질 _NearStart·_NearEnd)에서는 발자국도 같이 옅어짐(12/10 민재 리뷰: 몸 없이 발자국만 보이지 않게)
    //  - 바닥 높이는 몸 루트(달리는 길은 평지)
    // 앱: SpaceLoopAppSetup.Prepare가 고스트 몸을 만든 뒤 GhostLook.Attach(몸, 발자국 재질). 꺼진 몸에 붙여도 됨(처음 켜질 때 Start에서 만듦).
    // 다시 켜질 때와 한 프레임에 jumpResetM 넘게 뛸 때(되감기·구간 이동 같은 순간이동)는 스스로 비움 → 옛 자리에 발자국이 남지 않음.
    // 시험했다가 뺀 연출(빛 번짐·발밑 원·잔상·반짝임)은 상준 첫 커밋 13c4df3의 Experiments/GhostLook/GhostLook.cs에 있음
    public class GhostLook : MonoBehaviour
    {
        public Material footprintMaterial;     // Scrun/GhostPrint(자국마다 복사해 세기를 줄여 감)
        // 밑창 사각형 옆·앞뒤(m). 12/02 장면 러너(같은 계열 로우폴리 아바타) 기본 자세에서 잰 밑창 0.197 x 0.282m를
        // 셰이더 모양이 사각형 안에서 쓰는 비율(옆 0.8, 앞뒤 0.955)로 나눈 값
        public Vector2 footSize = new Vector2(0.247f, 0.295f);
        public float footRefToe = 0.103f;                       // 그때 발목→발가락 뼈 수평 거리(m). 아바타가 다르면 이 비율로 크기를 맞춤
        public float footCenterAhead = -0.011f;                 // 밑창 가운데가 발목·발가락 가운데보다 앞으로(m, 기준 아바타)
        public float footLife = 1.6f;                           // 발자국이 사라지는 데 걸리는 시간(초)
        public float footIntensity = 1.0f;                      // 갓 찍힌 자국 세기. 매 프레임 재질의 _Intensity를 이 값 × 사라지기로 덮어씀(12/02 확정 화면이 이 값)
        public int footPool = 12;
        public float jumpResetM = 3f;                           // 한 프레임에 이보다 멀리 움직이면 순간이동으로 보고 발자국을 비움(20 km/h × 맵 배율 4도 한 프레임 0.8 m 아래)

        static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        static readonly int SideId = Shader.PropertyToID("_Side");
        static readonly int NearStartId = Shader.PropertyToID("_NearStart");
        static readonly int NearEndId = Shader.PropertyToID("_NearEnd");
        static readonly int NearFadeId = Shader.PropertyToID("_NearFade");

        class Print { public GameObject go; public Material mat; public float age = 999f; }
        class Foot { public Transform t, toes; public float side; public bool down = true; public float low = 999f; }

        readonly List<Material> made = new List<Material>();
        readonly List<Print> prints = new List<Print>();
        readonly List<Foot> feet = new List<Foot>();
        GameObject trailRoot;
        Mesh quad;
        int nextPrint;
        bool built;
        Vector3 lastPos;
        // 몸 재질의 가까우면 사라지기. 재질을 읽기 전(켜진 첫 프레임)은 셰이더 기본값, 재질에 그 값이 없으면 늘 보임(nearFade 0)
        float nearStart = GhostFade.DefaultStartM, nearEnd = GhostFade.DefaultEndM, nearFade = 1f;

        public static GhostLook Attach(GameObject body, Material footprint)
        {
            var g = body.GetComponent<GhostLook>();
            if (!g) g = body.AddComponent<GhostLook>();
            g.footprintMaterial = footprint;
            return g;
        }

        // 몸 셰이더와 같은 값: 1 = 다 보임, 0 = 사라짐(카메라에서 worldPos까지)
        public float KeepAt(Vector3 worldPos, Camera cam)
        {
            if (cam == null) return 1f;
            return GhostFade.Keep(Vector3.Distance(cam.transform.position, worldPos), nearStart, nearEnd, nearFade);
        }

        // 처음 만들기는 Start에서(Attach가 재질을 넣은 뒤). 다시 켜질 때는 보이기만 하고 비움
        void Start() { if (!built) Build(); }
        void OnEnable() { if (built) { if (trailRoot) trailRoot.SetActive(true); ResetTrail(); } }
        void OnDisable() { if (trailRoot) trailRoot.SetActive(false); }
        void OnDestroy()
        {
            if (trailRoot) Destroy(trailRoot);
            foreach (var m in made) if (m) Destroy(m);
            if (quad) Destroy(quad);
        }

        void Build()
        {
            built = true;
            nearFade = 0f;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                var m = r.sharedMaterial;
                if (m == null || !m.HasProperty(NearStartId)) continue;
                nearStart = m.GetFloat(NearStartId);
                nearEnd = m.GetFloat(NearEndId);
                nearFade = m.HasProperty(NearFadeId) ? m.GetFloat(NearFadeId) : 1f;
                break;
            }

            // 발: 켜져 있는 휴머노이드 애니메이터의 뼈로(러너 안에 꺼진 옛 아바타의 애니메이터가 있을 수 있음)
            Animator an = null;
            foreach (var a in GetComponentsInChildren<Animator>(true)) if (a.isHuman && a.gameObject.activeInHierarchy && a.avatar) { an = a; break; }
            if (an)
                foreach (var (b, toe, side) in new[] { (HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes, -1f), (HumanBodyBones.RightFoot, HumanBodyBones.RightToes, 1f) })
                {
                    var t = an.GetBoneTransform(b); if (t) feet.Add(new Foot { t = t, toes = an.GetBoneTransform(toe), side = side });
                }
            if (!footprintMaterial || feet.Count == 0)
            {
                Debug.LogWarning($"[고스트] 발자국을 못 만듦({name}): " + (!footprintMaterial ? "발자국 재질 없음(Resources/RunnerGhostPrint)" : "켜진 휴머노이드 발 뼈 없음"));
                return;
            }

            quad = Quad();
            trailRoot = new GameObject(name + "_GhostTrail");   // 땅에 남는 발자국: 몸을 따라가지 않게 따로
            if (gameObject.scene.IsValid()) SceneManager.MoveGameObjectToScene(trailRoot, gameObject.scene);
            for (int i = 0; i < footPool; i++)
            {
                var m = new Material(footprintMaterial) { name = footprintMaterial.name + "_Print" + i }; made.Add(m);
                var go = new GameObject("GhostPrint" + i);
                go.transform.SetParent(trailRoot.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = quad;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = m;
                r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                go.SetActive(false);
                prints.Add(new Print { go = go, mat = m });
            }
            ResetTrail();
        }

        // 순간이동(고스트 처음 켤 때·되감기) 뒤에는 비움: 옛 자리에 발자국이 남지 않게
        public void ResetTrail()
        {
            foreach (var p in prints) { p.age = 999f; p.go.SetActive(false); }
            foreach (var f in feet) { f.down = true; f.low = 999f; }
            lastPos = transform.position;
        }

        void LateUpdate()
        {
            if ((transform.position - lastPos).sqrMagnitude > jumpResetM * jumpResetM) ResetTrail();
            lastPos = transform.position;
            TickFeet(Time.deltaTime);
        }

        // 발이 땅에 닿는 순간: 발 높이(몸 원점 기준)가 최근 가장 낮은 높이 + 3cm 아래로 내려올 때. 7cm 위로 올라가야 다음 걸음으로 침
        void TickFeet(float dt)
        {
            if (prints.Count == 0) return;
            float y0 = transform.position.y;
            foreach (var f in feet)
            {
                float h = f.t.position.y - y0;
                f.low = Mathf.Min(f.low + dt * 0.05f, h);
                if (f.down) { if (h > f.low + 0.07f) f.down = false; }
                else if (h < f.low + 0.03f) { f.down = true; Stamp(f, y0); }
            }
            var cam = Camera.main;
            foreach (var p in prints)
            {
                if (p.age >= footLife) continue;
                p.age += dt;
                if (p.age >= footLife) { p.go.SetActive(false); continue; }
                float k = p.age / footLife;
                float fade = Mathf.Pow(1f - k, 1.6f) * Mathf.Clamp01(p.age / 0.08f + 0.35f);
                p.mat.SetFloat(IntensityId, footIntensity * fade * KeepAt(p.go.transform.position, cam));
            }
        }

        // 발자국 자리: 발목·발가락 뼈 가운데(땅 높이), 방향은 발목→발가락(발끝이 조금 벌어진 그대로), 크기는 뼈 길이 비율로
        void Stamp(Foot f, float groundY)
        {
            var p = prints[nextPrint]; nextPrint = (nextPrint + 1) % prints.Count;
            Vector3 a = f.t.position, fwd, mid; float k = 1f;
            if (f.toes)
            {
                var d = f.toes.position - a; d.y = 0f;
                fwd = d.sqrMagnitude > 1e-6f ? d.normalized : transform.forward;
                if (footRefToe > 1e-4f) k = Mathf.Clamp(d.magnitude / footRefToe, 0.6f, 1.6f);
                mid = (a + f.toes.position) * 0.5f;
            }
            else { fwd = transform.forward; fwd.y = 0f; fwd = fwd.sqrMagnitude > 1e-6f ? fwd.normalized : Vector3.forward; mid = a; }
            var pos = new Vector3(mid.x, groundY + 0.03f, mid.z) + fwd * footCenterAhead * k;
            p.go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(Vector3.down, fwd));
            p.go.transform.localScale = new Vector3(footSize.x * k, footSize.y * k, 1f);
            p.mat.SetFloat(SideId, f.side);
            p.age = 0f; p.mat.SetFloat(IntensityId, 0f); p.go.SetActive(true);   // 세기는 이번 LateUpdate의 사라지기 계산에서 넣음
        }

        static Mesh Quad()
        {
            var m = new Mesh { name = "GhostQuad" };
            m.vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(-0.5f, 0.5f, 0), new Vector3(0.5f, 0.5f, 0) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            m.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }
    }
}
