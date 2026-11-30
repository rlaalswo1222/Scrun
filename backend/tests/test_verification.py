"""계기판 인증 API 진짜 흐름(계획 0038, BL-18). 폰이 읽고 바로 인증(ADR-0016·계획 0089): device(폰 값 + 사진)·skip.
서버 OCR은 가짜(파일 이름으로 값), 뒤 검증 자세한 것은 test_device_verification.py."""
import asyncio
import json
from datetime import datetime, timedelta, timezone

import pytest
from sqlalchemy import select, update

from app.core import device_check
from app.core.config import ConfigError, VerificationPolicy, load_settings, load_verification
from app.core.ocr import ConsoleRead, FakeOcr, get_ocr
from app.core.run_access import close_expired
from app.core.verification import compare, plausible
from app.db.models import Run, Verification
from app.main import app
from app.routers import verification as vr
from tests.helpers import data, fail, run_together, signup
from tests.test_runs import ago, db, enter, finish, iso, me, start, started_id  # noqa: F401  (db·me는 fixture)

P = VerificationPolicy()


@pytest.fixture(autouse=True)
def fake_ocr():
    app.dependency_overrides[get_ocr] = FakeOcr
    yield
    device_check.checker.join()   # 다음 테스트가 DB를 비우기 전에 뒤 검증을 끝냄
    app.dependency_overrides.pop(get_ocr, None)


def finished(client, headers, distance=3000, duration=1000, pause_s=0, cid="c1") -> str:
    """일시정지 없이(또는 pause_s만큼) 달리고 1분 전에 끝낸 러닝."""
    run_id = started_id(client, headers, cid=cid, started=ago(seconds=60 + duration + pause_s))
    r = finish(client, headers, run_id, ended=ago(seconds=60), distance=distance, duration=duration)
    assert r.status_code == 200, r.text
    return run_id


_seq = iter(range(10 ** 6))


def jpeg(name: str):
    """매번 다른 바이트(같은 사진 다시 쓰기 검사에 안 걸리게)."""
    return "photos", (name, b"\xff\xd8\xff" + next(_seq).to_bytes(4, "big"), "image/jpeg")


def device(client, headers, run_id, *names, d=3000, t=1000, attempts=(), read=None, files=None, extra=None):
    """폰이 읽고 맞아요를 누른 값(d·t) + 그 사진. 이름에 d·t를 같이 넣으면 서버 뒤 검증(가짜 OCR)도 같은 값을 읽음"""
    body = read if read is not None else json.dumps(
        {"distanceM": d, "durationS": t, "attempts": list(attempts), "appVersion": "0.9.0", "modelVersion": "test-1"})
    return client.post(f"/v1/runs/{run_id}/verification/device", headers=headers,
                       files=files or [jpeg(n) for n in names] or [jpeg(f"d{d}_t{t}.jpg")], data={"read": body, **(extra or {})})


def skip(client, headers, run_id, reason="SKIPPED"):
    return client.post(f"/v1/runs/{run_id}/verification/skip", headers=headers, json={"reason": reason})


def run_row(db, run_id) -> Run:
    db.expire_all()
    return db.get(Run, run_id)


# ---------- 판정(순수 함수) ----------
@pytest.mark.parametrize("console_m,console_s,ok_d,ok_t", [
    (3000, 1000, True, True),
    (5000, 1000, True, True),     # (5000 − 3000) / 5000 = 40%: 말이 안 되는 값만 거름(계획 0069)
    (5001, 1000, False, True),    # 40.01%
    (2143, 1000, True, True),     # −39.99%(센서가 더 많이 잡음)
    (2142, 1000, False, True),    # −40.06%
    (2541, 1000, True, True),     # −18.1%: 11/21 실사용(−17.5%)처럼 15% 때 떨어지던 차이
    (3000, 970, True, True),      # 계기판이 30초 짧음까지
    (3000, 969, True, False),
    (3000, 1300, True, True),     # 5분 길게까지(카운트다운 전 걷기)
    (3000, 1301, True, False),
])
def test_compare_edges(console_m, console_s, ok_d, ok_t):
    out = compare(P, ConsoleRead.read(console_m, console_s), 3000, 1000, paused_s=0)
    assert [r.ok for r in out.rows] == [ok_d, ok_t]
    assert out.status.value == ("VERIFIED" if ok_d and ok_t else "UNVERIFIED")


