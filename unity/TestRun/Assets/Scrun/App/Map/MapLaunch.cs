using System;
using System.Threading.Tasks;
using UnityEngine;

namespace Scrun.App
{
    // 앱(맵 화면) → 맵 씬 이음매(계획 0022). 앱 코드 묶음은 맵 스크립트(Assets/Scrun/Scripts, 기본 덩어리)를 부를 수 없으므로
    // 앱이 여기에 "어느 코스, 몇 m 지점"을 남기고, 맵 씬이 불릴 때 맵 쪽 MapLaunchApplier가 읽어 적용한다.
    // 맵 씬을 혼자 Play하면 남긴 것이 없으므로 씬의 기본 자리 그대로.
    // 맵은 우주 루프 하나(12/04 민재 결정, ADR-0013·계획 0097). 옛 섬 맵(Island01)은 빌드에서 빠졌고 앱이 열지 않는다
    public static class MapLaunch
    {
        public const string SpaceLoopScene = "SpaceLoop";             // 우주 루프(ADR-0013, 계획 0063·0066)
        public const string SpaceLoopCourseId = "crs_space_loop";

        // 코스 → 맵 씬. 앱이 모르는 코스(서버에 새 코스가 생겼는데 앱이 옛 버전)면 null → 맵 화면이 "업데이트" 안내
        public static string SceneOf(string courseId) =>
            courseId == SpaceLoopCourseId ? SpaceLoopScene : null;

        public static bool HasMap(string courseId) => SceneOf(courseId) != null;

        // 앱이 겹쳐 여는 맵 씬인지
        public static bool IsMapScene(string sceneName) => sceneName == SpaceLoopScene;

        public sealed class Request
        {
            public string CourseId { get; }
            public string SceneName { get; }      // 이 코스를 그리는 맵 씬
            public float EntryPositionM { get; }  // 코스 시작점부터 m

            public Request(string courseId, float entryPositionM)
            {
                CourseId = courseId;
                SceneName = SceneOf(courseId) ??
                            throw new ArgumentException($"앱에 맵이 없는 코스: '{courseId}'", nameof(courseId));
                EntryPositionM = Math.Max(0f, entryPositionM);
            }
        }

        static Request pending;
        static TaskCompletionSource<bool> applied;

        // 이 프로젝트는 Play 때 도메인 리로드를 꺼 둠 → 지난 Play에 남긴 것이 맵 씬 단독 Play에 적용되지 않게
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay()
        {
            pending = null;
            applied = null;
        }

        // 맵 화면이 씬을 부르기 직전에 남긴다
        public static void Store(MapEntry entry)
        {
            if (entry == null) throw new ArgumentNullException(nameof(entry));
            pending = new Request(entry.CourseId, entry.EntryPositionM);
            applied = new TaskCompletionSource<bool>();
        }

        // 맵 씬이 입장 위치를 다 적용했을 때(실패해서 기본 코스로 둔 때도) 끝난다. 맵 화면은 이걸 기다린 뒤 흐린 배경을 찍는다
        public static Task Applied => applied?.Task ?? Task.CompletedTask;

        // 맵 쪽 MapLaunchApplier가 적용을 끝내고 부른다
        public static void MarkApplied() => applied?.TrySetResult(true);

        // 맵 씬이 한 번 가져간다(두 번 적용되지 않게). 남긴 것이 없으면 null
        public static Request Take()
        {
            var r = pending;
            pending = null;
            return r;
        }

        public static bool HasPending => pending != null;

        // 남긴 요청이 이 씬 것인지(다른 씬이 가져가지 않게)
        public static bool IsPendingFor(string sceneName) => pending != null && pending.SceneName == sceneName;

        // 씬을 못 불렀거나 화면을 떠날 때
        public static void Clear()
        {
            pending = null;
            applied?.TrySetResult(false); // 기다리던 쪽이 멈춰 있지 않게
        }
    }
}
