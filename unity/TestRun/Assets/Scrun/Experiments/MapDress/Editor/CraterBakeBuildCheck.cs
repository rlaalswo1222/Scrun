using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine.SceneManagement;

namespace Scrun.Experiments.EditorTools
{
    // 폰 빌드에 굽지 않은 달 크레이터가 들어가면 빌드를 멈춤(12/04, 계획 0095).
    //  달 땅 메쉬는 읽기 꺼짐이라 폰에서는 실행 중에 못 팜 → 굽지 않은 채 저장된 장면(미리보기 뒤 Ctrl+S, 크레이터만 다시 만든 배치 등)은
    //  폰에서 크레이터가 하나도 안 생김. 에디터 Play에서는 잘 보여서 눈으로는 못 잡으니 빌드에서 막음
    class CraterBakeBuildCheck : IProcessSceneWithReport
    {
        public int callbackOrder => 0;

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (report == null) return;   // Play 들어갈 때(빌드 아님)
            foreach (var root in scene.GetRootGameObjects())
                foreach (var c in root.GetComponentsInChildren<SpaceLoopCraters>(true))
                    if (!c.baked && c.craters.Count > 0)
                        throw new BuildFailedException("[크레이터] " + scene.path + "의 달 크레이터가 구워지지 않음 → 폰에서 안 파임. " +
                            "SpaceLoop 장면을 열고 메뉴 Scrun → Experiments → Map Dress → Bake Moon Craters And Save");
        }
    }
}
