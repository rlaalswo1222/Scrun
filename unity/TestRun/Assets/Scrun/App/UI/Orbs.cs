using UnityEngine;
using UnityEngine.UIElements;

namespace Scrun.App
{
    // 주간 목표 구슬 줄(프로토 12/03 ui.js orbs, ui.css .orbs): 한 번 달린 만큼 구슬 그림(OrbDone), 바로 다음 칸은 하늘색 점선 원,
    // 남은 칸은 옅은 점. 마이 "이번 주 목표" 타일(14)과 주간 목표 화면 이번 주 카드(30)가 같이 씀. 모양은 Space.uss .ui-orb*
    public static class Orbs
    {
        // row를 비우고 count칸을 채움. size는 칸 지름(USS에서 정한 값과 같게): 점선 길이를 칸 크기에 맞춤
        public static void Fill(VisualElement row, int count, int filled, float size)
        {
            row.Clear();
            for (int i = 0; i < count; i++) row.Add(Orb(i < filled, i == filled, size));
        }

        static VisualElement Orb(bool done, bool next, float size)
        {
            var orb = new VisualElement { pickingMode = PickingMode.Ignore };
            orb.AddToClassList("ui-orb");
            if (done)
            {
                orb.AddToClassList("ui-orb--done");
                var img = new VisualElement { pickingMode = PickingMode.Ignore };
                img.AddToClassList("ui-orb-img");
                orb.Add(img);
            }
            else if (next)
            {
                orb.AddToClassList("ui-orb--next");
                // 프로토 1.5px dashed --brand-accent(App.uss rgb(61,217,255), C# 그림이라 토큰을 못 읽음). 반지름은 칸 절반(DashedBox가 줄여 맞춤)
                orb.Add(new DashedBox
                {
                    Color = new Color32(61, 217, 255, 255),
                    Radius = size,
                    Dash = Mathf.Max(2.5f, size * 0.15f),
                    Gap = Mathf.Max(2f, size * 0.12f),
                });
            }
            else
            {
                var dot = new VisualElement { pickingMode = PickingMode.Ignore };
                dot.AddToClassList("ui-orb-dot");
                orb.Add(dot);
            }
            return orb;
        }
    }
}
