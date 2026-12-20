using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;

namespace Scrun.App
{
    // 이 폰이 아는 헬스장 목록(계획 0115, ADR-0005 "사람 × 헬스장마다 보정"). 좌표는 폰에만 둔다:
    // 서버엔 장소 ID(pl_…)만 보정에 붙여 올리고, 어디인지는 서버가 모른다.
    // 장소 하나 = ID + 기준점 몇 개. 지금 위치가 어떤 기준점과 SameRadiusM 안이면 그 장소.
    // 기준점은 "전에 보정한 곳이에요"를 눌렀을 때만 늘어난다(저절로 늘리면 옆 헬스장 쪽으로 조금씩 번질 수 있음).
    public sealed class GymPlace
    {
        public string Id;
        public List<GeoPoint> Anchors = new List<GeoPoint>();
        public long LastUsedTicks; // UTC. 마지막으로 이 장소로 달리거나 보정한 때
    }

    public struct GeoPoint
    {
        public double Lat;
        public double Lon;

        public GeoPoint(double lat, double lon)
        {
            Lat = lat;
            Lon = lon;
        }
    }

    public sealed class GymPlaces
    {
        // 숫자는 가설(헬스장 실내 위치 오차를 아이폰으로 재고 바꿈, 계획 0115 판정)
        public const double SameRadiusM = 200;   // 이 안이면 같은 헬스장
        public const float MaxAccuracyM = 150f;  // 오차가 이보다 크면 판단에 안 씀(장소 모름)
        public const int MaxAnchors = 5;         // 장소 하나의 기준점 수(첫 점은 남기고 그다음 오래된 것부터 버림)
        public const double AnchorMergeM = 30;   // 이미 있는 기준점과 이만큼 가까우면 새로 넣지 않음

        public List<GymPlace> Places = new List<GymPlace>();

        [JsonIgnore] public bool IsEmpty => Places.Count == 0;

        // 판단에 쓸 만한 위치인가(대략적 위치는 오차가 수 km라 여기서 걸러짐)
        public static bool Usable(LocationFix f) => f != null && f.AccuracyM > 0 && f.AccuracyM <= MaxAccuracyM
                                                     && !double.IsNaN(f.Lat) && !double.IsNaN(f.Lon);

        // 지금 위치와 가장 가까운 장소와 그 거리(기준점 중 가장 가까운 것). 장소가 없으면 (null, ∞)
        public (GymPlace place, double distanceM) Nearest(LocationFix f)
        {
            GymPlace best = null;
            double bestD = double.PositiveInfinity;
            foreach (var p in Places)
            {
                foreach (var a in p.Anchors)
                {
                    double d = GeoMath.DistanceM(a.Lat, a.Lon, f.Lat, f.Lon);
                    if (d < bestD)
                    {
                        bestD = d;
                        best = p;
                    }
                }
            }
            return (best, bestD);
        }

        // 같은 헬스장이면 그 장소, 아니면 null
        public GymPlace Match(LocationFix f)
        {
            var (p, d) = Nearest(f);
            return d <= SameRadiusM ? p : null;
        }

        public GymPlace Find(string id) => id == null ? null : Places.FirstOrDefault(p => p.Id == id);

        // 장소에 이 위치를 기준점으로 더한다. 장소가 없으면 그 ID로 새로 만든다
        public GymPlace AddAnchor(string id, LocationFix f, DateTime utcNow)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("장소 ID가 없습니다.", nameof(id));
            var p = Find(id);
            if (p == null)
            {
                p = new GymPlace { Id = id };
                Places.Add(p);
            }
            bool near = p.Anchors.Any(a => GeoMath.DistanceM(a.Lat, a.Lon, f.Lat, f.Lon) <= AnchorMergeM);
            if (!near)
            {
                p.Anchors.Add(new GeoPoint(f.Lat, f.Lon));
                if (p.Anchors.Count > MaxAnchors) p.Anchors.RemoveAt(1); // 처음 보정한 자리(0번)는 남김
            }
            p.LastUsedTicks = utcNow.Ticks;
            return p;
        }

        public void Touch(string id, DateTime utcNow)
        {
            var p = Find(id);
            if (p != null) p.LastUsedTicks = utcNow.Ticks;
        }

        // 마지막으로 달리거나 보정한 헬스장(마이 재보정이 저장할 곳). 없으면 null
        [JsonIgnore] public GymPlace LastUsed => Places.OrderByDescending(p => p.LastUsedTicks).FirstOrDefault();

        // 폰이 만드는 장소 ID: 서버 모양 ^pl_[A-Za-z0-9]{8,60}$ (backend schemas/user.py PLACE_ID_PATTERN)
        public static string NewId() => "pl_" + Guid.NewGuid().ToString("N").Substring(0, 16);

        public string ToJson() => JsonConvert.SerializeObject(this);

        // 깨졌거나 옛 모양이면 빈 목록(장소를 다시 배움, 기능을 막지 않음)
        public static GymPlaces Parse(string json)
        {
            if (string.IsNullOrEmpty(json)) return new GymPlaces();
            try
            {
                var g = JsonConvert.DeserializeObject<GymPlaces>(json) ?? new GymPlaces();
                g.Places = (g.Places ?? new List<GymPlace>())
                    .Where(p => p != null && !string.IsNullOrEmpty(p.Id) && p.Anchors != null && p.Anchors.Count > 0).ToList();
                return g;
            }
            catch (JsonException)
            {
                return new GymPlaces();
            }
        }
    }

    public static class GeoMath
    {
        const double EarthRadiusM = 6371000;

        // 두 위경도 사이 거리(m, 하버사인). 헬스장 구분(수백 m)에는 충분히 정확
        public static double DistanceM(double lat1, double lon1, double lat2, double lon2)
        {
            double r = Math.PI / 180;
            double dLat = (lat2 - lat1) * r, dLon = (lon2 - lon1) * r;
            double h = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
                       + Math.Cos(lat1 * r) * Math.Cos(lat2 * r) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
            return 2 * EarthRadiusM * Math.Asin(Math.Min(1, Math.Sqrt(h)));
        }
    }

    // 장소 목록을 이 폰에 저장(PlayerPrefs = iOS 앱 안 저장소, 앱 밖·서버로 안 나감).
    // 로그아웃·새 가입이면 지운다(Session.SignedOut): 같은 폰의 다음 사람이 앞 사람이 다닌 헬스장 위치를 못 보게.
    // 토큰 만료로 다시 로그인할 때는 남긴다(같은 사람이면 늘 가던 곳에서 또 묻지 않게)
    public static class GymPlaceStore
    {
        const string Key = "Scrun.GymPlaces.v1";
        static GymPlaces cache;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Hook()
        {
            cache = null; // 도메인 리로드를 꺼 둔 에디터: Play마다 다시 읽음
            Session.SignedOut -= Clear;
            Session.SignedOut += Clear;
        }

        public static GymPlaces Load() => cache ??= GymPlaces.Parse(PlayerPrefs.GetString(Key, ""));

        public static void Save()
        {
            if (cache == null) return;
            PlayerPrefs.SetString(Key, cache.ToJson());
            PlayerPrefs.Save();
        }

        public static void Clear()
        {
            cache = null;
            if (!PlayerPrefs.HasKey(Key)) return;
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save();
        }
    }
}
