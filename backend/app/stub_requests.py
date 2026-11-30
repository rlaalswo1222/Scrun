"""모든 API를 한 번씩 부르는 예시 요청 표. 테스트(tests/test_contract.py)와 예시 내보내기(scripts/export_openapi.py)가 같이 쓴다."""
import re
from typing import Optional

# (동작, 주소, 본문, 기대 상태). 새 API를 만들면 여기 한 줄 추가(빠지면 test_all_operations_listed 실패). 본문 "PHOTO"는 사진 파일 업로드, "DEVICE"는 사진 + read 칸(폰이 읽은 값)
CALLS = [
    ("POST", "/v1/auth/kakao", {"kakaoAccessToken": "k_1", "deviceId": "6F1A2B3C-0000-4000-8000-000000000001"}, 200),
    ("GET", "/v1/agreements", None, 200),
    ("POST", "/v1/auth/signup", {"agreedIds": ["terms", "privacy", "age14"], "nickname": "새벽러너", "heightCm": 175, "weightKg": 70}, 201),
    ("POST", "/v1/auth/refresh", {"refreshToken": "r"}, 200),
    ("POST", "/v1/auth/logout", {"refreshToken": "r"}, 204),
    ("GET", "/v1/users/nickname/check?nickname=새벽러너", None, 200),
    ("GET", "/v1/users/me", None, 200),
    ("PATCH", "/v1/users/me", {"heightCm": 180}, 200),
    ("DELETE", "/v1/users/me", None, 204),
    ("GET", "/v1/users/me/settings", None, 200),
    ("PATCH", "/v1/users/me/settings", {"feedShareDefault": False}, 200),
    ("GET", "/v1/users/me/calibration", None, 200),
    ("PUT", "/v1/users/me/calibration",
     {"points": [{"speedKmh": 8, "gait": "RUN", "durationS": 20}], "model": {"runA": 1.0}, "device": "iPhone15,4"}, 200),
    ("GET", "/v1/users/me/weekly-goal", None, 200),
    ("PUT", "/v1/users/me/weekly-goal", {"targetCount": 4}, 200),
    ("GET", "/v1/home", None, 200),
    ("GET", "/v1/courses", None, 200),
    ("GET", "/v1/courses/crs_lake_loop", None, 200),
    ("POST", "/v1/courses/crs_lake_loop/entries", None, 201),
    ("POST", "/v1/runs", {"clientRunId": "c1", "mapInstanceId": "map_crs_lake_loop", "goal": {"type": "DISTANCE", "value": 3000},
                          "startedAt": "2026-11-06T10:00:00Z"}, 201),
    ("GET", "/v1/runs?month=2026-11", None, 200),
    ("GET", "/v1/runs/active", None, 200),
    ("GET", "/v1/runs/run_01HZX", None, 200),
    ("PATCH", "/v1/runs/run_01HZX", {"shared": False}, 200),
    ("PUT", "/v1/runs/run_01J00/samples", {"intervalS": 0.5, "speedsKmh": [8.0, 8.1]}, 204),
    ("POST", "/v1/runs/run_01J00/finish",
     {"endedAt": "2026-11-06T10:18:00Z", "sensor": {"distanceM": 3080, "durationS": 1080}}, 200),
    ("POST", "/v1/runs/run_01J00/discard", None, 204),
    ("GET", "/v1/runs/run_01HZX/ghost", None, 200),
    ("POST", "/v1/runs/run_01J00/verification/photo", "PHOTO", 200),
    ("POST", "/v1/runs/run_01J00/verification/skip", {"reason": "SKIPPED"}, 200),
    ("POST", "/v1/runs/run_01J00/verification/confirm", {"attemptId": "ver_01J00", "correct": True}, 200),
    ("POST", "/v1/runs/run_01J00/verification/device", "DEVICE", 200),
    ("GET", "/v1/runs/run_01HZX/rewards", None, 200),
    ("GET", "/v1/users/me/progress", None, 200),
    ("PUT", "/v1/users/me/impact", {"impactId": None}, 200),
    ("GET", "/v1/friends", None, 200),
    ("POST", "/v1/friends", {"friendCode": "K7Q2M9XA"}, 201),
    ("GET", "/v1/friends/running", None, 200),
    ("GET", "/v1/friends/usr_f1", None, 200),
    ("DELETE", "/v1/friends/usr_f1", None, 204),
    ("POST", "/v1/friends/usr_f1/run-together", {"courseId": "crs_lake_loop"}, 201),
    ("GET", "/v1/feed", None, 200),
    ("POST", "/v1/events", {"events": [{"name": "APP_OPEN", "occurredAt": "2026-11-06T09:00:00Z"}]}, 204),
]

