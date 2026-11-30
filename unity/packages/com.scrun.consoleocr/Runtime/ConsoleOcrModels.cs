using Unity.InferenceEngine;
using UnityEngine;

namespace Scrun.ConsoleOcr
{
    // 모델 셋 + 인식 사전을 한 덩어리로(리뷰: 따로 넘기면 다른 사전·모델이 짝지어질 수 있음).
    // 앱은 이 에셋 하나를 Resources에 두고 불러 ConsoleReader(models)로 만든다. 모델 파일 자체는 Resources 밖에 둬도
    // 이 에셋이 참조하므로 빌드에 들어간다.
    [CreateAssetMenu(menuName = "Scrun/Console OCR Models", fileName = "ConsoleOcrModels")]
    public sealed class ConsoleOcrModels : ScriptableObject
    {
        [Tooltip("PP-OCRv5 글자 찾기(ch_PP-OCRv5_det_mobile.onnx)")] public ModelAsset Det;
        [Tooltip("PP-OCRv5 한국어 인식(korean_PP-OCRv5_rec_mobile.onnx)")] public ModelAsset Rec;
        [Tooltip("YOLOX 7세그먼트(yolox_nano_7seg.onnx)")] public ModelAsset Seg;
        [Tooltip("인식 모델 ONNX 메타데이터 character(패키지 Data/korean_PP-OCRv5_rec_mobile_keys.txt)")] public TextAsset RecKeys;

        // 서버로 보내는 modelVersion(ADR-0016 5번): 패키지 버전 + 세 모델 파일 이름. 모델을 바꾸면 파일 이름을 바꾸는 규칙
        // (backend/app/console_ocr/models/README.md)이라 이름으로 구분된다
        public string Version =>
            $"consoleocr-{ConsoleReader.PackageVersion}+{Name(Seg)}+{Name(Det)}+{Name(Rec)}";

        static string Name(Object o) => o != null ? o.name : "none";

        public bool Complete => Det != null && Rec != null && Seg != null && RecKeys != null;
    }
}
