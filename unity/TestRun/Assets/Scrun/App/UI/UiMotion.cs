using System;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.UIElements.Experimental;

namespace Scrun.App
{
    // 화면 안 작은 움직임(계획 0068, 상준 미리보기 ui.css·fx.css의 keyframes를 코드로). USS transition으로 못 하는 것만:
    //  - Pop: 탭 아이콘이 고를 때 통 튐(.7 → 1.16 → 1, 400ms 스프링, fx.css tbPop)
    //  - StatusIn: 큰 상태 그림이 들어올 때 튀고(.6 → 1, 520ms), 경고·오류면 한 번 흔들리고, 그 뒤 4px 둥실(ui.css st3d)
    //  - Rise: 아래 12에서 올라오며 나타남(500ms, 늦게 시작, ui.css rise)
    //  - CountUp: 숫자가 0에서 올라감(1초)
    //  - Wiggle: 지금 탭을 다시 누르면 아이콘이 흔들림(400ms, fx.css tbWig), ScrollToTop: 목록 맨 위로(250ms)
    //  - Ping: 친구 탭 LIVE 배지 둘레가 퍼지며 사라짐(1.8초마다, fx.css tbPing)
    // 모두 그 요소가 패널에서 떨어지면 멈춘다(화면이 없어지면 따라 없어짐)
    public static class UiMotion
    {
        // cubic-bezier(.34, 1.36, .64, 1): 살짝 넘쳤다 돌아오는 스프링(토큰 ease/spring)
        static float Spring(float t) => ScreenTransitions.CubicBezier(0.34f, 1.36f, 0.64f, 1f, t);
        static float EaseOut(float t) => ScreenTransitions.EaseOut(t);

        public static void Pop(VisualElement el)
        {
            if (el == null) return;
            el.experimental.animation.Start(0f, 1f, 400, (e, t) =>
            {
                // 0 → .55: .7 → 1.16, .55 → 1: 1.16 → 1
                float s = t < 0.55f ? Mathf.Lerp(0.7f, 1.16f, Spring(t / 0.55f)) : Mathf.Lerp(1.16f, 1f, Spring((t - 0.55f) / 0.45f));
                e.style.scale = new Scale(new Vector3(s, s, 1f));
            }).Ease(Easing.Linear).OnCompleted(() => el.style.scale = StyleKeyword.Null);
        }

        public static void StatusIn(VisualElement el, bool shake)
        {
            if (el == null) return;
            el.style.opacity = 0f;
            el.experimental.animation.Start(0f, 1f, 520, (e, t) =>
            {
                float s = Mathf.LerpUnclamped(0.6f, 1f, Spring(t));
                e.style.scale = new Scale(new Vector3(s, s, 1f));
                e.style.opacity = Mathf.Clamp01(t * 2f);
            }).Ease(Easing.Linear).OnCompleted(() =>
            {
                el.style.scale = StyleKeyword.Null;
                el.style.opacity = StyleKeyword.Null;
                if (shake) Shake(el, () => Float(el));
                else Float(el);
            });
        }

        // 한 번 흔들림(480ms: 0 → −7° → 5° → −2° → 0)
        static void Shake(VisualElement el, Action then)
        {
            el.experimental.animation.Start(0f, 1f, 480, (e, t) =>
            {
                float a = t < 0.25f ? Mathf.Lerp(0f, -7f, t / 0.25f)
                        : t < 0.55f ? Mathf.Lerp(-7f, 5f, (t - 0.25f) / 0.3f)
                        : t < 0.8f ? Mathf.Lerp(5f, -2f, (t - 0.55f) / 0.25f)
                        : Mathf.Lerp(-2f, 0f, (t - 0.8f) / 0.2f);
                e.style.rotate = new Rotate(new Angle(a, AngleUnit.Degree));
            }).Ease(Easing.InOutSine).OnCompleted(() =>
            {
                el.style.rotate = StyleKeyword.Null;
                then?.Invoke();
            });
        }

        // 위아래 4px, 4.5초 주기로 계속(요소가 패널에서 떨어지면 멈춤)
        public static void Float(VisualElement el, float amplitude = 4f, float period = 4.5f)
        {
            if (el == null) return;
            float start = Time.realtimeSinceStartup;
            el.schedule.Execute(() =>
            {
                float p = (Time.realtimeSinceStartup - start) / period;
                float y = -amplitude * 0.5f * (1f - Mathf.Cos(p * Mathf.PI * 2f));
                el.style.translate = new Translate(0, y);
            }).Every(33).Until(() => el.panel == null);
        }

