# 계획 0093: 아이폰 확인(12/04)에서 나온 고칠 것 6개

- 상태: **구현(에디터 확인·EditMode 628개 통과), 아이폰 확인 전**(12/04 민재 승인 "다 내가 하자, 계획대로")
- 담당: 민재가 전부(2·3·4·6은 기록 화면이라 지환 영역 → 바꾼 뒤 지환에게 알림, 2·3·6 모양은 상준에게 보여 줌)
- 출처: 계획 0091 끝 "아이폰 확인에서 나온 고칠 것"(맥 12/04, 아이폰 13 mini, develop `2fb5e26`, PR #187)
- 브랜치: `fix/iphone-check-1204` 하나, 문제마다 커밋 하나

## 원인과 고치는 법

| # | 문제 | 원인(코드에서 확인) | 고치는 법 |
|---|---|---|---|
| 1 | 켤 때마다 `InputUpdateType.None` 오류 | `ai.inference 2.6.1`이 `dt.app-ui 2.2.4`를 끌고 옴. App UI와 Input System 1.20.1이 둘 다 `SubsystemRegistration`에서 터치 상태를 만지는데 순서가 안 정해짐(**가설**, 맥이 패키지 코드를 읽고 판단, 폰에서 순서는 안 찍어 봄) | ① 먼저 아이폰 콘솔에 두 초기화 순서를 찍어 가설 확인 ② 맞으면 우리 쪽 `BeforeSceneLoad`에서 EnhancedTouch를 `Disable`→`Enable`로 다시 세움(콜백 두 번 안 붙는지 테스트) ③ 그 전에 App UI·Inference 새 판에 고친 게 있는지 릴리스 노트 확인, 있으면 올리는 쪽이 먼저 |
| 2 | 기록 상세 위 카드 단위가 "함께 달린 러너" 밑으로 겹침 | 미인증이면 `RunResultText.Unit` = "km · 센서 값"으로 길어지는데 `.rr-companions`가 `flex-shrink: 0`(`RunResult.uss`) | 숫자 옆엔 "km"만, "센서 값"은 숫자 아래 작은 줄로 나눔(좁은 화면에서도 안 겹침). 아이폰 mini 폭(375)과 SE에서 캡처 |
| 3 | 함께 달린 봇 머리가 모두 "페" | `FriendParts.Head(c.Nickname)`이 첫 글자만, 봇 닉네임은 다 "페이스 6:40" 꼴. `Companion.Kind == "BOT"`은 이미 옴 | 봇이면 다른 머리(페이스 숫자 "6:40"을 작게, 또는 봇 아이콘). 두 안을 그려 상준에게 고르게 함 |
| 4 | 18초 기록 그래프 끝 눈금이 "1분" | `RunResultText.GraphMinutes` = max(1, round(초/60))(프로토 규칙)인데 선은 실제 길이를 꽉 채움 → 축과 선이 어긋남 | 가로축 = 실제 길이(초). 2분 미만은 초 눈금, 그 이상은 분 눈금(간격은 칸이 5개 이하가 되게, 결과 참고). 눈금 자리는 실제 길이 비율. 테스트 18초·59초·61초·90초·10분 |
| 5 | 한글 줄바꿈이 단어 중간("않 / 아요") | 패널(`AppPanelSettings`)의 `textSettings`가 비어 기본값 → 한글을 글자 단위로 끊음. Unity 6 `TextSettings.lineBreakingRules.useModernHangulLineBreakingRules`(띄어쓰기에서 끊기)가 있음(에디터에서 확인) | ~~패널 글자 설정에서 한글 규칙 켜기~~ → 안 먹어서(결과 5) 단어 안 글자 사이에 WORD JOINER를 넣는 `KoreanLineBreak`로 바꿈. 긴 문구 화면(미인증 안내·보정·권한) 캡처로 전후 비교 |
| 6 | 그래프 카드에 "km/h"가 두 번 | 머리 "평균 4.9 · 최고 9.6 km/h" + 세로축 맨 위 `rr-graph-unit` | 세로축 위 "km/h"를 뺌(머리에 이미 있음). 상준 확인 |

## 판정
- 1: 아이폰 개발 빌드를 켜고 홈·기록 상세를 다녀도 콘솔에 빨간 오류 없음, 터치·스크롤 그대로
- 2–6: 에디터 1284×2778과 작은 폭(375)에서 전후 캡처, EditMode 테스트 통과(4는 새 테스트)
- 맥에서 한 번 더 아이폰 확인(계획 0091 확인 목록과 같이)

## 정할 것
- 3번 봇 머리 모양(상준), 2번 "센서 값" 줄 자리(상준)
- 1번에서 가설이 틀리면 원인부터 다시 찾고 이 표를 고침

## 결과(12/04, 에디터 Play 1284×2778)
- **1 켤 때 오류**: 맥의 가설이 맞음. 에디터에서 App UI 순서(`EnhancedTouchSupport.Enable()` → `Touch.InitializeGlobalTouchState()`) 뒤 터치스크린을 붙이면 아이폰과 같은 두 줄(`'InputUpdateType.None' is not a valid update mask` / `while executing 'InputSystem.onDeviceChange' callbacks`)이 그대로 나옴. Input System은 장치를 `BeforeSceneLoad` 첫 갱신에서 붙이므로 그 전 `AfterAssembliesLoaded`에 `EnhancedTouchRepair`가: 이미 켜져 있으면(순서가 맞은 실행) 그대로, 지워진 상태면 남은 세 연결(`onDeviceChange`·`onBeforeUpdate`·`onSettingsChange`)을 떼고 모바일이면 다시 켬. 테스트 `EnhancedTouchRepairTests`(같은 순서로 만들고 고친 뒤 터치스크린을 붙여 손가락이 한 벌만인지, 패키지를 올려 이름이 바뀌면 잡힘). 패키지 새 판 확인은 안 함(App UI는 `ai.inference`가 끌고 와서 따로 못 올림)
- **2 단위 겹침**: 숫자 옆엔 "km"만, 미인증이면 숫자 아래 작은 줄 "센서 값"(`RunResultText.UnitNote`, `.rr-dist-col`이 줄어듦)
- **3 봇 머리**: `Companion.Kind == "BOT"`이면 `FriendParts.BotHead` = 속도계 아이콘(`gauge-line.svg`, 브랜드 색) + 옅은 브랜드 바탕(`--brand-primary-subtle`). 계획엔 두 안(페이스 숫자 / 아이콘)을 그려 고르게 했는데 아이콘 한 안만 만듦 → 상준에게 보여 주고 숫자 안이 낫다면 다시
- **4 그래프 가로축**: `RunResultText.TimeTicks(초)` = 실제 길이 기준, 2분 미만은 5·10·15·30·60초 간격 초 눈금, 그 이상은 1·2·5·10·15·20·30·60분 간격(칸 5개 이하). 30초 기록 → 0·10·20·30초
- **5 한글 줄바꿈**: 계획의 "패널 글자 설정에서 한글 규칙 켜기"는 안 됨 → Unity 6.6 UI Toolkit 기본 생성기(Advanced)가 그 설정을 안 읽음(나란히 캡처로 확인). 앱 전체를 Standard 생성기로 바꾸면 규칙은 먹지만 우리 폰트로 글자가 하나도 안 그려짐(`DrawText` NullReferenceException), 그리는 글자만 바꾸는 `SetRenderedText`는 줄바꿈에 안 쓰임 → `KoreanLineBreak`: 단어 안 글자 사이에 U+2060(WORD JOINER)을 `.text`에 넣음(AppRoot 패널만, 글자가 바뀔 때 + 매 프레임 훑기 278개에 0.03 ms, 글자 입력 칸 제외, 띄어쓰기 없이 12글자보다 긴 덩어리(긴 닉네임 등)는 그대로 둬서 좁은 칸에서 넘치지 않고 줄이 바뀜). 기록 상세 안내 "반영되지 / 않아요"로 확인. 앱 코드는 라벨 글자를 비었는지만 봄(확인함)
- **6 단위 두 번**: 세로축 위 "km/h" 뺌(카드 머리에 있음)
- 커밋: 문제마다 하나(1, 5, 2, 3, 4, 6). `/code-review` 뒤 고친 것(보이지 않는 문자 이스케이프, 테스트가 에디터 터치 연결을 안 떼게, 입력 칸 판별 넓힘, 긴 덩어리 예외, 봇 머리 뼈대 합침·색 토큰)도 각 커밋에 넣음. EditMode 628개 통과
- 계획과 다르게 한 것: 1번 ①(아이폰 콘솔에 순서 찍기)은 에디터 재현으로 대신함, ③(App UI·Inference 새 판 확인)은 안 함. 2–6번 375 폭·SE 캡처는 아직(1284×2778만)
- 남은 것: 맥에서 아이폰 개발 빌드로 확인 — 1번 오류 없음·터치/스크롤/핀치 그대로(IL2CPP에서도 남은 연결이 떼어지는지는 손가락이 한 벌인지로 봄), 한글 줄바꿈(Pretendard에 U+2060 글자가 있어 네모가 안 뜨는지 포함), 기록 상세, 긴 닉네임 칸. 375 폭 캡처. 지환에게 2·3·4·6 알림, 상준에게 3 모양
