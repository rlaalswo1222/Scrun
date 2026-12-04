# 스크런 (Scrun) — Claude 작업 안내

폰(러닝머신 계기판에 올려놓기) + 무선 이어폰 센서만으로 러닝머신 속도를 추정하고, 그 속도로 아바타가 가상 섬 코스를 달리며 여러 명이 함께 달리는 앱. 캡스톤 팀 3명(고상준, 김민재, 김지환)이 각자 Claude와 함께 개발한다.

## 작업 규칙
- 답변은 항상 **한국어**. 범위는 "5에서 10분", "5–10분"처럼 쓰고 물결표(~)는 쓰지 않는다(채팅에서 취소선으로 보임)
- 기준은 **실제 스토어에 출시해도 될 완성도**. "캡스톤 수준엔 충분", "데모엔 문제없다"처럼 기준을 낮추지 않는다. 한계는 피하는 법이 아니라 해결하는 법으로 제시
- 흐름: **계획 → 사용자 검토 → 구현 → 리뷰**. 기능·실험마다 `docs/plans/NNNN-이름.md` 1쪽(급하면 5줄) → 사용자 승인 → 구현 → `/code-review` → 문서 갱신
- **문서화하면서 개발한다.** 일이 끝나면 (1) 결론·실측·바뀐 동작은 그 영역의 공용 문서에(속도 `docs/speed/README.md`, Unity `docs/unity/unity_map.md`, 기획 `docs/product/`), (2) 계획 문서의 상태(승인·구현·완료·실패)를, (3) 자기 `handoff/<git user.name>.md`에 지금 하던 일·다음 할 일을 적는다. 개인 인수인계에만 쓰고 끝내지 않는다
- 기술 선택: 생소한 기술은 설명(로컬 HTML·그림)과 학습 자료를 먼저 주고 사용자가 이해한 뒤 고른다 → `docs/adr/`에 기록(템플릿 `0000-template.md`). 이미 정한 ADR과 다른 방향을 제안할 땐 그 ADR을 먼저 읽고 근거를 댄다
- 가설은 "가설"이라고 표시한다. 근거 연구를 말할 땐 실제로 찾아서 출처를 단다
- 실험 전에 조건을 확인한다(사람이 벨트 위인지 옆 발판인지, 속도 순서, 버튼 누를 사람). 실험 기록은 원본까지 `data/`에 남기고, 사람·키·몸무게·러닝머신 기종·폰 위치를 메모한다
- 보여줄 HTML은 로컬 파일로 준다(claude.ai 아티팩트 링크가 안 열리는 환경이 있음)
- 세션이 끝나면 `docs/log/retro.md`에 5줄 회고(잘된 것 / 잘못된 것 / 배운 것 / 규칙으로 올릴 것)

## 보고서·발표 자료 (교수님·멘토)
- 지어낸 수치, 실제로 없는 앱 흐름, 실측하지 않은 성능을 쓰지 않는다. 계획·목표 수치도 지어내지 않는다. 쓸 수 있는 수치는 `docs/speed/README.md`의 실측값뿐(계기판 OCR 실측은 `docs/product/console_ocr.md`, 학습에 안 쓴 실사진 점수만). 공개 데이터 재분석은 출처를 달고 우리 실측과 구분
- 앱 화면 흐름(유저플로우)은 참고용이라 보고서에 넣지 않는다. PDR, Kinomap/RunSocial, "Zwift 분석" 표현 금지(유사 서비스로만)
- 팀원 수정본과 합칠 때는 양쪽 수정 사항을 모두 반영한다
- HWP는 한컴 없이 `docs/hwp/` 스크립트(hwplib·dump·fix)로 고친다. 채팅에서 복사하면 검은 음영·형광펜·별표가 딸려 오니 "텍스트만 붙여넣기(Ctrl+Shift+V)" 안내

