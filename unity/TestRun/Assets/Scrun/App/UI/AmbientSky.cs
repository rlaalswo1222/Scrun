using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Scrun.App
{
    // 반짝이는 별·별똥별 층(상준 프로토 js/ambient.js + css/fx.css .amb, 홈 v2 시험 계획 0092).
    // 프로토 규칙 그대로: 별은 앞 몇 개가 큰 별(십자 빛줄기), 다섯에 하나는 푸른 별, 투명도 o .45–.95, 주기 d 2.2–5.5초 동안
    // (o×.2, 크기 .6) ↔ (o, 1)을 ease-in-out으로 오감(시작 위치는 0–5초 앞당김). 별똥별은 130×2 줄기를 −24° 눕혀 오른쪽 밖(−40)에서
    // 주기의 8% 동안 (−560, +250)으로 날며 사라지고 나머지는 쉼(첫째 9초·둘째 14초, 처음엔 1.2–3초·5–9초 뒤에).
    // 자리는 시드로 정해져 같은 화면은 늘 같은 하늘. 그림(AmbStar·AmbStarBig·AmbShoot)은 home_stage_v2_assets.py가 만든 흰 번짐이고 색은 틴트.
    // 33ms마다 투명도·크기·이동만 바꿈(배치는 안 바뀜). 화면이 숨으면 Pause, 다시 보이면 Resume, 패널에서 떨어지면 저절로 끝
    public sealed class AmbientSky : VisualElement
    {
        static readonly Color White = new Color32(244, 246, 251, 255);  // --text-primary
        static readonly Color Blue = new Color32(156, 200, 253, 255);   // --brand-primary-highlight

        readonly Star[] stars;
        readonly Shoot[] shoots;
        float start = -1f;
        IVisualElementScheduledItem tick;

        struct Star { public VisualElement El; public float O, D, Delay; }
        struct Shoot { public VisualElement El; public float D, Delay; }

        // stars 개수 중 앞 bigStars개가 큰 별, shooting 0–2개
        public AmbientSky(int seed, int starCount, int bigStars, int shooting)
        {
            AddToClassList("amb");
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = 0; style.top = 0; style.right = 0; style.bottom = 0;
            style.overflow = Overflow.Hidden;

            var r = new System.Random(seed);
            float F(float a, float b) => a + (b - a) * (float)r.NextDouble();

            stars = new Star[starCount];
            for (int i = 0; i < starCount; i++)
            {
                bool big = i < bigStars;
                float s = big ? F(2.2f, 3f) : F(1f, 2.2f);
                float cell = s * (big ? 7f : 5f); // 그림 칸: 점 지름 s의 5배(번짐 3s), 큰 별은 빛줄기 7s
                var el = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
                el.AddToClassList(big ? "amb-star-big" : "amb-star");
                el.style.position = Position.Absolute;
                el.style.left = Length.Percent(F(2f, 98f));
                el.style.top = Length.Percent(F(1f, 99f));
                el.style.width = cell;
                el.style.height = cell;
                el.style.marginLeft = -cell / 2f;
                el.style.marginTop = -cell / 2f;
                el.style.unityBackgroundImageTintColor = i % 5 == 1 ? Blue : White;
                Add(el);
                stars[i] = new Star { El = el, O = F(0.45f, 0.95f), D = F(2.2f, 5.5f), Delay = F(0f, 5f) };
            }

            shoots = new Shoot[Mathf.Clamp(shooting, 0, 2)];
            for (int i = 0; i < shoots.Length; i++)
            {
                var el = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
                el.AddToClassList("amb-shoot");
                el.style.position = Position.Absolute;
                el.style.right = -40f;
                el.style.top = Length.Percent(i == 0 ? F(3f, 16f) : F(18f, 34f));
                el.style.width = 130f;
                el.style.height = 2f;
                el.style.transformOrigin = new TransformOrigin(Length.Percent(0f), Length.Percent(50f));
                el.style.rotate = new Rotate(new Angle(-24f, AngleUnit.Degree));
                el.style.opacity = 0f;
                el.style.unityBackgroundImageTintColor = White;
                Add(el);
                shoots[i] = i == 0 ? new Shoot { El = el, D = 9f, Delay = F(1.2f, 3f) } : new Shoot { El = el, D = 14f, Delay = F(5f, 9f) };
            }
            Apply(0f);
        }

        // 화면이 보일 때(처음이면 시작). 동작 줄이기면 별은 제자리 밝기, 별똥별은 없음(프로토 prefers-reduced-motion)
        public void Play(bool reduceMotion = false)
        {
            if (reduceMotion)
            {
                tick?.Pause();
                Still();
                return;
            }
            if (tick != null) { tick.Resume(); return; }
            start = Time.realtimeSinceStartup;
            tick = schedule.Execute(() => Apply(Time.realtimeSinceStartup - start)).Every(33).Until(() => panel == null);
        }

        public void Pause() => tick?.Pause();

        void Still()
        {
            foreach (var s in stars)
            {
                s.El.style.opacity = s.O;
                s.El.style.scale = StyleKeyword.Null;
            }
            foreach (var s in shoots) s.El.style.opacity = 0f;
        }

        // ease-in-out(CSS cubic-bezier(.42,0,.58,1)과 거의 같은 smoothstep)
        static float InOut(float x) => x * x * (3f - 2f * x);

        internal static float TwinkleLevel(float t, float d, float delay)
        {
            float u = ((t + delay) / d) % 2f; // alternate: 0→1 가고 1→2 돌아옴
            return InOut(u < 1f ? u : 2f - u);
        }

        // 별똥별 한 주기의 진행 p(0–1) → (이동 비율, 투명도): 0–1%에 나타나 8%까지 (−560,250)으로 날며 사라짐, 나머지는 안 보임
        internal static Vector2 ShootAt(float p)
        {
            if (p >= 0.08f) return new Vector2(1f, 0f);
            float move = p / 0.08f;
            float a = p < 0.01f ? p / 0.01f : 1f - (p - 0.01f) / 0.07f;
            return new Vector2(move, a);
        }

        void Apply(float t)
        {
            foreach (var s in stars)
            {
                float k = TwinkleLevel(t, s.D, s.Delay);
                s.El.style.opacity = Mathf.Lerp(s.O * 0.2f, s.O, k);
                float sc = Mathf.Lerp(0.6f, 1f, k);
                s.El.style.scale = new Scale(new Vector3(sc, sc, 1f));
            }
            foreach (var s in shoots)
            {
                if (t < s.Delay) { s.El.style.opacity = 0f; continue; }
                var m = ShootAt(((t - s.Delay) / s.D) % 1f);
                s.El.style.opacity = m.y;
                s.El.style.translate = new Translate(-560f * m.x, 250f * m.x);
            }
        }
    }
}
