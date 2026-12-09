using System;
using System.Threading.Tasks;
using UnityEngine;

namespace Scrun.App
{
    // 지금 어느 헬스장인지(계획 0115). 맵 입장(코스 상세)·속도 재보정(마이) 앞에서 한 번 판단하고 Current에 둔다.
    // 보정 저장(CalibrationStore)과 맵의 보정 불러오기(MapScreen)가 Current를 쓴다.
    public enum PlaceKind
    {
        Unknown, // 위치를 못 씀(권한 없음·대략적 위치·못 얻음·오차 큼) → 지금처럼 가장 최근 보정
        Known,   // 이 폰이 아는 헬스장
        New,     // 아는 헬스장들과 멂(또는 아직 아는 곳이 없음)
    }

    public sealed class PlaceResult
    {
        public PlaceKind Kind { get; }
        public string PlaceId { get; } // Known일 때만
        public LocationFix Fix { get; }  // Known·New일 때

        PlaceResult(PlaceKind kind, string placeId, LocationFix fix)
        {
            Kind = kind;
            PlaceId = placeId;
            Fix = fix;
        }

        public static readonly PlaceResult Unknown = new PlaceResult(PlaceKind.Unknown, null, null);
        public static PlaceResult Known(string id, LocationFix fix) => new PlaceResult(PlaceKind.Known, id, fix);
        public static PlaceResult New(LocationFix fix) => new PlaceResult(PlaceKind.New, null, fix);

        // 서버에 보정을 물을 장소(아는 곳일 때만, 아니면 null = 장소와 상관없이 가장 최근 것)
        public string QueryPlaceId => Kind == PlaceKind.Known ? PlaceId : null;
    }

    // 맵 입장 전 보정 판단
    public enum EntryCalibration
    {
        Go,          // 쓸 보정이 있음 → 맵으로
        Calibrate,   // 보정 시트(C-03): 보정이 하나도 없거나 아는 헬스장인데 그곳 보정이 없음
        AskNewPlace, // "처음 보는 곳이에요" 시트: 새 헬스장인데 다른 곳 보정은 있음
    }

    public static class PlaceCheck
    {
        public const float FixTimeoutSec = 4f;   // 이 안에 못 얻으면 장소 모름(입장을 오래 막지 않게)
        public const double ReuseFixSec = 120;  // 2분 안에 얻은 위치는 다시 씀(시트에서 고른 뒤 다시 입장할 때 또 기다리지 않게. Swift도 2분 넘은 위치는 안 씀)
        public const float AskTimeoutSec = 60f; // 위치 팝업 답을 이만큼만 기다림(답이 안 오면 입장 버튼이 잠기지 않게, 모션 권한과 같은 생각)

        static LocationFix lastFix;
        static DateTime lastFixUtc;

        public static PlaceResult Current { get; private set; } = PlaceResult.Unknown;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Hook()
        {
            Reset();
            Session.Cleared -= Reset;
            Session.Cleared += Reset;
        }

        // 로그아웃·테스트: 이번 실행에서 판단한 장소·얻은 위치를 잊음
        public static void Reset()
        {
            Current = PlaceResult.Unknown;
            lastFix = null;
        }

        // askPermission이면 아직 안 물어봤을 때 시스템 팝업. 무엇이 실패해도 예외 없이 Unknown(입장을 막지 않음)
        public static async Task<PlaceResult> ResolveAsync(ILocation location, GymPlaces places, bool askPermission, DateTime utcNow)
        {
            try
            {
                var access = location.Access;
                if (access == LocationAccess.NotDetermined && askPermission) access = await location.RequestAsync();
                if (access != LocationAccess.Granted) return Current = PlaceResult.Unknown;
                var fix = lastFix != null && (utcNow - lastFixUtc).TotalSeconds < ReuseFixSec
                    ? lastFix
                    : await location.FixAsync(FixTimeoutSec);
                if (GymPlaces.Usable(fix) && fix != lastFix)
                {
                    lastFix = fix;
                    lastFixUtc = utcNow;
                }
                return Current = Decide(fix, places);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[장소] 위치를 못 읽어 장소 모름으로: " + e.Message);
                return Current = PlaceResult.Unknown;
            }
        }

