"""거리 배율(계획 0116): 계기판 인증 결과로 센서 거리를 조금씩 맞춤."""
import math

import pytest
from sqlalchemy import delete, select, update

from app.core import device_check
from app.core import distance_trim as dt
from app.core.ocr import FakeOcr, get_ocr
from app.db.models import Calibration, CourseEntry, DistanceTrim
from app.main import app
from tests.helpers import data, fail
from tests.test_runs import ago, db, finish, me, started_id  # noqa: F401  (db·me는 fixture)
from tests.test_verification import device, run_row

PLACE_A, PLACE_B = "pl_aaaaaaaa", "pl_bbbbbbbb"


# ---------- 계산(순수 함수) ----------
def feed(rs, km=5.0, state=None):
    s = state or dt.TrimState()
    for r in rs:
        s = dt.update(s, r, km * 1000)
    return s


def pct(s: dt.TrimState) -> float:
    return (s.factor - 1) * 100


@pytest.mark.parametrize("console_m,console_s,raw_m,sensor_s,ok", [
    (5000, 1800, 5200, 1800, True),
    (5000, 1830, 5200, 1800, True),     # 시간 차이 30초까지
    (5000, 1831, 5200, 1800, False),    # 앱 켜기 전 워밍업·끈 뒤 쿨다운이 섞였을 수 있음
    (990, 400, 999, 400, False),        # 1 km 아래(계기판 10 m 반올림이 1% 넘음)
    (1000, 400, 1000, 400, True),
    (6260, 1800, 5000, 1800, True),     # 25% 넘어도 최근 목록에는 넣음(새 러닝머신이면 다시 보정 권함으로)
    (7500, 1800, 5000, 1800, True),     # +50%까지
    (7510, 1800, 5000, 1800, False),    # 오독(자릿수·단위)
    (None, 1800, 5000, 1800, False),
])
def test_usable(console_m, console_s, raw_m, sensor_s, ok):
    assert (dt.usable(console_m, console_s, raw_m, sensor_s) is not None) == ok


def test_steady_bias_is_followed_at_most_one_percent_a_time():
    """센서가 매번 5% 많이 나옴 → 한 번에 1%를 넘지 않고 내려가 −5% 근처로."""
    r = math.log(1 / 1.05)
    s = dt.TrimState()
    for _ in range(30):
        before = s.log_trim
        s = dt.update(s, r, 5000)
        assert abs(s.log_trim - before) <= dt.MAX_STEP + 1e-12
    assert -5.0 < pct(s) < -4.0 and not s.recalibrate


def test_first_runs_move_full_step_later_runs_less():
    r = math.log(1.04)
    first = dt.update(dt.TrimState(), r, 5000)
    assert first.log_trim == pytest.approx(dt.MAX_STEP)
    settled = feed([0.0] * 40)
    after = dt.update(settled, r, 5000)
    assert 0 < after.log_trim - settled.log_trim < dt.MAX_STEP


def test_never_freezes():
    """확신이 쌓여도 차이의 5%는 따라감(쉰 기간은 안 봄)."""
    settled = feed([0.0] * 300)
    after = dt.update(settled, math.log(1.04), 5000)
    assert after.log_trim - settled.log_trim == pytest.approx(dt.MIN_GAIN * math.log(1.04), rel=1e-6)


def test_total_limit_ten_percent_suggests_recalibration_once():
    """8% 안으로 꾸준히 더 많이 나옴 → 1%씩 따라가다 10%에 닿으면 한 번 권함. 붙어 있는 동안 매번 다시 켜지 않음."""
    s = dt.TrimState()
    while not s.recalibrate:
        s = dt.update(s, s.log_trim + 0.05, 5000)
        assert s.log_trim <= dt.LIMIT
    assert s.log_trim == pytest.approx(dt.LIMIT)
    declined = dt.replace(s, recalibrate=False)
    later = feed([dt.LIMIT + 0.05] * 5, state=declined)
    assert later.log_trim == pytest.approx(dt.LIMIT) and not later.recalibrate


def test_mixed_directions_stay_small():
    """방향이 엇갈리면 크게 안 틀어짐(12/09 운영 기록 9개 흉내)."""
    ratios = [0.918, 0.851, 0.880, 1.062, 1.013, 0.938, 1.239, 1.008]
    s = feed([math.log(x) for x in ratios], km=1.0)
    assert abs(pct(s)) < 3


def test_one_misread_far_from_recent_median_is_ignored():
    base = feed([math.log(1.02)] * 5)
    after = dt.update(base, math.log(1.20), 5000)   # 최근 중앙값(+2%)에서 18% 떨어짐
    assert after.log_trim == base.log_trim and after.n == base.n
    assert len(after.recent) == 6, "최근 목록에는 넣음(진짜로 바뀌었으면 중앙값이 따라감)"
    assert not after.recalibrate, "오독 한 번으로는 안 물음"


def test_sudden_jump_suggests_recalibration():
    """새 러닝머신·폰 위치처럼 갑자기 15% 어긋남이 3번 이어지면 다시 보정 권함(배율은 안 따라감)."""
    s = feed([0.0] * 5)
    two = feed([math.log(1.15)] * 2, state=s)
    assert not two.recalibrate
    three = dt.update(two, math.log(1.15), 5000)
    assert three.recalibrate and three.log_trim == s.log_trim


