# 서버 OCR 모델 셋을 Unity Inference Engine으로 돌려 같은 출력인지 (계획 0089 2단계, ADR-0016)

폰에서 계기판을 읽을 때 서버(onnxruntime)와 같은 값을 내는지 보는 시험. 모델 셋(PP-OCRv5 글자 찾기·한국어 인식, 우리 YOLOX 7세그먼트)에 **서버가 실제로 넣은 입력**을 그대로 Unity에 넣고 출력을 비교한다. 앞뒤 처리(사진 줄이기·영역 자르기·규칙)는 이 시험에 없음(C#으로 옮긴 뒤 따로 비교).

## 다시 하기 (Windows 노트북)
1. 저장소 `.venv`에 서버 OCR 패키지: `pip install onnxruntime==1.32.0 rapidocr==3.10.0` → `cd backend && ../.venv/Scripts/python -m app.console_ocr.fetch_models`(PP-OCR 모델 받기)
2. 사진: `speedlab/ocr/console_synth.py <폴더> 3 7 C:/Windows/Fonts/malgun.ttf`(합성) 또는 실사진
3. 서버 입력·출력 뽑기: `.venv/Scripts/python -I dump_server.py <dump 폴더> <사진들>` → 사진마다 `NNN_<모델>_in.bin`·`_out.bin`(float32)·`manifest.json`·`result.json`
4. 빈 Unity 6000.6.7f1 프로젝트(배치 모드 `-createProject`) + `Packages/manifest.json`에 `"com.unity.ai.inference": "2.6.1"`(이 편집기 권장판) + `Assets/Models/`에 ONNX 셋 + `Assets/Editor/OcrSpikeCompare.cs`
5. `Unity.exe -batchmode [-nographics] -projectPath <프로젝트> -executeMethod OcrSpike.Compare.Run -dump <dump 폴더> -backend CPU|GPUCompute -quit` → `<dump>/unity_<backend>.txt`

열려 있는 TestRun 프로젝트는 건드리지 않음(편집기가 뒤에 있으면 패키지를 안 받고 MCP가 끊김 → 빈 프로젝트 배치 모드가 편함).

## 결과 (11/30, 합성 사진 4장: `backend/tests/data/console_synth_sample.jpg` + 합성 3장)
- 가져오기: 세 모델 모두 오류 없음. 경고 4종(AveragePool `ceil_mode`·`count_include_pad`, MaxPool `ceil_mode`, Resize `cubic_coeff_a`)은 우리 파일 값이 Unity 기본값과 같아 영향 없음(onnx로 값 확인)
- **CPU·GPUCompute 둘 다 서버와 같음**: 글자 찾기 문턱 0.3 뒤 다른 픽셀 0개(4장, 약 177만 픽셀), 한국어 인식 CTC 글자열 40줄 모두 같음, YOLOX 점수 0.4 넘는 상자 바뀐 것 0개(20번). 출력 최대 차이 CPU 0.0002·GPU 비슷
- 시간(이 노트북, 참고만): CPU 글자 찾기 46 ms·인식 6줄 62 ms·YOLOX 9 ms(중앙값, 첫 번째는 준비로 느림). GPU는 첫 실행에 셰이더를 만들어 매우 느림 → 아이폰 시간은 맥에서 따로 잼
- 한계: 합성 사진뿐(실사진은 맥 `speedlab/ocr/data/`), 앞뒤 처리 빠짐

---

# 3단계: 앞뒤 처리·읽기 규칙을 C#으로 옮겨 서버와 최종 값 비교 (11/30)

모델 셋 바깥(사진 줄이기·글자 찾기 후처리·인식 묶음·`field.py`·`seg.py`·묶음 합치기)을 C#으로 옮긴 `ConsoleReader`가 서버(`backend/app/console_ocr`, RapidOCR 3.10.0, OpenCV 5.1.0)와 같은 거리·시간을 내는지 본다.

## 만든 것
- 패키지 `unity/packages/com.scrun.consoleocr/`(로컬 UPM, `com.unity.ai.inference` 2.6.1 의존)
  - `Runtime/`(asmdef `Scrun.ConsoleOcr`): `ConsoleReader`(모델 3개 `ModelAsset` + 인식 사전 글자 + 백엔드 → `Read(사진들)`·`ReadPhoto(사진)`, `Dispose`), `Image`(BGR·RGB·RGBA 바이트 + 가로·세로, 아래 줄부터도 받음), `RapidOcr`(RapidOCR 중 서버가 타는 길), `Geometry`(findContours·convexHull·minAreaRect·boxPoints·fillPoly·pyclipper 늘리기), `ImageOps`(resize 선형·면적, warpPerspective 3차), `SegReader`(YOLOX), `FieldRules`(field.py 규칙), `PyText`(파이썬 문자열 규칙)
  - `Data/korean_PP-OCRv5_rec_mobile_keys.txt`: 인식 모델 ONNX 메타데이터 `character`를 `splitlines()`한 11,945자(Unity 추론 패키지는 메타데이터를 안 읽음)
  - `Editor/ParityRunner.cs`(asmdef `Scrun.ConsoleOcr.Editor`): 배치 모드 대조 실행기
- 시험 스크립트(이 폴더): `dump_pipeline.py`(서버 기준값), `compare_pipeline.py`(비교), `geom_cases.py`(글자 찾기 후처리 단독 대조)

## 다시 하기
1. 합성 사진: `cd speedlab/ocr && ../../.venv/Scripts/python console_synth.py <합성 폴더> 44 11 C:/Windows/Fonts/malgun.ttf`
2. 서버 기준값: `.venv/Scripts/python -I speedlab/ocr/unity_parity/dump_pipeline.py <ref 폴더> <합성 폴더> [--tensors sample,s0000]`
   - 사진: `backend/tests/data/console_synth_sample.jpg` + 합성 + 앱 크기(합성·샘플을 긴 변 2048로 키워 JPEG 90) + 브래킷(앱 크기 앞 10장을 ×0.6·×1.4로 어둡게·밝게)
   - 사진마다 서버 `pool.serve`처럼 `cv2.imdecode(IMREAD_COLOR)` → 그 BGR을 `raw/<이름>.bgr`로, `ConsoleReader.read` 결과를 `result.json`에. 묶음은 `pool.read_job`(같은 값 두 장이면 멈춤) → `core.ocr.combine`
3. 빈 Unity 6000.6.7f1 프로젝트(2단계와 같은 것) `Packages/manifest.json`에 `"com.scrun.consoleocr": "file:<저장소>/unity/packages/com.scrun.consoleocr"` 추가, `Assets/Models/`에 ONNX 셋(`ch_PP-OCRv5_det_mobile.onnx`·`korean_PP-OCRv5_rec_mobile.onnx`·`yolox_nano_7seg.onnx`)
4. `Unity.exe -batchmode -nographics -projectPath <프로젝트> -executeMethod Scrun.ConsoleOcr.Editor.ParityRunner.Run -ref <ref 폴더> -backend CPU [-tensors sample,s0000] [-jpeg 0] -quit -logFile <로그>` → `<ref>/unity_result_CPU.json`(`-jpeg 1`이 기본: Unity `Texture2D.LoadImage`로 JPEG을 직접 디코드해 한 번 더 읽음)
5. `.venv/Scripts/python -I speedlab/ocr/unity_parity/compare_pipeline.py <ref 폴더> CPU`
6. 후처리 단독: `geom_cases.py <폴더> 1000 2` → `-executeMethod Scrun.ConsoleOcr.Editor.ParityRunner.Geometry -ref <폴더>` → `geom_cases.py <폴더> --compare`

## 결과 (11/30, 이 노트북 CPU 백엔드, 합성 사진만)
결과 파일: `result_pipeline_20261130_set1_cpu.txt`(합성 씨앗 11), `result_pipeline_20261130_set2_cpu.txt`(합성 씨앗 23, 60장), `result_geom_20261130.txt`

| | 세트 1 | 세트 2 |
|---|---|---|
| 사진(샘플 + 합성 + 앱 크기 + 브래킷) | 110장 (1 + 44 + 45 + 20) | 142장 (1 + 60 + 61 + 20) |
| 서버 READ | 92장 | 104장 |
| **최종 상태·거리·시간 같음(같은 BGR 픽셀)** | **110/110** | **142/142** |
| 글자 영역 상자·인식 글자·7세그먼트·숫자 후보·라벨 짝 다른 것 | 0 | 0 |
| 묶음(상태·거리·시간·읽은 장 수) 같음 | 16/16 | 16/16 |
| Unity JPEG 디코드로 최종 값이 달라진 사진 | 0/110(픽셀 차이 0) | 0/142(픽셀 차이 0) |

- 샘플 `console_synth_sample.jpg`: 서버·C# 모두 READ 6470 m·34:49(2089초)
- 모델 입력 비교(세트 1의 4장): 글자 찾기·YOLOX 입력은 값까지 같음. 인식 입력은 기운 상자를 펴는 3차 보간에서 0–255 기준 1 차이가 묶음당 0–12칸(반올림 경계, 아래)
- 인식 점수 최대 차이 0.002–0.011(모델 출력 float 차이 + 위 픽셀 차이). 문턱(0.3·0.8)을 넘나든 영역은 없었음
- 후처리 단독(무작위 확률 지도 1,400개, 상자 1,861개): 상자 좌표 모두 같음, 점수 차이 1e-16

### 서버와 같게 하느라 맞춘 것(처음 옮긴 뒤 다르던 곳)
- **OpenCV 5.x의 warpPerspective(INTER_CUBIC)는 1/32 고정소수점 표가 아니라 실수 좌표로 보간**(cv2 5.1.0과 대조로 확인). 고정소수점으로 옮겼을 때 기운 상자 한 칸에 1–2 차이가 1천여 개 → 실수 방식으로 바꾼 뒤 반올림 경계 ±1만 남음(서버 정확한 내부 순서는 원본 코드를 못 봐 추정, 0.01% 아래)
- **minAreaRect·convexHull·findContours·fillPoly는 OpenCV 5.x 원본 코드를 줄 단위로 옮김**: 축에 붙은 상자도 OpenCV는 float 오차로 211.99997처럼 내고 pyclipper가 그걸 0 쪽으로 버려 211이 됨 → 정확히 212를 내면 상자가 한 칸 밀려 인식 글자가 바뀜(세트 2의 1장). 윤곽 점 순서·껍질 시작점·float 계산 순서까지 같아야 같은 오차가 남
- pyclipper(Clipper 6.4) 둥근 늘리기 + 끝의 합치기 정리(겹친·일직선 점 빼기, 맨 위 점 다음부터 내보냄)까지 옮김(무작위 상자 3천 개로 점 순서까지 pyclipper와 같음 확인)
- 면적 보간(INTER_AREA, YOLOX 입력): Mono가 float 식을 더 넓은 정밀도로 계산할 수 있어 한 단계씩 `(float)`로 끊음 → 값까지 같아짐
- numpy 2 규칙: float32 배열 × 파이썬 float는 float32끼리 곱(상자를 원본 좌표로 돌릴 때)

### 시간 (이 노트북 CPU 백엔드, 참고값 — 아이폰 아님)
- 사진 한 장: C# 중앙값 0.54–0.60초(글자 찾기 0.15·인식 0.16–0.17·7세그먼트 0.11–0.12초), 첫 장은 준비로 2.4–4.2초. 서버(onnxruntime 1스레드, 같은 노트북) 1.42초(세트 2의 1.72초는 Unity를 같이 돌려 느려진 값)
- 브래킷 세 장 묶음(같은 값 두 장이면 멈춤 → 2–3장 읽음): C# 중앙값 1.45–1.73초

## 한계·남은 것
- **합성 사진뿐**: 실사진(맥 `speedlab/ocr/data/`)으로 같은 대조를 다시 해야 함. 실사진은 윤곽 1,000개 넘는 잡음·극단 비율 등 합성에 없는 갈래를 탈 수 있음(옮겨는 뒀으나 대조 안 됨)
- 서버 디코드 `cv2.imdecode`는 JPEG EXIF 방향을 돌리고 Unity `Texture2D.LoadImage`는 안 돌림. 이번 사진엔 방향 태그가 없어 같았음 → 앱 촬영(Swift)이 방향 태그 없이(픽셀을 바로 세워) 저장하는지 확인 필요
- 아이폰(IL2CPP·ARM)에서 float 계산이 이 노트북(Mono·x64)과 같은지 기기에서 같은 대조를 돌려 봐야 함(대조 실행기를 앱 개발 메뉴로 옮기는 방법)
- 서버에서 예외가 나는 극단 비율 사진(긴 변 2000으로 줄이면 한 변이 0)은 C#도 `InvalidOperationException`을 던짐(서버는 503)

### 운영 OpenCV 판으로 다시 확인 (11/30 리뷰)
- 위 기준값은 노트북 `.venv`(cv2 5.1.0)로 떴는데 운영 OCR 컨테이너는 **cv2 5.0.0 · onnxruntime 1.32.0 · numpy 2.4.6 · aarch64**(11/30 `docker exec scrun-ocr-1`로 확인)
- `requirements.txt` 판만 깐 깨끗한 venv(cv2 5.0.0.93, x86)로 같은 BGR 픽셀(`raw/*.bgr`)을 다시 읽음: `recheck_cv2.py <ref> <ref2>` → **최종 상태·거리·시간 252/252, 영역(상자·인식 글자·7세그먼트·숫자·라벨) 252/252 같음** → C#도 운영 판과 같음
- 남은 것: ARM에서 같은지(운영 aarch64·아이폰). 아이폰은 앱 개발 빌드에서 같은 사진으로 대조(계획 0089 남은 3단계 ⑤)
