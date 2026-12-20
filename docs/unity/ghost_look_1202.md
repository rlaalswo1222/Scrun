# 고스트 러너 모양 (12/02)

상준과 맵·아바타 세션이 함께 정했다. 고스트 달리기에서 내 지난 기록이 3D 몸으로 같이 달릴 때의 모양을 다룬다.

## 정한 것

**몸: G "우윳빛 유리"** (12/02 상준 "G로 가자")
- 셰이더는 `Shaders/ScrunGhostGlass.shader`(`Scrun/GhostGlass`)다.
- URP 조명 라이브러리(`UniversalFragmentPBR`)로 비춘다. 해·그림자·주변광·반사 하이라이트를 받는다.
- 우윳빛 반투명이다. 가운데 알파는 0.5이고, 가장자리로 갈수록 0.9까지 진해진다.
- 테두리는 얇고 또렷하다. 블룸 문턱 근처까지만 밝아서 번지지 않는다.
- 미리 곱한 알파(Blend One OneMinusSrcAlpha)를 쓴다. 그래서 투명해도 반사 하이라이트가 또렷하게 남는다.
- 깊이를 먼저 그려 팔다리·옷이 몸 뒤로 겹쳐 비치지 않게 한다. 한 덩어리로 보인다.
- 가까우면 사라진다. 카메라 5m 안에서 옅어지기 시작해 3m에서 완전히 사라진다.
  - 레이싱 게임 고스트처럼, 내 바로 뒤에 붙은 고스트가 화면을 가리지 않게 하려는 것이다.
  - 깊이도 그 안에서는 쓰지 않는다.
- 그림자를 드리우지 않는다.

**빛 발자국** (상준 "발자국은 괜찮다" → "진해서 다듬으면 좋겠어, 캐릭터에 맞게" → 반짝임과 비교한 뒤 "지금(발자국)이 나은 거 같다, 이걸로 올리자")
- 컴포넌트는 `Scripts/GhostLook.cs`, 셰이더는 `Shaders/ScrunGhostPrint.shader`(`Scrun/GhostPrint`)다.
- 발이 땅에 닿을 때마다 그 자리에 운동화 밑창 모양 빛을 남기고, 1.6초 동안 사라진다.
- 모양: 앞꿈치와 큰 뒤꿈치를 부드럽게 이은 둥근 밑창이다. 가운데 안쪽만 살짝 들어가고, 왼발·오른발은 거울(`_Side`)이다.
- 크기: 장면 러너 기본 자세에서 잰 밑창(0.197 x 0.282m)이다.
  - 앱 아바타가 달라도 발목→발가락 뼈 길이(기준 0.103m) 비율로 자동으로 맞춘다.
  - 폰에서 메쉬를 읽지 않는다.
- 방향: 발목→발가락 뼈 방향이다(발끝이 조금 벌어진 그대로).
- 빛: 고스트 유리와 같은 흰 하늘색이다. 속은 옅게(0.4), 가장자리 안쪽만 살짝 밝게(1.0), 밑창 줄무늬는 아주 옅게 둔다.
- 처음 안(진한 하늘색 타원 0.3 x 0.48m)은 너무 진하고 실제 발보다 1.5배 넘게 길었다.
  - 비교: `art/review_1202/ghost_print/compare_prints.png`
- 발은 휴머노이드 발 뼈 높이로 판단한다. 12개를 돌려 쓴다.
- 몸이 카메라 가까이에서 사라지는 거리(몸 재질 `_NearStart` 5m·`_NearEnd` 3m)에서는 발자국도 같이 옅어진다(12/10 민재 리뷰). 몸 없이 발자국만 찍히지 않게.

**반짝임** (시험했다가 뺐다, 기능만 남김)
- 셰이더는 `Scrun/GhostSparkle`다.
- 손·발·가슴 둘레에서 빛 알갱이가 생겨 발 뒤로 자취를 남긴다(파티클 시스템, 세계 기준).
- 상준 "발자국은 빼고 다른 효과, 내가 보낸 사진처럼"으로 만들었다.
- 발자국과 비교한 영상(`art/review_1202/ghost_sparkle/ghost_sparkle_1202.mp4`)을 보고 발자국으로 되돌렸다.
- 앱에 넣을 때 코드는 뺐다(12/10). 상준 첫 커밋 `13c4df3`의 `Experiments/GhostLook/GhostLook.cs`에 있다.

