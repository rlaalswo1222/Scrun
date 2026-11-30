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
