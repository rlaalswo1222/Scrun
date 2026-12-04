# 계획 0097: 우주 루프만 남기기(QA 묶음 C) + 공통 정리(묶음 D) + 작은 것 묶음

- 상태: **승인(12/04 민재, 섬 에셋은 빌드에서만 빼고 파일은 남김)**, ①②③ 머지(12/04, #193 ①·#194 ③·#195 ②, 에디터·로컬 테스트). 아이폰 확인은 맥 빌드 때
- 담당: 민재(Claude)
- 근거: 계획 0096 앱 QA 표 #3·#13·#14·#15·#16·#21, 계획 0091 PR 3 표 "B-01 오늘 달렸어요 한계", 12/04 민재 결정 "맵은 우주 루프 빼고 다 없앰"
- PR 셋으로 나눔(한 PR 한 문제): ① C 서버+앱 ② D 화면 공통 ③ 작은 것(서버 `ranToday`)

## ① C 섬 코스 빼기 (브랜치 `feat/space-loop-only`)
**서버**
- 새 마이그레이션: 섬 코스 4개(`crs_lake_loop`·`crs_coast_run`·`crs_forest_run`·`crs_island_tour`) `active = false` + 그 코스 `course_entries` 지우기. 줄은 지우지 않음(그 코스로 달린 기록 `runs`가 외래 키로 묶여 있고, 기록 화면에 코스 이름이 계속 나와야 함). 내리면 다시 `true`
- 목록·상세·입장·같이 달리기는 이미 `active`만 봄(숨긴 코스 404) → 동작 코드는 그대로
- 테스트·예시: 섬 코스 ID를 쓰는 테스트(약 100곳)는 `crs_space_loop`으로. 숨긴 코스 테스트 추가(목록에 없음, 상세·입장 404, 옛 기록은 코스 이름 그대로). `stub_data`·`stub_requests`·`scripts/`·`perf/k6`·`docs/api/examples`도 우주 루프로
- 달리는 중(ACTIVE) 섬 코스 기록이 남아 있을 때: 앱 복구는 맵을 다시 못 여니 **끝내기·버리기만** 되게(아래 앱)

**앱**
- `MapLaunch.SceneOf`: 우주 루프만 장면이 있고, 그 밖 코스 ID는 "없는 코스"(지금은 무엇이든 섬을 엶) → 맵 화면은 "이 코스는 더 이상 열 수 없어요" 오류 상태 + 코스 목록으로
- 빌드 장면에서 `Island01`·`Course01_SunsetLake`·`TestTrack`·`SampleScene` 빼기(앱 크기 줄어듦, 빌드는 App·SpaceLoop만). 앱 크기 비포·애프터는 맥 빌드 때 잼
- 섬 도로망 전용 길(`RouteIdOf`·`Request.RouteId`·`MapLaunchApplier`의 섬 갈래)은 정리, `IsMapScene`은 우주 루프만
- 테스트(Course·Friends·Ghost·Home·Records·RunReady·RunRecovery) 코스 ID 바꾸고 "없는 코스" 테스트 추가

**섬 에셋(장면·`Scripts/`의 섬 전용·`IslandSceneBuilder`·`Course/IslandLayout.json` 등)**: 정할 것 1

**문서**: ADR-0013 상태를 "결정"으로 + 12/04 결과 줄(섬 코스 숨김), `CLAUDE.md` "이미 정한 방향" 문구, `unity_map.md` 앱에서 열기 줄, `docs/api` 코스 설명·예시, 계획 0096 #3 상태

## ② D 화면 공통 정리 (브랜치 `fix/screen-common-qa`)
| 0096 # | 고칠 것 |
|---|---|
| 13 | 코스 상세·맵 불러오기 배경을 안전 영역 밖(상태 표시줄·양옆·아래)까지, 글자·버튼만 안쪽(`SafeArea`의 덮개 늘리기 방식) |
| 14 | 제목 있는 화면(기록·설정 등) 제목 칸에 배경(탭 화면 밤 유리와 같은 색)을 줘서 카드가 제목 뒤로 비치지 않게 |
| 15 | 오류 상태를 `StateView` 하나로: 같은 크기 제목·같은 "다시 시도" 버튼, 연결 실패면 "인터넷 연결을 확인해 주세요", 오류 중엔 머리 줄 동작(더보기) 숨김 |
| 16 | 마이 아래 시트 막을 화면 끝까지, 탭을 바꾸면 시트 닫기 |
| 21 | 탭 화면 배경 행성이 첫 카드 끝에 걸치지 않게 자리 옮기기 |
- 확인: 에디터 Device Simulator(1284×2778)에서 화면별 캡처 비포·애프터, 자동 테스트

## ③ 작은 것 묶음 (브랜치 `feat/home-ran-today`)
- 서버 `GET /home`에 `weeklyGoal.ranToday`(오늘, 사용자 시간대, 주간 목표에 드는 러닝(인증 + 5분 이상)이 있는지). 앱 `HomeText.WeekMessage`가 최근 기록 3개로 짐작하던 것을 이 값으로. 테스트(오늘 짧은·미인증 러닝을 여러 번 한 뒤에도 맞게)
- 노션 API 명세: `GET /users/me/progress`에 `totals`, `GET /home`에 `ranToday` 적기(노션 API로 직접)
- 상준에게 전할 것: 계획 0091 PR 2–5 "프로토와 다르게 둔 것" 표 정리본 → 메시지 초안을 민재에게 줌(보내는 건 민재)

## 정할 것
1. 섬 에셋을 지울지 → **12/04 민재: 빌드에서만 빼고 파일은 남김**. 지우는 건 발표 뒤 따로
2. 순서: ① → ③ → ②(① 서버가 다른 둘의 테스트 바탕)
3. **새로 나온 것(12/04 구현 중)**: 코스 하나 = 맵 하나, 맵 정원 20이라 섬 코스를 숨기면 **앱 전체 동시 러너가 20명**. 발표엔 충분하지만 출시 기준으로는 막힘 → 한 코스에 맵(방) 여러 개(차면 새 방, 친구는 같은 방으로)를 새 계획으로. k6 S2·S3·S4도 코스 5개에 VU를 나누는 구조라 그때 같이 바꿈(지금은 시험 서버에서 섬 코스를 다시 켜고 재라는 주석만)

## 결과
### ① (12/04, 에디터·로컬 테스트)
- 서버: 마이그레이션 `20261204_e6c1a9d3f7b2_hide_island_courses`(섬 4개 `active = false` + 그 코스 자리 지움, 내리면 다시 켬). 테스트는 테스트 전용 코스 `crs_test_a`–`d`(`tests/conftest.py`가 세션 시작에 넣고 끝에 지움, 길이는 옛 섬 코스와 같음)로 바꾸고, 섬 코스 숨김 테스트(목록에 없음·상세·입장 404·옛 기록은 코스 이름 그대로) 추가. `TestDatabase.remove_test_courses`로 예시 만들기에 테스트 코스가 안 섞이게. 예시·스텁·`fake_runner` 기본 코스는 우주 루프, `docs/api` 다시 만듦. **pytest 550개 통과**
- 앱: `MapLaunch`는 우주 루프만 앎(`SceneOf` 그 밖 = null, `HasMap`), 맵 화면은 맵 없는 코스면 자리 잡기 전에 "앱을 업데이트해 주세요"(다시 시도 없음). `RouteIdOf`·`Request.RouteId`·`MapLaunchApplier`의 `RouteTrack` 갈래 뺌. 빌드 장면 Island01 끔(App·SpaceLoop만 켜짐). 테스트 코스 ID를 우주 루프로, MapLaunch 테스트 다시 씀. **EditMode 629개 통과**
- 문서: ADR-0013 "결정" + 12/04 결과, `CLAUDE.md` 이미 정한 방향, `unity_map.md` 우주 루프 절, `docs/api/data_model.md`·`realtime.md`
- 로컬 개발 DB에도 마이그레이션을 올림(최신 서버는 8002에서 띄워 확인, 에디터 `Scrun.ApiBaseUrl`도 8002). 오라클 서버는 PR 머지·배포 때 `alembic upgrade head`
- **계획과 다르게 한 것**: ㉠ 맵 없는 코스 문구는 "이 코스는 더 이상 열 수 없어요" 대신 "앱을 업데이트해 주세요 / 이 코스는 새 버전의 앱에서 달릴 수 있어요."(다시 시도 없음). 숨긴 섬 코스는 상세가 먼저 404(서버 `COURSE_NOT_FOUND`, 상세 화면 안내)라 맵 화면까지 안 옴 → 맵 화면에서 걸리는 건 서버에 새 코스가 생겼는데 앱이 옛 버전일 때뿐 ㉡ 테스트 코스는 `crs_space_loop` 대신 테스트 전용 `crs_test_a`–`d`: 서로 다른 코스 여러 개(친구가 다른 코스에 있음 등)·코스 길이를 쓰는 테스트가 많아 하나로 합치면 테스트 뜻이 바뀜 ㉢ 빌드 장면은 Island01만 끔(Course01_SunsetLake·TestTrack·SampleScene은 원래 꺼져 있었음) ㉣ `scripts/seed_load.py`는 k6와 같이 섬 코스를 남기고 주석만(정할 것 3)
- 안 한 것: 아이폰 빌드 크기 비포·애프터(맥)

### ③ (12/04)
- 서버: `weeklyGoal.ranToday`(GET `/users/me/weekly-goal`·`/home` 같은 값, `growth.weekly_payload`가 인정 기록을 셀 때 같이 봄 → 쿼리 추가 없음). 목표가 없으면 false. 테스트: 어제 밤·오늘 5분 미만은 아님, 오늘 인정 1번 뒤 미인증 4번이어도 맞음, 자정 지나면 false
- 앱: `WeeklyGoal.RanToday`를 읽고 `HomeText.WeekMessage(g)`가 그것을 씀. 최근 기록 3개로 짐작하던 `HomeText.RanToday`·`WeeklyMinS`는 지움(서버를 먼저 올리므로 옛 서버면 "오늘 달렸어요"만 빠짐)
- `ranToday`는 `doneCount`와 같은 기록만 봄: 시간대를 서쪽으로 바꿔 오늘이 목표 설정일보다 앞이면 첫 주기 밖이라 오늘 달려도 false(`doneCount`에도 안 들어감, 같은 규칙이라 그대로 둠)
- 남은 것: 노션 API 명세(`GET /users/me/progress` `totals`·`weeklyGoal.ranToday`)는 PR 머지 뒤 올림(`scripts.notion_pages`로 만든 쪽은 준비됨). 상준 메시지 초안은 민재에게 줌(보내는 건 민재)

### ② (12/04, 에디터 Device Simulator 1284×2778)
| 0096 # | 한 것 |
|---|---|
| 13 | `SafeArea.BleedTop(scroll, art, 높이)` 새로 만듦: 스크롤을 위 안전 영역만큼 올리고 같은 만큼 안쪽 여백을 줘서 그림만 상태 표시줄 밑까지 늘림. 코스 상세 C-02 대표 그림에 씀(`HeroHeight` 366). 맵 불러오기 화면은 기존 `SafeArea.Bleed`. 캡처로 상태 표시줄 밑까지 칠해진 것 확인 |
| 14 | 계획과 다르게 함: 제목 칸에 배경을 주는 대신 **프로토처럼 제목줄이 내용과 같이 스크롤**(프로토 `.nav`·제목이 `.body.scroll` 안). 제목줄(`ui-nav`·`fr-header`·`rc-title`)을 ScrollView 첫 줄로 옮긴 화면 19개(CalibrationIntro·Earphone·FriendAdd·FriendManage·FriendProfile·Level·MotionDenied·Offline·Permissions·Profile·ProfileEdit·Recalibrate·Records·RunRecovered·Settings·Terms·WeeklyGoal·WeeklyStatus·My). 친구 탭은 목록이 있을 때만 머리줄을 스크롤 안으로(빈 상태·오류는 고정 자리). 친구 프로필·주간 목표 현황·기록은 오류 상태가 스크롤 안 제목줄 아래에 나오게 내용을 `content`/`body`로 묶음(처음엔 스크롤째 숨겨 제목줄까지 사라졌음 → 고침). 그대로 둔 것: Verify·RunResult·RunRewards·FriendAdded(달리기 끝 흐름, 아래 버튼 고정 화면) |
| 15 | `StateView.Failed`: 인터넷은 있는데 서버에 못 닿으면 "연결이 안 돼요 / 인터넷 연결을 확인하고 다시 시도해 주세요."(아이콘도 연결), 오류 상태는 모두 같은 큰 제목·"다시 시도"·"홈으로"(I-09). 안내(Message·Empty)만 `state-message--notice` 모양. 친구 프로필은 오류 중 "더보기"를 숨김(전엔 흐리게만). 캡처: 친구 프로필·주간 목표 현황 실패 화면, 제목줄 그대로 |
| 16 | `FriendParts.Sheet`의 어두운 막을 화면 맨 바깥(`app-root`, 불러오기 덮개 아래)에 붙임 → 상태 표시줄·탭 바까지 덮음. 열린 시트 목록을 두고 `Navigator.Hide`가 `Sheet.CloseIn(화면)`을 불러 탭을 바꾸면 닫힘(확인: 열린 시트 1 → 탭 바꾼 뒤 0) |
| 21 | **바꾸지 않음**: 프로토 캡처도 행성이 같은 자리(배경 `center/cover`). 상준에게 프로토 쪽에서 정할지 물어봄 |
- 테스트: StateView(연결 실패 문구, 안내만 notice 모양), Records(`body`·`title`) 추가·수정. **EditMode 630개, pytest 551개 통과**(①③ 포함 최종)
- 안 한 것: 아이폰에서 노치·홈 바 확인(맥 빌드 때), 기록 탭을 캐시 없이 처음 열다 실패하는 경우는 캡처 못 함(탭이 미리 불러 둠, 자동 테스트로만)
