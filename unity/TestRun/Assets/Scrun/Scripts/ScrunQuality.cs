using Scrun.App;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Scrun
{
    // 기기 성능에 맞춘 품질 단계(섬은 장면에 있음, 우주 루프는 SpaceLoopAppSetup이 불러올 때 붙임). 휴대폰은 러닝머신 거치대 위에서 오래 켜 두므로 발열·배터리를 우선한다.
    //  High(PC): 제한 없음, MSAA 4x, 그림자 해상도·단 수는 PC URP 에셋 그대로 / Medium(일반 폰): 30fps, 렌더 배율 1.0, 그림자 40m(해 그림자 2048·두 단·부드럽게), 식생 거리 55%, 풀 45%, MSAA 4x
    //  Low(저사양 폰): 30fps, 렌더 배율 0.7, 그림자 25m(해 그림자 1024·한 단·딱딱하게, 식생 그림자 없음), 식생 거리 42%, 풀 30%, 블룸 끔, MSAA 2x
    //  Medium 렌더 배율 0.85 → 1.0(11/30 계획 0088): 아이폰 15 실측(11/21, 0.85·30fps)이 60fps로 풀어도 15곳 모두 60fps라 화소 1.38배를 받을 여유가 있다고 봄(1.0은 아직 실측 전).
    //  달리는 중 느려지면 LowerOneStep으로 Low(0.7)
    // URP 에셋 값은 실행 중 바꾸면 에디터에선 에셋 파일이 바뀌므로, 에셋 변경은 실제 기기(플레이어)에서만 한다.
    // 바꾸는 값은 모두 앱 전체에 걸리므로(섬 씬은 앱 위에 겹쳐 열렸다 닫힘, 계획 0022) 처음 값을 기억했다가 섬 씬이 내려갈 때 되돌린다.
    [DefaultExecutionOrder(-100)]
    public class ScrunQuality : MonoBehaviour
    {
        public enum Tier { Auto, Low, Medium, High }

        [SerializeField] Tier force = Tier.Auto;   // 에디터에서 폰 설정을 흉내 낼 때
        [SerializeField] Volume postVolume;

        public static Tier Current { get; private set; } = Tier.High;
        static ScrunQuality active; // 지금 섬 씬의 것(달리는 중 품질 낮추기, 계획 0039 I-12)

        // 한 단계 낮춤(High → Medium → Low). 섬이 없거나 이미 Low면 false
        public static bool LowerOneStep()
        {
            if (active == null || Current == Tier.Low) return false;
            active.Apply(Current == Tier.High ? Tier.Medium : Tier.Low);
            return true;
        }

        // 섬 씬이 열리기 전 값(OnDestroy에서 되돌림)
        int prevSleepTimeout, prevFrameRate;
        float prevLodBias;
        bool urpSaved;
        float prevRenderScale, prevShadowDistance;
        int prevMsaa, prevShadowRes, prevCascades;
        Bloom changedBloom;
        Light changedSun; LightShadows prevSunShadows;   // Low에서 해 그림자를 딱딱하게(부드러운 그림자는 URP 에셋에서만 켜고 끌 수 있음)

        void Awake()
        {
            active = this;
            RunLink.LowerQuality = LowerOneStep;
            RunLink.CanLowerQuality = () => Current != Tier.Low;
            SaveGlobals();
            // 코드로 붙은 경우(우주 루프, 계획 0066)는 연결된 볼륨이 없음 → 같은 씬의 전역 볼륨(저사양 블룸 끄기용)
            if (postVolume == null)
                foreach (var v in FindObjectsByType<Volume>())
                    if (v.isGlobal && v.gameObject.scene == gameObject.scene) { postVolume = v; break; }
            var tier = force != Tier.Auto ? force : Detect();
            Apply(tier);
            Screen.sleepTimeout = SleepTimeout.NeverSleep;   // 달리는 동안 화면 꺼짐 방지
        }

        void OnDestroy()
        {
            if (active == this)
            {
                active = null;
                RunLink.LowerQuality = null;
                RunLink.CanLowerQuality = null;
            }
            RestoreGlobals();
        }

        void SaveGlobals()
        {
            prevSleepTimeout = Screen.sleepTimeout;
            prevFrameRate = Application.targetFrameRate;
            prevLodBias = QualitySettings.lodBias;
            if (!Application.isEditor && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                urpSaved = true;
                prevRenderScale = urp.renderScale;
                prevShadowDistance = urp.shadowDistance;
                prevMsaa = urp.msaaSampleCount;
                prevShadowRes = urp.mainLightShadowmapResolution;
                prevCascades = urp.shadowCascadeCount;
            }
        }

        // 맵을 나가면 화면이 다시 저절로 꺼지고(배터리), 앱 화면이 섬의 낮은 렌더 품질로 남지 않게
        void RestoreGlobals()
        {
            Screen.sleepTimeout = prevSleepTimeout;
            Application.targetFrameRate = prevFrameRate;
            QualitySettings.lodBias = prevLodBias;
            if (urpSaved && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                urp.renderScale = prevRenderScale;
                urp.shadowDistance = prevShadowDistance;
                urp.msaaSampleCount = prevMsaa;
                urp.mainLightShadowmapResolution = prevShadowRes;
                urp.shadowCascadeCount = prevCascades;
            }
            if (changedBloom != null) changedBloom.active = true; // 볼륨 프로필은 에셋이라 끈 채로 남지 않게
            if (changedSun != null) changedSun.shadows = prevSunShadows;
        }

        static Tier Detect()
        {
            if (!Application.isMobilePlatform) return Tier.High;
            bool weak = SystemInfo.systemMemorySize < 5000 || SystemInfo.processorCount < 6 || SystemInfo.graphicsMemorySize < 1500;
            return weak ? Tier.Low : Tier.Medium;
        }

        public void Apply(Tier tier)
        {
            Current = tier;
            float dist = 1f, grass = 1f, scale = 1f, shadow = 120f, lodBias = 1f;
            int fps = -1;
            switch (tier)
            {
                case Tier.Medium: dist = 0.55f; grass = 0.45f; scale = 1f; shadow = 40f; lodBias = 0.7f; fps = 30; break;
                case Tier.Low: dist = 0.42f; grass = 0.3f; scale = 0.7f; shadow = 25f; lodBias = 0.5f; fps = 30; break;
            }
            InstancedScatter.GlobalDistanceScale = dist;
            SkinnedLod.DistanceScale = tier == Tier.Low ? 0.5f : tier == Tier.Medium ? 0.7f : 1f;
            InstancedScatter.GrassDensity = grass;
            InstancedScatter.ShadowsEnabled = tier != Tier.Low;
            QualitySettings.lodBias = lodBias;
            Application.targetFrameRate = fps;

            var cam = Camera.main;
            if (cam)
            {
                var data = cam.GetUniversalAdditionalCameraData();
                // 계단 줄이기는 MSAA(풀잎·잎 카드가 움직일 때 지글거리지 않음, 타일 GPU 폰에선 값쌈). 후처리 AA는 끔
                data.antialiasing = AntialiasingMode.None;
                cam.allowMSAA = true;
                cam.farClipPlane = tier == Tier.Low ? 9000f : 12000f;   // 먼 산 섬(6~8km)은 삼각형이 적어 저사양도 그림
            }

            // 저사양: 페이스 봇 3명만·무리 없음 / 일반 폰: 무리 6명 / PC: 전부
            int bots = 0, crowd = 0;
            int crowdMax = tier == Tier.Low ? 0 : tier == Tier.Medium ? 6 : 99;
            // 앱으로 달리는 중엔 섬 봇·무리를 AppRunBridge가 숨겨 둠(봇은 서버 방, 계획 0040). 여기서 다시 켜면
            // 폰마다 따로 도는 봇이 되살아남(달리는 중 품질 낮추기 0039 I-12). 그때 서버 봇 수는 AppRunBridge가 단계에 맞춤
            foreach (var t in FindObjectsByType<RunnerTag>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
            {
                if (t.kind != RunnerTag.Kind.Bot || AppRunBridge.HidesIslandRunners) continue;
                if (t.crowd) t.gameObject.SetActive(crowd++ < crowdMax);
                else t.gameObject.SetActive(tier != Tier.Low || bots++ < 3);
            }

            // 해 그림자: Low는 딱딱하게(장면의 해는 부드럽게로 되어 있음), 다른 단계는 장면 값 그대로.
            // 맵 씬은 앱 위에 겹쳐 열리므로 RenderSettings.sun이 다른 씬 것일 수 있어 같은 씬의 그림자 있는 방향광만 봄
            var sun = RenderSettings.sun != null && RenderSettings.sun.gameObject.scene == gameObject.scene ? RenderSettings.sun : null;
            if (sun == null)
                foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (l.type == LightType.Directional && l.shadows != LightShadows.None && l.gameObject.scene == gameObject.scene) { sun = l; break; }
            if (tier == Tier.Low && sun != null && sun.shadows == LightShadows.Soft)
            {
                if (changedSun == null) { changedSun = sun; prevSunShadows = sun.shadows; }
                sun.shadows = LightShadows.Hard;
            }
            else if (tier != Tier.Low && changedSun != null) { changedSun.shadows = prevSunShadows; changedSun = null; }

            if (Application.isEditor) return;
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                urp.renderScale = scale;
                urp.shadowDistance = shadow;
                urp.msaaSampleCount = tier == Tier.Low ? 2 : 4;
                if (tier != Tier.High)   // 리뷰(#168): PC는 PC URP 에셋(4단) 그대로. 폰 단계만 정함
                {
                    urp.mainLightShadowmapResolution = tier == Tier.Low ? 1024 : 2048;   // 길·난간 그림자 가장자리 계단(1024 한 단일 때)
                    urp.shadowCascadeCount = tier == Tier.Low ? 1 : 2;
                }
            }
            if (tier == Tier.Low && postVolume && postVolume.profile.TryGet<Bloom>(out var bloom) && bloom.active)
            {
                bloom.active = false;
                changedBloom = bloom;
            }
        }
    }
}