def test_compare_widens_time_by_pause():
    # 2분 쉼: 계기판이 일시정지 중에도 흐르는 기종이면 +5분 + 2분까지, 멈추는 기종이면 그대로 맞음
    assert compare(P, ConsoleRead.read(3000, 1420), 3000, 1000, paused_s=120).status.value == "VERIFIED"
    assert compare(P, ConsoleRead.read(3000, 1421), 3000, 1000, paused_s=120).status.value == "UNVERIFIED"
    assert compare(P, ConsoleRead.read(3000, 1000), 3000, 1000, paused_s=120).status.value == "VERIFIED"
    assert compare(P, ConsoleRead.read(3000, 969), 3000, 1000, paused_s=120).status.value == "UNVERIFIED"  # 아래쪽은 그대로


def test_plausible():
    assert plausible(3000, 1000) and not plausible(0, 1000) and not plausible(3000, 0)
    assert not plausible(9000, 1000)  # 평균 32 km/h: 소수점·자리를 잘못 읽은 것


def test_policy_from_env():
    assert load_verification({}) == VerificationPolicy()
    p = load_verification({"VERIFY_DISTANCE_TOLERANCE": "0.1", "VERIFY_MAX_RETAKES": "2"})
    assert p.distance_tolerance == 0.1 and p.max_retakes == 2
    with pytest.raises(ConfigError, match="0.01에서 1.0"):
        load_verification({"VERIFY_DISTANCE_TOLERANCE": "15"})
    with pytest.raises(ConfigError, match="정수"):
        load_verification({"VERIFY_DEADLINE_S": "10분"})
    with pytest.raises(ConfigError, match="-3600에서 0"):
        load_verification({"VERIFY_DURATION_MIN_S": "10"})  # 최소 ≤ 0 ≤ 최대라 순서가 뒤집힐 수 없음
    with pytest.raises(ConfigError, match="OCR_ENGINE"):
        load_settings({"JWT_SECRET": "x" * 48, "KAKAO_MODE": "fake", "OCR_ENGINE": "tesseract"})
    assert load_settings({"JWT_SECRET": "x" * 48, "KAKAO_MODE": "fake"}).ocr_engine == "none"


# ---------- 인증 완료·미인증 ----------
def test_phone_value_is_judged_at_once(db_client, me, db):
    run_id = finished(db_client, me)
    out = data(device(db_client, me, run_id, d=3100, t=1060))
    assert (out["status"], out["reason"], out["console"]) == ("VERIFIED", None, {"distanceM": 3100, "durationS": 1060})
    assert [r["ok"] for r in out["comparison"]] == [True, True]
    assert out["rewards"] is not None and out["retakeDeadline"] is None
    run = run_row(db, run_id)
    assert (run.status, run.official_source, run.official_distance_m) == ("VERIFIED", "CONSOLE", 3100)


@pytest.mark.parametrize("d,t", [(5100, 1000), (2100, 1000), (3000, 1400), (3000, 900)])
def test_sensor_mismatch_is_unverified_without_retake(db_client, me, db, d, t):
    run_id = finished(db_client, me)
    out = data(device(db_client, me, run_id, d=d, t=t))
    assert (out["status"], out["reason"]) == ("UNVERIFIED", "MISMATCH")
    assert out["console"] == {"distanceM": d, "durationS": t}
    assert run_row(db, run_id).official_source == "SENSOR"


def test_paused_run_widens_time(db_client, me):
    run_id = finished(db_client, me, pause_s=120)
    assert data(device(db_client, me, run_id, d=3050, t=1400))["status"] == "VERIFIED"  # 계기판은 일시정지 중에도 시간이 흐른 기종
    other = finished(db_client, me, pause_s=120, cid="c2")
    assert data(device(db_client, me, other, d=3050, t=1500))["reason"] == "MISMATCH"


def test_photo_from_another_run_asks_retake(db_client, me):
    a = finished(db_client, me, cid="a")
    files = [jpeg("d3000_t1000.jpg")]
    assert data(device(db_client, me, a, files=files))["status"] == "VERIFIED"
    b = finished(db_client, me, cid="b")
    out = data(device(db_client, me, b, files=files))
    assert (out["status"], out["reason"], out["console"]) == ("RETAKE_REQUIRED", None, None)
    assert out["retakeDeadline"] is not None


# ---------- 한 번 정해지면 그대로 ----------
def test_decided_run_returns_first_result(db_client, me, db):
    run_id = finished(db_client, me)
    first = data(device(db_client, me, run_id, d=3100, t=1060))
    again = data(device(db_client, me, run_id, d=5000, t=1060))
    skipped = data(skip(db_client, me, run_id))
    assert again == first and skipped == first
    assert run_row(db, run_id).official_distance_m == 3100


