using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Scrun
{
    // 7차 임팩트 = 몸에 입는 소품(12/03 상준이 고른 방향). 빛 효과 대신 실제 물건이 몸에 달려 자연스럽게 움직인다.
    //  단단한 물건(발목 밴드, 불꽃 핀, 제트팩)은 매 장면 뼈 자리·몸 방향으로 놓아 몸과 똑같이 움직이고(늦게 따라오지 않음),
    //  천(리본, 스카프 꼬리, 망토)은 위 끝을 몸에 고정하고 나머지를 바람·걸음에 나부끼게(달리는 반대쪽 바람 + 중력 + 공기 저항, 몸·다리를 피함).
    //  SparkGear 스파크 트레일(1회): 두 발목에 시안 밴드(작은 흰 불빛 셋) + 뒤로 짧은 리본 둘씩
    //  WindGear  바람 자국(2회): 목에 두른 청록 스카프, 뒤로 긴 꼬리 둘(줄무늬)
    //  FlameGear 불꽃 발자국(4회): 두 발뒤꿈치에 위로 솟은 불꽃 모양 핀(주황 + 노랑 두 겹)
    //  StarGear  별빛 오라(7회): 어깨에서 내려오는 별 망토(밤하늘 + 별 + 궤도 링 자수)
    //  BoltGear  번개 질주(12회): 등에 작은 제트팩(흰 몸통·파랑 줄·노즐 둘) + 양옆 번개 모양 날개 + 노즐 아래 작은 불꽃
    public partial class RunImpact
    {
        class Rigid { public Transform t; public System.Action<Transform> place; }
        readonly List<Rigid> rigids = new List<Rigid>();

        class Cloth
        {
            public int C, R; public Vector3[] p, q, lastTop; public float[] restH; public float restV;
            public Mesh mesh; public bool reset = true; public System.Action<Vector3[]> top;
            public float wind = 5f, drag = 2.8f, flutter = 1.6f, lift = 0.35f;
            public bool body = true;   // 몸(가슴·엉덩이·머리·허벅지·등 뒤 평면)을 피할지
        }
        readonly List<Cloth> cloths = new List<Cloth>();
        readonly List<(Transform t, Material m, Transform nozzle, float seed)> thrust = new List<(Transform, Material, Transform, float)>();

        // 다시 만들 때(종류 바꿈·작은 판 전환) 지운 물체를 가리키는 목록이 남지 않게 소품 목록을 모두 비움
        void ClearGear()
        {
            rigids.Clear(); cloths.Clear(); thrust.Clear(); sparks.Clear(); sparkMesh = null; shed.Clear(); scarfEnds.Clear(); finFlames.Clear(); arcs.Clear();
            scarfTails.Clear(); jetNozzles.Clear(); jetWings.Clear(); capeCloth = null; puffs.Clear();
            posSet = false; stepL = stepR = -9f; shedT = 0f;
        }

        // ------------------------------------------------------------------ 몸 기준 축
        Vector3 TorsoUp()
        {
            var a = Bone(HumanBodyBones.Spine); var b = Bone(HumanBodyBones.Neck) ?? Bone(HumanBodyBones.UpperChest);
            return a && b ? (b.position - a.position).normalized : Vector3.up;
        }
        Vector3 TorsoFwd(Vector3 up) { var f = body.forward - Vector3.Project(body.forward, up); return f.sqrMagnitude > 1e-6f ? f.normalized : body.forward; }

        Transform AddRigid(string n, Mesh mesh, Material mat, System.Action<Transform> place, bool shadows = true)
        {
            var t = MakeRenderer(n, mesh, mat, null, shadows).transform;
            rigids.Add(new Rigid { t = t, place = place }); return t;
        }

        Material ClothMat(int mode, Color front, Color back, Color stripe)
        {
            var m = new Material(Shader.Find("Scrun/ImpactCloth")) { name = "GearCloth", hideFlags = HideFlags.DontSave };
            m.SetFloat("_Mode", mode); m.SetColor("_Front", front); m.SetColor("_Back", back); m.SetColor("_Stripe", stripe); m.SetColor("_Accent", accent);
            owned.Add(m); return m;
        }

        Cloth AddCloth(int C, int R, float topW, float botW, float len, Material mat, System.Action<Vector3[]> top)
        {
            var c = new Cloth { C = C, R = R, top = top };
            int N = C * R; c.p = new Vector3[N]; c.q = new Vector3[N]; c.lastTop = new Vector3[C]; c.restH = new float[R];
            for (int j = 0; j < R; j++) c.restH[j] = C > 1 ? Mathf.Lerp(topW, botW, j / (R - 1f)) / (C - 1) : 0f;
            c.restV = len / (R - 1);
            c.mesh = new Mesh { name = "GearCloth", hideFlags = HideFlags.DontSave }; c.mesh.MarkDynamic(); owned.Add(c.mesh);
            var uv = new Vector2[N]; var tri = new List<int>();
            for (int j = 0; j < R; j++) for (int i = 0; i < C; i++) uv[j * C + i] = new Vector2(C > 1 ? i / (C - 1f) : 0.5f, j / (R - 1f));
            for (int j = 0; j < R - 1; j++) for (int i = 0; i < C - 1; i++) { int a = j * C + i, b = a + 1, d = a + C, e = d + 1; tri.Add(a); tri.Add(b); tri.Add(d); tri.Add(b); tri.Add(e); tri.Add(d); }
            c.mesh.vertices = new Vector3[N]; c.mesh.uv = uv; c.mesh.SetTriangles(tri, 0);
            MakeRenderer("GearCloth", c.mesh, mat, null, true);
            cloths.Add(c); return c;
        }

        // ------------------------------------------------------------------ 만들기
        void BuildGear()
        {
            switch (kind)
            {
                // 7-2차(12/03 상준 "입는 것을 넘어 뛸 때 효과도" → 고른 것 "소품에서 나오는 효과"): 소품이 효과의 원인
                // 7-3차(12/03 상준 "불꽃이 작다, 내 효과·다른 러너 효과가 잘 보이는 걸 기준으로"): 작은 판도 효과 종류는 다 남기고 개수만 줄임
                // gearOnly = 효과 없이 소품만(비교 기준·효과 끄기 설정용)
                case Kind.SparkGear: BuildAnkleBands(); if (!gearOnly) { BuildFeet(); BuildSparks(); } break;
                case Kind.WindGear: BuildScarf(); if (!gearOnly) BuildScarfWind(); break;
                case Kind.FlameGear: BuildHeelFins(); if (!gearOnly) { BuildFeet(); BuildSparks(); BuildFinFlames(); BuildFlamePuffs(); } break;
                case Kind.StarGear: BuildStarCape(); if (!gearOnly) { BuildFeet(); BuildShed(); } break;
                case Kind.BoltGear: BuildJetpack(); if (!gearOnly) { BuildFeet(); BuildSparks(); BuildJetEffects(); } break;
            }
        }

        // 스파크 트레일: 발목 밴드 + 리본
        void BuildAnkleBands()
        {
            var band = Lit("AnkleBand", accent, 0.7f, accent * 0.18f);
            var led = Lit("AnkleLed", Color.white, 0.6f, new Color(0.7f, 0.95f, 1f) * 0.9f);
            var ring = Torus(0.058f, 0.022f, 40, 10); var dot = Sphere(0.012f, 6, 8); owned.Add(ring); owned.Add(dot);
            var rib = ClothMat(0, new Color(0.62f, 0.94f, 1f), accent, Color.white);
            foreach (var (lo, ft, side) in new[] { (HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, -1f), (HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, 1f) })
            {
                var a = Bone(lo); var b = Bone(ft); if (!a || !b) continue;
                System.Func<(Vector3 c, Vector3 axis, Vector3 back)> frame = () =>
                {
                    var axis = (b.position - a.position).normalized; var c = Vector3.Lerp(a.position, b.position, 0.80f);
                    var back = -(body.forward - Vector3.Project(body.forward, axis)).normalized; return (c, axis, back);
                };
                AddRigid("AnkleBand", ring, band, t => { var f = frame(); t.SetPositionAndRotation(f.c, Quaternion.FromToRotation(Vector3.up, f.axis)); });
                for (int k = -1; k <= 1; k++)
                {
                    int kk = k;
                    AddRigid("AnkleLed", dot, led, t => { var f = frame(); var side2 = Vector3.Cross(f.axis, f.back).normalized; t.position = f.c + f.back * 0.078f + side2 * (kk * 0.028f); }, false);
                }
                // 리본 둘: 밴드 뒤에서 한 끝씩, 짧게(28cm)
                foreach (float off in new[] { -0.02f, 0.02f })
                {
                    float o = off;
                    var cl = AddCloth(2, 11, 0.05f, 0.03f, 0.46f, rib, top => { var f = frame(); var side2 = Vector3.Cross(f.axis, f.back).normalized; var c0 = f.c + f.back * 0.075f + side2 * o; top[0] = c0 - side2 * 0.025f; top[1] = c0 + side2 * 0.025f; });
                    cl.wind = 4.5f; cl.flutter = 2.2f; cl.body = false;
                }
            }
        }

        // 바람 자국: 목 스카프 + 긴 꼬리 둘
        void BuildScarf()
        {
            var teal = new Color(0.30f, 0.78f, 0.86f); var white = new Color(0.97f, 1f, 1f);
            var knit = Lit("ScarfRing", teal, 0.25f, Color.black);
            var ring = Torus(0.088f, 0.034f, 40, 12); owned.Add(ring);
            var neck = Bone(HumanBodyBones.Neck) ?? Bone(HumanBodyBones.UpperChest);
            AddRigid("ScarfRing", ring, knit, t => { var up = TorsoUp(); t.SetPositionAndRotation(neck.position - up * 0.01f, Quaternion.FromToRotation(Vector3.up, up)); });
            var mat = ClothMat(1, teal, new Color(0.22f, 0.62f, 0.72f), white);
            foreach (float off in new[] { -0.045f, 0.040f })
            {
                float o = off;
                var cl = AddCloth(3, 18, 0.085f, 0.075f, o < 0 ? 0.88f : 0.74f, mat, top =>
                {
                    var up = TorsoUp(); var f = TorsoFwd(up); var right = Vector3.Cross(up, f).normalized;
                    var c0 = neck.position - up * 0.03f - f * 0.10f + right * o;
                    for (int i = 0; i < 3; i++) top[i] = c0 + right * ((i - 1) * 0.0425f);
                });
                cl.wind = 6.5f; cl.flutter = 2.4f; cl.lift = 0.5f;
                scarfTails.Add(cl);
            }
        }
        readonly List<Cloth> scarfTails = new List<Cloth>();

        // 불꽃 발자국: 발뒤꿈치 불꽃 핀(주황 바깥 + 노랑 안)
        void BuildHeelFins()
        {
            var outer = Lit("FinOuter", flameOuter, 0.45f, flameOuter * 0.22f);
            var inner = Lit("FinInner", new Color(1f, 0.85f, 0.32f), 0.45f, new Color(1f, 0.85f, 0.32f) * 0.25f);
            var shape = FlameOutline();
            var m1 = Extrude(shape, 0.02f, 0.22f); var m2 = Extrude(Scale(shape, 0.58f, new Vector2(0f, 0.06f)), 0.03f, 0.22f); owned.Add(m1); owned.Add(m2);
            foreach (var (ft, tq) in new[] { (HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes), (HumanBodyBones.RightFoot, HumanBodyBones.RightToes) })
            {
                var a = Bone(ft); var b = Bone(tq); if (!a) continue;
                System.Action<Transform> place = t =>
                {
                    // 발목 뼈 → 발가락 뼈는 거의 아래를 향하므로 수평 성분만 발 앞으로 씀
                    var fwd = (b ? b.position : a.position + body.forward * 0.1f) - a.position; fwd.y = 0f; if (fwd.sqrMagnitude < 1e-6f) fwd = body.forward; fwd.Normalize();
                    var right = Vector3.Cross(Vector3.up, fwd).normalized; var up = Vector3.up;
                    // 발뒤꿈치 위에 세우고 뒤로 20° 눕혀 뒤 카메라에서 불꽃 모양이 보이게
                    var rot = Quaternion.AngleAxis(-20f, right) * Quaternion.LookRotation(fwd, up);
                    t.SetPositionAndRotation(a.position - fwd * 0.065f - up * 0.075f, rot);
                    t.localScale = Vector3.one * 0.22f;
                };
                AddRigid("HeelFinOuter", m1, outer, place);
                AddRigid("HeelFinInner", m2, inner, place, false);
            }
        }

        // 별빛 오라: 별 망토
        void BuildStarCape()
        {
            var mat = ClothMat(2, new Color(0.10f, 0.13f, 0.31f), new Color(0.18f, 0.43f, 0.89f), Color.white);
            capeCloth = AddCloth(9, 13, 0.30f, 0.50f, 0.56f, mat, top =>
            {
                var ls = Bone(HumanBodyBones.LeftUpperArm); var rs = Bone(HumanBodyBones.RightUpperArm);
                var up = TorsoUp(); var f = TorsoFwd(up);
                var lp = ls ? ls.position : body.position; var rp = rs ? rs.position : body.position;
                var c0 = Vector3.Lerp(lp, rp, 0.5f) + up * 0.03f - f * 0.085f;
                var right = (rp - lp); right -= Vector3.Project(right, f); right.Normalize();
                for (int i = 0; i < top.Length; i++) { float u = i / (top.Length - 1f) - 0.5f; top[i] = c0 + right * (u * 0.30f) - f * (0.025f * (1f - 4f * u * u)); }
            });
            capeCloth.wind = 6.5f; capeCloth.flutter = 2.2f; capeCloth.lift = 0.45f;
        }
        Cloth capeCloth;

        // 번개 질주: 제트팩 + 번개 날개 + 노즐 불꽃
        void BuildJetpack()
        {
            var white = Lit("JetBody", new Color(0.96f, 0.97f, 1f), 0.55f, Color.black);
            var blue = Lit("JetBlue", brand, 0.5f, Color.black);
            var grey = Lit("JetNozzle", new Color(0.42f, 0.46f, 0.55f), 0.7f, Color.black);
            var yellow = Lit("JetWing", boltYellow, 0.55f, boltYellow * 0.15f);
            var body0 = SuperEllipsoid(new Vector3(0.20f, 0.25f, 0.11f), 0.35f, 20, 14);
            var stripe = SuperEllipsoid(new Vector3(0.05f, 0.21f, 0.03f), 0.3f, 10, 8);
            var noz = Cylinder(0.034f, 0.026f, 0.07f, 16);
            var bolt = BoltOutline(); var wingB = Extrude(Scale(bolt, 1.12f, new Vector2(-0.02f, -0.03f)), 0.016f, 0.34f); var wingY = Extrude(bolt, 0.024f, 0.34f);
            foreach (var m in new[] { body0, stripe, noz, wingB, wingY }) owned.Add(m);
            System.Func<(Vector3 c, Quaternion rot, Vector3 up, Vector3 f, Vector3 right)> frame = () =>
            {
                var up = TorsoUp(); var f = TorsoFwd(up); var right = Vector3.Cross(up, f).normalized;
                var ch = Bone(HumanBodyBones.Chest) ?? Bone(HumanBodyBones.Spine); var uc = Bone(HumanBodyBones.UpperChest) ?? ch;
                var c = Vector3.Lerp(ch.position, uc.position, 0.4f) - f * 0.175f;
                return (c, Quaternion.LookRotation(f, up), up, f, right);
            };
            AddRigid("JetBody", body0, white, t => { var fr = frame(); t.SetPositionAndRotation(fr.c, fr.rot); });
            AddRigid("JetStripe", stripe, blue, t => { var fr = frame(); t.SetPositionAndRotation(fr.c - fr.f * 0.05f, fr.rot); }, false);
            foreach (float sx in new[] { -1f, 1f })
            {
                float s = sx;
                var nz = AddRigid("JetNozzle", noz, grey, t => { var fr = frame(); t.SetPositionAndRotation(fr.c + fr.right * (s * 0.05f) - fr.up * 0.135f - fr.f * 0.01f, fr.rot); });
                // 날개: 몸통 옆에서 바깥·위로, 걸음마다 아주 조금 퍼덕임(몸과 같이 움직임)
                System.Action<Transform> wing = t =>
                {
                    var fr = frame(); float flap = Mathf.Sin(time * 2f * Mathf.PI * 1.5f + (s > 0 ? 0f : 1.2f)) * 4f;
                    var rot = fr.rot * Quaternion.Euler(0f, 0f, s * (12f + flap));
                    t.SetPositionAndRotation(fr.c + fr.right * (s * 0.095f) + fr.up * 0.03f, rot);
                    t.localScale = new Vector3(s * 0.40f, 0.40f, 0.40f);   // 7-4차: 가장 높은 단계라 날개 34 → 40%
                };
                AddRigid("JetWingBack", wingB, blue, wing);
                jetWings.Add(AddRigid("JetWing", wingY, yellow, wing, false));
                var fm = new Material(Shader.Find("Scrun/ImpactFlame")) { name = "JetFlame", hideFlags = HideFlags.DontSave }; fm.SetFloat("_Mode", 1f); fm.SetFloat("_Seed", s * 2.3f);
                fm.SetColor("_Outer", new Color(0.30f, 0.62f, 1f)); fm.SetColor("_Mid", new Color(0.62f, 0.86f, 1f)); fm.SetColor("_CoreC", new Color(0.97f, 1f, 1f)); owned.Add(fm);
                var card = Quad(true); owned.Add(card);
                var ft = MakeRenderer("JetFlame", card, fm, null, false).transform;
                thrust.Add((ft, fm, nz, s));
                jetNozzles.Add(nz);
            }
        }

        // ------------------------------------------------------------------ 움직이기
        void TickGear(float dt)
        {
            if (dt > 1e-5f) { if (posSet) runVel = (transform.position - lastPos) / dt; lastPos = transform.position; posSet = true; }
            foreach (var r in rigids)
            {
                r.place(r.t);
                if (kind == Kind.SparkGear && r.t.name == "AnkleLed")
                {
                    float since = time - (Vector3.Dot(r.t.position - body.position, body.right) < 0f ? stepL : stepR);
                    r.t.localScale = Vector3.one * (since < 0.18f ? 1f + 1.2f * (1f - since / 0.18f) : 1f);
                }
            }
            foreach (var c in cloths) TickCloth(c, dt);
            switch (kind)
            {
                case Kind.SparkGear: TickSteps(dt); TickSparks(dt); break;
                case Kind.WindGear: foreach (var (cl, idx, mk) in scarfEnds) mk.position = cl.p[idx]; TickTrails(dt); break;
                case Kind.FlameGear: TickSteps(dt); TickSparks(dt); TickFinFlames(); TickPuffs(dt); break;
                case Kind.StarGear: TickSteps(dt); TickShed(dt); break;
                case Kind.BoltGear: TickSteps(dt); TickSparks(dt); TickTrails(dt); TickArcs(dt); break;
            }
            var cam = Camera.main;
            foreach (var (t, m, nz, seed) in thrust)
            {
                var up = TorsoUp();
                float fl = 1f + 0.18f * Mathf.Sin(time * 31f + seed * 3f) + 0.1f * Mathf.Sin(time * 47f);
                t.position = nz.position - up * 0.035f;
                var to = cam ? cam.transform.position - t.position : -body.forward; to -= Vector3.Project(to, up);
                if (to.sqrMagnitude > 1e-6f) t.rotation = Quaternion.LookRotation(-to.normalized, -up);
                float sinceJ = time - Mathf.Max(stepL, stepR); float kickJ = sinceJ < 0.3f ? Mathf.Sin(Mathf.Clamp01(sinceJ / 0.3f) * Mathf.PI) : 0f;
                t.localScale = new Vector3((0.14f + 0.05f * kickJ) * FxW, (0.32f + 0.34f * kickJ) * fl * FxW, 1f);
                m.SetFloat("_Fade", 1f);
            }
        }

        void TickCloth(Cloth c, float dt)
        {
            int C = c.C, R = c.R;
            var top = new Vector3[C]; c.top(top);
            if (c.reset)
            {
                for (int j = 0; j < R; j++) for (int i = 0; i < C; i++) { int k = j * C + i; c.p[k] = top[i] + (Vector3.down * 0.7f - body.forward * 0.7f).normalized * (j * c.restV); c.q[k] = c.p[k]; }
                System.Array.Copy(top, c.lastTop, C); c.reset = false;
            }
            if (dt <= 1e-5f) { System.Array.Copy(top, c.lastTop, C); ClothMesh(c); return; }
            var chest = Bone(HumanBodyBones.UpperChest) ?? Bone(HumanBodyBones.Chest);
            var hips = Bone(HumanBodyBones.Hips); var head = Bone(HumanBodyBones.Head);
            var legs = new[] { (Bone(HumanBodyBones.LeftUpperLeg), Bone(HumanBodyBones.LeftLowerLeg)), (Bone(HumanBodyBones.RightUpperLeg), Bone(HumanBodyBones.RightLowerLeg)) };
            float groundY = transform.position.y + 0.01f;
            int sub = Mathf.Max(2, Mathf.CeilToInt(dt / (lite ? 0.012f : 0.006f))); float h = dt / sub;
            var up0 = TorsoUp();
            for (int s = 0; s < sub; s++)
            {
                float u = (s + 1f) / sub; float tt = time - dt + dt * u;
                for (int i = 0; i < C; i++) { var tp = Vector3.Lerp(c.lastTop[i], top[i], u); c.p[i] = tp; c.q[i] = tp; }
                for (int j = 1; j < R; j++)
                {
                    float fall = j / (R - 1f);
                    for (int i = 0; i < C; i++)
                    {
                        int k = j * C + i;
                        var vel = (c.p[k] - c.q[k]) / h;
                        var flutter = body.right * (Mathf.Sin(tt * 10f + j * 0.8f + i * 0.5f) * c.flutter) + Vector3.up * (Mathf.Sin(tt * 7.1f + j * 1.2f - i * 0.4f) * c.flutter * 1.2f);
                        var wind = (-body.forward + Vector3.up * c.lift) * c.wind * Mathf.Lerp(0.4f, 1f, fall);
                        var acc = new Vector3(0f, -9.8f, 0f) - vel * c.drag + wind + flutter * fall;
                        var np = c.p[k] + vel * h * 0.995f + acc * h * h;
                        c.q[k] = c.p[k]; c.p[k] = np;
                    }
                }
                for (int it = 0; it < 5; it++)
                {
                    for (int j = 0; j < R; j++)
                        for (int i = 0; i < C; i++)
                        {
                            int k = j * C + i;
                            if (i < C - 1) Link(c, k, k + 1, c.restH[j]);
                            if (j < R - 1) Link(c, k, k + C, c.restV);
                            if (i < C - 1 && j < R - 1) { float dg = Mathf.Sqrt(c.restH[j] * c.restH[j] + c.restV * c.restV); Link(c, k, k + C + 1, dg); Link(c, k + 1, k + C, dg); }
                        }
                    for (int k = C; k < C * R; k++)
                    {
                        var p = c.p[k];
                        if (c.body)
                        {
                            if (chest) p = PushSphere(p, chest.position - body.forward * 0.02f, 0.165f);
                            if (hips) p = PushSphere(p, hips.position + Vector3.up * 0.04f, 0.15f);
                            if (head) p = PushSphere(p, head.position + up0 * 0.22f, 0.25f);
                            foreach (var (a, b) in legs) if (a && b) p = PushCapsule(p, a.position, b.position, 0.075f);
                            if (chest) { float d = Vector3.Dot(p - (chest.position - body.forward * 0.10f), body.forward); if (d > 0f) p -= body.forward * d; }
                        }
                        if (p.y < groundY) p.y = groundY;
                        c.p[k] = p;
                    }
                }
            }
            System.Array.Copy(top, c.lastTop, C);
            ClothMesh(c);
        }

        void Link(Cloth c, int a, int b, float rest)
        {
            if (rest <= 0f) return;
            var d = c.p[b] - c.p[a]; float l = d.magnitude; if (l < 1e-6f) return;
            float diff = (l - rest) / l; bool pa = a < c.C, pb = b < c.C;
            if (pa && pb) return;
            if (pa) c.p[b] -= d * diff; else if (pb) c.p[a] += d * diff; else { c.p[a] += d * diff * 0.5f; c.p[b] -= d * diff * 0.5f; }
        }

        void ClothMesh(Cloth c)
        {
            int C = c.C, R = c.R; var nrm = new Vector3[C * R];
            for (int j = 0; j < R; j++)
                for (int i = 0; i < C; i++)
                {
                    var dx = C > 1 ? c.p[j * C + Mathf.Min(i + 1, C - 1)] - c.p[j * C + Mathf.Max(i - 1, 0)] : body.right;
                    var dy = c.p[Mathf.Min(j + 1, R - 1) * C + i] - c.p[Mathf.Max(j - 1, 0) * C + i];
                    var n = Vector3.Cross(dx, dy); nrm[j * C + i] = n.sqrMagnitude > 1e-10f ? n.normalized : -body.forward;
                }
            c.mesh.vertices = c.p; c.mesh.normals = nrm; c.mesh.RecalculateBounds();
        }

        // ================================================================== 7-2차: 소품에서 나오는 효과
        Vector3 lastPos, runVel; bool posSet; float stepL = -9f, stepR = -9f;
        float FxW => lite ? 1.35f : 1f;   // 다른 러너용 작은 판은 더 먼 데서 보이므로 효과를 굵게

        // 불티·스파크: 디딜 때 소품(발목 밴드·불꽃 핀)에서 짧은 빛 줄기가 튀어 포물선으로 떨어지며 0.3초에 사라짐.
        //  둥근 점이 아니라 속도 방향으로 늘린 또렷한 줄(흰 심 + 색 테두리) → 그라인더 불꽃 같은 만화 스파크
        class Spark { public Vector3 p, v; public float age, life, w, g, ls, drag; }
        readonly List<Spark> sparks = new List<Spark>();
        Mesh sparkMesh; Color sparkEdge, sparkCore;

        void BuildSparks()
        {
            bool flame = kind == Kind.FlameGear, bolt = kind == Kind.BoltGear;
            // 밝은 길(구름 위 흰 바닥)에서도 보이게 테두리는 진하게, 심은 흰색
            sparkEdge = flame ? new Color(1f, 0.45f, 0.08f) : bolt ? new Color(1f, 0.78f, 0.12f) : new Color(0.10f, 0.58f, 1f);
            sparkCore = flame ? new Color(1f, 0.94f, 0.6f) : bolt ? new Color(1f, 0.98f, 0.82f) : new Color(0.92f, 1f, 1f);
            var mat = RibbonMat(flame ? "Embers" : "Sparks", 1f, 0.7f, 1f); mat.SetColor("_CoreColor", sparkCore);
            sparkMesh = new Mesh { name = "Sparks", hideFlags = HideFlags.DontSave }; sparkMesh.MarkDynamic(); owned.Add(sparkMesh);
            MakeRenderer("Sparks", sparkMesh, mat, null, false);
        }

        // gravity: 아래로 당기는 힘(음수면 불티처럼 위로 뜸), inherit: 달리는 속도를 얼마나 물려받나(1이면 몸 옆에 머묾), lenScale: 줄 길이 배율
        void EmitSparks(Vector3 at, Vector3 outward, int n, float speed, float life, float width, float upBias = 1f, float gravity = 7f, float inherit = 0.55f, float lenScale = 1f, float drag = 0f)
        {
            // 작은 판: 개수는 0.7배, 굵기는 1.35배(뒤 7m에서 봐도 보이게)
            if (lite) n = Mathf.Max(2, Mathf.CeilToInt(n * 0.7f));
            width *= FxW;
            var rnd = new System.Random(stepCount * 131 + n);
            for (int i = 0; i < n; i++)
            {
                float r1 = (float)rnd.NextDouble(), r2 = (float)rnd.NextDouble(), r3 = (float)rnd.NextDouble();
                float up = upBias >= 0f ? (0.9f + 1.6f * r2) * upBias : (0.6f + 1.0f * r2) * upBias;
                var v = runVel * inherit - body.forward * (0.6f + 1.4f * r1) * speed + Vector3.up * up * speed + outward * (0.4f + 1.2f * r3) * speed;
                sparks.Add(new Spark { p = at, v = v, life = life * (0.7f + 0.5f * r1), w = width * (0.75f + 0.5f * r3), g = gravity, ls = lenScale, drag = drag });
            }
        }

        void TickSparks(float dt)
        {
            if (sparkMesh == null) return;
            for (int i = sparks.Count - 1; i >= 0; i--)
            {
                var sp = sparks[i]; sp.age += dt;
                if (sp.age >= sp.life) { sparks.RemoveAt(i); continue; }
                sp.v += new Vector3(0f, -sp.g, 0f) * dt;
                if (sp.drag > 0f) sp.v = runVel + (sp.v - runVel) * Mathf.Exp(-sp.drag * dt);   // 몸 기준 속도만 줄어듦
                sp.p += sp.v * dt;
                if (sp.p.y < transform.position.y + 0.03f) { sparks.RemoveAt(i); continue; }
            }
            // 줄마다 사각형 하나: 머리 = 지금 자리, 꼬리 = 상대 속도(달리는 속도를 뺀) 반대쪽으로 늘림
            var cam = Camera.main; var camPos = cam ? cam.transform.position : body.position - body.forward * 4f + Vector3.up * 2f;
            var v = new List<Vector3>(); var col = new List<Color>(); var uv = new List<Vector2>(); var nr = new List<Vector3>(); var tri = new List<int>();
            foreach (var sp in sparks)
            {
                float k = sp.age / sp.life;
                var rel = sp.v - runVel * 0.85f; float len = Mathf.Clamp(rel.magnitude * 0.085f, 0.07f, 0.32f) * (1f - 0.45f * k) * sp.ls;
                var dir = rel.sqrMagnitude > 1e-6f ? rel.normalized : Vector3.up;
                var a = sp.p; var b = sp.p - dir * len;
                var view = (camPos - a).normalized; var side = Vector3.Cross(dir, view); if (side.sqrMagnitude < 1e-6f) side = body.right; side.Normalize();
                float w = sp.w * (1f - 0.55f * k);
                int o = v.Count;
                v.Add(a - side * w); v.Add(a + side * w); v.Add(b - side * w * 0.3f); v.Add(b + side * w * 0.3f);
                var c = Color.Lerp(sparkEdge, sparkEdge * 0.8f, k); c.a = 1f - k * k;
                for (int q = 0; q < 4; q++) { col.Add(c); nr.Add(view); }
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(0, 1)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(1, 1));
                tri.Add(o); tri.Add(o + 2); tri.Add(o + 1); tri.Add(o + 1); tri.Add(o + 2); tri.Add(o + 3);
            }
            sparkMesh.Clear(); sparkMesh.SetVertices(v); sparkMesh.SetColors(col); sparkMesh.SetUVs(0, uv); sparkMesh.SetNormals(nr); sparkMesh.SetTriangles(tri, 0); sparkMesh.RecalculateBounds();
        }

        // 디딜 때(RunImpact.OnStep): 스파크는 발목 밴드 뒤에서, 불티는 발뒤꿈치 불꽃 핀 꼭대기에서
        void GearStep(FootTrack f)
        {
            var toe = f.toes ? f.toes.position : f.foot.position + body.forward * 0.1f;
            var d = toe - f.foot.position; d.y = 0f; if (d.sqrMagnitude < 1e-6f) d = body.forward; d.Normalize();
            var outward = body.right * f.side;
            if (f.side < 0f) stepL = time; else stepR = time;
            if (kind == Kind.SparkGear)
            {
                var lo = Bone(f.side < 0 ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
                var at = lo ? Vector3.Lerp(lo.position, f.foot.position, 0.8f) - d * 0.075f : f.foot.position;
                EmitSparks(at + Vector3.up * 0.02f, outward, 11, 1.35f, 0.40f, 0.036f, 1.35f, 6f);
            }
            else if (kind == Kind.FlameGear)
            {
                var at = f.foot.position - d * 0.10f + Vector3.up * 0.20f;
                EmitSparks(at, outward * 0.45f, 12, 0.6f, 0.75f, 0.040f, 1.0f, -3.2f, 0.8f, 0.75f, 2.0f);
                SpawnPuff(f.foot.position - d * 0.12f + Vector3.up * 0.16f + outward * 0.03f);
            }
            else if (kind == Kind.StarGear) StarStep(f);
            else if (kind == Kind.BoltGear && jetNozzles.Count > 0)
            {
                // 박찰 때마다 그쪽 노즐에서 노란 불티가 아래·뒤로 튐
                var nz = jetNozzles[f.side < 0f ? 0 : jetNozzles.Count - 1];
                EmitSparks(nz.position - TorsoUp() * 0.08f, outward * 0.5f, 14, 1.1f, 0.30f, 0.036f, -0.5f, 3f, 0.75f);
            }
        }

        // 불꽃 핀이 실제로 탐: 핀 위에 만화 불꽃 면(카메라를 봄), 늘 일렁임
        readonly List<(Transform card, Material m, Transform fin)> finFlames = new List<(Transform, Material, Transform)>();
        void BuildFinFlames()
        {
            var sh = Shader.Find("Scrun/ImpactFlame"); var q = Quad(true); owned.Add(q); int i = 0;
            foreach (var r in rigids)
            {
                if (r.t.name != "HeelFinOuter") continue;
                var m = new Material(sh) { name = "FinFlame", hideFlags = HideFlags.DontSave }; m.SetFloat("_Mode", 1f); m.SetFloat("_Seed", i++ * 1.9f);
                m.SetColor("_Outer", flameOuter); m.SetColor("_Mid", flameMid); m.SetColor("_CoreC", flameCore); owned.Add(m);
                finFlames.Add((MakeRenderer("FinFlame", q, m, null, false).transform, m, r.t));
            }
        }
        void TickFinFlames()
        {
            var cam = Camera.main;
            foreach (var (card, m, fin) in finFlames)
            {
                // 핀 윗부분에서 피어오름(카메라 쪽으로 조금 앞). 평소엔 작게, 그 발로 박차고 나갈 때 0.3초 크게
                card.position = fin.TransformPoint(new Vector3(0.0f, 0.62f, -0.12f));
                var to = cam ? cam.transform.position - card.position : -body.forward; to.y = 0f;
                if (to.sqrMagnitude > 1e-6f) card.rotation = Quaternion.LookRotation(-to.normalized, Vector3.up);
                float side = Vector3.Dot(fin.position - body.position, body.right) < 0f ? -1f : 1f;
                float since = time - (side < 0f ? stepL : stepR);
                float kick = since < 0.32f ? Mathf.Sin(Mathf.Clamp01(since / 0.32f) * Mathf.PI) : 0f;
                float fl = 1f + 0.15f * Mathf.Sin(time * 19f + side * 2f) + 0.1f * Mathf.Sin(time * 31f);
                card.localScale = new Vector3((0.21f + 0.08f * kick) * FxW, (0.30f + 0.32f * kick) * fl * FxW, 1f);
                m.SetFloat("_Fade", 1f);
            }
        }

        // 7-3차 불꽃 발자국: 박찰 때 불꽃 핀에서 불꽃 하나가 떨어져 나와 그 자리에서 위로 피어오르며 커지고 0.45초에 사라짐(공중, 바닥에 안 남음)
        class Puff { public Transform t; public Material m; public float age = 999f, life; public Vector3 v; }
        readonly List<Puff> puffs = new List<Puff>();
        void BuildFlamePuffs()
        {
            var sh = Shader.Find("Scrun/ImpactFlame"); var q = Quad(true); owned.Add(q);
            for (int i = 0; i < 8; i++)
            {
                var m = new Material(sh) { name = "FlamePuff", hideFlags = HideFlags.DontSave }; m.SetFloat("_Mode", 1f); m.SetFloat("_Seed", 3.1f + i * 1.7f);
                m.SetColor("_Outer", flameOuter); m.SetColor("_Mid", flameMid); m.SetColor("_CoreC", flameCore); owned.Add(m);
                var mr = MakeRenderer("FlamePuff", q, m, null, false); mr.gameObject.SetActive(false);
                puffs.Add(new Puff { t = mr.transform, m = m });
            }
        }
        void SpawnPuff(Vector3 at)
        {
            Puff free = null; foreach (var p in puffs) if (p.age >= p.life) { free = p; break; }
            if (free == null) return;
            free.t.position = at; free.age = 0f; free.life = 0.40f; free.v = runVel * 0.65f + Vector3.up * 1.3f;
            free.t.gameObject.SetActive(true);
        }
        void TickPuffs(float dt)
        {
            var cam = Camera.main;
            foreach (var p in puffs)
            {
                if (p.age >= p.life) continue;
                p.age += dt; if (p.age >= p.life) { p.t.gameObject.SetActive(false); continue; }
                float k = p.age / p.life;
                p.v.y = Mathf.Lerp(p.v.y, 0.6f, 1f - Mathf.Exp(-3f * dt));
                p.t.position += p.v * dt;
                var to = cam ? cam.transform.position - p.t.position : -body.forward; to.y = 0f;
                if (to.sqrMagnitude > 1e-6f) p.t.rotation = Quaternion.LookRotation(-to.normalized, Vector3.up);
                float grow = k < 0.2f ? k / 0.2f : 1f;
                p.t.localScale = new Vector3((0.15f + 0.10f * k) * grow * FxW, (0.24f + 0.20f * k) * grow * FxW, 1f);
                p.m.SetFloat("_Fade", 1f - k * k);
            }
        }

        // 바람 자국: 스카프 꼬리 끝에서 흰 바람 결이 흘러나옴(꼬리 끝을 따라 그어지는 0.22초 선)
        readonly List<(Cloth c, int idx, Transform marker)> scarfEnds = new List<(Cloth, int, Transform)>();
        void BuildScarfWind()
        {
            var mat = RibbonMat("ScarfWind", 1f, 0.5f, 1f);
            foreach (var c in scarfTails)
            {
                // 7-3차: 끝 한 점(가는 결 하나)은 게임 화면에서 약했음 → 꼬리 끝·2/3·1/3 세 점에서 가는 결 셋(리본처럼 넓히지 않고 줄 수로)
                foreach (var (row, life, w) in new[] { (c.R - 1, 0.30f, 0.030f), (c.R * 2 / 3, 0.25f, 0.024f), (c.R / 3, 0.20f, 0.020f) })
                {
                    var mk = new GameObject("ScarfWind") { hideFlags = HideFlags.DontSave }.transform; owned.Add(mk.gameObject);
                    scarfEnds.Add((c, row * c.C + c.C / 2, mk));
                    AddTrail(mk, null, Vector3.zero, TrailSpark, life, w * FxW, new Color(0.97f, 1f, 1f, 0.95f), new Color(0.20f, 0.72f, 0.86f, 0f), mat, scarfEnds.Count);
                }
            }
        }

        // 별빛 오라: 망토 아래 끝에서 작은 별이 떨어져 천천히 돌며 작아짐(그 자리에 떠 있다 뒤로 멀어짐)
        class Shed { public Transform t; public Vector3 v; public float age = 999f, life, spin; }
        readonly List<Shed> shed = new List<Shed>();
        float shedT;
        void BuildShed()
        {
            var gold = Lit("ShedGold", starGold, 0.75f, starGold * 0.8f); var cyan = Lit("ShedCyan", starCyan, 0.75f, starCyan * 0.8f);
            // 7-4차(단계 순서: 별빛 7회 > 불꽃 4회): 별 지름 12 → 15cm, 40개
            var m = StarMesh(0.072f * FxW); owned.Add(m);
            for (int i = 0; i < 40; i++) { var mr = MakeRenderer("ShedStar", m, i % 3 == 0 ? cyan : gold, null, false); mr.gameObject.SetActive(false); shed.Add(new Shed { t = mr.transform }); }
        }
        bool SpawnShed(Vector3 p, Vector3 v, float life, float spin)
        {
            Shed free = null; foreach (var s in shed) if (s.age >= s.life) { free = s; break; }
            if (free == null) return false;
            free.t.position = p; free.age = 0f; free.life = life; free.v = v; free.spin = spin;
            free.t.gameObject.SetActive(true); return true;
        }
        // 디딜 때 망토 아래 끝 양 귀퉁이·가운데에서 별 셋이 위·바깥으로 튀어 오름(0.6초)
        void StarStep(FootTrack f)
        {
            if (capeCloth == null) return;
            int C = capeCloth.C, R = capeCloth.R;
            foreach (var (col, up) in new[] { (0, 1.0f), (C - 1, 1.0f), (C / 2, 1.35f) })
            {
                var p = capeCloth.p[(R - 1) * C + col];
                var side = Vector3.Project(p - body.position, body.right); side.y = 0f; side = side.sqrMagnitude > 1e-6f ? side.normalized : body.right * f.side;
                SpawnShed(p, runVel * 0.5f + Vector3.up * up + side * 0.7f, 0.6f, 360f * (col == 0 ? -1f : 1f));
            }
        }
        void TickShed(float dt)
        {
            if (capeCloth == null) return;
            shedT += dt;
            int n = 0;
            float every = lite ? 0.045f : 0.05f;   // 작은 판은 별이 작게 보여 조금 더 자주(별은 물체 40개 재사용이라 부담 적음)
            while (shedT > every) { shedT -= every; n++; }
            for (int k = 0; k < n; k++)
            {
                int col = (int)(Mathf.Abs(Mathf.Sin(time * 13.7f + k)) * (capeCloth.C - 1) + 0.5f);
                var p = capeCloth.p[(capeCloth.R - 1) * capeCloth.C + col];
                if (!SpawnShed(p, runVel * 0.30f + Vector3.down * 0.06f + body.right * Mathf.Sin(time * 9f + k) * 0.35f,
                    0.70f + 0.2f * Mathf.Abs(Mathf.Sin(time * 7f + k)), 180f + 120f * Mathf.Sin(time * 5f + k))) break;   // 7-4차: 0.9–1.2 → 0.7–0.9초
            }
            var cam = Camera.main;
            foreach (var s in shed)
            {
                if (s.age >= s.life) continue;
                s.age += dt; if (s.age >= s.life) { s.t.gameObject.SetActive(false); continue; }
                float k = s.age / s.life;
                s.v += Vector3.down * 0.15f * dt; s.t.position += s.v * dt;
                float sc = k < 0.15f ? k / 0.15f : Mathf.Pow(1f - (k - 0.15f) / 0.85f, 1.3f);
                s.t.localScale = Vector3.one * sc;
                var face = cam ? (cam.transform.position - s.t.position).normalized : -body.forward;
                s.t.rotation = Quaternion.LookRotation(-face, Vector3.up) * Quaternion.Euler(0f, 0f, s.age * s.spin);
            }
        }

        // 번개 질주: 노즐 분사 자국(파란 선 0.2초) + 날개 끝 ↔ 몸통 사이에 0.9초마다 번개가 튐(0.16초)
        readonly List<Transform> jetNozzles = new List<Transform>(), jetWings = new List<Transform>();
        readonly List<(Mesh mesh, MeshRenderer mr, Mesh fork, MeshRenderer fmr, Transform wing)> arcs = new List<(Mesh, MeshRenderer, Mesh, MeshRenderer, Transform)>();
        void BuildJetEffects()
        {
            var ex = RibbonMat("JetExhaust", 1f, 0.55f, 1f);
            foreach (var nz in jetNozzles)
            {
                var mk = new GameObject("JetExhaust") { hideFlags = HideFlags.DontSave }.transform; mk.SetParent(nz, false); mk.localPosition = Vector3.down * 0.09f; owned.Add(mk.gameObject);
                AddTrail(mk, null, Vector3.zero, TrailSpark, 0.30f, 0.11f * FxW, new Color(0.36f, 0.68f, 1f, 1f), new Color(0.16f, 0.40f, 0.95f, 0f), ex, 0f);
            }
            var am = RibbonMat("JetArc", 1f, 0.7f, 1f);
            foreach (var w in jetWings)
            {
                var m = new Mesh { name = "JetArc", hideFlags = HideFlags.DontSave }; m.MarkDynamic(); owned.Add(m);
                var mr = MakeRenderer("JetArc", m, am, null, false); mr.enabled = false;
                var fm = new Mesh { name = "JetArcFork", hideFlags = HideFlags.DontSave }; fm.MarkDynamic(); owned.Add(fm);
                var fmr = MakeRenderer("JetArcFork", fm, am, null, false); fmr.enabled = false;
                arcs.Add((m, mr, fm, fmr, w));
            }
        }
        void TickArcs(float dt)
        {
            float ph = Mathf.Repeat(time, 0.45f);
            int frame = Mathf.FloorToInt(time * 20f);
            for (int i = 0; i < arcs.Count; i++)
            {
                var (m, mr, fm, fmr, w) = arcs[i];
                bool on = ph < 0.22f;   // 0.45초마다 양 날개에서 0.22초(7-3차: 0.6초마다는 보이는 때가 적었음)
                mr.enabled = on; fmr.enabled = on; if (!on) continue;
                // 머리가 몸 가운데를 가리므로 날개 끝에서 바깥(날개 방향)·조금 아래로 30cm 뻗음
                var tip = w.TransformPoint(new Vector3(1.0f, 0.62f, 0f)); var mid = w.TransformPoint(new Vector3(0.45f, 0.40f, 0f));
                var dir = (tip - mid); dir.y *= 0.3f; dir.Normalize();
                var end = tip + dir * 0.42f + Vector3.down * 0.12f;   // 7-4차: 30 → 42cm, 갈래 하나 더
                var rnd = new System.Random(frame * 17 + i);
                var pts = new List<(Vector3, float)>();
                for (int k = 0; k <= 8; k++)
                {
                    float u = k / 8f; var p = Vector3.Lerp(tip, end, u);
                    if (k > 0 && k < 8) p += Random3(rnd) * 0.045f;
                    pts.Add((p, u));
                }
                BuildStrip(m, pts, k => Mathf.Lerp(0.055f, 0.03f, k) * FxW, k => { var c = boltEdge; c.a = 1f; return c; });
                var fs = ((Vector3, float))pts[3]; var f0 = fs.Item1; var fend = f0 + dir * 0.16f + Vector3.down * 0.20f;
                var fpts = new List<(Vector3, float)>();
                for (int k = 0; k <= 5; k++) { float u = k / 5f; var p = Vector3.Lerp(f0, fend, u); if (k > 0 && k < 5) p += Random3(rnd) * 0.035f; fpts.Add((p, u)); }
                BuildStrip(fm, fpts, k => Mathf.Lerp(0.035f, 0.02f, k) * FxW, k => { var c = boltEdge; c.a = 1f; return c; });
            }
        }
        static Vector3 Random3(System.Random r) => new Vector3((float)r.NextDouble() * 2f - 1f, (float)r.NextDouble() * 2f - 1f, (float)r.NextDouble() * 2f - 1f);

        // ------------------------------------------------------------------ 모양 만들기
        static List<Vector2> FlameOutline() => new List<Vector2> {
            new Vector2(0f, 0f), new Vector2(0.28f, 0.05f), new Vector2(0.40f, 0.22f), new Vector2(0.38f, 0.42f), new Vector2(0.50f, 0.66f),
            new Vector2(0.30f, 0.50f), new Vector2(0.20f, 0.68f), new Vector2(0.06f, 1.00f), new Vector2(-0.06f, 0.70f), new Vector2(-0.18f, 0.55f),
            new Vector2(-0.40f, 0.72f), new Vector2(-0.36f, 0.44f), new Vector2(-0.40f, 0.22f), new Vector2(-0.28f, 0.05f) };

        // 번개 모양(위가 몸 쪽, 아래로 뾰족). 날개로 쓸 때 x를 좌우로 뒤집음
        static List<Vector2> BoltOutline() => new List<Vector2> {
            new Vector2(0.00f, 0.00f), new Vector2(0.34f, 0.10f), new Vector2(0.22f, 0.20f), new Vector2(0.62f, 0.34f),
            new Vector2(0.44f, 0.42f), new Vector2(1.00f, 0.62f), new Vector2(0.30f, 0.50f), new Vector2(0.46f, 0.40f),
            new Vector2(0.06f, 0.26f), new Vector2(0.16f, 0.16f) };

        static List<Vector2> Scale(List<Vector2> pts, float s, Vector2 off) { var r = new List<Vector2>(); foreach (var p in pts) r.Add(p * s + off); return r; }

        static float Area(List<Vector2> p) { float a = 0f; for (int i = 0; i < p.Count; i++) { var u = p[i]; var v = p[(i + 1) % p.Count]; a += u.x * v.y - v.x * u.y; } return a * 0.5f; }

        static List<int> EarClip(List<Vector2> poly)
        {
            var idx = new List<int>(); for (int i = 0; i < poly.Count; i++) idx.Add(i);
            if (Area(poly) < 0f) idx.Reverse();
            var tris = new List<int>(); int guard = 0;
            while (idx.Count > 3 && guard++ < 1000)
            {
                bool cut = false;
                for (int i = 0; i < idx.Count; i++)
                {
                    int a = idx[(i + idx.Count - 1) % idx.Count], b = idx[i], c = idx[(i + 1) % idx.Count];
                    var A = poly[a]; var B = poly[b]; var Cc = poly[c];
                    if ((B.x - A.x) * (Cc.y - A.y) - (B.y - A.y) * (Cc.x - A.x) <= 0f) continue;   // 볼록한 꼭짓점만
                    bool inside = false;
                    foreach (int o in idx) { if (o == a || o == b || o == c) continue; if (InTri(poly[o], A, B, Cc)) { inside = true; break; } }
                    if (inside) continue;
                    tris.Add(a); tris.Add(b); tris.Add(c); idx.RemoveAt(i); cut = true; break;
                }
                if (!cut) break;
            }
            if (idx.Count == 3) { tris.Add(idx[0]); tris.Add(idx[1]); tris.Add(idx[2]); }
            return tris;
        }
        static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y), d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y), d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0; return !(neg && pos);
        }

        // 2D 모양을 두께 depth로 세움(앞 −z·뒤 +z, 옆면은 각진 면). 크기는 unit 그대로(놓을 때 localScale)
        static Mesh Extrude(List<Vector2> pts, float depth, float placeScale)
        {
            var poly = new List<Vector2>(pts); if (Area(poly) < 0f) poly.Reverse();
            var tri = EarClip(poly); int n = poly.Count; float dz = depth * 0.5f / Mathf.Max(placeScale, 1e-4f);   // 놓을 때 placeScale배 하므로 실제 두께가 depth가 되게
            var v = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i < n; i++) v.Add(new Vector3(poly[i].x, poly[i].y, -dz));
            for (int i = 0; i < tri.Count; i += 3) { t.Add(tri[i]); t.Add(tri[i + 2]); t.Add(tri[i + 1]); }
            for (int i = 0; i < n; i++) v.Add(new Vector3(poly[i].x, poly[i].y, dz));
            for (int i = 0; i < tri.Count; i += 3) { t.Add(n + tri[i]); t.Add(n + tri[i + 1]); t.Add(n + tri[i + 2]); }
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n; int b = v.Count;
                v.Add(new Vector3(poly[i].x, poly[i].y, -dz)); v.Add(new Vector3(poly[j].x, poly[j].y, -dz)); v.Add(new Vector3(poly[j].x, poly[j].y, dz)); v.Add(new Vector3(poly[i].x, poly[i].y, dz));
                t.Add(b); t.Add(b + 1); t.Add(b + 2); t.Add(b); t.Add(b + 2); t.Add(b + 3);
            }
            var m = new Mesh { name = "ImpactExtrude", hideFlags = HideFlags.DontSave };
            m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        // 둥근 상자(초타원체): size = 전체 폭·높이·깊이, n 작을수록 각짐
        static Mesh SuperEllipsoid(Vector3 size, float n, int lon, int lat)
        {
            var m = new Mesh { name = "ImpactRoundBox", hideFlags = HideFlags.DontSave };
            var v = new List<Vector3>(); var t = new List<int>();
            float S(float x, float e) => Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), e);
            for (int i = 0; i <= lat; i++)
            {
                float a = -Mathf.PI / 2f + Mathf.PI * i / lat;
                for (int j = 0; j <= lon; j++)
                {
                    float b = -Mathf.PI + 2f * Mathf.PI * j / lon;
                    float x = S(Mathf.Cos(a), n) * S(Mathf.Cos(b), n), y = S(Mathf.Sin(a), n), z = S(Mathf.Cos(a), n) * S(Mathf.Sin(b), n);
                    v.Add(new Vector3(x * size.x * 0.5f, y * size.y * 0.5f, z * size.z * 0.5f));
                }
            }
            for (int i = 0; i < lat; i++) for (int j = 0; j < lon; j++) { int a = i * (lon + 1) + j, b = a + lon + 1; t.Add(a); t.Add(a + 1); t.Add(b); t.Add(a + 1); t.Add(b + 1); t.Add(b); }
            m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        static Mesh Cylinder(float rTop, float rBot, float hgt, int seg)
        {
            var m = new Mesh { name = "ImpactCylinder", hideFlags = HideFlags.DontSave };
            var v = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i <= seg; i++) { float a = 2f * Mathf.PI * i / seg; var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); v.Add(d * rTop + Vector3.up * hgt * 0.5f); v.Add(d * rBot - Vector3.up * hgt * 0.5f); }
            for (int i = 0; i < seg; i++) { int a = i * 2; t.Add(a); t.Add(a + 2); t.Add(a + 1); t.Add(a + 1); t.Add(a + 2); t.Add(a + 3); }
            int c0 = v.Count; v.Add(Vector3.up * hgt * 0.5f);
            for (int i = 0; i < seg; i++) { t.Add(c0); t.Add(i * 2 + 2); t.Add(i * 2); }
            m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }
    }
}
