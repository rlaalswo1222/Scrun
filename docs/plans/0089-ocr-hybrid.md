# 계획 0089: 계기판 인증 하이브리드 — 폰이 읽고 바로 인증, 서버는 뒤에서 검증

- 상태: **승인**(11/30 민재 "ㄱㄱ"), 1단계 서버 develop 머지, 2단계 A로 정함·모델 동일성 시험 통과, 3단계 ①②③⑥⑦ 구현(브랜치 `feat/ocr-app`, 푸시 전), ④⑤ 맥·아이폰 남음
- 담당: 민재(서버·앱·폰 읽기 전부, 11/30 민재 "내가 다 하자")
- 결정: [ADR-0016](../adr/0016-ocr-hybrid.md). 계획 0072(서버만 + 줄)는 이 계획의 1단계 "검증 줄"로 들어옴
- 기한: 12/11 발표. **12/6까지 폰 읽기가 아이폰에서 안 돌면** 지금 흐름(서버가 읽을 때까지 기다림)에 0072 줄만 넣고 발표, 하이브리드는 발표 뒤

## 1단계: 서버 (노트북, 폰 읽기 방법과 상관없이 먼저)
1. **새 API** `POST /v1/runs/{runId}/verification/device` (multipart: `photos` 1–3장 + `read` JSON 한 칸)
   - `read` = 폰이 읽은 거리·시간, 이번 기록의 시도 내역(시도마다 폰 값 또는 못 읽음, 사용자 답 맞아요·틀렸어요), 앱·모델 버전
   - 지금 사진 API의 확인은 그대로: 도착 시각으로 마감, 내 기록·끝난 러닝, 사진 크기·JPEG, 같은 묶음 재시도면 처음 결과. 다른 기록에 쓴 사진이 섞이면 거절(앱은 다시 찍기)
   - 값이 말이 안 되면(`plausible`) 400. 아니면 **바로** 센서 대조(오차 40%) → VERIFIED 또는 UNVERIFIED(MISMATCH) + 성장 반영 → 응답(지금 `VerificationResult`, `rewards` 포함). OCR을 기다리지 않음
   - 사진은 응답 뒤 **메모리 검증 줄**에 넣음. 줄이 꽉 차면(상한 20묶음) 검증을 건너뛰고 "검증 못 함"으로 남김 → **사용자에겐 503을 안 줌**(서버는 검증만)
   - Caddy: 이 경로도 OCR 서비스로(지금 `/verification/photo`처럼, 읽기 프로세스와 줄이 같은 프로세스에 있게)
2. **검증 일꾼**: 줄 앞에서부터 지금 `ReaderPool`로 읽음 → 서버 값을 시도 줄에 저장
   - 서버가 거리·시간을 **둘 다 읽었고 폰 값과 다르면** → 기록을 UNVERIFIED(`SERVER_MISMATCH`), 공식 값 = 센서, 성장 되돌리기
   - 같거나 서버가 못 읽으면 아무것도 안 바꿈. 서버가 재시작돼 줄이 사라지면 "검증 못 함"(다음에 뜰 때 READING으로 남은 줄을 그렇게 닫음)
