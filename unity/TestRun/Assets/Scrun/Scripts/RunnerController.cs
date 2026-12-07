using UnityEngine;

namespace Scrun
{
    // 속도 소스에서 km/h를 받아 누적 거리만큼 트랙 위를 이동. 플레이어·봇·고스트가 같은 방식으로 달린다.
    public class RunnerController : MonoBehaviour, ISpeedSource
    {
        [Tooltip("ISpeedSource를 구현한 컴포넌트")]
        [SerializeField] MonoBehaviour speedSourceBehaviour;
        [SerializeField] Track track;
        [SerializeField] float lateralOffset;    // 도로 중앙에서 오른쪽(+) 거리(m) — 여러 명이 겹치지 않게
        [SerializeField] float startDistance;
        [SerializeField] float groundOffset = 0.02f;   // 노면 위로(도로 메쉬가 지면보다 2cm 위)
        // 12/08 달리기 v25(계획 0083 1-27, 상준 "맵을 빠르게 나아가는 느낌"): 켜면 맵 배율이 속도 따라 바뀐다((km/h, 배율) 점을 직선으로 이음).
        //   기본은 꺼짐 = 트랙 배율(Track.WorldScale) 그대로. AvatarGaitDriver가 v25 동작을 쓸 때 켠다(SmoothScale 곡선).
        //   배율이 바뀌어도 맵 위 자리가 튀지 않게, 트랙 배율보다 더 간 몫을 trackExtra로 누적한다. Distance(실제 거리)는 그대로.
        //   [팀 확인] 다른 러너(Driven)·고스트는 실제 거리 × 트랙 배율로 놓이므로, 켜면 같은 맵에서 서로 간격이 맞지 않는다 → 서버가 맵 위치도 주고받아야 함
        [SerializeField] bool scaleBySpeed;
        [SerializeField] Vector2[] scaleKnots;
        float trackExtra;

        ISpeedSource speedSource;

        public float SpeedKmh => speedSource?.SpeedKmh ?? 0f;
        public float Distance { get; private set; }  // 누적 거리(m) — 실제로 달린 거리(기록·인증·고스트·서버)
        public float BaseScale => track ? track.WorldScale : 1f;   // 트랙 배율(맵마다 고정)
        public float WorldScale => ScaleAt(SpeedKmh);                // 지금 속도의 배율(속도 배율이 꺼져 있으면 트랙 배율)
        public float TrackDistance => Distance * BaseScale + trackExtra;  // 맵 위 위치(m). 몸·카메라·구간·하늘은 이 값(계획 0083)
        public bool ScaleBySpeed { get => scaleBySpeed; set => scaleBySpeed = value; }
        public Vector2[] ScaleKnots { get => scaleKnots; set => scaleKnots = value; }
        public float ScaleAt(float kmh)
        {
            var k = scaleKnots;
            if (!scaleBySpeed || k == null || k.Length == 0) return BaseScale;
            if (kmh <= k[0].x) return k[0].y;
            for (int i = 1; i < k.Length; i++) if (kmh <= k[i].x) return Mathf.Lerp(k[i - 1].y, k[i].y, Mathf.InverseLerp(k[i - 1].x, k[i].x, kmh));
            return k[k.Length - 1].y;
        }
        public int Lap => track ? Mathf.FloorToInt(TrackDistance / track.LapLength) : 0;
        public Track Track => track;
        public float LateralOffset { get => lateralOffset; set => lateralOffset = value; }

        // 밖에서 매 프레임 Teleport로 자리를 정함(실시간 다른 러너). 속도는 애니메이션에만 씀
        public bool Driven { get; set; }

        public void Setup(MonoBehaviour speed, Track t, float lateral, float start)
        {
            speedSourceBehaviour = speed;
            track = t;
            lateralOffset = lateral;
            startDistance = start;
        }

        // 실행 중에 속도 소스 바꾸기(앱에서 들어오면 키보드 → 진짜 센서, 계획 0029)
        public void SetSpeedSource(ISpeedSource source)
        {
            speedSource = source;
            speedSourceBehaviour = source as MonoBehaviour;
        }

        void Awake()
        {
            speedSource = speedSourceBehaviour as ISpeedSource;
            if (speedSource == null)
                Debug.LogError("RunnerController: speedSourceBehaviour가 ISpeedSource가 아님", this);
            Distance = startDistance;
        }

        void Start() => Place();

        // 순간이동: 코스 위 거리로 바로 옮김(개발 도구, 고스트 재생). 실제 거리 기준
        public void Teleport(float distance)
        {
            Distance = Mathf.Max(0f, distance);
            Place();
        }

        // 맵 위 위치로 순간이동(구간 바로가기 등 맵에 박힌 자리). Distance는 (맵 위치 − 속도 배율로 더 간 몫) ÷ 트랙 배율
        public void TeleportTrack(float trackDistance)
        {
            if (trackDistance < trackExtra) trackExtra = 0f;   // 더 간 몫보다 앞쪽으로 가면 그 몫을 지움
            Teleport((trackDistance - trackExtra) / BaseScale);
        }

        void Update()
        {
            if (Driven) return;
            float dd = SpeedKmh / 3.6f * Time.deltaTime;
            Distance += dd;
            if (scaleBySpeed) trackExtra += dd * (ScaleAt(SpeedKmh) - BaseScale);
            Place();
        }

        void Place()
        {
            if (!track) return;
            float d = TrackDistance;
            var p = track.GetPoint(d);
            var fwd = track.GetForward(d);
            if (lateralOffset != 0f) p += track.GetRight(d) * lateralOffset;
            transform.SetPositionAndRotation(new Vector3(p.x, p.y + groundOffset, p.z), Quaternion.LookRotation(fwd));
        }
    }
}
