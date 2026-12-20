using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Scrun.App
{
    // E-13 레벨업 연출(계획 0091 PR 4, 상준 프로토 12/03 verify.js levelUp·ui.css confetti).
    //  - Confetti: 색종이 22개가 위에서 떨어지며 돌다 사라짐(2.6초 반복, 조각마다 0–1.8초 늦게 시작). 글자·버튼을 막지 않음
    //  - OutfitChange: 옛 러닝복으로 잠깐 서 있다(0.8초) 웅크려 뛰어올라 한 바퀴 돌며 새 러닝복으로 착지(0.92초에 착지),
    //    착지에 맞춰 onLand(“LEVEL UP!”·세트 이름이 나옴), 그 뒤 둥실.
    //    프로토는 3D 렌더 스프라이트(웅크림·회전·V 환호)인데 앱엔 원본이 없어 전신 그림(SetLv1–6) 두 장을 바꿔 끼우고 크기·회전으로 흉내(상준 확인)
    public static class LevelUpFx
    {
        public const int ConfettiCount = 22;
        const float ConfettiSeconds = 2.6f;
        public const long HoldMs = 800;      // 옛 러닝복을 보여 주는 시간(프로토 LV_HOLD)
        public const float LandSeconds = 0.92f; // 뛰기 시작부터 착지까지(프로토 LV_LAND)

        // 프로토 색 순서: 분홍(--reward-confetti-pink), 시안(--brand-accent), 파랑(--reward-level-up), 주황(--status-warn-solid)
        static readonly Color[] Colors =
        {
            new Color32(255, 199, 214, 255), new Color32(61, 217, 255, 255), new Color32(60, 157, 255, 255), new Color32(255, 184, 77, 255),
        };

        public const float RefWidth = 393f; // 프로토 화면 너비. 가로 자리는 이 비율로(넓은 폰·아이패드에서 한쪽에 몰리지 않게)

        // 조각 i의 자리·크기·모양(프로토 식 그대로: 393 너비 화면 기준 px)
        public static (float x, float y, float w, float h, bool round, float delay, Color color) Piece(int i)
        {
            float s = 6 + (i % 4) * 3;
            return ((i * 53) % 353 + 20, (i * 97) % 600 + 60, s, i % 3 != 0 ? s : s * 1.8f, i % 2 == 1, (i % 7) * 0.3f, Colors[i % 4]);
        }

        // layer(화면을 덮는 빈 판)에 색종이를 뿌리고 움직임. layer가 패널에서 떨어지면 멈춤
        public static IVisualElementScheduledItem Confetti(VisualElement layer)
        {
            layer.Clear();
            layer.pickingMode = PickingMode.Ignore;
            var pieces = new List<(VisualElement el, float delay)>();
            for (int i = 0; i < ConfettiCount; i++)
            {
                var p = Piece(i);
                var el = new VisualElement { pickingMode = PickingMode.Ignore };
                el.AddToClassList("rr-confetti");
                el.style.left = Length.Percent(p.x / RefWidth * 100f);
                el.style.top = p.y;
                el.style.width = p.w;
                el.style.height = p.h;
                float r = p.round ? Mathf.Min(p.w, p.h) / 2f : 2f;
                el.style.borderTopLeftRadius = el.style.borderTopRightRadius = el.style.borderBottomLeftRadius = el.style.borderBottomRightRadius = r;
                el.style.backgroundColor = p.color;
                el.style.opacity = 0f;
                layer.Add(el);
                pieces.Add((el, p.delay));
            }
            float start = Time.realtimeSinceStartup;
            return layer.schedule.Execute(() =>
            {
                float now = Time.realtimeSinceStartup - start;
                foreach (var (el, delay) in pieces) Place(el, now - delay);
            }).Every(33).Until(() => layer.panel == null);
        }

        // 한 조각의 t초(0 아래면 아직): 0% 위 30·안 보임 → 15% 보임 → 100% 아래 80·220° 돌고 사라짐(ease-in)
        static void Place(VisualElement el, float t)
        {
            if (t < 0f)
            {
                el.style.opacity = 0f;
                return;
            }
            float k = t % ConfettiSeconds / ConfettiSeconds;
            float e = ScreenTransitions.CubicBezier(0.42f, 0f, 1f, 1f, k);
            el.style.opacity = k < 0.15f ? k / 0.15f : 1f - (k - 0.15f) / 0.85f;
            el.style.translate = new Translate(0f, Mathf.Lerp(-30f, 80f, e));
            el.style.rotate = new Rotate(new Angle(220f * e, AngleUnit.Degree));
        }

        // 옛 → 새 러닝복. art는 ui-outfit--N 그림 칸. 착지하면 onLand
        public static void OutfitChange(VisualElement art, int before, int after, Action onLand)
        {
            MyParts.SetOutfit(art, before);
            art.schedule.Execute(() =>
                art.experimental.animation.Start(0f, 1f, (int)(LandSeconds * 1000), (e, t) => Hop(e, t, before, after))
                    .Ease(UnityEngine.UIElements.Experimental.Easing.Linear)
                    .OnCompleted(() =>
                    {
                        MyParts.SetOutfit(art, after);
                        art.style.scale = StyleKeyword.Null;
                        art.style.translate = StyleKeyword.Null;
                        art.style.rotate = StyleKeyword.Null;
                        onLand?.Invoke();
                        Squash(art);
                    })).ExecuteLater(HoldMs);
        }

        // 0–.18 웅크림(세로 .9) → .18–.82 뛰어올라 한 바퀴(가로로 뒤집히며 돌기, 가운데에서 새 옷) → .82–1 내려옴
        static void Hop(VisualElement el, float t, int before, int after)
        {
            if (t < 0.18f)
            {
                float c = Mathf.Sin(t / 0.18f * Mathf.PI * 0.5f);
                el.style.scale = new Scale(new Vector3(1f + 0.06f * c, 1f - 0.1f * c, 1f));
                el.style.translate = new Translate(0f, 0f);
                return;
            }
            float k = Mathf.Clamp01((t - 0.18f) / 0.82f);
            float y = -56f * 4f * k * (1f - k);                 // 포물선, 가장 높이 56
            float turn = Mathf.Cos(k * Mathf.PI * 2f);          // 1 → −1 → 1: 한 바퀴(가로 크기로)
            MyParts.SetOutfit(el, k < 0.5f ? before : after);
            el.style.scale = new Scale(new Vector3(Mathf.Max(0.05f, Mathf.Abs(turn)) * Mathf.Sign(turn == 0f ? 1f : turn), 1f, 1f));
            el.style.translate = new Translate(0f, y);
            el.style.rotate = new Rotate(new Angle(Mathf.Sin(k * Mathf.PI) * 8f, AngleUnit.Degree));
        }

        // 착지 찌그러짐(세로 .92 → 1, 260ms) 뒤 둥실
        static void Squash(VisualElement el)
        {
            el.experimental.animation.Start(0f, 1f, 260, (e, t) =>
            {
                float s = Mathf.Sin(t * Mathf.PI) * 0.08f;
                e.style.scale = new Scale(new Vector3(1f + s * 0.6f, 1f - s, 1f));
            }).OnCompleted(() =>
            {
                el.style.scale = StyleKeyword.Null;
                UiMotion.Float(el);
            });
        }
    }
}
