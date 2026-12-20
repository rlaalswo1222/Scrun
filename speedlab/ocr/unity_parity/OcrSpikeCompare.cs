// 계획 0089 2단계 시험: 서버(onnxruntime)가 모델 셋에 넣은 입력을 Unity Inference Engine으로 돌려 출력이 같은지 본다.
// 배치 모드: Unity.exe -batchmode -projectPath . -executeMethod OcrSpike.Compare.Run -dump <폴더> -backend CPU|GPUCompute -quit
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Unity.InferenceEngine;
using UnityEditor;
using UnityEngine;

namespace OcrSpike
{
    public static class Compare
    {
        [Serializable] class Entry { public int i; public string model; public string input; public int[] inShape; public int[] outShape; }
        [Serializable] class Manifest { public Entry[] items; }

        static string Arg(string name, string fallback)
        {
            var a = Environment.GetCommandLineArgs();
            int k = Array.IndexOf(a, name);
            return k >= 0 && k + 1 < a.Length ? a[k + 1] : fallback;
        }

        static float[] ReadBin(string path)
        {
            var bytes = File.ReadAllBytes(path);
            var f = new float[bytes.Length / 4];
            Buffer.BlockCopy(bytes, 0, f, 0, bytes.Length);
            return f;
        }

        static List<int> CtcArgmax(float[] o, int b, int t, int c)
        {
            // 한 줄(b)의 시간 칸마다 가장 큰 글자 번호 → 반복 합치기·빈칸(0) 빼기
            var seq = new List<int>();
            int prev = -1;
            for (int ti = 0; ti < t; ti++)
            {
                int off = (b * t + ti) * c, best = 0;
                float bv = o[off];
                for (int ci = 1; ci < c; ci++) if (o[off + ci] > bv) { bv = o[off + ci]; best = ci; }
                if (best != prev && best != 0) seq.Add(best);
                prev = best;
            }
            return seq;
        }

        public static void Run()
        {
            string dumpRoot = Arg("-dump", null);
            var backend = (BackendType)Enum.Parse(typeof(BackendType), Arg("-backend", "CPU"));
            var models = new Dictionary<string, string>
            {
                ["det"] = "Assets/Models/ch_PP-OCRv5_det_mobile.onnx",
                ["rec"] = "Assets/Models/korean_PP-OCRv5_rec_mobile.onnx",
                ["yolox"] = "Assets/Models/yolox_nano_7seg.onnx",
            };
            var workers = new Dictionary<string, Worker>();
            var sb = new StringBuilder();
            sb.AppendLine($"backend={backend}");
            var timing = new Dictionary<string, List<double>>();
            try
            {
                foreach (var kv in models)
                {
                    var asset = AssetDatabase.LoadAssetAtPath<ModelAsset>(kv.Value);
                    workers[kv.Key] = new Worker(ModelLoader.Load(asset), backend);
                    timing[kv.Key] = new List<double>();
                }
                foreach (var dir in Directory.GetDirectories(dumpRoot).OrderBy(d => d))
                {
                    var mf = Path.Combine(dir, "manifest.json");
                    if (!File.Exists(mf)) continue;
                    var man = JsonUtility.FromJson<Manifest>("{\"items\":" + File.ReadAllText(mf) + "}");
                    foreach (var e in man.items)
                    {
                        var stem = Path.Combine(dir, $"{e.i:000}_{e.model}");
                        var x = ReadBin(stem + "_in.bin");
                        var want = ReadBin(stem + "_out.bin");
                        using var input = new Tensor<float>(new TensorShape(e.inShape), x);
                        var w = workers[e.model];
                        var sw = System.Diagnostics.Stopwatch.StartNew();
                        w.Schedule(input);
                        using var outT = (w.PeekOutput() as Tensor<float>).ReadbackAndClone();
                        var got = outT.DownloadToArray();
                        sw.Stop();
                        timing[e.model].Add(sw.Elapsed.TotalMilliseconds);
                        string shapeOk = string.Join(",", outT.shape.ToArray()) == string.Join(",", e.outShape) ? "" : $" SHAPE {outT.shape} != [{string.Join(",", e.outShape)}]";
                        double maxd = 0, sum = 0;
                        int n = Math.Min(got.Length, want.Length);
                        for (int k = 0; k < n; k++) { double d = Math.Abs(got[k] - want[k]); sum += d; if (d > maxd) maxd = d; }
                        string extra = "";
                        if (e.model == "det")
                        {
                            int flip = 0;
                            for (int k = 0; k < n; k++) if ((got[k] > 0.3f) != (want[k] > 0.3f)) flip++;
                            extra = $" threshold0.3_flips={flip}/{n} ({100.0 * flip / n:F4}%)";
                        }
                        else if (e.model == "rec")
                        {
                            int B = e.outShape[0], T = e.outShape[1], C = e.outShape[2], same = 0;
                            for (int b = 0; b < B; b++) if (CtcArgmax(got, b, T, C).SequenceEqual(CtcArgmax(want, b, T, C))) same++;
                            extra = $" ctc_same={same}/{B}";
                        }
                        else if (e.model == "yolox")
                        {
                            int A = e.outShape[1], D = e.outShape[2], flip = 0, hits = 0;
                            for (int a = 0; a < A; a++)
                            {
                                float g = got[a * D + 4] * Enumerable.Range(5, D - 5).Max(c => got[a * D + c]);
                                float h = want[a * D + 4] * Enumerable.Range(5, D - 5).Max(c => want[a * D + c]);
                                if (h >= 0.4f) hits++;
                                if ((g >= 0.4f) != (h >= 0.4f)) flip++;
                            }
                            extra = $" boxes>=0.4: server={hits} flips={flip}";
                        }
                        sb.AppendLine($"{Path.GetFileName(dir)} {e.i:000} {e.model} in=[{string.Join(",", e.inShape)}] maxdiff={maxd:G4} meandiff={sum / Math.Max(1, n):G4}{extra}{shapeOk} ms={sw.Elapsed.TotalMilliseconds:F0}");
                    }
                }
                foreach (var kv in timing)
                    if (kv.Value.Count > 0)
                        sb.AppendLine($"time {kv.Key}: first={kv.Value[0]:F0}ms median={kv.Value.OrderBy(v => v).ElementAt(kv.Value.Count / 2):F0}ms n={kv.Value.Count}");
            }
            catch (Exception ex)
            {
                sb.AppendLine("ERROR " + ex);
            }
            finally
            {
                foreach (var w in workers.Values) w.Dispose();
            }
            var outPath = Path.Combine(dumpRoot, $"unity_{backend}.txt");
            File.WriteAllText(outPath, sb.ToString());
            Debug.Log("[OcrSpike]\n" + sb);
        }
    }
}
