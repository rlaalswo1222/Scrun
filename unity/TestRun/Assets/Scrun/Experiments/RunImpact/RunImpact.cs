using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Scrun
{
    // 임팩트 시안(12/03 상준 "달릴 때 얻을 수 있는 효과·임팩트, 착장도 실제로 디벨롭"). 인증 횟수(1·2·4·7·12회)로 여는 임팩트 5종의 제안.
    // 상준 취향(메모리 "달리는 화면 취향", "고스트 모양")을 지킴: 입자(먼지·반짝이) 없음, 번지는 빛 없음, 몸을 따라다니는 바닥 표식 없음.
    // 대신 형태와 움직임으로: 조명을 받는 재질, 걸음·속도에 맞춘 움직임. 뒤 4.6m 게임 카메라에서 알아보이고, 화면을 가리지 않게 짧게.
    //  StepLight 스텝 라이트: 운동화 밑창이 디딜 때마다 시안으로 켜졌다 꺼짐(신발 메쉬의 밑창 칸만 떼어 같은 뼈로 움직임)
    //  Ribbon   바람 리본: 두 손목에서 뒤로 흐르는 짧은 천 리본(꼬이며 앞뒤 면이 번갈아 보임, 0.4초 길이)
    //  Orbit    궤도 링: 허리 둘레 기울어진 링 + 링을 도는 작은 행성 둘(로고 C의 궤도 링)
    //  Buddy    꼬마 행성: 오른쪽 어깨 위에 떠서 따라오는 점토 행성(크레이터 + 시안 고리), 가끔 머리 둘레를 한 바퀴
    //  Cape     별 망토: 어깨에서 내려오는 짧은 망토(천 흉내), 바깥은 밤하늘 + 궤도 링 자수, 안은 브랜드 파랑
    // 2차(12/03 상준 "Figma 이름에 시안 맞추기"): Figma H-02·H-03·H-06·E-11·E-13과 프로토타입의 이름·순서 그대로 다시 만듦. 위 다섯은 1차 시안으로 남겨 둠.
    //  SparkTrail 스파크 트레일(인증 1회): 디딜 때 밑창이 켜지고, 두 발뒤꿈치에서 아주 짧은 빛 선이 그어짐
    //  WindMarks  바람 자국(2회): 두 손목에서 뒤로 흐르는 옅은 바람 결(1차 바람 리본을 투명한 공기 결로)
    //  FlameSteps 불꽃 발자국(4회): 디딘 자리에 밑창 모양 불씨 자국 + 그 위로 잠깐 솟았다 꺼지는 만화 불꽃(또렷한 테두리, 입자 아님)
    //  StarAura   별빛 오라(7회): 몸 둘레를 도는 각진 별 여섯 개(궤도 셋, 반짝일 때 크기만 살짝 커짐)
    //  BoltDash   번개 질주(12회): 두 발·두 손에서 뒤로 끌리는 지그재그 번개 선(계속 모양이 바뀜) + 디딜 때 밑창 번쩍
    //  모두 빛이 번지지 않게 밝기 1 이하의 또렷한 면으로 그림(블룸 문턱 아래).
    // 앱에 넣을 때: 러너 몸에 RunImpact.Attach(몸, 종류). 미리보기 촬영(에디터 배치)은 driveTime을 끄고 Tick(dt)을 직접, bakeSkins를 켬.
    public partial class RunImpact : MonoBehaviour
    {
        public enum Kind { None = 0, StepLight = 1, Ribbon = 2, Orbit = 3, Buddy = 4, Cape = 5, SparkTrail = 11, WindMarks = 12, FlameSteps = 13, StarAura = 14, BoltDash = 15, SparkMoment = 21, WindMoment = 22, FlameMoment = 23, StarMoment = 24, BoltMoment = 25, SparkGear = 31, WindGear = 32, FlameGear = 33, StarGear = 34, BoltGear = 35 }

        public Kind kind = Kind.None;
        public bool driveTime = true;
        public bool bakeSkins;                       // 에디터 배치처럼 스킨이 저절로 안 그려질 때 직접 구워 그림
        public bool lite;                            // 다른 러너(공동 맵 20명)용 작은 판: 소품·효과 종류는 그대로, 효과 개수 반·굵기 1.35배, 천 계산 반(12/03 7-3차)
        public bool gearOnly;                        // 효과 없이 소품만(비교 기준, 효과 끄기 설정용)
        public SkinnedMeshRenderer soleSource;      // 밑창을 떼어 올 신발 메쉬(비우면 켜진 Outfit 렌더러)
        public Color accent = new Color(0.239f, 0.851f, 1f);   // 시안 #3DD9FF(보상·진행 색)
        public Color brand = new Color(0.184f, 0.435f, 0.894f); // #2F6FE4
        public Color cream = new Color(0.95f, 0.87f, 0.62f);    // 꼬마 행성(치즈 달 레퍼런스)

        Animator an; Transform body;
        bool built;
        float time;
        GameObject worldRoot;
        readonly List<Object> owned = new List<Object>();

        public static RunImpact Attach(GameObject runner, Kind k)
        {
            var x = runner.GetComponent<RunImpact>();
            if (!x) x = runner.AddComponent<RunImpact>();
            x.Clear(); x.kind = k;
            return x;
        }

        void Start() { if (Application.isPlaying && !built) Build(); }
        void LateUpdate() { if (driveTime && built) Tick(Time.deltaTime); }
        void OnDestroy() => Clear();

        static void Kill(Object o) { if (!o) return; if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }

        public void Clear()
        {
            foreach (var o in owned) Kill(o);
            owned.Clear(); built = false; worldRoot = null;
            soles.Clear(); ribbons.Clear(); orbitParts.Clear(); buddy = null; cape = null;
            trails.Clear(); flames.Clear(); stars.Clear(); feet.Clear(); bursts.Clear(); heelFlames.Clear(); burstNext = 0;
            swooshes.Clear(); pulses.Clear(); bolts.Clear(); stepCount = 0; heelFlameOn = true;
            auras.Clear(); auraMat = null; ClearGear();
            localTrails.Clear(); calfMeshes.Clear(); bands.Clear(); forkMesh = null; forkMesh2 = null; momentT = -1f; soleStatic = false;
        }

        Transform Bone(HumanBodyBones b) => an && b != HumanBodyBones.LastBone ? an.GetBoneTransform(b) : null;

        public void Build()
        {
            Clear();
            an = null;
            foreach (var a in GetComponentsInChildren<Animator>(true)) if (a.isHuman && a.avatar && a.gameObject.activeInHierarchy) { an = a; break; }
            if (!an || kind == Kind.None) { built = true; return; }
            body = an.transform;
            worldRoot = new GameObject("RunImpact_" + kind) { hideFlags = HideFlags.DontSave };
            owned.Add(worldRoot);
            switch (kind)
            {
                case Kind.StepLight: BuildSoles(); break;
                case Kind.Ribbon: BuildRibbons(); break;
                case Kind.Orbit: BuildOrbit(); break;
                case Kind.Buddy: BuildBuddy(); break;
                case Kind.Cape: BuildCape(); break;
                // 4차(12/03 상준 "화려하다기보다 뭐가 자꾸 쫓아다니니까 정신 사나워"): 몸에 붙어 따라다니는 것(꼬리 선·도는 별·늘 타는 불꽃)을 빼고,
                // 디딜 때 그 자리에서 한 번 터지고 그 자리에 남았다가 사라지게(달리면 뒤로 지나감). 화려함은 그 한 순간에 모음
                case Kind.SparkTrail: soleTint = accent; BuildSoles(); BuildFeet(); BuildBursts(new Color(accent.r * 0.75f, accent.g * 0.92f, 1f), new Color(0.97f, 1f, 1f), 0.46f); break;
                case Kind.WindMarks: BuildFeet(); BuildSwooshes(); break;
                case Kind.FlameSteps: heelFlameOn = false; BuildFlames(); break;
                case Kind.StarAura: BuildFeet(); BuildStarPulses(); break;
                case Kind.BoltDash: soleTint = boltEdge; BuildSoles(); BuildFeet(); BuildBursts(boltEdge, boltCore, 0.50f); BuildBoltStrikes(); break;
                // 5차(12/03 조사 보고서 "임팩트를 몸이 아니라 순간에 입혀라", 상준 "두 가지 먼저"): 평소에는 밑창 색 하나, 순간(출발·구간 문·목표 달성)에만 1–3초 연출
                // 6차 오라 테두리(BuildAura)는 12/03 상준 "오라 테두리 빼, 맨 처음 기본으로 돌아가고 새로 구상"으로 뺌. 함수·셰이더(ScrunImpactAura)는 기록으로 남김
                case Kind.SparkMoment: soleTint = accent; soleStatic = true; BuildSoles(); BuildSparkMoment(); break;
                case Kind.WindMoment: soleTint = new Color(0.80f, 0.97f, 0.97f); soleStatic = true; BuildSoles(); break;
                case Kind.FlameMoment: soleTint = flameOuter; soleStatic = true; BuildSoles(); break;
                case Kind.StarMoment: soleTint = starGold; soleStatic = true; BuildSoles(); break;
                case Kind.BoltMoment: soleTint = boltYellow; soleStatic = true; BuildSoles(); BuildBoltMoment(); break;
                // 7차(12/03 상준 "오라 빼고 맨 처음 기본으로, 새로 구상" → 고른 방향 "몸에 입는 소품"): 빛 효과 대신 실제 물건이 몸에 달려 자연스럽게 움직임(RunImpact.Gear.cs)
                case Kind.SparkGear: case Kind.WindGear: case Kind.FlameGear: case Kind.StarGear: case Kind.BoltGear: BuildGear(); break;
            }
            built = true; time = 0f;
        }

        // 순간이동(처음 켤 때, 미리보기 장면 바꿀 때) 뒤에 꼬리·천을 지금 자리에서 다시 시작
        public void ResetSim()
        {
            foreach (var rb in ribbons) rb.hist.Clear();
            if (buddy != null) buddy.reset = true;
            if (cape != null) cape.reset = true;
            foreach (var s in soles) { s.low = 999f; s.down = true; s.glow = 0f; }
            foreach (var t in trails) t.hist.Clear();
            foreach (var f in feet) { f.low = 999f; f.down = true; }
            foreach (var f in flames) { f.age = 999f; f.print.SetActive(false); f.flame.SetActive(false); }
            foreach (var b in bursts) { b.age = 999f; b.t.gameObject.SetActive(false); }
            foreach (var w in swooshes) { w.age = 999f; w.t.gameObject.SetActive(false); }
            foreach (var pz in pulses) { pz.age = 999f; foreach (var st in pz.stars) st.gameObject.SetActive(false); }
            foreach (var bz in bolts) { bz.age = 999f; bz.mr.enabled = false; }
            stepCount = 0;
            momentT = -1f; foreach (var lt in localTrails) lt.hist.Clear(); foreach (var cl in cloths) cl.reset = true;
            sparks.Clear(); foreach (var sh in shed) { sh.age = 999f; sh.t.gameObject.SetActive(false); } foreach (var pf in puffs) { pf.age = 999f; pf.t.gameObject.SetActive(false); } posSet = false; runVel = Vector3.zero; foreach (var bd in bands) { bd.alive = false; bd.mr.enabled = false; }
        }

        public void Tick(float dt)
        {
            if (!built || !an) return;
            time += dt;
            switch (kind)
            {
                case Kind.StepLight: TickSoles(dt); break;
                case Kind.Ribbon: TickRibbons(dt); break;
                case Kind.Orbit: TickOrbit(dt); break;
                case Kind.Buddy: TickBuddy(dt); break;
                case Kind.Cape: TickCape(dt); break;
                case Kind.SparkTrail: TickSoles(dt); TickSteps(dt); TickBursts(dt); break;
                case Kind.WindMarks: TickSteps(dt); TickSwooshes(dt); break;
                case Kind.FlameSteps: TickSteps(dt); TickFlames(dt); break;
                case Kind.StarAura: TickSteps(dt); TickStarPulses(dt); break;
                case Kind.BoltDash: TickSoles(dt); TickSteps(dt); TickBursts(dt); TickBoltStrikes(dt); break;
                case Kind.SparkMoment: TickMoment(dt); TickSoles(dt); TickAura(); TickSparkMoment(dt); break;
                case Kind.WindMoment: case Kind.FlameMoment: case Kind.StarMoment: TickMoment(dt); TickSoles(dt); TickAura(); break;
                case Kind.BoltMoment: TickMoment(dt); TickSoles(dt); TickAura(); TickBoltMoment(dt); break;
                case Kind.SparkGear: case Kind.WindGear: case Kind.FlameGear: case Kind.StarGear: case Kind.BoltGear: TickGear(dt); break;
            }
            Shader.SetGlobalFloat(ImpactTimeId, time);
        }
        static readonly int ImpactTimeId = Shader.PropertyToID("_ImpactTime");

        // ------------------------------------------------------------------ 공통
        Material Lit(string n, Color c, float smooth, Color emission)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            var m = new Material(sh) { name = n, hideFlags = HideFlags.DontSave };
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f);
            if (emission.maxColorComponent > 0f) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emission); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
            owned.Add(m);
            return m;
        }

        MeshRenderer MakeRenderer(string n, Mesh mesh, Material mat, Transform parent, bool shadows)
        {
            var go = new GameObject(n) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent ? parent : worldRoot.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
            mr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            if (parent) owned.Add(go);   // 뼈 아래에 붙인 것도 지울 수 있게
            return mr;
        }

        static Mesh Sphere(float r, int lat, int lon)
        {
            var m = new Mesh { name = "ImpactSphere", hideFlags = HideFlags.DontSave };
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i <= lat; i++)
            {
                float a = Mathf.PI * i / lat;
                for (int j = 0; j <= lon; j++)
                {
                    float b = 2f * Mathf.PI * j / lon;
                    var d = new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b));
                    v.Add(d * r); n.Add(d);
                }
            }
            for (int i = 0; i < lat; i++)
                for (int j = 0; j < lon; j++)
                {
                    int a = i * (lon + 1) + j, b = a + lon + 1;
                    t.Add(a); t.Add(a + 1); t.Add(b); t.Add(a + 1); t.Add(b + 1); t.Add(b);
                }
            m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0); m.RecalculateBounds();
            return m;
        }

        // ================================================================== 2차: Figma 이름 5종
        public Color boltCore = new Color(0.96f, 0.99f, 1f);
        public Color boltEdge = new Color(0.22f, 0.56f, 1f);
        public Color flameOuter = new Color(1f, 0.45f, 0.16f), flameMid = new Color(1f, 0.70f, 0.24f), flameCore = new Color(1f, 0.95f, 0.66f);
        public Color starGold = new Color(1f, 0.86f, 0.52f), starCyan = new Color(0.72f, 0.94f, 1f);

        // ------------------------------------------------------------------ 끌리는 선(바람 결·빛 선·번개)
        const int TrailWind = 0, TrailSpark = 1, TrailBolt = 2;
        class Trail
        {
            public Transform bone, toward; public Vector3 offset; public int mode; public float life, width, phase, amp;
            public Color head, tail; public List<(Vector3 p, float t)> hist = new List<(Vector3, float)>(); public Mesh mesh;
            public float jitT = -1f; public Vector3[] jit = new Vector3[0]; public int seed;
        }
        readonly List<Trail> trails = new List<Trail>();

        Material RibbonMat(string n, float glow, float core, float unlit)
        {
            var m = new Material(Shader.Find("Scrun/ImpactRibbon")) { name = n, hideFlags = HideFlags.DontSave };
            m.SetFloat("_Glow", glow); m.SetFloat("_Core", core); m.SetFloat("_Unlit", unlit); m.SetColor("_CoreColor", boltCore);
            owned.Add(m); return m;
        }

        Trail AddTrail(HumanBodyBones b, HumanBodyBones toward, Vector3 offset, int mode, float life, float width, Color head, Color tail, Material mat, float phase, float amp = 0f)
            => AddTrail(Bone(b), Bone(toward), offset, mode, life, width, head, tail, mat, phase, amp);

        Trail AddTrail(Transform t, Transform toward, Vector3 offset, int mode, float life, float width, Color head, Color tail, Material mat, float phase, float amp = 0f)
        {
            if (!t) return null;
            var tr = new Trail { bone = t, toward = toward, offset = offset, mode = mode, life = life, width = width, head = head, tail = tail, phase = phase, amp = amp, seed = trails.Count * 7919 + 13 };
            tr.mesh = new Mesh { name = "Trail_" + t.name, hideFlags = HideFlags.DontSave }; tr.mesh.MarkDynamic(); owned.Add(tr.mesh);
            MakeRenderer("Trail_" + t.name, tr.mesh, mat, null, false);
            trails.Add(tr); return tr;
        }

        // 발 끝점: 발목에서 발뒤꿈치 쪽으로(발가락 반대) 조금, 땅 쪽으로 조금
        Vector3 TrailAnchor(Trail tr)
        {
            var p = tr.bone.position;
            if (tr.toward)
            {
                var d = tr.toward.position - p; d.y = 0f; if (d.sqrMagnitude > 1e-6f) d.Normalize(); else d = body.forward;
                p += d * tr.offset.z + Vector3.up * tr.offset.y + Vector3.Cross(Vector3.up, d) * tr.offset.x;
            }
            else p += body.right * tr.offset.x + Vector3.up * tr.offset.y + body.forward * tr.offset.z;
            return p;
        }

        void BuildSparkTrails()
        {
            var mat = RibbonMat("SparkTrail", 1f, 0.9f, 1f);
            // 밝은 구간(구름 위 흰 길)에서도 보이게 진한 시안 테두리 + 흰 심
            var head = new Color(accent.r * 0.8f, accent.g * 0.9f, 1f, 1f); var tail = new Color(brand.r, brand.g, brand.b, 0f);
            // 12/03 3차(상준 "효과가 약해서 더 키우면"): 발마다 선 둘(0.32초, 폭 6cm·4cm) + 디딜 때 불티 별
            foreach (var (f, tq, ph) in new[] { (HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes, 0f), (HumanBodyBones.RightFoot, HumanBodyBones.RightToes, 1f) })
            {
                AddTrail(f, tq, new Vector3(0.025f, -0.045f, -0.05f), TrailSpark, 0.36f, 0.080f, head, tail, mat, ph);
                AddTrail(f, tq, new Vector3(-0.03f, -0.02f, -0.02f), TrailSpark, 0.28f, 0.055f, head, tail, mat, ph + 0.5f);
            }
            BuildBursts(new Color(accent.r * 0.75f, accent.g * 0.92f, 1f), new Color(0.97f, 1f, 1f), 0.52f);
        }

        void BuildWindMarks()
        {
            var mat = RibbonMat("WindMarks", 0.75f, 0.45f, 0.45f);
            // 3차: 손목 둘 + 어깨 둘, 폭 11·9cm, 0.45초. 끝은 브랜드 파랑 쪽으로 가서 밝은 길에서도 보이게
            var head = new Color(0.92f, 0.98f, 1f, 0.97f); var tail = new Color(0.30f, 0.62f, 1f, 0f);
            AddTrail(HumanBodyBones.LeftHand, HumanBodyBones.LastBone, new Vector3(0f, 0f, -0.03f), TrailWind, 0.45f, 0.11f, head, tail, mat, 0f);
            AddTrail(HumanBodyBones.RightHand, HumanBodyBones.LastBone, new Vector3(0f, 0f, -0.03f), TrailWind, 0.45f, 0.11f, head, tail, mat, 1.7f);
            AddTrail(HumanBodyBones.LeftUpperArm, HumanBodyBones.LastBone, new Vector3(-0.03f, 0.02f, -0.06f), TrailWind, 0.40f, 0.09f, head, tail, mat, 0.9f);
            AddTrail(HumanBodyBones.RightUpperArm, HumanBodyBones.LastBone, new Vector3(0.03f, 0.02f, -0.06f), TrailWind, 0.40f, 0.09f, head, tail, mat, 2.6f);
        }

        void BuildBolts()
        {
            var mat = RibbonMat("BoltDash", 1f, 1f, 1f);
            var head = new Color(boltEdge.r, boltEdge.g, boltEdge.b, 1f); var tail = new Color(boltEdge.r * 0.6f, boltEdge.g * 0.7f, 1f, 0f);
            // 3차: 발마다 두 가닥(폭 7·4.5cm, 흔들림 9·7cm, 0.34초), 손 폭 5cm, 디딜 때 번개 별
            AddTrail(HumanBodyBones.LeftToes, HumanBodyBones.LastBone, Vector3.zero, TrailBolt, 0.34f, 0.070f, head, tail, mat, 0f, 0.09f);
            AddTrail(HumanBodyBones.RightToes, HumanBodyBones.LastBone, Vector3.zero, TrailBolt, 0.34f, 0.070f, head, tail, mat, 1f, 0.09f);
            AddTrail(HumanBodyBones.LeftFoot, HumanBodyBones.LastBone, new Vector3(0f, -0.03f, 0f), TrailBolt, 0.26f, 0.045f, head, tail, mat, 4f, 0.07f);
            AddTrail(HumanBodyBones.RightFoot, HumanBodyBones.LastBone, new Vector3(0f, -0.03f, 0f), TrailBolt, 0.26f, 0.045f, head, tail, mat, 5f, 0.07f);
            AddTrail(HumanBodyBones.LeftHand, HumanBodyBones.LastBone, Vector3.zero, TrailBolt, 0.26f, 0.050f, head, tail, mat, 2f, 0.065f);
            AddTrail(HumanBodyBones.RightHand, HumanBodyBones.LastBone, Vector3.zero, TrailBolt, 0.26f, 0.050f, head, tail, mat, 3f, 0.065f);
            BuildBursts(boltEdge, boltCore, 0.58f);
        }

        void TickTrails(float dt)
        {
            var cam = Camera.main;
            foreach (var tr in trails)
            {
                tr.hist.Insert(0, (TrailAnchor(tr), time));
                while (tr.hist.Count > 2 && time - tr.hist[tr.hist.Count - 1].t > tr.life) tr.hist.RemoveAt(tr.hist.Count - 1);
                if (tr.mode == TrailWind) BuildWindMesh(tr); else BuildLineMesh(tr, cam);
            }
        }

        // 바람 결: 1차 리본과 같은 방식(꼬임), 더 옅고 가늘게
        void BuildWindMesh(Trail tr)
        {
            var rb = new Ribbon { hand = tr.bone, phase = tr.phase, mesh = tr.mesh };
            rb.hist.AddRange(tr.hist);
            float keepLife = ribbonLife, keepW = ribbonWidth; Color keepA = accent, keepB = brand;
            ribbonLife = tr.life; ribbonWidth = tr.width; accent = tr.head; brand = tr.tail;
            BuildRibbonMesh(rb);
            ribbonLife = keepLife; ribbonWidth = keepW; accent = keepA; brand = keepB;
            // 1차 리본은 알파를 0.95에서 줄였음 → 바람 결은 머리 쪽 알파를 따로
            var c = tr.mesh.colors; var uv = tr.mesh.uv;
            for (int i = 0; i < c.Length; i++) { float k = uv[i].x; var col = Color.Lerp(tr.head, tr.tail, k); col.a = Mathf.Lerp(tr.head.a, 0f, Mathf.Pow(k, 0.8f)); c[i] = col; }
            tr.mesh.colors = c;
        }

        // 빛 선·번개: 카메라를 보는 얇은 띠. 번개는 호 길이마다 점을 다시 찍고 옆으로 들쭉날쭉(1/16초마다 새 모양)
        void BuildLineMesh(Trail tr, Camera cam)
        {
            var h = tr.hist; tr.mesh.Clear();
            if (h.Count < 2) return;
            var pts = new List<(Vector3 p, float age)>();
            if (tr.mode == TrailBolt)
            {
                const float Step = 0.055f; float carry = 0f;
                pts.Add((h[0].p, time - h[0].t));
                for (int i = 0; i < h.Count - 1; i++)
                {
                    var a = h[i].p; var b = h[i + 1].p; float L = Vector3.Distance(a, b);
                    float d = Step - carry;
                    while (d <= L) { float u = d / Mathf.Max(L, 1e-6f); pts.Add((Vector3.Lerp(a, b, u), Mathf.Lerp(time - h[i].t, time - h[i + 1].t, u))); d += Step; }
                    carry = L - (d - Step);
                }
                if (time - tr.jitT > 1f / 16f || tr.jit.Length < pts.Count)
                {
                    tr.jitT = time; tr.seed++;
                    var rnd = new System.Random(tr.seed * 31 + 7);
                    tr.jit = new Vector3[Mathf.Max(pts.Count, 64)];
                    for (int i = 0; i < tr.jit.Length; i++) tr.jit[i] = new Vector3((float)rnd.NextDouble() * 2f - 1f, (float)rnd.NextDouble() * 2f - 1f, (float)rnd.NextDouble() * 2f - 1f);
                }
            }
            else
            {
                for (int i = 0; i < h.Count - 1; i++)
                {
                    var a = h[Mathf.Max(0, i - 1)].p; var b = h[i].p; var c = h[i + 1].p; var d = h[Mathf.Min(h.Count - 1, i + 2)].p;
                    for (int k = 0; k < 3; k++) { float u = k / 3f; pts.Add((CatRom(a, b, c, d, u), Mathf.Lerp(time - h[i].t, time - h[i + 1].t, u))); }
                }
                pts.Add((h[h.Count - 1].p, time - h[h.Count - 1].t));
            }
            int n = pts.Count; if (n < 2) return;
            var camPos = cam ? cam.transform.position : body.position - body.forward * 4f + Vector3.up * 2f;
            var v = new Vector3[n * 2]; var nr = new Vector3[n * 2]; var col = new Color[n * 2]; var uvs = new Vector2[n * 2]; var tri = new int[(n - 1) * 6];
            for (int i = 0; i < n; i++)
            {
                float k = Mathf.Clamp01(pts[i].age / tr.life);
                var p = pts[i].p;
                var tan = i < n - 1 ? pts[i].p - pts[i + 1].p : pts[i - 1].p - pts[i].p; if (tan.sqrMagnitude < 1e-8f) tan = body.forward; tan.Normalize();
                var view = (camPos - p).normalized;
                var side = Vector3.Cross(tan, view); if (side.sqrMagnitude < 1e-6f) side = body.right; side.Normalize();
                float w;
                if (tr.mode == TrailBolt)
                {
                    if (i > 0) { var j = tr.jit[i % tr.jit.Length]; p += (side * j.x + Vector3.Cross(tan, side).normalized * j.y * 0.6f) * tr.amp * Mathf.Sin(Mathf.Min(1f, k * 1.6f + 0.15f) * Mathf.PI * 0.5f); }
                    w = tr.width * (0.55f + 0.45f * (1f - k));
                }
                else w = tr.width * Mathf.Pow(1f - k, 1.4f);
                v[i * 2] = p - side * w * 0.5f; v[i * 2 + 1] = p + side * w * 0.5f;
                nr[i * 2] = view; nr[i * 2 + 1] = view;
                var c = Color.Lerp(tr.head, tr.tail, k);
                float flick = tr.mode == TrailBolt ? (0.75f + 0.25f * Mathf.Sin(time * 47f + tr.phase * 3f)) : 1f;
                c.a = Mathf.Lerp(tr.head.a, tr.tail.a, Mathf.Pow(k, 0.7f)) * flick;
                col[i * 2] = c; col[i * 2 + 1] = c;
                uvs[i * 2] = new Vector2(k, 0f); uvs[i * 2 + 1] = new Vector2(k, 1f);
                if (i < n - 1) { int o = i * 6, a = i * 2; tri[o] = a; tri[o + 1] = a + 2; tri[o + 2] = a + 1; tri[o + 3] = a + 1; tri[o + 4] = a + 2; tri[o + 5] = a + 3; }
            }
            tr.mesh.vertices = v; tr.mesh.normals = nr; tr.mesh.colors = col; tr.mesh.uv = uvs; tr.mesh.triangles = tri; tr.mesh.RecalculateBounds();
        }

        // ------------------------------------------------------------------ 디딤 감지(불꽃 발자국)
        class FootTrack { public Transform foot, toes; public float side, low = 999f; public bool down = true; }
        readonly List<FootTrack> feet = new List<FootTrack>();
        void BuildFeet()
        {
            feet.Clear();
            var lf = Bone(HumanBodyBones.LeftFoot); var rf = Bone(HumanBodyBones.RightFoot);
            if (lf) feet.Add(new FootTrack { foot = lf, toes = Bone(HumanBodyBones.LeftToes), side = -1f });
            if (rf) feet.Add(new FootTrack { foot = rf, toes = Bone(HumanBodyBones.RightToes), side = 1f });
        }

        // ------------------------------------------------------------------ 불꽃 발자국
        class FlameStep { public GameObject print, flame; public Material pm, fm; public float age = 999f, size = 1f; }
        readonly List<FlameStep> flames = new List<FlameStep>();
        int flameNext;
        public float flameLife = 1.6f, flameTongue = 0.7f;   // 3차: 1.0·0.5 → 1.6·0.7

        static Mesh Quad(bool upright)
        {
            var m = new Mesh { name = upright ? "ImpactCard" : "ImpactPrint", hideFlags = HideFlags.DontSave };
            m.vertices = upright
                ? new[] { new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0f, 0f), new Vector3(-0.5f, 1f, 0f), new Vector3(0.5f, 1f, 0f) }
                : new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            m.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            m.normals = upright ? new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back } : new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            m.RecalculateBounds(); return m;
        }

        void BuildFlames()
        {
            BuildFeet();
            var sh = Shader.Find("Scrun/ImpactFlame");
            var pq = Quad(false); var fq = Quad(true); owned.Add(pq); owned.Add(fq);
            for (int i = 0; i < 8; i++)
            {
                var pm = new Material(sh) { name = "FlamePrint", hideFlags = HideFlags.DontSave }; pm.SetFloat("_Mode", 0f); owned.Add(pm);
                var fm = new Material(sh) { name = "FlameTongue", hideFlags = HideFlags.DontSave }; fm.SetFloat("_Mode", 1f); fm.SetFloat("_Seed", i * 1.37f); owned.Add(fm);
                foreach (var m in new[] { pm, fm }) { m.SetColor("_Outer", flameOuter); m.SetColor("_Mid", flameMid); m.SetColor("_CoreC", flameCore); }
                var p = MakeRenderer("FlamePrint_" + i, pq, pm, null, false).gameObject;
                var f = MakeRenderer("FlameTongue_" + i, fq, fm, null, false).gameObject;
                p.SetActive(false); f.SetActive(false);
                flames.Add(new FlameStep { print = p, flame = f, pm = pm, fm = fm });
            }
            // 3차: 발뒤꿈치에 붙어 늘 타는 작은 불꽃(달리는 내내 "불 붙은 발"). 4차에서 끔(따라다녀 정신 사나움)
            if (heelFlameOn) foreach (var f in feet)
            {
                var hm = new Material(sh) { name = "HeelFlame", hideFlags = HideFlags.DontSave }; hm.SetFloat("_Mode", 1f); hm.SetFloat("_Seed", f.side * 3.1f); owned.Add(hm);
                hm.SetColor("_Outer", flameOuter); hm.SetColor("_Mid", flameMid); hm.SetColor("_CoreC", flameCore);
                heelFlames.Add((f, MakeRenderer("HeelFlame", fq, hm, null, false).transform));
            }
        }
        readonly List<(FootTrack f, Transform t)> heelFlames = new List<(FootTrack, Transform)>();
        bool heelFlameOn = true;

        void TickFlames(float dt)
        {
            float y0 = transform.position.y;
            var cam = Camera.main;
            foreach (var s in flames)
            {
                if (s.age >= 900f) continue;
                s.age += dt;
                if (s.age > flameLife) { s.age = 999f; s.print.SetActive(false); s.flame.SetActive(false); continue; }
                float k = s.age / flameLife;
                s.pm.SetFloat("_Fade", Mathf.Pow(1f - k, 1.3f) * Mathf.Clamp01(s.age / 0.05f));
                // 불꽃: 0.07초에 솟고(조금 넘쳤다 돌아옴), 0.5초까지 작아지며 꺼짐
                float t = s.age / flameTongue;
                if (t >= 1f) s.flame.SetActive(false);
                else
                {
                    float grow = t < 0.14f ? Mathf.SmoothStep(0f, 1.12f, t / 0.14f) : Mathf.Lerp(1.12f, 0.0f, Mathf.Pow((t - 0.14f) / 0.86f, 1.3f));
                    s.flame.transform.localScale = new Vector3(0.36f * s.size * Mathf.Lerp(1f, 0.75f, t), 0.60f * s.size * grow, 1f);
                    if (cam) { var to = cam.transform.position - s.flame.transform.position; to.y = 0f; if (to.sqrMagnitude > 1e-6f) s.flame.transform.rotation = Quaternion.LookRotation(-to.normalized, Vector3.up); }
                    s.fm.SetFloat("_Fade", 1f - Mathf.SmoothStep(0.6f, 1f, t));
                }
            }
            foreach (var (f, t) in heelFlames)
            {
                var d = (f.toes ? f.toes.position : f.foot.position + body.forward * 0.1f) - f.foot.position; d.y = 0f; if (d.sqrMagnitude < 1e-6f) d = body.forward; d.Normalize();
                t.position = f.foot.position - d * 0.07f + Vector3.down * 0.06f;
                float up = Mathf.Clamp01((f.foot.position.y - y0 - f.low) / 0.12f);   // 발을 들수록 크게
                float fl = 1f + 0.12f * Mathf.Sin(time * 23f + f.side * 2f) + 0.08f * Mathf.Sin(time * 37f);
                t.localScale = new Vector3(0.27f, (0.32f + 0.24f * up) * fl, 1f);
                if (cam) { var to = cam.transform.position - t.position; to.y = 0f; if (to.sqrMagnitude > 1e-6f) t.rotation = Quaternion.LookRotation(-to.normalized, Vector3.up); }
            }
        }

        void StampFlame(FootTrack f, float groundY)
        {
            var s = flames[flameNext]; flameNext = (flameNext + 1) % flames.Count;
            var a = f.foot.position; var b = f.toes ? f.toes.position : a + body.forward * 0.1f;
            var dir = b - a; dir.y = 0f; float toe = dir.magnitude; if (toe < 1e-4f) { dir = body.forward; toe = 0.103f; } dir.Normalize();
            float scale = toe / 0.103f; s.size = Mathf.Clamp(scale, 0.7f, 1.5f);
            var c = Vector3.Lerp(a, b, 0.5f) + dir * (-0.011f * scale); c.y = groundY + 0.006f;
            s.print.transform.SetPositionAndRotation(c, Quaternion.LookRotation(dir, Vector3.up));
            s.print.transform.localScale = new Vector3(0.247f * scale * 1.35f, 1f, 0.295f * scale * 1.35f);
            s.pm.SetFloat("_Side", f.side);
            s.flame.transform.position = c + dir * (0.03f * scale);
            s.age = 0f; s.print.SetActive(true); s.flame.SetActive(true);
        }

        // ------------------------------------------------------------------ 별빛 오라
        class Star { public Transform t; public float r, h, tiltX, tiltZ, period, phase, size, spin; }
        readonly List<Star> stars = new List<Star>();

        // 각진 별(앞뒤가 솟은 다섯 꼭지 별, 면마다 정점을 따로 둬 보석처럼 각이 보임)
        static Mesh StarMesh(float r)
        {
            var m = new Mesh { name = "ImpactStar", hideFlags = HideFlags.DontSave };
            var rim = new Vector3[10];
            for (int i = 0; i < 10; i++) { float a = Mathf.PI * 0.5f + i * Mathf.PI / 5f; float rr = (i % 2 == 0) ? r : r * 0.46f; rim[i] = new Vector3(Mathf.Cos(a) * rr, Mathf.Sin(a) * rr, 0f); }
            var f = new Vector3(0, 0, -r * 0.42f); var bk = new Vector3(0, 0, r * 0.42f);
            var v = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i < 10; i++)
            {
                var a = rim[i]; var b = rim[(i + 1) % 10];
                v.Add(f); v.Add(b); v.Add(a); t.Add(v.Count - 3); t.Add(v.Count - 2); t.Add(v.Count - 1);
                v.Add(bk); v.Add(a); v.Add(b); t.Add(v.Count - 3); t.Add(v.Count - 2); t.Add(v.Count - 1);
            }
            m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        void BuildStars()
        {
            var gold = Lit("StarGold", starGold, 0.75f, starGold * 0.6f);
            var cyan = Lit("StarCyan", starCyan, 0.75f, starCyan * 0.6f);
            // 3차: 0.078·0.058 → 0.10·0.08·0.065, 궤도마다 셋(9개), 별마다 0.35초 빛 꼬리
            var big = StarMesh(0.10f); var mid = StarMesh(0.08f); var small = StarMesh(0.065f); owned.Add(big); owned.Add(mid); owned.Add(small);
            var tmat = RibbonMat("StarTrail", 1f, 0.6f, 1f);
            // 궤도 셋(가슴·허리·머리), 궤도마다 별 둘을 마주 보게
            var orbits = new[] { (0.40f, 0.40f, -22f, 14f, 2.6f), (0.44f, 0.08f, -12f, -24f, 3.2f), (0.37f, 0.78f, -30f, 22f, 2.2f) };
            for (int o = 0; o < orbits.Length; o++)
                for (int k = 0; k < 3; k++)
                {
                    var (r, h, tx, tz, per) = orbits[o];
                    bool g = (o + k) % 2 == 0;
                    var mr = MakeRenderer("Star_" + o + "_" + k, k == 0 ? big : k == 1 ? mid : small, g ? gold : cyan, null, true);
                    stars.Add(new Star { t = mr.transform, r = r + 0.04f, h = h, tiltX = tx, tiltZ = tz, period = per * (o == 1 ? -1f : 1f), phase = k * Mathf.PI * 2f / 3f + o * 1.1f, size = 1f, spin = 90f + 40f * o });
                    var c = g ? starGold : starCyan;
                    AddTrail(mr.transform, null, Vector3.zero, TrailSpark, 0.35f, k == 0 ? 0.05f : 0.038f, new Color(c.r, c.g, c.b, 0.9f), new Color(c.r, c.g, c.b, 0f), tmat, o + k);
                }
        }

        void TickStars(float dt)
        {
            var hips = Bone(HumanBodyBones.Hips); if (!hips) return;
            var cam = Camera.main;
            for (int i = 0; i < stars.Count; i++)
            {
                var s = stars[i];
                var c = hips.position + Vector3.up * s.h;
                var rot = Quaternion.LookRotation(body.forward, Vector3.up) * Quaternion.Euler(s.tiltX, 0f, s.tiltZ);
                float a = time * 2f * Mathf.PI / s.period + s.phase;
                s.t.position = c + rot * new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * s.r;
                // 반짝임: 크기만 잠깐 커졌다 돌아옴(별마다 다른 때)
                float tw = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(time * 2.3f + i * 1.9f)), 12f);
                s.t.localScale = Vector3.one * (0.9f + 0.35f * tw);
                var face = cam ? (cam.transform.position - s.t.position).normalized : -body.forward;
                s.t.rotation = Quaternion.LookRotation(-face, Vector3.up) * Quaternion.Euler(0f, Mathf.Sin(time * 1.7f + i) * 35f, time * s.spin);
            }
            TickTrails(dt);
        }

        // ------------------------------------------------------------------ 불티 별(스파크 트레일·번개 질주, 디딜 때 0.2초)
        class Burst { public Transform t; public Material m; public float age = 999f, rot, size; }
        readonly List<Burst> bursts = new List<Burst>();
        int burstNext;
        float burstSize = 0.36f;

        void BuildBursts(Color edge, Color core, float size)
        {
            var sh = Shader.Find("Scrun/ImpactFlame");
            var q = Quad(true); owned.Add(q); burstSize = size;
            for (int i = 0; i < 4; i++)
            {
                var m = new Material(sh) { name = "Burst", hideFlags = HideFlags.DontSave }; m.SetFloat("_Mode", 2f); m.SetFloat("_Seed", i * 2.3f);
                m.SetColor("_Outer", edge); m.SetColor("_Mid", Color.Lerp(edge, core, 0.5f)); m.SetColor("_CoreC", core); owned.Add(m);
                var mr = MakeRenderer("Burst_" + i, q, m, null, false); mr.gameObject.SetActive(false);
                bursts.Add(new Burst { t = mr.transform, m = m });
            }
        }

        void SpawnBurst(Vector3 at, float scale = 1f)
        {
            if (bursts.Count == 0) return;
            var b = bursts[burstNext]; burstNext = (burstNext + 1) % bursts.Count;
            b.t.position = at; b.size = scale;
            b.age = 0f; b.rot = (burstNext * 37f) % 60f - 30f; b.t.gameObject.SetActive(true);
        }

        void TickBursts(float dt)
        {
            var cam = Camera.main;
            foreach (var b in bursts)
            {
                if (b.age >= 900f) continue;
                b.age += dt; float t = b.age / 0.22f;
                if (t >= 1f) { b.age = 999f; b.t.gameObject.SetActive(false); continue; }
                float sz = burstSize * Mathf.Max(b.size, 0.1f) * (t < 0.3f ? Mathf.SmoothStep(0.2f, 1.1f, t / 0.3f) : Mathf.Lerp(1.1f, 0.7f, (t - 0.3f) / 0.7f));
                b.t.localScale = new Vector3(sz, sz, 1f);
                if (cam) { var to = cam.transform.position - b.t.position; if (to.sqrMagnitude > 1e-6f) b.t.rotation = Quaternion.LookRotation(-to.normalized, Vector3.up) * Quaternion.Euler(0f, 0f, b.rot); }
                b.t.position += Vector3.zero;
                b.m.SetFloat("_Fade", 1f - Mathf.SmoothStep(0.55f, 1f, t));
            }
        }

        // ================================================================== 4차: 디딘 자리에서 터지고 남는 임팩트
        int stepCount;

        // 디딤 감지(발 둘): 디딜 때마다 OnStep
        void TickSteps(float dt)
        {
            float y0 = transform.position.y;
            foreach (var f in feet)
            {
                float h = f.foot.position.y - y0;
                f.low = Mathf.Min(f.low + dt * 0.05f, h);
                if (f.down) { if (h > f.low + 0.07f) f.down = false; }
                else if (h < f.low + 0.03f) { f.down = true; OnStep(f, y0); }
            }
        }

        void OnStep(FootTrack f, float y0)
        {
            stepCount++;
            var toe = f.toes ? f.toes.position : f.foot.position + body.forward * 0.1f;
            var d = toe - f.foot.position; d.y = 0f; if (d.sqrMagnitude < 1e-6f) d = body.forward; d.Normalize();
            var ground = new Vector3(f.foot.position.x, y0, f.foot.position.z);
            switch (kind)
            {
                case Kind.SparkTrail: SpawnBurst(ground - d * 0.10f + body.right * (f.side * 0.05f) + Vector3.up * 0.01f, 1.3f); break;
                case Kind.WindMarks: SpawnSwoosh(ground + body.right * (f.side * 0.30f) - body.forward * 0.05f + Vector3.up * 0.12f, f.side); break;
                case Kind.FlameSteps: StampFlame(f, y0); break;
                case Kind.StarAura: if (stepCount % 4 == 0) SpawnStarPulse(); break;
                case Kind.SparkGear: case Kind.FlameGear: case Kind.BoltGear: GearStep(f); break;
                case Kind.BoltDash:
                    if (stepCount % 2 == 0)
                    {
                        // 몸에 가리지 않게 디딘 발 바깥·조금 뒤에 비스듬히 내리꽂힘
                        var at = ground + body.right * (f.side * 0.34f) - body.forward * 0.12f;
                        SpawnBolt(at, f.side); SpawnBurst(at + Vector3.up * 0.01f, 1.25f);
                    }
                    break;
            }
        }

        // ------------------------------------------------------------------ 바람 자국: 디딘 발 바깥에 세워지는 바람 결 두 줄(0.1초에 그려지고 0.45초에 사라짐, 그 자리에 남음)
        class Swoosh { public Transform t; public Material m; public float age = 999f; }
        readonly List<Swoosh> swooshes = new List<Swoosh>();
        int swooshNext;

        void BuildSwooshes()
        {
            var sh = Shader.Find("Scrun/ImpactFlame");
            var q = Quad(true); owned.Add(q);
            for (int i = 0; i < 4; i++)
            {
                var m = new Material(sh) { name = "Swoosh", hideFlags = HideFlags.DontSave }; m.SetFloat("_Mode", 3f);
                m.SetColor("_Outer", new Color(0.36f, 0.72f, 1f)); m.SetColor("_Mid", new Color(0.70f, 0.90f, 1f)); m.SetColor("_CoreC", new Color(0.97f, 0.99f, 1f)); owned.Add(m);
                var mr = MakeRenderer("Swoosh_" + i, q, m, null, false); mr.gameObject.SetActive(false);
                swooshes.Add(new Swoosh { t = mr.transform, m = m });
            }
        }

        void SpawnSwoosh(Vector3 at, float side)
        {
            if (swooshes.Count == 0) return;
            var w = swooshes[swooshNext]; swooshNext = (swooshNext + 1) % swooshes.Count;
            w.t.position = at; w.t.localScale = new Vector3(0.78f, 0.56f, 1f);
            // 카메라를 봄(처음엔 길과 나란히 세웠다가 뒤 카메라에서 선 하나로만 보였음). 결은 몸 쪽에서 바깥으로 그려짐
            var cam = Camera.main;
            var to = cam ? cam.transform.position - at : -body.forward; to.y = 0f;
            w.t.rotation = Quaternion.LookRotation(to.sqrMagnitude > 1e-6f ? -to.normalized : body.forward, Vector3.up);
            w.m.SetFloat("_Side", side);
            w.age = 0f; w.t.gameObject.SetActive(true);
        }

        void TickSwooshes(float dt)
        {
            foreach (var w in swooshes)
            {
                if (w.age >= 900f) continue;
                w.age += dt; float t = w.age / 0.55f;
                if (t >= 1f) { w.age = 999f; w.t.gameObject.SetActive(false); continue; }
                w.m.SetFloat("_Prog", Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(w.age / 0.12f)));
                w.m.SetFloat("_Fade", 1f - Mathf.SmoothStep(0.35f, 1f, t));
            }
        }

        // ------------------------------------------------------------------ 별빛 오라: 네 걸음마다 몸 둘레에서 별 여섯이 둥글게 퍼졌다 사라짐(그 자리에 남음)
        class StarPulse { public Transform[] stars; public Vector3 center; public Quaternion rot; public float age = 999f; }
        readonly List<StarPulse> pulses = new List<StarPulse>();
        int pulseNext;

        void BuildStarPulses()
        {
            var gold = Lit("StarGold", starGold, 0.75f, starGold * 0.6f);
            var cyan = Lit("StarCyan", starCyan, 0.75f, starCyan * 0.6f);
            var mesh = StarMesh(0.085f); owned.Add(mesh);
            for (int k = 0; k < 2; k++)
            {
                var pz = new StarPulse { stars = new Transform[6] };
                for (int i = 0; i < 6; i++) { var mr = MakeRenderer("PulseStar_" + k + "_" + i, mesh, i % 2 == 0 ? gold : cyan, null, false); mr.gameObject.SetActive(false); pz.stars[i] = mr.transform; }
                pulses.Add(pz);
            }
        }

        void SpawnStarPulse()
        {
            var hips = Bone(HumanBodyBones.Hips); if (!hips || pulses.Count == 0) return;
            var pz = pulses[pulseNext]; pulseNext = (pulseNext + 1) % pulses.Count;
            pz.center = hips.position + Vector3.up * 0.25f;
            pz.rot = Quaternion.LookRotation(body.forward, Vector3.up) * Quaternion.Euler(-18f, 0f, 0f);
            pz.age = 0f; foreach (var st in pz.stars) st.gameObject.SetActive(true);
        }

        void TickStarPulses(float dt)
        {
            var cam = Camera.main;
            foreach (var pz in pulses)
            {
                if (pz.age >= 900f) continue;
                pz.age += dt; float t = pz.age / 0.75f;
                if (t >= 1f) { pz.age = 999f; foreach (var st in pz.stars) st.gameObject.SetActive(false); continue; }
                float r = Mathf.Lerp(0.30f, 0.62f, 1f - Mathf.Pow(1f - t, 2.2f));
                float sc = t < 0.18f ? Mathf.SmoothStep(0f, 1.15f, t / 0.18f) : Mathf.Lerp(1.15f, 0f, Mathf.Pow((t - 0.18f) / 0.82f, 1.6f));
                for (int i = 0; i < pz.stars.Length; i++)
                {
                    float a = i * Mathf.PI * 2f / pz.stars.Length + t * 0.9f;
                    var st = pz.stars[i];
                    st.position = pz.center + pz.rot * new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r + Vector3.up * (t * 0.10f);
                    st.localScale = Vector3.one * sc;
                    var face = cam ? (cam.transform.position - st.position).normalized : -body.forward;
                    st.rotation = Quaternion.LookRotation(-face, Vector3.up) * Quaternion.Euler(0f, 0f, t * 140f + i * 30f);
                }
            }
        }

        // ------------------------------------------------------------------ 번개 질주: 두 걸음마다 디딘 자리에 번개 한 줄기가 내리꽂힘(0.16초, 그 자리) + 번개 별
        class BoltStrike { public Mesh mesh; public MeshRenderer mr; public Vector3 at, top; public float age = 999f, jitT; public int seed; }
        readonly List<BoltStrike> bolts = new List<BoltStrike>();
        int boltNext;

        void BuildBoltStrikes()
        {
            var mat = RibbonMat("BoltStrike", 1f, 0.45f, 1f);   // 흰 심을 줄여 밝은 구름 구간에서도 파란 번개로 보이게
            for (int i = 0; i < 2; i++)
            {
                var m = new Mesh { name = "BoltStrike", hideFlags = HideFlags.DontSave }; m.MarkDynamic(); owned.Add(m);
                var mr = MakeRenderer("BoltStrike_" + i, m, mat, null, false); mr.enabled = false;
                bolts.Add(new BoltStrike { mesh = m, mr = mr, seed = i * 101 });
            }
        }

        void SpawnBolt(Vector3 at, float side)
        {
            if (bolts.Count == 0) return;
            var b = bolts[boltNext]; boltNext = (boltNext + 1) % bolts.Count;
            b.at = at; b.top = at + Vector3.up * 1.9f + body.right * (side * 0.45f) + body.forward * 0.25f;
            b.age = 0f; b.jitT = -1f; b.seed += 17; b.mr.enabled = true;
        }

        void TickBoltStrikes(float dt)
        {
            var cam = Camera.main;
            foreach (var b in bolts)
            {
                if (b.age >= 900f) continue;
                b.age += dt; float t = b.age / 0.18f;
                if (t >= 1f) { b.age = 999f; b.mr.enabled = false; continue; }
                if (b.age - b.jitT > 0.06f) { b.jitT = b.age; b.seed++; }
                BuildBoltStrikeMesh(b, cam, t);
            }
        }

        void BuildBoltStrikeMesh(BoltStrike b, Camera cam, float t)
        {
            const int N = 16;
            var rnd = new System.Random(b.seed * 7 + 3);
            var camPos = cam ? cam.transform.position : b.at - body.forward * 4f + Vector3.up * 2f;
            var side = Vector3.Cross(Vector3.up, (camPos - b.at).normalized); if (side.sqrMagnitude < 1e-6f) side = body.right; side.Normalize();
            var v = new Vector3[N * 2 + 2]; var nr = new Vector3[v.Length]; var col = new Color[v.Length]; var uv = new Vector2[v.Length]; var tri = new int[N * 6];
            var head = new Color(boltEdge.r, boltEdge.g, boltEdge.b, 1f);
            float fade = 1f - Mathf.SmoothStep(0.55f, 1f, t);
            for (int i = 0; i <= N; i++)
            {
                float u = i / (float)N;                       // 0 위 → 1 땅
                var p = Vector3.Lerp(b.top, b.at, u);
                if (i > 0 && i < N) p += side * (((float)rnd.NextDouble() * 2f - 1f) * 0.16f * Mathf.Sin(u * Mathf.PI));
                float w = Mathf.Lerp(0.03f, 0.12f, u);         // 위는 가늘게, 땅에 닿는 쪽이 굵게
                v[i * 2] = p - side * w * 0.5f; v[i * 2 + 1] = p + side * w * 0.5f;
                var view = (camPos - p).normalized; nr[i * 2] = view; nr[i * 2 + 1] = view;
                var c = head; c.a = fade * Mathf.Lerp(0.55f, 1f, u); col[i * 2] = c; col[i * 2 + 1] = c;
                uv[i * 2] = new Vector2(u, 0f); uv[i * 2 + 1] = new Vector2(u, 1f);
                if (i < N) { int o = i * 6, a = i * 2; tri[o] = a; tri[o + 1] = a + 2; tri[o + 2] = a + 1; tri[o + 3] = a + 1; tri[o + 4] = a + 2; tri[o + 5] = a + 3; }
            }
            b.mesh.Clear(); b.mesh.vertices = v; b.mesh.normals = nr; b.mesh.colors = col; b.mesh.uv = uv; b.mesh.triangles = tri; b.mesh.RecalculateBounds();
        }

        // ================================================================== 5차: 순간 연출
        // 쉼: 밑창 색 하나(움직이지 않음). 순간: 예비(몸, 0.15–0.3초) → 절정(1–3프레임) → 소멸(세상, 0.5–1초). 기본판 1.5–1.6초, 큰판 2.5–2.6초
        // 앱에서는 구간 알림(D-24·D-25)·출발(D-10 GO) 때 TriggerMoment(false), 목표 달성(D-19) 때 TriggerMoment(true) [팀 확인]
        public Color boltYellow = new Color(1f, 0.82f, 0.22f);
        bool soleStatic;
        float momentT = -1f; bool momentBig;
        public bool MomentActive => momentT >= 0f;
        float MomentLength => kind == Kind.SparkMoment ? (momentBig ? 2.5f : 1.5f) : (momentBig ? 2.6f : 1.6f);

        public void TriggerMoment(bool big)
        {
            if (!built) return;
            momentBig = big; momentT = 0f;
            if (kind == Kind.BoltMoment) { boltStrikes = 0; forkT = -1f; }
        }

        void TickMoment(float dt)
        {
            if (momentT < 0f) return;
            momentT += dt;
            if (momentT > MomentLength + 1.2f) momentT = -1f;   // 소멸이 끝날 때까지 기다렸다 쉼으로
        }

        // 밑창 밝기: 예비에 차오르고 연출 동안 유지, 끝나면 쉼으로
        float MomentSoleGlow()
        {
            if (momentT < 0f) return 0f;
            float L = MomentLength;
            if (momentT < 0.2f) return Mathf.SmoothStep(0f, 1f, momentT / 0.2f);
            if (momentT < L) return 1f;
            return Mathf.Clamp01(1f - (momentT - L) / 0.4f);
        }

        // 몸 기준 띠(몸과 함께 감, 뒤로 끌리지 않음): 점을 러너 기준 좌표로 쌓아 두고 그릴 때 지금 몸 자리로 옮김
        class LocalTrail { public Transform bone, toward; public float side; public List<(Vector3 p, float t)> hist = new List<(Vector3, float)>(); public Mesh mesh; }
        readonly List<LocalTrail> localTrails = new List<LocalTrail>();
        const float SparkLife = 0.24f;

        void BuildSparkMoment()
        {
            var mat = RibbonMat("SparkMoment", 1f, 0.75f, 1f);
            foreach (var (f, tq, side) in new[] { (HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes, -1f), (HumanBodyBones.RightFoot, HumanBodyBones.RightToes, 1f) })
            {
                var lt = new LocalTrail { bone = Bone(f), toward = Bone(tq), side = side, mesh = new Mesh { name = "SparkMoment", hideFlags = HideFlags.DontSave } };
                if (!lt.bone) continue;
                lt.mesh.MarkDynamic(); owned.Add(lt.mesh);
                MakeRenderer("SparkMoment_" + f, lt.mesh, mat, null, false);
                localTrails.Add(lt);
            }
        }

        Vector3 HeelPoint(LocalTrail lt)
        {
            var d = (lt.toward ? lt.toward.position : lt.bone.position + body.forward * 0.1f) - lt.bone.position; d.y = 0f; if (d.sqrMagnitude < 1e-6f) d = body.forward; d.Normalize();
            return lt.bone.position - d * 0.05f + Vector3.down * 0.045f;
        }

        // 발목을 도는 초승달 고리(230°, 초당 2바퀴). 뒤가 낮게 기울여 위 뒤 카메라에서 타원으로 보임
        //  기본판: 0.15초에 크게 튀어나왔다 줄어 1.5초 돌고, 끝나면 넓어지며 0.3초에 사라짐. 큰판: 마지막 0.8초에 무릎 높이로 오르며 넓어짐
        void TickSparkMoment(float dt)
        {
            float L = MomentLength;
            for (int f = 0; f < localTrails.Count; f++)
            {
                var lt = localTrails[f];
                if (momentT < 0.12f || momentT > L + 0.3f) { lt.mesh.Clear(); continue; }
                float t = momentT - 0.12f;
                float r = t < 0.15f ? Mathf.Lerp(0.32f, 0.20f, Mathf.SmoothStep(0f, 1f, t / 0.15f)) : 0.20f;
                float h = 0.07f, alpha = 1f;
                if (momentBig && momentT > L - 0.8f) { float u = Mathf.Clamp01((momentT - (L - 0.8f)) / 0.8f); h = Mathf.Lerp(0.07f, 0.38f, u); r = Mathf.Lerp(0.20f, 0.30f, u); }
                if (momentT > L) { float u = (momentT - L) / 0.3f; r += 0.14f * u; alpha = 1f - u; }
                var c0 = new Vector3(lt.bone.position.x, transform.position.y + h, lt.bone.position.z);
                var rot = Quaternion.LookRotation(body.forward, Vector3.up) * Quaternion.Euler(-24f, 0f, 0f);
                float head = t * Mathf.PI * 4f * lt.side + (lt.side > 0 ? 0f : Mathf.PI);
                var pts = new List<(Vector3 p, float k)>();
                const int N = 26; const float Span = 4.0f;   // 약 230°
                for (int i = 0; i < N; i++)
                {
                    float k = i / (N - 1f);
                    float a = head - lt.side * k * Span;
                    pts.Add((c0 + rot * new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r, k));
                }
                float a0 = alpha;
                BuildStrip(lt.mesh, pts, k => 0.072f * Mathf.Pow(1f - k, 0.8f), k => { var c = Color.Lerp(new Color(0.70f, 0.95f, 1f), accent, k); c.a = a0 * Mathf.Pow(1f - k, 0.9f); return c; });
            }
        }

        void TickSparkMomentRibbon(float dt)
        {
            float L = MomentLength;
            bool emit = momentT >= 0.15f && momentT <= L;
            var tr = transform;
            foreach (var lt in localTrails)
            {
                if (emit)
                {
                    var p = HeelPoint(lt);
                    // 큰판 마지막 0.7초: 두 리본이 발목 높이에서 한 바퀴 휘감기고 끊김
                    if (momentBig && momentT > L - 0.7f)
                    {
                        float u = (momentT - (L - 0.7f)) / 0.7f;
                        float a = u * Mathf.PI * 2.4f * lt.side + (lt.side > 0 ? 0f : Mathf.PI);
                        var c = new Vector3(lt.bone.position.x, tr.position.y + 0.09f, lt.bone.position.z);
                        p = c + (body.right * Mathf.Cos(a) + body.forward * Mathf.Sin(a)) * Mathf.Lerp(0.10f, 0.20f, u);
                    }
                    lt.hist.Insert(0, (tr.InverseTransformPoint(p), time));
                }
                while (lt.hist.Count > 0 && time - lt.hist[lt.hist.Count - 1].t > SparkLife) lt.hist.RemoveAt(lt.hist.Count - 1);
                var pts = new List<(Vector3 p, float k)>();
                foreach (var (lp, t0) in lt.hist) pts.Add((tr.TransformPoint(lp), Mathf.Clamp01((time - t0) / SparkLife)));
                float w = momentBig && momentT > L - 0.7f ? 0.085f : 0.07f;
                BuildStrip(lt.mesh, pts, k => w * Mathf.Pow(1f - k, 1.2f), k => { var c = Color.Lerp(new Color(0.62f, 0.93f, 1f), accent, k); c.a = Mathf.Pow(1f - k, 1.1f); return c; });
            }
        }

        // 점 목록을 카메라를 보는 띠로(점마다 폭·색)
        void BuildStrip(Mesh mesh, List<(Vector3 p, float k)> pts, System.Func<float, float> width, System.Func<float, Color> color)
        {
            mesh.Clear();
            int n = pts.Count; if (n < 2) return;
            var cam = Camera.main; var camPos = cam ? cam.transform.position : body.position - body.forward * 4f + Vector3.up * 2f;
            var v = new Vector3[n * 2]; var nr = new Vector3[n * 2]; var col = new Color[n * 2]; var uv = new Vector2[n * 2]; var tri = new int[(n - 1) * 6];
            for (int i = 0; i < n; i++)
            {
                var p = pts[i].p; float k = pts[i].k;
                var tan = i < n - 1 ? pts[i].p - pts[i + 1].p : pts[i - 1].p - pts[i].p; if (tan.sqrMagnitude < 1e-8f) tan = body.forward; tan.Normalize();
                var view = (camPos - p).normalized;
                var side = Vector3.Cross(tan, view); if (side.sqrMagnitude < 1e-6f) side = body.right; side.Normalize();
                float w = width(k);
                v[i * 2] = p - side * w * 0.5f; v[i * 2 + 1] = p + side * w * 0.5f;
                nr[i * 2] = view; nr[i * 2 + 1] = view;
                var c = color(k); col[i * 2] = c; col[i * 2 + 1] = c;
                uv[i * 2] = new Vector2(k, 0f); uv[i * 2 + 1] = new Vector2(k, 1f);
                if (i < n - 1) { int o = i * 6, a = i * 2; tri[o] = a; tri[o + 1] = a + 2; tri[o + 2] = a + 1; tri[o + 3] = a + 1; tri[o + 4] = a + 2; tri[o + 5] = a + 3; }
            }
            mesh.vertices = v; mesh.normals = nr; mesh.colors = col; mesh.uv = uv; mesh.triangles = tri; mesh.RecalculateBounds();
        }

        // ------------------------------------------------------------------ 번개 질주(5차): 종아리 전기(예비) → 발에서 앞 길로 7m 번개 띠(절정) → 그 위를 달리고 조각나 사라짐
        class Band { public Mesh mesh; public MeshRenderer mr; public bool alive; public float born; public List<Vector3> pts = new List<Vector3>(); public float[] die; public int seed; }
        readonly List<Band> bands = new List<Band>();
        readonly List<(Mesh mesh, MeshRenderer mr, Transform upper, Transform lower)> calfMeshes = new List<(Mesh, MeshRenderer, Transform, Transform)>();
        Mesh forkMesh, forkMesh2; MeshRenderer forkMr, forkMr2; float forkT = -1f; Vector3 forkAt;
        int boltStrikes;
        const float BandLen = 9f, BandStep = 0.22f;   // 뒤 4.6m 카메라에서 2등신 머리가 앞 길 약 10m를 가려서, 띠는 몸 바깥 옆 길로 뻗음

        void BuildBoltMoment()
        {
            var mat = RibbonMat("BoltMoment", 1f, 0.6f, 1f);
            foreach (var (up, lo) in new[] { (HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot), (HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot) })
            {
                var m = new Mesh { name = "Calf", hideFlags = HideFlags.DontSave }; m.MarkDynamic(); owned.Add(m);
                var mr = MakeRenderer("Calf_" + up, m, mat, null, false); mr.enabled = false;
                calfMeshes.Add((m, mr, Bone(up), Bone(lo)));
            }
            for (int i = 0; i < 2; i++)
            {
                var m = new Mesh { name = "BoltBand", hideFlags = HideFlags.DontSave }; m.MarkDynamic(); owned.Add(m);
                var mr = MakeRenderer("BoltBand_" + i, m, mat, null, false); mr.enabled = false;
                bands.Add(new Band { mesh = m, mr = mr, seed = 7 + i * 31 });
            }
            forkMesh = new Mesh { name = "BoltFork", hideFlags = HideFlags.DontSave }; forkMesh.MarkDynamic(); owned.Add(forkMesh);
            forkMr = MakeRenderer("BoltFork", forkMesh, mat, null, false); forkMr.enabled = false;
            forkMesh2 = new Mesh { name = "BoltFork2", hideFlags = HideFlags.DontSave }; forkMesh2.MarkDynamic(); owned.Add(forkMesh2);
            forkMr2 = MakeRenderer("BoltFork2", forkMesh2, mat, null, false); forkMr2.enabled = false;
        }

        Color BoltColor(float a) { var c = new Color(0.16f, 0.42f, 1f); c.a = a; return c; }

        void TickBoltMoment(float dt)
        {
            var rc = GetComponent<RunnerController>();
            // 예비: 0–0.3초 종아리에 얇은 전기(나선 지그재그), 1/20초마다 모양이 바뀜
            bool calf = momentT >= 0f && momentT < 0.32f || (momentBig && momentT >= 0.55f && momentT < 0.72f);
            int frame = Mathf.FloorToInt(time * 20f);
            foreach (var (m, mr, upper, lower) in calfMeshes)
            {
                mr.enabled = calf && upper && lower;
                if (!mr.enabled) continue;
                var rnd = new System.Random(frame * 13 + upper.name.Length * 7 + (upper.position.x > body.position.x ? 1 : 0));
                var pts = new List<(Vector3, float)>();
                var a = upper.position; var b = lower.position; var axis = (b - a).normalized;
                var ortho = Vector3.Cross(axis, body.forward).normalized; var ortho2 = Vector3.Cross(axis, ortho);
                for (int i = 0; i <= 18; i++)
                {
                    float u = i / 18f; float ang = u * Mathf.PI * 2f * 1.6f + frame * 0.7f;
                    float r = 0.06f + (float)rnd.NextDouble() * 0.025f;
                    pts.Add((Vector3.Lerp(a, b, 0.15f + 0.8f * u) + (ortho * Mathf.Cos(ang) + ortho2 * Mathf.Sin(ang)) * r, 0f));
                }
                BuildStrip(m, pts, k => 0.022f, k => BoltColor(1f));
            }
            // 절정: 0.32초에 첫 띠, 큰판은 0.72초에 둘째 띠(다른 발)
            if (momentT >= 0.32f && boltStrikes == 0) { SpawnBand(rc, -1f); boltStrikes = 1; }
            if (momentBig && momentT >= 0.72f && boltStrikes == 1) { SpawnBand(rc, 1f); boltStrikes = 2; forkT = 0f; }
            foreach (var bd in bands) TickBand(bd);
            // 큰판 마지막: 둘째 띠 앞 끝에서 번개가 위로 갈라짐
            if (forkT >= 0f)
            {
                forkT += dt;
                bool on = forkT >= 0.12f && forkT < 0.5f;
                forkMr.enabled = on; forkMr2.enabled = on;
                if (on) BuildFork(forkAt, Mathf.FloorToInt(time * 16f));
                if (forkT > 0.6f) forkT = -1f;
            }
        }

        void SpawnBand(RunnerController rc, float side)
        {
            var bd = bands[side < 0 ? 0 : 1];
            bd.pts.Clear(); bd.alive = true; bd.born = time; bd.mr.enabled = true; bd.seed += 17;
            var rnd = new System.Random(bd.seed);
            var track = rc ? rc.Track : null;
            int n = Mathf.CeilToInt(BandLen / BandStep) + 1;
            for (int i = 0; i < n; i++)
            {
                float d = i * BandStep;
                float lat = side * Mathf.Lerp(0.12f, 0.68f, Mathf.SmoothStep(0f, 1f, d / 1.8f));
                // 땅에서 무릎 높이 사이를 오르내리는 지그재그
                float h = 0.03f + 0.22f * Mathf.Abs(Mathf.Sin(i * 1.37f)) * (0.6f + 0.4f * (float)rnd.NextDouble());
                float sideJ = ((float)rnd.NextDouble() * 2f - 1f) * 0.08f;
                Vector3 p;
                if (track)
                {
                    float s = Mathf.Repeat(rc.TrackDistance + 0.15f + d, track.LapLength);
                    p = track.GetPoint(s) + track.GetRight(s) * (rc.LateralOffset + lat + sideJ);
                    p.y = transform.position.y + h;
                }
                else p = transform.position + body.forward * (0.15f + d) + body.right * (lat + sideJ) + Vector3.up * h;
                bd.pts.Add(p);
            }
            bd.die = new float[n];
            for (int i = 0; i < n; i++) bd.die[i] = 0.95f + 0.45f * (float)rnd.NextDouble();   // 조각마다 사라지는 때
            if (side > 0) forkAt = bd.pts[n - 1];
        }

        void TickBand(Band bd)
        {
            if (!bd.alive) return;
            float age = time - bd.born;
            if (age > 1.5f) { bd.alive = false; bd.mr.enabled = false; bd.mesh.Clear(); return; }
            int n = bd.pts.Count;
            int shown = Mathf.Clamp(Mathf.CeilToInt(n * Mathf.Clamp01(age / 0.1f)), 2, n);   // 0.1초(3프레임)에 앞으로 다 뻗음
            int frame = Mathf.FloorToInt(time * 12f);
            var rnd = new System.Random(frame * 7 + bd.seed);
            var pts = new List<(Vector3, float)>();
            for (int i = 0; i < shown; i++)
            {
                var p = bd.pts[i] + Vector3.up * (((float)rnd.NextDouble() * 2f - 1f) * 0.03f);   // 지직거림(작게)
                pts.Add((p, i / (float)(n - 1)));
            }
            float flash = age < 0.1f ? 1f : 0.85f;
            BuildStrip(bd.mesh, pts, k => Mathf.Lerp(0.10f, 0.05f, k), k =>
            {
                int i = Mathf.Clamp(Mathf.RoundToInt(k * (n - 1)), 0, n - 1);
                float a = age < bd.die[i] ? 1f : Mathf.Clamp01(1f - (age - bd.die[i]) / 0.08f);
                return BoltColor(a * flash);
            });
        }

        void BuildFork(Vector3 at, int frame)
        {
            var rnd = new System.Random(frame * 5 + 3);
            var pts = new List<(Vector3, float)>();
            var top = at + Vector3.up * 2.2f;
            for (int i = 0; i <= 12; i++)
            {
                float u = i / 12f;
                var p = Vector3.Lerp(at, top, u) + body.right * (((float)rnd.NextDouble() * 2f - 1f) * 0.14f * Mathf.Sin(u * Mathf.PI));
                pts.Add((p, u));
            }
            BuildStrip(forkMesh, pts, k => Mathf.Lerp(0.11f, 0.04f, k), k => BoltColor(1f));
            // 갈라지는 가지: 0.58 높이에서 비스듬히(따로 그림)
            var br = pts[7].Item1; var end = br + Vector3.up * 0.9f + body.right * 0.55f;
            var bp = new List<(Vector3, float)> { (br, 0f) };
            for (int i = 1; i <= 6; i++) bp.Add((Vector3.Lerp(br, end, i / 6f) + body.forward * (((float)rnd.NextDouble() * 2f - 1f) * 0.08f), i / 6f));
            BuildStrip(forkMesh2, bp, k => Mathf.Lerp(0.06f, 0.025f, k), k => BoltColor(1f));
        }

        // ================================================================== 6차: 평소 오라(몸 겉면 한 겹, 테두리 무늬)
        class AuraShell { public SkinnedMeshRenderer skin; public Mesh baked; public MeshRenderer bakedMr; }
        readonly List<AuraShell> auras = new List<AuraShell>();
        Material auraMat;
        public float avatarHeight = 1.5f;
        static readonly int OriginId = Shader.PropertyToID("_Origin"), FwdId = Shader.PropertyToID("_Fwd");

        void BuildAura(int mode, Color c1, Color c2, float width, float rim, float alpha)
        {
            auraMat = new Material(Shader.Find("Scrun/ImpactAura")) { name = "ImpactAura", hideFlags = HideFlags.DontSave }; owned.Add(auraMat);
            auraMat.SetFloat("_Mode", mode); auraMat.SetColor("_Color", c1); auraMat.SetColor("_Color2", c2);
            auraMat.SetFloat("_Width", width); auraMat.SetFloat("_Rim", rim); auraMat.SetFloat("_Alpha", alpha); auraMat.SetFloat("_Height", avatarHeight);
            // 몸 + 지금 입은 옷. 미리보기(soleSource 있음)는 옷 옆의 Body, 앱은 켜진 Body·Outfit 렌더러
            var srcs = new List<SkinnedMeshRenderer>();
            if (soleSource)
            {
                srcs.Add(soleSource);
                if (soleSource.transform.parent)
                    foreach (Transform c in soleSource.transform.parent) { var sk = c.GetComponent<SkinnedMeshRenderer>(); if (sk && sk != soleSource && c.name.Contains("Body")) { srcs.Add(sk); break; } }
            }
            else foreach (var sk in an.GetComponentsInChildren<SkinnedMeshRenderer>()) if (sk.enabled && (sk.name.Contains("Body") || sk.name.Contains("Outfit"))) srcs.Add(sk);
            foreach (var src in srcs)
            {
                if (!src.sharedMesh) continue;
                var m = Instantiate(src.sharedMesh); m.name = src.sharedMesh.name + "_Aura"; m.hideFlags = HideFlags.DontSave; owned.Add(m);
                var rest = new List<Vector3>(m.vertices); m.SetUVs(1, rest);   // 반짝점이 몸 겉면에 붙어 있게 쉬는 자세 좌표
                var go = new GameObject("Aura_" + src.name) { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(src.transform.parent, false);
                go.transform.SetLocalPositionAndRotation(src.transform.localPosition, src.transform.localRotation); go.transform.localScale = src.transform.localScale;
                owned.Add(go);
                var sk = go.AddComponent<SkinnedMeshRenderer>();
                sk.sharedMesh = m; sk.bones = src.bones; sk.rootBone = src.rootBone; sk.localBounds = src.localBounds; sk.updateWhenOffscreen = true;
                var mats = new Material[m.subMeshCount]; for (int i = 0; i < mats.Length; i++) mats[i] = auraMat; sk.sharedMaterials = mats;
                sk.shadowCastingMode = ShadowCastingMode.Off; sk.receiveShadows = false;
                var a = new AuraShell { skin = sk };
                if (bakeSkins)
                {
                    sk.enabled = false;
                    a.baked = new Mesh { hideFlags = HideFlags.DontSave }; owned.Add(a.baked);
                    a.bakedMr = MakeRenderer("AuraBaked_" + src.name, a.baked, auraMat, null, false);
                    var mm = new Material[m.subMeshCount]; for (int i = 0; i < mm.Length; i++) mm[i] = auraMat; a.bakedMr.sharedMaterials = mm;
                }
                auras.Add(a);
            }
        }

        void TickAura()
        {
            if (!auraMat) return;
            auraMat.SetVector(OriginId, transform.position);
            auraMat.SetVector(FwdId, body.forward);
            if (!bakeSkins) return;
            foreach (var a in auras)
            {
                a.skin.BakeMesh(a.baked, true);
                a.bakedMr.transform.SetPositionAndRotation(a.skin.transform.position, a.skin.transform.rotation);
            }
        }

        // ------------------------------------------------------------------ 스텝 라이트(밑창)
        class Sole
        {
            public SkinnedMeshRenderer skin; public MeshFilter bakedMf; public MeshRenderer bakedMr; public Mesh bakedMesh;
            public Material mat; public Transform foot; public float low = 999f, glow; public bool down = true;
        }
        readonly List<Sole> soles = new List<Sole>();
        Color soleTint = new Color(0.239f, 0.851f, 1f);
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        void BuildSoles()
        {
            var src = soleSource;
            if (!src) foreach (var s in GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (s.sharedMesh && s.name.Contains("Outfit") && s.enabled && s.gameObject.activeInHierarchy) { src = s; break; }
            if (!src || !src.sharedMesh) return;
            var mesh = src.sharedMesh;
            var uv = mesh.uv; var bw = mesh.boneWeights; var verts = mesh.vertices; var nrm = mesh.normals; var tris = mesh.triangles;
            if (uv.Length == 0 || bw.Length == 0) return;
            var lf = Bone(HumanBodyBones.LeftFoot); var lt = Bone(HumanBodyBones.LeftToes);
            var rf = Bone(HumanBodyBones.RightFoot); var rt = Bone(HumanBodyBones.RightToes);
            // 밑창 = 팔레트 8x8칸 중 5번째 칸(칸 4, build_v10_outfits.py "밑창"). 뼈는 발·발가락에 붙은 정점만
            int Side(int vi)
            {
                var w = bw[vi]; int bi = w.weight0 >= w.weight1 ? w.boneIndex0 : w.boneIndex1;
                var b = bi >= 0 && bi < src.bones.Length ? src.bones[bi] : null;
                if (b == lf || b == lt) return 0; if (b == rf || b == rt) return 1; return -1;
            }
            bool IsSole(int vi) => Mathf.FloorToInt(Mathf.Clamp01(uv[vi].x) * 7.999f) == 4;
            for (int side = 0; side < 2; side++)
            {
                var map = new Dictionary<int, int>(); var nv = new List<Vector3>(); var nn = new List<Vector3>(); var nb = new List<BoneWeight>(); var nt = new List<int>();
                for (int i = 0; i < tris.Length; i += 3)
                {
                    int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                    if (!IsSole(a) || !IsSole(b) || !IsSole(c)) continue;
                    if (Side(a) != side) continue;
                    foreach (var k in new[] { a, b, c })
                    {
                        if (!map.TryGetValue(k, out int j))
                        {
                            j = nv.Count; map[k] = j;
                            var n0 = k < nrm.Length ? nrm[k] : Vector3.up;
                            nv.Add(verts[k] + n0 * 0.0035f); nn.Add(n0); nb.Add(bw[k]);   // 밑창 겉에 3.5mm 띄워 겹침 깜빡임 방지
                        }
                        nt.Add(j);
                    }
                }
                if (nt.Count == 0) continue;
                var sm = new Mesh { name = "Sole_" + side, hideFlags = HideFlags.DontSave };
                sm.SetVertices(nv); sm.SetNormals(nn); sm.boneWeights = nb.ToArray(); sm.bindposes = mesh.bindposes; sm.SetTriangles(nt, 0); sm.RecalculateBounds();
                owned.Add(sm);
                var go = new GameObject("StepLight_" + (side == 0 ? "L" : "R")) { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(src.transform.parent, false);
                go.transform.SetLocalPositionAndRotation(src.transform.localPosition, src.transform.localRotation); go.transform.localScale = src.transform.localScale;
                owned.Add(go);
                var sk = go.AddComponent<SkinnedMeshRenderer>();
                sk.sharedMesh = sm; sk.bones = src.bones; sk.rootBone = src.rootBone; sk.localBounds = src.localBounds; sk.updateWhenOffscreen = true;
                var mat = Lit("StepLight_" + side, soleTint * 0.55f, 0.55f, soleTint);
                sk.sharedMaterial = mat; sk.shadowCastingMode = ShadowCastingMode.Off;
                var so = new Sole { skin = sk, mat = mat, foot = side == 0 ? lf : rf };
                if (bakeSkins)
                {
                    sk.enabled = false;
                    so.bakedMesh = new Mesh { hideFlags = HideFlags.DontSave }; owned.Add(so.bakedMesh);
                    so.bakedMr = MakeRenderer("StepLightBaked_" + side, so.bakedMesh, mat, null, false);
                }
                soles.Add(so);
            }
        }

        void TickSoles(float dt)
        {
            float y0 = transform.position.y;
            foreach (var s in soles)
            {
                if (s.foot)
                {
                    float h = s.foot.position.y - y0;
                    s.low = Mathf.Min(s.low + dt * 0.05f, h);
                    if (s.down) { if (h > s.low + 0.07f) s.down = false; }
                    else if (h < s.low + 0.03f) { s.down = true; s.glow = 1f; }
                }
                s.glow *= Mathf.Exp(-dt / 0.40f);   // 디딘 뒤 0.3초에 1/e로 잦아듦(뒤로 차올릴 때 밑창이 카메라를 봄)
                bool on = s.glow > 0.12f;            // 꺼지면 덮개를 숨겨 원래 밑창 색이 보임 → "디딜 때 켜지는 운동화"
                if (soleStatic) { on = true; s.glow = MomentSoleGlow(); }   // 5차: 밑창 색은 늘(쉼 표식), 순간에만 밝아짐
                s.mat.SetColor(EmissionId, soleTint * (soleStatic ? 0.28f + 0.72f * s.glow : 0.45f + 0.75f * s.glow));
                if (s.skin) s.skin.enabled = on && !bakeSkins;
                if (s.bakedMr) s.bakedMr.enabled = on;
                if (bakeSkins && s.bakedMr)
                {
                    s.skin.BakeMesh(s.bakedMesh, true);
                    s.bakedMr.transform.SetPositionAndRotation(s.skin.transform.position, s.skin.transform.rotation);
                }
            }
        }

        // ------------------------------------------------------------------ 바람 리본
        class Ribbon { public Transform hand; public float phase; public List<(Vector3 p, float t)> hist = new List<(Vector3, float)>(); public Mesh mesh; }
        readonly List<Ribbon> ribbons = new List<Ribbon>();
        public float ribbonLife = 0.26f, ribbonWidth = 0.085f;

        void BuildRibbons()
        {
            var sh = Shader.Find("Scrun/ImpactRibbon");
            var mat = new Material(sh) { name = "ImpactRibbon", hideFlags = HideFlags.DontSave }; owned.Add(mat);
            foreach (var (b, ph) in new[] { (HumanBodyBones.LeftHand, 0f), (HumanBodyBones.RightHand, 1.7f) })
            {
                var t = Bone(b); if (!t) continue;
                var rb = new Ribbon { hand = t, phase = ph, mesh = new Mesh { name = "Ribbon", hideFlags = HideFlags.DontSave } };
                rb.mesh.MarkDynamic(); owned.Add(rb.mesh);
                MakeRenderer("Ribbon_" + b, rb.mesh, mat, null, false);
                ribbons.Add(rb);
            }
        }

        static Vector3 CatRom(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float u)
        {
            float u2 = u * u, u3 = u2 * u;
            return 0.5f * (2f * b + (-a + c) * u + (2f * a - 5f * b + 4f * c - d) * u2 + (-a + 3f * b - 3f * c + d) * u3);
        }

        void TickRibbons(float dt)
        {
            foreach (var rb in ribbons)
            {
                // 손목 조금 뒤(손등 쪽)에서 시작
                var anchor = rb.hand.position - body.forward * 0.03f;
                rb.hist.Insert(0, (anchor, time));
                while (rb.hist.Count > 2 && time - rb.hist[rb.hist.Count - 1].t > ribbonLife) rb.hist.RemoveAt(rb.hist.Count - 1);
                BuildRibbonMesh(rb);
            }
        }

        void BuildRibbonMesh(Ribbon rb)
        {
            var h = rb.hist; rb.mesh.Clear();
            if (h.Count < 2) return;
            // 표본 사이를 4칸씩 부드럽게(초당 24장 미리보기에서 꺾이지 않게)
            const int Sub = 4;
            var pts = new List<(Vector3 p, float age)>();
            for (int i = 0; i < h.Count - 1; i++)
            {
                var a = h[Mathf.Max(0, i - 1)].p; var b = h[i].p; var c = h[i + 1].p; var d = h[Mathf.Min(h.Count - 1, i + 2)].p;
                for (int k = 0; k < Sub; k++)
                {
                    float u = k / (float)Sub;
                    pts.Add((CatRom(a, b, c, d, u), Mathf.Lerp(time - h[i].t, time - h[i + 1].t, u)));
                }
            }
            pts.Add((h[h.Count - 1].p, time - h[h.Count - 1].t));
            int n = pts.Count;
            var v = new Vector3[n * 2]; var nr = new Vector3[n * 2]; var col = new Color[n * 2]; var uvs = new Vector2[n * 2];
            var tri = new int[(n - 1) * 6];
            for (int i = 0; i < n; i++)
            {
                float age = pts[i].age, k = Mathf.Clamp01(age / ribbonLife);
                // 바람에 살짝 떠오르고 옆으로 나부낌
                var side0 = body.right;
                var p = pts[i].p + Vector3.up * (age * 0.9f) + side0 * (Mathf.Sin(age * 18f + rb.phase) * 0.05f * k);
                var tan = (i < n - 1 ? pts[i].p - pts[i + 1].p : pts[i - 1].p - pts[i].p); if (tan.sqrMagnitude < 1e-8f) tan = body.forward; tan.Normalize();
                var flat = Vector3.Cross(tan, Vector3.up); if (flat.sqrMagnitude < 1e-6f) flat = side0; flat.Normalize();
                float twist = Mathf.Sin(age * 9f + rb.phase + time * 2f) * 1.1f + age * 4f;
                var wdir = Quaternion.AngleAxis(twist * Mathf.Rad2Deg, tan) * flat;
                float w = ribbonWidth * Mathf.Pow(1f - k, 0.55f) * Mathf.Clamp01(age / 0.04f + 0.4f);
                var nrm = Vector3.Cross(wdir, tan).normalized;
                v[i * 2] = p - wdir * w * 0.5f; v[i * 2 + 1] = p + wdir * w * 0.5f;
                nr[i * 2] = nrm; nr[i * 2 + 1] = nrm;
                var c = Color.Lerp(accent, brand, Mathf.SmoothStep(0f, 1f, k)); c.a = Mathf.Pow(1f - k, 1.2f) * 0.95f;
                col[i * 2] = c; col[i * 2 + 1] = c;
                uvs[i * 2] = new Vector2(k, 0f); uvs[i * 2 + 1] = new Vector2(k, 1f);
                if (i < n - 1)
                {
                    int o = i * 6, a = i * 2;
                    tri[o] = a; tri[o + 1] = a + 2; tri[o + 2] = a + 1; tri[o + 3] = a + 1; tri[o + 4] = a + 2; tri[o + 5] = a + 3;
                }
            }
            rb.mesh.vertices = v; rb.mesh.normals = nr; rb.mesh.colors = col; rb.mesh.uv = uvs; rb.mesh.triangles = tri; rb.mesh.RecalculateBounds();
        }

        // ------------------------------------------------------------------ 궤도 링
        readonly List<Transform> orbitParts = new List<Transform>();   // 0 링, 1 큰 행성, 2 작은 행성
        public float orbitRadius = 0.36f, orbitTube = 0.013f, orbitHeight = 0.16f, orbitPeriod = 1.8f, orbitTilt = -24f;

        static Mesh Torus(float R, float r, int seg, int side)
        {
            var m = new Mesh { name = "ImpactTorus", hideFlags = HideFlags.DontSave };
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = 2f * Mathf.PI * i / seg; var c = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                for (int j = 0; j <= side; j++)
                {
                    float b = 2f * Mathf.PI * j / side;
                    var d = c * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b);
                    v.Add(c * R + d * r); n.Add(d);
                }
            }
            for (int i = 0; i < seg; i++)
                for (int j = 0; j < side; j++)
                {
                    int a = i * (side + 1) + j, b = a + side + 1;
                    t.Add(a); t.Add(b); t.Add(a + 1); t.Add(a + 1); t.Add(b); t.Add(b + 1);
                }
            m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0); m.RecalculateBounds();
            return m;
        }

        void BuildOrbit()
        {
            var ringMat = Lit("OrbitRing", new Color(0.96f, 0.97f, 1f), 0.6f, accent * 0.22f);
            var big = Lit("OrbitPlanet", accent, 0.35f, accent * 0.35f);
            var small = Lit("OrbitMoon", new Color(1f, 0.93f, 0.75f), 0.3f, new Color(0.25f, 0.22f, 0.15f));
            var torus = Torus(orbitRadius, orbitTube, 96, 8); owned.Add(torus);
            var s1 = Sphere(0.045f, 12, 18); var s2 = Sphere(0.028f, 10, 14); owned.Add(s1); owned.Add(s2);
            orbitParts.Add(MakeRenderer("OrbitRing", torus, ringMat, null, true).transform);
            orbitParts.Add(MakeRenderer("OrbitPlanet", s1, big, null, true).transform);
            orbitParts.Add(MakeRenderer("OrbitMoon", s2, small, null, true).transform);
        }

        void TickOrbit(float dt)
        {
            var hips = Bone(HumanBodyBones.Hips); if (!hips || orbitParts.Count < 3) return;
            var c = hips.position + Vector3.up * orbitHeight;
            // 몸 방향 기준으로 뒤가 낮게(위 뒤 카메라에서 타원으로 보이게), 걸음에 맞춰 좌우로 조금 흔들림
            var rot = Quaternion.LookRotation(body.forward, Vector3.up) * Quaternion.Euler(orbitTilt, 0f, 7f * Mathf.Sin(time * 2f * Mathf.PI / 0.62f));
            orbitParts[0].SetPositionAndRotation(c, rot);
            float a = time * 2f * Mathf.PI / orbitPeriod;
            orbitParts[1].position = c + rot * new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * orbitRadius;
            float b = a * 1.35f + Mathf.PI;
            orbitParts[2].position = c + rot * new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b)) * orbitRadius;
        }

        // ------------------------------------------------------------------ 꼬마 행성
        class Buddy { public Transform t; public Vector3 pos, vel; public bool reset = true; public float loopT = -1f, nextLoop = 3.5f; }
        Buddy buddy;
        public Vector3 buddyOffset = new Vector3(0.52f, 1.22f, -0.10f);   // 몸 기준 오른쪽·위·앞(m)

        void BuildBuddy()
        {
            var m = Sphere(0.12f, 18, 28);
            // 점토 달: 크레이터 셋(안쪽으로 파이고 둘레가 조금 솟음)
            var v = m.vertices; var dirs = new[] { new Vector3(0.3f, 0.5f, -0.8f).normalized, new Vector3(-0.7f, 0.1f, -0.6f).normalized, new Vector3(0.2f, -0.5f, -0.85f).normalized, new Vector3(0.8f, 0.4f, 0.3f).normalized };
            var rad = new[] { 0.42f, 0.30f, 0.26f, 0.35f };
            for (int i = 0; i < v.Length; i++)
            {
                var d = v[i].normalized; float s = 1f;
                for (int k = 0; k < dirs.Length; k++)
                {
                    float ang = Mathf.Acos(Mathf.Clamp(Vector3.Dot(d, dirs[k]), -1f, 1f)) / rad[k];
                    if (ang < 1f) s -= 0.16f * (1f - ang * ang);
                    else if (ang < 1.35f) s += 0.035f * Mathf.Sin((ang - 1f) / 0.35f * Mathf.PI);
                }
                v[i] = d * 0.12f * s;
            }
            m.vertices = v; m.RecalculateNormals(); m.RecalculateBounds(); owned.Add(m);
            var mat = Lit("BuddyMoon", cream, 0.12f, cream * 0.28f);
            buddy = new Buddy { t = MakeRenderer("BuddyMoon", m, mat, null, true).transform };
            var ring = Torus(0.19f, 0.0065f, 64, 6); owned.Add(ring);
            var rmat = Lit("BuddyRing", accent, 0.5f, accent * 0.45f);
            var rr = MakeRenderer("BuddyRing", ring, rmat, buddy.t, false);
            rr.transform.localRotation = Quaternion.Euler(-22f, 0f, 18f);
        }

        void TickBuddy(float dt)
        {
            if (buddy == null) return;
            var head = Bone(HumanBodyBones.Head);
            var target = body.position + body.right * buddyOffset.x + Vector3.up * buddyOffset.y + body.forward * buddyOffset.z;
            target += Vector3.up * Mathf.Sin(time * 2f * Mathf.PI * 0.85f) * 0.045f;
            // 가끔 머리 둘레를 한 바퀴(오른쪽 → 뒤 → 왼쪽 → 앞 → 오른쪽), 1.6초
            if (buddy.loopT < 0f && time > buddy.nextLoop) buddy.loopT = 0f;
            if (buddy.loopT >= 0f && head)
            {
                buddy.loopT += dt; float u = Mathf.Clamp01(buddy.loopT / 1.6f);
                float a = Mathf.SmoothStep(0f, 1f, u) * 2f * Mathf.PI;
                var hc = head.position + Vector3.up * 0.12f;
                var around = hc + (body.right * Mathf.Cos(a) - body.forward * Mathf.Sin(a)) * 0.50f + Vector3.up * Mathf.Sin(a * 2f) * 0.06f;
                float blend = Mathf.Sin(u * Mathf.PI);
                target = Vector3.Lerp(target, around, Mathf.Clamp01(blend * 1.6f));
                if (u >= 1f) { buddy.loopT = -1f; buddy.nextLoop = time + 6.5f; }
            }
            if (buddy.reset) { buddy.pos = target; buddy.vel = Vector3.zero; buddy.reset = false; }
            // 살짝 덜 막힌 용수철(따라오다 조금 넘침): 달리는 속도는 그대로 따라가고 흔들림만 늦게
            int sub = Mathf.Max(1, Mathf.CeilToInt(dt / 0.008f)); float h = dt / sub;
            const float K = 90f; float C = 2f * Mathf.Sqrt(K) * 0.72f;
            var prevT = buddy.pos;
            for (int i = 0; i < sub; i++)
            {
                buddy.vel += ((target - buddy.pos) * K - buddy.vel * C) * h;
                buddy.pos += buddy.vel * h;
            }
            // 몸이 빨리 앞으로 가므로 뒤처짐이 너무 크면 당겨 둠(최대 0.25m)
            var lag = buddy.pos - target; if (lag.magnitude > 0.25f) { buddy.pos = target + lag.normalized * 0.25f; }
            buddy.t.position = buddy.pos;
            buddy.t.rotation = Quaternion.AngleAxis(time * 40f, new Vector3(0.2f, 1f, 0.1f).normalized) * Quaternion.LookRotation(-body.forward);
        }

        // ------------------------------------------------------------------ 별 망토
        class Cape
        {
            public int C, R; public Vector3[] p, q; public Mesh mesh; public MeshRenderer mr; public bool reset = true;
            public Vector3[] lastTop; public float[] restH; public float restV;
        }
        Cape cape;
        public float capeLength = 0.72f, capeTop = 0.32f, capeBottom = 0.60f, capeWind = 6.5f;

        void BuildCape()
        {
            var sh = Shader.Find("Scrun/ImpactCape");
            var mat = new Material(sh) { name = "ImpactCape", hideFlags = HideFlags.DontSave }; owned.Add(mat);
            cape = new Cape { C = 9, R = 13 };
            int N = cape.C * cape.R;
            cape.p = new Vector3[N]; cape.q = new Vector3[N]; cape.lastTop = new Vector3[cape.C];
            cape.restH = new float[cape.R];
            for (int j = 0; j < cape.R; j++) cape.restH[j] = Mathf.Lerp(capeTop, capeBottom, j / (cape.R - 1f)) / (cape.C - 1);
            cape.restV = capeLength / (cape.R - 1);
            cape.mesh = new Mesh { name = "Cape", hideFlags = HideFlags.DontSave }; cape.mesh.MarkDynamic(); owned.Add(cape.mesh);
            var uv = new Vector2[N]; var tri = new List<int>();
            for (int j = 0; j < cape.R; j++)
                for (int i = 0; i < cape.C; i++) uv[j * cape.C + i] = new Vector2(i / (cape.C - 1f), j / (cape.R - 1f));
            for (int j = 0; j < cape.R - 1; j++)
                for (int i = 0; i < cape.C - 1; i++)
                {
                    int a = j * cape.C + i, b = a + 1, c = a + cape.C, d = c + 1;
                    tri.Add(a); tri.Add(b); tri.Add(c); tri.Add(b); tri.Add(d); tri.Add(c);
                }
            cape.mesh.vertices = new Vector3[N]; cape.mesh.uv = uv; cape.mesh.SetTriangles(tri, 0);
            cape.mr = MakeRenderer("Cape", cape.mesh, mat, null, true);
        }

        // 어깨 뒤 고정점: 위 줄을 왼쪽 → 오른쪽(뒤에서 볼 때)으로
        void CapeTop(Vector3[] outTop)
        {
            var ls = Bone(HumanBodyBones.LeftUpperArm); var rs = Bone(HumanBodyBones.RightUpperArm);
            var neck = Bone(HumanBodyBones.Neck) ?? Bone(HumanBodyBones.UpperChest);
            var mid = neck ? neck.position : body.position + Vector3.up;
            var lp = ls ? ls.position : mid - body.right * 0.12f; var rp = rs ? rs.position : mid + body.right * 0.12f;
            var center = Vector3.Lerp(lp, rp, 0.5f); center.y = Mathf.Lerp(center.y, mid.y, 0.5f) - 0.02f;
            center -= body.forward * 0.075f;
            var right = (rp - lp); right -= Vector3.Project(right, body.forward); right = right.sqrMagnitude > 1e-6f ? right.normalized : body.right;
            for (int i = 0; i < outTop.Length; i++)
            {
                float u = i / (outTop.Length - 1f) - 0.5f;
                // 어깨 둘레를 따라 살짝 굽게(가운데가 뒤로)
                outTop[i] = center + right * (u * capeTop) + body.forward * (0.03f * (1f - 4f * u * u)) * -1f + Vector3.up * (-0.02f * 4f * u * u);
            }
        }

        void TickCape(float dt)
        {
            if (cape == null) return;
            int C = cape.C, R = cape.R;
            var top = new Vector3[C]; CapeTop(top);
            if (cape.reset)
            {
                for (int j = 0; j < R; j++)
                    for (int i = 0; i < C; i++)
                    {
                        int k = j * C + i;
                        cape.p[k] = top[i] + Vector3.down * (j * cape.restV * 0.7f) - body.forward * (j * cape.restV * 0.7f);
                        cape.q[k] = cape.p[k];
                    }
                System.Array.Copy(top, cape.lastTop, C); cape.reset = false;
            }
            if (dt <= 1e-5f) { System.Array.Copy(top, cape.lastTop, C); CapeMesh(); return; }   // 시간이 안 가면 계산 안 함(0으로 나눔 방지)
            var chest = Bone(HumanBodyBones.UpperChest) ?? Bone(HumanBodyBones.Chest) ?? Bone(HumanBodyBones.Spine);
            var hips = Bone(HumanBodyBones.Hips); var head = Bone(HumanBodyBones.Head);
            var legs = new[] { (Bone(HumanBodyBones.LeftUpperLeg), Bone(HumanBodyBones.LeftLowerLeg)), (Bone(HumanBodyBones.RightUpperLeg), Bone(HumanBodyBones.RightLowerLeg)) };
            int sub = Mathf.Max(2, Mathf.CeilToInt(dt / 0.006f)); float h = dt / sub;
            var g = new Vector3(0f, -9.8f, 0f); const float Drag = 3.2f;
            for (int s = 0; s < sub; s++)
            {
                float u = (s + 1f) / sub;
                for (int i = 0; i < C; i++) { var tp = Vector3.Lerp(cape.lastTop[i], top[i], u); cape.p[i] = tp; cape.q[i] = tp; }
                float tt = time - dt + dt * u;
                for (int j = 1; j < R; j++)
                {
                    float fall = j / (R - 1f);
                    for (int i = 0; i < C; i++)
                    {
                        int k = j * C + i;
                        var vel = (cape.p[k] - cape.q[k]) / h;
                        // 공기 저항(제자리 공기 기준) + 나부낌
                        var flutter = body.right * (Mathf.Sin(tt * 11f + j * 0.9f + i * 0.55f) * 2.2f) + Vector3.up * (Mathf.Sin(tt * 7.3f + j * 1.3f - i * 0.4f) * 2.6f);
                        // 달리는 쪽 반대로 부는 바람(뒤로, 조금 위로): 망토가 등에 붙지 않고 뒤로 펼쳐지게
                        var wind = (-body.forward * capeWind + Vector3.up * capeWind * 0.35f) * Mathf.Lerp(0.4f, 1f, fall);
                        var acc = g - vel * Drag + wind + flutter * fall;
                        var np = cape.p[k] + vel * h * 0.995f + acc * h * h;
                        cape.q[k] = cape.p[k]; cape.p[k] = np;
                    }
                }
                for (int it = 0; it < 5; it++)
                {
                    for (int j = 0; j < R; j++)
                        for (int i = 0; i < C; i++)
                        {
                            int k = j * C + i;
                            if (i < C - 1) Link(k, k + 1, cape.restH[j], j == 0);
                            if (j < R - 1) Link(k, k + C, cape.restV, j == 0);
                            if (i < C - 1 && j < R - 1) { float dgl = Mathf.Sqrt(cape.restH[j] * cape.restH[j] + cape.restV * cape.restV); Link(k, k + C + 1, dgl, j == 0); Link(k + 1, k + C, dgl, j == 0); }
                        }
                    // 몸 밖으로: 가슴·엉덩이·머리 공, 등 뒤 평면, 허벅지 캡슐
                    for (int k = C; k < C * R; k++)
                    {
                        var p = cape.p[k];
                        if (chest) p = PushSphere(p, chest.position - body.forward * 0.02f, 0.165f);
                        if (hips) p = PushSphere(p, hips.position + Vector3.up * 0.04f, 0.15f);
                        if (head) p = PushSphere(p, head.position + Vector3.up * 0.13f, 0.25f);
                        foreach (var (a, b) in legs) if (a && b) p = PushCapsule(p, a.position, b.position, 0.07f);
                        if (chest)
                        {
                            float d = Vector3.Dot(p - (chest.position - body.forward * 0.10f), body.forward);
                            if (d > 0f) p -= body.forward * d;
                        }
                        cape.p[k] = p;
                    }
                }
            }
            System.Array.Copy(top, cape.lastTop, C);
            CapeMesh();
        }

        void CapeMesh()
        {
            int C = cape.C, R = cape.R;
            // 메쉬: 법선은 등 뒤 쪽(카메라 쪽)이 바깥
            var nrm = new Vector3[C * R];
            for (int j = 0; j < R; j++)
                for (int i = 0; i < C; i++)
                {
                    int k = j * C + i;
                    var dx = cape.p[j * C + Mathf.Min(i + 1, C - 1)] - cape.p[j * C + Mathf.Max(i - 1, 0)];
                    var dy = cape.p[Mathf.Min(j + 1, R - 1) * C + i] - cape.p[Mathf.Max(j - 1, 0) * C + i];
                    nrm[k] = Vector3.Cross(dx, dy).normalized;
                }
            cape.mesh.vertices = cape.p; cape.mesh.normals = nrm; cape.mesh.RecalculateBounds();
        }

        void Link(int a, int b, float rest, bool topRow)
        {
            var d = cape.p[b] - cape.p[a]; float l = d.magnitude; if (l < 1e-6f) return;
            float diff = (l - rest) / l;
            bool pa = a < cape.C, pb = b < cape.C;   // 위 줄은 고정
            if (pa && pb) return;
            if (pa) cape.p[b] -= d * diff;
            else if (pb) cape.p[a] += d * diff;
            else { cape.p[a] += d * diff * 0.5f; cape.p[b] -= d * diff * 0.5f; }
        }

        static Vector3 PushSphere(Vector3 p, Vector3 c, float r)
        {
            var d = p - c; float l = d.magnitude;
            return l < r && l > 1e-6f ? c + d / l * r : p;
        }

        static Vector3 PushCapsule(Vector3 p, Vector3 a, Vector3 b, float r)
        {
            var ab = b - a; float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
            return PushSphere(p, a + ab * t, r);
        }
    }
}