def test_jump_beyond_raw_band_still_suggests_recalibration():
    """25% 넘게 어긋나는 기록(새 러닝머신)은 배율은 안 고치지만 3번 이어지면 권함."""
    s = dt.TrimState()
    for i in range(3):
        s = dt.update(s, math.log(1.35), 5000)
        assert s.log_trim == 0.0
    assert s.recalibrate


def test_short_runs_count_less():
    r = math.log(1.03)
    long_run = dt.update(feed([0.0] * 10), r, 10000)
    short_run = dt.update(feed([0.0] * 10), r, 1000)
    assert long_run.log_trim > short_run.log_trim > 0


# ---------- API ----------
@pytest.fixture(autouse=True)
def fake_ocr():
    app.dependency_overrides[get_ocr] = FakeOcr
    yield
    device_check.checker.join()
    app.dependency_overrides.pop(get_ocr, None)


def calibrate(client, headers, place=None, model=None):
    body = {"points": [{"speedKmh": 8, "gait": "RUN", "durationS": 15}], "model": model or {"v": 1}, "device": "test"}
    if place:
        body["placeId"] = place
    assert client.put("/v1/users/me/calibration", headers=headers, json=body).status_code == 200


def enter_at(client, db, headers, place=None, mode="ask") -> dict:
    """mode None = 배율을 안 곱하는 옛 앱."""
    q = "&".join(x for x in (f"placeId={place}" if place else "", f"trimMode={mode}" if mode else "") if x)
    r = client.post("/v1/courses/crs_test_a/entries" + (f"?{q}" if q else ""), headers=headers)
    assert r.status_code == 201, r.text
    db.execute(update(CourseEntry).values(entered_at=ago(hours=1)))
    db.commit()
    return data(r)


def set_trim(db, calibration_id, user_id, factor, recalibrate=False):
    db.add(DistanceTrim(calibration_id=calibration_id, user_id=user_id, log_trim=math.log(factor), var=dt.PRIOR_VAR,
                        n=1, recent=[], recalibrate=recalibrate))
    db.commit()


def cal_of(db, place=None) -> Calibration:
    db.expire_all()
    q = select(Calibration).order_by(Calibration.created_at.desc(), Calibration.id.desc())
    if place:
        q = q.where(Calibration.place_id == place)
    return db.scalars(q).first()


def trim_of(db, calibration_id):
    db.expire_all()
    return db.get(DistanceTrim, calibration_id)


def verified_run(client, db, headers, sensor_m, console_m, cid, duration=1800):
    run_id = started_id(client, headers, cid=cid, started=ago(seconds=60 + duration))
    assert finish(client, headers, run_id, ended=ago(seconds=60), distance=sensor_m, duration=duration).status_code == 200
    out = data(device(client, headers, run_id, d=console_m, t=duration))
    assert out["status"] == "VERIFIED"
    device_check.checker.join()
    return run_id


def test_entry_gives_trim_one_until_learned(db_client, me, db):
    out = enter_at(db_client, db, me)
    assert (out["distanceTrim"], out["recalibrateSuggested"]) == (1.0, False)


def test_entry_picks_the_calibration_of_the_place(db_client, me, db):
    calibrate(db_client, me, PLACE_A)
    calibrate(db_client, me, PLACE_B)
    user_id = cal_of(db).user_id
    set_trim(db, cal_of(db, PLACE_A).id, user_id, 0.96)
    assert enter_at(db_client, db, me, PLACE_A)["distanceTrim"] == pytest.approx(0.96)
    assert enter_at(db_client, db, me, PLACE_B)["distanceTrim"] == 1.0
    assert enter_at(db_client, db, me)["distanceTrim"] == 1.0, "장소를 모르면 가장 최근 보정(B)"
    fail(db_client.post("/v1/courses/crs_test_a/entries?placeId=37.5,127.0", headers=me), 400, "VALIDATION_ERROR")


def test_recalibrating_starts_from_one(db_client, me, db):
    calibrate(db_client, me, PLACE_A)
    set_trim(db, cal_of(db, PLACE_A).id, cal_of(db).user_id, 1.05)
    assert enter_at(db_client, db, me, PLACE_A)["distanceTrim"] == pytest.approx(1.05)
    calibrate(db_client, me, PLACE_A, model={"v": 2})   # 같은 헬스장에서 다시 보정(변환표가 달라짐)
    assert enter_at(db_client, db, me, PLACE_A)["distanceTrim"] == 1.0


def test_same_model_moved_to_a_place_keeps_trim(db_client, me, db):
    """"전에 보정한 곳이에요"가 장소 없는 보정을 새 헬스장 ID로 다시 올림 → 배운 배율을 이어받음."""
    cal = cal_of(db)
    set_trim(db, cal.id, cal.user_id, 0.97)
    calibrate(db_client, me, PLACE_A)
    assert enter_at(db_client, db, me, PLACE_A)["distanceTrim"] == pytest.approx(0.97)


