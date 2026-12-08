using Scrun.App;
using UnityEngine;

namespace Scrun
{
    // 뒤쪽 약간 위에서 따라가는 3인칭 카메라(Zwift식 구도: 낮고 가깝게, 지평선이 화면 위쪽 40% 근처).
    // 러너가 있으면 코스 위 "뒤쪽 지점"에 서서 "앞쪽 도로"를 본다 → 커브에서 카메라가 길 밖으로 밀려나지 않고
    // 길이 휘는 쪽으로 미리 고개를 돌린다. 오르막·내리막에서는 앞길 높이를 따라 고개를 들고 숙인다.
    // 빨라지면 시야각을 넓히고 그만큼 카메라를 당겨 아바타 크기는 그대로, 배경만 빨리 스쳐 가게(계획 0107)
    public class FollowCamera : MonoBehaviour
    {
        [SerializeField] Transform target;
        [SerializeField] RunnerController runner;   // 없으면 target 뒤쪽 고정 거리
        [SerializeField] float distance = 4.6f;
        [SerializeField] float height = 2.2f;
        [SerializeField] float lookAhead = 10f;
        [SerializeField] float lookHeight = 1.2f;
        [SerializeField] float smooth = 5f;
        [SerializeField] float lookSmooth = 4f;
        [Tooltip("빨라지면 시야각 넓히기(계획 0107, 숫자는 가설 → 앱 안 비교 실험으로 정함)")]
        [SerializeField] bool speedFov = true;

        Vector3 look;
        Camera cam;
        float baseFov;      // 장면에 정한 시야각(속도 연출 없을 때)
        float heldKmh;      // 시야각이 따라가는 속도(작은 흔들림은 무시)
        float fov, fovVel;

        public void SetTarget(Transform t, RunnerController r) { target = t; runner = r; }

        float Kmh => runner ? runner.SpeedKmh : 0f;

        // 카메라를 찾고 장면 시야각을 기억. Start 전에 Snap이 불려도 되게 처음 쓸 때 함
        bool TryInitCamera()
        {
            if (cam) return true;
            cam = GetComponent<Camera>();
            if (!cam) return false;
            baseFov = fov = cam.fieldOfView;
            return true;
        }

        float WantFov => speedFov ? SpeedFov.TargetFov(baseFov, heldKmh) : baseFov;

        void SnapFov()
        {
            if (!TryInitCamera()) return;
            heldKmh = Kmh;
            fov = WantFov;
            fovVel = 0f;
            cam.fieldOfView = fov;
        }

        void UpdateFov(float dt)
        {
            if (!TryInitCamera()) return;
            heldKmh = SpeedFov.Hold(heldKmh, Kmh);
            fov = Mathf.SmoothDamp(fov, WantFov, ref fovVel, SpeedFov.SmoothSec, Mathf.Infinity, dt);
            cam.fieldOfView = fov;
        }

        void Want(out Vector3 pos, out Vector3 at)
        {
            // 시야각이 넓어진 만큼 가까이: 아바타 크기·자리와 지평선 높이는 그대로, 배경만 넓게
            var seen = new SpeedFov.Rig { Distance = distance, Height = height, LookHeight = lookHeight };
            var rig = cam ? SpeedFov.Frame(baseFov, fov, seen, lookAhead) : seen;
            float dist = rig.Distance, h = rig.Height, lookH = rig.LookHeight;
            var track = runner ? runner.Track : null;
            if (track)
            {
                float d = runner.TrackDistance; // 맵 위 위치(세계 속도 배율, 계획 0083)
                float lateral = runner.LateralOffset;
                pos = track.GetPoint(d - dist) + track.GetRight(d - dist) * lateral + Vector3.up * h;
                at = track.GetPoint(d + lookAhead) + track.GetRight(d + lookAhead) * lateral * 0.5f + Vector3.up * lookH;
                // 러너 몸 높이(경사에서 루트가 길 위에 있음)
                pos.y = Mathf.Max(pos.y, target.position.y + h * 0.8f);
                return;
            }
            pos = target.position - target.forward * dist + Vector3.up * h;
            at = target.position + target.forward * lookAhead + Vector3.up * lookH;
        }

        // 순간이동 직후 따라가는 지연 없이 바로 뒤에 붙음
        public void Snap()
        {
            if (!target) return;
            SnapFov();
            Want(out var pos, out look);
            transform.position = pos;
            transform.LookAt(look);
        }

        void Start() => Snap();

        // 꺼지면(개발 도구 자유 비행·섬 전체 보기) 장면 시야각으로 돌려놓음. 다시 켜지면 Snap이 지금 속도에 맞춤
        void OnDisable()
        {
            if (cam) cam.fieldOfView = baseFov;
        }

        void LateUpdate()
        {
            if (!target) return;
            float dt = Time.deltaTime;
            UpdateFov(dt);
            Want(out var pos, out var at);
            transform.position = Vector3.Lerp(transform.position, pos, 1f - Mathf.Exp(-smooth * dt));
            look = Vector3.Lerp(look, at, 1f - Mathf.Exp(-lookSmooth * dt));
            transform.LookAt(look);
        }
    }
}