        // 아직 안 물어봤으면 위치 팝업(덮개 없이 부름). 답이 안 오거나 실패하면 지금 상태 그대로(입장을 막지 않음)
        public static async Task AskIfNeededAsync(ILocation location)
        {
            try
            {
                if (location.Access != LocationAccess.NotDetermined) return;
                var ask = AsTask(location.RequestAsync());
                await Task.WhenAny(ask, Task.Delay(TimeSpan.FromSeconds(AskTimeoutSec)));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[장소] 위치 권한을 못 물음: " + e.Message);
            }
        }

        static async Task<LocationAccess> AsTask(Awaitable<LocationAccess> a) => await a;

        // 마이 "속도 재보정"(계획 0115): 위치를 새로 묻지 않고 마지막으로 쓴 헬스장으로 저장(없으면 장소 없는 보정)
        public static void UseLastPlace(GymPlaces places)
        {
            var last = places.LastUsed;
            Current = last != null ? PlaceResult.Known(last.Id, null) : PlaceResult.Unknown;
        }

        public static PlaceResult Decide(LocationFix fix, GymPlaces places)
        {
            if (!GymPlaces.Usable(fix)) return PlaceResult.Unknown;
            var m = places.Match(fix);
            return m != null ? PlaceResult.Known(m.Id, fix) : PlaceResult.New(fix);
        }

        // hasForPlace: 아는 헬스장의 보정이 있나(Known일 때만 봄). hasAny: 장소와 상관없이 보정이 있나
        public static EntryCalibration DecideEntry(PlaceKind kind, bool hasForPlace, bool hasAny) => kind switch
        {
            PlaceKind.Known => hasForPlace ? EntryCalibration.Go : EntryCalibration.Calibrate,
            PlaceKind.New => hasAny ? EntryCalibration.AskNewPlace : EntryCalibration.Calibrate,
            _ => hasAny ? EntryCalibration.Go : EntryCalibration.Calibrate,
        };

        // 보정을 저장할 장소 ID(CalibrationStore.SaveAsync). 새 헬스장이면 지금 위치로 장소를 만들어 폰에 저장하고 Current를 그 장소로.
        // 위치를 모르면 null(장소 없는 보정)
        public static string PlaceIdForSave(GymPlaces places, DateTime utcNow)
        {
            switch (Current.Kind)
            {
                case PlaceKind.Known:
                    places.Touch(Current.PlaceId, utcNow);
                    return Current.PlaceId;
                case PlaceKind.New:
                    var id = GymPlaces.NewId();
                    places.AddAnchor(id, Current.Fix, utcNow);
                    Current = PlaceResult.Known(id, Current.Fix);
                    return id;
                default:
                    return null;
            }
        }

        // "전에 보정한 곳이에요"(새 장소일 때만): 가장 가까운 아는 헬스장에 지금 위치를 기준점으로 더한다.
        // 아는 곳이 하나도 없으면(업데이트 뒤 처음·앱을 다시 깖) fallbackId(서버의 가장 최근 보정 장소, 없으면 새 ID)로 만든다
        public static string AdoptHere(GymPlaces places, string fallbackId, DateTime utcNow)
        {
            if (Current.Kind != PlaceKind.New) throw new InvalidOperationException("새 장소일 때만 씁니다.");
            var (nearest, _) = places.Nearest(Current.Fix);
            string id = nearest?.Id ?? fallbackId ?? GymPlaces.NewId();
            places.AddAnchor(id, Current.Fix, utcNow);
            Current = PlaceResult.Known(id, Current.Fix);
            return id;
        }

        internal static void SetCurrentForTests(PlaceResult r) => Current = r;
    }
}
