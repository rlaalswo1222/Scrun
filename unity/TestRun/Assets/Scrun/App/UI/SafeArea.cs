using UnityEngine;
using UnityEngine.UIElements;

namespace Scrun.App
{
    // 노치·다이내믹 아일랜드·홈 바에 글자와 버튼이 가리지 않게 Screen.safeArea만큼 안쪽 여백을 준다.
    // 배경은 화면 끝까지 칠하고(app-root), 내용(safe-area)만 안쪽으로 들인다.
    // 아래 탭이 보이면 아래 여백은 탭 바 안쪽에 준다: 탭 바 배경이 화면 끝까지 닿고 버튼만 홈 바 위에 놓인다
    // (safe-area에 주면 탭 바 밑에 배경색 띠가 따로 보임, 11/10 아이폰 확인)
    public static class SafeArea
    {
        // 적용했으면 true(패널이 아직 없으면 false → 다음 프레임에 다시)
        public static bool Apply(VisualElement target, VisualElement bottomBar = null)
        {
            if (target?.panel == null || Screen.width <= 0 || Screen.height <= 0) return false;
            var sa = Screen.safeArea;
            // 화면 좌표(픽셀, 아래가 0)를 패널 좌표(위가 0, 크기 맞춤 적용)로
            var topLeft = RuntimePanelUtils.ScreenToPanel(target.panel, new Vector2(sa.xMin, Screen.height - sa.yMax));
            var bottomRight = RuntimePanelUtils.ScreenToPanel(target.panel, new Vector2(sa.xMax, Screen.height - sa.yMin));
            var full = RuntimePanelUtils.ScreenToPanel(target.panel, new Vector2(Screen.width, Screen.height));

            target.style.paddingLeft = Mathf.Max(0, topLeft.x);
            target.style.paddingTop = Mathf.Max(0, topLeft.y);
            target.style.paddingRight = Mathf.Max(0, full.x - bottomRight.x);
            float bottom = Mathf.Max(0, full.y - bottomRight.y);
            bool barShown = bottomBar != null && BarShown(bottomBar);
            target.style.paddingBottom = barShown ? 0 : bottom;
            // 탭 바가 숨는 중(내려가며 흐려짐)에도 제 여백은 그대로 둔다: 0으로 바꾸면 화면 아래에 붙은 판이 홈 바만큼 덜컥 내려감
            bool barDisplayed = bottomBar != null && bottomBar.style.display.value != DisplayStyle.None;
            if (bottomBar != null) bottomBar.style.paddingBottom = barDisplayed ? bottom : 0;
            return true;
        }

        // 화면(safe-area 안) 속 덮개(어두운 판·흐린 하늘, position: absolute로 부모를 꽉 채움)를 화면 끝까지 늘린다:
        // safe-area 여백만큼 바깥으로. 안 하면 가로에서 노치 쪽·홈 바 쪽에 덮이지 않은 띠가 남음(12/03 I-01에서 찾음).
        // 덮개 안 글자·버튼은 덮개와 따로 두어 안전 영역 안에 남긴다(RunReady.uxml count-dim·fail-dim)
        public static void Bleed(VisualElement el)
        {
            if (el == null) return;
            el.RegisterCallback<AttachToPanelEvent>(_ => FitBleed(el));
            el.RegisterCallback<GeometryChangedEvent>(_ => FitBleed(el)); // 돌리면 여백이 바뀌어 부모 크기가 바뀜
            FitBleed(el);
        }

        static void FitBleed(VisualElement el)
        {
            var safeArea = el.parent;
            while (safeArea != null && !safeArea.ClassListContains("safe-area")) safeArea = safeArea.parent;
            if (safeArea == null) return; // 패널에 붙기 전·테스트
            var inset = safeArea.resolvedStyle;
            SetIfChanged(el, -inset.paddingLeft, -inset.paddingTop, -inset.paddingRight, -inset.paddingBottom);
        }

        // 맨 위 그림이 있는 스크롤 화면(코스 상세 C-02 등): 그림을 상태 표시줄·노치 밑까지 늘린다(계획 0097, QA 0096 #13).
        // 스크롤을 안전 영역 위 여백만큼 위로 올리고 같은 만큼 안쪽 여백을 줘서 글자·버튼 자리는 그대로, 그림(art, position: absolute)만
        // 그 여백 위로 올려 키운다. artHeight는 USS에 적은 그림 높이(안전 영역 안 기준)
        public static void BleedTop(ScrollView scroll, VisualElement art, float artHeight)
        {
            if (scroll == null || art == null) return;
            void Fit()
            {
                var safeArea = scroll.parent;
                while (safeArea != null && !safeArea.ClassListContains("safe-area")) safeArea = safeArea.parent;
                if (safeArea == null) return;
                float top = safeArea.resolvedStyle.paddingTop;
                if (scroll.style.marginTop.value.value == -top && art.style.height.value.value == artHeight + top) return;
                scroll.style.marginTop = -top;
                scroll.contentContainer.style.paddingTop = top;
                art.style.top = -top;
                art.style.height = artHeight + top;
            }
            scroll.RegisterCallback<AttachToPanelEvent>(_ => Fit());
            scroll.RegisterCallback<GeometryChangedEvent>(_ => Fit()); // 돌리면 위 여백이 바뀜
            Fit();
        }

        static void SetIfChanged(VisualElement el, float l, float t, float r, float b)
        {
            var style = el.style;
            // 같은 값이면 그대로(다시 넣으면 GeometryChanged가 또 와서 돌기만 함). 안 정한 값은 0으로 읽힘 = USS의 0
            if (style.left.value.value == l && style.top.value.value == t && style.right.value.value == r && style.bottom.value.value == b) return;
            style.left = l;
            style.top = t;
            style.right = r;
            style.bottom = b;
        }

        // 러닝 설정·센서 확인 단계 틀(RunSetup.uss .setup-step)은 안전 영역 안 5(아이폰 15에서 프로토 자리와 같음).
        // 안전 영역이 없거나 좁은 쪽(왼·오른쪽 여백이 16 − 5보다 작음)이 있으면 화면 끝에 붙지 않게 16(step-frame--edge)
        const float StepFrameMinEdge = 16f - 5f;

        public static void FitStepFrame(VisualElement layer)
        {
            if (layer?.panel == null) return;
            var r = layer.worldBound;
            float left = r.xMin, right = layer.panel.visualTree.worldBound.xMax - r.xMax;
            layer.EnableInClassList("step-frame--edge", Mathf.Min(left, right) < StepFrameMinEdge);
        }

        // Navigator가 탭 바를 style.display로 켜고 끈다(값이 없으면 보임)
        // 숨는 중(Navigator.TabBarLeaving, 아래로 내려가며 흐려짐)이면 이미 안 보이는 것으로 본다
        public static bool BarShown(VisualElement bar) =>
            bar.style.display.value != DisplayStyle.None && !bar.ClassListContains(Navigator.TabBarLeaving);
    }

    public static class AppOrientation
    {
        // 세로 고정 또는 가로(왼쪽·오른쪽 둘 다, 기기를 돌린 대로)
        public static void Apply(bool landscape)
        {
            if (landscape)
            {
                Screen.autorotateToPortrait = false;
                Screen.autorotateToPortraitUpsideDown = false;
                Screen.autorotateToLandscapeLeft = true;
                Screen.autorotateToLandscapeRight = true;
                Screen.orientation = ScreenOrientation.AutoRotation;
            }
            else
            {
                Screen.orientation = ScreenOrientation.Portrait;
            }
        }
    }
}
