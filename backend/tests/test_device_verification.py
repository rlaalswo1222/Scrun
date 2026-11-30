"""폰이 읽고 바로 인증, 서버는 뒤에서 검증만(ADR-0016, 계획 0089). 서버 OCR은 가짜(파일 이름으로 값)."""
import json
import threading

import pytest
from sqlalchemy import select, update

from app.core import device_check
from app.core.ocr import EngineUnavailable, FakeOcr, get_ocr
from app.db.models import Run, RunReward, UserProgress, Verification
from app.main import app
from tests.helpers import data, fail
from tests.test_runs import ago, db, me  # noqa: F401  (db·me는 fixture)
from tests.test_verification import finished, jpeg, photo, run_row, skip


@pytest.fixture(autouse=True)
def fake_ocr():
    app.dependency_overrides[get_ocr] = FakeOcr
    yield
    device_check.checker.join()   # 다음 테스트가 DB를 비우기 전에 뒤 검증을 끝냄
    app.dependency_overrides.pop(get_ocr, None)


def device(client, headers, run_id, *names, d=3000, t=1000, attempts=(), read=None, files=None):
    body = read if read is not None else json.dumps(
        {"distanceM": d, "durationS": t, "attempts": list(attempts), "appVersion": "0.9.0", "modelVersion": "test-1"})
    return client.post(f"/v1/runs/{run_id}/verification/device", headers=headers,
                       files=files or [jpeg(n) for n in names], data={"read": body})


def checked(db, run_id) -> Verification:
    device_check.checker.join()
    db.expire_all()
    return db.scalar(select(Verification).where(Verification.run_id == run_id, Verification.method == "DEVICE")
                     .order_by(Verification.created_at.desc()).limit(1))


def progress(db) -> UserProgress:
    db.expire_all()
    return db.scalar(select(UserProgress))


def test_phone_read_verifies_at_once_and_server_agrees(db_client, me, db):
    run_id = finished(db_client, me, distance=3000, duration=1000)
    out = data(device(db_client, me, run_id, "d3120_t1030.jpg", d=3120, t=1030,
                      attempts=[{"answer": "UNREADABLE"}, {"distanceM": 3720, "durationS": 1030, "answer": "WRONG"}]))
    assert out["status"] == "VERIFIED" and out["console"] == {"distanceM": 3120, "durationS": 1030}
    assert out["rewards"]["xpAfterM"] == 3120 and out["rewards"]["levelAfter"] == 2
    v = checked(db, run_id)
    assert (v.server_check, v.server_distance_m, v.server_duration_s) == ("MATCH", 3120, 1030)
    assert (v.read_distance_m, v.read_duration_s, v.confirmed, v.app_version, v.model_version) == (3120, 1030, True, "0.9.0", "test-1")
    assert [a["answer"] for a in v.device_attempts] == ["UNREADABLE", "WRONG"] and v.device_attempts[1]["distanceM"] == 3720
    assert run_row(db, run_id).status == "VERIFIED"


def test_server_reads_different_values_revokes(db_client, me, db):
    """앱을 고쳐 다른 값을 보냄 → 응답은 인증 완료, 서버 검증 뒤 미인증 + 경험치·레벨 되돌림."""
    run_id = finished(db_client, me, distance=3000, duration=1000)
    out = data(device(db_client, me, run_id, "d2500_t1000.jpg", d=3120, t=1000))
    assert out["status"] == "VERIFIED" and out["rewards"]["levelAfter"] == 2
    v = checked(db, run_id)
    assert (v.server_check, v.server_distance_m) == ("DIFF", 2500)
    run = run_row(db, run_id)
    assert (run.status, run.unverified_reason, run.official_source, run.official_distance_m) == \
        ("UNVERIFIED", "SERVER_MISMATCH", "SENSOR", 3000)
    p = progress(db)
    assert (p.xp_m, p.verified_count, p.level, p.outfit_stage) == (0, 0, 1, 1)
    reward = db.get(RunReward, run_id)
    assert (reward.status, reward.xp_before_m, reward.xp_after_m, reward.weekly_counted) == ("UNVERIFIED", 0, 0, False)
    assert (run.console_distance_m, v.read_distance_m) == (2500, 3120), "기록엔 서버 값, 시도 줄엔 폰이 보낸 값"
    shown = data(db_client.get(f"/v1/runs/{run_id}/rewards", headers=me))
    assert (shown["xpAfterM"], shown["levelAfter"], shown["weeklyGoal"]["counted"]) == (0, 1, False)


def test_revoke_takes_the_run_out_of_the_weekly_goal(db_client, me, db):
    assert db_client.put("/v1/users/me/weekly-goal", headers=me, json={"targetCount": 3}).status_code == 200
    run_id = finished(db_client, me, distance=3000, duration=1000)
    out = data(device(db_client, me, run_id, "d2000_t1000.jpg"))
    assert out["rewards"]["weeklyGoal"]["doneCount"] == 1
    device_check.checker.join()
    goal = data(db_client.get("/v1/users/me/weekly-goal", headers=me))
    assert goal["doneCount"] == 0


