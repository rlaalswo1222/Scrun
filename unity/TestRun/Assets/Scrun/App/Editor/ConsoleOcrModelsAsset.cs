using Scrun.ConsoleOcr;
using Unity.InferenceEngine;
using UnityEditor;
using UnityEngine;

namespace Scrun.App.Editor
{
    // 폰 읽기 모델 셋 에셋(Resources/ConsoleOcr/ConsoleOcrModels.asset, 계획 0089)을 만들거나 다시 잇는다.
    // 모델을 바꾸면(파일 이름을 바꾸는 규칙, backend/app/console_ocr/models/README.md) 여기 경로를 고치고 메뉴를 한 번 누른다.
    // 배치: Unity -batchmode -projectPath unity/TestRun -executeMethod Scrun.App.Editor.ConsoleOcrModelsAsset.Make -quit
    public static class ConsoleOcrModelsAsset
    {
        const string ModelDir = "Assets/Scrun/App/ConsoleOcr/Models";
        const string Keys = "Packages/com.scrun.consoleocr/Data/korean_PP-OCRv5_rec_mobile_keys.txt";
        const string AssetPath = "Assets/Scrun/App/Resources/ConsoleOcr/ConsoleOcrModels.asset"; // DevicePhoneReader.ModelsResource와 같게

        [MenuItem("Scrun/Console OCR/Link Phone Reader Models")]
        public static void Make()
        {
            var a = AssetDatabase.LoadAssetAtPath<ConsoleOcrModels>(AssetPath);
            bool created = a == null;
            if (created) a = ScriptableObject.CreateInstance<ConsoleOcrModels>();
            a.Det = Load<ModelAsset>($"{ModelDir}/ch_PP-OCRv5_det_mobile.onnx");
            a.Rec = Load<ModelAsset>($"{ModelDir}/korean_PP-OCRv5_rec_mobile.onnx");
            a.Seg = Load<ModelAsset>($"{ModelDir}/yolox_nano_7seg.onnx");
            a.RecKeys = Load<TextAsset>(Keys);
            if (created) AssetDatabase.CreateAsset(a, AssetPath);
            else EditorUtility.SetDirty(a);
            AssetDatabase.SaveAssets();
            Debug.Log($"[폰 읽기] {AssetPath} ({a.Version})");
        }

        static T Load<T>(string path) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new System.IO.FileNotFoundException(path);
    }
}