3. **성장 되돌리기** `growth.unsettle`: 그 기록이 더한 경험치·인증 횟수를 빼고 레벨·러닝복 다시 계산(내려갈 수 있음). `run_rewards` 줄은 미인증으로 고침. 주간 목표 칸은 인증 완료만 세므로 저절로 빠짐. 임팩트 해금은 아직 목록이 비어 있어 되돌리기 안 함(목록 생기면 다시)
4. **DB**(마이그레이션): `verifications`에 서버 값 두 칸, 검증 상태(기다림·같음·다름·서버 못 읽음·검증 못 함), 시도 내역 JSON, 앱·모델 버전. 지금 `read_*` 칸은 폰 값. 사진은 지금처럼 해시만
5. **건너뛰기·포기**: `skip`에 다시 찍기를 다 쓴 이유(못 읽음·읽을 수 없는 계기판)와 시도 내역을 받게. 다시 찍기 횟수는 폰이 셈(ADR-0016)
6. **옛 API 지우기**(`/verification/photo`·`/confirm`): 3단계에서 앱이 새 API로 바뀐 뒤 같은 PR에서. 그때까지 지금 앱이 그대로 돌게
7. **시험**: pytest(대조·재시도·마감·다른 기록 사진·검증 같음·다름·못 읽음·줄 꽉 참·되돌리기 뒤 레벨·주간 목표), 로컬 서버에서 지금 엔진으로 끝에서 끝. k6 S4를 새 API로 바꿔 집 PC에서 다시 잼
8. **로그·지표**: 검증 결과 개수(같음·다름·못 읽음·검증 못 함), 줄 기다림·읽기 시간. 값 자체는 로그에 안 씀(DB에만)

## 2단계: 폰에서 모델 돌리는 방법 고르기 (설명 먼저, 민재가 고름)
| 안 | 좋은 점 | 걱정 (확인할 것) |
|---|---|---|
| A. Unity 안에서(Unity 추론 패키지, 옛 이름 Sentis) + 읽기 규칙 C# | **Windows 에디터에서 개발·EditMode 시험**, 맥은 아이폰 시간만 | 우리 ONNX 세 개의 연산을 다 지원하는지, 아이폰 속도, 패키지 이름·버전은 Unity 6.6에서 확인 |
| B. ONNX Runtime iOS + Swift | 서버와 같은 런타임·같은 ONNX 파일 → 값이 갈릴 일이 가장 적음(가설) | 라이브러리를 Unity Xcode 빌드에 넣는 법, 앱 크기, 개발·시험이 맥에서만 |
| C. Core ML 변환 + Swift | 아이폰에서 가장 빠를 수 있음(Neural Engine) | 변환 수고(Paddle 모델), 16비트라 서버와 값이 갈릴 수 있음, 맥에서만 |
- 셋 다 읽기 규칙(`field.py`·`seg.py` 약 500줄, 글자 영역 다듬기의 OpenCV 처리 포함)을 옮겨야 함. 라벨 읽기를 iOS Vision으로 바꾸면 한국어 인식 모델(13.5 MB)이 빠질 수 있음(가설)
- 고르는 기준: 실사진 채점 세트에서 **서버와 같은 값을 내는 비율**, 아이폰 15 한 묶음 시간, 앱이 늘어나는 크기
- 다음: 세 안을 정리한 로컬 HTML(출처 포함) → 민재가 고름 → 이 표에 결과 기록

## 3단계: 폰 읽기 + 앱 흐름
1. 고른 방법으로 폰 읽기(사진 3장 → 거리·시간 또는 못 읽음). 서버 `field.decide`와 같은 규칙: 거리·시간 후보가 하나씩일 때만 읽음, 같은 값 두 장이면 멈춤
2. `VerifyScreen`: E-04 촬영 → (폰 읽는 동안 짧은 "읽는 중") → E-05b 맞아요·틀렸어요 → 맞아요면 새 API로 보내고 결과·보상 / 못 읽음·틀렸어요면 E-07 다시 찍기(3번, 마감 10분) → 다 쓰면 미인증
3. 미인증으로 바뀐 기록: 기록 목록·상세에 미인증으로 보임(서버 값 그대로). 바뀐 걸 앱이 따로 알릴지는 상준과(푸시는 유료 Apple 계정이 필요할 수 있음)
4. 옛 API 지우기(1단계 6)

## 판정
- 서버: 새 API가 OCR 없이 답함 — 집 PC S4 조건(사진 3장)에서 동시 8명 거절 0%, 서버 처리(사진 받기 뒤) p95 1초 안(목표)
- 검증: 폰 값을 일부러 바꿔 보낸 요청이 검증 뒤 미인증, 경험치·레벨이 그만큼 내려감(pytest + 로컬 끝에서 끝)
- 폰: 채점 세트에서 서버와 다르게 읽은 사진 비율 기록(정직한 사용자가 미인증 될 위험), 아이폰 15 한 묶음 시간 기록
- 끝에서 끝: 헬스장 실물 계기판 1번(아이폰, 운영 배포 뒤), 서버 검증 결과까지 확인