        // 아래 12에서 올라오며 나타남. delayMs 뒤 시작
        public static void Rise(VisualElement el, long delayMs = 300)
        {
            if (el == null) return;
            el.style.opacity = 0f;
            el.style.translate = new Translate(0, 12);
            el.schedule.Execute(() =>
                el.experimental.animation.Start(0f, 1f, 500, (e, t) =>
                {
                    e.style.opacity = t;
                    e.style.translate = new Translate(0, Mathf.Lerp(12f, 0f, t));
                }).Ease(EaseOut).OnCompleted(() =>
                {
                    el.style.opacity = StyleKeyword.Null;
                    el.style.translate = StyleKeyword.Null;
                })).ExecuteLater(delayMs);
        }

        // 0 → −12° → 9° → −5° → 0, 400ms(fx.css tbWig). CSS처럼 ease-out은 키프레임 구간마다 건다.
        // 연타하면 앞 움직임을 멈추고 처음부터(돌려준 것을 다음 호출에 넘김)
        public static ValueAnimation<float> Wiggle(VisualElement el, ValueAnimation<float> previous = null)
        {
            previous?.Stop();
            if (el == null) return null;
            return el.experimental.animation.Start(0f, 1f, 400, (e, t) =>
            {
                float a = t < 0.25f ? Mathf.Lerp(0f, -12f, EaseOut(t / 0.25f))
                        : t < 0.5f ? Mathf.Lerp(-12f, 9f, EaseOut((t - 0.25f) / 0.25f))
                        : t < 0.75f ? Mathf.Lerp(9f, -5f, EaseOut((t - 0.5f) / 0.25f))
                        : Mathf.Lerp(-5f, 0f, EaseOut((t - 0.75f) / 0.25f));
                e.style.rotate = new Rotate(new Angle(a, AngleUnit.Degree));
            }).Ease(Easing.Linear).OnCompleted(() => el.style.rotate = StyleKeyword.Null);
        }

        // 스크롤을 맨 위로 부드럽게(250ms ease-out). 이미 맨 위면 그대로. 연타하면 앞 움직임을 멈추고 지금 자리에서 다시
        public static ValueAnimation<float> ScrollToTop(ScrollView scroll, ValueAnimation<float> previous = null)
        {
            previous?.Stop();
            if (scroll == null) return null;
            var from = scroll.scrollOffset;
            if (from.y <= 0.5f) return null;
            return scroll.experimental.animation.Start(0f, 1f, 250, (e, t) =>
                scroll.scrollOffset = new Vector2(from.x, Mathf.Lerp(from.y, 0f, t))).Ease(EaseOut);
        }

        // 1.8초마다 둘레가 1 → 1.7배로 퍼지며 .7 → 0(fx.css tbPing). 돌려준 것을 Pause·Resume으로 멈추고 다시 켬
        // (배지가 숨으면 멈춤), 요소가 패널에서 떨어지면 저절로 끝남
        public static IVisualElementScheduledItem Ping(VisualElement el)
        {
            if (el == null) return null;
            float start = Time.realtimeSinceStartup;
            return el.schedule.Execute(() =>
            {
                float p = ((Time.realtimeSinceStartup - start) / 1.8f) % 1f;
                float k = EaseOut(p);
                float s = Mathf.Lerp(1f, 1.7f, k);
                el.style.scale = new Scale(new Vector3(s, s, 1f));
                el.style.opacity = Mathf.Lerp(0.7f, 0f, k);
            }).Every(33).Until(() => el.panel == null);
        }

        // 숫자가 from에서 to로 올라감(format이 글자로). 1초, ease-out
        public static void CountUp(Label label, float from, float to, Func<float, string> format, int ms = 1000)
        {
            if (label == null || format == null) return;
            label.text = format(from);
            label.experimental.animation.Start(0f, 1f, ms, (e, t) => label.text = format(Mathf.Lerp(from, to, t)))
                .Ease(EaseOut).OnCompleted(() => label.text = format(to));
        }
    }
}
