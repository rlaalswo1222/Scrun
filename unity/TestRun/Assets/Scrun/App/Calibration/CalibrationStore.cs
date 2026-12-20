using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Scrun.App
{
    // 보정 저장·불러오기(계획 0023 4번). 서버가 원본이고, 서버에 못 올린 보정은 이 폰에 남겨 두었다가 다시 올린다.
    // 다시 올리는 곳: 코스 입장이 "보정 없음"(409)일 때(CourseDetailScreen).
    // 불러오는 곳: 맵 입장이 된 직후 센서에 보정이 없으면(앱을 다시 켜면 센서 보정은 비어 있음, MapScreen) EnsureLoadedAsync.
    // 로그인이 끝나면(로그아웃·다른 계정 가입·재로그인 필요) 남긴 보정과 센서의 보정을 지운다: 다음 사람이 앞 사람 보정으로 달리거나 올리지 않게.
    // 헬스장마다(계획 0115): 보정은 장소 ID와 같이 올리고, 센서에 든 보정이 어느 장소 것인지 기억해(loadedPlace)
    // 다른 헬스장에 들어가면 비우고 그곳 것을 받는다. 장소 ID는 PlaceCheck.Current(맵 입장·재보정 앞에서 정함)
    // EnsureLoadedAsync 결과(계획 0035 리뷰: 센서 준비 화면이 "다시 시도"와 "다시 보정"을 가르는 데 씀)
    public enum CalibrationLoad
    {
        Loaded,      // 센서에 보정이 있음(원래 있었거나 이 폰·서버에서 넣음)
        NotOnServer, // 서버에도 없음 → 다시 보정
        Unreadable,  // 서버 보정을 이 앱이 못 읽음(옛 모양) → 다시 보정
        Cancelled,   // 기다리는 사이 로그인이 바뀜(넣지 않음, 로그인 쪽이 화면을 옮김)
    }

    public static class CalibrationStore
    {
        const string PendingKey = "Scrun.Calibration.Pending";
        const string PendingPlaceKey = "Scrun.Calibration.PendingPlace";

        // 센서에 든 보정의 장소(null = 장소 없는 보정이거나 어디 것인지 모름). 센서 보정처럼 앱을 다시 켜면 비어 있음
        static string loadedPlace;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Hook()
        {
            loadedPlace = null;
            Session.Cleared -= OnLoginEnded;
            Session.Cleared += OnLoginEnded;
        }

        static void OnLoginEnded()
        {
            ClearPending();
            loadedPlace = null;
            try { Native.Speed.ClearCalibration(); }
            catch (System.Exception e) { Debug.LogWarning("[보정] 로그아웃 때 센서 보정을 못 지움: " + e.Message); } // 센서 없는 빌드
        }

        // 센서에 이 장소의 보정이 들어 있나. placeId가 null(장소 모름)이면 어느 보정이든
        public static bool SensorHasFor(ISpeedSensor sensor, string placeId) =>
            sensor.HasCalibration && (placeId == null || loadedPlace == placeId);

        // 이 폰에 못 올린 보정이 이 장소 것인가(placeId null이면 어느 것이든)
        public static bool PendingFor(string placeId) => Pending != null && (placeId == null || PendingPlace == placeId);

        // 센서에 이 장소(placeId, null = 장소 모름)의 보정이 없으면 채운다: 다른 장소 보정이 들어 있으면 먼저 비움.
        // 이 폰에 못 올린 그 장소 보정이 있으면 그게 가장 새것이라 그것, 아니면 서버(GET, 장소를 주면 그곳 것만).
        // 서버에도 없거나 모양이 다르면(옛 버전) 그대로 두고 그 이유를 돌려준다. 서버 오류는 ApiException 그대로
        public static async Task<CalibrationLoad> EnsureLoadedAsync(ISpeedSensor sensor, string placeId = null)
        {
            if (SensorHasFor(sensor, placeId)) return CalibrationLoad.Loaded;
            // 다른 헬스장 보정이 들어 있어도 먼저 비우지 않는다(서버에서 못 받으면 그대로 남김, 계획 0115 리뷰).
            // 그동안 SensorHasFor가 false라 센서 준비(D-07)가 이 장소 보정을 기다리므로 다른 곳 보정으로 출발하지는 않음
            var pending = Pending;
            if (pending != null && PendingFor(placeId) && sensor.LoadCalibration(pending))
            {
                loadedPlace = PendingPlace;
                return CalibrationLoad.Loaded;
            }
            int epoch = Api.Session.Epoch;
            var rec = await Api.Users.GetCalibrationAsync(placeId);
            // 기다리는 사이 로그아웃·다른 계정으로 바뀌었으면 넣지 않음(앞 사람 보정이 되살아나지 않게)
            if (Api.Session.Epoch != epoch) return CalibrationLoad.Cancelled;
            if (SensorHasFor(sensor, placeId)) return CalibrationLoad.Loaded; // 다른 곳에서 이미 채움
            if (rec?.Model == null || rec.Model.Type == JTokenType.Null)
            {
                if (sensor.HasCalibration && placeId != null) // 이 헬스장 것이 서버에 없음 → 다른 곳 보정은 비움(보정 안내로 감)
                {
                    sensor.ClearCalibration();
                    loadedPlace = null;
                }
                return CalibrationLoad.NotOnServer;
            }
            var model = rec.Model.ToString(Newtonsoft.Json.Formatting.None);
            if (sensor.LoadCalibration(model))
            {
                loadedPlace = rec.PlaceId ?? placeId;
                return CalibrationLoad.Loaded;
            }
            Debug.LogWarning("[보정] 서버 보정을 이 앱이 읽을 수 없음(버전이 다름) → 다시 보정해야 함");
            return CalibrationLoad.Unreadable;
        }

        // 보정 흐름이 끝나면 부른다(센서엔 방금 잰 보정이 들어 있음). 장소는 PlaceCheck.Current: 새 헬스장이면 여기서 장소를 만들어 폰에 저장.
        // 실패하면 이 폰에 남기고 예외를 그대로 던진다(화면은 "서버에 아직 못 올렸어요")
        public static async Task SaveAsync(string model)
        {
            // 틀린 모양은 장소를 만들기 전에 거름(남겨도 못 올리므로 남기지 않고 예외, 센서가 쓸 수 없는 점은 받지 않음)
            if (CalibrationModel.Parse(model) == null) throw new System.ArgumentException("보정 모양이 틀립니다.", nameof(model));
            var places = GymPlaceStore.Load();
            string placeId = PlaceCheck.PlaceIdForSave(places, System.DateTime.UtcNow);
            GymPlaceStore.Save();
            loadedPlace = placeId;
            var body = ToUpload(model, placeId);
            try
            {
                await Api.Users.PutCalibrationAsync(body);
                if (Pending != null && PendingPlace == placeId) ClearPending(); // 다른 헬스장의 못 올린 보정은 남김(입장 때 올림)
            }
            catch
            {
                SetPending(model, placeId); // 칸은 하나: 다른 헬스장의 못 올린 보정이 있었으면 이것으로 바뀜(둘 다 못 올리는 일은 드묾)
                throw;
            }
        }

        // "전에 보정한 곳이에요"인데 이 폰이 아는 헬스장이 없을 때(계획 0115): 서버의 가장 최근 보정을 이 장소 것으로 한 번 더 올린다
        // (서버는 이력으로 쌓으므로 원래 보정은 그대로 남음). 실패하면 ApiException 그대로
        public static async Task CopyToPlaceAsync(CalibrationRecord rec, string placeId)
        {
            if (rec?.Model == null || rec.Model.Type == JTokenType.Null) throw new System.ArgumentException("보정이 없습니다.", nameof(rec));
            await Api.Users.PutCalibrationAsync(new CalibrationUpload
            {
                Points = rec.Points ?? new System.Collections.Generic.List<CalibrationSummaryPoint>(),
                Model = rec.Model,
                Device = rec.Device ?? SystemInfo.deviceModel,
                PlaceId = placeId,
            });
        }

        // 남겨 둔 보정을 다시 올린다. 성공하면 지우고, 실패하면 남긴 채 예외(ApiException)
        public static async Task UploadPendingAsync()
        {
            var model = Pending;
            if (model == null) return;
            if (CalibrationModel.Parse(model) == null)
            {
                ClearPending(); // 예전 버전 등 올릴 수 없는 것
                return;
            }
            await Api.Users.PutCalibrationAsync(ToUpload(model, PendingPlace));
            ClearPending();
        }

        // 서버 요청 본문: points는 보여 주기용 요약, model은 원본 그대로, device는 폰 기종, placeId는 헬스장(없으면 null)
        public static CalibrationUpload ToUpload(string model, string placeId = null)
        {
            var m = CalibrationModel.Parse(model) ?? throw new System.ArgumentException("보정 모양이 틀립니다.", nameof(model));
            int measured = Mathf.RoundToInt(CalibrationLadder.StageSec - SpeedSensorBase.StageSkipSec);
            return new CalibrationUpload
            {
                Points = m.Points.Select(p => new CalibrationSummaryPoint
                {
                    SpeedKmh = (float)p.V,
                    Gait = p.Running ? "RUN" : "WALK",
                    DurationS = measured,
                }).ToList(),
                Model = JToken.Parse(model),
                Device = SystemInfo.deviceModel,
                PlaceId = placeId,
            };
        }

        public static string Pending => PlayerPrefs.GetString(PendingKey, null) is string s && s.Length > 0 ? s : null;
        public static string PendingPlace => PlayerPrefs.GetString(PendingPlaceKey, null) is string s && s.Length > 0 ? s : null;

        static void SetPending(string model, string placeId)
        {
            PlayerPrefs.SetString(PendingKey, model);
            if (placeId != null) PlayerPrefs.SetString(PendingPlaceKey, placeId);
            else PlayerPrefs.DeleteKey(PendingPlaceKey);
            PlayerPrefs.Save();
        }

        public static void ClearPending()
        {
            if (!PlayerPrefs.HasKey(PendingKey) && !PlayerPrefs.HasKey(PendingPlaceKey)) return;
            PlayerPrefs.DeleteKey(PendingKey);
            PlayerPrefs.DeleteKey(PendingPlaceKey);
            PlayerPrefs.Save();
        }

        // 테스트: 센서에 든 보정의 장소를 정함
        internal static void SetLoadedPlaceForTests(string placeId) => loadedPlace = placeId;
    }
}