## 진행
- **11/30 1단계 서버 구현**(브랜치 `feat/ocr-hybrid`, 커밋 전): `POST /verification/device`, 검증 일꾼 `app/core/device_check.py`, 성장 되돌리기 `growth.revoke`, 마이그레이션 `d5b9e2a8c3f4`, Caddy 경로, 지표 `scrun_device_check_*`, `skip`의 시도 내역. pytest 전체 통과(새 시험 `tests/test_device_verification.py`). 리뷰(규칙·스펙 두 갈래) 반영:
  - 검증 일꾼은 **1개**(옛 사진 API가 있는 동안 읽기 프로세스 하나는 사용자 쪽에 남김) → 사진 API를 지울 때 2로
  - 뒤 검증 지표를 사진 OCR 지표와 나눔(줄 기다림·읽기 시간·결과 개수, 엔진 없음·재시작으로 못 한 것도 셈)
  - 서버가 읽은 값은 말이 안 되는 값도 남김(판정엔 안 씀), 되돌린 기록의 계기판 값은 서버 값으로
  - 다른 기록 사진의 다시 찍기 줄은 옛 흐름 횟수에 안 셈, 맞아요 표시도 안 함
- 11/30 진짜 엔진(onnx, 자식 프로세스)으로 `device` → 뒤 검증까지 pytest(`test_real_engine_checks_a_phone_read_behind`: 같은 값 MATCH, 다른 값 DIFF → 미인증). 저장소 `.venv`에 onnxruntime·rapidocr 설치함
- 남은 1단계: **k6 S4 새 API로 집 PC**, 노션 API 명세 올리기(`scripts/notion_pages.py`)
- **11/30 2단계 결정: A**(민재 "ㄱㄱ"). **모델 셋 동일성 시험 통과** — 서버가 넣은 입력 그대로 Unity Inference Engine 2.6.1(CPU·GPUCompute)에 넣어 글자 찾기 문턱 뒤 다른 픽셀 0, 한국어 인식 40줄 글자열 모두 같음, YOLOX 상자 바뀐 것 0(합성 사진 4장). 방법·결과·다시 하기: [`speedlab/ocr/unity_parity/`](../../speedlab/ocr/unity_parity/README.md). A′는 필요 없음
- **11/30 모델을 앱에 넣는 방법 = 저장소에 그대로**(민재): ONNX 셋 약 22 MB(YOLOX 3.7·PP-OCRv5 검출 4.8·한국어 인식 13.5)를 Unity `Assets/` 아래에 커밋. PP-OCR은 Apache-2.0이라 라이선스 고지만 같이(앱 오픈소스 고지에도). 받기 스크립트는 안 씀
- **11/30 3단계 ① 폰 읽기 C# 완료**: 로컬 패키지 `unity/packages/com.scrun.consoleocr/`(RapidOCR 3.10.0 앞뒤 처리 + `field.py`·`seg.py` + 묶음 합치기, OpenCV 없이 최소 넓이 사각형·볼록 껍질·윤곽·3차 원근 펴기를 OpenCV 5.x 원본에서 줄 단위로 옮김). **합성 252장 모두 서버와 최종 상태·거리·시간 같음**(글자 영역·인식·7세그먼트·짝짓기 다른 것 0, 묶음 32/32, 글자 찾기 후처리 무작위 1,400개 상자 1,861개 같음, Unity JPEG 디코드도 같음). 노트북 CPU 한 장 약 0.6초(서버 1스레드 1.4초), 브래킷 묶음 1.5–1.7초(참고값). 대조 방법·결과 `speedlab/ocr/unity_parity/README.md` 3단계 절
- **11/30 3단계 ②③⑥⑦ 앱에 붙이기 + 옛 API 지우기**(브랜치 `feat/ocr-app`):
  - ② TestRun `manifest.json`에 `com.unity.ai.inference` 2.6.1 + 로컬 패키지. 모델 셋은 `Assets/Scrun/App/ConsoleOcr/Models/`(sha256은 서버·RapidOCR 3.10.0 배포본과 같음, 출처·Apache-2.0 고지 `NOTICE.md`), 앱은 `Resources/ConsoleOcr/ConsoleOcrModels.asset` 하나(모델 셋 + 패키지 `Data/` 인식 사전, 메뉴 Scrun → Console OCR → Link Phone Reader Models)로만 불러옴. `modelVersion` = `consoleocr-0.2.0+yolox_nano_7seg+ch_PP-OCRv5_det_mobile+korean_PP-OCRv5_rec_mobile`(서버 상한 64 → 128)
  - 패키지 리뷰 반영(0.2.0): `ConsoleReader.ReadAsync`·`WarmupAsync`(앞뒤 처리는 백그라운드 스레드, 모델은 메인 스레드에서 Schedule + `JobHandle.ScheduleBatchedJobs` 뒤 `ReadbackAndCloneAsync`로 기다림), 예열에서 인식 사전·모델 출력 칸 수 검사(읽을 때도), `ConsoleOcrModels`(ScriptableObject), 극단 비율 사진은 그 장만 못 읽음, 5천만 픽셀 넘는 사진은 픽셀 변환 전에 "못 엶", `Dispose` 두 번 막기, 단계별 메인 스레드 막힌 시간(`ReadStats.MainSeconds·MainMaxSeconds`). 대조 다시 돌림: 합성 252장 최종 값 252/252 같음, 묶음 32/32(결과 값 안 바뀜)
  - ③ 앱 흐름: E-04 → 폰 읽기(E-05 "계기판 숫자를 읽고 있어요") → E-05b 폰 값 → 맞아요 `device`(사진 + `read`) / 틀렸어요 `WRONG`·바로 카메라 / 못 읽음 E-07·읽을 수 없는 계기판 E-09(다시 찍기 3번 폰이 셈, 다 쓰면 저절로 `skip RETAKE_GIVEN_UP` + 시도 내역). 서버 값 검사와 같은 `Plausible`(30 km/h)을 폰도 봄. 마감은 종료 응답에 새로 넣은 `verificationDeadline`(서버 `RunSummary`)을 받아 둠. 에디터는 파일 이름 가짜 읽기(서버 가짜 OCR과 같은 약속), Fake Native "진짜 폰 읽기"로 모델도 돌림. 개발 빌드 사진 기록에 폰 값·시간·메인 최대 멈춤·모델 버전
  - 서버: `photo`·`confirm`·사용자 대기 OCR 실행기·`CONFIRM_REQUIRED`·`USER_REJECTED`·`CONFIRM_NOT_PENDING`·`decide`·`confirmed`·사진 OCR 지표(`scrun_ocr_*`, Grafana 패널은 `scrun_device_check_*`로) 지움, 검증 일꾼 2, Caddy는 `device`만 OCR 서비스로, k6 S4도 `device`로. DB 칸은 그대로(옛 줄은 과거 기록)
  - ⑥ EXIF: Swift `ScrunCamera.upright`가 EXIF 방향대로 픽셀을 돌리고 메타데이터 없이 다시 써서 보내는 JPEG엔 방향 태그가 없음(세우기 실패로 원본을 쓰면 `VerifyPhotos.Shrink`가 다시 압축해 태그가 빠짐 → 서버·폰 같은 픽셀). 그래도 태그가 있으면 `ConsolePhoto`가 OpenCV처럼 돌림(1–8 시험)
  - ⑦ 화면 멈춤(이 노트북 에디터 EditMode, 참고값, 3번 잼): 합성 샘플 2장 읽기 0.82–2.24초, 그동안 프레임 간격 최대 24–35 ms, 메인 스레드 한 번 최대 18–27 ms(같은 사진을 메인 스레드에서 다 하면 한 장 0.35–0.43초 통째로 막힘). 비동기가 동기보다 느린 건 모델 호출마다 메인 스레드로 넘기는 왕복·작업 스레드 경쟁(가설). 예열 0.14–3.98초, 처음 돌린 때는 첫 모델 호출이 메인을 2.6초 막음 — 에디터 Burst 컴파일로 보임(가설, 아이폰은 AOT라 다를 것) → 아이폰에서 잼
  - 시험: Unity EditMode 609개 통과, pytest 546개 통과
