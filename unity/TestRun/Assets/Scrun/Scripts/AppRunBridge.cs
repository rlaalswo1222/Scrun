using System.Collections.Generic;
using Scrun.App;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Scrun
{
    // 앱 맵 화면에서 들어온 섬 씬의 달리기 부분(계획 0029). MapLaunchApplier가 앱에서 불릴 때만 붙인다.
    //  1. 내 아바타 속도: 키보드(FakeSpeedSource) → 진짜 센서(NativeSpeedSource, 에디터는 가짜 센서). 달리기 전(RunLink.Moving 꺼짐)엔 0
    //  2. 섬의 가짜 봇·무리·시험용 고스트는 끈다: 폰마다 따로 돌아 기기마다 위치가 다름(BL-23 ③). 페이스 봇은 서버가 정하는 것으로 S4 이후
    //  3. 같은 맵의 다른 사람(RunLink.Together)을 봇 몸을 복제해 그린다. 자리는 RemoteRunner가 내다본 위치
    //  4. 매 프레임 내 거리·속도를 RunLink에 적는다(HUD·실시간 방이 읽음)
    // LateUpdate(이름표 화면 위치)가 카메라(FollowCamera.LateUpdate)가 움직인 뒤에 돌게(같은 프레임 위치로)
    [DefaultExecutionOrder(1000)]
    public sealed class AppRunBridge : MonoBehaviour
    {
        static readonly Color[] Shirts =
        {
            new Color(0.20f, 0.55f, 0.90f), new Color(0.30f, 0.75f, 0.35f), new Color(0.92f, 0.26f, 0.22f),
            new Color(0.55f, 0.35f, 0.85f), new Color(0.95f, 0.85f, 0.25f), new Color(0.15f, 0.70f, 0.75f),
            new Color(0.95f, 0.45f, 0.70f), new Color(0.98f, 0.62f, 0.15f),
        };
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        public const int LowTierBotBodies = 3; // 저사양 단계에서 그리는 서버 봇 몸 수(섬 봇 시절 저사양 3명과 같게)

        // 섬 봇·무리를 숨긴 채 앱으로 달리는 중. ScrunQuality.Apply가 이걸 보고 섬 봇을 다시 켜지 않음
        public static bool HidesIslandRunners { get; private set; }

        RunnerTag player;
        Track route;      // 섬 도로망(RouteTrack) 또는 우주 루프(SplineTrack)
        GameObject template; // 꺼 둔 봇 하나(다른 사람 몸 원본)
        Transform remoteRoot;
        readonly Dictionary<string, RemoteBody> bodies = new Dictionary<string, RemoteBody>();
        readonly List<string> gone = new List<string>();
        readonly HashSet<string> seen = new HashSet<string>();
        readonly List<(string id, float gap)> botGaps = new List<(string, float)>();
        readonly HashSet<string> shownBots = new HashSet<string>();
        MaterialPropertyBlock block;

        public static void Attach(Scene scene)
        {
            var go = new GameObject("AppRunBridge");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<AppRunBridge>();
        }

        void Awake()
        {
            player = RunnerTag.Player;
            route = FindInScene<Track>();
            if (player == null || player.runner == null || route == null)
            {
                Debug.LogError("[같이 뛰기] 맵 씬에서 플레이어나 코스를 못 찾음 → 속도·다른 러너 연결 안 함");
                enabled = false;
                return;
            }
            UseSensorSpeed();
            HideIslandRunners();
            // 이름표는 앱 HUD가 그림(누르면 러너 카드 D-12, 계획 0041). 섬의 OnGUI 이름표는 끔
            foreach (var labels in FindObjectsByType<RunnerLabels>(FindObjectsInactive.Include))
                if (labels.gameObject.scene == gameObject.scene) labels.enabled = false;
            RunLink.RouteShape = SampleRoute(route, RouteShapePoints);
            remoteRoot = new GameObject("RemoteRunners").transform;
            remoteRoot.SetParent(transform, false);
            RunLink.TeleportPlayer = TeleportPlayer;
        }

        // 같이 달리기: 3·2·1이 끝날 때 친구 뒤로(계획 0047). 달리기 전이라 누적 거리 대신 한 바퀴 안 위치로 옮기고 카메라도 바로 따라감
        void TeleportPlayer(float lapM)
        {
            if (player == null || player.runner == null || route == null) return;
            player.runner.Teleport(Mathf.Repeat(lapM, route.RunLapLength));
            var follow = FindInScene<FollowCamera>();
            if (follow != null) follow.Snap();
            RunLink.ReportPlayer(player.runner.Distance, player.runner.SpeedKmh, route.RunLapLength);
        }

        void UseSensorSpeed()
        {
            // 키보드 ↑/↓가 두 번 먹지 않게. 우주 루프는 러너와 같은 오브젝트에 붙어 있어 오브젝트가 아니라 컴포넌트만 끔
            foreach (var fake in FindObjectsByType<FakeSpeedSource>(FindObjectsInactive.Include))
                if (fake.gameObject.scene == gameObject.scene) fake.enabled = false;
            var go = player.runner.gameObject;
            var native = go.AddComponent<NativeSpeedSource>();
            var gated = go.AddComponent<GatedSpeed>();
            gated.inner = native;
            player.runner.SetSpeedSource(gated);
        }

        void HideIslandRunners()
        {
            HidesIslandRunners = true;
            var bots = new List<RunnerTag>();
            var ghosts = new List<RunnerTag>();
            foreach (var t in RunnerTag.All)
            {
                if (t.kind == RunnerTag.Kind.Bot) bots.Add(t);
                else if (t.kind == RunnerTag.Kind.Ghost) ghosts.Add(t);
            }
            foreach (var t in bots)
            {
                if (template == null && !t.crowd) template = t.gameObject;
                t.gameObject.SetActive(false);
            }
            // 섬의 고스트는 이 기기에 남은 섬 단독 기록을 씬이 열리자마자 재생하는 시험용(달리기 시작·서버 기록과 상관없음) → 끄고,
            // 그 몸(반투명 Runner_Ghost 재질)을 앱 고스트(서버의 내 지난 기록, 계획 0050)가 RunLink.Ghost로 다시 씀
            foreach (var t in ghosts) t.gameObject.SetActive(false);
            if (ghosts.Count > 0) ghostTag = ghosts[0];
            // 녹화기도 끈다: 켜 두면 앱에서 1분 넘게 달린 기록이 섬 단독용 고스트 파일에 저장돼 다음 섬 Play에서 재생됨
            var recorder = player.runner.GetComponent<GhostRecorder>();
            if (recorder != null) recorder.enabled = false;
            if (template == null && bots.Count > 0) template = bots[0].gameObject;
            // 우주 루프: 섬 봇이 없어 SpaceLoopAppSetup이 플레이어를 복제해 둔 몸을 씀(계획 0066)
            var provided = FindInScene<SpaceLoopAppSetup>();
            if (provided != null)
            {
                if (template == null) template = provided.Body;
                if (ghostTag == null) ghostTag = provided.Ghost;
            }
            if (ghostTag != null) ghostLook = ghostTag.GetComponent<GhostLook>(); // 우주 루프 고스트 모양(발자국·가까우면 사라지기)
            if (template == null) Debug.LogWarning("[같이 뛰기] 복제할 봇 몸이 없음 → 다른 사람이 안 보임");
        }

        public const int RouteShapePoints = 256; // 미니맵 코스 모양 점 수(6.7 km면 26m마다)
        const float HeadHeightM = 2.15f;         // 몸 키를 못 잴 때 이름표 높이(섬 RunnerLabels와 같음)
        const float HeadMarginM = 0.12f;         // 머리 끝 위 여백
        const float MinHeadHeightM = 1.3f, MaxHeadHeightM = 2.4f; // 잰 이름표 높이로 믿는 범위(아바타 1.7–1.8 m + 여백)
        float headHeightM = -1f;                 // 이름표 높이 = 처음 본 몸의 키 + 여백(우주 루프 아바타 약 1.7 m, 섬 Y Bot 약 1.8 m)
        // 이 거리 안의 사람만 머리 위 이름표. 80 m였을 때 앞 50–75 m에 몰린 사람들 이름표가 화면 한 점에 모여 위로 기둥처럼 쌓였음
        // (12/05 민재). 더 먼 사람은 미니맵 이름표·가장자리 줄로(계획 0099)
        const float LabelMaxM = 50f;

        // 위에서 본 코스 모양(x·z). 앱 미니맵이 줄여 그림
        static Vector2[] SampleRoute(Track track, int n)
        {
            float lap = track.LapLength;
            if (lap <= 0f) return null;
            var pts = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                var p = track.GetPoint(lap * i / n);
                pts[i] = new Vector2(p.x, p.z);
            }
            return pts;
        }

        // 다른 러너 머리 위 화면 위치 → RunLink.Heads(앱 HUD 이름표). 카메라가 꺼져 있으면(러닝 설정·거치 안내) 비움
        void LateUpdate()
        {
            RunLink.Heads.Clear();
            var cam = Camera.main;
            if (cam == null || !cam.isActiveAndEnabled) return;
            foreach (var kv in bodies)
            {
                var rc = kv.Value.runner;
                if (rc == null || !rc.isActiveAndEnabled) continue;
                var sp = cam.WorldToScreenPoint(rc.transform.position + Vector3.up * HeadHeight(rc));
                if (sp.z <= 0f || sp.z > LabelMaxM) continue;
                RunLink.Heads[kv.Key] = new Vector2(sp.x, sp.y);
            }
            if (ghostTag != null && ghostTag.gameObject.activeInHierarchy)
            {
                var root = ghostTag.runner.transform.position;
                float head = HeadHeight(ghostTag.runner);
                var sp = cam.WorldToScreenPoint(root + Vector3.up * head);
                // 몸이 카메라 가까이에서 사라지면(셰이더 _NearStart·_NearEnd) 이름표도 같이 숨김: 몸 가운데가 반쯤 사라진 거리부터
                bool bodyShown = ghostLook == null || ghostLook.KeepAt(root + Vector3.up * (head * 0.5f), cam) >= GhostFade.LabelMinKeep;
                if (sp.z > 0f && sp.z <= LabelMaxM && bodyShown) RunLink.Heads[RunLink.GhostKey] = new Vector2(sp.x, sp.y);
            }
        }

        // 이름표 높이: 고정 2.15 m는 섬 Y Bot 기준이라 우주 루프 아바타(머리 끝 약 1.7 m)에선 가까운 사람일수록 떠 보였음(11/27).
        // 몸(켜진 SkinnedMeshRenderer, 입은 러닝복 한 벌 포함)의 위 끝을 처음 한 번 재서 모두 같이 씀(같은 맵은 같은 아바타).
        // 한 번이라도 그려진 몸만 잼: 막 켜진 몸(달리기 시작과 함께 켜지는 고스트)은 bounds가 옛값이라 1.08 m로 재져
        // 이름표가 머리를 덮고 그 판 봇 이름표까지 낮아졌음(12/09, 계획 0117). 못 재면 이번 프레임만 기본 높이
        float HeadHeight(RunnerController rc)
        {
            if (headHeightM > 0f) return headHeightM;
            float top = float.MinValue;
            foreach (var r in rc.GetComponentsInChildren<SkinnedMeshRenderer>())
                if (r.enabled && r.isVisible) top = Mathf.Max(top, r.bounds.max.y);
            if (top == float.MinValue) return HeadHeightM;
            float measured = top - rc.transform.position.y + HeadMarginM;
            // 순간이동 직후 등 그려졌어도 이상한 값이면 한 판 내내 남지 않게 저장하지 않음(사람 키 범위만, 가설)
            if (measured < MinHeadHeightM || measured > MaxHeadHeightM) return HeadHeightM;
            headHeightM = measured;
            Debug.Log($"[같이 뛰기] 이름표 높이 {headHeightM:0.00}m({rc.name})");
            return headHeightM;
        }

        void Update()
        {
            var me = player.runner;
            // 앱·서버·다른 러너는 모두 실제 거리로 주고받는다. 세계 속도 배율(계획 0083)이 있으면 한 바퀴도 실제 거리로(맵 한 바퀴 ÷ 배율).
            // 맵에 놓는 건 RunnerController가 곱해서 함
            float lap = route.RunLapLength;
            // 입장 위치로 옮기기 전(MapLaunchApplier가 한 프레임 뒤에 옮김)의 자리를 알리지 않게
            if (!MapLaunch.Applied.IsCompleted) return;
            RunLink.ReportPlayer(me.Distance, me.SpeedKmh, lap);
            DressPlayer();
            SyncRemotes(me.Distance, lap);
            SyncGhost();
        }

        bool playerDressed;

        // 러닝복(계획 0067): 내 단계를 받으면 내 몸·고스트(내 지난 기록)에 한 번 입힘. 그 뒤로는 안 바꿈(BL-34 ④, 레벨업은 다음 입장부터).
        // 받기 전·못 받음은 장면 기본(Lv.1). 달리기가 먼저 시작됐으면 이번 입장은 Lv.1 그대로(달리는 중 갈아입지 않게).
        // 섬 Y Bot에는 AvatarOutfit이 없어 아무 일 없음
        void DressPlayer()
        {
            if (playerDressed) return;
            if (RunLink.Moving) { playerDressed = true; return; }
            if (RunLink.MyOutfitStage is not int stage) return;
            playerDressed = true;
            Dress(player.runner.gameObject, stage);
            if (ghostTag != null) Dress(ghostTag.gameObject, stage);
        }

        static void Dress(GameObject body, int? stage)
        {
            var outfit = body.GetComponentInChildren<AvatarOutfit>(true);
            if (outfit != null) outfit.SetLevel(stage);
        }

        RunnerTag ghostTag;   // 섬의 고스트 몸(꺼 둠)
        GhostLook ghostLook;  // 고스트 모양(없으면 이름표는 늘 보임)
        FixedSpeed ghostSpeed; // 앱 고스트용으로 바꿨으면 그 속도 칸

        // 앱 고스트(계획 0050): 자리·걸음은 앱이 정함(내 달린 시간에 맞춘 지난 기록). 없으면 숨김
        void SyncGhost()
        {
            var pose = RunLink.Ghost?.Invoke();
            if (ghostTag == null) return;
            var go = ghostTag.gameObject;
            if (pose == null)
            {
                if (go.activeSelf) go.SetActive(false);
                return;
            }
            if (ghostSpeed == null)
            {
                // 섬 단독 재생기(이 기기 기록을 읽어 스스로 옮김)를 떼고 받은 자리로만 움직이게. 꺼져 있을 때 바꿔 첫 프레임부터
                foreach (var own in go.GetComponents<GhostSpeed>()) DestroyImmediate(own);
                ghostSpeed = go.AddComponent<FixedSpeed>();
                ghostTag.runner.SetSpeedSource(ghostSpeed);
                ghostTag.runner.Driven = true;
                ghostTag.displayName = GhostText.Name;
                foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
                // 위에서 옷 6벌이 다 켜졌으니 한 벌만 남김(새 아바타만). 내 몸과 같은 옷(달리기 전에 못 받았으면 둘 다 Lv.1)
                Dress(go, playerDressed ? player.runner.GetComponentInChildren<AvatarOutfit>(true)?.Level : null);
            }
            if (!go.activeSelf) go.SetActive(true);
            ghostSpeed.kmh = pose.Value.SpeedKmh;
            ghostTag.runner.Teleport(pose.Value.IslandDistanceM);
        }

        void SyncRemotes(float myDistance, float lap)
        {
            var together = RunLink.Together;
            seen.Clear();
            if (together != null && template != null && lap > 0f)
            {
                WarnIfLapDiffers(together.CourseLengthM, lap);
                double now = RealtimeClock.Now();
                float myLap = LoopMath.Wrap(myDistance, lap);
                PickBotsToDraw(together, myLap, lap, now);
                foreach (var r in together.Runners)
                {
                    if (r.IsBot && !shownBots.Contains(r.UserId)) continue; // 저사양: 가까운 봇만 그림(간격 카드엔 다 나옴)
                    seen.Add(r.UserId);
                    if (!bodies.TryGetValue(r.UserId, out var body)) bodies[r.UserId] = body = Spawn(r);
                    // 내 누적 거리 근처로 펴서 놓음(이름표 간격 계산이 내 거리와 같은 기준이 되게)
                    float d = myDistance + LoopMath.Delta(myLap, r.PositionAt(now), lap);
                    if (d < 0f) d += lap;
                    body.speed.kmh = r.Running ? r.SpeedKmh : 0f;
                    body.runner.Teleport(d);
                }
            }
            gone.Clear();
            foreach (var id in bodies.Keys)
                if (!seen.Contains(id)) gone.Add(id);
            foreach (var id in gone)
            {
                Destroy(bodies[id].runner.gameObject);
                bodies.Remove(id);
            }
        }

        // 저사양 단계(처음부터든 달리는 중 품질 낮추기든)면 서버 봇은 나와 가까운 LowTierBotBodies명만 그림.
        // 섬 봇 시절 저사양이 봇 3명이었던 것과 같은 비용(봇이 서버 방으로 옮겨 품질 단계가 못 줄이게 된 것을 여기서)
        void PickBotsToDraw(IRunTogether together, float myLap, float lap, double now)
        {
            shownBots.Clear();
            botGaps.Clear();
            foreach (var r in together.Runners)
                if (r.IsBot) botGaps.Add((r.UserId, Mathf.Abs(LoopMath.Delta(myLap, r.PositionAt(now), lap))));
            int max = ScrunQuality.Current == ScrunQuality.Tier.Low ? LowTierBotBodies : int.MaxValue;
            if (botGaps.Count > max) botGaps.Sort((a, b) => a.gap.CompareTo(b.gap));
            for (int i = 0; i < botGaps.Count && i < max; i++) shownBots.Add(botGaps[i].id);
        }

        bool lapChecked;

        // 위치는 섬 코스 길이로 감고(내 d), 서버·다른 러너는 서버 코스 길이로 감는다. 서버 길이는 섬과 같은 계산으로 만든 정수라
        // 1m 안쪽이면 시작선 근처에서도 문제없음(계획 0029). 크게 다르면 섬 맵과 서버 코스(seed_courses)가 어긋난 것
        void WarnIfLapDiffers(float serverLap, float islandLap)
        {
            if (lapChecked || serverLap <= 0f) return;
            lapChecked = true;
            if (Mathf.Abs(serverLap - islandLap) > 2f)
                Debug.LogWarning($"[같이 뛰기] 코스 길이가 다름: 섬 {islandLap:0.0}m, 서버 {serverLap:0.0}m → 시작선 근처에서 다른 러너 위치가 틀림. " +
                                 "서버 코스 길이(seed_courses)를 섬 맵에 맞추기");
        }

        RemoteBody Spawn(RemoteRunner r)
        {
            var go = Instantiate(template, remoteRoot); // 원본이 꺼져 있어 복제도 꺼진 채(Awake 전)
            go.name = "Remote_" + r.Nickname;
            foreach (var pace in go.GetComponents<PaceSpeed>()) DestroyImmediate(pace);
            var speed = go.AddComponent<FixedSpeed>();
            var rc = go.GetComponent<RunnerController>();
            int lane = r.UserId.GetHashCode() & 0x7fffffff; // Mathf.Abs(int.MinValue)는 넘침
            rc.Setup(speed, route, -2.4f + lane % 9 * 0.6f, 0f);
            rc.Driven = true;
            var color = Shirts[lane % Shirts.Length];
            var tag = go.GetComponent<RunnerTag>();
            tag.kind = RunnerTag.Kind.Remote;
            tag.crowd = false;
            tag.displayName = r.DisplayName; // 봇이어도 kind는 Remote: Bot은 섬 봇(품질 단계·순간이동 도구가 건드림)
            tag.color = color;
            // 러닝복(계획 0067): 그 사람 레벨(서버가 들어올 때 같이 줌, 6 넘으면 엘리트), 봇은 Lv.1. 꺼진 채 입혀서 켜지는 첫 프레임부터 한 벌만
            Dress(go, r.Level);
            var body = new RemoteBody { runner = rc, speed = speed };
            // 셔츠 색 칠하기는 섬 Y Bot(단색 재질)만. 새 아바타는 색표 그림 하나라 칠하면 얼굴·신발까지 물듦 → 이름표 색만
            if (go.GetComponentInChildren<AvatarGaitDriver>(true) != null) { go.SetActive(true); return body; }
            block ??= new MaterialPropertyBlock();
            foreach (var smr in go.GetComponentsInChildren<Renderer>(true))
            {
                smr.GetPropertyBlock(block);
                block.SetColor(BaseColor, color);
                smr.SetPropertyBlock(block);
            }
            go.SetActive(true);
            return body;
        }

        void OnDestroy()
        {
            HidesIslandRunners = false;
            RunLink.TeleportPlayer = null;
            RunLink.IslandGone();
        }

        T FindInScene<T>() where T : Component
        {
            foreach (var c in FindObjectsByType<T>())
                if (c.gameObject.scene == gameObject.scene) return c;
            return null;
        }

        struct RemoteBody
        {
            public RunnerController runner;
            public FixedSpeed speed;
        }

        // 달리기 전엔 0(카운트다운 전에 아바타가 먼저 가지 않게)
        sealed class GatedSpeed : MonoBehaviour, ISpeedSource
        {
            public NativeSpeedSource inner;
            public float SpeedKmh => RunLink.Moving && inner != null ? inner.SpeedKmh : 0f;
        }

        // 다른 사람: 받은 속도(애니메이션용). 자리는 Teleport로
        sealed class FixedSpeed : MonoBehaviour, ISpeedSource
        {
            public float kmh;
            public float SpeedKmh => kmh;
        }
    }
}