def test_app_timeout_skip_then_device_returns_first_result(db_client, me):
    run_id = finished(db_client, me)
    first = data(skip(db_client, me, run_id, "TIMEOUT"))  # E-03 촬영 시간 초과(앱)
    assert data(device(db_client, me, run_id)) == first


# ---------- 건너뛰기 ----------
@pytest.mark.parametrize("reason", ["SKIPPED", "TIMEOUT", "RETAKE_GIVEN_UP"])
def test_skip_saves_unverified(db_client, me, db, reason):
    run_id = finished(db_client, me)
    out = data(skip(db_client, me, run_id, reason))
    assert (out["status"], out["reason"], out["console"], out["comparison"]) == ("UNVERIFIED", reason, None, [])
    run = run_row(db, run_id)
    assert (run.status, run.unverified_reason, run.official_source) == ("UNVERIFIED", reason, "SENSOR")
    fail(skip(db_client, me, run_id, "WHATEVER"), 400, "VALIDATION_ERROR")


# ---------- 마감 ----------
def test_finish_sets_deadline_from_server_time(db_client, me, db):
    """마감은 받은 때부터 10분(계획 0052). 앱이 sentAt을 안 보내면(옛 앱) 방금 끝난 것으로 봄."""
    run_id = started_id(db_client, me, started=ago(minutes=20))
    r = finish(db_client, me, run_id, ended=ago(minutes=4), duration=600)
    assert r.status_code == 200, r.text
    assert data(r)["verification"] == "PENDING"
    left = run_row(db, run_id).verification_deadline - datetime.now(timezone.utc)
    assert timedelta(minutes=9) < left <= timedelta(minutes=10)


def finish_sent(client, headers, run_id, ended, sent, duration=600):
    return client.post(f"/v1/runs/{run_id}/finish", headers=headers,
                       json={"endedAt": iso(ended), "sentAt": iso(sent), "sensor": {"distanceM": 1500, "durationS": duration}})


def test_finish_of_a_run_that_stopped_long_ago_is_closed(db_client, me, db):
    """앱 시계로 멈춘 뒤 10분이 넘게 지나 보낸 종료(꺼졌다 늦게 복구) → 그때 계기판 숫자는 그 러닝 값이 아니라 바로 미인증(정할 것 2 가)."""
    run_id = started_id(db_client, me, started=ago(minutes=50))
    ended = ago(minutes=40)
    r = finish_sent(db_client, me, run_id, ended, sent=ago(seconds=0))
    assert r.status_code == 200, r.text
    assert data(r)["verification"] == "UNVERIFIED"
    assert data(finish_sent(db_client, me, run_id, ended, sent=ago(seconds=0)))["verification"] == "UNVERIFIED", "다시 보내도 처음 결과"


def test_slow_phone_clock_does_not_close_a_fresh_finish(db_client, me, db):
    """폰 시계가 25분 늦어도(endedAt·sentAt이 둘 다 25분 앞) 방금 끝낸 러닝은 받은 때부터 10분(#0052 리뷰)."""
    run_id = started_id(db_client, me, started=ago(minutes=45))
    r = finish_sent(db_client, me, run_id, ended=ago(minutes=25, seconds=5), sent=ago(minutes=25))
    assert r.status_code == 200, r.text
    assert data(r)["verification"] == "PENDING"
    left = run_row(db, run_id).verification_deadline - datetime.now(timezone.utc)
    assert timedelta(minutes=9) < left <= timedelta(minutes=10)


def test_recovered_within_ten_minutes_can_still_verify(db_client, me, db):
    run_id = started_id(db_client, me, started=ago(minutes=20))
    r = finish_sent(db_client, me, run_id, ended=ago(minutes=9), sent=ago(seconds=0))
    assert data(r)["verification"] == "PENDING", "꺼진 지 9분: 아직 계기판에 그 숫자가 있음"


def test_finish_gives_the_deadline_to_the_app(db_client, me, db):
    """폰이 읽는 동안 서버에 묻지 않으므로 종료 응답에 마감을 줌(계획 0089). 정해진 기록은 null"""
    run_id = started_id(db_client, me, started=ago(minutes=20))
    out = data(finish(db_client, me, run_id, ended=ago(minutes=1), duration=600))
    given = datetime.fromisoformat(out["verificationDeadline"].replace("Z", "+00:00"))
    assert abs(given - run_row(db, run_id).verification_deadline) < timedelta(seconds=1)
    skip(db_client, me, run_id)
    assert data(db_client.get(f"/v1/runs/{run_id}", headers=me))["verificationDeadline"] is None