- 11/30 앱 붙이기 리뷰 반영: 틀렸어요가 끝없이 쌓여 시도 내역이 서버 상한(20)을 넘으면 `device`·`skip`이 거절돼 화면에 갇히던 것 → 서버는 거절하지 않고 최근 20개만, 앱도 최근 20개만 보냄. 시도가 있으면 안내에서 나가도 `RETAKE_GIVEN_UP`, 패키지에서 한 장 읽다 난 예외는 그 장을 못 읽음으로(서버와 같게), 목록·상세 마감은 헬퍼로, Grafana·경보 응답 p95에서 `device`(업로드 포함) 뺌·검증 패널 설명, 옛 예시 파일·unity_map 옛 줄 정리. EditMode 610·pytest 통과
- **배포 순서**: 서버 먼저(새 앱의 modelVersion 82자를 받게), 그 뒤 팀 아이폰에 새 빌드를 다시 설치(옛 빌드는 `photo`·`confirm`이 404 → 계기판 인증 불가, 건너뛰기만 됨)
- 출시 전 남은 것(리뷰): 마감을 폰 시계로 판단 → 서버 시각과 차이 보정, 모델 올리기(`new ConsoleReader`)도 메인 스레드 → 아이폰 `main_max_ms`로 확인, 오픈소스 고지 화면(PP-OCR Apache-2.0, `NOTICE.md`), DISCARDED·RUN_NOT_FOUND면 같은 요청을 다시 보내지 않게
- 남은 3단계: ④ 실사진 대조(맥 `speedlab/ocr/data/`) ⑤ **아이폰 15에서**: 값 대조(IL2CPP·ARM, Unity `LoadImage`가 iOS에서도 같은 픽셀인지), 준비·예열·읽기 시간, 화면 끊김(개발 빌드 `meta.json`의 `main_max_ms`), 앱 크기(모델 약 22 MB). 노션 API 명세에서 `photo`·`confirm` 줄 지우고 `device` 줄 올리기(`scripts/notion_pages.py`)
- **2단계 비교 자료**: [0089-phone-ocr-options.html](0089-phone-ocr-options.html)(11/30). 추천 A(Unity 추론 패키지 Sentis + C# 규칙: 세 모델 연산 32종이 지원 목록에 있음, Windows에서 개발·서버 대조), 서버와 갈리면 A′(같은 C#에 추론만 ONNX Runtime Unity 플러그인). 서버 RapidOCR의 숨은 단계(긴 변 2000으로 줄이기, 위아래 채우기, 인식 묶음 정렬)도 폰이 따라 해야 함. 다음: 민재가 고름 → 노트북에서 세 모델을 Unity로 불러 서버와 같은 입력으로 출력 비교(통과 기준은 가설: 글자열 모두 같고 문턱 뒤 다른 픽셀 0.1% 미만). 실사진 `speedlab/ocr/data/`는 이 노트북에 없음(맥)

## 문서
- `docs/api/README.md`(판정은 서버 절: 읽기는 폰, 서버 검증 뒤 미인증 될 수 있음, 경험치 "줄지 않음" 예외), 노션 API 명세, `docs/product/console_ocr.md`(폰·서버 비교 결과), `docs/unity/unity_map.md`(인증 화면 흐름), 계획 0072 상태
