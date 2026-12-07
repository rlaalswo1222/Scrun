# 브랜치 반영 목록 (12/01–12/03, 맵·아바타 세션 → git 담당 세션, 12/03 채우기 저장 뒤 갱신)

- 대상: `feat/space-loop-polish-1201`(PR #177)이다. 커밋 933f100 뒤로 공유 폴더(`Scrun`)에서 바뀐 것들이다.
- 상준 "이걸로 올리자"(12/03, 고스트 모양 확정 뒤)에 따라 반영한다.
- 커밋은 상준이 git 담당 세션에서 직접 승인한 뒤에 한다.
- 공유 폴더 장면(`SpaceLoop.unity`)은 통째로 복사하지 않는다. 브랜치 장면에서 아래 배치를 돌려 같은 결과를 만든다.
- 배치를 돌린 뒤에는 `SL_SpaceSky.mat`·PolyHaven `.meta` 자동 변경을 되돌린다.

## 1. 맵 최적화 1–3 (12/01, 자세히 `space_loop_perf_density_1201.md` "브랜치 반영")
- 옮길 코드
  - 새 `Experiments/MapDress/Editor/OptimizeTools.cs`
  - `Experiments/MapBoundary/Editor/BoundaryTunnelBatch.cs`(아래 모든 모드가 들어 있는 최신본)
- 브랜치 장면에서 `BT_MODE=saveopt`를 돌린다.
  - 결과: 로켓 4개 LODGroup, 작은 소품 그림자 끔, Kit 텍스처 .meta 73개 iOS 덮어쓰기
- 확인: `BT_MODE=optshots BT_SPOTS=2475` → opt.txt에 그림자 렌더러 5, 텍스처 0/121장

## 2. 달 크레이터 굽기 (12/01–02, 폰에서 크레이터가 안 파이던 문제)
- 옮길 코드
  - `Experiments/MapDress/SpaceLoopCraters.cs`(baked·bakedFrom, 읽기 꺼진 메쉬는 건너뜀)
  - 새 `Experiments/MapDress/Editor/CraterBakeTools.cs`
  - `Experiments/MapDress/Editor/ZoneDressTools.cs`(크레이터 다시 정할 때 되돌리기, 꾸미기 저장 때 자동 굽기)
- 브랜치 장면에서 `BT_MODE=savecraterbake`를 돌린다.
  - 결과: `Experiments/MapDress/Meshes/SL_Ground_Z4_Craters_0.asset`이 생기고, 장면은 5줄 바뀐다.
  - 메쉬 에셋은 공유 폴더 것을 복사하지 않고 브랜치에서 굽는다.
- 확인: 배치 로그 "크레이터 30개 구움: 땅 조각 1/1개", 사진 `art/review_1201/craterbake/saved_*.png`와 같은 모습

## 3. 고스트 모양 (12/02–03, 자세히 `ghost_look_1202.md`)
- 옮길 파일
  - 몸 셰이더 `Shaders/ScrunGhostGlass.shader`
  - 발자국 셰이더 `Shaders/ScrunGhostPrint.shader`
  - 컴포넌트 `Experiments/GhostLook/GhostLook.cs`
  - 재질 `Experiments/GhostLook/Resources/SL_RunnerGhost.mat`·`SL_GhostPrint.mat`
- 앱 재질: `App/Resources/RunnerGhost.mat`의 셰이더를 `Scrun/GhostGlass`로 바꾼다.
  - 셰이더 기본값이 확정값이다. .meta GUID는 그대로 둔다.
- 앱 코드 한 줄 [팀 확인: 고스트 담당]
  - `SpaceLoopAppSetup.Prepare`에서 고스트 몸을 만든 뒤 넣는다.
  - `GhostLook.Attach(setup.Ghost.gameObject, Resources.Load<Material>("SL_GhostPrint"));`
- 시험용(옮기지 않아도 됨): `ScrunGhost.shader`·`ScrunGhostAura.shader`·`ScrunGhostFloor.shader`·`ScrunGhostSparkle.shader`
  - 배치 미리보기 모드가 이름으로만 찾아서, 없어도 컴파일은 된다.

## 4. 아바타 동작 고침 (12/02, 앱에도 필요)
- `Experiments/AvatarGait/AvatarGaitDriver.cs`의 `OnEnable`을 옮긴다.
- 고칠 문제: 몸을 껐다 켜면 서 있기에 갇혀 선 채로 미끄러졌다(고스트·다른 사람 몸).

## 5. 아이폰 측정 앱 (12/01–02)
- `Experiments/PerfProbe/` 전체를 옮긴다.
  - `SpaceLoopPerfProbe1201.cs`, `Editor/SpaceLoopPerfBuild1201.cs`, `Plugins/iOS/SLPerfThermal.mm`
- 브랜치의 SpaceLoopPerfProbe와는 이름·정의 기호가 달라 겹치지 않는다.

## 6. 허전한 곳 채우기 + 최적화 5 (12/03, 자세히 `space_loop_perf_density_1201.md` "12/03")
- 옮길 코드
  - 새 `Experiments/MapDress/Editor/FillTools.cs`
  - `Experiments/MapDress/Editor/OptimizeTools.cs`(ExitPads가 더해진 최신본)
  - `BoundaryTunnelBatch.cs` 최신본(fillshots·savefill·fillsaved·lodusage·exitcheck·lodinfo 등)
- 브랜치 장면에서 `BT_MODE=savefill`을 돌린다.
  - 결과: Fill_Z1·Z2·Z4 30개, 새 작은 소품 그림자 끔, 숲·달 앞 구간 끄는 거리 40m
  - 1·2번(saveopt·savecraterbake) 뒤에 돌린다.
- 확인: `BT_MODE=fillsaved` 로그 "Fill_Z1 6개 / Fill_Z2 9개 / Fill_Z4 15개, Z2 끄는 거리 40 … Z4 40"
- 빛 버섯 재질 변형(`Experiments/MapBoundary/Materials/Kit_F2_mushroom_*_Glow.mat`)이 브랜치에 없으면 배치가 만든다.

## 7. 기록
- `data/perf/`
  - `spaceloop_iphone15_20261201_sl1201.csv`
  - `spaceloop_iphone15_20261202_ghost_full.csv`
  - `spaceloop_iphone15_20261202_ghost_only.csv`
  - 브랜치 `data/perf/README.md`에 한 줄씩
- 문서
  - `docs/unity/space_loop_perf_density_1201.md`, `docs/unity/ghost_look_1202.md`, 이 파일
  - `docs/plans/0088-space-loop-visual-polish.md` 끝 줄들

## 8. 임팩트 시안 (12/03, 실험. 상준이 모양을 확정한 뒤 옮김, 자세히 `run_game_review_1203.md` 6–13장)
- 코드 `Assets/Scrun/Experiments/RunImpact/`: `RunImpact.cs`, `RunImpact.Gear.cs`, 셰이더 다섯 개(`ScrunImpactAura·Cape·Cloth·Flame·Ribbon.shader`)
- 배치 `Experiments/MapBoundary/Editor/BoundaryTunnelBatch.cs` 모드: impactclips, momentclips, gearlevels, outfitshots
- `Experiments/MapBoundary/Editor/SpaceLoopEditView.cs`(에디터에서 맵이 다 보이게, 앱 동작과 상관없음)
- v10 아바타 복사본 `Characters/NewAvatar/`(fbx·팔레트·재질, GUID 그대로)

## 9. 홈 로켓 출발 3D 원본 (12/03, 민재 요청 "로켓·안기 3D 원본", 자세히 `docs/ui/home_launch_fast_1203.md`)
- `art/ui_assets/export/launch/scrun_launch_lv2.fbx`(3.7MB)를 앱 쪽 자리(예: `Assets/Scrun/Characters/NewAvatar/Launch/`)에 넣는다. 자리는 민재와 정한다. `.json`·`_check.png`는 문서와 같이 둔다
- 문서 `docs/ui/home_launch_fast_1203.md` + 그림 `home_launch_fast_1203.png`
- 만드는 스크립트는 저장소 밖 `art/ui_assets/scripts/export_launch_fbx.sh`·`hero_avatar.py`(`TREAD_CLIPS=export`)다

## 10. 아바타 v18 (12/04 상준 "반영해 줘", 자세히 `art/avatar/handfoot_v18_1204.md`)
- `unity/TestRun/Assets/Scrun/Characters/NewAvatar/avatar_lowpoly_rigged_v10.fbx`: 내용이 v18d다(12/04 최종: 장갑 없는 작고 둥근 맨손, 신발 입구, Lv.6 5,958삼각형). 이름·.meta(GUID)는 그대로라 프리팹 연결이 유지된다. .meta는 바뀌지 않았다
- 앱 쪽 develop에 같은 이름 파일이 있으면 이 파일로 덮는다. 재질은 하나(`AV_Palette_v10`)로 v10과 같다
- 로켓 출발 FBX(`art/ui_assets/export/launch/scrun_launch_lv2.fbx`, 9장)도 12/04 08:26에 맨손 v18d로 다시 내보냈다. `_check.png`도 새것(FBX를 다시 읽어 렌더)

## 11. 달리기 v19 비현실 질주 (12/06 상준 "속도 단계로 섞기", 자세히 `docs/plans/0083-run-feel-visuals.md` 1-22)
- `Characters/NewAvatar/avatar_lowpoly_run_v19_k06·07·08·09·10·11·12·13·14·17·20.fbx` + .meta, `avatar_lowpoly_flip_v19_k17.fbx` + .meta
- `Experiments/AvatarGait/Editor/AvatarRunFixV5.cs`(RunFiles v19, FlipPath v19, AddTricks가 scaleBySpeed 켬), `Experiments/AvatarGait/AvatarGaitDriver.cs`(runnerScaleBySpeed), `Experiments/AvatarGait/SpeedRampRecorder.cs`(녹화 도구)
- 팀 코드: `Scripts/RunnerController.cs`(scaleBySpeed·scaleSlow/Fast·맵 위치 누적 trackExtra, 기본 꺼짐), `Scripts/FollowCamera.cs`(maxLag 1.6·maxLookLag 2.4)
- 컨트롤러 `AvatarGait_NewAvatarV5Fix.controller`는 같은 파일에 다시 채웠다(GUID 그대로)
- [팀 확인] 속도별 배율이면 같은 맵 다른 러너의 자리는 실제 거리가 아니라 각자 누적한 맵 위치로 정해진다 → 서버 동기화에 맵 위치가 필요

## 12. 달리기 v20·v21 + 맵 빠르기 시안 (12/06 상준 "같은 발에 같은 팔이 나간다, 맵을 빠르게 나아가는 느낌이 없다", 자세히 `docs/plans/0083-run-feel-visuals.md` 1-23)
- `Characters/NewAvatar/avatar_lowpoly_run_v20_k06–k20.fbx`(팔 박자 고침, 맵 배율 v19 그대로) + .meta 11개, `avatar_lowpoly_run_v21_k06–k20.fbx`(v20 + 맵 3–4배) + .meta 11개. 상준이 고르는 쪽만 옮긴다(지금 공유 폴더 컨트롤러는 v21)
- `Experiments/AvatarGait/Editor/AvatarRunFixV5.cs`(RunVer 19·20·21, 기본 21), `Experiments/AvatarGait/AvatarGaitDriver.cs`(runnerMapV21·cameraSpeedFov·roadSeams·roadRings, 컨트롤러에 RunV21이 있을 때만 배율 점을 씀), `Experiments/RunFeel/RoadSpeedCues.cs`(새 파일, 재생 중 길 눈금 줄·궤도 링), `Experiments/AvatarGait/SpeedRampRecorder.cs`(카메라를 한 번만 그리게, 시야각 기록)
- 팀 코드: `Scripts/RunnerController.cs`(scaleKnots = (km/h, 배율) 점, 비어 있으면 예전 두 점), `Scripts/FollowCamera.cs`(speedFov: 6 km/h 58° → 14 km/h 72°, 같은 크기로 보이게 가까이·낮게, 속도 올릴 때 잠깐 +4°. 기본 꺼짐)
- 길 눈금 줄을 고르면 재생 중에 만드는 실험 대신 맵 길 재질·메시에 굽는 게 맞다(맵 세션 몫) [팀 확인]
- [팀 확인] 맵 3–4배면 3km 루프가 실제 0.75–1km에 한 바퀴. 서버 코스 길이·다른 러너 자리 계산이 같이 바뀌어야 함(11장과 같은 문제)

- (12/06 밤 상준 ②안 확정) 옮길 것: `avatar_lowpoly_run_v22_k06–k20.fbx` + .meta 11개(v20·v21 FBX는 옮기지 않아도 됨), `AvatarRunFixV5.cs`(RunVer 22), `AvatarGaitDriver.cs`(runnerMapV21 켬, cameraSpeedFov·roadSeams·roadRings 기본 꺼짐), `RunnerController.cs`(scaleKnots). `FollowCamera.cs`의 speedFov와 `RoadSpeedCues.cs`는 꺼진 채 남아 있음(빼도 됨)

- (12/06 밤 v23) 옮길 것이 v22에서 v23으로 바뀜: `avatar_lowpoly_run_v23_k06–k20.fbx` + .meta 11개(v20–v22는 옮기지 않아도 됨), `AvatarRunFixV5.cs`(RunVer 23), `AvatarGaitDriver.cs`(RunV23이면 배율 점 (5,2)(7,3.5)(9,4)(13,5)), 길 그림 `SpaceLoop/Textures/SL_RoadPanels.png`(판 이음선 지움, 상준 "바닥에 줄 좀 지워")
- (12/07 v24) 옮길 것이 v23에서 v24로 바뀜: `avatar_lowpoly_run_v24_k06–k20.fbx` + .meta 11개(v23은 옮기지 않아도 됨), `AvatarRunFixV5.cs`(RunVer 24), `AvatarGaitDriver.cs`(RunV24도 v23 배율 점).
  그리고 길 가운데 흰 화살표를 빼는 `Assets/Scrun/Editor/SpaceLoopImportStrip.cs`(새 파일, 모델 가져오기 후처리). 처음 열 때 모델을 다시 가져옴(맵 FBX 5개 포함, 몇 분). 길 그림 `SL_RoadPanels.png`는 v23 때와 같음
- (12/08 v25) 옮길 것이 v24에서 v25로 바뀜(v20–v24 FBX는 옮기지 않아도 됨): `avatar_lowpoly_run_v25_k06–k20.fbx` 11개 + `avatar_lowpoly_walk_v25_k20–k60.fbx` 5개 + .meta,
  `AvatarRunFixV5.cs`(RunVer 25, 걷기 목록도 v25), `AvatarGaitDriver.cs`(RunV25면 맵 배율 곡선 `SmoothScale`), `SpaceLoopImportStrip.cs`, `RunnerController.cs`(배율 점), 길 그림 `SL_RoadPanels.png`.
  컨트롤러는 옮긴 뒤 `AvatarRunFixV5`로 다시 채움
- (12/08 변주) 더 옮길 것: `avatar_lowpoly_var_v26_*.fbx` 15개 + .meta, `AvatarGaitDriver.Vars.cs`(새 파일, `AvatarGaitDriver`가 partial이 됨), `SpeedRampRecorder.cs`(cues).
  `AvatarRunFixV5.cs`는 변주 상태(Var_*)를 컨트롤러에 넣음
- (12/08) develop(#224)과 다른 점(읽기만 해서 비교):
  - `AvatarGaitDriver`: develop은 `Scripts/AvatarGaitDriver.cs`(namespace Scrun, 11/17 판, 걷기·달리기만), 공유 폴더는 `Experiments/AvatarGait/`(Scrun.Experiments). .meta GUID 16b0d292…가 같다
    → develop 경로·.meta를 두고 본문만 바꾼다(namespace Scrun, 기본값 6.2/5.4, develop 머리 주석 살림). Vars는 `Scripts/AvatarGaitDriver.Vars.cs`로. cameraSpeedFov·roadSeams·roadRings와 Start()의 그 부분은 지운다(안 씀, 줄 문제 원인)
  - `RunnerController`: develop은 WorldScale = track.WorldScale(고정), TrackDistance = Distance × WorldScale, Driven·SetSpeedSource. 우리 판은 속도 따라 배율(trackExtra 누적)
    → 끄고 켤 수 있게(scaleBySpeed 기본 false) 더하고 Driven·SetSpeedSource는 그대로. 켜는 것은 민재 확인 뒤(다른 러너·고스트·서버 맵 위치) [팀 확인]
- (12/08 4배 고정, 민재 PR #225 리뷰 + 상준 "4배로") 위 속도 배율은 쓰지 않는다. 달리기 FBX는 `avatar_lowpoly_run_v27x4_k06–k20`(11개, 클립 RunV27x4_kNN)로 바꾸고 run_v25는 뺀다.
  변주 FBX 12개(Jog·Run·Sprint·Zone)는 4배 바탕으로 다시 뽑음(파일 이름·.meta 같음). 드라이버·러너의 곡선 코드는 빼고 배율은 `Track.WorldScale` = 4 하나(민재가 장면 값·서버 코스 길이 750 m를 바꿈)
  - `FollowCamera`: develop에는 maxLag가 없다(맵 5배에서 카메라 처짐 막기). speedFov는 안 옮김
  - 컨트롤러(같은 경로·GUID 1ed515ec…): develop은 run·walk v15를 가리킴. 우리 판은 run_v25·walk_v25·var_v26 + flip_v19_k17·fly_v16·drive_v16을 가리키니 그 FBX(.meta)도 같이 옮긴다. 빌더 AvatarRunFixV5.cs는 develop에 없다

## 넣지 않는 것
- 길 가장자리 LED: 12/01 상준 "LED 빼고 커밋".
- 공유 폴더 장면 파일 자체: 브랜치에서 배치로 다시 만든다.

## [팀 확인] 같이 전할 것
- 고스트 옆 줄 `SpaceLoopAppSetup.GhostLane` 1.2를 1.8로 바꿀지(굽은 곳에서 내 머리 뒤에 가려짐).
- 고스트가 사라지는 거리(카메라 3.5m 안)에서 "어제의 나" 이름표도 숨길지.
