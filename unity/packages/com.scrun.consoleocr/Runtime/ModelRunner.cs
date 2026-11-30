using System;
using Unity.InferenceEngine;

namespace Scrun.ConsoleOcr
{
    // 모델 하나(ONNX → Unity Inference Engine). 입력 하나·출력 하나(float)만 쓴다.
    internal sealed class ModelRunner : IDisposable
    {
        readonly Worker worker;

        // 앞 처리 비교용: 모델에 넣은 입력을 바깥으로 넘김(ParityRunner가 서버 입력과 비교). 앱에선 null
        internal Action<string, int[], float[]> OnInput;
        internal readonly string Name;

        public ModelRunner(ModelAsset asset, BackendType backend, string name)
        {
            if (asset == null) throw new ArgumentNullException(name);
            worker = new Worker(ModelLoader.Load(asset), backend);
            Name = name;
        }

        // shape: NCHW. 돌려주는 값은 출력 모양과 납작한 값
        public float[] Run(int[] shape, float[] data, out int[] outShape)
        {
            OnInput?.Invoke(Name, shape, data);
            using var input = new Tensor<float>(new TensorShape(shape), data);
            worker.Schedule(input);
            using var output = (worker.PeekOutput() as Tensor<float>).ReadbackAndClone();
            outShape = output.shape.ToArray();
            return output.DownloadToArray();
        }

        public void Dispose() => worker.Dispose();
    }
}
