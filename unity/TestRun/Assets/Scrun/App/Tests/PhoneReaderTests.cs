using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using NUnit.Framework;
using Scrun.ConsoleOcr;
using UnityEngine;
using UnityEngine.TestTools;
using Debug = UnityEngine.Debug;

namespace Scrun.App.Tests
{
    // 진짜 폰 읽기(계획 0089): 저장소의 모델 셋을 Resources 에셋으로 불러 서버 대조에 쓴 합성 사진을 읽는다.
    // 서버(backend/tests/data/console_synth_sample.jpg) 기준값: READ 6470 m · 2089초(speedlab/ocr/unity_parity/README.md)
    public class PhoneReaderTests
    {
        static string SamplePath => Path.GetFullPath(Path.Combine(Application.dataPath, "../../../backend/tests/data/console_synth_sample.jpg"));

        [Test]
        public void Models_asset_links_all_three_models_and_keys()
        {
            var m = Resources.Load<ConsoleOcrModels>(DevicePhoneReader.ModelsResource);
            Assert.IsNotNull(m, "메뉴 Scrun → Console OCR → Link Phone Reader Models");
            Assert.IsTrue(m.Complete);
            Assert.AreEqual("consoleocr-" + ConsoleReader.PackageVersion + "+yolox_nano_7seg+ch_PP-OCRv5_det_mobile+korean_PP-OCRv5_rec_mobile", m.Version);
            Assert.LessOrEqual(m.Version.Length, 128); // 서버 DeviceRead.modelVersion 상한
        }

        // 앱 길: 준비(모델 올리기·예열) → 사진 풀기(메인) → 앞뒤 처리(백그라운드)·모델(메인, 비동기로 기다림).
        // 그동안 메인 스레드 한 번의 가장 긴 멈춤을 잰다(참고값, 이 PC·에디터)
        [UnityTest]
        public IEnumerator Device_reader_reads_sample_like_server_without_blocking_main_thread()
        {
            if (!File.Exists(SamplePath)) Assert.Ignore("합성 샘플 사진이 없음: " + SamplePath);
            byte[] jpg = File.ReadAllBytes(SamplePath);
            var reader = new DevicePhoneReader();
            try
            {
                var gaps = new List<double>();
                var prep = reader.PrepareAsync();
                yield return Wait(prep, gaps);
                prep.GetAwaiter().GetResult();
                double prepMax = Max(gaps);
                gaps.Clear();
                var read = reader.ReadAsync(new[] { new MultipartBody.FilePart("console_0_ev0.0.jpg", jpg), new MultipartBody.FilePart("console_1_ev-1.5.jpg", jpg) });
                yield return Wait(read, gaps);
                var r = read.GetAwaiter().GetResult();
                Debug.Log($"[폰 읽기 시험] 준비 {reader.LoadSeconds:0.00}초 + 예열 {reader.WarmupSeconds:0.00}초(준비 중 프레임 간격 최대 {prepMax * 1000:0}ms), " +
                          $"읽기 {r.Seconds:0.00}초 {r.PhotosRead}장, 메인 스레드 한 번 최대 {r.MainMaxSeconds * 1000:0.0}ms, " +
                          $"읽는 동안 프레임 간격 최대 {Max(gaps) * 1000:0}ms·{gaps.Count}프레임");
                Assert.AreEqual((PhoneReadStatus.Read, 6470, 2089), (r.Status, r.DistanceM.Value, r.DurationS.Value));
                // 두 번째 읽기(앱에서 다시 찍은 뒤와 같음): 첫 읽기의 남은 준비 비용을 뺀 시간
                gaps.Clear();
                var again = reader.ReadAsync(new[] { new MultipartBody.FilePart("console_0_ev0.0.jpg", jpg), new MultipartBody.FilePart("console_1_ev-1.5.jpg", jpg) });
                yield return Wait(again, gaps);
                var r2 = again.GetAwaiter().GetResult();
                Debug.Log($"[폰 읽기 시험] 두 번째 읽기 {r2.Seconds:0.00}초, 메인 스레드 한 번 최대 {r2.MainMaxSeconds * 1000:0.0}ms, " +
                          $"프레임 간격 최대 {Max(gaps) * 1000:0}ms·{gaps.Count}프레임");
                Assert.AreEqual((6470, 2089), (r2.DistanceM.Value, r2.DurationS.Value));
                Assert.AreEqual(2, r.PhotosRead); // 같은 값 두 장이면 멈춤
                Assert.Greater(gaps.Count, 4, "읽는 동안 프레임이 넘어가야 함");
                Assert.AreNotEqual("unknown", reader.ModelVersion);
            }
            finally
            {
                reader.Dispose();
            }
        }

        [Test]
        public void Sync_and_async_reads_give_same_values()   // 메인 스레드로 넘기는 길이 값을 바꾸지 않음(동기는 대조 실행기 길)
        {
            if (!File.Exists(SamplePath)) Assert.Ignore("합성 샘플 사진이 없음");
            var m = Resources.Load<ConsoleOcrModels>(DevicePhoneReader.ModelsResource);
            using var reader = new ConsoleReader(m);
            var img = ConsolePhoto.Decode(File.ReadAllBytes(SamplePath));
            var sw = Stopwatch.StartNew();
            var r = reader.Read(new[] { img });
            double first = sw.Elapsed.TotalSeconds;
            sw.Restart();
            reader.Read(new[] { img });
            Debug.Log($"[폰 읽기 시험] 동기(메인 스레드에서 다) 한 장 첫 {first:0.00}초·두 번째 {sw.Elapsed.TotalSeconds:0.00}초");
            Assert.AreEqual((ReadStatus.READ, 6470, 2089), (r.Status, r.DistanceM.Value, r.DurationS.Value));
            reader.Dispose();
            reader.Dispose(); // 두 번 불러도 됨(리뷰)
            Assert.Throws<System.ObjectDisposedException>(() => reader.Read(new[] { img }));
        }

        [Test]
        public void Too_large_photo_is_not_opened_without_allocating()
        {
            var img = new Scrun.ConsoleOcr.Image(new byte[3], 8000, 7000); // 5600만 픽셀 > 5천만: 픽셀 배열이 작아도 예외 없이 "못 엶"
            Assert.IsTrue(img.TooLarge);
        }

        static IEnumerator Wait(Task t, List<double> gaps)
        {
            var sw = Stopwatch.StartNew();
            var limit = Stopwatch.StartNew();
            while (!t.IsCompleted)
            {
                yield return null;
                gaps.Add(sw.Elapsed.TotalSeconds);
                sw.Restart();
                if (limit.Elapsed.TotalSeconds > 120) Assert.Fail("2분 안에 안 끝남");
            }
        }

        static double Max(List<double> xs)
        {
            double m = 0;
            foreach (var x in xs) if (x > m) m = x;
            return m;
        }
    }
}
