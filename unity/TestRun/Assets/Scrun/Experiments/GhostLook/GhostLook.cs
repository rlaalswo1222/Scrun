using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Scrun
{
    // 고스트 몸 연출(12/02 상준). 확정(12/02 "G로 가자"): 몸은 우윳빛 유리 Scrun/GhostGlass(앱 RunnerGhost.mat).
    // 이 컴포넌트가 붙이는 것(12/02 확정, 상준 "지금(발자국)이 나은 거 같다, 이걸로 올리자"):
    //  - 빛 발자국(Scrun/GhostPrint): 발이 땅에 닿을 때마다 그 자리에 운동화 밑창 모양 빛을 남기고 footLife초 동안 사라짐 → 내 앞길에 지난 기록이 찍힘.
    //    "발자국이 진해서 다듬으면 좋겠어, 캐릭터에 맞게" → 밑창 크기는 기준 아바타에서 잰 값을 발목→발가락 뼈 길이 비율로 맞추고,
    //    발끝이 향한 쪽으로 놓고, 왼발·오른발은 거울(_Side). 색·세기는 고스트 유리에 맞춰 옅게
    //  - 반짝임(Scrun/GhostSparkle, 기본 꺼짐): 손·발·가슴 둘레 빛 알갱이. 발자국 대신 시험했다가 비교 영상을 보고 발자국으로 되돌림(12/02). 재질을 넘기면 다시 씀
    //  - 시간: 전역 _GhostTime(셰이더의 숨쉬기 등). 미리보기 촬영은 driveTime을 끄고 직접 넣음
    //  시험했다가 뺀 것(기본 꺼짐, 재질을 넘기지 않으면 안 생김):
    //  - 빛 번짐(Scrun/GhostAura), 발밑 빛·투사 원판(Scrun/GhostFloor): "너무 번진다", "바닥 따라다니는 원은 과하다"(12/02)
    //  - 잔상(echo): 달리기 화면은 뒤에서 보므로 잔상이 몸에 겹쳐 두 겹으로 흔들려 보였음(12/02)
    // 몸 재질은 바꾸지 않음(앱은 SpaceLoopAppSetup.MakeBody가 이미 RunnerGhost.mat으로 바꿈).
    // 앱에 넣을 때: 고스트 몸을 만든 뒤 GhostLook.Attach(몸, 발자국 재질) 한 줄. 꺼진 몸에 붙여도 됨(처음 켜질 때 Start에서 만듦).
    // 순간이동(고스트를 처음 켤 때·되감기) 뒤에는 ResetTrail() [팀 확인]
    public class GhostLook : MonoBehaviour
    {
        public Material auraMaterial;          // Scrun/GhostAura
        public Material floorMaterial;         // Scrun/GhostFloor(발밑 빛)
        public Material footprintMaterial;     // Scrun/GhostFloor(발자국, 자국마다 복사해 세기를 줄여 감)
        public Material echoMaterial;          // Scrun/Ghost(잔상). lags가 비면 안 씀
        public float[] lags = new float[0];
        public float[] echoAlpha = { 0.5f, 0.22f };
        public float captureInterval = 1f / 30f;
        public Vector2 floorSize = new Vector2(1.2f, 1.6f);     // 옆·앞뒤(m)
        // 밑창 사각형 옆·앞뒤(m). 12/02 장면 러너(같은 계열 로우폴리 아바타) 기본 자세에서 잰 밑창 0.197 x 0.282m를
        // 셰이더 모양이 사각형 안에서 쓰는 비율(옆 0.8, 앞뒤 0.955)로 나눈 값(BoundaryTunnelBatch printcheck)
        public Vector2 footSize = new Vector2(0.247f, 0.295f);
        public float footRefToe = 0.103f;                       // 그때 발목→발가락 뼈 수평 거리(m). 아바타가 다르면 이 비율로 크기를 맞춤
        public float footCenterAhead = -0.011f;                 // 밑창 가운데가 발목·발가락 가운데보다 앞으로(m, 기준 아바타)
        public float footLife = 1.6f;                           // 발자국이 사라지는 데 걸리는 시간(초)
        public float footIntensity = 1.0f;
        public int footPool = 12;
        public Material sparkleMaterial;                        // Scrun/GhostSparkle
        public float sparkleRate = 20f;                         // 초당 몸 둘레 반짝임 수
        public int stepSparkles = 3;                            // 발이 땅에 닿을 때 발 둘레에 더 뿌리는 수
        public Vector2 sparkleLife = new Vector2(0.55f, 1.1f);  // 수명(초)
        public Vector2 sparkleSize = new Vector2(0.07f, 0.13f); // 크기(m). 달리는 화면에서 고스트는 7–8m 앞이라 0.05m는 점으로만 보였음(12/02)
        public float sparkleSpread = 0.09f;                     // 뼈 둘레 퍼짐(m)
        public float sparkleRise = 0.14f;                       // 위로 떠오르는 속도(m/s)
        public float sparkleJitter = 0.12f;                     // 흩어지는 속도(m/s)
        public bool driveTime = true;

        static readonly int TimeId = Shader.PropertyToID("_GhostTime");
        static readonly int IntensityId = Shader.PropertyToID("_Intensity");

        class Slot { public Mesh[] meshes; public Vector3[] pos; public Quaternion[] rot; public bool valid; public float time; }
        class Print { public GameObject go; public Material mat; public float age = 999f; }
        class Foot { public Transform t, toes; public float side; public bool down = true; public float low = 999f; }
        static readonly int SideId = Shader.PropertyToID("_Side");

        SkinnedMeshRenderer[] skins;
        readonly List<Slot> slots = new List<Slot>();
        readonly List<MeshRenderer[]> echoRenderers = new List<MeshRenderer[]>();
        readonly List<Material> made = new List<Material>();
        readonly List<(SkinnedMeshRenderer smr, Material[] before)> auraAdded = new List<(SkinnedMeshRenderer, Material[])>();
        readonly List<GameObject> auraClones = new List<GameObject>();
        readonly List<Print> prints = new List<Print>();
        readonly List<Foot> feet = new List<Foot>();
        GameObject trailRoot, floor;
        Mesh quad;
        ParticleSystem sparkles;
        readonly List<(Transform t, float w)> sparkleBones = new List<(Transform, float)>();
        float sparkleAcc;
        float acc, clock;
        int nextPrint;
        bool built;

        public int Echoes => lags.Length;
        public int Prints { get; private set; }   // 지금까지 찍은 발자국 수(확인용)
        public int Sparkles { get; private set; } // 지금까지 뿌린 반짝임 수(확인용)

        public static GhostLook Attach(GameObject body, Material footprint) => Attach(body, null, null, footprint, null);

        public static GhostLook Attach(GameObject body, Material aura, Material floorMat, Material footprint, Material sparkle = null)
        {
            var g = body.GetComponent<GhostLook>();
            if (!g) g = body.AddComponent<GhostLook>();
            g.auraMaterial = aura; g.floorMaterial = floorMat; g.footprintMaterial = footprint; g.sparkleMaterial = sparkle;
            return g;
        }

        // 처음 만들기는 Start에서(Attach가 재질을 넣은 뒤). 다시 켜질 때는 보이기만 하고 비움
        void Start() { if (Application.isPlaying && !built) Build(); }
        void OnEnable() { if (built) { if (trailRoot) trailRoot.SetActive(true); ResetTrail(); } }
        void OnDisable() { if (trailRoot) trailRoot.SetActive(false); }
        void OnDestroy()
        {
            foreach (var (smr, before) in auraAdded) if (smr) smr.sharedMaterials = before;
            if (trailRoot) Kill(trailRoot);
            foreach (var s in slots) if (s.meshes != null) foreach (var m in s.meshes) if (m) Kill(m);
            foreach (var m in made) if (m) Kill(m);
            if (quad) Kill(quad);
            if (driveTime) Shader.SetGlobalFloat(TimeId, 0f);
        }

        static void Kill(Object o) { if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o); }

        static MeshRenderer NewRenderer(string n, Transform parent, Mesh mesh, Material m)
        {
            var go = new GameObject(n) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return r;
        }

        public void Build()
        {
            if (built) { if (trailRoot) trailRoot.SetActive(true); ResetTrail(); return; }
            built = true;
            var list = new List<SkinnedMeshRenderer>();
            foreach (var s in GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (s.sharedMesh && s.gameObject.activeInHierarchy) list.Add(s);
            skins = list.ToArray();
            quad = Quad();
            trailRoot = new GameObject(name + "_GhostTrail") { hideFlags = HideFlags.DontSave };   // 세계에 남는 것(발자국·잔상): 몸을 따라가지 않게 따로
            if (gameObject.scene.IsValid()) SceneManager.MoveGameObjectToScene(trailRoot, gameObject.scene);

            // 빛 번짐: 하위 메쉬가 하나면 재질을 하나 더 붙여 같은 메쉬를 한 번 더 그림, 여럿이면 같은 뼈를 쓰는 복제 렌더러
            if (auraMaterial)
                foreach (var s in skins)
                {
                    if (s.sharedMesh.subMeshCount == 1)
                    {
                        var before = s.sharedMaterials; var mats = new Material[before.Length + 1];
                        before.CopyTo(mats, 0); mats[before.Length] = auraMaterial; s.sharedMaterials = mats;
                        auraAdded.Add((s, before));
                    }
                    else
                    {
                        var go = new GameObject(s.name + "_Aura") { hideFlags = HideFlags.DontSave };
                        go.transform.SetParent(s.transform.parent, false);
                        go.transform.SetLocalPositionAndRotation(s.transform.localPosition, s.transform.localRotation); go.transform.localScale = s.transform.localScale;
                        var c = go.AddComponent<SkinnedMeshRenderer>();
                        c.sharedMesh = s.sharedMesh; c.bones = s.bones; c.rootBone = s.rootBone; c.localBounds = s.localBounds;
                        var mats = new Material[s.sharedMesh.subMeshCount]; for (int i = 0; i < mats.Length; i++) mats[i] = auraMaterial;
                        c.sharedMaterials = mats; c.shadowCastingMode = ShadowCastingMode.Off; c.receiveShadows = false;
                        auraClones.Add(go);
                    }
                }

            // 발: 켜져 있는 휴머노이드 애니메이터의 뼈로(러너 안에 꺼진 옛 아바타의 애니메이터가 있을 수 있음)
            Animator an = null;
            foreach (var a in GetComponentsInChildren<Animator>(true)) if (a.isHuman && a.gameObject.activeInHierarchy && a.avatar) { an = a; break; }
            if (an)
                foreach (var (b, toe, side) in new[] { (HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes, -1f), (HumanBodyBones.RightFoot, HumanBodyBones.RightToes, 1f) })
                {
                    var t = an.GetBoneTransform(b); if (t) feet.Add(new Foot { t = t, toes = an.GetBoneTransform(toe), side = side });
                }
            if (an && sparkleMaterial) BuildSparkles(an);
            if (footprintMaterial && feet.Count > 0)
                for (int i = 0; i < footPool; i++)
                {
                    var m = new Material(footprintMaterial) { name = footprintMaterial.name + "_Print" + i }; made.Add(m);
                    var r = NewRenderer("GhostPrint" + i, trailRoot.transform, quad, m);
                    r.gameObject.SetActive(false);
                    prints.Add(new Print { go = r.gameObject, mat = m });
                }

            if (floorMaterial)
            {
                floor = NewRenderer("GhostFloor", transform, quad, floorMaterial).gameObject;
                floor.transform.localPosition = new Vector3(0f, 0.04f, 0f);
                floor.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                floor.transform.localScale = new Vector3(floorSize.x, floorSize.y, 1f);
            }

            if (echoMaterial && lags.Length > 0 && skins.Length > 0)
            {
                float maxLag = 0f; foreach (var l in lags) maxLag = Mathf.Max(maxLag, l);
                int nSlots = Mathf.CeilToInt(maxLag / Mathf.Max(captureInterval, 0.005f)) + 2;
                for (int s = 0; s < nSlots; s++)
                {
                    var slot = new Slot { meshes = new Mesh[skins.Length], pos = new Vector3[skins.Length], rot = new Quaternion[skins.Length] };
                    for (int k = 0; k < skins.Length; k++) { slot.meshes[k] = new Mesh { name = "GhostEcho" }; slot.meshes[k].MarkDynamic(); }
                    slots.Add(slot);
                }
                for (int i = 0; i < lags.Length; i++)
                {
                    var m = new Material(echoMaterial) { name = echoMaterial.name + "_Echo" + i };
                    m.SetFloat("_Alpha", i < echoAlpha.Length ? echoAlpha[i] : echoAlpha[echoAlpha.Length - 1] * 0.5f);
                    m.SetFloat("_ZWritePre", 0f);
                    m.renderQueue = (int)RenderQueue.Transparent + 2 + i;
                    made.Add(m);
                    var rs = new MeshRenderer[skins.Length];
                    for (int k = 0; k < skins.Length; k++) { rs[k] = NewRenderer("Echo" + i + "_" + skins[k].name, trailRoot.transform, null, m); rs[k].enabled = false; }
                    echoRenderers.Add(rs);
                }
            }
            ResetTrail();
        }

        // 순간이동(고스트 처음 켤 때·되감기) 뒤에는 비움: 옛 자리에 발자국·잔상이 남지 않게
        public void ResetTrail()
        {
            foreach (var s in slots) s.valid = false;
            foreach (var rs in echoRenderers) foreach (var r in rs) r.enabled = false;
            foreach (var p in prints) { p.age = 999f; p.go.SetActive(false); }
            foreach (var f in feet) { f.down = true; f.low = 999f; }
            if (sparkles) sparkles.Clear(true);
            sparkleAcc = 0f;
            acc = captureInterval; clock = 0f;
        }

        public void SetTrailVisible(bool on) { if (trailRoot) trailRoot.SetActive(on); }
        // 보이기만 바꿈(오브젝트는 그대로): 파티클은 오브젝트가 꺼지면 지워져서, 미리보기에서 안을 번갈아 찍을 때는 이것을 씀
        public void SetEffectsVisible(bool on)
        {
            foreach (var p in prints) { var r = p.go.GetComponent<Renderer>(); if (r) r.enabled = on; }
            if (sparkles) { var r = sparkles.GetComponent<Renderer>(); if (r) r.enabled = on; }
            if (floor) { var r = floor.GetComponent<Renderer>(); if (r) r.enabled = on; }
        }
        public void SetFloorVisible(bool on) { if (floor) floor.SetActive(on); }
        public void SetAuraVisible(bool on)
        {
            foreach (var (smr, before) in auraAdded)
            {
                if (!smr) continue;
                if (on) { var mats = new Material[before.Length + 1]; before.CopyTo(mats, 0); mats[before.Length] = auraMaterial; smr.sharedMaterials = mats; }
                else smr.sharedMaterials = before;
            }
            foreach (var c in auraClones) if (c) c.SetActive(on);
        }

        void LateUpdate()
        {
            if (driveTime) Shader.SetGlobalFloat(TimeId, Time.time);
            Tick(Time.deltaTime);
        }

        public void Tick(float dt)
        {
            clock += dt;
            TickFeet(dt);
            TickSparkles(dt);
            TickEchoes(dt);
        }

        // 반짝임: 파티클 시스템은 직접 뿌리기만(내보내기·모양 끔), 세계 기준이라 뿌린 자리에 남음.
        // 수명 동안 두 번 반짝이며(색 곡선) 커졌다 작아짐(크기 곡선)
        void BuildSparkles(Animator an)
        {
            void Bone(HumanBodyBones b, float w) { var t = an.GetBoneTransform(b); if (t) sparkleBones.Add((t, w)); }
            Bone(HumanBodyBones.LeftFoot, 0.26f); Bone(HumanBodyBones.RightFoot, 0.26f);
            Bone(HumanBodyBones.LeftHand, 0.16f); Bone(HumanBodyBones.RightHand, 0.16f);
            var chest = an.GetBoneTransform(HumanBodyBones.UpperChest) ?? an.GetBoneTransform(HumanBodyBones.Chest) ?? an.GetBoneTransform(HumanBodyBones.Spine);
            if (chest) sparkleBones.Add((chest, 0.16f));
            if (sparkleBones.Count == 0) return;
            var go = new GameObject("GhostSparkles") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(trailRoot.transform, false);
            sparkles = go.AddComponent<ParticleSystem>();
            sparkles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = sparkles.main;
            main.playOnAwake = false; main.loop = true; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 96; main.startSpeed = 0f; main.startLifetime = 1f; main.startSize = 0.05f; main.gravityModifier = 0f;
            var em = sparkles.emission; em.enabled = false;
            var sh = sparkles.shape; sh.enabled = false;
            var col = sparkles.colorOverLifetime; col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.45f, 0.35f), new GradientAlphaKey(1f, 0.55f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(grad);
            var sz = sparkles.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(0.2f, 1f), new Keyframe(1f, 0.35f)));
            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = sparkleMaterial; rend.renderMode = ParticleSystemRenderMode.Billboard;
            rend.shadowCastingMode = ShadowCastingMode.Off; rend.receiveShadows = false;
            rend.lightProbeUsage = LightProbeUsage.Off; rend.reflectionProbeUsage = ReflectionProbeUsage.Off;
            sparkles.Play();
        }

        void EmitSparkle(Vector3 at, float spread, Vector3 extraVel)
        {
            var e = new ParticleSystem.EmitParams
            {
                position = at + Random.insideUnitSphere * spread,
                velocity = Random.insideUnitSphere * sparkleJitter + Vector3.up * sparkleRise + extraVel,
                startLifetime = Random.Range(sparkleLife.x, sparkleLife.y),
                startSize = Random.Range(sparkleSize.x, sparkleSize.y),
                startColor = Color.white,
            };
            sparkles.Emit(e, 1);
            Sparkles++;
        }

        void TickSparkles(float dt)
        {
            if (!sparkles || sparkleBones.Count == 0) return;
            sparkleAcc += dt * sparkleRate;
            float wSum = 0f; foreach (var b in sparkleBones) wSum += b.w;
            while (sparkleAcc >= 1f)
            {
                sparkleAcc -= 1f;
                float pick = Random.value * wSum; var bone = sparkleBones[0].t;
                foreach (var b in sparkleBones) { if (pick <= b.w) { bone = b.t; break; } pick -= b.w; }
                EmitSparkle(bone.position, sparkleSpread, Vector3.zero);
            }
            if (!Application.isPlaying) sparkles.Simulate(dt, true, false, false);   // 편집기 미리보기 촬영
        }

        // 발이 땅에 닿을 때 발 둘레 낮은 곳에 몇 개 더(옆으로 살짝 퍼짐)
        void StepSparkles(Foot f, float groundY)
        {
            if (!sparkles) return;
            for (int i = 0; i < stepSparkles; i++)
            {
                var at = f.t.position; at.y = groundY + 0.05f;
                var side = Random.insideUnitCircle * 0.25f;
                EmitSparkle(at, 0.06f, new Vector3(side.x, 0.08f, side.y));
            }
        }

        // 발이 땅에 닿는 순간: 발 높이(몸 원점 기준)가 최근 가장 낮은 높이 + 3cm 아래로 내려올 때. 7cm 위로 올라가야 다음 걸음으로 침
        void TickFeet(float dt)
        {
            float y0 = transform.position.y;
            foreach (var f in feet)
            {
                float h = f.t.position.y - y0;
                f.low = Mathf.Min(f.low + dt * 0.05f, h);
                if (f.down) { if (h > f.low + 0.07f) f.down = false; }
                else if (h < f.low + 0.03f) { f.down = true; Stamp(f, y0); StepSparkles(f, y0); }
            }
            foreach (var p in prints)
            {
                if (p.age >= footLife) continue;
                p.age += dt;
                if (p.age >= footLife) { p.go.SetActive(false); continue; }
                float k = p.age / footLife;
                p.mat.SetFloat(IntensityId, footIntensity * Mathf.Pow(1f - k, 1.6f) * Mathf.Clamp01(p.age / 0.08f + 0.35f));
            }
        }

        // 발자국 자리: 발목·발가락 뼈 가운데(땅 높이), 방향은 발목→발가락(발끝이 조금 벌어진 그대로), 크기는 뼈 길이 비율로
        void Stamp(Foot f, float groundY)
        {
            if (prints.Count == 0) return;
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
            p.age = 0f; p.mat.SetFloat(IntensityId, footIntensity * 0.35f); p.go.SetActive(true);
            Prints++;
        }

        void TickEchoes(float dt)
        {
            if (slots.Count == 0) return;
            acc += dt;
            if (acc >= captureInterval)
            {
                acc = Mathf.Min(acc - captureInterval, captureInterval);
                var s0 = slots[slots.Count - 1]; slots.RemoveAt(slots.Count - 1); slots.Insert(0, s0);
                for (int k = 0; k < skins.Length; k++)
                {
                    if (!skins[k]) continue;
                    skins[k].BakeMesh(s0.meshes[k], true);
                    s0.pos[k] = skins[k].transform.position; s0.rot[k] = skins[k].transform.rotation;
                }
                s0.valid = true; s0.time = clock;
            }
            for (int i = 0; i < echoRenderers.Count; i++)
            {
                float want = clock - lags[i]; Slot best = null; float bestD = float.MaxValue;
                foreach (var s in slots) { if (!s.valid) continue; float d = Mathf.Abs(s.time - want); if (d < bestD) { bestD = d; best = s; } }
                bool show = best != null && bestD <= captureInterval * 1.01f;
                var rs = echoRenderers[i];
                for (int k = 0; k < rs.Length; k++)
                {
                    rs[k].enabled = show;
                    if (!show) continue;
                    rs[k].GetComponent<MeshFilter>().sharedMesh = best.meshes[k];
                    rs[k].transform.SetPositionAndRotation(best.pos[k], best.rot[k]);
                }
            }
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
