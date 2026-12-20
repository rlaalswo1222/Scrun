"""보정값 저장·조회 진짜 흐름(테스트 DB, BL-4). 맵 입장의 CALIBRATION_REQUIRED가 이 저장으로 풀리는지까지. 실행 전 DB가 떠 있어야 함."""
from tests.helpers import data, fail, signup

URL = "/v1/users/me/calibration"


def upload(speed=8.0, device="iPhone15,4") -> dict:
    return {
        "points": [{"speedKmh": 4.0, "gait": "WALK", "durationS": 20}, {"speedKmh": speed, "gait": "RUN", "durationS": 20}],
        "model": {"version": 1, "points": [{"v": speed, "limp": 2.4, "cad": 158, "amp": 0.62, "running": True}]},
        "device": device,
    }


def test_처음엔_보정이_없다(db_client):
    me = signup(db_client, "k_1")
    assert data(db_client.get(URL, headers=me)) is None


def test_올린_보정을_그대로_돌려준다(db_client):
    me = signup(db_client, "k_1")
    body = upload()
    saved = data(db_client.put(URL, json=body, headers=me))
    assert {k: saved[k] for k in ("points", "model", "device")} == body  # model은 해석하지 않고 그대로
    assert saved["createdAt"].endswith("Z")
    assert data(db_client.get(URL, headers=me)) == saved


def test_다시_올리면_가장_최근_것이_현재_보정(db_client):
    me = signup(db_client, "k_1")
    db_client.put(URL, json=upload(speed=8.0, device="iPhone15,4"), headers=me)
    db_client.put(URL, json=upload(speed=9.0, device="iPhone16,1"), headers=me)  # 같은 초에 올려도 나중 것
    now = data(db_client.get(URL, headers=me))
    assert now["device"] == "iPhone16,1" and now["points"][1]["speedKmh"] == 9.0


def test_남의_보정은_안_보인다(db_client):
    a = signup(db_client, "k_1")
    b = signup(db_client, "k_2")
    db_client.put(URL, json=upload(), headers=a)
    assert data(db_client.get(URL, headers=b)) is None


def test_형식이_틀리면_거절(db_client):
    me = signup(db_client, "k_1")
    bad = upload()
    bad["points"] = []
    fail(db_client.put(URL, json=bad, headers=me), 400, "VALIDATION_ERROR")
    assert data(db_client.get(URL, headers=me)) is None  # 저장 안 됨


def test_로그인_없이는_안_됨(db_client):
    fail(db_client.get(URL), 401, "UNAUTHORIZED")
    fail(db_client.put(URL, json=upload()), 401, "UNAUTHORIZED")


def test_보정을_올리면_맵에_들어갈_수_있다(db_client):
    me = signup(db_client, "k_1")
    fail(db_client.post("/v1/courses/crs_test_a/entries", headers=me), 409, "CALIBRATION_REQUIRED")
    db_client.put(URL, json=upload(), headers=me)
    r = db_client.post("/v1/courses/crs_test_a/entries", headers=me)
    assert r.status_code == 201, r.text


# ---- 헬스장마다 보정(계획 0115): 폰이 만든 장소 ID만 오가고 좌표는 안 받음 ----
GYM_A = "pl_0123456789abcdef"
GYM_B = "pl_fedcba9876543210"


def test_장소_ID를_같이_올리면_그대로_돌려준다(db_client):
    me = signup(db_client, "k_1")
    saved = data(db_client.put(URL, json={**upload(), "placeId": GYM_A}, headers=me))
    assert saved["placeId"] == GYM_A


def test_장소_없이_올리면_placeId는_null(db_client):
    me = signup(db_client, "k_1")
    assert data(db_client.put(URL, json=upload(), headers=me))["placeId"] is None


def test_장소를_주면_그_장소의_가장_최근_보정(db_client):
    me = signup(db_client, "k_1")
    db_client.put(URL, json={**upload(speed=8.0), "placeId": GYM_A}, headers=me)
    db_client.put(URL, json={**upload(speed=9.0), "placeId": GYM_B}, headers=me)
    db_client.put(URL, json={**upload(speed=10.0), "placeId": GYM_A}, headers=me)
    db_client.put(URL, json={**upload(speed=11.0), "placeId": GYM_B}, headers=me)
    a = data(db_client.get(URL, params={"placeId": GYM_A}, headers=me))
    assert a["placeId"] == GYM_A and a["points"][1]["speedKmh"] == 10.0
    latest = data(db_client.get(URL, headers=me))  # 장소를 안 주면 장소와 상관없이 가장 최근 것(옛 빌드)
    assert latest["placeId"] == GYM_B and latest["points"][1]["speedKmh"] == 11.0


def test_그_장소_보정이_없으면_null(db_client):
    me = signup(db_client, "k_1")
    db_client.put(URL, json=upload(), headers=me)  # 장소 없는 옛 보정
    db_client.put(URL, json={**upload(), "placeId": GYM_A}, headers=me)
    assert data(db_client.get(URL, params={"placeId": GYM_B}, headers=me)) is None


def test_남의_같은_장소_ID_보정은_안_보인다(db_client):
    a = signup(db_client, "k_1")
    b = signup(db_client, "k_2")
    db_client.put(URL, json={**upload(), "placeId": GYM_A}, headers=a)
    assert data(db_client.get(URL, params={"placeId": GYM_A}, headers=b)) is None


def test_장소_ID_모양이_틀리면_거절(db_client):
    me = signup(db_client, "k_1")
    for bad in ("37.56,126.97", "pl_", "gym_0123456789", "pl_" + "a" * 61, "pl_0123-4567-89ab"):
        fail(db_client.put(URL, json={**upload(), "placeId": bad}, headers=me), 400, "VALIDATION_ERROR")
        fail(db_client.get(URL, params={"placeId": bad}, headers=me), 400, "VALIDATION_ERROR")
    assert data(db_client.get(URL, headers=me)) is None  # 저장 안 됨


def test_다른_장소_보정만_있어도_맵에_들어갈_수_있다(db_client):
    # 장소 판단은 폰이 함(서버는 좌표를 모름). 입장은 보정이 하나라도 있으면
    me = signup(db_client, "k_1")
    db_client.put(URL, json={**upload(), "placeId": GYM_A}, headers=me)
    r = db_client.post("/v1/courses/crs_test_a/entries", headers=me)
    assert r.status_code == 201, r.text