## 이미 정한 방향 (바꾸려면 ADR부터)
- 속도 추정: 폰은 계기판에 **그냥 올려놓은** 상태, 사용자 입력 없음. 마이크·FTMS·반자동 입력·버튼 감지 제외, 매번 보정은 최후의 수단 (ADR-0004, 0005, 0006)
- 출시 대상: **아이폰 + 에어팟 먼저**(ADR-0007). Unity를 iOS로 빌드, 센서·속도 계산은 Swift 플러그인. 안드로이드 S22는 실험용
- 3D: Unity 하나로(ADR-0001). 맵은 창작한 **우주 루프**(3km, 5구간, ADR-0013), 달리는 길은 평지(경사 안내 없음). 실제 장소·서울 S-Map·실사 영상 코스는 제외
- 메인 캐릭터: 팀이 직접 만든 흰 모자·흰 티 캐릭터(Figma A-01 스플래시 "Character / run", 앱 `App/UI/Images/CharacterRun.png`). 앱 아바타는 팀이 만든 로우폴리 아바타 v10(러닝복 6단계, 계획 0067)·상준 v15 동작으로 우주 루프 맵(SpaceLoop)에 들어가 있음. **맵은 우주 루프 하나만(12/04 민재)**: 서버는 섬 코스 4개를 숨기고 앱은 빌드에서 Island01을 뺌(파일은 남김, 계획 0097·ADR-0013)
- 일정(11/19 민재): 목표는 **캡디 최종 발표 12/11**. 스토어 출시(Apple Developer 가입·TestFlight·심사)는 **종강(12/21) 뒤**. 3D·캐릭터 **에셋은 사지 않음**(재료비 에셋 구매 안 함) → 새 맵·아바타·러닝복은 팀이 만들거나 무료 에셋으로. AI 3D 생성은 재료비로 산 **Higgsfield Ultra**(11/20 민재)로 만들어 팀이 다듬는다(쓰는 법은 시험 뒤 ADR)

## 역할 (11/07 민재 결정, 계획 0017, 팀 공유 필요)
- **기능 단위로 끝까지**: 한 사람이 한 기능의 화면(UXML·동작), 서버 API(지금은 예시 응답만 주는 API를 DB와 연결), 연결까지 맡는다. 담당·스프린트는 노션 SCRUN > 개발 계획(기능 보드·작업 표)
- **김민재**: 풀스택 + 리드. 앱 뼈대, 속도 플러그인 → 아바타, 로그인·온보딩, 보정·달리기 화면, 실시간 공동 맵·봇, 친구, 서버 공통(DB·인증·배포), 모든 PR 리뷰
- **김지환**: 풀스택 + 3D·데이터. 기존 섬 맵(Island01)·아이폰 성능, 코스 선택, 러닝 설정, 계기판 촬영·OCR·인증, 결과·기록, 고스트, 목표·홈·마이, 헬스장 실험
- **고상준**: PM + UI. 백로그·PRD·와이어프레임, Figma, **UI Kit·공통 스타일(USS)**(각 화면 UXML은 기능 담당이 키트로 만들고 상준이 모양을 다듬음), 맵 방향·코스 기획·에셋 고르기, 문구·개인정보처리방침·테스트

## 팀 작업 (git·GitHub `rlaalswo1222/Scrun`, 공개 저장소)
- 브랜치: `develop`에서 `feat/...`(또는 `fix/...`, `docs/...`)를 따서 작업하고 `develop`으로 PR. `main`·`develop`에 직접 커밋하지 않는다. `develop` → `main`은 발표·출시 때만 (`docs/git_convention.md`)
- 커밋은 `docs/git_convention.md` 규칙(`유형: 제목`, 한글, 한 커밋 한 문제). 커밋·푸시·PR은 사용자가 요청할 때만
- 작업 시작 전에 `develop`에서 `git pull`. 새 계획 번호는 pull한 뒤 마지막 번호 + 1 (동시에 만들면 겹침)
- 남의 `handoff/` 파일은 고치지 않는다
- 팀 전체가 지킬 규칙·결정은 개인 Claude 메모리가 아니라 이 파일이나 `docs/adr/`에 적는다(메모리는 그 사람 컴퓨터에만 있음)
- 공개 저장소라 비밀(키·토큰·인증서)과 다른 사람의 개인정보는 올리지 않는다

