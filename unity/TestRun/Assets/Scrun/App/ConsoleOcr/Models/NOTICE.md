# 폰 계기판 읽기 모델 (계획 0089, ADR-0016)

앱이 계기판 사진을 폰에서 읽는 데 쓰는 ONNX 셋. 서버(`backend/app/console_ocr`)와 **같은 파일**이다(sha256이 같아야 서버 검증과 같은 값을 읽음).
앱은 `Resources/ConsoleOcr/ConsoleOcrModels.asset`(메뉴 Scrun → Console OCR → Link Phone Reader Models로 만듦)을 통해서만 불러온다.

| 파일 | 무엇 | 출처·버전 | 라이선스 | sha256 |
|---|---|---|---|---|
| `ch_PP-OCRv5_det_mobile.onnx` | 글자 영역 찾기 | PaddleOCR PP-OCRv5(Baidu), ONNX 변환은 RapidOCR 3.10.0 배포본(`modelscope.cn/models/RapidAI/RapidOCR/resolve/v3.10.0/onnx/PP-OCRv5/det/`) | Apache-2.0 | `4d97c44a20d30a81aad087d6a396b08f786c4635742afc391f6621f5c6ae78ae` |
| `korean_PP-OCRv5_rec_mobile.onnx` | 한국어 글자 인식 | PaddleOCR PP-OCRv5(Baidu), RapidOCR 3.10.0 배포본(`…/v3.10.0/onnx/PP-OCRv5/rec/`). 인식 사전은 패키지 `com.scrun.consoleocr` `Data/korean_PP-OCRv5_rec_mobile_keys.txt`(이 ONNX 메타데이터 `character`) | Apache-2.0 | `cd6e2ea50f6943ca7271eb8c56a877a5a90720b7047fe9c41a2e541a25773c9b` |
| `yolox_nano_7seg.onnx` | 7세그먼트 숫자 | 팀이 학습(11/17 지환, YOLOX-Nano 구조를 처음부터 학습, `backend/app/console_ocr/models/README.md`) | 가중치는 팀 소유. 학습 코드 YOLOX(Megvii)는 Apache-2.0, 학습 데이터 Roboflow `7segmentrecognition_v3`는 퍼블릭 도메인 | `4bbedaaea0f88e10095724d3797dc7a49b27c3d0461b4c0f1fe42447a4af22ee` |

## 고지 (Apache License 2.0)
- PaddleOCR — Copyright (c) PaddlePaddle Authors. https://github.com/PaddlePaddle/PaddleOCR
- RapidOCR — Copyright (c) RapidOCR Authors. https://github.com/RapidAI/RapidOCR (모델 가중치의 저작권은 Baidu·PaddleOCR 권리자, RapidOCR `MODEL_LICENSES.md`)
- 라이선스 전문: https://www.apache.org/licenses/LICENSE-2.0
- **출시 전 할 일**: 앱 안 "오픈소스 라이선스" 화면에 위 두 줄과 Apache-2.0 전문을 넣는다(Apache-2.0 4조: 배포할 때 라이선스 사본을 함께). 화면은 아직 없음

## 바꿀 때
- 서버 모델과 함께 바꾼다(파일 이름에 날짜·버전, 표·sha256 갱신). 앱이 보내는 `modelVersion`은 패키지 버전 + 세 파일 이름이라 저절로 바뀜
- 바꾼 뒤 `speedlab/ocr/unity_parity/README.md` 대조를 다시 돌린다