def seat(db):
    db.expire_all()
    return db.scalars(select(CourseEntry)).first()


def test_recalibration_asked_until_answered(db_client, me, db):
    """권함이면 자리를 잡지 않고 알려 줌(응답이 사라져도 다음 입장에서 다시). [이대로 달리기](keep)로 답해야 지워짐."""
    calibrate(db_client, me, PLACE_A)
    cal = cal_of(db, PLACE_A)
    set_trim(db, cal.id, cal.user_id, 1.0, recalibrate=True)
    db.execute(update(DistanceTrim).values(recent=[0.1, 0.1, 0.1]))
    db.execute(delete(CourseEntry))   # fixture가 잡은 자리
    db.commit()
    for _ in range(2):
        r = db_client.post(f"/v1/courses/crs_test_a/entries?placeId={PLACE_A}&trimMode=ask", headers=me)
        assert r.status_code == 201 and data(r)["recalibrateSuggested"] is True
        assert seat(db) is None, "묻는 동안 정원을 차지하지 않음"
    assert enter_at(db_client, db, me, PLACE_A, mode="keep")["recalibrateSuggested"] is False
    assert seat(db).calibration_id == cal.id
    t = trim_of(db, cal.id)
    assert not t.recalibrate and t.recent == [], "새로 3번 어긋날 때까지 안 물음"
    assert enter_at(db_client, db, me, PLACE_A)["recalibrateSuggested"] is False


def test_old_app_gets_no_trim_and_is_not_learned(db_client, me, db):
    """trimMode를 안 보내는 옛 앱: 배율 1, 기록에 보정·배율이 안 붙어 배우지 않음(원본 거리를 거꾸로 못 구함)."""
    cal = cal_of(db)
    set_trim(db, cal.id, cal.user_id, 0.96, recalibrate=True)
    out = enter_at(db_client, db, me, mode=None)
    assert (out["distanceTrim"], out["recalibrateSuggested"]) == (1.0, False)
    run_id = verified_run(db_client, db, me, sensor_m=5200, console_m=5000, cid="r1")
    run = run_row(db, run_id)
    assert (run.calibration_id, run.distance_trim) == (None, None)
    assert trim_of(db, cal.id).n == 1


def test_server_checked_run_moves_trim_by_one_percent(db_client, me, db):
    """센서 5,200 m · 계기판 5,000 m(센서 4% 많음) → 배율 −1%. 두 엔진이 같은 값(MATCH)일 때만."""
    enter_at(db_client, db, me)
    run_id = verified_run(db_client, db, me, sensor_m=5200, console_m=5000, cid="r1")
    run = run_row(db, run_id)
    assert (run.distance_trim, run.trim_learned) == (1.0, True)
    t = trim_of(db, run.calibration_id)
    assert t.n == 1 and t.log_trim == pytest.approx(-dt.MAX_STEP)
    assert enter_at(db_client, db, me)["distanceTrim"] == pytest.approx(1 / 1.01)


def test_raw_sensor_distance_is_used(db_client, me, db):
    """앱이 배율 0.96을 곱해 보낸 거리 4,992 m = 원본 5,200 m. 계기판 5,200 m면 원본과 같음 → 배율이 1 쪽으로 돌아감."""
    cal = cal_of(db)
    set_trim(db, cal.id, cal.user_id, 0.96)
    assert enter_at(db_client, db, me)["distanceTrim"] == pytest.approx(0.96)
    run_id = verified_run(db_client, db, me, sensor_m=4992, console_m=5200, cid="r1")
    assert run_row(db, run_id).distance_trim == pytest.approx(0.96)
    assert trim_of(db, cal.id).log_trim == pytest.approx(math.log(0.96) + dt.MAX_STEP)


def test_not_learned_when_server_reads_different(db_client, me, db):
    enter_at(db_client, db, me)
    run_id = started_id(db_client, me, cid="r1", started=ago(seconds=1860))
    assert finish(db_client, me, run_id, ended=ago(seconds=60), distance=5200, duration=1800).status_code == 200
    data(device(db_client, me, run_id, "d4000_t1800.jpg", d=5000, t=1800))
    device_check.checker.join()
    assert trim_of(db, run_row(db, run_id).calibration_id) is None


def test_short_run_is_not_learned(db_client, me, db):
    enter_at(db_client, db, me)
    run_id = verified_run(db_client, db, me, sensor_m=900, console_m=800, cid="r1", duration=400)
    run = run_row(db, run_id)
    assert run.trim_learned and trim_of(db, run.calibration_id) is None


def test_run_together_takes_place(db_client, me, db):
    """같이 달리기 입장도 같은 배율(본문 placeId)."""
    from app.schemas.friend import RunTogetherRequest
    body = RunTogetherRequest.model_validate({"courseId": "crs_test_a", "placeId": PLACE_A, "trimMode": "keep"})
    assert (body.place_id, body.trim_mode) == (PLACE_A, "keep")
    with pytest.raises(ValueError):
        RunTogetherRequest.model_validate({"courseId": "crs_test_a", "trimMode": "off"})
