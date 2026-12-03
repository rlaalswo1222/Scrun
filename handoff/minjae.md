# 민재 인수인계 (2026-12-03, Windows)

민재(git `minjae`)의 개인 작업 메모: **지금 하던 일·다음 할 일만**. 새 채팅은 `CLAUDE.md`와 이 파일부터. 오래 열린 일·맥에서 확인할 것·팀원에게 전할 것·환경 메모(오라클·집 PC·노트북·맥)·속도 실험은 [`handoff/minjae_backlog.md`](minjae_backlog.md)(필요할 때만 읽기). 끝난 결론은 영역 문서(`docs/speed/README.md`, `docs/unity/unity_map.md`, `docs/api/`, `docs/perf/README.md`, `docs/adr/`, `docs/plans/`), Claude 작업 요령은 `docs/claude_howto.md`. 옛 전체본은 `docs/log/HANDOFF_minjae_*.md`. 팀원은 읽기만 하고 고치지 않는다

## 지금 (12/03)
- **새 세션은 여기부터: PR #180 리뷰·머지 기다림**(브랜치 `feat/proto-1203-common`, 계획 0091 PR 1 공통: 탭 바 밤 유리·같은 탭 다시 누르면 흔들림·맨 위로·하위 화면에서 탭 바 내려가기·친구 탭 LIVE 배지·`.ui-ng` 카드·토큰, 코드 커밋 4 + 문서 1). EditMode 613, 에디터 Play 확인, `/code-review` 반영(Ping 계속 돎·로그아웃 뒤 LIVE 숫자 남음·숨을 때 판이 덜컥 내려감·나타날 때 움직임 빠짐·연타 겹침·3차 글자색·빠진 토큰). **아이폰 확인 전**(맥: 홈 바 여백·하위 화면 들어가고 나올 때·가로 맵 전환·LIVE). 동작 자세히는 `docs/unity/unity_map.md` "탭 바 밤 유리(12/03" 줄
  - 다음: **PR 2 D 러닝 나머지**(HUD 빼고: D-01 목표 0.1km·길게 누르기, 뒤로·닫기 왼쪽 위·주 버튼 오른쪽 아래 고정, D-05·06·07 그림, D-08 고리 박동, D-09 숫자 애니메이션 + GO, 문구) → `develop` pull 뒤 새 브랜치. 그림은 Figma 원본
  - **Figma 연결 됨(12/03)**: Claude in Chrome(`/chrome`) + Figma 로그인 → `figma` 플러그인 API. 탭 아이콘 v2 원본은 `B · 홈` > B-01 `Game/Dock`(865:3712 세트)의 `icon` 레이어 — 레이어 이름이 `icon`이라 이름 검색에 안 걸림(`docs/claude_howto.md` Figma)
  - 에디터 확인 요령: Game 뷰 사용자 크기 "iPhone15 1179x2556", UI까지 찍으려면 `ScreenCapture.CaptureScreenshot` 두 번(카메라 캡처엔 UI 없음), 하위 화면 시험은 `Nav.Push(new FriendAddScreen())`. UXML 주석엔 `--` 금지, 밖에서 UXML·USS를 고치면 강제 다시 가져오기