def test_device_after_deadline_closes_run(db_client, me, db):
    run_id = finished(db_client, me)
    db.execute(update(Run).where(Run.id == run_id).values(verification_deadline=ago(seconds=1)))
    db.commit()
    fail(device(db_client, me, run_id), 409, "VERIFICATION_CLOSED")
    run = run_row(db, run_id)
    assert (run.status, run.unverified_reason) == ("UNVERIFIED", "TIMEOUT")
    fail(device(db_client, me, run_id), 409, "VERIFICATION_CLOSED")  # 다시 보내도 같은 답
    assert data(skip(db_client, me, run_id))["reason"] == "TIMEOUT"
    assert db.scalars(select(Verification.method).where(Verification.run_id == run_id)).all() == []  # 시도가 아님


def test_skip_after_deadline_is_timeout(db_client, me, db):
    run_id = finished(db_client, me)
    db.execute(update(Run).where(Run.id == run_id).values(verification_deadline=ago(seconds=1)))
    db.commit()
    assert data(skip(db_client, me, run_id, "SKIPPED"))["reason"] == "TIMEOUT"


# ---------- 상태·권한 ----------
def test_active_discarded_others(db_client, me):
    active = started_id(db_client, me, cid="act")
    fail(device(db_client, me, active), 409, "RUN_NOT_FINISHED")
    fail(skip(db_client, me, active), 409, "RUN_NOT_FINISHED")
    db_client.post(f"/v1/runs/{active}/discard", headers=me)
    fail(skip(db_client, me, active), 409, "VERIFICATION_CLOSED")
    fail(device(db_client, me, active), 409, "VERIFICATION_CLOSED")
    run_id = finished(db_client, me, cid="mine")
    other = signup(db_client, "k_2")
    fail(device(db_client, other, run_id), 403, "FORBIDDEN")
    fail(skip(db_client, other, run_id), 403, "FORBIDDEN")
    fail(skip(db_client, me, "01JC0ZA4R7N2X5NOSUCHRUN000"), 404, "RUN_NOT_FOUND")
    fail(db_client.post(f"/v1/runs/{run_id}/verification/skip", json={"reason": "SKIPPED"}), 401, "UNAUTHORIZED")


# ---------- 사진 검사 ----------
def test_photo_validation(db_client, me):
    run_id = finished(db_client, me)
    fail(device(db_client, me, run_id, "a.jpg", "b.jpg", "c.jpg", "d.jpg"), 400, "VALIDATION_ERROR")
    fail(device(db_client, me, run_id, files=[("photos", ("x.png", b"\x89PNG....", "image/png"))]), 400, "VALIDATION_ERROR")
    big = b"\xff\xd8\xff" + b"0" * P.max_photo_bytes
    fail(device(db_client, me, run_id, files=[("photos", ("big.jpg", big, "image/jpeg"))]), 400, "VALIDATION_ERROR")
    fail(db_client.post(f"/v1/runs/{run_id}/verification/device", headers=me), 400, "VALIDATION_ERROR")
    fail(device(db_client, me, run_id, extra={"note": "hi"}), 400, "VALIDATION_ERROR")
    huge = {**me, "Content-Length": str(vr.BODY_LIMIT + 1), "Content-Type": "multipart/form-data; boundary=x"}
    fail(db_client.post(f"/v1/runs/{run_id}/verification/device", headers=huge, content=b"x" * 10), 400, "VALIDATION_ERROR")
    assert run_row_status(db_client, me, run_id) == "PENDING"   # 거절은 시도가 아님


def run_row_status(client, headers, run_id) -> str:
    return data(client.get(f"/v1/runs/{run_id}", headers=headers))["verification"]


def test_checks_before_reading_body(db_client, me):
    run_id = finished(db_client, me)
    other = signup(db_client, "k_2")
    bad = {"Content-Type": "multipart/form-data; boundary=x"}
    fail(db_client.post(f"/v1/runs/{run_id}/verification/device", headers={**other, **bad}, content=b"x"), 403, "FORBIDDEN")
    fail(db_client.post(f"/v1/runs/01JC0ZA4R7N2X5NOSUCHRUN000/verification/device", headers={**me, **bad}, content=b"x"),
         404, "RUN_NOT_FOUND")


def test_old_photo_and_confirm_apis_are_gone(db_client, me):
    """서버가 읽는 길은 없음(ADR-0016 결정 4·9, 계획 0089 3단계에서 지움)"""
    run_id = finished(db_client, me)
    assert db_client.post(f"/v1/runs/{run_id}/verification/photo", headers=me, files=[jpeg("d3000_t1000.jpg")]).status_code == 404
    assert db_client.post(f"/v1/runs/{run_id}/verification/confirm", headers=me,
                          json={"attemptId": "x", "correct": True}).status_code == 404


