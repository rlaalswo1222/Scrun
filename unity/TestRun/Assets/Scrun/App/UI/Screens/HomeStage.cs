using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace Scrun.App
{
    // 홈 B-01 무대(계획 0091 PR 3, 프로토 12/03 "지구 위 러닝머신"). 바탕(지구·러닝머신·로켓)은 상준 Blender 렌더 그림(HomeStage.png),
    // 그 위 아바타는 Unity 실시간 3D(아바타 v10 + 지금 러닝복 단계, 12/03 민재 결정: 프로토 장면 묶음은 Lv.2 옷만 있어서).
    // 아바타만 따로 카메라로 RenderTexture에 그려(투명 바탕) 그림 칸에 얹고, 앞쪽 손잡이 층(HomeStageRail.png)을 그 위에 다시 얹는다.
    // 좌표는 프로토와 같은 646×646 무대 상자(CSS px). 카메라는 프로토 렌더와 같은 자리에 아바타가 서도록 맞춘 값(12/03 나란히 비교).
    //
    // 동작 흐름(프로토 home.js startTread): 들어오면 잠깐 달리다(2.1초) 걷기로 늦추고 멈춰 쉼(5초 안에 멈춤, WCAG 2.2.2) → 누르면 다시
    // 달렸다 쉼 → "달리기 시작"은 달리기로 빨라진 뒤 넘어감. 로켓을 안고 날아가는 연출은 로켓·안기 동작 3D 원본이 오면(상준) 그때.
    // 화면이 숨으면 카메라를 끄고(그리기 비용 0), 화면이 없어지면 3D 물체·RenderTexture를 지운다
    // 무대 한 벌의 자리 값. V1 = 지금 홈(프로토 12/03, 646 상자를 USS가 0.8배), V2 = 시험 홈(계획 0092, 390 pt 상자 그대로)
    public sealed class StageLayout
    {
        public float Box;          // 무대 상자 한 변(그림 좌표)
        public Vector2 Anchor;     // 카메라가 겨누는 점(아바타 발 위 AimHeight)이 그림에 오는 자리
        public Rect AvatarBox;     // 아바타를 그리는 칸(달릴 때 팔·다리 여유)
        public Rect RailBox;       // 앞 손잡이 층
        public Rect HitBox;        // 누르는 자리
        public float PixelsPerUnit; // RenderTexture 밀도(아이폰 3배 기준)
        public float Pitch, Distance, FullFov, AvatarYaw, AimHeight;
        public string ImageClass, BgClass, RailClass;
        public bool FitTop;        // 무대 칸이 길면 그림을 내림(V1). V2는 USS가 아래에 붙임
        public Rect SatelliteBox;  // 떠다니는 인공위성(없으면 width 0)
        public Rect ShadowBox;     // 발밑 그림자(없으면 width 0)
        public StageLight[] Lights; // 아바타만 비추는 방향광(무대 그림의 빛 방향에 맞춤)
        public Rect SkyBox;        // 무대 그림 하늘에 반짝이는 별·별똥별 층(AmbientSky, 없으면 width 0). 화면 층은 무대 그림에 가려져서 따로
        public float BaseColor;       // 0이 아니면 아바타 재질 _BaseColor를 이 밝기로(재질은 맵과 같이 써서 1.5로 밝혀 둠 → 밤 무대에선 머리가 하얗게 뜸)

        // 카메라(아바타 기준): 18° 내려다봄, 거리 20.2 m, 세로 화각 20°(무대 상자 전체 기준), 아바타는 -115°(콘솔 쪽, 얼굴이 살짝 보임)
        public static readonly StageLayout V1 = new StageLayout
        {
            Box = 646f, Anchor = new Vector2(323f, 323f),
            AvatarBox = new Rect(222f, 170f, 210f, 220f),
            RailBox = new Rect(272.5f, 283f, 48f, 14f),       // home_stage_assets.py RAIL ÷ 2
            HitBox = new Rect(259.6f, 206.1f, 112.6f, 189f),  // 프로토 treadStage hit
            PixelsPerUnit = 2.5f,                             // 무대 0.8배 × 아이폰 3배 ≈ 2.4
            Pitch = 18f, Distance = 20.2f, FullFov = 20f, AvatarYaw = -115f, AimHeight = 0.35f,
            ImageClass = "hs-stage-img", BgClass = "hs-stage-bg", RailClass = "hs-stage-rail", FitTop = true,
            Lights = new[]
            {
                new StageLight(new Vector3(28f, -40f, 0f), new Color(1f, 0.97f, 0.94f), 1.05f),  // 주 조명
                new StageLight(new Vector3(10f, 120f, 0f), new Color(1f, 0.72f, 0.88f), 0.55f),  // 오른쪽 뒤 분홍 테(프로토 렌더 빛)
                new StageLight(new Vector3(-30f, 200f, 0f), new Color(0.55f, 0.7f, 1f), 0.35f),  // 아래 왼쪽 푸른 반사
            },
        };

        // 시험 홈(계획 0092): HomeStageV2.png 1200² = 390 pt 상자. 손잡이는 home_stage_v2_assets.py가 찍은 자리,
        // 자리·방향·크기는 시안과 나란히 맞춘 값(12/04 민재: 옆모습·벨트 가운데는 시안과 다름 → 콘솔 쪽에 붙어 서고 몸 앞이 3/4 보이게):
        // 발은 콘솔 가까이 벨트 위, 아바타 -133°, 세로 화각 15.2°(시안 캐릭터 키 약 119 pt).
        // 벨트 면(그림 좌표): 먼 쪽 (157,303)→(237,290), 가까운 쪽 (165,319)→(262,303), 화면에선 16 pt 띠. 발가락 뼈를 바닥에 투영해 잰 발 자리가
        // 쉬기·달리기 모두 x 178–209, y 302–311로 띠 안(12/04, 처음엔 안쪽 발이 먼 쪽 끝 밖이라 5 내림), 키는 시안 캐릭터(112 pt)에 맞춘 화각
        public static readonly StageLayout V2 = new StageLayout
        {
            Box = 390f, Anchor = new Vector2(197f, 281f),
            AvatarBox = new Rect(127f, 166f, 152f, 158f),
            RailBox = new Rect(155.7f, 247.7f, 36.7f, 9.1f),
            HitBox = new Rect(160f, 180f, 80f, 125f),
            PixelsPerUnit = 3f,
            Pitch = 18f, Distance = 20.2f, FullFov = 15.2f, AvatarYaw = -133f, AimHeight = 0.35f,
            ImageClass = "hs-stage-img-v2", BgClass = "hs-stage-bg-v2", RailClass = "hs-stage-rail-v2", FitTop = false,
            SatelliteBox = new Rect(276f, 92f, 56f, 50f),
            ShadowBox = new Rect(164f, 298f, 62f, 16f),
            SkyBox = new Rect(0f, 0f, 390f, 205f),          // 러닝머신 콘솔 위(그림 y 208)까지만: 별똥별이 물체 앞을 지나지 않게
            // 무대 그림은 왼쪽 위 앞에서 빛이 오고(로켓·콘솔 왼쪽이 밝음) 오른쪽에 푸른 테 → 그 방향으로. 처음 V1 조명(오른쪽 앞) × 0.85·재질 1.2는
            // 아바타만 고르게 밝아 따로 놀았음(12/04 민재) → 재질 1.15, 로켓 흰색과 나란히 비교해 고름
            BaseColor = 1.15f,
            Lights = new[]
            {
                new StageLight(new Vector3(38f, 40f, 0f), new Color(1f, 0.95f, 0.9f), 0.95f),    // 왼쪽 위 앞, 따뜻한 흰색
                new StageLight(new Vector3(12f, 235f, 0f), new Color(0.5f, 0.72f, 1f), 0.9f),    // 오른쪽 뒤 푸른 테
                new StageLight(new Vector3(-25f, 160f, 0f), new Color(0.35f, 0.45f, 0.8f), 0.25f), // 아래 앞 남색(밤 언덕 반사)
            },
        };
    }

    public readonly struct StageLight
    {
        public readonly Vector3 Euler;
        public readonly Color Color;
        public readonly float Intensity;
        public StageLight(Vector3 euler, Color color, float intensity) { Euler = euler; Color = color; Intensity = intensity; }
    }

    public sealed class HomeStage : IDisposable
    {
        public float Box => L.Box;
        Rect AvatarBox => L.AvatarBox;
        Rect RailBox => L.RailBox;
        Rect HitBox => L.HitBox;
        readonly StageLayout L;
        const string AvatarResource = "Home/HomeAvatar";
        const int FallbackLayer = 31;

        // 걸음 속도(km/h) — 애니메이터 Walk·Run 블렌드(AvatarGait 컨트롤러)
        const float RunKmh = 8f, WalkKmh = 3.5f, GoKmh = 10f;
        static readonly int SpeedParam = Animator.StringToHash("SpeedKmh");
        static readonly int IdleState = Animator.StringToHash("Idle");
        static readonly int WalkState = Animator.StringToHash("Walk");
        static readonly int RunState = Animator.StringToHash("Run");

        public readonly VisualElement Image;   // 646 상자(USS가 0.8배·위치를 정함)
        public readonly Button Hit;
        public readonly Label Bubble;
        readonly VisualElement avatarView;
        readonly VisualElement satellite;
        IVisualElementScheduledItem satelliteFloat;
        readonly AmbientSky sky;

        GameObject world;
        Camera cam;
        Animator animator;
        Renderer[] outfits;
        RenderTexture rt;
        IVisualElementScheduledItem phase, bubbleHide;
        int outfitLevel;
        bool going;

        public enum Pose { Idle, Run, Walk }
        public Pose Now { get; private set; } = Pose.Idle;
        internal bool Has3D => world != null;
        internal bool Going => going; // "달리기 시작" 연출 중(화면이 다른 입력을 막음)

        public HomeStage(VisualElement host, StageLayout layout = null)
        {
            L = layout ?? StageLayout.V1;
            Image = new VisualElement { name = "stage-img", pickingMode = PickingMode.Ignore };
            Image.AddToClassList(L.ImageClass);
            var bg = new VisualElement { pickingMode = PickingMode.Ignore };
            bg.AddToClassList(L.BgClass);
            Image.Add(bg);
            if (L.SkyBox.width > 0f)
            {
                var skyBox = Place(new VisualElement { name = "stage-sky", pickingMode = PickingMode.Ignore }, L.SkyBox);
                skyBox.style.overflow = Overflow.Hidden;
                sky = new AmbientSky(921, 7, 1, 2); // 무대 하늘(화면의 24%쯤)에 맞춘 개수, 별똥별은 여기서만(콘솔 위에서 잘림)
                skyBox.Add(sky);
                Image.Add(skyBox);
            }
            if (L.SatelliteBox.width > 0f)
            {
                satellite = Place(new VisualElement { name = "stage-satellite", pickingMode = PickingMode.Ignore }, L.SatelliteBox);
                satellite.AddToClassList("hs-satellite");
                Image.Add(satellite);
            }
            if (L.ShadowBox.width > 0f)
            {
                var shadow = Place(new VisualElement { name = "stage-shadow", pickingMode = PickingMode.Ignore }, L.ShadowBox);
                shadow.AddToClassList("hs-avatar-shadow");
                Image.Add(shadow);
            }
            avatarView = Place(new VisualElement { name = "stage-avatar", pickingMode = PickingMode.Ignore }, AvatarBox);
            Image.Add(avatarView);
            var rail = Place(new VisualElement { pickingMode = PickingMode.Ignore }, RailBox);
            rail.AddToClassList(L.RailClass);
            Image.Add(rail);
            Hit = Place(new Button { name = "stage-hit" }, HitBox);
            Hit.AddToClassList("hs-stage-hit");
            Image.Add(Hit);
            Bubble = new Label { name = "stage-bubble", pickingMode = PickingMode.Ignore };
            Bubble.AddToClassList("hs-bubble");
            Bubble.style.left = HitBox.xMax - 8f;
            Bubble.style.top = HitBox.y + 6f;
            Image.Add(Bubble);
            host.Add(Image);
            host.RegisterCallback<GeometryChangedEvent>(e => FitImage(e.newRect.height));
        }

        // 무대 칸이 기본 350보다 길면(긴 화면) 그림을 그만큼 내려 지구가 이름판에 붙게, 짧으면 그대로 두어 이름판이 지구 아래를 덮음(프로토 --cut)
        public const float StageHeight = 350f, ImageTop = -50f;

        void FitImage(float height)
        {
            if (L.FitTop) Image.style.top = ImageTop + Mathf.Max(0f, height - StageHeight);
        }

        static T Place<T>(T el, Rect r) where T : VisualElement
        {
            el.style.position = Position.Absolute;
            el.style.left = r.x;
            el.style.top = r.y;
            el.style.width = r.width;
            el.style.height = r.height;
            return el;
        }

        // 화면이 보일 때. 3D를 처음이면 만들고 카메라를 켠다. 레벨은 러닝복 단계(1–6, 모르면 1)
        public void Show(int level)
        {
            if (!Application.isPlaying) return; // EditMode 테스트: 3D 없이 UI만
            sky?.Play();
            if (satellite != null)
            {
                if (satelliteFloat == null) satelliteFloat = UiMotion.Float(satellite, 6f, 6f);
                else satelliteFloat.Resume();
            }
            if (world == null) Build();
            if (world == null) return;
            SetOutfit(level);
            world.SetActive(true);
            cam.enabled = true;
        }

        public void Hide()
        {
            phase?.Pause();
            satelliteFloat?.Pause();
            sky?.Pause();
            if (world == null) return;
            cam.enabled = false;
            world.SetActive(false);
        }

        public void Dispose()
        {
            phase?.Pause();
            bubbleHide?.Pause();
            satelliteFloat?.Pause();
            sky?.Pause();
            avatarView.style.backgroundImage = StyleKeyword.None; // 지운 RenderTexture를 가리키지 않게
            if (world != null) UnityEngine.Object.Destroy(world);
            world = null;
            cam = null;
            animator = null;
            if (rt != null)
            {
                rt.Release();
                UnityEngine.Object.Destroy(rt);
                rt = null;
            }
        }

        // 들어올 때: 잠깐 달리다 → 걷기로 늦춤 → 멈춤 → 쉬기
        public void Enter()
        {
            going = false;
            RunThenRest(2100);
        }

        // 캐릭터를 누름: 쉬고 있으면 다시 달렸다 쉼(그동안은 말풍선만). 다시 움직이기 시작했으면 true
        public bool Tap()
        {
            if (going || Now != Pose.Idle) return false;
            RunThenRest(1400);
            return true;
        }

        // "달리기 시작": 달리기로 빨라진 뒤(0.7초) done. 3D가 없으면 바로
        public void Go(Action done)
        {
            if (going) return;
            going = true;
            if (animator == null || !world.activeSelf)
            {
                done();
                return;
            }
            Set(Pose.Run, GoKmh);
            After(700, done);
        }

        // 말풍선 ms 동안(새로 말하면 앞 것을 바꿈)
        public void Say(string text, long ms)
        {
            if (string.IsNullOrEmpty(text)) return;
            Bubble.text = text;
            Bubble.AddToClassList("hs-bubble--on");
            bubbleHide?.Pause();
            bubbleHide = Bubble.schedule.Execute(() => Bubble.RemoveFromClassList("hs-bubble--on"));
            bubbleHide.ExecuteLater(ms);
        }

        void RunThenRest(long runMs)
        {
            Set(Pose.Run, RunKmh);
            After(runMs, () =>
            {
                Set(Pose.Walk, WalkKmh);
                After(1400, () => Set(Pose.Idle, 0f));
            });
        }

        void After(long ms, Action then)
        {
            phase?.Pause();
            phase = Image.schedule.Execute(then);
            phase.ExecuteLater(ms);
        }

        void Set(Pose pose, float kmh)
        {
            Now = pose;
            if (animator == null) return;
            animator.SetFloat(SpeedParam, kmh);
            animator.CrossFadeInFixedTime(pose == Pose.Run ? RunState : pose == Pose.Walk ? WalkState : IdleState, 0.3f);
        }

        void SetOutfit(int level)
        {
            level = Mathf.Clamp(level, 1, 6);
            if (outfits == null || level == outfitLevel) return;
            outfitLevel = level;
            for (int i = 0; i < outfits.Length; i++)
                if (outfits[i] != null) outfits[i].enabled = i == level - 1;
        }

        void Build()
        {
            var prefab = Resources.Load<GameObject>(AvatarResource);
            if (prefab == null)
            {
                Debug.LogError("[HomeStage] 아바타 원본이 없음: Resources/" + AvatarResource + " (메뉴 Scrun → Build App Scene)");
                return;
            }
            int layer = LayerMask.NameToLayer("HomeStage");
            if (layer < 0) layer = FallbackLayer;

            world = new GameObject("HomeStage3D"); // Play를 끝내면 씬과 같이 지워짐(DontSave면 에디터에 남음)
            world.transform.position = new Vector3(0f, -1000f, 0f); // 다른 장면 카메라에서 먼 곳
            var avatar = UnityEngine.Object.Instantiate(prefab, world.transform);
            avatar.transform.localPosition = Vector3.zero;
            avatar.transform.localRotation = Quaternion.Euler(0f, L.AvatarYaw, 0f);
            animator = avatar.GetComponent<Animator>();
            outfits = OutfitParts.Find(avatar);
            if (L.BaseColor > 0f)
            {
                var block = new MaterialPropertyBlock();
                foreach (var r in avatar.GetComponentsInChildren<Renderer>(true))
                {
                    r.GetPropertyBlock(block);
                    block.SetColor("_BaseColor", new Color(L.BaseColor, L.BaseColor, L.BaseColor, 1f));
                    r.SetPropertyBlock(block);
                }
            }
            outfitLevel = 0;
            foreach (var t in avatar.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;

            var camGo = new GameObject("Camera") { layer = layer };
            camGo.transform.SetParent(world.transform, false);
            var aim = new Vector3(0f, L.AimHeight, 0f);
            var rot = Quaternion.Euler(L.Pitch, 0f, 0f);
            camGo.transform.localPosition = aim - rot * Vector3.forward * L.Distance;
            camGo.transform.localRotation = rot;
            cam = camGo.AddComponent<Camera>();
            cam.cullingMask = 1 << layer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.nearClipPlane = 1f;
            cam.farClipPlane = 60f;
            cam.depth = -10;
            var data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = false;
            data.antialiasing = AntialiasingMode.None;
            data.renderShadows = false;
            data.requiresColorOption = CameraOverrideOption.Off;
            data.requiresDepthOption = CameraOverrideOption.Off;

            int w = Mathf.RoundToInt(AvatarBox.width * L.PixelsPerUnit), h = Mathf.RoundToInt(AvatarBox.height * L.PixelsPerUnit);
            rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { name = "HomeStageRT", antiAliasing = 4 };
            rt.Create();
            cam.targetTexture = rt;
            cam.aspect = AvatarBox.width / AvatarBox.height;
            cam.projectionMatrix = SubFrustum(L, cam.nearClipPlane, cam.farClipPlane);
            avatarView.style.backgroundImage = Background.FromRenderTexture(rt);

            foreach (var l in L.Lights) AddLight(world.transform, layer, l.Euler, l.Color, l.Intensity);
        }

        // 무대 상자 높이가 세로 화각 FullFov이고 겨누는 점이 Anchor에 오는 카메라에서 AvatarBox만 잘라 그리는 절두체(렌즈 이동과 같음).
        // Anchor가 상자 가운데면 예전 식(-half + 2·half·u)과 같음
        internal static Matrix4x4 SubFrustum(StageLayout l, float near, float far)
        {
            float half = near * Mathf.Tan(l.FullFov * 0.5f * Mathf.Deg2Rad);
            float k = 2f * half / l.Box; // 상자 1칸 = 절두체 몇
            float x0 = (l.AvatarBox.xMin - l.Anchor.x) * k, x1 = (l.AvatarBox.xMax - l.Anchor.x) * k;
            float y0 = (l.Anchor.y - l.AvatarBox.yMax) * k, y1 = (l.Anchor.y - l.AvatarBox.yMin) * k; // 아래에서 위로
            return Matrix4x4.Frustum(x0, x1, y0, y1, near, far);
        }

        static void AddLight(Transform parent, int layer, Vector3 euler, Color color, float intensity)
        {
            var go = new GameObject("Light") { layer = layer };
            go.transform.SetParent(parent, false);
            go.transform.localRotation = Quaternion.Euler(euler);
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = color;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            l.cullingMask = 1 << layer;
        }
    }

    // 아바타 v10의 러닝복 메시 Outfit_L1–L6(계획 0067). 맵의 AvatarOutfit과 홈 무대가 같은 이름 규칙을 씀
    public static class OutfitParts
    {
        public const int Count = 6;

        public static Renderer[] Find(GameObject root)
        {
            var found = new Renderer[Count];
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var n = r.name;
                if (n.Length == 9 && n.StartsWith("Outfit_L", StringComparison.Ordinal) && n[8] >= '1' && n[8] <= '6')
                    found[n[8] - '1'] = r;
            }
            return found;
        }
    }
}