# 진짜로 구현된 API(동작, 주소). 계약 테스트의 스텁 검사에서 빠지고, 예시는 scripts/real_examples.py가 실제 흐름으로 만든다
REAL = {
    ("POST", "/v1/auth/kakao"),
    ("GET", "/v1/agreements"),
    ("POST", "/v1/auth/signup"),
    ("POST", "/v1/auth/refresh"),
    ("POST", "/v1/auth/logout"),
    ("GET", "/v1/users/nickname/check"),
    ("GET", "/v1/courses"),
    ("GET", "/v1/courses/{courseId}"),
    ("POST", "/v1/courses/{courseId}/entries"),
    ("GET", "/v1/users/me/calibration"),
    ("PUT", "/v1/users/me/calibration"),
    ("GET", "/v1/users/me"),
    ("PATCH", "/v1/users/me"),
    ("GET", "/v1/users/me/settings"),
    ("PATCH", "/v1/users/me/settings"),
    ("POST", "/v1/runs"),
    ("GET", "/v1/runs/active"),
    ("GET", "/v1/runs"),
    ("GET", "/v1/runs/{runId}"),
    ("PATCH", "/v1/runs/{runId}"),
    ("GET", "/v1/runs/{runId}/ghost"),
    ("PUT", "/v1/runs/{runId}/samples"),
    ("POST", "/v1/runs/{runId}/finish"),
    ("POST", "/v1/runs/{runId}/discard"),
    ("POST", "/v1/runs/{runId}/verification/photo"),
    ("POST", "/v1/runs/{runId}/verification/skip"),
    ("POST", "/v1/runs/{runId}/verification/confirm"),
    ("POST", "/v1/runs/{runId}/verification/device"),
    ("POST", "/v1/friends"),
    ("GET", "/v1/friends"),
    ("GET", "/v1/friends/running"),
    ("POST", "/v1/friends/{userId}/run-together"),
    ("GET", "/v1/runs/{runId}/rewards"),
    ("GET", "/v1/users/me/progress"),
    ("PUT", "/v1/users/me/impact"),
    ("GET", "/v1/friends/{userId}"),
    ("DELETE", "/v1/friends/{userId}"),
    ("GET", "/v1/feed"),
    ("GET", "/v1/users/me/weekly-goal"),
    ("PUT", "/v1/users/me/weekly-goal"),
    ("GET", "/v1/home"),
    ("DELETE", "/v1/users/me"),
}


def real_key(method: str, path: str) -> Optional[tuple[str, str]]:
    """실제 주소(/v1/courses/crs_lake_loop?x=1)가 진짜 API면 REAL의 (동작, 주소 틀)을, 아니면 None.
    똑같은 주소가 먼저(/v1/users/me가 /v1/users/{userId}보다), 그다음 {..} 자리를 채운 틀을 이름순으로."""
    path = path.split("?")[0]
    if (method, path) in REAL:
        return method, path
    for m, tpl in sorted(REAL):
        pattern = "[^/]+".join(re.escape(part) for part in re.split(r"\{[^/]+\}", tpl))
        if m == method and re.fullmatch(pattern, path):
            return m, tpl
    return None