def test_deadline_is_judged_at_arrival(db_client, me, db, monkeypatch):
    """요청이 마감 전에 도착했는데 사진을 받는 동안(느린 LTE) 마감이 지나감 → 도착한 때로 판단해 받음"""
    run_id = finished(db_client, me)
    real_parse = vr._parse_photos

    async def slow_parse(request):
        await asyncio.sleep(0.3)   # 사진을 받는 동안 마감(도착 뒤·지금 앞)이 지나감
        db.execute(update(Run).where(Run.id == run_id).values(verification_deadline=ago(seconds=0.1)))
        db.commit()
        return await real_parse(request)

    monkeypatch.setattr(vr, "_parse_photos", slow_parse)
    assert data(device(db_client, me, run_id))["status"] == "VERIFIED"
    assert run_row(db, run_id).official_source == "CONSOLE"


def test_device_in_time_wins_over_close_by_other_request(db_client, me, db, monkeypatch):
    """사진을 받는 동안 마감이 지나고 늦게 온 다른 요청(목록 조회 등)이 마감으로 닫아도, 마감 전에 도착한 이 요청으로 정함(#55 리뷰)"""
    run_id = finished(db_client, me)
    real_parse = vr._parse_photos

    async def slow_parse(request):
        await asyncio.sleep(0.3)   # 사진을 받는 동안 마감(도착 뒤·지금 앞)이 지나감
        db.execute(update(Run).where(Run.id == run_id).values(verification_deadline=ago(seconds=0.1)))
        close_expired(db, run_id=run_id)
        db.commit()
        return await real_parse(request)

    monkeypatch.setattr(vr, "_parse_photos", slow_parse)
    assert data(device(db_client, me, run_id))["status"] == "VERIFIED"


def test_two_devices_at_once_decide_once(db_client, me, db):
    run_id = finished(db_client, me)
    outs = run_together([lambda c, d=d: device(c, me, run_id, d=d, t=1000) for d in (3000, 3100)])
    bodies = [data(r) for r in outs]
    assert bodies[0] == bodies[1]   # 나중 요청은 먼저 정한 결과를 그대로
    assert len(db.scalars(select(Verification).where(Verification.run_id == run_id)).all()) == 1


def test_pause_widening_is_capped(db_client, me):
    # 앱이 꺼졌다 2시간 뒤 복구: 쉰 시간은 기기 시계라 10분까지만 넓힘
    run_id = started_id(db_client, me, cid="late", started=ago(minutes=59))
    assert finish(db_client, me, run_id, ended=ago(minutes=1), duration=1000).status_code == 200
    assert data(device(db_client, me, run_id, d=3000, t=1900))["status"] == "VERIFIED"   # +5분 + 10분 = +900초
    other = started_id(db_client, me, cid="late2", started=ago(minutes=59))
    finish(db_client, me, other, ended=ago(minutes=1), duration=1000)
    assert data(device(db_client, me, other, d=3000, t=1901))["reason"] == "MISMATCH"


def test_close_expired_for_lists(db_client, me, db):
    """기록 목록(BL-19·20)은 읽기 전에 close_expired를 부르면 DB 상태만 보면 됨."""
    a, b = finished(db_client, me, cid="a"), finished(db_client, me, cid="b")
    db.execute(update(Run).where(Run.id == a).values(verification_deadline=ago(seconds=1)))
    db.commit()
    assert close_expired(db) == 1
    db.commit()
    assert (run_row(db, a).status, run_row(db, a).unverified_reason, run_row(db, b).status) == ("UNVERIFIED", "TIMEOUT", "PENDING")


# ---------- #55 리뷰 후속(민재) ----------
def test_finish_resent_after_deadline_reports_closed(db_client, me, db):
    run_id = started_id(db_client, me, cid="late-finish", started=ago(minutes=20))
    ended = ago(minutes=1)
    assert data(finish(db_client, me, run_id, ended=ended, duration=600))["verification"] == "PENDING"
    db.execute(update(Run).where(Run.id == run_id).values(verification_deadline=ago(seconds=1)))
    db.commit()
    assert data(finish(db_client, me, run_id, ended=ended, duration=600))["verification"] == "UNVERIFIED"  # 응답을 못 받아 다시 보냄
    assert run_row(db, run_id).unverified_reason == "TIMEOUT"
