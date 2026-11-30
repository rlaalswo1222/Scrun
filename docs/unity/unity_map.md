# Unity 작업 일지 (2026-10-26 ~ 10-27, HANDOFF에서 옮김)

5. **Unity 시작 (2026-10-26)** — 팀 전원 Unity 경험 없음.
   - Unity 6.6 (6000.6.7f1) 설치. 모듈: Web·Windows·**Android(OpenJDK·SDK·NDK 포함, 10/27 설치)**. 현재 활성 빌드 대상 = **Android**
   - 프로젝트: `unity/TestRun` (Universal 3D/URP 템플릿). 사용자가 ScrunApp 대신 TestRun으로 만듦
   - Unity MCP: 커뮤니티판 MCP for Unity(CoplayDev) v10.3.0을 `Packages/manifest.json`에 고정. 공식 Unity MCP는 Unity Cloud + AI 유료 구독 필요해서 제외. `uv` winget으로 설치함
   - 서버: Unity 메뉴 Window → MCP for Unity → Start Server (HTTP, `127.0.0.1:8080`, 로컬 전용 확인함). Unity를 끄면 연결 끊김
   - Claude Code 등록(2026-10-28 사용자 범위로 옮김): `claude mcp add -s user --transport http UnityMCP http://127.0.0.1:8080/mcp`. 로컬 범위로 두면 VS Code 확장이 프로젝트 경로를 소문자 `c:/`로 기록해 CLI의 `C:/` 설정을 못 읽음 → VS Code 채팅에서 MCP가 안 보였던 원인. Notion MCP(`https://mcp.notion.com/mcp`)도 사용자 범위로 등록·인증 완료. 사용자가 마법사에서 모든 클라이언트를 체크해서 VS Code mcp.json·Codex·Copilot CLI에도 항목 들어감(무해)
   - **1차 완료 (2026-10-26)**: `Assets/Scrun/` — Scripts(`ISpeedSource`, `FakeSpeedSource` ↑↓±0.5/Space 정지, `CircleTrack` 400m 원형·거리→위치/방향, `RunnerController` 누적 거리, `FollowCamera`, `SpeedHud` OnGUI 임시), Editor(`TestTrackSceneBuilder` = 메뉴 Scrun → Build Test Track Scene, 씬 `Assets/Scrun/Scenes/TestTrack.unity` 덮어 생성·빌드 목록 0번). 플레이 확인: 10 km/h 약 6초에 16.7 m 이동, HUD 한글 정상
   - MCP 도구가 VS Code 채팅 세션에 안 뜨는 경우(서버를 세션 시작 후 켰을 때 등): `bash unity/tools/umcp.sh tools/call '{"name":"read_console","arguments":{}}'` 처럼 curl로 직접 호출 가능. execute_code는 CodeDom(C# 6) → `UnityEngine.Object` 전체 이름, 보간 문자열 대신 + 연결
   - **2차 완료 (2026-10-26)**: Mixamo Y Bot + 동작 7개. 원본 `unity/mixamo/`, 프로젝트 `Assets/Scrun/Characters/YBot/` (파일명 `Y Bot@동작.fbx`, Idle만 With Skin)
     - 받는 법: Claude in Chrome(VS Code 패널에서 연결) → mixamo.com 페이지에서 JS로 내부 API(`/api/v1/products`, `/animations/export`, `/characters/{id}/monitor`, 헤더 `X-Api-Key: mixamo2` + localStorage 토큰) 호출 → a 태그 클릭으로 다운로드. Chrome "자동 다운로드" 허용 필요. 결과에 서명 URL이 나오면 차단되니 URL은 출력하지 말 것
     - Y Bot id `4f5d21e1-4ccc-41f1-b35b-fb2547bd8493`. 계정 기본 캐릭터는 Remy(안 바꿈). Downloads에 사용자가 받은 `Remy.fbx` 있음
     - Mixamo In Place가 Sprint엔 적용 안 됨 → `MixamoImportSetup`(AssetPostprocessor)에서 XZ를 루트 모션으로 빼고 `applyRootMotion=false`로 버림. 모든 동작 제자리 확인(엉덩이 ±4cm)
     - Blend Tree 기준점은 `GaitAnalysis`가 클립을 240Hz로 샘플링해 "디딘 발의 엉덩이 대비 속도 중앙값"으로 자동 측정(몸통 이동량 기준은 틀렸음). 현재(11/11) Walking 3.5 / Jogging 6.0 / Slow Run 11.4 / Standard Run 15.6 / Fast Run 18.2 / Sprint 18.8 km/h. 단, 실행 중 Animator의 실제 발 속도는 이와 다르다(걷기 6.2 km/h, 아래 발 속도 표)
     - Jogging 원본엔 걸음 주기 3번 → 왼발 착지~다음 왼발 착지 1주기로 자동 자름. 모든 클립 cycleOffset = 왼발 착지(박자 맞춤)
     - 메뉴: Scrun → Build Test Track Scene 하나로 Animator까지 생성 (캐릭터 새로 넣었을 땐 먼저 Reimport Mixamo Characters)
     - 바닥 기준 무늬: 트랙 1m 가로줄·흰 차선, 잔디 1m 체커, 5m 기둥(50m마다 높게). 텍스처는 빌더가 절차 생성(`Assets/Scrun/Textures`)
     - `FootSlipProbe`(개발용): 땅에 닿은 점(발목·발끝 네 점 중 가장 낮은 것, 11/11부터. 그전엔 발목만이라 구르는 동작을 미끄러짐으로 셌다)의 땅 기준 앞뒤 속도 중앙값/평균
     - **발 속도 표(11/11, 계획 0027)**: 블렌드 값마다 실행 중 Animator의 실제 발 속도를 재서 `Assets/Scrun/App/Resources/RunnerGait.asset`에 두고, `RunnerAnimator`가 재생 속도 = 속도 / 그 블렌드의 발 속도로 맞춘다. 걷는 동안엔 서 있기와 섞지 않고(0.5 km/h 넘으면 걷기, 0.3 아래면 서 있기) 느리면 걷기를 느리게 튼다(0.05배까지). 멈추면 블렌드가 서 있기로 내려오는 동안 동작을 그 자리에 세운다(다리만 달리지 않게, 플레이어·봇·고스트 모두). 미끄러짐 1에서 20 km/h 모두 5% 이내(전: 1 km/h 80%, 8 km/h 28%). 표는 Play 중 메뉴 Scrun → Measure Runner Gait(몇 초, Build Runner Animator로 기준점이 바뀌면 다시). 원본 `data/avatar/`
     - **씬 만들기는 러너 애니메이터를 덮어쓰지 않음**(11/16, 계획 0036): Build Island·TestTrack·Course Scene은 `RunnerAnimatorBuilder.EnsureBuilt()` → `YBotRunner.controller`가 있으면 그대로 쓰고 가장 빠른 기준점만 읽어 `maxClipKmh`에 넣는다. 예전엔 매번 클립을 다시 재서 만들었는데, 11/16 맥에서 기준점이 걷기 3.5 → 5.0·조깅 6.0 → 5.5(순서 뒤바뀜)·11.4 → 9.1·15.6 → 13.4로 달리 나와 발 속도 표와 어긋났다(원인: 11/11 `a7fda83` 동작 5개가 서 있기 Avatar를 공유하게 바꾼 뒤 클립 분석값이 바뀜, Windows에서도 같은 값으로 재현. 표는 그 뒤에 재서 지금 컨트롤러 + 표가 맞음). 기준점을 일부러 다시 잴 때만 메뉴 Build Runner Animator → Play 중 Measure Runner Gait → 씬 다시 만들기(씬에 `maxClipKmh`가 구워짐), 셋을 같이 커밋. 그대로 쓰기 전에 클립을 확인한다(#50 리뷰 후속): FBX가 빠졌으면 `[Scrun] 클립 없음`, 클립 지문(`YBotRunner.clips.txt`: 이름·길이·커브 수)이 만들 때와 다르면 `[Scrun] 이 컴퓨터의 클립이 … 다름` 오류(컨트롤러·표는 안 바꿈)
     - **남은 개선**: 발 IK 고정(Animation Rigging)으로 클립 자체 미끄러짐 제거, 1 km/h 근처는 걷기를 0.16배로 트는 것이라 느린 화면처럼 보임(새 아바타 때 느린 걷기 동작), 클립 분석값과 실행 중 발 속도가 다른 원인(미확인)
     - Unity `PlayerSettings.runInBackground = true`로 바꿈(꺼져 있으면 Unity 창이 비활성일 때 Play가 멈춰 MCP 테스트 불가). 모바일 빌드엔 영향 없음
   - **마지막에 고칠 것(사용자 요청)**: ① 0에서 3 km/h 발 미끄러짐 → 11/11 발 속도 표로 고침(서 있기와 안 섞음) ② 20 km/h 발 동작 → 미끄러짐은 0%, Fast Run·Sprint가 섞이는 모양은 눈으로 다시 확인
   - **맵 1단계 완료 (2026-10-26)**: 가상 코스 "노을 호수 코스"(사용자 선택: 가상 코스 직접 제작 + 세미 리얼). 설계 미리보기 `docs/unity/course_preview.html` (아티팩트 https://claude.ai/artifact/2ASihiWwj1VehRnZyqCoBo, 사용자 브라우저에선 안 열렸음)
     - 메뉴 Scrun → Build Course Scene → `Assets/Scrun/Scenes/Course01_SunsetLake.unity` (3000 m 루프, 반시계)
     - `Track`(추상) ← `CircleTrack`, `SplineTrack`(자체 centripetal Catmull-Rom + 0.5m 누적거리표). Unity Splines 패키지는 비활성 창에서 임포트가 안 돼 제거하고 자체 구현
     - `CourseRoadBuilder`: 8m 아스팔트·흰 차선·중앙 점선·주황 발광선(emission)·연석·자갈 갓길, 200m 청크. `CourseTerrainBuilder`: 도로 거리장 → 30m 평지, 언덕, 750m 밖 산맥, 호숫가 구간(0.47~1.16km) 왼쪽을 따라 긴 호수, 1024 색 지도 + 잔디 디테일 맵. 노을 절차 하늘·햇빛 18°·지수제곱 안개·ACES/블룸/색보정/비네트, 출발 아치
     - 공용: `ScrunEditorUtil`(재질·절차 텍스처·메쉬 저장), `RunnerRigBuilder`(러너+카메라+HUD)
     - 알려진 문제: 호수 수면이 노을 하늘을 그대로 반사해 노란 판처럼 보임(물결 노멀맵 있는 물 셰이더 필요). 잔디가 맨바닥이라 밋밋함 → 식생 단계
     - MCP 팁: 임시 카메라로 찍으면 지형이 안 나옴(원인 미확인) → 메인 카메라를 옮겨 찍을 것. 공중 시점은 안개 끄고 촬영
   - **맵 2단계(무료 에셋) (2026-10-26)**: 사용자 결정 "일단 무료, 나중에 유료(식생 팩·캐릭터) 쓸 것"
     - Poly Haven CC0 1k 21종(141MB) → `Assets/Scrun/ThirdParty/PolyHaven/`(README에 출처·라이선스). 텍스처 6(asphalt_02, grass_ground, gravelly_sand, concrete_floor_02, coast_sand_01, rocky_terrain_02), 모델 15(덤불·고사리·꽃·바위·그루터기·쓰러진 나무). API는 User-Agent 헤더 필수
     - Poly Haven 나무·잔디 모델은 수십만~천만 폴리곤이라 제외 → 나무 없음(숲길 구간 비어 있음, 유료 팩 대상)
     - `PolyHavenImportSetup`(노멀/선형 자동 설정), `InstancedScatter`(런타임, 칸별 시야·거리 컬링 + LOD0/LOD2 전환, GPU 인스턴싱), `VegetationBuilder`(변형·LOD별 메쉬 굽기, 잎 색+알파 합성, 코드 생성 풀 묶음 4종, 배치 규칙). 아스팔트는 실사 위에 차선 합성(+노멀)
     - 결과: 약 17만 개(풀 대부분). 에디터 Play 27~37fps(PC) → 폰 품질 단계 필요(`InstancedScatter.distanceScale`, 풀 밀도)
     - 남은 문제: 나무 없음, 호수 노란 판(물 셰이더), 갓길 자갈이 붉은 갈색으로 보임, 풀 띠 밖은 맨 지형, 바람 흔들림 없음
   - **섬 월드 설계 (2026-10-26)**: 사용자 "Watopia랑 똑같이" → 구조만 따르고 지도·지명·랜드마크는 새로(저작권). 선택: 보편적 자연 섬, 도로 15~20km·지역 4~5개
     - 설계 원본 `Assets/Scrun/Course/IslandLayout.json`(scale 1.25, 노드 8·엣지 11·코스 4, 지역 5: 등대 항구/노을 호수/거목 협곡/풍차 고원/동쪽 해안 절벽 + 400m 트랙). 도로망 16.4km, 코스 6.7/8.8/9.7/10.9km
     - 미리보기 `docs/unity/island_preview.html` (아티팩트 https://claude.ai/artifact/A1TCAEHbkAYe3vCei9BJZp). 계산 스크립트는 스크래치(island_calc.py) — Unity 빌더가 같은 JSON을 읽게 할 예정
     - 구현 순서: ① 도로망 구조(엣지+교차로+코스 경로, 러너는 코스 거리만) ② 섬 지형(해안 절벽·바다·호수·협곡, 구역 분할) ③ 지역 꾸미기 ④ 코스 선택 화면
     - **① 완료 (2026-10-26)**: 메뉴 Scrun → Build Island Scene → `Assets/Scrun/Scenes/Island01.unity` (약 2분 반). 기본 코스 lake_loop
       - 런타임: `Polyline`(+`IPath`), `RoadNetwork`(노드·엣지·코스, 코스 = 엣지 이어 붙임 + 교차로 모서리 반경 12m 베지어), `RouteTrack : Track`(SetRoute로 코스 변경). `SplineTrack`도 Polyline 사용, `Track`이 IPath
       - 에디터: `MiniJson`(JSON 읽기), `IslandSceneBuilder`, 도로는 엣지별로 교차로 앞 7m에서 끊고 반지름 9m 차선 없는 원판(`Course_AsphaltPlain`). 지형 7.2km·셀 12m·색 지도 2048, 산맥은 도로 범위 밖
       - 식생 데이터는 씬이 아니라 `.bytes`(float 5개/개체)로 분리 → 섬 95만 개 19MB. 코스01도 새 형식으로 재생성(17만 개)
       - 측정: 에디터 Play 19~41fps(PC). 칸 2.5만 개를 매 프레임 전부 검사 → 2단계에서 칸 묶음·거리 컷 필요
       - 확인 필요: 공중 시점(70m 위)에서 도로가 청록색으로 찍힘(달리는 시점은 정상). 교차로는 원판뿐이라 도로 사이 연석·갓길 처리가 없음
     - **② 완료 (2026-10-26)**: 섬 지형. 설계 JSON에 `coast`(radius·roadMargin·cliffWidth·seaLevel·seaFloor, 가로만 scale), `canyons`, 엣지별 `coastMargin`(해안 절벽 길) 추가
       - 해안선 = 물결 원(반지름 1700m) ∪ 도로 130m 이내(육지 보장 거리장 `BuildLandField`). 절벽 길은 바다 쪽 37m만 남기고 섬 안쪽으로 옮긴 선으로 육지 보장. 해안 250m 안은 언덕 낮춤
       - 절벽 60m 폭으로 해저 -45m, 바다 수면 -25m(40km 판). 협곡 폭 70m·깊이 46m(바다와 이어져 물 참) + 다리 163m(바닥판·난간 0.55m·교각, `CourseRoadBuilder.BuildDeck`)
       - 버그 수정: `SaveMesh`가 CopySerialized로 덮어쓰면 GPU에 옛 메쉬가 남아 화면에 옛 지형이 그려짐 → Mesh API로 다시 채움 + 빌드 끝에 SaveAssets
       - 성능: `InstancedScatter` 256m 묶음 컬링, 바위 최대 400m → 에디터 Play 37~51fps(PC)
       - 개발용 이동 도구 `DevTravel`(섬 씬에 자동 배치): 1~5 지역 바로가기(그 지역에 가장 가까운 코스 지점), Tab 코스 바꾸기, [ ] ±250m, F 자유 비행(WASD·우클릭·Shift·Q/E), M 섬 전체. `RunnerController.Teleport`, `FollowCamera.Snap`, `RoadNetwork.regions` 추가. 출시 전 제거/비활성 필요
     - **③ 1차 (2026-10-26)**: `LandmarkBuilder` — 출발 광장(보도블록·가로등·벤치), 등대(코드 회전체, 줄무늬·빛나는 등실), 항구(부두·범선·부표·상자), 400m 트랙(국제 규격 스타디움, 8레인, 결승선, 평지 구역), 호수 데크(부두·벤치·피크닉 테이블), 풍력발전기 7기(날개 회전, 고원 높은 곳 자동 선정), 아치 바위·바위 기둥 3(울퉁불퉁 단면 밀어내기), 협곡 폭포(경사면 따라 흐르는 물줄기·물보라·웅덩이), 해안 절벽 가드레일. 런타임 `Rotator`, `UVScroller`
       - Poly Haven 소품 9종 추가(97.6MB, 부위별 맵): 소품 재질은 FBX 재질 이름(부위)으로 URP 재질 생성. FBX의 가져오기 회전을 유지해야 함(가로등이 누웠던 원인)
       - 지형: `FlatZones`(트랙·광장 평탄화), `Exclusions`(식생 제외), 해안 절벽 폭 40m·경사 0.16 이상 바위색, 트랙 위치 (0,-945)×1.25로 이동
       - 등대 회전 스포트라이트 제거: 특정 각도에서 화면(하늘)이 검게 깨짐(원인 미확정, 등실 유리 근접 반사→블룸 추정). 카메라 stopNaN 켬
       - 아쉬운 점: 폭포가 아직 단순(거품·물보라 약함), 항구 부두가 멀리서 작게 보임·절벽이 완전한 수직은 아님, 바위 질감 단조, 나무 없음
     - **Zwift 수준 마감 1~7 (2026-10-26 밤, 사용자 자는 동안 일괄)**: 방향 = 손그림풍(Zwift식). 실사 Poly Haven 식생은 더 이상 안 씀(소품 일부만)
       - 셰이더 `Shaders/ScrunStylized`(정점 색·빛 감싸기·바람·인스턴싱, 주변광은 전역 `_ScrunAmbientSky/Ground`), `Shaders/ScrunWater`(구운 지형 높이로 수심 색·물가 거품, 잔물결 노멀 2장, 하늘색 전역 반사, 안개 픽셀 단위 — 정점 4개 수면이라 정점 안개는 망가짐)
       - ① 하늘: `SkyBuilder`(구름 파노라마 절차 생성) + `LightingPresets`(맑은 오후 기본, T 키 노을)
       - ② 나무·덤불·꽃·바위: `StylizedFlora`(코드 생성, LOD 3단계) + `VegetationBuilder` 재작성(지역별 수종·꽃 색, 숲·작은 숲·가로수). 약 54만 개 / 10.7MB
       - ③ 색감: 지형 손그림풍 색 지도 + 봉우리 3개(`AutoPeaks`, 하늘선), 언덕을 도로 가까이(Flat 16m), 아스팔트 = 노란 중앙 겹선·흰 가장자리, 갓길 풀색
       - ④ 도로변: `RoadsideBuilder`(지역별 돌담·나무 울타리·가로등·건초, 급커브 화살표, 지역 구간 아치) 182개
       - ⑤ 지형 형태: 봉우리·협곡·절벽 바위색(경사 0.2+)
       - ⑥ 물: `WaterBuilder`(바다·호수·폭포 웅덩이), 호수는 `_MaxDepth`로 바다 위 삐짐 잘라냄
       - ⑦ 함께 달리기: `CompanionBuilder` — 페이스 봇 5명(8.0~12.6km/h, `PaceSpeed`), 고스트(`GhostRecorder`가 1분 이상 달리면 persistentDataPath/ghost_<코스>.json 저장 → `GhostSpeed` 재생), 머리 위 이름표·근처 러너 목록(`RunnerLabels`), 새 무리(`BirdFlock`). `RunnerController`에 좌우 오프셋·Setup·ISpeedSource
       - 폰 성능: `ScrunQuality`(Auto: PC=High, 폰=Medium/저사양 Low; 30fps 고정, 렌더 배율 1.0/0.7(11/30 #168 전 0.85/0.7, 1.0은 아이폰 실측 전), 그림자 40/25m(폰 URP `Mobile_RPAsset` 해 그림자 2048·두 단·부드럽게, Low는 실행 중 1024·한 단·딱딱하게 — **섬 맵에도 걸림**, 섬은 이 설정으로 안 잼), 식생 거리 55/42%, 풀 45/30%, Low는 식생 그림자·블룸 끔·봇 3명, 화면 꺼짐 방지). 봇 스킨 메쉬 단순화 `SkinnedDecimator`+`SkinnedLod`(5.5만→4.3천 삼각형), 가로등·부두를 코드 모델로(원본 3만·8만 삼각형), 도로 정점 2m 간격, 지형 청크 LOD+치마, 깊은 바다 밑 청크 생략
       - 측정(에디터, Medium 흉내): 삼각형 38~61만, 그리기 호출 280~575(setpass ~110). **실제 폰에서는 아직 못 돌려 봄** — Android Build Support 모듈 설치 후 S22로 확인 필요. 그리기 호출이 모바일 기준 다소 많음(목표 300 이하) → 다음 최적화 후보: 식생 칸 크기·종류 수 줄이기, 도로변 메쉬 합치기
       - 큰 버그 2건 고침: SaveMesh가 정점 색을 안 복사해 쓰레기 값(3e38) → 화면 하얗게 폭발 / 물 정점 안개
       - 남은 것: 다리 아래 모습 미확인, 섬 전체 보기(M)에서 호수 가운데 고리 모양 자국, 캐릭터 Y Bot 그대로(유료 대상), 바위 기둥 질감 실사 그대로, 코스01(노을 호수 코스)도 같은 스타일로 재생성됨 항구(절벽 아래 작은 항구)·등대·트랙 없음, 해안은 모두 절벽(모래사장 없음)
   - **Zwift 영상 비교 개선 1~6 + 나무 (2026-10-26 낮, 사용자 자는 동안 일괄)**: 사용자 지적 "오브젝트가 꿈틀거림", "Zwift 나무가 훨씬 나무 같음". Zwift 실플레이 영상(YouTube wppE2vFqNf0)을 Chrome으로 장면 캡처해 비교. 전후 비교 `docs/unity/map_before_after_20261026.png`. 작업 전 코드 백업 `unity/backup_20261026_night2/`
     - ① 꿈틀거림 원인 = 식생 LOD를 64m 칸 단위로 통째 교체(덤불 덩어리 4→3→1개 등 모양 자체가 다름) + LOD0에서만 그림자 + 풀 24m 칸이 40m에서 뚝 생김 + MSAA 없음. 수정: `InstancedScatter`가 개체마다 거리로 LOD를 나눠 담고(CPU 분할, 중복 없음) 경계는 디더 교차(`ScrunCommon.hlsl` `_ScrunLodFade`, 폭 10%), 풀은 작아지며 사라짐(`_FadeShrink`), 모든 LOD가 같은 골격·뭉치 자리, 그림자는 LOD0만(LOD0 거리를 그림자 거리보다 길게), URP 에셋 MSAA 4x + 잎 알파→커버리지, SMAA 끔. 바람은 휘되 길이 유지(높이 6m 상한)
     - ② 카메라: `FollowCamera`가 코스 위 뒤쪽 지점(4.6m 뒤·2.2m 위)에서 앞길 10m를 봄, FOV 58 → 지평선 화면 위 약 43%
     - ③ 땅·도로: 지역별 땅 팔레트(`CourseTerrainBuilder.PaletteFor`), 후처리 채도 18→4, 흰 연석은 출발 광장 220m만(나머지는 아스팔트→흙→풀 갓길, 갓길 정점 색 = 그 자리 지형 색), 아스팔트 월드 얼룩 2겹(`PatchNoise`), 풀은 지형 색 지도로 물듦(`_GroundTint`)
     - ④ 도로 옆 높이: 이때는 길 자체를 평지로 유지(→ 10/27 화면 전용 고저차로 바뀜, 아래 3차 참고). 대신 지역별 둑(`terrain.BankAmount`, 24~60m에서 솟음, 숲 16m·절벽 12m·고원 9m), 둑 앞 14~20m 바위벽(`RoadsideBuilder.RockOutcrop`, 지층 띠 `_StrataStrength`), 가로수 2줄(9~13m 촘촘, 15~26m)
     - ⑤ 대기: 해 방향 산란 안개(`ScrunFog`: 거리 지수 + 높이 감쇠, 해 쪽 따뜻한 색), 수평선 너머 눈 덮인 먼 산 섬 6개(`SceneryBuilder.FarIslands`, 6~8km, far clip 12km)
     - ⑥ 지역 성격·볼거리(`SceneryBuilder.PointsOfInterest`, 120~210m 간격): 출발 항구 마을(지중해식 집 39채·만국기), 노점, 보트 창고+갈대, 통나무집+모닥불, 장작더미, 빨간 헛간+사일로, 유럽식 풍차(날개 회전) 4, 양 떼, 절벽 전망대, 돌탑, 이정표. 고원·호수 꽃밭 2.1만 포기
     - 나무 새로(`StylizedFlora` 재작성 + `FoliageAtlas` 손그림 잎 텍스처 2×2 코드 생성): 활엽수 = 줄기→굵은 가지 4~5→잔가지, 가지 끝 잎 뭉치(작은 안쪽 덩어리 + 뭉치 크기에 비례한 잎 카드, 둥근 법선), 침엽수 = 처진 가지 카드 11층 + 안쪽 원뿔, **거목(레드우드)** = 굵고 붉은 줄기(버팀뿌리·세로 골) 34~46m(거목 협곡 지역), 야자(항구), 고사리(숲 바닥). 나무 LOD 4단계(55/140/380/1000m)
     - 실사 재질 정리: `MakeMat`이 빛나는 것 외엔 Scrun/Stylized를 씀(Poly Haven 소품도 같은 조명·안개), 아치 바위·트랙 잔디 손그림풍. **정점 색은 선형 값** → 눈으로 고른 색은 `.linear` 변환(안 하면 하얗게 바램)
     - 성능(에디터 2560×1440 MSAA4, PC High): 항구 56fps / 호수 57 / 숲 41(삼각형 99만, 그리기 667) / 고원 54 / 절벽 62. Medium 흉내 숲: 삼각형 73만·그리기 583(에디터는 그림자 4단계라 폰 1단계보다 많음). 먼 숲은 256m 묶음 단위로 합쳐 그림. **실제 S22 측정은 아직** — 숲 구간이 가장 무거움
     - 남은 것: 침엽수 가까이서 카드 면이 종이처럼 보임, 정지 화면에서 LOD 교차 중인 나무에 디더 점무늬(움직이면 안 보임), 봇 이름표 겹침, 캐릭터 Y Bot 임시, Course01·TestTrack도 새 재질로 재생성됨
     - **채우기 2차(사용자: "여전히 단순하고 텅 비어 보임")**: 넓은 땅 나무 1.6만→4.1만(격자 8m, 숲 덩어리 넓게, 경사 0.5까지), 먼 활엽수 LOD3 = 십자 잎 카드(삼각형 8개), 숲 가장자리·초지 덤불 2.5천, 길가 덤불 띠 덜 끊기게(2~4개씩), 풀 띠 32m까지, 도로변 담·울타리 간격 50~120m, 능선 바위 봉우리(`Crag`) 233, **함께 달리는 무리 12명**(`RunnerTag.crowd`, 이름표·목록 없음, 플레이어 뒤 40m~앞 110m에 모임, Medium 6명·Low 0명), 이름표 겹치면 위로 쌓음. 식생 82만 개
     - 채우기 2차 후 성능: PC High 숲 42fps(삼각형 149만), Medium 흉내 숲 삼각형 120만·그리기 604 → **폰에선 무거울 가능성 큼**, S22 실측 후 Medium 식생 거리·나무 밀도 조절 필요
     - **3차 (2026-10-27, 사용자 자는 동안)**: 비교 이미지 `docs/unity/map_before_after_20261027.png`
       - **결정 변경**: 길 높낮이를 화면에만 넣음(속도·러닝머신 경사와 무관, 사용자 승인). `IslandLayout.json` 노드 `[x, z, 높이]` + 엣지 `elev`(경유점 높이) → `IslandSceneBuilder.HeightProfile`(코사인 보간, 경사 7% 이하, 교차로 앞뒤 30m 평평) → `RoadNetwork.Edge.heights`(5m 간격). 항구 0m → 고원 50~56m, 절벽 길 44m. `RunnerController`가 노면 높이를 따라감
       - 지형: `CourseTerrainBuilder`가 가장 가까운 도로 높이(`RoadHeight`) + 주변 도로 높이 가중 평균(`BlendHeight`)을 바탕으로 깔고 그 위에 언덕. 협곡은 `CanyonFloor`(-30)까지 파냄. 둑·바위벽·봉우리 판정은 노면 기준
       - 연출 장면 `SetPieceBuilder`(JSON `features`): 협곡 길(forest_south, 양옆 높이 20m 바위 판), 바위 터널(cliff_road, 둔덕 + 아치 + 안쪽 등), 호숫가 나무 데크(lake_west, 판자 노면·난간·가로등), 능선 풍차 4(highland_east). 협곡 다리는 돌 고가교(24m마다 교각 + 반원 아치)
       - 땅 그늘: 나무·덤불·바위·건물 8.6만 개 밑을 지형 색 지도에 구움(`BakeGroundShade`, 실행 비용 0). 땅 가까이 붓결 풀 잔결(`_DetailMap2` = `GrassStrokes`)
       - 폰 성능: 먼 나무 LOD3(십자 카드) 240m부터, 덤불 LOD 줄임, 봇 스킨 LOD 3단계(원본 6m·중간 2cm 격자·단순 4.5cm 격자, 품질별 거리 배율), 도로변·볼거리 덩어리를 작게 나누고 화면에서 작아지면 안 그림(LODGroup)
       - 측정(에디터, Mobile_RPAsset + Medium 흉내, 2560×1440×0.8): 삼각형 51만~73만, 그리기 286~501, 그림자 물체 27~41. Low: 28만~44만·229~383. PC High 41~53fps. **실제 S22는 여전히 미측정**
       - 남은 것: 땅·바위·건물 텍스처는 여전히 코드 생성(손그림 텍스처 에셋이 가장 큰 남은 격차), 캐릭터 Y Bot, 디버그 HUD, 터널 안 조명 단순, 협곡 다리 아래에서 본 모습 미확인
     - **폰 실기 테스트 (2026-10-27)**: S22(SM-S906N)에 APK 설치·실행 성공
       - 설정: 앱 이름 Scrun, 패키지 `com.scrun.dev`, IL2CPP·ARM64, 가로 고정(좌우 회전만), 빌드 씬은 Island01만. 출력 `unity/Builds/Scrun_dev.apk` (**85MB**, 압축 전 데이터 159MB·네이티브 69MB). 옆의 `Scrun_dev_BackUpThisFolder_ButDontShipItWithYourGame`은 심볼 백업(배포 금지)
       - 빌드 방법: MCP `manage_build`(action build, target android, options ["auto_run"]) → 끝나면 폰에 자동 설치·실행. 첫 빌드 약 15분(IL2CPP C++ 컴파일), 이후 증분 빌드는 수 분. `execute_code`로 `BuildPipeline`을 delayCall 예약하면 플랫폼 전환 직후 도메인 리로드에 지워져 안 돌았음
       - adb 위치: Unity 설치 폴더 `Editor/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb.exe`. Git Bash에서 `/sdcard` 경로는 `MSYS_NO_PATHCONV=1` 필요(화면 캡처: `shell screencap -p /sdcard/x.png` → `pull`)
       - 폰 테스트 조작 `MobileTestControls`(폰에서만 보임, OnGUI): 속도 ±0.5/±2/정지, 지역 1~5·코스, 위 가운데 FPS(1초 평균·최저)·품질 단계(누르면 Low→Medium→High). `RunnerRigBuilder`가 넣음(Island01엔 직접 추가·저장함). 폰에선 DevTravel·HUD의 키보드 안내 숨김
       - 결과: 자동 선택 Medium, 2340×1080, **30fps(최저 30)**, 호수 구간. **High로 바꿔도 30fps**. 단 안드로이드는 `targetFrameRate=-1`이면 기본 30 제한 → 여유(60fps 가능 여부) 미측정. logcat의 `AssetPackManager ClassNotFound`는 Play Asset Delivery 미사용이라 무해
       - 다음: FPS 표시 옆 30/60 전환 버튼으로 여유 측정, 협곡(가장 무거움)에서 최저 FPS, 10~20분 연속 실행 발열·스로틀링. 출시 시 Play 기본 모듈 200MB 제한(현재 85MB라 여유)
     - 작업 도구: `unity/tools/`(README 참고) — `ucs.sh`(C# 실행), `rebuild.sh`(섬 전체 빌드), `fast.sh`(식생만 빠르게), `shoot.sh`(코스·거리 순간이동 후 캡처 → `unity/tools/cap/`), `phget.py`(Poly Haven 받기). MCP execute_code는 `AssetDatabase.DeleteAsset` 차단 → 생성 메쉬 정리는 파일 삭제 후 새로고침
   - **나무·바위 사진 텍스처화 (2026-10-27 저녁)**: 사용자 "나무·돌이 Zwift랑 너무 차이남". Zwift Titans Grove 영상 캡처와 비교 → 차이 = Zwift는 껍질·잎·바위에 사진 기반 텍스처, 우리는 단색 면. 비교 이미지 `docs/unity/trees_rocks_before_after_20261027.png`
     - 잎: `unity/tools/foliage_photo_atlas.py`(Poly Haven CC0 fir_tree_01 가지·tree_small_02 잎을 오려 붙여 합성, 원본은 `unity/tools/foliage_src/`) → `FoliageAtlas` 2048(침엽수 가지·활엽수 잎 뭉치·원거리 침엽수 실루엣 칸 + 코드로 그린 깃털잎). 색은 회색 명암으로 정규화, 색은 정점 색
     - 껍질: `NatureTextures.BarkArray`(4종 → 텍스처 배열), 줄기 정점 UV1.y = 종류+1, 셰이더 `_BARK_ARRAY`
     - 바위: 셰이더 `_ROCK_TRIPLANAR`(rock_boulder_dry 색÷평균색 + 노멀 3면 투영 + 윗면 이끼, `_RockSteep`이면 가파른 면만) → Sty_Rock·Sty_RockWall·Lm_SeaRockSty·Island_Terrain. 바위 메쉬는 평면 깎기로 쪼개진 화강암 모양(35° 이내만 부드러운 법선)
     - 침엽수 재작성(`NeedleTiers`: 사진 가지 18층, 안쪽 원뿔은 아주 어둡게 — 밝으면 청록 삼각형으로 보였음), 침엽수·거목 LOD3 = 실루엣 카드 십자. 활엽수 LOD2 = 어두운 덩어리 + 큰 잎 카드
     - 함정: `Material.SetColor`는 sRGB→선형 변환을 함 → `.linear`를 또 하면 두 번 변환(바위가 하얗게 탔던 원인). 정점 색은 변환 없음
     - **빠른 메뉴** Scrun → Rebuild Vegetation Meshes (fast): 배치는 그대로, 식생 메쉬·재질만 다시(컴파일 포함 약 1분, 전체 빌드는 약 3분). LOD 수·변형 수를 바꾸면 전체 빌드 필요
     - 측정(PC High, 숲): 삼각형 103만·그리기 671·setpass 185. S22 재측정 필요
     - 남은 것: 장작더미·담 등 소품은 여전히 단색 코드 모델, 침엽수 밝기 변화(햇빛 받는 끝) 약함, 정지 화면 LOD 디더 점무늬
   - **다음 할 일 후보**: 폰 60fps·발열 측정(위), 손그림 텍스처 에셋(땅·바위·건물 — 현재 가장 큰 격차), 디버그 HUD 교체, 물 셰이더, 소품, 앱 화면 흐름(UI Toolkit: 시작→홈→기기 연결·보정→달리기→결과) + 디자인 시스템, 실제 캐릭터 선정(Y Bot은 임시), 고스트/다른 러너 여러 명, git 저장소 만들기
   - 방향 결정(10/26): 앱 전체를 Unity로 통일(Flutter+Unity 혼합 안 함). 목표는 출시 가능한 완성도
   - 결정: 서버는 Spring 대신 FastAPI(팀에 Spring 경험자 없음). 개발 방식은 walking skeleton(끝-끝 뼈대 먼저). git 저장소 아직 없음

## 앱 화면(UI Toolkit): Figma에서 옮기기 (11/05 확인, 11/06 민재 인수인계에서 옮김)
- Figma 와이어프레임 94개 화면: A 온보딩 17, B 홈 4, C 준비 2, D 러닝 가로 22, E 인증 12, F 기록 5, G 친구 10, H 마이 10, I 예외 12 + UI Kit. Chrome 확장에서 `figma` 전역(플러그인 API)으로 읽기만 함
- "분석" 화면은 F-03·E-12의 속도 변화 그래프(지환). D-10 코스 이름 "한강 러닝 코스" → 가상 섬 이름으로 바꿀 것
- 옮기는 방법:
  - 오토 레이아웃 1361·인스턴스 523 → UI Toolkit(flexbox, UXML 템플릿)으로 거의 그대로
  - 그림자 158개(80장) → USS에 그림자가 없으니 UI Kit에서 9-slice 이미지 등으로 한 번 만들어 재사용
  - 그라데이션 12장 → 이미지나 코드로 그리기
  - 배경 흐림 → URP 후처리
  - 글꼴 Pretendard·Paytone One
- 완성 기준: 아이폰에서 Figma와 나란히 놓고 상준이 같다고 판단
- **우주 디자인 전체(11/23, 계획 0068, #127–#130)**: 상준 미리보기(https://scrun-prototype.vercel.app, Figma "스크런 우주 디자인")대로 D(러닝 HUD)를 뺀 모든 화면을 옮김. **토큰**은 `App.uss` `:root`에 미리보기 `tokens.css` 이름 그대로(`--bg-app`, `--text-*`, `--brand-*`, `--status-*`, `--glass-*`), 옛 `--color-*`는 새 토큰을 가리킴(화면을 옮기며 줄임). **공통 부품**은 `Space.uss`(`ui-card`·`ui-chip`·`ui-pill`·`ui-stat`·`ui-li`·`ui-sheet`·`ui-nav`·글자 단계 `ui-title`… ), 버튼은 `.btn-*`(주 버튼 아래 두께 6). **탭 바** = C 콕핏(`AppShell.uxml` `.cockpit`, 키캡·LED, 고르면 `UiMotion.Pop`·`Flick`). **화면 넘김** `ScreenTransitions`(밀기·뒤로·흐려짐·탭 방향, Navigator에 `Transitions`가 있을 때만 → 테스트는 즉시). 작은 움직임 `UiMotion`(상태 그림 튐·흔들림·둥실, Rise, CountUp). **바탕**은 `app-root` 기본(BgBase) + RootClass(`app-root--home`·`--celebrate`·`--login`). 그림은 모두 Figma 원본(`figma.getImageByHash().getBytesAsync()`로 받음, `docs/claude_howto.md` Figma). **주의**: 프로젝트가 Linear 색 공간이라 UI Toolkit이 반투명 색을 선형으로 섞음 → Figma 알파를 그대로 쓰면 흰 유리가 회색으로 밝게, 어두운 덮개는 약하게 나옴. `--glass-*` 등은 바꾼 알파(주석에 Figma 값), 새 반투명 색도 같은 변환(흰색은 대략 Figma × .22–.3, 어두운 덮개는 더 진하게). `border-radius: 999px`는 타원 → 높이의 반, UXML 주석에 `--` 금지, 바깥에서 USS를 고친 뒤 스타일이 안 먹으면 UXML 다시 가져오기. 소개 화면 A-02–A-04는 뺌(스플래시 → 로그인). 남은 것: D 러닝 HUD, 아이폰 실기기 확인, "동작 줄이기" 따르기
- **우주 시안(11/20, 계획 0061)**: 컨셉이 우주로 바뀜. Figma 페이지 "스크런 우주 디자인" > `S · 게임 UI 전체 시안`(880:12, 승인 전)의 A-02–A-05·A-07·A-11·A-16·A-17을 옮김(같은 페이지 A 섹션 825:62은 옛 시안). 공통 모양 `Resources/UI/OnboardingSpace.uss`(`.sp` 안), 화면 바탕 `app-root--space`(`SpaceArt.RootClass`), 그림 칸은 `SpaceArt.Fit`(Figma pt 그대로 두고 남는 자리에 맞게 줄임). 바탕·장면 그림은 Figma 레이어를 받아 `unity/tools/space_onboarding_assets.py`로 합성(그라데이션·흐림·궤도 고리·SCREEN 혼합 로고를 그림으로) → `UI/Images/Space/`, 가져오기 설정은 `AppSceneBuilder.EnsureAppImages`(바탕만 무압축 2배 크기). 주황 버튼의 단단한 그림자는 아래 테두리, Pretendard ExtraBold 추가. **홈·코스(계획 0062)**: B · 홈(825:571)·C · 달리기 준비(825:727) 시안으로 `HomeSpace.uss`(`.bc` 안), 바탕 `app-root--home`·`app-root--course-detail`, 그림은 `unity/tools/space_home_assets.py`. **아래 탭 바는 떠 있는 Dock**(`AppShell` `.dock`, 고른 탭은 솟은 받침, 네 탭 모두). 홈 "오늘 달릴 코스" 칸은 없어짐, 이번 주 고리는 `MiniRing`(Painter2D)
- 확인 흐름: 평소엔 UI Builder(UXML·USS 편집) + Device Simulator(아이폰 기종·노치·안전 영역·회전) + Play 모드(Live Reload, `FakeSpeedSource`·FakeApi), 화면 묶음 하나가 끝날 때 아이폰 빌드로 손맛·한글 입력·센서·성능 확인. 컴퓨터에서 못 보는 것: 손가락 스크롤 관성, 실제 iOS 키보드, 센서·에어팟, 프레임·발열, 손에 든 글자 크기
- 남은 위험(가설): 아이폰에서 한글 입력·스크롤 감 → 화면 틀 첫 화면을 닉네임 입력 + 긴 목록으로 골라 확인. 입력이 어색하면 입력 칸만 iOS 네이티브 입력 플러그인(ADR-0001 11/06 보충)

## 앱 코드 묶음 `Scrun.App` (11/09, 계획 0018)
- 새 앱 코드(서버 연결·네이티브·화면)는 `Assets/Scrun/App/` 아래에 둔다. 이 폴더는 asmdef로 따로 묶인 덩어리(`Scrun.App`)라서 기존 `Assets/Scrun/Scripts/`(섬 맵·달리기, 기본 덩어리)를 쓸 수 없다. S2에 속도를 붙일 때 기존 스크립트도 묶음으로 옮긴다
  - `App/Editor/` = 에디터 전용(`Scrun.App.Editor`), `App/Tests/` = 자동 테스트(`Scrun.App.Tests`, Window → General → Test Runner → EditMode)
- **아이폰 기능은 `Native`로만 부른다**: `Native.Permissions`(권한 4종: 모션·피트니스, 카메라, 헤드폰 모션, 알림 / 상태 읽기·`RequestAsync`·`OpenSettings`·`Changed`), `Native.Headphones`(`Status` 없음/모션 없는 이어폰/에어팟, `DeviceName`, `Changed`)
  ```csharp
  var s = await Native.Permissions.RequestAsync(PermissionKind.Camera); // 팝업을 누를 때까지 기다림
  if (s == PermissionStatus.Denied) Native.Permissions.OpenSettings();
  Native.Headphones.Changed += st => Refresh(st);
  ```
- **에디터에서는 가짜**: 메뉴 Scrun → Fake Native 창. Play 전엔 처음 상태와 "팝업에서 허용/거부"·누르는 시간을 정하고(이 컴퓨터에 저장), Play 중엔 지금 상태를 바꾸면 설정 앱에서 바꾸고 돌아온 것·에어팟을 끼고 뺀 것처럼 `Changed`가 온다. Play를 시작할 때마다 처음 상태로 돌아감
- **아이폰 진짜 구현**(11/10, 계획 0018의 5번, ADR-0009): Swift `Assets/Plugins/iOS/Scrun/`(통로 `ScrunBridge`, 권한 `ScrunPermissions`, 이어폰 `ScrunHeadphones`, 키체인 `ScrunKeychain`, 카카오 `ScrunKakao`) ↔ C# `App/Native/`(`NativeBridge` 요청 번호 짝·메인 스레드 큐, `IosNative`, iOS 빌드에서만 `IosChannel`). 화면 코드는 그대로
  - 새 기능 더하기: Swift `ScrunBridge.swift`의 `scrun_call`(답을 기다림)이나 `scrunQuery`(바로 답)에 `case` 하나 + C# `IosNative`에 메서드 하나. 이름 문자열은 두 파일이 짝
  - 센서·속도는 이 통로를 안 쓴다(S2: Swift가 속도까지, Unity는 매 프레임 숫자만)
  - 안드로이드 등 다른 빌드에선 `Native`가 바로 예외(아이폰만, ADR-0007). 가짜로 화면만 보려면 Scripting Define Symbols에 `SCRUN_FAKE_NATIVE`
  - 키체인을 못 읽어도 앱은 "로그인 안 됨"으로 뜬다(`Session`). 키체인은 앱을 지워도 남아서 새로 설치하면 처음 쓸 때 지움
  - 개발 빌드 전용 **네이티브 점검** 화면: 로그인 화면 아래 링크 → 권한 4종 요청·설정 앱·이어폰 상태·키체인 저장/읽기/지우기와 이벤트 기록(출시 빌드엔 링크가 안 보임)
  - 시뮬레이터 확인(11/10, iPhone 18 Pro): 카메라·알림 팝업 → 허용이 이벤트·결과로 옴, 모션·헤드폰 모션은 팝업 없이 2초 안에 `NotDetermined`(센서 없는 기기), 키체인·설정 앱 정상. iOS는 설정 앱에서 권한을 **끄면** 앱을 종료시킨다(그래서 "허용 → 거부" 이벤트는 없고 다음 실행 때 상태로 앎)
  - 에어팟 모션 연결(`Connected`)은 누군가 `Native.Headphones.Changed`를 구독하는 동안에만 지켜본다(모션 업데이트 = 배터리). 이어폰 상태를 보여 주는 화면은 `OnShow`에서 구독, `OnHide`에서 빼기. 구독자가 없으면 에어팟도 `ConnectedNoMotion`으로 보일 수 있음
  - 아이폰 확인(11/10, 아이폰 15 Pro Max·iOS 26.5): 모션·카메라·알림 팝업 → 허용이 결과·이벤트로 옴. **헤드폰 모션은 모션과 같은 "동작 및 피트니스" 권한**이라 모션을 허용하면 따로 묻지 않고 바로 `Granted` 이벤트가 옴(그래서 "이어폰 없이 헤드폰 모션 팝업이 뜨나"는 앱 흐름에선 상관없음). 에어팟 끼기 → `Connected`, 귀에서 빼기 → `ConnectedNoMotion`, 케이스 → `NotConnected`가 이벤트로 옴. 키체인 저장·읽기·지우기 정상
  - 다시 설치·재실행해도 로그인 유지(키체인 토큰, 11/10 아이폰). 아직 안 본 것: 거부 → 설정 앱에서 허용 → 돌아오면 이벤트, 한글 입력(닉네임)
  - 안전 영역(11/10 아이폰): 노치·다이내믹 아일랜드에 안 가림. 아래 탭이 보이면 홈 바 여백은 `safe-area`가 아니라 **탭 바 안쪽 아래 padding**(`SafeArea.Apply(safeArea, tabBar)`) → 탭 바 배경이 화면 끝까지, 버튼은 홈 바 위. 탭 높이 49(아이폰 기본 탭 바, 폭 390 기준 단위). 터치 화면에선 `:hover`가 마지막으로 누른 곳에 남으므로 누름 표시는 `:active`로. 탭 아이콘은 상준 UI Kit에서(지금은 글자만이라 글자 밑이 비어 보임)
- **카카오 로그인**(11/10, 계획 0018의 6번): `Native.Kakao.LoginAsync()` → 카카오 access 토큰(취소면 null) → `Api.Auth.KakaoLoginAsync`
  - Swift `ScrunKakao.swift`: 카카오톡이 깔려 있으면(`kakaokompassauth` 스킴) 카카오톡 로그인, 없거나 카카오톡을 열지 못하면(`NotSupported`) 카카오계정 웹 로그인(앱 안 창). 그 밖의 실패는 오류로 돌려줘 화면이 "다시 시도"를 띄움. SDK 기본(유니버설 링크)은 카카오톡이 없을 때 Safari로 열려 "성공"이 되므로 스킴으로 먼저 확인한다. 카카오톡에서 로그인 없이 돌아오면 2초 뒤 취소. 돌아온 URL은 Unity가 뿌리는 `kUnityOnOpenURL` 알림에서 받아 SDK에 넘김(Objective-C 불필요)
  - 빌드 후처리가 SDK 2.30.0(SPM, `kakao-ios-sdk`, Common·Auth·User)을 UnityFramework에 붙이고 Info.plist에 `KAKAO_APP_KEY`·URL 스킴 `kakao{키}`·`LSApplicationQueriesSchemes`(kakaokompassauth, kakaolink)를 넣는다. 키는 `ScrunLocal.json`의 `kakaoNativeAppKey`(카카오 개발자 → SCRUN → 앱 → 플랫폼 키 → 네이티브 앱 키, 번들 ID `com.scrun.app` 등록됨). 키가 없으면 경고 + SDK 없이 빌드(로그인은 "SDK 없음" 오류)
  - 시뮬레이터 확인(11/10): 카카오계정 웹 로그인 → 공용 서버로 약관·프로필·가입 → 홈, 웹 창 취소 뒤 다시 누르기, 앱 재실행 뒤 로그인 유지(키체인)
  - 아이폰 확인(11/10): 카카오톡 없을 때 웹 로그인 창 → 취소 두 번 모두 로그인 버튼이 다시 눌림, 카카오톡 설치 뒤 카카오톡 앱으로 넘어가 동의 → 앱으로 돌아와 토큰 받음 → 공용 서버 로그인(오류 없음)
  - 개발(Debug) 빌드에서는 카카오 SDK가 카카오 토큰·인가 코드를 콘솔에 찍는다(SDK의 `#if DEBUG`, 출시 Release 빌드는 안 찍음) → 개발 빌드 로그를 남과 공유하지 않기
  - Xcode 경고 "KakaoSDK… was not compiled with library evolution support"는 UnityFramework를 따로 배포할 때만 의미가 있어 무시
- **속도 센서는 `Native.Speed`**(11/10, 계획 0020, `App/Native/SpeedSensor.cs`): 센서 준비(D-07)·대기·카운트다운(D-08·09)·보정·달리기 화면이 쓴다. Swift가 속도까지 계산하고 C#은 **한 프레임에 한 번** 읽는다(다른 Update보다 먼저 갱신돼 같은 프레임엔 모든 화면이 같은 값)
  ```csharp
  Native.Speed.Start();                                   // 센서 준비 화면에 들어올 때. 끝·취소 때 Stop(이벤트 없이 꺼짐). 센서는 하나라 켠 쪽이 끈다
  Native.Speed.FlowChanged += Refresh;                    // Phone·AirPods: 꺼짐/기다림/정상/끊김(2초 넘게 안 옴)
  Native.Speed.GaitChanged += g => { if (g != Gait.None) StartCountdown(); else BackToWaiting(); };
  var r = Native.Speed.Current;                           // r.HasSpeed, r.SpeedKmh, r.Gait, r.Steps(감지 지연 없이 바로 늘어남), r.UsingAirPods
  if (!Native.Speed.HasCalibration) Nav.Push(new CalibrationScreen());
  ```
  - 판정(계획 0020, 숫자는 가설 → 아이폰에서 잼): 폰은 1초에 80개 이상이면 정상, 에어팟은 연결 + 헤드폰 모션 허용 + 1초에 20개 이상(아니면 꺼짐 = "이어폰 없이 진행", 실패 아님). `Gait`는 걸음 상태가 2.5초 유지되면 바뀜. 네트워크는 여기 없음(S3 실시간)
  - **에디터 가짜**: Fake Native 창 "속도 센서" 칸. 폰·에어팟 데이터 들어옴(끄면 2초 뒤 끊김, Play 중에도 바로), 보정값 있음, 켜고 들어오기까지·걸음 감지 지연. Play 중엔 사람 속도 슬라이더·"서 있음/걷기 4/달리기 8"·시나리오(3초 뒤 걷기 → 10초 뒤 달리기)와 화면이 읽는 값이 보이고, 키보드 ↑/↓(±0.5)·Space(정지). 7 km/h 미만은 걷기(흉내 경계). 에어팟은 위 이어폰·헤드폰 모션 권한을 따름
  - 섬 씬 아바타에 꽂기: `Scripts/NativeSpeedSource`(`ISpeedSource`)를 `RunnerController`의 속도 소스로(그 씬의 `FakeSpeedSource`는 빼기: 키가 둘 다 먹음). 센서가 꺼져 있으면 켜고, 자기가 켠 경우에만 끔
  - **멈춤·출발**(11/12, 계획 0034, BL-13): `NativeSpeedSource`는 센서 속도를 그대로 내지 않고 `App/Run/AvatarSpeed`를 거친다. 걸음 수가 1.2초 안 늘면 바로 부드럽게 0(걸음 상태가 바뀌는 2.5초를 안 기다림), 멈춘 뒤 걸음 2개가 이어지면 출발(추정 전엔 3 km/h, 짧게 멈춰 추정기가 멈추기 전 값을 들고 있으면 3초 뒤부터 추정), 평소 변화는 초당 4 km/h 한도, 215 spm 넘는 "걸음"(벨트 진동)·폰 끊김은 멈춤. 반영 지연은 콘솔 `[아바타 지연]`, 개발 빌드 `Documents/run-log/avatar-delays.csv`
  - **아이폰 진짜**(11/11, 계획 0024): Swift `Plugins/iOS/Scrun/ScrunSpeed.swift`(CoreMotion 100 Hz + 에어팟 헤드폰 모션, `ScrunHeadphones`와 같은 manager) → `SpeedEstimator.swift`(Python `speedlab/fusion_live.py`와 한 쌍, 바꾸면 둘 다) → C 함수 8개·숫자 칸 22개(약속 표는 계획 0024, 처음은 함수 7개·칸 11개, 계획 0060이 `scrun_speed_set_method`와 칸 11–15를 덧붙임: 달리기 방식 실험, 마이 탭 "속도 계산 방식(실험)"은 개발 빌드에서만, 계획 0090이 칸 16–21(폰만 쓴 속도 등)과 개발 빌드 속도 기록 `Run/SpeedTraceLog.cs`(Documents/run-log/speed-*.csv, 0.5초마다, 달리기 화면 개발 상자를 누르면 "표시" 줄)을 덧붙임) → C# `App/Native/IosSpeedSensor.cs`. 숫자 칸·함수 이름을 바꾸면 Swift·C# 둘 다
  - 걸음 없음 판정(세기 0.12·걸음 수 215 이상은 벨트 진동)은 실시간 걸음 상태와 보정 단계가 같이 씀. 가만히 둔 폰·벨트만 도는 러닝머신은 None. 숫자는 S22 기록에서 정한 가설(`docs/speed/README.md` 11/10 줄)
  - **Swift = Python 확인**: 맥 `ios/SpeedReplay/run.sh`로 `speedlab/golden/`의 정답 CSV 세 개와 비교(모든 열 차 0이어야). 정답은 Windows `speedlab/exp/replay_live.py`가 만든다. 계산을 고치면 Python → 정답 다시 → Swift 순서
  - **아이폰 점검**: 개발 빌드의 마이 탭(또는 로그인 화면) 네이티브 점검 → "속도 센서" 칸(흐름·초당 샘플·걸음 상태·속도·누적 걸음, 걸음이 잡히기까지 초, 단계 하나 재기). 센서가 켜져 있으면 10초마다 콘솔에 상태 줄, 단계 실패 이유도 콘솔에
  - 보정은 맵 입장 때 센서에 없으면 서버에서 불러오고(`CalibrationStore.EnsureLoadedAsync`), 로그아웃하면 센서에서도 지움
- **아이폰 빌드**(11/10, 맥): 메뉴 **Scrun → iOS → Xcode 만들기**(아이폰 개발 / 시뮬레이터 개발 / 아이폰 출시) → `unity/Builds/iOS-*`. 빌드 대상이 iOS가 아니면 먼저 전환(끝나면 메뉴 한 번 더)
  - 빌드 직후 `IosPostprocess`가 Info.plist 권한 문구(모션·카메라)·`CFBundleDevelopmentRegion ko`·암호화 신고 면제, UnityFramework에 Swift 5·CoreMotion 등 프레임워크, 서명 팀을 채운다
  - 사람마다 다른 값은 git 밖 `unity/TestRun/ScrunLocal.json`(예시 `ScrunLocal.example.json`, 메뉴 Scrun → iOS → 로컬 설정 파일 열기): `appleTeamId`(비우면 Xcode Signing에서 고름), `kakaoNativeAppKey`(6번)
  - 터미널로 시뮬레이터 빌드: `xcodebuild -project Unity-iPhone.xcodeproj -scheme Unity-iPhone -sdk iphonesimulator -destination 'platform=iOS Simulator,name=iPhone 18 Pro' CODE_SIGN_IDENTITY=- build` → `xcrun simctl install/launch`. 서명을 끄면(`CODE_SIGNING_ALLOWED=NO`) 키체인이 -34018로 실패한다. Xcode 27은 시뮬레이터 화면을 DeviceHub 앱에서 보여 줌(가설, 11/10 확인 중)
  - **아이폰에 설치**(11/10 확인): ① 케이블로 연결 → 아이폰에서 "신뢰" ② 아이폰 설정 → 개인정보 보호 및 보안 → 개발자 모드 켜기(재시작 뒤 "켜기") ③ Xcode → Settings(⌘,) → Accounts → + Apple Account ④ 팀 ID를 `ScrunLocal.json` `appleTeamId`에(처음 한 번은 Xcode에서 Unity-iPhone 타깃 → Signing & Capabilities → Automatically manage signing 체크 → Team 고르면 `project.pbxproj`의 `DEVELOPMENT_TEAM`에 보임) ⑤ 메뉴 Xcode 만들기(아이폰, 개발) ⑥ 터미널: `xcodebuild -project unity/Builds/iOS-Device/Unity-iPhone.xcodeproj -scheme Unity-iPhone -configuration Debug -destination 'id=<UDID>' -derivedDataPath unity/Builds/DerivedData-Device -allowProvisioningUpdates build` → `xcrun devicectl device install app --device <UDID> unity/Builds/DerivedData-Device/Build/Products/Debug-iphoneos/Scrun.app` → `xcrun devicectl device process launch --console --device <UDID> com.scrun.app`(콘솔 로그가 터미널로 옴). UDID는 `xcrun devicectl list devices`. 화면 캡처는 `xcrun devicectl device capture screenshot --device <UDID> --destination 파일.png`(Claude가 직접 화면을 보고 확인할 때) ⑦ 무료 개인 팀이면 처음 실행이 막힘 → 아이폰 설정 → 일반 → VPN 및 기기 관리 → 개발자 앱 신뢰. 무료 팀은 7일마다 다시 설치
  - 아이폰 빌드 콘솔 경고(11/10): URP 피사계 심도(Gaussian·Bokeh DOF)·Panini 셰이더가 빌드에서 빠져 그 후처리가 안 돈다 → 달리기 화면에 쓸 거면 URP 설정에서 남기기, 안 쓰면 볼륨에서 끄기(할 일)
  - 맥에서 처음 열면 "Unity Version Control" 창이 기본 배치에 있고, 이 창이 버전 관리 모드를 "Unity Version Control"로 바꾼다 → 창을 닫고 Project Settings → Version Control → Mode를 "Visible Meta Files"로(우리는 git)
  - 새로 받은 컴퓨터에서 Unity를 처음 열기 **전에** `python unity/tools/polyhaven_fetch.py`(Poly Haven 파일)와 Mixamo 파일(`README` "처음 받았을 때")을 채운다. 파일 없이 열면 Unity가 짝 없는 `.meta`를 지우는데 이걸 커밋하면 팀원 쪽 참조(GUID)가 깨진다 → `git checkout -- <폴더>`로 되살림
- **서버는 `Api`로만 부른다**(11/09, 계획 0018의 2번, `App/Api/`):
  ```csharp
  var r = await Api.Auth.KakaoLoginAsync(kakaoToken);     // 처음이면 r.IsNewUser → Api.Session.IsSigningUp
  var list = await Api.Auth.AgreementsAsync();
  var n = await Api.Users.CheckNicknameAsync(text);        // n.Nickname = 서버가 정규화한 값(화면에 이걸 보여 줌)
  await Api.Auth.SignupAsync(new SignupRequest { AgreedIds = {...}, Nickname = n.Nickname, HeightCm = 175, WeightKg = 70 });
  Api.Session.Expired += GoToLogin;                        // 재발급이 거절돼 다시 로그인해야 할 때
  ```
  - 실패는 전부 `ApiException`: `Failure`(Server = 서버가 거절, `Code`로 문구 / Network = 연결 안 됨·시간 초과 / BadResponse = 응답을 못 읽음 / NotLoggedIn = 로그인 화면으로), `Status`, `RequestId`(오류 화면에 작게)
  - 토큰은 `ApiClient`가 붙이고, 401 `TOKEN_EXPIRED`면 재발급을 **한 번만** 보내고(동시에 여러 요청이 만료돼도) 원래 요청을 한 번 다시 보낸다. 재발급 중 네트워크가 끊기면 토큰은 그대로(서버 30초 유예), 거절되면 로그인을 지우고 `Session.Expired`. 로그아웃은 서버에 못 알려도 이 기기 토큰을 지움. 재발급이 도는 사이 로그아웃·다른 계정 로그인이 끼면 그 재발급 결과는 버린다(`Session.Epoch`)
  - 토큰 저장: `Native.SecureStore`(아이폰 키체인은 5번, 에디터는 가짜 PlayerPrefs). 가입용 토큰은 저장 안 함
  - 서버 주소 `ApiConfig.BaseUrl`: 에디터 기본 로컬 `http://localhost:8000`(가짜 카카오 `k_123`), 빌드는 공용 개발 서버(HTTPS). 에디터에서는 메뉴 **Scrun → API 서버** 창(주소 바꾸기, 저장된 로그인 지우기)
  - 확인: 메뉴 **Scrun → 개발 → 서버 로그인 흐름 확인**(Play 중, 로컬 서버) = 약관 → 새 사람 로그인 → 닉네임 확인 → 가입 → 다시 로그인 → 로그아웃을 실제 서버로. 11/09 로컬 서버로 성공, DB에 사용자·약관 동의 2개 확인
  - 서버 모양을 바꾸면 `App/Api/Dtos.cs`도 같이. 아이폰 빌드에서 DTO가 지워지지 않게 `App/link.xml`
- **화면 틀**(11/09, 계획 0018의 3번, `App/UI/`, UXML·USS는 `App/Resources/UI/`):
  - 앱 씬 `Assets/Scrun/Scenes/App/App.unity`(빌드 씬 맨 앞). 메뉴 **Scrun → Build App Scene**이 글꼴 에셋·테마·패널 설정·씬을 코드로 다시 만든다(손 설정 없음)
  - 새 화면 만들기: `AppScreen`을 상속하고 `Uxml`(Resources 기준 경로)만 정하면 됨. 버튼 연결은 `OnCreate`, 보일 때마다 `OnShow`, 없어질 때 `OnDestroy`
    ```csharp
    public sealed class CourseListScreen : AppScreen {
        protected override string Uxml => "UI/CourseList";   // App/Resources/UI/CourseList.uxml
        protected override void OnCreate() => Q<Button>("enter").clicked += () => Nav.Push(new CourseDetailScreen());
    }
    ```
  - 화면 전환은 `AppRoot.Nav`: `Push`/`Pop`(에디터 Esc = 뒤로), 탭(홈·기록·친구·내 정보)은 탭마다 따로 쌓이고 지금 탭을 다시 누르면 첫 화면으로. 로그인·온보딩·달리기처럼 아래 탭 없는 흐름은 `StartFlow`, 끝나면 `ShowTabs`. 상세 화면에서 탭을 숨기려면 `HidesTabBar`, 가로 화면은 `Landscape`(나머지는 세로 고정)
  - 크기: 패널 기준 390×844(세로, 폭 맞춤), 가로 화면이면 뒤집음. 노치·홈 바는 `Screen.safeArea`만큼 안쪽 여백(배경은 끝까지)
  - 색·글자 크기는 `App/Resources/UI/App.uss`의 변수. **11/10부터 Figma "SCRUN" > 스크런 와이어 프레임 > UI Kit 값**(sky/50 바탕 `#F3F8FF`, ink `#172036`, body `#4A5468`, mute `#8A93A6`, sky/700 `#2F6FE4`, sky/100, line `#E3EAF6`, lime `#D8FF3E`, 글자 Title 28·Heading 22·Subheading 18·Body 16·BodySm 14·Caption 12, 버튼 높이 54·모서리 16, Button/Ghost는 `btn-ghost`). 글꼴 Pretendard 1.3.9(OFL, `App/UI/Fonts/`, 라이선스 파일 같이) Regular·Medium(본문)·SemiBold·Bold. 기본 글꼴은 테마(`AppTheme.tss`)에서 Regular
  - Figma → USS 옮길 때 주의: 그림자·배경 흐림·줄 높이는 USS에 없어 빠짐. `:last-child`는 USS가 모름(경고만 나고 안 먹음 → 클래스로). `border-radius: 999px`는 타원처럼 그려짐 → 높이의 절반. 자간은 Figma가 %라 px로 바꿈(28px × −2% = −0.56px). SVG 아이콘은 그대로 넣으면 UI Toolkit 벡터 이미지가 되는데, 가져오기 설정 Viewport Options를 **Preserve Viewport**로 해야 늘어나지 않음(`App/UI/Icons/`). 기본 테마의 버튼 hover·active 회색은 클래스마다 같은 색으로 막음
  - 에디터에서 Play 중에 UXML·USS를 고치면 Live Reload로 앱 화면 틀이 다시 만들어져 홈으로 돌아감(정상)
  - 글꼴 에셋은 쓰는 글자만 그때 그리는 동적 에셋이라 화면을 그릴 때마다 글자가 쌓인다 → **저장 직전에 비운다**(`AppFontReset`, 파일은 늘 빈 상태라 git 변경이 안 생김). 빌드 때도 비움
  - 화면 방향: 프로젝트 설정은 세로·가로(왼쪽·오른쪽) 허용 + 자동 회전(아이폰은 Info.plist에 적힌 방향으로만 돌 수 있음), 실제 고정은 `AppRoot`가 화면마다(세로 고정, `Landscape` 화면만 가로). Build App Scene이 이 설정도 맞춤. SpeedLab 빌드는 끝나면 원래대로 되돌림
  - 빌드 씬 맨 앞은 앱 씬. 섬 씬 빌더(`ScrunEditorUtil.AddToBuildSettings`)는 이제 뒤에 붙인다
  - 확인(11/09): 한글 표시, 탭 전환·화면 쌓기, 아이폰 크기(1170×2532)로 그린 세로 배치. 아직 못 본 것: 노치 여백(Device Simulator·아이폰), 실제 아이폰의 한글 입력·스크롤 손맛(4번 닉네임 입력 때)
- **로그인·가입 화면**(11/09, 계획 0018의 4번, `App/UI/Screens/`): 저장된 로그인이 없으면 `LoginScreen`(A-05) → 카카오 로그인 → 처음이면 `TermsScreen`(A-06, 서버 약관 목록·모두 동의·보기) → `ProfileScreen`(닉네임은 입력을 멈추고 0.4초 뒤 서버 확인·정리된 값 표시, 키 100–230·몸무게 20–250) → 가입 → 홈. 이미 가입했으면 바로 홈. 재발급이 거절되면 로그인 화면으로(안내 문구)
  - 카카오는 `Native.Kakao`(아이폰은 6번 카카오 SDK). 에디터는 Fake Native 창의 "카카오 로그인" 토큰(로컬 서버 가짜 카카오, "새 사람" 버튼 = 처음 오는 사람). 취소 흉내도 됨
  - **서버 호출은 `Feedback.Run`으로 감싼다**: 로딩 덮개(I-07), 실패 종류별 안내창(I-08·I-09, 다시 보내면 달라질 때만 "다시 시도"), 로그인이 끝났으면 로그인 화면으로. 문구는 임시(상준 확정 대기)
  - **처음 불러오기는 공통 상태 칸 `StateView`**(11/19, 계획 0056, BL-38): 화면 UXML에 빈 칸 `state`를 두고 `new StateView(칸, SkeletonKind.List|Cards|Detail|Profile|Rows, "○○를 불러오지 못했어요", 숨길 내용…)` → `Feedback.Load(state, 이미보임, work, retry, onError)`. 처음엔 덮개 대신 그 칸에 스켈레톤(깜빡임), 실패하면 그 칸에 실패(다시 시도, 다시 보내도 같은 실패면 버튼 없음)·기기에 망이 없으면 "인터넷에 연결되어 있지 않아요"(2초마다 망을 보고 생기면 저절로 한 번 다시)·안내창은 안 띄움. 화면이 정한 안내는 `state.Message`(없어진 코스·친구), 빈 목록은 `state.Empty`, 실패 때만 두 번째 버튼은 `WithAlt`, 스크롤 밖 칸은 `Padded()`. 모양은 `States.uss` 한 파일(상준이 다듬음), 틀은 `UI/StateView.uxml`. 옮긴 화면 12개: 코스 목록·상세, 친구·친구 관리·친구 프로필, 마이(메뉴는 그대로 씀), 재보정(다시 보정하기는 그대로), 기록, 운동 결과, 반영 결과(E-11, "운동 결과 보기"), 주간 목표 현황, 약관, 홈(계획 0057, 여기가 홈이라 실패에 "홈으로" 대신 다시 시도만 `WithoutHomeButton`). 버튼 동작(저장·보내기)은 지금처럼 덮개 + 안내창. Figma(11/19): 스켈레톤 = I-08, 네트워크 없음 = I-07(회색 원), 일시적인 오류 = I-09("문제가 생겼어요", 주황 원, 다시 시도 + 홈으로 `StateView.GoHome`)
  - 확인(11/09, 로컬 서버 8001): 화면을 눌러 가며 새 사람 가입 → 홈, DB에 닉네임(앞뒤 공백 제거)·키·몸무게·약관 3개·로그인 1개. 서버가 꺼진 주소로는 "연결이 안 돼요" 창 → "다시 시도"는 카카오 로그인을 다시 시키지 않고 서버만 다시 부름. 약관 불러오기 실패 뒤 창을 닫으면 "다시 불러오기", 닉네임 확인이 연결 문제로 실패하면 3초 뒤 저절로 다시, 키·몸무게 오류는 칸을 벗어난 뒤에만, 로딩·오류창 중엔 Esc(뒤로) 막음
  - 남은 것: 진짜 카카오(6번), 권한·에어팟 화면(지환)을 가입 뒤·홈 앞에 넣기, 아이폰 한글 입력·키보드 가림, Apple 로그인(출시 전)
- **코스 화면·맵 입장**(11/10, 계획 0022, Figma C-01·C-02·I-10·I-11·D-10 기준): 홈 "달리기 시작하기" → `CourseListScreen`(C-01 "어디서 달릴까요?", 칩 전체·지금 달리는 중, 코스 카드: 그림·이름·"한 바퀴 6.7km"·지금 달리는 사람 칩, 홈 탭에 쌓이고 뒤로 가기는 탭 "홈") → `CourseDetailScreen`(C-02, 사진 위 동그란 뒤로 가기·인원 칩, 이름·설명, 달리는 러너·코스 길이 칸, "맵 입장", 없는 코스면 화면 안에 "다른 코스 보기") → `MapScreen`(가로)
  - **입장은 가로 맵 화면이 한다**(Figma 흐름: C-02 → 가로 전환 → I-10 로딩 → 맵 또는 I-11). `MapScreen`이 I-10(남색 바탕·"코스를 불러오는 중이에요"·라임 진행 막대: 입장 요청 15% + 씬 불러오기) 아래에서 `POST /entries` → 섬 씬을 겹쳐 불러옴. 입장이 안 되면 I-11 카드: 가득 참·연결 문제는 "다른 코스 보기"·"다시 입장하기", 없는 코스는 "다른 코스 보기"만. 보정 없음은 상세로 돌아가 안내(보정 화면·C-03 시트는 민재 S2). 오른쪽 위 X = 나가기(S3에 멈춤 버튼 D-10·D-17로 바뀜), 왼쪽 위 "한 바퀴 6.7km · 코스 이름"
  - **`Feedback.Run`의 예외**: 맵 입장은 로딩을 I-10이, 실패 안내를 I-11 카드가 맡아 `Feedback.Run`으로 감싸지 않는다(로그인 만료만 `Feedback.Handle`). 러닝 설정의 "이번 주 목표까지 N회"(주간 목표)도 곁들이는 안내라 감싸지 않고, 못 불러오면 그 줄만 숨긴다(11/11). 센서 준비의 보정 불러오기(결과를 D-07 보정값 줄로 보여 줌, 로그인 만료만 `Feedback.Handle`)와 달리기 시작 `POST /runs`(3·2·1 끝)도 감싸지 않는다: 달리기를 막지 않게 뒤에서 보내고 끝내 실패하면 로그만(로그인 만료도 달리는 중 로그인 화면으로 보내지 않음, 11/16 계획 0035). 다른 화면은 계속 `Feedback.Run`
  - 섬 씬은 한 번에 한 맵 화면만 잡는다: 불러오기 시작부터 다 내릴 때까지 다음 맵 화면은 기다림(불러오는 도중 나갔다 바로 들어와도 섬 씬이 둘 겹치지 않음). 맵에 있는 동안 앱 카메라·AudioListener는 끄고, 노치 여백까지 남색이 되게 앱 카메라 배경을 바꾸고, 섬 씬이 바꾼 `targetFrameRate`는 나갈 때 되돌림
  - 앱 → 섬 씬은 `MapLaunch.Store`(앱이 남김) → `MapLaunchApplier`(섬 씬이 읽어 `RouteTrack.HasRoute` 확인 뒤 코스·입장 위치 적용). 섬 씬을 혼자 Play하면 기본 코스. 앱에서 들어오면 섬 개발 도구(속도판·순간이동·폰 테스트 버튼·근처 러너 목록)는 끄고 머리 위 이름표는 남김(`RunnerLabels.showNearbyList`)
  - 확인(11/10, 로컬 서버, 에디터 Play·Game 창 390×844와 852×393): 위 흐름, 코스 4개 각각 그 도로망 코스·서버 입장 위치, 불러오는 도중 나갔다 재입장, 서버 연결 끊김 → 복구 뒤 다시 입장하기, 없는 코스 상세. 가득 참·보정 없음은 실패를 직접 넣어 확인. Figma에서 뺀 것: 코스 사진(서버 썸네일이 아직 null → 하늘색 칸 + 첫 글자), "친구가 있는 코스" 칩·"친구" 칸(친구 API 전), [모션] 3D 프리뷰·로딩 아바타(에셋 필요), 배경 흐림
  - 에디터에서 MCP로 버튼을 누를 때(`NavigationSubmitEvent`) Game 창에 포커스를 주면 앞서 누른 버튼이 다시 눌리는 일이 있었다(가설: 포커스 받은 버튼에 제출이 다시 들어감). 자동 확인 때는 포커스를 주지 않는다
- **온보딩 A-02–A-19 Figma대로**(11/12, 계획 0031, Figma A 섹션 596:22): 스플래시 → (로그인 없고 이 기기에서 처음) `IntroScreen` A-02–A-04 → `LoginScreen` A-05(카카오 취소·오류면 `LoginScreen(failed)` A-19) → 새 회원: `TermsScreen` A-18 → `ProfileScreen` A-06 → 권한·이어폰(계획 0025) → `WeeklyGoalScreen` A-16 → `OnboardingDoneScreen` A-17 → 홈. 기존 회원·다시 실행은 지금처럼(가입 직후 표시가 남아 있으면 A-16부터)
  - 판단은 `Onboarding.AfterSplash`·`Onboarding.Step`(순수 함수), 기기 저장은 `PlayerPrefs` `scrun.intro.seen`·`scrun.onboarding.goal`. "가입 직후"는 기존 회원 로그인·로그인이 끝날 때 지움(다음 사람이 이어받지 않게)
  - 모양 `Resources/UI/OnboardingFig.uss`(Onboarding.uss 다음에 붙임): Body 간격 16 → 요소마다 위 간격, 그림 칸·점·Figma 입력 칸(단위 칸 안, 고른 칸 파랑 2)·동그란 체크·주간 목표 카드·오류 배너. 그림은 `UI/Images/`(소개 3장은 그림 칸째, 캐릭터 서 있는·스트레칭)
  - 약관 목록은 서버(`GET /v1/agreements`, 필수 이용약관·개인정보·만 14세, 선택 알림)를 그대로 그림. 개인정보 줄 아래 설명은 앱(`TermsText.Detail`)
  - 주간 목표 저장 `PUT /v1/users/me/weekly-goal`은 11/19부터 DB에 저장(계획 0054, 처음 정하면 오늘부터 7일 주기)
- **스플래시**(11/12 계획 0030, 11/25 우주 디자인): 앱을 켜면 `AppRoot.Init` → `SplashScreen` → 2.4초 뒤(11/25 1초 늘림) `AppRoot.AfterSplash`(그때 저장된 로그인을 읽어 로그인됨 → `Onboarding.Begin`, 아니면 `LoginScreen`). 서버는 기다리지 않음(토큰 재발급은 첫 서버 호출 때)
  - 모양(11/25 민재 결정): **로그인(A-05)에서 카카오 버튼·안내 글만 뺀 것**. `Login.uxml`을 그대로 불러 글·버튼 칸에 `splash-hold`(visibility: hidden, 높이는 남김)를 붙이고, 알림 줄·개발 버튼은 로그인과 같은 규칙 → 로고·행성이 로그인과 같은 자리·크기라 스플래시 → 로그인에서 그림이 안 움직임. 바탕도 `app-root--login`(bg_login). 로고·행성만 0.4초 페이드인(`Splash.uss`). 옛 파란 그라데이션·"SCRUN" 글자·캐릭터 스플래시(`Splash.uxml`, `SplashGradient.png`)는 지움
  - 페이드인은 첫 `GeometryChangedEvent` 뒤에 클래스를 붙여야 돈다(같은 패널 갱신 안에서 붙이면 처음부터 불투명). 시간은 페이드 시작부터
  - 아이폰·아이패드 실행 화면(Unity가 뜨기 전)은 "그림 + 배경(상대 크기)"에 **bg_login 그림**, 폭 100%, 남는 곳은 평균색 `#111745`(`AppSceneBuilder.EnsureLaunchScreen`). 그림 비율 786×1703이 요즘 아이폰(19.5:9)과 같아 화면을 다 덮음. **세로·가로·아이패드 그림을 모두 넣어야** 함: 하나라도 비면 Unity가 기본 실행 화면(진회색 #231F20 1×1)으로 돌아감(Editor.log "Both portrait and landscape launch screen images have to be provided", 11/25 확인. 그 전까지 파란색 설정도 실제로는 안 먹고 진회색이었음). 프로젝트 설정 파일은 `SaveAssetIfDirty`로 안 써져서 `AssetDatabase.SaveAssets`(값이 다를 때만 돎). 메뉴 Build App Scene이 부르고, 이미 커밋된 `ProjectSettings.asset`에 들어 있음
  - 확인(11/25 맥): EditMode 테스트 543개 통과, 내보낸 Xcode 프로젝트의 `LaunchScreen-iPhone.storyboard`가 상대 크기 판·그림 786×1703·배경 #111745, 아이폰 13 mini 설치·실행 오류 없음
- **권한 안내·이어폰 연결**(11/10, 계획 0025, Figma A-07·A-09·A-10·I-05): 가입 끝·로그인된 채 앱 시작 → `Onboarding.Begin(Nav)`: 모션 권한을 아직 안 물어봤으면 `PermissionsScreen`(A-07, "권한 설정하기" = 모션 → 헤드폰 모션 → 카메라 → 알림 팝업 차례로) → 모션 거부면 `MotionDeniedScreen`(I-05, 설정 앱에서 켜고 오면 저절로 다음) → `EarphoneScreen`(A-09 미연결·A-10 연결됨, 끼고 빼면 저절로 바뀜, 연결됐는데 헤드폰 모션을 안 물어봤으면 여기서 물음) → 홈. 이어폰 화면까지 끝냈는지는 이 기기에 저장(`PlayerPrefs` `scrun.onboarding.done`), 끝내기 전에 앱을 꺼도 A-07부터 이어지고 끝낸 뒤엔 권한을 미뤘어도 다시 안 보여 줌. 가입 끝·로그인된 채 시작·기존 회원 로그인 모두 `Onboarding.Begin`. 권한 요청은 `Onboarding.Ask`(10초 안에 답이 없으면 지금 상태로 진행, 버튼이 잠기지 않게). 헤드폰 모션은 A-10 "다음"을 누를 때만 물음
  - 맵 입장 전 모션 확인: `Onboarding.BeforeMap` → 허용이면 맵, 안 물어봤으면 팝업, 거부·제한이면 I-05. 아이폰 구현 전 빌드에서는 `Native` 예외를 그대로 둔다(허용으로 보지 않음)
  - 모양은 `Onboarding.uss`(UI Kit Nav Bar: 뒤로 가기 28·가운데 제목·오른쪽 글자 버튼, 정보 줄: 아이콘 칸 44 + 글 + 칩). 에디터 확인은 Fake Native 창의 처음 상태·팝업 답, Play 중엔 `FakeNative.Instance.SimulateStatus`·`SimulateHeadphones`
- **러닝 설정·거치 안내**(11/11, 계획 0026, Figma D-01·D-05·D-06): 섬이 열리면 `MapScreen` 위에 `RunSetupView`(새 화면이 아니라 맵 화면 안의 층, `RunSetup.uxml`)가 D-01 러닝 설정 → D-05 거치 안내 → D-06 달리는 매뉴얼을 차례로 띄우고, 끝나면 D-07 센서 준비(아래). 뒤로 가기(버튼·Esc)는 한 단계 앞으로, D-01의 X·뒤로는 맵 나가기. 고른 목표는 `MapScreen.Setup`(`RunGoal`: 거리 0.1 km·시간 분 정수, `ToRequest()` = 서버 m·초)에 남고 서버에는 S3 카운트다운 끝에 `POST /runs`로 보냄. 섬 `MapLaunchApplier`는 입장 위치를 적용한 뒤 `MapLaunch.MarkApplied()`를 부르고 맵 화면은 그것을 기다렸다 흐린 배경을 띄움(섬 쪽을 고칠 때 이 호출을 남기기)
  - 목표: 거리 0.5 km씩 0.5에서 42.2 km, 퀵 2·3·5 km / 시간 5분씩 5에서 180분, 퀵 20·30·45분, 직접 입력(범위 밖이면 이유 표시·확인 막음). 마지막 목표와 "다시 보지 않기"(D-06만 건너뜀, D-05는 매번)는 폰 `PlayerPrefs`(`RunSetupPrefs`). 고스트 카드는 아래 "고스트러너"
  - **배경 흐림**: USS에 흐림이 없어서 `MapBackdrop`이 섬 카메라로 한 장 찍어(화면의 1/4) 반씩 줄였다가(1/32) 다시 반씩 키운(1/8) 그림을 화면 전체(노치 여백까지, 패널 맨 아래)에 깔고 남색 50%를 덮는다. 키우는 단계가 없으면 UI가 32배 늘려 지평선·길에 격자가 보인다. 그림은 CPU 쪽 `Texture2D`로 읽어 둬서 설정 앱에 다녀오는 등 GPU 내용이 지워져도 남는다
  - 안내가 떠 있는 동안 **섬 카메라를 끄고**, 화면은 `MapBackdrop`이 만든 "지우기만 하는 카메라"(`cullingMask = 0`)가 지운다(켜진 카메라가 하나도 없으면 아이폰은 뒤가 안 지워져 깨진 그림). 그리기는 3프레임에 한 번(`OnDemandRendering.renderFrameInterval`, 입력·스크립트는 매 프레임), 거치하며 몇 분 머무는 화면이라 발열·배터리. 섬 쪽 `RunnerLabels`는 카메라가 꺼져 있으면 이름표를 안 그림
  - 흐린 배경은 섬 쪽이 입장 위치를 다 적용했다고 알린 뒤(`MapLaunch.Applied` ← `MapLaunchApplier`, 2초 안에 안 오면 경고 후 진행) 2프레임 더 기다려(식생·LOD가 새 자리로 바뀌게) 찍는다
  - 맵 화면을 떠날 때는 흐린 배경을 먼저 걷고(섬 카메라·그리기 간격 복구) 섬 씬을 내림(`CloseSetup` → `ReleaseIsland`). 안내 화면을 만들다 예외가 나면 반쯤 만든 층을 붙이지 않고 흐림·윗줄을 되돌린 뒤 I-11 카드
  - 확인(11/11, 에디터 Play·로컬 서버): D-01 거리·시간 탭, +, 직접 입력(200 → 범위 안내, 4.5 → 4.5 km), D-05 → D-06 → 맵(목표 `DISTANCE/4500`), D-05 뒤로 → D-01, 다시 들어오면 4.5 km·"다시 보지 않기"로 D-05 다음 바로 맵, D-01 X → 홈·섬 씬 내려감·앱 카메라 복구. 안내 중 Live Reload로 화면이 다시 만들어져도 섬 씬·카메라 정리됨. 아직: 아이폰 노치·키보드, D-05·D-06 그림(출처 확인 중)
- **센서 준비·달림 인식·카운트다운**(11/16, 계획 0035, Figma D-07·D-08·D-09·I-01): D-06 "시작할게요" 뒤 `MapScreen` 위에 `RunReadyView`(맵 화면 안의 층, `RunReady.uxml`). 단계 판단은 화면 없는 `RunReadyFlow`(EditMode 테스트 `RunReadyFlowTests`)
  - D-07: 폰 센서·이어폰·보정값·네트워크 네 줄. **막는 건 폰 센서뿐**(5초 안에 `Phone == Ok`가 안 되거나 `Lost`면 I-01: 설정 열기·다시 시도). 이어폰·실시간 방은 안 되면 "이어폰 없이 진행"·"혼자 달려요". 보정은 입장 때 불러오기가 끝날 때까지 기다림: `CalibrationStore.EnsureLoadedAsync` 결과(`CalibrationLoad`)·서버 오류를 `ReadyCalibration`이 가름 → 연결 안 됨·5xx는 칩 "다시 시도", 서버에도 없거나 못 읽는 옛 모양은 맵을 나가 코스 상세의 보정 안내 A-11, 4xx는 넘어갈 수 없음(X로 나감), 로그인이 바뀌면 아무것도 안 함. 폰 5초는 폰이 Ok가 아니게 된 때부터. 이어폰은 맵 입장부터 나갈 때까지 `HeadphoneWatch`가 `Headphones.Changed`를 구독(구독자가 없으면 에어팟도 `ConnectedNoMotion`, D-07은 1.5초라 거기서 구독하면 늦음). **D-07·D-08·I-01 모두 X → D-01**(아이폰엔 뒤로 키가 없음) 다 정상이면 1.5초 뒤 저절로 D-08, "준비 완료"는 바로
  - D-08(흐림) → **걷는 중이면** D-09(흐림 풀림, 3·2·1) → `MapScreen.StartRunning()`·HUD, 카운트다운 중 걷는 중이 아니면 D-08로. "걷는 중"은 내 아바타와 같은 판단 `AvatarSpeed.Stepping`(계획 0034: 누적 걸음 2번이 이어져야 출발, 200·215 spm 넘는 진동은 걸음 아님, 1.2초 안 늘면 멈춤)을 `RunReadyView`가 같은 센서 값으로 따로 돌려 씀. `Gait`는 2.5초 늦게 바뀌어 안 씀(3초 안에 멈춤을 못 잡고 깜박였음) 흐린 배경은 처음 한 번만 찍고 `MapBackdrop.SetShown`으로 숨겼다 보이기만 함(D-08 ↔ D-09, X → D-01. 다시 찍으면 캡처·흐림·CPU 읽기 반복이라 아이폰 끊김·발열, 지우고 같은 프레임에 다시 찍으면 `Camera.main`이 섬 카메라를 못 잡아 남색만 남음). 달리기를 시작하면 놓음
  - 3·2·1이 끝나면 `POST /v1/runs`는 뒤에서(`RunStartSender`: `ApiException.IsTransient`(연결 안 됨·5xx)만 같이 뛰기 다시 붙기와 같은 `ReconnectPolicy` 1·2·4·8초로 다시, 같은 `RunSession.ClientRunId`라 기록 하나). 받은 `runId`는 `RunSession.RunId`, 못 받으면 null(`RunSession.StartBody`로 나중에 다시)
  - 센서: 섬 쪽 `NativeSpeedSource`가 이미 켰으면 빌려 씀, 이 층이 켠 것만 취소·맵 나가기 때 끔. 달리는 동안은 켜 둠
  - 에디터 확인: Fake Native 창 "속도 센서"(폰 데이터 끄기 → 2초 뒤 끊김 → I-01) + 시나리오 버튼(3초 뒤 걷기) 또는 `FakeSpeedSensor.Instance.SetTargetKmh(4)`
- **달리기·같이 뛰기 기본**(11/11, 계획 0029, 규칙 `docs/api/realtime.md`): "시작할게요" 뒤 HUD가 뜨고 내 아바타가 센서 속도로 달리며, 같은 맵의 다른 사람이 보인다
  - **앱 ↔ 섬은 `RunLink`**(앱 `App/Map/RunLink.cs`, `MapLaunch`와 같은 정적 이음매). 앱 → 섬: `Moving`(달리는 중, 꺼져 있으면 내 아바타 속도 0), `Together`(다른 러너). 섬 → 앱: 내 누적 거리·속도·코스 길이(`ReportPlayer`, 입장 위치 적용 뒤부터)
  - **섬 쪽 `AppRunBridge`**(`Scripts/`, `MapLaunchApplier`가 앱에서 불릴 때만 붙임): 플레이어 속도 소스를 키보드 → `NativeSpeedSource`(에디터는 가짜 센서: Fake Native 창·키보드 ↑/↓)로 바꾸고 `Moving`으로 막음, 섬의 가짜 봇 5명·무리 12명과 시험용 고스트 "지난번의 나"(이 기기의 섬 단독 기록을 씬이 열리자마자 재생)는 끔(기기마다 위치가 달라서. 진짜 고스트가 들어오면 그쪽이 켬), 다른 사람은 꺼 둔 봇 몸을 복제해 그림(`RunnerController.Driven` + 매 프레임 `Teleport`, 옷 색은 MaterialPropertyBlock, `RunnerTag.Kind.Remote`라 이름표에 닉네임)
  - **앱 쪽 `App/Realtime/`**: 화면은 `IRunTogether`만 봄(진짜 구현 `WsRunTogether` = .NET `ClientWebSocket`, 토큰은 헤더). 메시지 처리는 `RunTogetherRoom`, 다른 사람 위치는 `RemoteRunner`(받은 d에서 속도로 내다보고 새 값은 0.5초에 걸쳐 맞춤, 25m 넘게 다르면 바로 옮김), 고리 코스 계산 `LoopMath`. 맵 입장 응답을 받자마자 붙고(섬 불러오는 동안), 섬이 열려 입장 위치에 선 뒤부터 내 상태를 보냄. 맵을 나가면 `leave`
  - **HUD `RunHudView`**(`RunHud.uxml/uss`, 맵 화면 안의 층): 거리·시간·목표 진행 막대, 왼쪽 아래 앞뒤 가장 가까운 사람 간격, 위 가운데 들어옴·나감 토스트(3초, 하나씩)·연결 상태. 속도·페이스는 안 보임(BL-12 ②), 개발 빌드만 오른쪽 아래 속도·왕복 지연. 시간·거리는 `RunSession`(카운트다운 끝 `MapScreen.StartRunning()`, 지금은 `OnSetupDone`이 임시로 바로 부름)
  - 다른 사람 없이 확인: `backend/scripts/fake_runner.py`(로컬 가짜 카카오 서버에 가짜 계정으로 들어가 일정한 속도로 달림)
  - 아직: 에디터 Play 전체 흐름, 아이폰(`ClientWebSocket` IL2CPP·왕복 지연), 상준 모양 다듬기, 미니맵·멈춤·종료(S5)
  - **페이스 봇**(11/17, 계획 0040, BL-23): 서버 방이 돌리는 봇이 사람과 같은 `states`로 옴(`bot: true`). 앱은 `RemoteRunner.IsBot`, 이름표·간격 카드는 `DisplayName`("BOT · 페이스 6:40", 배지 모양은 상준), 봇의 들어옴·나감 토스트는 안 띄움. 섬 몸은 `Kind.Remote` 그대로(`Kind.Bot`은 섬의 가짜 봇이라 품질 단계·순간이동 도구가 건드림). 저사양 단계면 가까운 봇 3명만 몸을 그림(`AppRunBridge.LowTierBotBodies`, 섬 봇 시절 저사양 3명과 같은 비용). 달리는 중 품질 낮추기(0039)가 숨긴 섬 봇을 다시 켜던 것도 막음(`AppRunBridge.HidesIslandRunners`면 `ScrunQuality.Apply`가 섬 봇을 안 건드림)
- **S6 달리기 화면**(11/17, 계획 0041, Figma D-10·D-12·D-16·D-24·D-25·I-07): HUD 배치를 Figma대로(왼쪽 위 미니맵, 오른쪽 아래 거리·시간·목표, 왼쪽 아래 간격, 아래 가운데 개발 표시)
  - **미니맵** `App/UI/LoopMinimap`(Painter2D): 섬 `AppRunBridge`가 코스를 256점으로 나눈 모양(x·z)을 `RunLink.RouteShape`로 넘김 → 실제 코스 모양 선 + 나(파란 점)·사람(흰 점)·봇(흐린 점), 아래 "2.1 / 3.0km"(시간 목표 "12 / 30분")
  - **이름표·러너 카드** `RunnerTagsView`: 섬 OnGUI 이름표(`RunnerLabels`)는 앱에서 끄고, 섬이 매 프레임 다른 러너 머리 위 화면 위치를 `RunLink.Heads`에 넣음(80m 안) → HUD 층 이름표(이름 + 레벨 Lv 칩, 겹치면 위로 쌓음), 누르면 가운데 카드(이름·BOT/친구 배지·Lv 칩·나와의 간격·이번 러닝 거리(실시간 `run`, Figma "누적 거리"에서 바꿈)·닫기). **레벨**(11/19, 계획 0059): 서버가 입장 때 경험치로 계산해 `welcome`·`joined` 러너에 `level`, 봇은 없음 → `RemoteRunner.Level` → `RunnerTagsView.LevelText`("Lv.3"). 인증 마크는 안 보임(Figma D-12 "레벨 배지·간격·누적 거리만"). 에디터에선 다른 러너 아바타(Y Bot 메시 오류)가 안 떠 `RunLink.Heads`가 비어 이름표가 안 보임 → 머리 위치를 넣어 확인(11/19)
  - **고스트러너**(11/18, 계획 0050, BL-24, Figma D-01–D-04·D-13): D-01 고스트 카드를 켜면 가장 최근에 끝난 내 기록(`GET /runs`, 미인증도)을 바로 고르고 "변경"으로 D-03 시트(더 보기), 기록이 없으면 D-04. 고른 기록은 `RunSetup.GhostRunId` → 맵 화면이 시계열(`GET /runs/{id}/ghost`)을 센서 준비 동안 미리 받고, `POST /runs`의 `ghostRunId`는 받기가 끝난 뒤 보냄(못 받으면 빼고 "혼자 달려요" 알림). 재생은 순수 `Run/GhostRun.cs`(`GhostTrack`: 1초 칸 속도 → 누적 거리, 끝을 공식 거리·시간에 맞춤, 시계열 없으면 일정 페이스) → 내 `RunSession.ElapsedSec`(멈춤 뺌)로 거리, 3·2·1 끝의 내 자리에서 출발, 기록이 끝나면 그 자리에 섬. 섬은 `RunLink.Ghost`(나에게만, 실시간 방에 안 보냄)를 `AppRunBridge.SyncGhost`가 시험용 고스트 몸(`Runner_Ghost` 반투명)에 매 프레임 적용, 머리 위치는 `RunLink.Heads["ghost"]`. HUD 배너 "어제의 나보다 +42m 앞서요 / 18m 뒤처져요 / 나란히"(`GhostText.Banner`), 간격 줄·이름표 "어제의 나"(간격은 바퀴로 접지 않은 차이). 기록 상세 "이 기록으로 고스트 달리기"는 기록 탭(계획 0053)에서 연결
  - **운동 결과**(11/18, 계획 0051, BL-19·BL-32 화면, Figma E-11–E-15): 인증 화면(`VerifyScreen`)이 끝나면 `onDone(인증 완료인지)` → 코스 상세가 인증 화면을 결과로 바꿈. 인증 완료면 `RunRewardsScreen`(E-11: `GET /runs/{id}/rewards` 주간 목표·레벨 전후·러닝복·경험치 바 + `GET progress` 인증 마크·다음 임팩트, 레벨업이면 바가 다 찬 뒤 3초에 E-13 파란 덮개, 러닝복 그림은 BL-34 전까지 `CharacterRun.png`) → "운동 결과 보기" → `RunResultScreen`(E-12: `GET /runs/{id}` 날짜·인증 칩·거리·함께 달린 러너·시간·페이스·목표·속도 그래프 `SpeedGraph`·피드 공유 `PATCH`·대조 시트 E-15). 미인증이면 바로 E-12의 미인증 모양(E-14 "km · 센서 값"·안내). D-22 "촬영 없이 마무리"는 맵의 `SkipTask`를 기다린 뒤 불러옴. 서버에 못 올리고 이 폰에 남긴 기록은 세션 값으로 간이 결과(`RunResultScreen.Offline`). 닫기·"홈으로"·뒤로 → 홈 탭 첫 화면. 글자·계산은 순수 `Run/RunResultText.cs`(경험치 바 경계는 서버 `levelStartsM`, 없으면 `MyText.LevelStartKm`). "기록 보기" → 결과 화면들을 내리고 기록 탭 첫 화면(전에 열어 둔 상세도 내림, 서버에 못 올린 간이 결과엔 없음, 계획 0053)
  - **기록 탭**(11/18, 계획 0053, BL-20, Figma F-01–F-04): 탭 첫 화면 `RecordsScreen`(F-01): 달 칩(이번 달·지난 달·전체 → `GET /runs?month=YYYY-MM`, 서버가 사용자 시간대로 자름), 이번 주 요약 3칸(전체 목록 첫 쪽에서 앱이 셈: 월요일 0시부터 폰 시간대, 횟수·공식 거리 합·인증 완료 횟수, 한 주가 20개를 넘으면 다음 쪽까지. 주간 목표가 있으면 세 칸 모두 그 주기(설정한 날부터 7일, `GET weekly-goal`의 `cycleStart`)이고 셋째 칸은 서버 `doneCount`/`targetCount` "N/목표"(11/19 민재 결정, 못 받으면 월요일부터·인증 횟수). 다시 보일 때는 "더 보기"로 받은 쪽을 두고 첫 쪽만 합침), 카드(날짜·거리·"시간 · 평균 페이스"·인증 칩 완료 초록/미인증 주황/대기 회색, `RunResultText.ChipWarn`을 결과 화면과 같이 씀) → 더 보기. 앱을 켜 둔 채 달이 바뀌면 보일 때 칩을 새로. 전체 기록이 없으면 F-02(캐릭터 그림은 Figma의 앉은 캐릭터가 오기 전까지 `CharacterStand.png`, "달리기 시작하기" → 홈 탭 코스 목록). 고른 달만 비면 "N월에는 기록이 없어요". 보일 때마다 조용히 새로 받음(처음·칩 바꿀 때만 덮개). 카드 → `RunResultScreen.Detail(runId)`(F-03·F-04 = E-12와 같은 내용, 위는 ‹ 기록 상세, 닫기·홈으로·기록 보기 대신 "이 기록으로 고스트 달리기"). 고스트 버튼(상세를 받은 뒤 켜짐) → `CourseListScreen(ghost)`(기록 탭에 쌓임: 안내 줄·뒤로 버튼, 홈 탭 C-01은 뒤로 없음) → `CourseDetailScreen(ghost:)` → `MapScreen(…, ghost)` → `RunSetupView(…, ghost)`가 고스트 카드를 켜고 그 기록을 골라 둠("변경"을 누르면 그때 목록을 받음). 글자·계산은 순수 `Run/RecordsText.cs`
  - **앱이 꺼진 뒤 달리기 복구**(11/19, 계획 0052, BL-37, I-04·E-01 — Figma 못 읽어 문구·모양 임시): 달리는 동안 맵 화면이 5초마다·백그라운드로 갈 때(`Application.focusChanged`)·runId를 받을 때·종료를 누를 때 폰에 진행 기록을 남김(`ActiveRunStore`, `active-run.json`: 출발 본문·runId·거리·달린 시간·1초 시계열·마지막 시각·종료 본문, 사용자별). 종료를 보내고 나면(저장·폰에 남김·거절 모두) 지움. 앱을 켠 뒤 홈에 처음 오면(`RecoveryPrompt.CheckOnShow`, 계정마다 한 번, 서버에 못 물었으면 다음에 다시) 폰 기록과 `GET /runs/active` 중 `RunRecovery.Pick`이 고른 러닝을 홈 위 시트 I-04로 물음: 같은 러닝이면 폰 쪽(마지막 1분 포함), runId 없이 꺼진 러닝도 폰에서, 폰 기록이 runId를 갖는데 서버에선 이미 끝났으면 서버가 맞음, 다른 계정·24시간 지난 기록은 안 물음. "마무리하기" → `RunRecovery.FinishAsync`(runId 없으면 시작부터 → 시계열 전부 → finish, 종료 시각 = 마지막 기록 시각, 연결이 안 되면 `PendingRunStore`에 남기고 간이 결과) → E-01 `RecoveredRunScreen`(서버가 인증 대기 PENDING으로 끝냈으면 "계기판 촬영하기"·"촬영 없이 마무리", 아니면 "결과 보기". 멈춘 뒤 10분은 서버만 판단: 앱이 finish에 `sentAt`(보낸 시각)을 실어 보내고 서버가 `sentAt − endedAt`(둘 다 폰 시계라 시계가 틀려도 맞음)이 10분을 넘으면 바로 미인증, 아니면 받은 뒤 10분 마감. 그 뒤는 코스 상세 D-22 다음과 같음). 종료를 보내던 중 꺼진 러닝은 같은 종료 본문으로 finish만 다시 보내 처음 결과를 받음. "버리기" → 확인 → `POST discard`(runId를 모르면 같은 clientRunId로 출발을 다시 보내 ID를 받아 버림, 서버가 출발을 안 받으면 폰 기록만). **11/19 저녁 계획 0057로 Figma대로**: I-04는 홈 Root 위 어두운 덮개 + 가운데 안내창(`RecoveryPrompt`가 코드로, 모양은 `Home.uss` `.hm-dim`·`.hm-dialog`, 바깥을 눌러도 안 닫힘·뒤로 가기 막음) "마지막 러닝이 중간에 종료됐어요 / 1.8km · 10:12 기록이 저장되어 있어요. 이어서 인증할까요? / 복구하고 인증하기 / 기록 버리기"(→ 한 번 더 확인, Figma엔 없음). E-01은 "러닝 종료 · 수고했어요! · 오늘의 러닝(거리·시간·평균 페이스·목표) · 미인증 경고 · 계기판 인증하기 / 미인증으로 저장"(글자 `RecoveryText`). 옛 `RecoverySheet.uxml`은 지움. 덮개가 아래 탭 바는 안 덮음(탭 바는 화면 밖 AppShell) → 탭을 옮겨도 안내창은 홈에 남아 돌아오면 그대로
- **홈 B-01–B-04**(11/19, 계획 0057, BL-31, Figma 601:321·417·497·587): `HomeScreen`이 보일 때마다 `GET /v1/home` 한 번(닉네임·주간 목표·레벨·달리는 친구·최근 기록 3·코스, 서버가 각 API와 같은 함수로 모음). 상태 `HomeText.Pick`: 끝낸 러닝 0개(미인증 포함) → B-04 첫 러닝(`CharacterRun`), 목표 없음 → B-02(목표 정하기 → H-08 시트 `WeeklyGoalSheet`, H-07과 같이 씀), 덜 채움 → B-01(N / M회·동그라미·"한 번만 더 달리면 달성!"), 채움 → B-03(`CharacterStretch`). 레벨 줄(Lv 칩·러닝복·다음 레벨까지·막대 = 서버 `levelStartsM`) → H-04, 위 카드(목표 있음) → H-07, 큰 버튼·전체 보기 → C-01, 코스 카드 2장(서버가 사람 많은 순, 실사 영상 뺌, 그림은 C-01과 같은 기본 칸) → C-02, 친구 줄 → 친구 탭·"같이 달리기" → G-03 시트, 달리는 친구 0명 → "지금 달리는 친구가 없어요" + 친구 추가(G-05). 처음 받는 동안 스켈레톤·실패는 `StateView`, 큰 버튼은 그때도 동작. 불러오는 중에 다시 부르면(목표 저장 직후) 끝난 뒤 한 번 더. Figma와 다른 것: 위 카드 그라데이션 → 단색, 러너 얼굴 겹침·친구 얼굴 그림 → 숫자·첫 글자, 러닝복 이름 "기능성 러닝 세트" → 마이 탭과 같은 "기능성 세트"(상준). 확인(11/19 에디터 Play 1179×2556): 에디터 계정 실제 응답 B-02, 가짜 응답으로 B-01·B-04·I-04·E-01을 Figma와 나란히
  - **구간 알림** `Run/RunMoments`(순수, 테스트): 목표 절반 "절반 왔어요 · 1.5km", 마지막 500m(시간 목표 3분) + 50m 안 가장 가까운 사람 언급. 위 가운데 토스트 줄에서 들어옴·나감보다 먼저. 친구 근접(D-26)은 뺌, 햅틱 없음
  - **끊김(D-16)**: "연결이 불안정해요 · 재연결 중…" 배너, 간격 카드·이름표·미니맵 흐리게, 내 달리기·기록은 그대로. 맵 입장이 네트워크 실패면 I-07 문구(`CourseText.NoNetwork*`)
- **멈춤·끝·기록 올리기**(11/16, 계획 0037, Figma D-17·D-18·D-19·D-22): 달리는 동안 맵 윗줄 오른쪽 버튼이 멈춤 모양(`map-round-btn--pause`) → `RunEndView`(`RunEnd.uxml/uss`, 맵 화면 안의 층)
  - D-17 일시정지(거리·시간, 종료하기·계속 달리기) → D-18 종료 확인 → D-22 인증 안내(계기판 촬영하기·촬영 없이 마무리). 목표에 처음 닿으면 D-19(계속·마무리하기, 달리기는 안 멈춤). 패널이 뜨면 윗줄 숨김. Esc: 달리는 중 → D-17, D-18 → D-17, D-17·D-19 닫기, D-22는 버튼으로만
  - `RunSession`: 일시정지면 `RunLink.Moving` 꺼짐(아바타·남의 화면 멈춤), "계속"은 아바타가 1 km/h 이상이 되면(걸음 다시 잡힘) 시간이 다시 흐름. 시간은 달린 시간만, 시계열은 달린 시간 1초마다(일시정지 구간 빼고 이어 붙임)
  - `RunRecordUploader`: 1분 묶음 `PUT samples`, 끝나면 남은 묶음 + `POST finish`(runId가 없으면 시작부터). 끝내 못 보냈거나 로그인 만료·429면 `PendingRunStore`(앱 데이터 `pending-runs.json`, 계정별)에 남기고 홈(`HomeScreen.OnShow`)에서 다시 보냄. D-22 "계기판 촬영하기"는 상세가 `MapScreen.FinishedRunId`로 인증 화면(지환 E-02)을 열 자리(지금은 임시 안내창)
  - 에디터에서 서버 주소를 잠깐 바꿀 땐 EditorPrefs뿐 아니라 `ApiConfig.BaseUrl`도(에디터 켤 때 한 번 읽음). UXML 주석에 `--`를 쓰면 XML 오류로 화면 전체가 안 불림
- **러닝 중 측정 예외**(11/17, 계획 0039, Figma D-15·I-03·I-12): `MapScreen`이 0.2초마다 `RunMeasureWatch`에 넘김 → D-15 측정 중단(폰 센서 끊김, 데이터가 다시 오면 저절로 닫힘, 다시 측정 = 센서 껐다 켬, 시간은 흐름), 에어팟만 끊기면 HUD 알림, I-03 띠(`AvatarSpeed.Unsteady` → `RunLink.SpeedUnsteady`: 25 km/h 넘음·5 km/h 넘는 튐 2초 미만이면 직전 속도), I-12 배터리·발열(`Native.Device`: 발열 Swift `device.thermal`, 배터리 Unity, 달리기마다 한 번, 품질 낮추기 = `RunLink.LowerQuality` → `ScrunQuality.LowerOneStep`). 기록은 `RunEventLog`(개발 빌드 `Documents/run-log/measure-events.csv`). 에디터는 Fake Native 창 "속도 센서"·"폰 상태"로
- **계기판 인증**(11/17, 계획 0038, Figma E-02·E-04–E-10·I-06): D-22 "계기판 촬영하기" → `CourseDetailScreen.ReturnFromMap` → `VerifyScreen`(`Verify.uxml/uss`, 세로 화면, 단계마다 한 칸). 단계 판단은 `Run/VerifyFlow`(EditMode `VerifyFlowTests`). 에디터에서 달리기 없이 보려면 Play 상관없이 메뉴 Scrun → 개발 → 계기판 인증 화면 열기(`VerifyDevMenu`, 로컬 서버에 짧은 끝난 기록을 만들고 엶, 결과는 Fake Native "서버 가짜 OCR"). **읽은 값 확인 E-05b**(11/18, 계획 0045): 서버가 `CONFIRM_REQUIRED`면 `VerifyStep.ReadConfirm` — 사진 + 읽은 값, 맞아요 → 판정, 틀렸어요 → 바로 카메라. 사진은 확인까지 들고 있음. **개발 빌드 사진 남기기**(11/27, 계획 0085): 아이폰 개발 빌드만 보내기마다 서버로 간 사진 그대로 + `meta.json`(센서 값·서버 답·맞아요/틀렸어요)을 `Documents/verify-photos/<UTC>_<기록 ID 앞 8자>/`에(`Run/VerifyPhotoLog`, 출시 빌드·에디터는 안 남김, 저장 실패해도 인증은 계속). 꺼내기·채점은 `speedlab/ocr/README.md` "앱이 보낸 인증 사진으로 채점"
  - E-02 안내 → `Native.Camera.ShootAsync`(E-03은 Swift, ADR-0011, 브래킷 3장) → E-04 사진 확인(읽은 값은 안 보임) → E-05 → 서버 답으로 E-06 인증 완료·E-07 못 읽음·E-08 오차 초과·E-09 읽을 수 없는 계기판(다시 찍기가 남으면 "다시 촬영 (남은 N번)"·"미인증으로 저장", 다 쓰면 "확인")·E-10 시간 초과·I-06 카메라 권한
  - 사진은 `VerifyPhotos`가 긴 변 2048로 줄여 `RunsApi.VerifyPhotoAsync`(multipart `photos`, `MultipartBody`, 60초). 보내거나 화면을 떠나면 `Native.Camera.Discard`. 미인증 저장은 `SaveUnverifiedAsync`(SKIPPED·TIMEOUT·RETAKE_GIVEN_UP)
  - 남은 시간(E-07·08·09)은 서버 `retakeDeadline`, 0.5초마다 다시 그리고 지나면 E-10. E-02에서 뒤로는 화면 안 확인("인증하지 않고 나갈까요?")
  - 에디터: Fake Native 창 "서버 가짜 OCR"로 결과를 고르고, 로컬 서버는 `.env`에 `OCR_ENGINE=fake`
- **친구 탭**(11/18, 계획 0044, Figma G-01–G-11 608:1675 등): 아래 탭 "친구" = `FriendsScreen`(G-01 지금 달리는 친구 + 친구 피드, G-02 달리는 친구 없음, 0명이면 G-04). 보일 때마다 친구 목록·달리는 친구·피드 첫 쪽을 한꺼번에 받고, 보이는 동안 달리는 친구만 15초마다 조용히, 맨 위에서 아래로 70 끌어 놓으면 새로고침(`PullToRefresh`), 피드는 "더 보기"(커서 20개씩)
  - "+"·"친구 추가하기" → `FriendAddScreen`(G-05 내 코드 복사·공유 / 칸을 누르면 G-06, 오류는 칸 아래 G-08 케이스별 문구 `FriendText.AddError`) → `FriendAddedScreen`(G-07, "친구 보기"·뒤로 = 친구 탭 첫 화면). 코드는 앱이 먼저 정리(`FriendText.NormalizeCode`: 대소문자·공백·하이픈 무시, 공유 문구를 통째로 붙여 넣으면 8글자 코드만 고름)하고 모양이 아니면 서버에 안 보냄(서버의 틀린 코드 횟수를 오타로 쓰지 않게)
  - 줄·카드를 누르면 `FriendProfileScreen`(G-09, 프로필과 달리는 친구를 같이 받아 달리는 중일 때만 "같이 달리기", 더보기 → G-11), "관리" → `FriendManageScreen`(G-10 "친구 N/50명", 줄 오른쪽 삭제 또는 왼쪽으로 60 밀기 → G-11). 조각·시트는 `FriendParts`(머리·칩·줄·피드 카드·기록 줄·아래 시트), 모양 `Friends.uss`
  - "같이 달리기"(G-03 시트, 끝 문장 "친구 근처에서 시작해요.") → `CourseDetailScreen(courseId, enterOnLoad: true, together: 친구)`: 상세를 불러오면 바로 "맵 입장"(모션 권한·보정 안내는 평소 흐름). 친구는 다음 맵 한 번만 가져감(X로 나오면 비워지고, 보정 안내를 거쳐 다시 들어갈 때만 이어 감)
  - **친구 뒤에서 시작**(11/18, 계획 0047, BL-29): `MapScreen`이 `POST /friends/{id}/run-together`로 입장(친구가 그새 끝냄 `FRIEND_NOT_RUNNING`·친구가 아님 `USER_NOT_FOUND`이면 그 코스로 일반 입장하고 달리기를 시작할 때 HUD 안내). 응답 `NearFriend{UserId, BehindM}`을 들고 있다가 **3·2·1이 끝날 때**(`OnReadyStarted` → `PlaceNearFriend`) 실시간 방의 친구 지금 위치 `BehindM` 뒤를 `NearFriendStart.Target`으로 구해 `RunLink.TeleportPlayer`(섬 `AppRunBridge`가 넣는 통로: `RunnerController.Teleport` + `FollowCamera.Snap` + `ReportPlayer`)로 옮김 → HUD "OO 님 바로 뒤에서 시작해요". 방에 친구가 없으면 "OO 님이 러닝을 마쳐서 혼자 시작해요". 방에 안 붙었거나 섬 코스 길이를 모르면 아무것도 안 함(친구가 있는지 모름). 로그 `[같이 달리기] 4565m → 친구 15.0m 뒤 4645m`. 문구는 Figma D-20·D-21 확인 전 임시(`FriendText`)
  - 에디터 확인(11/18, 계획 0047): `fake_runner --kakao k_911 --kmh 10` + 8002 서버, 에디터에서 G-03과 같은 `CourseDetailScreen`을 띄워 설정 버튼을 차례로 → 섬이 열릴 때 나 3770m·친구 4032m(이미 260m 앞) → 3·2·1 끝 순간 친구와 15.5m, HUD 안내 확인
  - 내 코드 공유는 `Native.Share`(`IShare`: 복사는 Unity 클립보드, 공유는 Swift `ScrunShare.swift` `app.share` = `UIActivityViewController`, 에디터는 복사만). 러너 카드(D-12) "친구" 배지는 `FriendDirectory`(친구 탭·관리가 목록을 받을 때와 맵 입장 때 채움, 로그아웃이면 비움)
  - 프로필 그림이 없어(BL-33) 머리는 닉네임 첫 글자. Figma와 다르게 한 것(상준 확인): 피드 카드 어두운 칸에 코스 이름, 기록이 없는 친구 "아직 러닝 기록이 없어요", 오류·복사·공유 문구 임시
  - 에디터 확인(11/18): 이 브랜치 서버를 8002에 띄우고 `ApiConfig.BaseUrl`·EditorPrefs를 잠깐 8002로 → 가짜 친구 둘(`k_911`·`k_912`, 기록은 DB에 바로)이 내 코드로 추가 + `fake_runner --kakao k_911`(이번 달리기 거리 `run`도 보냄) → G-01·G-03·G-09·G-10·G-11·G-08(없는 코드·이미 친구)·G-07 화면과 "같이 달리기" → 맵 입장·실시간 연결까지 Figma와 맞춤. 끌어 새로고침·밀어 삭제는 손가락이 필요해 아이폰에서
- **마이 탭**(11/18, 계획 0049, Figma H-01·H-04·H-09·H-10·H-11 610:1894 등): 아래 탭 "마이" = `MyScreen`(H-01 닉네임·Lv·인증 마크·다음 레벨까지, 누적 거리·인증·레벨 세 칸, 메뉴). 보일 때마다 `/users/me`·`/progress`·`/calibration`을 같이 받음(처음만 로딩 덮개). 프로필 카드 → `ProfileEditScreen`(H-11, 바꾼 칸만 `PATCH /users/me`, 닉네임 확인은 가입과 같은 `NicknameField`), "러닝복 · 임팩트" → `LevelScreen`(H-04 Lv.1–6 세트 표, 세트 이름·시작 거리는 `MyText`(서버 `GROWTH_LEVEL_M`과 같게)), "속도 재보정" → `RecalibrateScreen`(H-09 마지막 보정·보정 속도 → 보정 흐름), "설정" → `SettingsScreen`(H-10 피드 공개 스위치 `PATCH /users/me/settings`(받기 전엔 잠김)·이어폰 지금 상태(보이는 동안 구독)·카카오·사진 보관 안내·약관 시트·로그아웃 확인 → `AppRoot.GoToLogin`). 줄·스위치·"준비 중" 시트는 `MyParts`, 모양 `My.uss`(시트는 Friends.uss)
- **주간 목표**(11/18, 계획 0054, BL-30, Figma H-07 610:2409·H-08 610:2485): 마이 탭 "주간 목표" → `WeeklyGoalStatusScreen`(H-07, `GET /users/me/weekly-goal`): 이번 주 N / M회 카드(목표 수만큼 동그라미, 채운 만큼 라임 ✓, 바꾼 목표가 다음 주기부터면 "다음 주부터 주 N회"), 최근 8주 막대(지난 주기 최대 7 + 이번, 높이 = 횟수/그때 목표, 달성 파랑·미달성 연한 파랑·이번 라임), "목표 변경" → H-08 시트(−/+·1–7 칩·저장 = `PUT`, 응답이 GET과 같아 그대로 다시 그림). 목표가 없으면 빈 카드 + "목표 정하기"(같은 시트, 저장하면 오늘부터). 집계(설정한 날부터 7일·인증 완료 + 5분)는 서버, 글자·계산은 순수 `Run/WeeklyGoalText.cs`, 모양 `WeeklyStatus.uss`(시트는 `FriendParts.Sheet`). 온보딩 A-16(`WeeklyGoalScreen`)도 이제 진짜로 저장
  - 아직 없는 기능(계획 0049 정할 것 1 나): 인증 마크 H-06·임팩트·알림 두 줄·공동 맵 인증 마크는 메뉴·잠긴 스위치는 보이고 누르면 "준비 중" 시트. 생기면 그 줄만 연결
  - **계정 삭제**(11/19, 계획 0058, BL-48): H-10 "계정 삭제" → 확인 시트 한 번(지워지는 것·카카오 연결도 끊김, Figma에 없어 G-11 모양, 글자 `MyText.Delete*`) → `Api.Users.DeleteMeAsync`(서버가 어드민 키로 카카오 연결을 끊은 뒤 `users` 줄 삭제 → CASCADE). 성공하면 `AccountCleanup.Forget`(그 계정의 못 보낸 기록·진행 기록, 주인 없는 옛 기록) → `AppRoot.GoToLogin("계정을 삭제했어요.")`. 카카오가 안 되면 503 안내창 다시 시도. 지운 뒤 응답만 못 받고 다시 보내면 401 → 지워진 것으로 보고 같은 마무리(그동안 "다시 로그인하세요"는 안 띄움). 카카오 쪽에서 끊으면 서버 웹훅 `/v1/auth/kakao/unlink`가 지움(앱이 켜져 있으면 다음 요청에서 로그인 화면). 확인(11/19 에디터 Play, 8002 서버·버릴 시험 계정): 시트 → 삭제 → 로그인 화면 안내, 서버에서 옛 토큰·리프레시 401, 같은 카카오로 다시 오면 새 가입
  - 개발 빌드 "네이티브 점검" 버튼은 설정 맨 아래(예전 마이 자리 `PlaceholderScreen`에서 옮김). 문구 임시: 준비 중·Lv.6 뒤 "러닝복을 모두 모았어요"·재보정 안내(Figma H-11 "재보정하면 속도 추정이 더 정확해져요"는 키·몸무게를 안 쓰는 지금은 사실이 아니라 H-09 문구로, 상준 확인)
  - 에디터 확인(11/18): 8001 로컬 서버로 H-01·H-04·H-09·H-10·H-11 캡처, 피드 공개 끄기·켜기 → PATCH, 닉네임 바꾸기 → 저장 → 마이에 새 이름, 로그아웃 → 204 → 로그인 화면, 다시 보정하기 → A-11. 에디터 계정 닉네임을 "에디터러너"로 바꿈(예전 테스트 욕설)
- **아래 탭 바**(11/10, UI Kit Tab Bar): 아이콘 24 + 글자 12, 홈·친구·기록·마이 순서, 고른 탭은 파란 아이콘(`tab-*-on.svg`)·굵은 글자. 탭 버튼 이름(`tab-home` 등)은 그대로라 `Navigator`는 안 바뀜
- 패키지: Test Framework 1.8.0, Newtonsoft Json 3.2.2(서버 JSON, ApiClient에서 씀)를 manifest에 직접 적음(원래 다른 패키지를 따라 들어와 있던 버전)

## 우주 루프 맵 `SpaceLoop` (11/21, 계획 0063, ADR-0013 제안)
- 장면 `Scenes/SpaceLoop.unity`: 3km 루프 하나, 5구간 x 600m(구름 위 기지, 화성 협곡, 밤 숲 호수, 얼음 위성, 달 기지). 러너는 팀 `RunnerController`·`SplineTrack`·`FollowCamera` 그대로, 속도는 `FakeSpeedSource`(↑/↓ ±0.5 km/h, Space 멈춤) → 진짜 센서는 `SetSpeedSource`
- 구간 하늘·조명·안개는 `SpaceLoopAtmosphere`가 내 러너 거리로 경계 100m에서 섞고, `SpaceLoopStreamer`가 지금 구간 ± 150m만 켠다. 1–5 = 구간 이동, [ ] = ±100m(`SpaceLoopDevKeys`)
- 아바타는 새 아바타 + 걷기 5·달리기 9(`Scripts/AvatarGaitDriver`, 6.2 km/h 위 달리기·5.4 km/h 아래 걷기). 섬 Y Bot은 `RunnerAnimator` 그대로 — 둘 다 러너 속도만 읽어서 앱 코드는 어느 쪽인지 모름
  - **동작 v15(11/27, 계획 0083)**: 달리기 `avatar_lowpoly_run_v15_k06–k20`(6–9 조깅 → 10 힘껏 → 14 질주 → 17·20 더 세게, 속도마다 이어지게 커짐: 걸음 160 → 232/분, 출렁임 7 → 26cm, 팔·허벅지·앞 기울기), 걷기 `avatar_lowpoly_walk_v15_k20–k60`(Mixamo 걷기 대신 새로, 진자 출렁임·팔 굽혀 흔들기, 5–6 km/h 파워워킹). 보폭은 실제 속도 × 1.4로 보이게(디딘 발이 바닥보다 빨리 밀리는 것을 받아들임), 뒤 카메라에서 보이게 좌우 움직임 크게. 컨트롤러 `Experiments/AvatarGait/AvatarGait_NewAvatarV5Fix`의 Walk·Run 상태는 **Foot IK** 켬(골반 좌우 기울기가 커서 Humanoid 변환 때 한 발이 3.5cm 뜨던 것). 클립 반복 구간 끝은 마지막 장면(첫 장면과 같은 자세)까지
  - **세계 속도 배율**(11/27, 계획 0083 1-15, 지금 1 = 꺼짐): `Track.WorldScale`. 러너 `Distance`는 실제 거리(기록·인증·고스트·서버), 몸·카메라·구간·하늘은 `RunnerController.TrackDistance` = 실제 거리 × 배율. 앱·서버·같이 달리기는 실제 거리와 `Track.RunLapLength`(맵 한 바퀴 ÷ 배율)로 주고받으므로 배율을 켜면 서버 코스 길이도 그 값이어야 함. 맵에 박힌 자리(구간 바로가기)로 옮길 때는 `TeleportTrack`
  - **촘촘한 속도 단서**(11/27): `Scripts/SpaceLoopSpeedCues`(`SpaceLoopTrack`에 붙음)가 실행할 때 길 가장자리 LED 마디(1m마다)·경계봉(2m마다)을 100m 덩어리 메쉬로 만듦. 원래 맵 간격(LED 6m·기둥 3.6m)이면 14 km/h에서 1초에 기둥 하나쯤만 지나감
- **앱에서 열기(11/21, 계획 0066)**: 서버 코스 `crs_space_loop`(3,000 m)를 고르면 `MapLaunch.SceneOf`가 `SpaceLoop`을, 그 밖 코스는 `Island01`을 겹쳐 연다. 장면 파일은 안 고치고 불러올 때 `SpaceLoopAppSetup`이 붙임: 러너에 플레이어 표식, 다른 사람·고스트 몸 원본(플레이어 러너 복제, 고스트는 `App/Resources/RunnerGhost.mat` 반투명), `ScrunQuality`, 개발 키·키보드 속도·아바타 상태 글자 끄기. `AppRunBridge`·`MapLaunchApplier`는 `RouteTrack` 대신 `Track` 공통(경로 고르기는 섬만). 다른 사람 셔츠 색 칠하기는 Y Bot만(새 아바타는 색표 그림 하나라 이름표 색만). 저사양 단계에서는 호수 반사 카메라를 끔
- 러닝복 6세트(11/21, 계획 0067): 아바타 v10 + `AvatarOutfit`(레벨 1–6 → `Outfit_L*` 하나만 켬, 재질 하나). 우주 맵 개발 키 O로 단계 바꾸기, 확인 장면 `Experiments/AvatarGait/OutfitLineup.unity`. 앱에서는 `AppRunBridge`가 입힘: 내 몸·고스트 = `RunLink.MyOutfitStage`(맵 입장 때 받음, 달리기 전에 못 받으면 Lv.1), 다른 러너 = `RemoteRunner.Level`, 러닝 중엔 안 바꿈. 몸 렌더러를 한꺼번에 켜는 코드를 새로 쓰면 그 뒤에 `AvatarOutfit.SetLevel`로 한 벌만 남길 것
- 큰 파일(메쉬두 키트·구간 메시 147MB)은 `python unity/tools/spaceloop_fetch.py`로 받는다(README "처음 받았을 때" 3번)
- 작업 기록·측정(맥 에디터): `docs/unity/space_loop.md`. 아이폰 실측은 아직 0회

## 남은 큰 것 (11/06 기준)
- 손그림 텍스처 에셋(땅·바위·건물), 실제 캐릭터(자주 뛰면 탄탄·안 뛰면 둥근 체형 변화가 가능해야 함, 지금은 Mixamo Y Bot 임시), 0에서 3 km/h·20 km/h 발 미끄러짐, 디버그 HUD 교체, 60fps·발열 측정, 앱 화면 흐름(UI Toolkit), 빌드 대상 iOS로 전환(ADR-0007)
- 맵: 11/05엔 크게 다시 만들기로 했으나, 11/07 민재 결정으로 새 블록아웃은 하지 않고 기존 섬 맵(Island01, 도로망·코스 4개)을 그대로 쓴다. 이건 임시이고, 맵·아바타 컨셉아트가 정해지면 에셋을 만들어(또는 구매) 새 맵(BL-43 3km 루프)·새 아바타(BL-42)를 새로 만든다(11/07 민재, 노션 기능 "새 맵·아바타")
