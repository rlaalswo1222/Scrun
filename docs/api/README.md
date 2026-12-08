# SCRUN API 공통 규칙

서버(FastAPI)와 Unity 앱이 함께 따르는 규칙. 계획 [0014](../plans/0014-api-spec.md).

- **API 목록·진행판**: 노션 SCRUN > 문서 > [API 명세](https://app.notion.com/p/52fe88346253480692c492c862982087) (한 줄 = API 하나, 화면 ID·백로그 연결)
- **요청·응답 세부 필드**: 서버 코드 [`backend/`](../../backend/README.md)(로그인·닉네임 확인·코스·보정값·내 정보·설정·러닝 시작·시계열·종료·끝나지 않은 러닝·버리기·기록 목록·상세·공유·고스트·계기판 인증(폰이 읽은 값 + 사진·건너뛰기)·성장(반영 결과·레벨·임팩트 고르기)·친구(추가·목록·달리는 친구·프로필·삭제·피드·같이 달리기)·홈(한 번에)은 진짜, 나머지는 스텁)가 만드는 `/docs`(Swagger)와 [`openapi.json`](openapi.json). 예시 응답은 [`examples/`](examples/)(`python -m scripts.export_openapi`로 다시 만듦). 노션이나 이 문서에 필드를 손으로 적지 않는다(코드와 어긋남)
- **DB 테이블(서버가 저장하는 구조)**: [data_model.md](data_model.md)
- **이 문서**: 모든 API에 공통인 것만

## 주소
- `https://{apiHost}/v1/...`. 지금 `apiHost`: 팀 공용 개발 서버 `161-118-211-155.sslip.io`(진짜 카카오, 아이폰용), 에디터는 로컬 `localhost:8000`(가짜 카카오). `backend/README.md` "팀 공용 개발 서버". 경로는 소문자·하이픈(`weekly-goal`), 모음은 복수형(`/runs`, `/friends`), 내 것은 `/users/me/...`
- JSON 필드 이름은 camelCase(`heightCm`, `distanceM`)

## 로그인
1. 앱이 카카오 iOS SDK로 로그인해 카카오 토큰을 받는다
2. `POST /v1/auth/kakao`로 보내면 서버가 카카오 "액세스 토큰 정보 조회"로 확인한다(우리 앱(`KAKAO_APP_ID`)에서 발급된 토큰만 받음. 로컬 개발·테스트 서버는 가짜 카카오: `k_123` → 카카오 회원번호 123)
   - 이미 가입한 사람: `accessToken`(1시간) + `refreshToken`(30일)
   - 처음: `isNewUser: true` + 가입용 토큰(30분) → `POST /v1/auth/signup`(약관 동의 — 필수는 이용약관·개인정보·만 14세(11/12 계획 0031), 목록은 `GET /v1/agreements` — ·닉네임·키·몸무게·시간대) → 우리 토큰. 같은 가입을 다시 보내면(응답 유실·두 번 누름) 새 계정 없이 그 계정 토큰
   - 로그인·가입에 `deviceId`(iOS `identifierForVendor`)를 같이 보낸다. 같은 기기의 예전 로그인은 폐기, 살아 있는 로그인은 사용자당 5개까지(넘으면 오래된 것부터 폐기)
3. 이후 요청 헤더: `Authorization: Bearer {accessToken}`
- 로그인 없이 되는 API: `POST /v1/auth/kakao`, `GET /v1/agreements`, `POST /v1/auth/refresh`. 가입용 토큰으로 되는 API: `POST /v1/auth/signup`, `GET /v1/users/nickname/check`. 나머지는 전부 `accessToken` 필요. 실시간 방(WebSocket)은 맵 입장 때 받는 그 맵 전용 토큰(`realtime.token`, [realtime.md](realtime.md))
4. 401 `TOKEN_EXPIRED`를 받으면 앱이 `POST /v1/auth/refresh`로 새 토큰을 받고 원래 요청을 한 번 다시 보낸다. **재발급은 한 번에 하나만**(여러 요청이 동시에 만료돼도 재발급 요청은 하나, 나머지는 그 결과를 기다림)
   - refresh 토큰은 한 번만 쓸 수 있다(쓰면 새 것이 나옴)
   - 응답을 못 받았으면 30초 안에 같은 refresh 토큰으로 다시 보내도 된다(새 토큰을 다시 줌)
   - 그 밖에 이미 쓴 refresh 토큰이 다시 오면 탈취로 보고 **그 로그인(그 기기)만** 폐기 → 401 → 다시 로그인. 다른 기기 로그인은 유지
   - 로그아웃은 그 기기 로그인만 끝낸다
- 토큰은 아이폰 키체인에만 저장, 로그에 찍지 않는다
- 로그인 제공자별 연결(제공자, 제공자 쪽 ID)을 계정과 따로 저장한다. Apple 로그인을 나중에 붙여도 계정 구조가 안 바뀜(PRD Q-39)

## 닉네임
다른 러너의 이름표에 보이므로 서버가 한 곳(`backend/app/core/nickname.py`)에서 판정한다. 가입·내 정보 수정·`GET /v1/users/nickname/check`가 같은 규칙
1. 정규화: NFKC(전각 `ＡＤＭＩＮ` → `ADMIN`) → 앞뒤 공백 제거. 저장·응답은 정규화된 값
2. 형식: 2에서 12자, 한글 완성형·영문·숫자·`_`만(공백·이모지·특수문자·보이지 않는 글자·자모 단독 `ㅋㅋ` 안 됨) → 가입·수정은 400 `VALIDATION_ERROR`, 확인 API는 `reason: INVALID`
3. 금칙어: 대소문자·`_` 무시 → 400 `NICKNAME_NOT_ALLOWED` / `NOT_ALLOWED`
4. 중복: 대소문자 무시 → 409 `NICKNAME_DUPLICATED` / `DUPLICATED`. 로그인한 사람의 지금 닉네임은 사용 가능

## 코스와 맵 인원 (11/09 민재·지환)
- **코스 하나 = 맵 하나**. 가득 차면 입장 불가 → 다른 코스를 고른다(백로그 BL-7 ⑤). 같은 코스에 맵을 여러 개 열지 않음
- 최대 인원 **20명은 기획 목표**(BL-7 ⑦, BL-21 ②)이고 실측 근거는 아직 없음 → BL-25 실험(아이폰에서 아바타 수별 프레임, 실시간 메시지 양)으로 확정(BL-25 ⑥)
- 입장 API는 인원을 셀 때 그 코스를 잠가서, 동시에 들어와도 최대 인원을 넘지 않는다
- "지금 달리는 사람 수"(`runnersNow`)는 **실시간 방에 붙어 있는 사람(끊긴 지 30초 안 포함) + 입장했지만 2분 안에 아직 안 붙은 사람**(ADR-0010, 계획 0029, 11/11부터. 그 전 임시 계산 "최근 10분 입장·달리는 중 기록"은 없앰). 입장한 사람도 자리를 차지해야 동시 입장에 최대 인원이 지켜진다. 목록·상세·입장 검사 모두 묻는 사람은 빼고 센다. 실시간 규칙은 [realtime.md](realtime.md)
- `mapInstanceId`(입장 응답·러닝 시작 요청)는 실시간 서버의 방 ID로 쓴다

## 응답 껍데기
성공:
```json
{
  "resultType": "SUCCESS",
  "success": { "data": { } },
  "error": null,
  "meta": { "timestamp": "2026-11-06T06:16:17Z", "path": "/v1/users/me", "requestId": "req_8f3a2c" }
}
```
실패:
```json
{
  "resultType": "FAIL",
  "success": null,
  "error": { "code": "NICKNAME_DUPLICATED", "message": "이미 쓰는 닉네임이에요.", "details": null },
  "meta": { "timestamp": "2026-11-06T06:16:17Z", "path": "/v1/users/nickname/check", "requestId": "req_91bd04" }
}
```
- **HTTP 상태 코드도 맞게 쓴다**(항상 200 금지). 바깥 숫자 = 큰 분류(앱이 재로그인·재시도 결정), 안쪽 `error.code` = 세부 이유(앱이 화면 문구 결정)
- `meta`엔 화면에 쓰지 않는 것만: `timestamp`(UTC, `Z`), `path`, `requestId`(서버 기록에서 그 요청을 찾는 번호. 앱 오류 화면·오류 수집에 남김)
- 목록 넘기기 정보(`nextCursor`)는 화면이 쓰므로 `data` 안에
- FastAPI 기본 검증 오류(422)도 이 껍데기로 바꾼다: 400 `VALIDATION_ERROR`, 틀린 칸은 `details`
- 업무 결과는 오류가 아니다: 계기판 값 확인(읽은 값을 사용자가 맞아요·틀렸어요로 답할 차례, 계획 0045), OCR이 못 읽음(재촬영 필요), 오차 초과(미인증)는 200 + 결과 값으로 돌려준다

## 상태 코드
| 코드 | 언제 |
|---|---|
| 200 | 성공 |
| 201 | 새로 만들어짐(러닝 시작, 친구 추가) |
| 204 | 성공, 돌려줄 내용 없음(로그아웃) |
| 400 | 보낸 값이 잘못됨 |
| 401 | 로그인 안 됨·토큰 만료 |
| 403 | 로그인은 했지만 권한 없음(남의 기록) |
| 404 | 없음 |
| 409 | 지금 상태와 충돌(중복, 가득 참, 이미 끝남) |
| 429 | 너무 자주 요청 |
| 500 | 서버 버그 |
| 503 | 점검·과부하 |

## 오류 코드
화면 문구는 상준이 채운다(Figma 예외 화면과 맞춤). 새 코드는 여기 먼저 추가.

| 코드 | 상태 | 뜻 | 화면 | 문구 |
|---|---|---|---|---|
| `VALIDATION_ERROR` | 400 | 값 형식·범위가 틀림(`details`에 칸) | 입력 화면 | |
| `UNAUTHORIZED` | 401 | 토큰 없음·잘못됨 | 로그인으로 | |
| `TOKEN_EXPIRED` | 401 | access 토큰 만료 → refresh | (앱이 자동 처리) | |
| `INVALID_KAKAO_TOKEN` | 401 | 카카오 토큰 확인 실패 | A-05 | |
| `SIGNUP_REQUIRED` | 403 | 가입 전 계정으로 일반 API 호출 | A-06 | |
| `FORBIDDEN` | 403 | 남의 것에 접근 | I-08 | |
| `NOT_FOUND` | 404 | 없는 주소(앱 버전이 서버와 안 맞을 때 등) | I-08 | |
| `METHOD_NOT_ALLOWED` | 405 | 그 주소에서 안 되는 동작 | I-08 | |
| `USER_NOT_FOUND` | 404 | 사용자 없음 | I-08 | |
| `RUN_NOT_FOUND` | 404 | 기록 없음 | I-08 | |
| `COURSE_NOT_FOUND` | 404 | 코스 없음 | I-08 | |
| `FRIEND_CODE_NOT_FOUND` | 404 | 친구 코드 없음 | G-08 | |
| `NICKNAME_DUPLICATED` | 409 | 닉네임 중복 | A-06, H-01 | |
| `NICKNAME_NOT_ALLOWED` | 400 | 금칙어(형식·길이는 `VALIDATION_ERROR`) | A-06, H-01 | |
| `CALIBRATION_REQUIRED` | 409 | 보정 없이 맵 입장 | A-11 | |
| `COURSE_FULL` | 409 | 그 코스의 맵이 가득 참(최대 인원). 앱은 다른 코스를 고르게 함 | I-11 | |
| `RUN_ALREADY_FINISHED` | 409 | 이미 끝난 러닝에 종료·시계열 올리기 | | |
| `RUN_NOT_FINISHED` | 409 | 끝나지 않은 러닝을 인증(종료 먼저) | I-08 | |
| `VERIFICATION_CLOSED` | 409 | 인증 가능 시간이 지남(종료를 받은 뒤 10분, 서버 설정), 버린 러닝 | E-10 | |
| `SELF_FRIEND_CODE` | 400 | 내 코드를 입력 | G-08 | |
| `ALREADY_FRIEND` | 409 | 이미 친구 | G-08 | |
| `FRIEND_LIMIT_EXCEEDED` | 409 | 친구 50명 초과. `details.who`: `ME`(내가 50명)·`FRIEND`(상대가 50명) | G-08 | |
| `FRIEND_NOT_RUNNING` | 409 | 같이 달리기 전에 친구가 섬을 나갔거나 다른 코스로 옮김(잠깐 멈춘 친구는 같이) → 그 코스로 일반 입장 | D-21 | |
| `RATE_LIMITED` | 429 | 너무 자주(없는 친구 코드를 10분에 10번 등, 계획 0044) | G-08, I-08 | |
| `INTERNAL_ERROR` | 500 | 서버 오류 | I-08 | |
| `SERVICE_UNAVAILABLE` | 503 | 점검·과부하. 서버가 바쁨은 `details.reason: "BUSY"`(동시 처리 번호표를 2초 안에 못 받음)·`"DB_BUSY"`(DB 연결 기다림 초과), 둘 다 `Retry-After: 1` 헤더(계획 0071). 계기판 인증(`device`)은 OCR을 기다리지 않아 OCR 때문에는 503이 안 남(서버 검증이 밀려도 검증만 건너뜀, 계획 0089). 맵 입장은 실시간이 바쁘면 `"REALTIME_BUSY"`(계획 0073). 앱 문구(계획 0077): `BUSY`·`DB_BUSY`면 공통 안내 "지금 이용하는 사람이 많아요.", 계기판 인증 503은 "사진 확인이 잠시 안 돼요. 그대로 다시 보내 주세요."(같은 사진·값을 다시 보냄) | I-08, 계기판 인증은 E-05b 안 안내 | |

(I-07 네트워크 없음은 서버 응답이 없는 경우라 앱이 처리)

## 단위·형식
- 거리 m(정수), 시간 초, 속도 km/h(소수), 페이스는 앱이 계산
- 시각은 UTC ISO 8601(`Z`). 사용자 시간대(`Asia/Seoul` 등)는 프로필에 두고, 주간 목표 "설정일부터 7일"은 서버가 그 시간대로 센다
- ID는 문자열(`run_...`, `usr_...`)
- 목록은 커서 방식: 요청 `cursor`, 응답 `data.nextCursor`(없으면 null)

## 판정은 서버
**계기판 읽기는 폰, 서버는 검증**(11/30 ADR-0016, 계획 0089): 폰이 읽고 사용자가 맞아요를 누른 값을 `POST /runs/{runId}/verification/device`로 사진과 함께 보내면 서버가 OCR을 기다리지 않고 그 값으로 바로 판정한다. 서버는 응답 뒤 같은 사진을 다시 읽어, 거리·시간을 둘 다 읽었고 폰 값과 다르면 그 기록을 미인증(`SERVER_MISMATCH`)으로 바꾼다(앱엔 따로 안 알림, 기록 목록·상세에 미인증으로 보임). 못 읽음·틀렸어요·다시 찍기 횟수(3번)는 폰이 다루고, 포기하면 `skip`(`RETAKE_GIVEN_UP` + 시도 내역 `attempts`, 마지막이 `UNSUPPORTED`면 `UNSUPPORTED_CONSOLE`로 저장). 인증 마감은 종료 응답(`RunSummary.verificationDeadline`)으로 앱이 알고 있다. 서버가 읽어 주던 옛 흐름(`photo`·`confirm`, 오류 `CONFIRM_NOT_PENDING`)은 11/30 앱이 바뀐 뒤 지움(DB의 옛 시도 줄은 과거 기록으로 남김).

인증 결과, 공식 기록 값(인증 완료 = 계기판, 미인증 = 센서), 레벨·경험치(인증 완료 누적 거리, 임계값 서버 설정), 인증 마크·임팩트 해금, 주간 목표 집계(인증 완료 + 3분 이상). 앱은 서버가 준 값을 보여주기만 한다.

**성장 반영**(11/18 계획 0048): 기록이 인증 완료·미인증으로 정해지는 순간(사진·값 확인·건너뛰기·마감으로 닫힘) 서버가 같은 트랜잭션에서 한 번만 반영한다(`core/growth.settle`, `run_rewards` 한 줄이 "반영함" 표시). 경험치 = 인증 완료 공식 거리 누적(줄지 않음. 예외: 서버 검증으로 미인증이 된 기록은 그 몫을 빼고 레벨·러닝복을 다시 계산, 내려갈 수 있음 — `core/growth.revoke`), 레벨 임계값 3·10·25·50·100 km(`GROWTH_LEVEL_M`, Lv.6 뒤는 아직 없음 → 다음 레벨 null), 러닝복 단계 = min(레벨, 6), 주간 목표 = 목표를 설정한 날부터 7일 주기(사용자 시간대 날짜)에서 인증 완료 + 3분 이상만 1회(`GET·PUT /users/me/weekly-goal`, 계획 0054: 처음 설정은 오늘부터 바로, 변경은 다음 주기부터, 이력은 이번 주기 앞 최대 7주기). 인증 응답과 `GET /runs/{runId}/rewards`가 같은 반영 결과를 준다. 임팩트 목록은 11/24 이후라 비어 있음. 보정 계산은 폰이 하고 서버는 보관만(OCR 값은 보정에 안 씀, PRD 독립성 원칙).

## 같은 요청 두 번
러닝 시작·시계열·종료는 앱이 만든 ID(`clientRunId`)를 같이 보낸다. 같은 ID가 다시 오면 새로 만들지 않고 처음 결과를 돌려준다. 네트워크가 끊겨 다시 보내거나, 오프라인으로 달린 기록을 나중에 올려도(정책 미정) API는 그대로.

## 미정 (정해지면 이 문서와 노션 표 갱신)
- (11/30 바뀜, ADR-0016) 읽기는 폰, 서버 OCR은 뒤에서 검증만. 그 전: (정함) OCR은 서버에서(BL-17 ①, 11/06). 11/16 계획 0038: 앱이 읽은 값을 받는 `verification/reading`은 뺌(추출값은 사용자가 고칠 수 없음, BL-17 ④). 판정 규칙·값은 계획 0038, `app/core/verification.py`
- 오프라인 달리기 허용 여부
- (정함) 실시간 공동 맵 메시지 모양·재접속 규칙: 11/11 계획 0029: [realtime.md](realtime.md). 노션 표의 Realtime 줄은 메시지 이름·필드만 맞추면 됨
- 실사 영상 코스는 최하위 → 코스 `type` 필드만 열어 둠
