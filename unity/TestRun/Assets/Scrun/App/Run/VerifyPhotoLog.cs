using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Scrun.App
{
    // 개발 빌드 아이폰에서 계기판 인증 사진을 남긴다(계획 0085). 폰이 읽은(맞아요면 서버로 보낸) 바이트 그대로 + meta.json
    // (센서 값·폰이 읽은 값·"맞아요/틀렸어요"·서버 답, 계획 0089). 앱이 실제로 찍은 사진으로 OCR을 채점하려고 — 출시 빌드는
    // 아무것도 안 남김(BL-17 ③). 폰이 못 읽은 사진도 남김(못 읽는 사진이 채점에 가장 필요함).
    // 폴더: Documents/verify-photos/<UTC 시각>_<기록 ID 앞 8자>/ (찍은 사진 한 묶음 = 폴더 하나). 맥에서 꺼내기·채점은
    // speedlab/ocr/README.md "앱이 보낸 인증 사진으로 채점"(명령은 그 한 곳에만).
    // 저장이 실패해도(공간 부족 등) 경고만 남기고 인증은 그대로 진행한다.
    public sealed class VerifyPhotoLog
    {
        // 에디터·출시 빌드에서는 남기지 않음(RunEventLog와 같은 조건)
        public static bool Enabled => !Application.isEditor && Debug.isDebugBuild;
        public static string DefaultRoot => Path.Combine(Application.persistentDataPath, "verify-photos");

        public string Dir { get; }
        readonly JObject meta;

        VerifyPhotoLog(string dir, JObject meta)
        {
            Dir = dir;
            this.meta = meta;
        }

        // 폰이 읽기 직전. 남기지 않는 빌드면 null, 저장에 실패해도 null(인증은 계속).
        // exposureBiases: parts와 같은 순서의 노출(EV, VerifyPhotos.SendOrder). root·enabled는 테스트용
        public static VerifyPhotoLog Begin(string runId, IReadOnlyList<MultipartBody.FilePart> parts,
                                           IReadOnlyList<float> exposureBiases, RunStatsBody sensor,
                                           DateTime nowUtc, string root = null, bool? enabled = null)
        {
            if (!(enabled ?? Enabled) || parts == null || parts.Count == 0) return null;
            try
            {
                string id = runId ?? "";
                string name = nowUtc.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "_" +
                              (id.Length > 8 ? id.Substring(0, 8) : id);
                string dir = Path.Combine(root ?? DefaultRoot, name);
                if (Directory.Exists(dir)) dir += "_" + Guid.NewGuid().ToString("N").Substring(0, 4); // 같은 초에 두 번
                Directory.CreateDirectory(dir);
                var photos = new JArray();
                for (int i = 0; i < parts.Count; i++)
                {
                    var p = parts[i];
                    string file = Path.GetFileName(p.FileName); // 보낸 이름 그대로(console_0_ev+0.0.jpg, 0 EV에 가까운 것부터)
                    File.WriteAllBytes(Path.Combine(dir, file), p.Data);
                    var size = VerifyPhotos.JpegSize(p.Data);
                    photos.Add(new JObject
                    {
                        ["file"] = file,
                        ["ev"] = exposureBiases != null && i < exposureBiases.Count ? exposureBiases[i] : (float?)null,
                        ["bytes"] = p.Data.Length,
                        ["width"] = size?.width,
                        ["height"] = size?.height,
                    });
                }
                var meta = new JObject
                {
                    ["time_utc"] = Iso(nowUtc),
                    ["run_id"] = id,
                    ["device"] = SystemInfo.deviceModel,
                    ["app_version"] = Application.version,
                    ["sensor"] = StatsJson(sensor),
                    ["photos"] = photos,
                    ["phone"] = null,       // 폰이 읽은 결과(PhoneRead)
                    ["answers"] = new JArray(),
                    ["confirmed"] = null,   // E-05b "맞아요"(true)면 phone 값이 정답, "틀렸어요"(false)면 오독
                };
                var log = new VerifyPhotoLog(dir, meta);
                log.Save();
                return log;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[인증 사진] 남기지 못함: " + e.Message);
                return null;
            }
        }

        // 폰 읽기 결과(모델 버전·걸린 시간·메인 스레드를 막은 가장 긴 시간 포함, 아이폰 시간 재기)
        public void Phone(PhoneRead r, string modelVersion)
        {
            if (r == null) return;
            meta["phone"] = new JObject
            {
                ["status"] = r.Status.ToString().ToUpperInvariant(),
                ["distance_m"] = r.DistanceM,
                ["duration_s"] = r.DurationS,
                ["seconds"] = Math.Round(r.Seconds, 3),
                ["main_max_ms"] = Math.Round(r.MainMaxSeconds * 1000, 1),
                ["photos_read"] = r.PhotosRead,
                ["model_version"] = modelVersion,
            };
            Save();
        }

        // 서버 답(맞아요 뒤 판정). console은 서버가 저장한 계기판 값(= 폰 값)
        public void Answer(VerificationResult r, DateTime nowUtc)
        {
            if (r == null) return;
            Add(new JObject
            {
                ["time_utc"] = Iso(nowUtc),
                ["status"] = r.Status,
                ["reason"] = r.Reason,
                ["console"] = StatsJson(r.Console),
            });
        }

        // 읽기·보내기 실패(폰 읽기 고장·네트워크·503 등). 사진은 남았지만 판정이 없음
        public void Failed(string error, DateTime nowUtc)
        {
            Add(new JObject
            {
                ["time_utc"] = Iso(nowUtc),
                ["error"] = error,
            });
        }

        // E-05b 맞아요(true)·틀렸어요(false)
        public void Confirm(bool correct)
        {
            meta["confirmed"] = correct;
            Save();
        }

        void Add(JObject answer)
        {
            ((JArray)meta["answers"]).Add(answer);
            Save();
        }

        void Save()
        {
            try
            {
                File.WriteAllText(Path.Combine(Dir, "meta.json"), meta.ToString(Formatting.Indented));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[인증 사진] meta.json을 못 씀: " + e.Message);
            }
        }

        static string Iso(DateTime utc) => utc.ToString("o", CultureInfo.InvariantCulture);

        static JToken StatsJson(RunStatsBody s) =>
            s == null ? JValue.CreateNull() : new JObject { ["distance_m"] = s.DistanceM, ["duration_s"] = s.DurationS };
    }
}