def test_revoke_keeps_other_runs_xp(db_client, me, db):
    first = finished(db_client, me, distance=3000, duration=1000, cid="a")
    assert data(device(db_client, me, first, "d3000_t1000.jpg"))["status"] == "VERIFIED"
    second = finished(db_client, me, distance=3000, duration=1000, cid="b")
    assert data(device(db_client, me, second, "d2000_t1000.jpg", d=3000, t=1000))["status"] == "VERIFIED"
    device_check.checker.join()
    p = progress(db)
    assert (p.xp_m, p.verified_count, p.level) == (3000, 1, 2)
    assert run_row(db, first).status == "VERIFIED"


@pytest.mark.parametrize("name", ["blur.jpg", "unsupported.jpg", "d0_t1000.jpg", "corrupt.jpg"])
def test_server_cannot_read_keeps_verified(db_client, me, db, name):
    run_id = finished(db_client, me)
    assert data(device(db_client, me, run_id, name))["status"] == "VERIFIED"
    v = checked(db, run_id)
    assert v.server_check == "UNREADABLE"
    assert run_row(db, run_id).status == "VERIFIED"
    if name.startswith("d0"):   # 말이 안 되는 값도 남김(폰·서버 비교용), 판정엔 안 씀
        assert (v.server_distance_m, v.server_duration_s) == (0, 1000)


def test_sensor_mismatch_is_unverified_at_once(db_client, me, db):
    run_id = finished(db_client, me, distance=3000, duration=1000)
    out = data(device(db_client, me, run_id, "d5100_t1000.jpg", d=5100, t=1000))
    assert (out["status"], out["reason"]) == ("UNVERIFIED", "MISMATCH")
    assert [r["ok"] for r in out["comparison"]] == [False, True]
    assert checked(db, run_id).server_check == "MATCH"
    assert run_row(db, run_id).unverified_reason == "MISMATCH"


def test_diff_on_mismatch_run_changes_nothing(db_client, me, db):
    run_id = finished(db_client, me, distance=3000, duration=1000)
    data(device(db_client, me, run_id, "d3000_t1000.jpg", d=5100, t=1000))
    assert checked(db, run_id).server_check == "DIFF"
    assert run_row(db, run_id).unverified_reason == "MISMATCH"


@pytest.mark.parametrize("d,t", [(0, 1000), (3000, 0), (30000, 1000)])   # 30 km를 1000초 = 108 km/h
def test_implausible_phone_read_is_rejected(db_client, me, db, d, t):
    run_id = finished(db_client, me)
    fail(device(db_client, me, run_id, "x.jpg", d=d, t=t), 400, "VALIDATION_ERROR")
    assert run_row(db, run_id).status == "PENDING"


@pytest.mark.parametrize("read", ["", "{", '{"distanceM": 3000}', '{"distanceM": "a", "durationS": 1}',
                                  json.dumps({"distanceM": 3000, "durationS": 1000, "attempts": [{"answer": "MAYBE"}]}),
                                  json.dumps({"distanceM": 3000, "durationS": 1000, "attempts": [{"answer": "CORRECT"}]})])
def test_bad_read_field(db_client, me, read):
    run_id = finished(db_client, me)
    fail(device(db_client, me, run_id, "x.jpg", read=read), 400, "VALIDATION_ERROR")


def test_missing_read_or_extra_field(db_client, me):
    run_id = finished(db_client, me)
    r = db_client.post(f"/v1/runs/{run_id}/verification/device", headers=me, files=[jpeg("x.jpg")])
    fail(r, 400, "VALIDATION_ERROR")
    r = db_client.post(f"/v1/runs/{run_id}/verification/device", headers=me, files=[jpeg("x.jpg")],
                       data={"read": json.dumps({"distanceM": 3000, "durationS": 1000}), "other": "1"})
    fail(r, 400, "VALIDATION_ERROR")


def test_retry_after_decided_gives_first_result(db_client, me, db):
    run_id = finished(db_client, me)
    files = [jpeg("d3000_t1000.jpg")]
    first = data(device(db_client, me, run_id, files=files))
    again = data(device(db_client, me, run_id, files=files, d=3100))
    assert (first["status"], again["status"], again["console"]) == ("VERIFIED", "VERIFIED", first["console"])
    device_check.checker.join()
    db.expire_all()
    assert len(db.scalars(select(Verification.id).where(Verification.run_id == run_id)).all()) == 1


def test_after_deadline_is_closed(db_client, me, db):
    run_id = finished(db_client, me)
    db.execute(update(Run).where(Run.id == run_id).values(verification_deadline=ago(seconds=1)))
    db.commit()
    fail(device(db_client, me, run_id, "d3000_t1000.jpg"), 409, "VERIFICATION_CLOSED")
    assert (run_row(db, run_id).status, run_row(db, run_id).unverified_reason) == ("UNVERIFIED", "TIMEOUT")