## 문서 지도 — 하는 일에 맞는 것만 읽기
| 하는 일 | 먼저 읽을 것 |
|---|---|
| 이어서 작업 | `handoff/<git user.name>.md` (그 사람의 지금 하던 일. `git config user.name`으로 확인, 남의 파일은 고치지 않음) |
| 속도 추정·센서·SpeedLab 앱 | `docs/speed/README.md` → 필요하면 `speedlab_20261028.md`, `speed_ideas.md` |
| Unity 본 앱(섬 맵·아바타·성능·앱 화면) | `docs/unity/unity_map.md`(끝에 Figma → UI Toolkit 옮기기·남은 큰 것), `unity/tools/README.md` |
| 화면·기능 기획 | **상준 공개 노션 사이트가 항상 최신 원본**(PRD·백로그·유스케이스, [개발 백로그](https://heavenly-beak-116.notion.site/eb95382a0c1a4745a33d3bd3c2380600?v=7fe2ce1da4a04daf8d778a5db8ebd139)). 민재 노션의 기획 문서는 참고하지 않음(옛 사본). Figma 와이어프레임. 저장소 `docs/product/`는 옛 초안 |
| 서버 API | `docs/api/README.md`(공통 규칙·오류 코드), 노션 API 명세(목록·진행), 계획 0014 |
| 기술 결정 이유 | `docs/adr/` (0001 Unity 통일, 0002 FastAPI, 0003 MCP 커뮤니티판, 0004 달릴 때 속도 추정, 0005 안내형 보정, 0006 속도 추정 제약, 0007 아이폰 우선, 0008 서버 올리는 곳(오라클), 0009 iOS 네이티브 브리지, 0010 실시간은 FastAPI WebSocket, 0011 계기판 촬영 화면은 Swift, 0012 계기판 숫자 읽기 엔진(YOLOX 먼저), 0014 부하 테스트는 k6, 0015 로깅·모니터링(Sentry·Prometheus·Loki·Grafana·UptimeRobot), 0016 계기판은 폰이 읽고 서버는 검증만) |
| 계획 중·승인된 작업 | `docs/plans/` |
| 교수님·멘토 문서, HWP | `docs/meeting/`, `docs/hwp/` |
| 유사 서비스·관련 연구 | `docs/research/` (Zwift 자료는 참고용, 보고서에 "Zwift 분석" 표현 금지. 관련 연구 정리 `treadmill_sensing_papers.md`) |
| 지난 기록 | `docs/log/` (정리 전 인수인계 전체본, 회고, 팀 논의 `team_discussions.md`) |
| Claude로 Figma·Unity 에디터·노션·HTML 다루기 | `docs/claude_howto.md` (Figma 파일 주소, 에디터 버튼 누르기·캡처, 노션 API 명세 올리기 등) |

## 코드 위치
- Unity 프로젝트 `unity/TestRun` (Unity 6.6 6000.6.7f1, URP, Android). 우리 코드는 `Assets/Scrun/`, 센서 플러그인 `Assets/Plugins/Android/`
- 속도 분석(Python) `speedlab/`, `analyze.py`, 실험 서버 `server.py`(FastAPI). Python은 `.venv\Scripts\python`
- 옛 프로토타입(참고용): `run3d/`, `maptest/`(Three.js), `ios/SpeedRecorder`

## 자주 쓰는 명령
- Unity 조작: 에디터에서 Window → MCP for Unity → Start Server. 도구가 안 보이면 Git Bash로 `unity/tools/` 스크립트(`ucs.sh` C# 실행, `umenu.sh` 메뉴, `ucon.sh` 콘솔)
- 섬 씬 다시 만들기: 메뉴 Scrun → Build Island Scene / 식생만: Rebuild Vegetation Meshes (fast)
- 아이폰 설치(개발 서명, 11/17 결정): 셋 다 Xcode → Settings → Accounts에 **팀 공용 Apple 계정**으로 로그인해 그 무료 개인 팀(TEAM07 Capstone)으로 서명, 번들 ID는 `com.scrun.app` 그대로(`ScrunLocal.json`의 `appleTeamId`에 그 팀 ID). 새 아이폰은 꽂은 채 한 번 빌드하면 팀에 등록됨. 무료 팀이라 7일마다 다시 설치. 2단계 인증 코드는 민재 폰으로 감. 개인 Apple ID 팀으로 서명하면 다른 팀원 폰에 안 깔림
- 속도 실험 앱: 메뉴 Scrun → Build SpeedLab APK → `unity/Builds/SpeedLab.apk`
- adb: `C:/Program Files/Unity/Hub/Editor/6000.6.7f1/Editor/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb.exe`. Git Bash에서 폰 경로는 `MSYS_NO_PATHCONV=1`, 그때 PC 쪽 경로는 Windows 형식(`C:\...`)
