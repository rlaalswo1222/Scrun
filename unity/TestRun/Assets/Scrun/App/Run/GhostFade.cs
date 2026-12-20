using System;

namespace Scrun.App
{
    // 고스트가 카메라 가까이에서 사라지기(12/02 상준 고스트 모양 G, docs/unity/ghost_look_1202.md).
    // 몸 셰이더 Scrun/GhostGlass의 NearKeep과 같은 식: 1 = 다 보임, 0 = 사라짐. start(5 m)부터 옅어져 end(3 m)에서 없어짐.
    // 값은 몸 재질(RunnerGhost.mat의 _NearStart·_NearEnd·_NearFade)에서 읽어 발자국·이름표도 몸과 같이 사라지게 한다(GhostLook·AppRunBridge)
    public static class GhostFade
    {
        // 몸은 깊이 패스가 이 값 아래에서 잘려 반쯤 사라짐 → 몸 가운데가 여기 아래면 이름표도 숨김
        public const float LabelMinKeep = 0.5f;

        // 셰이더 기본값(재질을 읽기 전에 씀)
        public const float DefaultStartM = 5f, DefaultEndM = 3f;

        public static float Keep(float distanceM, float startM, float endM, float amount = 1f)
        {
            float span = startM - endM;
            float t = span > 1e-4f ? Math.Clamp((distanceM - endM) / span, 0f, 1f) : (distanceM >= startM ? 1f : 0f);
            float s = t * t * (3f - 2f * t);
            return 1f - Math.Clamp(amount, 0f, 1f) * (1f - s);
        }
    }
}