def test_no_engine_still_verifies_unchecked(db_client, me, db):
    app.dependency_overrides[get_ocr] = lambda: None
    run_id = finished(db_client, me)
    assert data(device(db_client, me, run_id, "d2000_t1000.jpg"))["status"] == "VERIFIED"
    assert checked(db, run_id).server_check == "UNCHECKED"


class Broken:
    def read(self, photos):
        raise EngineUnavailable("밀림")


def test_engine_unavailable_is_unchecked(db_client, me, db):
    app.dependency_overrides[get_ocr] = Broken
    run_id = finished(db_client, me)
    assert data(device(db_client, me, run_id, "d2000_t1000.jpg"))["status"] == "VERIFIED"
    assert checked(db, run_id).server_check == "UNCHECKED"
    assert run_row(db, run_id).status == "VERIFIED"


def test_full_queue_skips_check_not_user(db_client, me, db, monkeypatch):
    gate = threading.Event()

    class Slow(FakeOcr):
        def read(self, photos):
            gate.wait(10)
            return super().read(photos)

    small = device_check.DeviceChecker(workers=1, max_queued=1)
    monkeypatch.setattr(device_check, "checker", small)
    app.dependency_overrides[get_ocr] = Slow
    runs = [finished(db_client, me, cid=f"c{i}") for i in range(3)]
    try:
        outs = [data(device(db_client, me, r, "d3000_t1000.jpg")) for r in runs]   # 하나는 읽는 중, 하나는 줄, 하나는 넘침
    finally:
        gate.set()
        small.join()
    assert [o["status"] for o in outs] == ["VERIFIED"] * 3
    db.expire_all()
    checks = sorted(db.scalars(select(Verification.server_check).where(Verification.method == "DEVICE")))
    assert checks == ["MATCH", "MATCH", "UNCHECKED"]


def test_photo_from_another_run_asks_retake(db_client, me, db):
    first = finished(db_client, me, cid="a")
    files = [jpeg("d3000_t1000.jpg")]
    assert data(device(db_client, me, first, files=files))["status"] == "VERIFIED"
    second = finished(db_client, me, cid="b")
    out = data(device(db_client, me, second, files=files))
    assert out["status"] == "RETAKE_REQUIRED"
    assert run_row(db, second).status == "PENDING"
    row = db.scalar(select(Verification).where(Verification.run_id == second))
    assert (row.confirmed, row.read_distance_m, row.server_check) == (None, 3000, None)
    # 옛 사진 흐름의 다시 찍기 횟수엔 안 셈
    assert data(photo(db_client, me, second, "blur.jpg"))["retakesLeft"] == 3


def test_give_up_with_phone_attempts(db_client, me, db):
    run_id = finished(db_client, me)
    r = db_client.post(f"/v1/runs/{run_id}/verification/skip", headers=me,
                       json={"reason": "RETAKE_GIVEN_UP", "attempts": [{"answer": "UNREADABLE"}, {"answer": "UNSUPPORTED"}]})
    assert (data(r)["status"], data(r)["reason"]) == ("UNVERIFIED", "UNSUPPORTED_CONSOLE")
    db.expire_all()
    row = db.scalar(select(Verification).where(Verification.run_id == run_id))
    assert [a["answer"] for a in row.device_attempts] == ["UNREADABLE", "UNSUPPORTED"]
    other = finished(db_client, me, cid="c2")
    r = db_client.post(f"/v1/runs/{other}/verification/skip", headers=me,
                       json={"reason": "RETAKE_GIVEN_UP", "attempts": [{"distanceM": 1, "durationS": 2, "answer": "WRONG"}]})
    assert data(r)["reason"] == "RETAKE_GIVEN_UP"
    assert data(skip(db_client, me, finished(db_client, me, cid="c3")))["reason"] == "SKIPPED"   # 시도 내역 없이도 그대로


def test_close_lost_marks_pending_unchecked(db_client, me, db, test_db):
    app.dependency_overrides[get_ocr] = lambda: None
    run_id = finished(db_client, me)
    data(device(db_client, me, run_id, "d3000_t1000.jpg"))
    db.execute(update(Verification).where(Verification.run_id == run_id).values(server_check="PENDING"))
    db.commit()
    assert device_check.close_lost(test_db.Session) == 1
    assert checked(db, run_id).server_check == "UNCHECKED"


def test_old_photo_flow_still_works(db_client, me):
    """앱이 새 흐름으로 바뀔 때까지(계획 0089 1단계 6) 서버가 읽는 길도 그대로."""
    run_id = finished(db_client, me)
    assert data(photo(db_client, me, run_id, "d3000_t1000.jpg"))["status"] == "CONFIRM_REQUIRED"
