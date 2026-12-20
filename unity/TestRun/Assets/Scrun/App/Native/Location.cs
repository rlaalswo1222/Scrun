using UnityEngine;

namespace Scrun.App
{
    // 위치(계획 0115): 헬스장이 바뀌었는지 알아내는 데만 쓴다. 좌표는 폰에만 두고 서버로 보내지 않는다(GymPlaces).
    // 아이폰은 "앱을 사용하는 동안"만 묻는다(Swift ScrunLocation.swift). 권한 이름(PermissionKind)과 따로 둔 것은
    // 온보딩 권한 화면·권한 목록(필수 2·선택 2)에 섞이지 않게 하려고: 위치는 처음 맵에 들어갈 때 묻는다.
    public enum LocationAccess
    {
        NotDetermined, // 아직 안 물어봄 → RequestAsync가 시스템 팝업을 띄움
        Granted,       // 허용 + 정확한 위치
        Approximate,   // 허용했지만 "정확한 위치"를 끔(수 km 단위라 가까운 헬스장끼리 못 가림 → 장소 모름으로)
        Denied,        // 거부·제한(설정 앱에서만 바꿀 수 있음)
    }

    public sealed class LocationFix
    {
        public double Lat { get; }
        public double Lon { get; }
        public float AccuracyM { get; } // 수평 오차 반지름(m). 클수록 덜 믿음

        public LocationFix(double lat, double lon, float accuracyM)
        {
            Lat = lat;
            Lon = lon;
            AccuracyM = accuracyM;
        }
    }

    public interface ILocation
    {
        // 지금 권한. 팝업 없이 바로 답한다
        LocationAccess Access { get; }

        // 아직 안 물어봤으면 시스템 팝업을 띄우고 고를 때까지 기다린다. 이미 정해졌으면 그 상태 그대로
        Awaitable<LocationAccess> RequestAsync();

        // 지금 위치 한 번. timeoutSec 안에 못 얻으면(실내·권한 없음) 그때까지 얻은 가장 나은 값, 하나도 없으면 null
        Awaitable<LocationFix> FixAsync(float timeoutSec);
    }
}