- **계획 0091 앱 화면을 프로토타입 12/03판에 맞추기(승인, 계획 문서는 PR #180에)**: 프로토 https://scrun-prototype.vercel.app(12/03 다시 배포) 소스와 화면마다 대조한 차이 10개. 민재 결정(12/03): **HUD는 이번에 안 함** · A-06·H-11 **키·몸무게 빼고 서버는 선택으로** · 범위 **전부, 시연 순서대로** · **누적 합계는 서버 `GET /users/me/progress`에 추가** · 문구는 사실과 맞는 프로토 문구만 따르고 아닌 것은 표로 상준에게. PR 순서: 1 공통(#180) → 2 D 러닝 나머지(HUD 빼고) → 3 홈 + 코스·오류 → 4 결과·기록(서버 합계) → 5 마이·친구 → 6 로그인·온보딩(서버 키·몸무게 선택). 안 하는 것: 자동 일시정지·친구 푸시·임팩트 목록·배경 별·실사 영상 코스
  - 프로토 캡처 방법(임시 폴더라 사라질 수 있음): headless Chrome `https://scrun-prototype.vercel.app/?embed=1&screen=<화면>`, 창 393x852·배율 3. 소스는 `index.html`의 import를 따라 받고, 동적 화면은 `js/views/{home,run,verify,records,friends,my,errors}.js`를 따로 curl
- **12/03 머지**: **#177** 상준 우주 루프 꾸미기 땅에 붙이기·숨은 건물 자리 옮기기(리뷰 없이 머지했다가 민재가 짚음 → 뒤 리뷰) → **#178** 민재 고침(폰 빌드에 원래 벽 메쉬가 같이 실리던 것 `SpaceLoopWallCarve.originals` 뺌·`MarsWallTools.RestoreFromSource` 프리팹 원본에서, 크레바스 메쉬 읽기 끔 `m_IsReadable 0`). **develop = `6b17f5c`**. #178은 Unity 컴파일·벽 모양 확인 안 함 → 다음에 SpaceLoop 열어 콘솔·벽 한 번 보기. 상준에게 남긴 것(계획 0088 12/03 줄): 문서 안 쓴 작업, `space_loop_map_review_1201.md` 없음, 숨긴 물체, 5구간 LED 끔, 랜드마크 그림자
- **4차 멘토링 보고서**: `docs/meeting/20261202_멘토링보고서_4차.html`·`.pdf`(커밋 안 함, 교수님 절 합침, "발표 구성"·"계기판 사진 합치기" 문단 뺌 → 5쪽). **남은 고칠 것**: (1) 사용성 테스트 계획이 앞뒤 안 맞음(멘토 계획 "(A)/(B) 먼저 정하고") (2) 케이던스 거부 "조치"가 앱에 없음 (3) "원인" 표현 (4) 비정규화는 이미 있음(`user_progress.xp_m`·`verified_count`) (5) 시제: "헬스장 실측함"·"상용 AI API 비교 진행함"은 안 함. 문단을 빼서 짝 없는 결과 h3(발표·사진 합치기)와 도입 "발표는…장면부터 시작하도록 다시 짬", 멘토 계획 "품질을 올릴 때마다 아이폰에서 프레임을 측정함"(사실과 다름)도 고치기
- **실사 영상 파일 정리 = 민재 결정 기다림**: `run3d/` `o0EmQXATQQI.1080.mp4` 3.0 GB·`.local.mp4` 1.8 GB·`data/raw` 340 MB(gitignore, 실사 코스는 뺐음) → 지울지 외장으로 옮길지
- **에어팟 고개 상호작용 = 나중에(12/03 민재)**. 추천 후보: 뒤 보기, 아바타 머리 따라 돌리기, 인사(끄덕·흔들기). 임계값은 이미 있는 에어팟 기록으로 먼저 정함
- **작업 트리**: 본 `Capstone1`(브랜치 `feat/proto-1203-common` = #180, 상관없는 로컬 수정: `.claude/settings.json`, `SL_SpaceSky.mat`, QualitySettings, `Pretendard-ExtraBold.asset`, Space Loop Kit `.meta` 지움 등 → 커밋에 섞지 않기), `../Capstone1_handoff`(인수인계 PR용), `../Capstone1_speed`(`feat/ocr-app` 머지됨, 배치 모드 Library 있음). 에디터 상태: App 씬 열림, `Scrun.ApiBaseUrl` = `http://127.0.0.1:8001`
- 계획 번호: develop 마지막 0090(0088·0089는 두 개씩 있음), 0091은 위 프로토 맞추기(#180에 들어감). 로컬 `docs/plans/0088-forest-loop-map.md`(숲 루프 중단 기록, 커밋 안 함)는 커밋할 일 있으면 0092 이후로

## 다음
**1순위(12/03, 12/11 발표까지)**: ⓪ **계획 0091 프로토 맞추기**(PR 1 공통 #180 리뷰 → PR 2 D 러닝) ① **연속 비교 실험** — 기록은 #171로 됨 → 맥 빌드 뒤 헬스장에서 속도를 바꾸는 구간 실측(교수님 "속도가 바뀌는 동안에도 비교") ② **맥: 우주 루프 아이폰 15 실측**(#166–#168·#177·#178, 섬 맵도) ③ **OCR 하이브리드 아이폰 확인**(맥, 위 "열린 것") ④ 사용성 테스트 (A)/(B) 정하기 ⑤ 성능 정리를 API별 초당 처리량·비포·애프터로(0075, 집 PC) ⑥ 4차 멘토링 보고서 남은 고칠 것. 4차 멘토링 할 일 전체는 `docs/meeting/20261126_멘토링4차_정리.md` 끝
- 맥에 가면: [`minjae_backlog.md`](minjae_backlog.md) "아이폰 확인 모아서"와 "11/30 이전부터 열린 것"의 맥 항목(OCR 하이브리드·속도 CSV·우주 루프 실측·Sentry 앱 크래시)
- 민재가 정할 것·팀원에게 전할 것: [`minjae_backlog.md`](minjae_backlog.md) 같은 이름 절
