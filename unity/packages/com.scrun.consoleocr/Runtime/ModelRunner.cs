using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Unity.InferenceEngine;
using Unity.Jobs;

namespace Scrun.ConsoleOcr
{
    // 모델 하나(ONNX → Unity Inference Engine). 입력 하나·출력 하나(float)만 쓴다.
    // 두 가지로 돈다:
    //  - Main == null: 부른 스레드에서 바로(Schedule + ReadbackAndClone, 막힘). 대조 실행기·시험
    //  - Main != null: 앞뒤 처리는 부른 스레드(백그라운드)에서 하고 모델만 메인 스레드로 넘긴다. Inference Engine의 Worker는
    //    메인 스레드에서만 쓴다고 보고(CPU 백엔드도 Burst 작업을 스케줄함, 가설), 메인 스레드에선 Schedule만 하고
    //    ReadbackAndCloneAsync로 계산이 끝나길 기다린다(Burst 작업은 작업 스레드에서 돌고 메인은 그동안 다음 프레임으로 감).
    //    메인을 막는 시간은 Schedule(층마다 작업 걸기)과 결과 복사뿐 → MainSeconds·MainMaxSeconds로 잰다
    internal sealed class ModelRunner : IDisposable
    {
        // 메인 스레드가 이만큼 답을 안 주면 포기(앱이 멈췄거나 플레이가 끝남). 정상은 한 번에 1초 안쪽
        static readonly TimeSpan MainWait = TimeSpan.FromSeconds(60);

        readonly Worker worker;
        bool disposed;

        // 앞 처리 비교용: 모델에 넣은 입력을 바깥으로 넘김(ParityRunner가 서버 입력과 비교). 앱에선 null
        internal Action<string, int[], float[]> OnInput;
        internal readonly string Name;

        // 모델을 돌릴 메인 스레드(ConsoleReader.ReadAsync가 읽는 동안만 넣음)
        internal SynchronizationContext Main;

        // 메인 스레드를 막은 시간(초): 모두 더한 것, 한 번에 가장 길게. ConsoleReader가 사진마다 0으로
        internal double MainSeconds, MainMaxSeconds;

        public ModelRunner(ModelAsset asset, BackendType backend, string name)
        {
            if (asset == null) throw new ArgumentNullException(name);
            worker = new Worker(ModelLoader.Load(asset), backend);
            Name = name;
        }

        // shape: NCHW. 돌려주는 값은 출력 모양과 납작한 값
        public float[] Run(int[] shape, float[] data, out int[] outShape)
        {
            if (disposed) throw new ObjectDisposedException(Name);
            OnInput?.Invoke(Name, shape, data);
            var main = Main;
            if (main == null || SynchronizationContext.Current == main)
            {
                var sw = Stopwatch.StartNew();
                using var input = new Tensor<float>(new TensorShape(shape), data);
                worker.Schedule(input);
                using var output = (worker.PeekOutput() as Tensor<float>).ReadbackAndClone();
                outShape = output.shape.ToArray();
                var r = output.DownloadToArray();
                Count(sw.Elapsed.TotalSeconds);
                return r;
            }
            var done = new TaskCompletionSource<(float[], int[])>(TaskCreationOptions.RunContinuationsAsynchronously);
            main.Post(_ => RunOnMain(shape, data, done), null);
            if (!done.Task.Wait(MainWait)) throw new TimeoutException($"{Name}: 메인 스레드가 모델을 돌리지 않음");
            var (values, s) = done.Task.Result;   // 실패면 AggregateException → 부른 쪽(ReadAsync)이 풂
            outShape = s;
            return values;
        }

        async void RunOnMain(int[] shape, float[] data, TaskCompletionSource<(float[], int[])> done)
        {
            try
            {
                if (disposed) throw new ObjectDisposedException(Name);
                var sw = Stopwatch.StartNew();
                Tensor<float> output;
                using (var input = new Tensor<float>(new TensorShape(shape), data))
                {
                    worker.Schedule(input);
                    output = worker.PeekOutput() as Tensor<float>;
                }
                JobHandle.ScheduleBatchedJobs();   // 걸어 둔 Burst 작업을 바로 작업 스레드로(안 하면 다음 비우기까지 놂)
                double scheduled = sw.Elapsed.TotalSeconds;
                Count(scheduled);
                using var copy = await output.ReadbackAndCloneAsync();   // 계산이 끝날 때까지 프레임을 넘김
                sw.Restart();
                var shapeOut = copy.shape.ToArray();
                var values = copy.DownloadToArray();
                Count(sw.Elapsed.TotalSeconds);
                done.TrySetResult((values, shapeOut));
            }
            catch (Exception e)
            {
                done.TrySetException(e);
            }
        }

        void Count(double s)
        {
            MainSeconds += s;
            if (s > MainMaxSeconds) MainMaxSeconds = s;
        }

        public void Dispose()
        {
            if (disposed) return;   // 두 번 불러도 Worker는 한 번만 정리(리뷰)
            disposed = true;
            worker.Dispose();
        }
    }
}
