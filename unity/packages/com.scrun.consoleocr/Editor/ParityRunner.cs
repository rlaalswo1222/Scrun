// 서버 대조 시험(계획 0089 3단계): speedlab/ocr/unity_parity/dump_pipeline.py가 남긴 사진(서버가 디코드한 BGR 그대로)을
// C# ConsoleReader로 읽어 결과를 JSON으로 남긴다. 비교는 compare_pipeline.py.
// 배치 모드: Unity.exe -batchmode -nographics -projectPath <프로젝트> -executeMethod Scrun.ConsoleOcr.Editor.ParityRunner.Run
//   -ref <dump 폴더> [-backend CPU] [-models Assets/Models] [-jpeg 1] [-tensors 이름,이름] -quit
// 결과: <dump>/unity_result.json (+ -tensors면 <dump>/tensors_cs/<이름>/NNN_<모델>_in.bin)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Unity.InferenceEngine;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Scrun.ConsoleOcr.Editor
{
    public static class ParityRunner
    {
        [Serializable] class MPhoto { public string name; public string jpg; public string raw; public int w; public int h; }
        [Serializable] class MBatch { public string name; public string[] photos; }
        [Serializable] class Manifest { public MPhoto[] photos; public MBatch[] batches; }

        const string KeysAsset = "Packages/com.scrun.consoleocr/Data/korean_PP-OCRv5_rec_mobile_keys.txt";

        static string Arg(string name, string fallback)
        {
            var a = Environment.GetCommandLineArgs();
            int k = Array.IndexOf(a, name);
            return k >= 0 && k + 1 < a.Length ? a[k + 1] : fallback;
        }

        public static void Run()
        {
            string refDir = Arg("-ref", null);
            var backend = (BackendType)Enum.Parse(typeof(BackendType), Arg("-backend", "CPU"));
            string models = Arg("-models", "Assets/Models");
            bool jpeg = Arg("-jpeg", "1") == "1";
            var tensors = new HashSet<string>((Arg("-tensors", "") ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
            var log = new StringBuilder();
            try
            {
                var man = JsonUtility.FromJson<Manifest>(File.ReadAllText(Path.Combine(refDir, "manifest.json")));
                var keys = AssetDatabase.LoadAssetAtPath<TextAsset>(KeysAsset);
                if (keys == null) throw new FileNotFoundException(KeysAsset);
                var det = AssetDatabase.LoadAssetAtPath<ModelAsset>($"{models}/ch_PP-OCRv5_det_mobile.onnx");
                var rec = AssetDatabase.LoadAssetAtPath<ModelAsset>($"{models}/korean_PP-OCRv5_rec_mobile.onnx");
                var seg = AssetDatabase.LoadAssetAtPath<ModelAsset>($"{models}/yolox_nano_7seg.onnx");
                var sw = Stopwatch.StartNew();
                using var reader = new ConsoleReader(det, rec, seg, keys.text, backend);
                double loadS = sw.Elapsed.TotalSeconds;

                var images = new Dictionary<string, Image>();
                var j = new Json();
                j.Open('{');
                j.Key("backend").Str(backend.ToString());
                j.Key("loadSeconds").Num(loadS);
                j.Key("photos").Open('[');
                foreach (var p in man.photos)
                {
                    var raw = File.ReadAllBytes(Path.Combine(refDir, p.raw));
                    var img = new Image(raw, p.w, p.h, PixelFormat.Bgr24);
                    images[p.name] = img;
                    int calls = 0;
                    if (tensors.Contains(p.name))
                    {
                        string td = Path.Combine(refDir, "tensors_cs", p.name);
                        Directory.CreateDirectory(td);
                        reader.SetInputTap((model, shape, data) =>
                        {
                            var bytes = new byte[data.Length * 4];
                            Buffer.BlockCopy(data, 0, bytes, 0, bytes.Length);
                            File.WriteAllBytes(Path.Combine(td, $"{calls:000}_{model}_in.bin"), bytes);
                            File.AppendAllText(Path.Combine(td, "shapes.txt"), $"{calls:000} {model} {string.Join(",", shape)}\n");
                            calls++;
                        });
                    }
                    else reader.SetInputTap(null);
                    var r = reader.ReadPhoto(img);
                    j.Open('{');
                    j.Key("name").Str(p.name);
                    WritePhoto(j, r, reader.LastLines);
                    if (jpeg && !string.IsNullOrEmpty(p.jpg) && File.Exists(p.jpg))
                    {
                        // 앱처럼 Texture2D.LoadImage로 디코드(아래 줄부터 RGBA) → 같은 읽기
                        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                        tex.LoadImage(File.ReadAllBytes(p.jpg));
                        var px = tex.GetPixels32();
                        var rgba = new byte[px.Length * 4];
                        for (int i = 0; i < px.Length; i++)
                        {
                            rgba[i * 4] = px[i].r;
                            rgba[i * 4 + 1] = px[i].g;
                            rgba[i * 4 + 2] = px[i].b;
                            rgba[i * 4 + 3] = px[i].a;
                        }
                        var uimg = new Image(rgba, tex.width, tex.height, PixelFormat.Rgba32, bottomUp: true);
                        UnityEngine.Object.DestroyImmediate(tex);
                        double mad = -1;
                        if (uimg.Width == img.Width && uimg.Height == img.Height)
                        {
                            long s = 0;
                            for (int i = 0; i < img.Mat.D.Length; i++) s += Math.Abs(img.Mat.D[i] - uimg.Mat.D[i]);
                            mad = (double)s / img.Mat.D.Length;
                        }
                        reader.SetInputTap(null);
                        var u = reader.ReadPhoto(uimg);
                        j.Key("unityJpeg").Open('{');
                        j.Key("w").Num(uimg.Width).Key("h").Num(uimg.Height).Key("meanAbsDiff").Num(mad);
                        j.Key("status").Str(u.Status.ToString()).Key("distance_m").NumOrNull(u.DistanceM).Key("duration_s").NumOrNull(u.DurationS);
                        j.Close('}');
                    }
                    j.Close('}');
                    log.AppendLine($"{p.name} {r.Status} {r.DistanceM} {r.DurationS} {r.Stats.TotalSeconds:F2}s");
                }
                reader.SetInputTap(null);
                j.Close(']');
                j.Key("batches").Open('[');
                foreach (var b in man.batches)
                {
                    var t0 = Stopwatch.StartNew();
                    var res = reader.Read(b.photos.Select(n => images[n]).ToList());
                    double sec = t0.Elapsed.TotalSeconds;
                    j.Open('{');
                    j.Key("name").Str(b.name);
                    j.Key("readCount").Num(res.Photos.Count);
                    j.Key("status").Str(res.Status.ToString()).Key("distance_m").NumOrNull(res.DistanceM).Key("duration_s").NumOrNull(res.DurationS);
                    j.Key("seconds").Num(sec);
                    j.Close('}');
                    log.AppendLine($"{b.name} {res.Photos.Count} {res.Status} {res.DistanceM} {res.DurationS} {sec:F2}s");
                }
                j.Close(']');
                j.Close('}');
                File.WriteAllText(Path.Combine(refDir, $"unity_result_{backend}.json"), j.ToString(), new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                log.AppendLine("ERROR " + ex);
            }
            File.WriteAllText(Path.Combine(refDir ?? ".", "unity_log.txt"), log.ToString());
            Debug.Log("[ConsoleOcrParity]\n" + log);
        }

        [Serializable] class GCase { public int i; public int pw; public int ph; public int w; public int h; }
        [Serializable] class GCases { public GCase[] cases; }

        // 후처리 단독 대조: geom_cases.py가 만든 확률 지도 → RapidOcr.DbPostProcess → <ref>/geom_cs.json
        // -executeMethod Scrun.ConsoleOcr.Editor.ParityRunner.Geometry -ref <폴더>
        public static void Geometry()
        {
            string refDir = Arg("-ref", null);
            var cases = JsonUtility.FromJson<GCases>(File.ReadAllText(Path.Combine(refDir, "geom.json"))).cases;
            var j = new Json();
            j.Open('{').Key("cases").Open('[');
            foreach (var c in cases)
            {
                var bytes = File.ReadAllBytes(Path.Combine(refDir, "geom", $"{c.i:000}.bin"));
                var pred = new float[bytes.Length / 4];
                Buffer.BlockCopy(bytes, 0, pred, 0, bytes.Length);
                var boxes = RapidOcr.DbPostProcess(pred, c.pw, c.ph, c.w, c.h, out var scores);
                j.Open('{').Key("i").Num(c.i).Key("boxes").Open('[');
                foreach (var b in boxes) j.Floats(b);
                j.Close(']').Key("scores").Open('[');
                foreach (var s in scores) j.Num(s);
                j.Close(']').Close('}');
            }
            j.Close(']').Close('}');
            File.WriteAllText(Path.Combine(refDir, "geom_cs.json"), j.ToString(), new UTF8Encoding(false));
        }

        static void WritePhoto(Json j, PhotoRead r, List<OcrLine> lines)
        {
            j.Key("status").Str(r.Status.ToString()).Key("distance_m").NumOrNull(r.DistanceM).Key("duration_s").NumOrNull(r.DurationS);
            j.Key("why").Str(r.Why);
            j.Key("seconds").Num(r.Stats.TotalSeconds).Key("detSeconds").Num(r.Stats.DetSeconds)
             .Key("recSeconds").Num(r.Stats.RecSeconds).Key("segSeconds").Num(r.Stats.SegSeconds)
             .Key("detBoxes").Num(r.Stats.Boxes).Key("segs").Num(r.Stats.Segs);
            j.Key("ocr").Open('{');
            j.Key("boxes").Open('[');
            foreach (var l in lines) j.Floats(l.Box);
            j.Close(']');
            j.Key("txts").Open('[');
            foreach (var l in lines) j.Str(l.Text);
            j.Close(']');
            j.Key("scores").Open('[');
            foreach (var l in lines) j.Num(l.Score);
            j.Close(']');
            j.Close('}');
            j.Key("regions").Open('[');
            foreach (var g in r.Regions)
            {
                j.Open('{');
                j.Key("box").Floats(g.Box).Key("rec").Str(g.Rec).Key("score").Num(g.RecScore).Key("kind").Str(g.Kind)
                 .Key("seg").Str(g.Seg).Key("number").Str(g.Number).Key("name").Str(g.Name).Key("how").Str(g.How)
                 .Key("agree").Bool(g.Agree);
                j.Key("cands").Open('[');
                foreach (var c in g.Cands) j.Str(c);
                j.Close(']');
                j.Close('}');
            }
            j.Close(']');
        }

        // 아주 작은 JSON 쓰개(JsonUtility는 null·중첩 배열을 못 씀)
        sealed class Json
        {
            readonly StringBuilder sb = new StringBuilder();
            bool needComma;

            void Sep()
            {
                if (needComma) sb.Append(',');
                needComma = true;
            }

            public Json Open(char c) { Sep(); sb.Append(c); needComma = false; return this; }
            public Json Close(char c) { sb.Append(c); needComma = true; return this; }
            public Json Key(string k) { Sep(); Esc(k); sb.Append(':'); needComma = false; return this; }
            public Json Str(string s) { Sep(); if (s == null) sb.Append("null"); else Esc(s); return this; }
            public Json Num(double v) { Sep(); sb.Append(v.ToString("R", CultureInfo.InvariantCulture)); return this; }
            public Json NumOrNull(int? v) { Sep(); sb.Append(v.HasValue ? v.Value.ToString(CultureInfo.InvariantCulture) : "null"); return this; }
            public Json Bool(bool v) { Sep(); sb.Append(v ? "true" : "false"); return this; }

            public Json Floats(float[] v)
            {
                Sep();
                sb.Append('[');
                for (int i = 0; i < v.Length; i++)
                {
                    if (i > 0) sb.Append(',');
                    sb.Append(((double)v[i]).ToString("R", CultureInfo.InvariantCulture));
                }
                sb.Append(']');
                return this;
            }

            void Esc(string s)
            {
                sb.Append('"');
                foreach (char c in s)
                {
                    if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                    else if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                    else sb.Append(c);
                }
                sb.Append('"');
            }

            public override string ToString() => sb.ToString();
        }
    }
}
