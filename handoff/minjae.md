# 민재 인수인계 (2026-12-04 밤, Windows)

민재(git `minjae`)의 개인 작업 메모: **지금 하던 일·다음 할 일만**. 새 채팅은 `CLAUDE.md`와 이 파일부터. 오래 열린 일·맥에서 확인할 것·팀원에게 전할 것·환경 메모(오라클·집 PC·노트북·맥)·속도 실험은 [`handoff/minjae_backlog.md`](minjae_backlog.md)(필요할 때만 읽기). 끝난 결론은 영역 문서(`docs/speed/README.md`, `docs/unity/unity_map.md`, `docs/api/`, `docs/perf/README.md`, `docs/adr/`, `docs/plans/`), Claude 작업 요령은 `docs/claude_howto.md`. 옛 전체본은 `docs/log/HANDOFF_minjae_*.md`. 팀원은 읽기만 하고 고치지 않는다

## 지금 (12/04 저녁)
- **새 세션은 여기부터: 하던 일 없음, 12/04에 머지한 둘이 아이폰 확인 전**. ① 계획 0094 친구 0명 화면(G-04) 프로토 맞추기(#190): 프로토 기본 무대·3D 우주복 손 흔들기 동작(`PadAstro`)·점선 타원·무대 뒤 빛. 아이폰에서 동작 끊김·메모리(그림 묶음 ASTC 약 13 MB)·노치 아래 자리 확인, 상준에게 보여 주고 프로토 버그(빈 자리 +38이 동작을 바꾸면 빠짐) 알리기. 프로토와 아직 다른 것: 동작 줄이기(앱에 그 설정을 읽는 길이 없음), + 버튼 유리 그라데이션·흐림·그림자(UI Toolkit에 없음) — 계획 0094 결과 ② 계획 0093 아이폰 확인 고칠 것 6개(#188): 켤 때 오류·한글 줄바꿈(U+2060 네모)·기록 상세·375 폭 확인(계획 0093 끝 "남은 것"), 지환에게 2·3·4·6, 상준에게 3번 봇 머리(아이콘 안만). 로컬 `backup/iphone-check-1204-before-split`은 지워도 됨. 그 뒤 추천 다음 일: 아래 "다음" ⓪
- **계획 0091 앱 화면을 프로토 12/03판에 맞추기 = PR 1–5 머지, PR 6 로그인·온보딩은 나중에(12/04 민재)**. 프로토 https://scrun-prototype.vercel.app. 12/04 머지: #180 공통(탭 바 밤 유리·LIVE 배지), #181 서버 `progress.totals`, #182 PR 2·3·4(D 러닝·홈 지구 위 러닝머신·코스·I-04·I-07·결과·기록 히트맵·E-13), #183 PR 5(마이·레벨·주간 목표·친구). 화면마다 동작은 `unity_map.md`의 "12/03·12/04 프로토 맞추기" 줄, 프로토와 다르게 둔 것은 계획 0091 끝 PR 2–5 표
  - 남은 것(계획 0091): PR 6(A 로그인 러너·온보딩 진행 트랙·A-06·H-11 키·몸무게 빼고 서버는 선택으로·권한 화면 헤드폰 모션 빼기·A-17), HUD v4(이번엔 안 함), 서버 홈 `ranToday`(PR 3 표), 동작 줄이기(iOS 설정 읽는 플러그인, PR 3·4·5 표), 접근성 계획(Unity 6 접근성 API, PR 4에서 tooltip 지움), 로켓 안기 연출·E-13·G-04 캐릭터 스프라이트 원본(상준에게 받기)
  - **아이폰 확인 전**(맥): 탭 바 홈 바 여백·하위 화면 들고 날 때·LIVE, 홈 3D 무대 RenderTexture 성능·안전 영역, D-01 길게 누르기 손맛·GO, 덮개 화면 끝까지(노치)
  - 에디터 확인 요령: Game 뷰 "iPhone15 1179x2556"(가로 맵 "iPhone15 L"), 캡처는 `ScreenCapture.CaptureScreenshot`(UI 포함) 후 PIL로 393 폭으로 줄여 읽기, 탭은 `AppRoot.Nav.SelectTab(AppTab.Me)`, 버튼 누르기는 `Clickable.Invoke`(리플렉션, `ClickEvent`를 보내면 안 눌림). UXML 주석엔 `--` 금지, Play 중 C#을 고치면 Play를 껐다 켜기. 파이썬으로 고칠 땐 `newline=''`, 문자열 안 백슬래시 n은 heredoc에서 진짜 줄바꿈이 되니 Edit 도구로
  - 프로토 캡처(임시 폴더라 사라질 수 있음): headless Chrome `https://scrun-prototype.vercel.app/?embed=1&screen=<화면>`, 창 393x852·배율 2–3. embed는 늘 "쓰던 사람" 상태라 빈 화면·Lv.6은 못 찍음. 소스는 `index.html` import를 따라 받고 `js/views/*.js`는 따로 curl
  - **Figma 연결(12/03)**: Claude in Chrome(`/chrome`) + Figma 로그인 → `figma` 플러그인 API. 탭 아이콘 v2 원본은 `B · 홈` > B-01 `Game/Dock`의 `icon` 레이어(`docs/claude_howto.md` Figma)
- **우주 루프 #177·#178(12/03) 확인 전**: #178(폰 빌드에 원래 벽 메쉬 빼기·크레바스 메쉬 읽기 끔)은 Unity 컴파일·벽 모양을 안 봄 → SpaceLoop 열어 콘솔·벽 한 번 보기. 상준에게 남긴 것(계획 0088 12/03 줄): 문서 안 쓴 작업, `space_loop_map_review_1201.md` 없음, 숨긴 물체, 5구간 LED 끔, 랜드마크 그림자
- **4차 멘토링 보고서 = 제출함(12/04)**. `docs/meeting/20261202_멘토링보고서_4차.html`·`.pdf`는 로컬에만(커밋 안 함)
- **민재 결정 기다림**: 실사 영상 파일 정리(`run3d/` `o0EmQXATQQI.1080.mp4` 3.0 GB·`.local.mp4` 1.8 GB·`data/raw` 340 MB, gitignore, 실사 코스는 뺐음 → 지울지 외장으로 옮길지). 에어팟 고개 상호작용은 나중에(12/03, 후보: 뒤 보기·머리 따라 돌리기·인사)
- **작업 트리**: 본 `Capstone1`(develop. 상관없는 로컬 수정: `.claude/settings.json`, `SL_SpaceSky.mat`, `Lm_LampGlass.mat`, QualitySettings, `Pretendard-ExtraBold.asset`, Space Loop Kit `.meta` 지움, `docs/speed/airpods_flight.md`, `data/runs/20261029-004604/note.md`, 커밋 안 한 `docs/meeting/` 파일들 → 커밋에 섞지 않기), `../Capstone1_handoff`(인수인계 PR용), `../Capstone1_speed`(`feat/ocr-app` 머지됨, 배치 모드 Library 있음). 에디터: App 씬, `Scrun.ApiBaseUrl` = `http://127.0.0.1:8001`(로컬 서버 8001)
- 계획 번호: develop 마지막 0094(0092는 `feat/home-v2-trial`에만, 0088·0089는 두 개씩 있음). 로컬 `docs/plans/0088-forest-loop-map.md`(숲 루프 중단 기록, 커밋 안 함)는 커밋할 일 있으면 0092 이후로

## 다음
**1순위(12/11 캡디 최종 발표까지)**: ⓪ **작은 것 묶음(추천)**: 서버 홈 `ranToday` + 노션 API 명세 `GET /users/me/progress`에 `totals` 적기 + 상준에게 계획 0091 PR 2–5 차이 표 정리해 전하기 ① **연속 비교 실험**: 기록은 #171로 됨 → 맥 빌드 뒤 헬스장에서 속도를 바꾸는 구간 실측(교수님 "속도가 바뀌는 동안에도 비교") ② **맥: 우주 루프 아이폰 15 실측**(#166–#168·#177·#178, 섬 맵도) + 위 계획 0091 아이폰 확인 ③ **OCR 하이브리드 아이폰 확인**(맥) ④ 사용성 테스트 (A)/(B) 정하기 ⑤ 성능 정리를 API별 초당 처리량·비포·애프터로(0075, 집 PC) ⑥ 계획 0091 PR 6(민재가 다시 하자고 할 때). 4차 멘토링 할 일 전체는 `docs/meeting/20261126_멘토링4차_정리.md` 끝
- 맥에 가면: [`minjae_backlog.md`](minjae_backlog.md) "아이폰 확인 모아서"와 "11/30 이전부터 열린 것"의 맥 항목(OCR 하이브리드·속도 CSV·우주 루프 실측·Sentry 앱 크래시)
- 민재가 정할 것·팀원에게 전할 것: [`minjae_backlog.md`](minjae_backlog.md) 같은 이름 절