**색**: 앱의 "어제의 나" 이름표 밑줄(#66F2FF)과 같은 하늘색 계열이다.

## 시험했다가 뺀 것

모두 12/02 상준 피드백으로 뺐다.
- **납작한 반투명 하늘색**(지금 앱 `RunnerGhost.mat`, URP Lit 반투명): 팔다리·옷이 겹쳐 비친다.
- **빛나는 테두리·오르는 빛 띠·발끝 흐림**(`Scrun/Ghost`): "더 강하게, 고스트 러너로 알아볼 수 있게".
- **홀로그램 리플레이**: 주사선·지직임·빛 번짐 껍질(`Scrun/GhostAura`)·투사 원판을 넣은 안이다. "너무 번져서 별로", "바닥에 따라다니는 원은 과하다".
- **잔상**: 조금 전 자세를 남기는 안이다. 달리기 화면은 뒤에서 보므로 잔상이 몸에 겹쳐 두 겹으로 흔들려 보였다.
  - 코드는 앱에 넣을 때 뺐다(12/10, 첫 커밋 `13c4df3`에 있음).
- **서리 굴절**(`_GHOST_REFRACT`): 몸 뒤 배경이 흐릿하게 비친다.
  - 폰 URP 에셋의 Opaque Texture를 켜야 해서, 매 프레임 화면 복사 비용이 든다.
  - 우리 맵은 몸 뒤가 대부분 어두운 길이라 차이가 작았다.
  - 셰이더에 선택 기능으로 남겼다.

참고한 것
- Zwift HoloReplay: 지난 기록을 홀로그램 라이더로, 머리 위 아이콘, 나에게만 보임.
- 레이싱 게임 타임 트라이얼 고스트: 반투명, 부딪히지 않음, 카메라에 따라 숨김.
- 출처
  - [Zwift HoloReplay FAQ](https://support.zwift.com/en_us/holographic-replay-faq-BJq2ez4yj)
  - [Zwift Insider](https://zwiftinsider.com/holoreplay/)
  - [Giant Bomb Ghost Racer](https://giantbomb.com/wiki/Concepts/Ghost_Racer)

## 화면 잡힘 (실제 달리기 카메라, 숲 호수 1380m)

- 그림: `art/review_1202/ghost_frame/framing_grid.png`
  - 옆 줄 1.2·1.8·2.4m x 뒤 1.5m–앞 12m. 실제 거리이고, 맵 위에서는 세계 배율 2라 2배로 보인다.
- **뒤 1.5m**: 가까우면 사라지기 덕에 화면을 가리지 않는다. 이때 거리는 앱 위쪽 비교 배너가 알려 준다.
- **나란히–앞 4m**: 내 캐릭터 오른쪽에 또렷하다.
- **앞 7–12m**: 몸은 작아지지만 이름표로 찾는다.
- **지금 앱 줄 1.2m**: 굽은 구간에서 앞 4m쯤 고스트가 내 머리 뒤에 가려졌다(12/02 첫 시험).

## 앱에 들어간 모습 (12/10, PR #241)

1. 파일
   - 몸: `Shaders/ScrunGhostGlass.shader`, 재질 `App/Resources/RunnerGhost.mat`(셰이더만 `Scrun/GhostGlass`로 바꾸고 값은 G, .meta GUID 그대로)
   - 발자국: `Scripts/GhostLook.cs`, `Shaders/ScrunGhostPrint.shader`, 재질 `App/Resources/RunnerGhostPrint.mat`
   - 가까우면 사라지는 식(C#): `App/Run/GhostFade.cs`(셰이더 `NearKeep`과 같은 식, 바꾸면 둘 다)
   - `Scripts/AvatarGaitDriver.cs`의 `OnEnable`: 껐다 켜면 서 있기부터(선 채로 미끄러지던 것)
2. `SpaceLoopAppSetup.Prepare`가 고스트 몸을 만든 뒤 `GhostLook.Attach(setup.Ghost.gameObject, Resources.Load<Material>("RunnerGhostPrint"))`.
   - 꺼진 몸에 붙여도 된다. 처음 켜질 때 Start에서 만들고, 다시 켜질 때는 발자국을 비운다.
   - 한 프레임에 3m 넘게 뛰면(되감기·구간 이동 같은 순간이동) 스스로 비운다.
3. `AppRunBridge`: 몸 가운데(머리 높이의 반)가 반쯤 사라지는 거리(약 4m)부터 "어제의 나" 이름표를 숨긴다.

정한 것 (12/10 민재)
- 이름표: 몸과 같이 숨긴다(위 3).
- 고스트 옆 줄 `SpaceLoopAppSetup.GhostLane`: 1.2 그대로. 1.8로 넓힐지는 굽은 곳에서 다시 보고 정한다(다른 사람 줄은 −2.4–+2.4, 0.6 간격).
- 섬 코스 고스트(`Materials/Runner_Ghost.mat`): 섬은 빌드에서 빠져(계획 0097) 그대로 둔다.

## 확인 방법·기록

- 미리보기 촬영(공유 폴더 배치 `BoundaryTunnelBatch`, `BT_MODE`)
  - `ghostglass`: G·GR·H2 4장면 영상 프레임
  - `ghostframe`: 화면 잡힘
  - `ghostmats`: 재질 만들기
  - `printcheck`: 밑창 재기 + 발자국 비교
  - `sparkleclips`: 발자국·반짝임 비교 영상
- 영상
  - `art/review_1202/ghost_glass/ghost_glass_1202.mp4`
  - 지난 안: `ghost_fx2/ghost_holo_compare_1202.mp4`, `ghost_fx3/ghost_h2_1202.mp4`
- 아이폰 성능: 아래 "아이폰 실측". 아래 수치는 처음 발자국(진한 타원) 때다. 밑창 모양으로 다듬은 뒤는 셰이더 모양만 바뀌었고, 폰에서는 아직 보지 않았다. 측정 앱 SpaceLoopPerfProbe1201의 ④ 고스트 구간에서, 구간마다 1곳씩 끔·켬을 잰다.

## 아이폰 실측 (12/02, 아이폰 15, 앱 품질 Medium, 렌더 배율 1.0)

- 원본
  - `data/perf/spaceloop_iphone15_20261202_ghost_full.csv`: 전체 측정 + 고스트 구간
  - `data/perf/spaceloop_iphone15_20261202_ghost_only.csv`: 고스트만 다시
  - 화면: `art/review_1202/perf/iphone15_ghost2_forest.png`, `iphone15_ghost2_moon.png`
- 고스트를 켜도 5곳 모두 30.0fps, p95 33.3–33.5ms로 끔과 같았다.
- 늘어난 것
  - 그리기 호출: 몸 4 + 발자국 3–4로 7–8번
  - SetPass: 5번
  - 삼각형: 약 8–9천
  - CPU 메인 스레드: 거의 같다(±0.5ms)
- 조건: 고스트 구간은 앞 측정으로 폰이 "뜨거움"(발열 단계 2)이라, 상한을 60으로 풀어도 30fps로 묶인 채 쟀다.
  - 그래서 60fps에서의 여유와 GPU 시간 차이는 이 측정으로 말할 수 없다(GPU 시간은 클럭에 따라 흔들림).
  - 앱 설정(30fps)에서 프레임이 떨어지지 않는다는 것은 확인했다.
- 처음 잰 고스트는 달리지 않고 선 자세로 미끄러졌고, 발자국이 0개였다.
  - 원인: AvatarGaitDriver가 동작 상태를 따로 기억해서, 몸을 껐다 켜면 애니메이터만 서 있기로 돌아가고 전환이 안 일어났다.
  - 고침: `OnEnable`에서 서 있기부터 다시 시작한다. 다시 재 보니 고스트가 달리고, 1분에 발자국 115개를 찍었다.
  - 앱도 고스트·다른 사람 몸을 껐다 켜면 같은 일이 날 수 있어, 브랜치에 같이 옮겨야 한다.

- (12/10) 위 "앱에 넣는 법" 1–3을 브랜치 `feat/ghost-look`에 반영함: 셰이더 2개·GhostLook·재질 2개, `RunnerGhost.mat`은 `SL_RunnerGhost.mat`과 같은 값(이름·GUID 그대로), `SpaceLoopAppSetup.Prepare`에 `GhostLook.Attach` 한 줄. Unity 배치 컴파일 오류 0, 재생·아이폰 확인은 안 함
- (12/10 민재 리뷰 반영, PR #241)
  - `GhostLook`은 발자국만 남겨 `Scripts/GhostLook.cs`로, 발자국 재질은 `App/Resources/RunnerGhostPrint.mat`으로 옮겼다(GUID 그대로, 이름만 바꿈). 빛 번짐·발밑 원·잔상·반짝임 코드와 쓰지 않는 `SL_RunnerGhost.mat`(Resources라 빌드에 들어감)은 뺐다.
  - 발자국: 몸 재질의 가까우면 사라지기 값을 읽어 같은 거리에서 옅어진다. 한 프레임에 3m 넘게 뛰면 스스로 비운다(`/code-review` 반영).
  - 이름표: 몸 가운데(머리 높이의 반)가 반쯤 사라지는 거리(약 4m)부터 "어제의 나" 이름표도 숨긴다(`AppRunBridge`, 계산은 `App/Run/GhostFade.cs`, EditMode 테스트 있음).
  - `AvatarGaitDriver.OnEnable`: 상준 공유 폴더 안내에 있던 한 줄(껐다 켜면 서 있기부터)을 넣었다. 원래 PR에는 빠져 있었다.
  - 고스트 옆 줄 `GhostLane`은 1.2 그대로 두었다(바꾸려면 굽은 곳에서 다시 보고 정함). 섬 코스 고스트는 빌드에서 빠져 그대로.
