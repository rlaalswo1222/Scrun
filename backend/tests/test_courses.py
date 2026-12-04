"""코스 목록·상세·맵 입장 진짜 흐름(테스트 DB, 계획 0021). 실행 전 DB가 떠 있어야 함."""
import threading
import time
from datetime import datetime, timedelta, timezone

import pytest
from sqlalchemy import delete, func, select, update

from app.core import occupancy, tokens
from app.core.occupancy import ENTRY_FRESH
from app.db.ids import new_id
from app.db.models import Calibration, Course, CourseEntry, Run, User
from app.realtime.hub import hub
from app.routers import courses as courses_router
from tests.helpers import bearer, data, fail, run_together, signup

COURSES = [  # 짧은 코스부터
    ("crs_space_loop", "우주 루프", 3000),
    ("crs_test_a", "테스트 코스 A", 6671),
    ("crs_test_b", "테스트 코스 B", 8776),
    ("crs_test_c", "테스트 코스 C", 9695),
    ("crs_test_d", "테스트 코스 D", 10884),
]
STALE = ENTRY_FRESH + timedelta(minutes=1)


@pytest.fixture
def db(test_db):
    s = test_db.Session()
    yield s
    s.close()


def user_id_of(headers) -> str:
    return tokens.decode(headers["Authorization"].split()[1])["sub"]


@pytest.fixture
def me(db_client):
    """(내 Authorization 헤더, 내 사용자 ID)."""
    headers = signup(db_client, "k_1")
    return headers, user_id_of(headers)


def add_user(db) -> str:
    uid = new_id()
    db.add(User(id=uid, nickname=f"u{uid[-8:]}", height_cm=170, weight_kg=60, friend_code=uid[-8:]))
    db.commit()
    return uid


def add_run(db, user_id, course_id="crs_test_a", status="ACTIVE", age=timedelta(0)):
    """age만큼 전에 마지막으로 갱신된 기록."""
    rid = new_id()
    now = datetime.now(timezone.utc)
    db.add(Run(id=rid, user_id=user_id, client_run_id=rid, course_id=course_id, goal_type="NONE",
               status=status, started_at=now - age - timedelta(minutes=1)))
    db.commit()
    if age:
        db.execute(update(Run).where(Run.id == rid).values(updated_at=now - age))
        db.commit()


def add_entry(db, user_id, course_id="crs_test_a", age=timedelta(0)):
    db.add(CourseEntry(user_id=user_id, course_id=course_id, entered_at=datetime.now(timezone.utc) - age))
    db.commit()


def calibrate(db, user_id):
    db.add(Calibration(id=new_id(), user_id=user_id, points=[], model={}, device="iPhone15,4"))
    db.commit()


def enter(client, headers, course="crs_test_a"):
    return client.post(f"/v1/courses/{course}/entries", headers=headers)


# ---------- 목록·상세 ----------
def test_list_courses_from_db(db_client, me):
    items = data(db_client.get("/v1/courses", headers=me[0]))
    assert [(c["courseId"], c["name"], c["lengthM"]) for c in items] == COURSES
    assert all(c["type"] == "LOOP_3D" and c["runnersNow"] == 0 and c["thumbnailUrl"] is None for c in items)


def test_runners_now_counts_people_in_the_map(db_client, me, db):
    """실시간 방에 붙은 사람 + 입장 2분 안에 아직 안 붙은 사람(계획 0029). 달리는 중 기록(runs)은 안 셈."""
    a, b, c, d, e, f = (add_user(db) for _ in range(6))
    add_entry(db, a)                                 # 입장만 하고 아직 안 붙음 → 셈
    add_entry(db, b, age=STALE)                      # 오래전 입장, 방에도 없음(앱 꺼짐) → 안 셈
    add_entry(db, c, age=STALE)                      # 오래전 입장했지만 방에 붙어 있음 → 셈
    hub.join("map_crs_test_a", "crs_test_a", 6671, c, "c")
    add_entry(db, d, course_id="crs_test_d", age=STALE)  # 자리는 코스 D로 옮겼는데 옛 방에 남음 → 코스 D로 셈
    hub.join("map_crs_test_a", "crs_test_a", 6671, d, "d")
    add_run(db, e)                                   # 달리는 중 기록만(입장 없음) → 안 셈
    add_entry(db, f, course_id="crs_test_d")
    counts = {x["courseId"]: x["runnersNow"] for x in data(db_client.get("/v1/courses", headers=me[0]))}
    assert counts == {"crs_space_loop": 0, "crs_test_a": 2, "crs_test_b": 0, "crs_test_c": 0, "crs_test_d": 2}
    assert data(db_client.get("/v1/courses/crs_test_a", headers=me[0]))["runnersNow"] == 2


def test_disconnected_runner_counts_until_grace_ends(db_client, me, db):
    a = add_user(db)
    add_entry(db, a, age=STALE)
    conn, _ = hub.join("map_crs_test_a", "crs_test_a", 6671, a, "a")
    hub.leave(conn)                                  # 끊겼지만 30초 안 → 셈
    assert data(db_client.get("/v1/courses/crs_test_a", headers=me[0]))["runnersNow"] == 1


def test_count_does_not_depend_on_which_courses_are_asked(db_client, me, db):
    """옛 방에 남았지만 자리는 코스 D로 옮긴 사람: 목록·상세(= 입장 검사와 같은 계산) 모두 코스 D로 같은 수."""
    d = add_user(db)
    add_entry(db, d, course_id="crs_test_d", age=STALE)
    hub.join("map_crs_test_a", "crs_test_a", 6671, d, "d")
    listed = {x["courseId"]: x["runnersNow"] for x in data(db_client.get("/v1/courses", headers=me[0]))}
    detail = data(db_client.get("/v1/courses/crs_test_d", headers=me[0]))["runnersNow"]
    assert listed["crs_test_d"] == detail == 1 and listed["crs_test_a"] == 0


def test_course_detail(db_client, me):
    d = data(db_client.get("/v1/courses/crs_space_loop", headers=me[0]))
    assert d["courseId"] == "crs_space_loop" and d["lengthM"] == 3000 and d["maxRunnersPerMap"] == 20
    assert d["description"] and d["mood"] and d["thumbnailUrl"] is None


def test_unknown_course_is_404(db_client, me):
    fail(db_client.get("/v1/courses/crs_x", headers=me[0]), 404, "COURSE_NOT_FOUND")
    fail(enter(db_client, me[0], "crs_x"), 404, "COURSE_NOT_FOUND")


@pytest.fixture
def hidden_course(db):
    """목록에서 숨긴 테스트 전용 코스(운영 코스·테스트 코스는 건드리지 않음)."""
    db.add(Course(id="crs_test_hidden", name="숨긴 코스", type="LOOP_3D", length_m=3000, active=False))
    db.commit()
    yield "crs_test_hidden"
    db.execute(delete(CourseEntry).where(CourseEntry.course_id == "crs_test_hidden"))
    db.execute(delete(Course).where(Course.id == "crs_test_hidden"))
    db.commit()


def test_hidden_course_is_gone(db_client, me, db, hidden_course):
    assert hidden_course not in [c["courseId"] for c in data(db_client.get("/v1/courses", headers=me[0]))]
    fail(db_client.get(f"/v1/courses/{hidden_course}", headers=me[0]), 404, "COURSE_NOT_FOUND")
    calibrate(db, me[1])
    fail(enter(db_client, me[0], hidden_course), 404, "COURSE_NOT_FOUND")


ISLAND = ("crs_lake_loop", "crs_coast_run", "crs_forest_run", "crs_island_tour")


def test_island_courses_are_hidden(db_client, me, db):
    """12/04 섬 맵 코스 4개 숨김(계획 0097): 줄은 남고(옛 기록의 외래 키) 목록·상세·입장에서 빠짐, 옛 기록은 코스 이름 그대로."""
    assert len(db.scalars(select(Course.id).where(Course.id.in_(ISLAND), Course.active.is_(False))).all()) == 4
    listed = [c["courseId"] for c in data(db_client.get("/v1/courses", headers=me[0]))]
    assert not set(ISLAND) & set(listed) and "crs_space_loop" in listed
    calibrate(db, me[1])
    for cid in ISLAND:
        fail(db_client.get(f"/v1/courses/{cid}", headers=me[0]), 404, "COURSE_NOT_FOUND")
        fail(enter(db_client, me[0], cid), 404, "COURSE_NOT_FOUND")
    add_run(db, me[1], course_id="crs_lake_loop", status="UNVERIFIED")
    runs = data(db_client.get("/v1/runs", headers=me[0]))["items"]
    assert runs[0]["courseId"] == "crs_lake_loop" and runs[0]["courseName"] == "노을 호수 한 바퀴"


# ---------- 맵 입장 ----------
def test_entry_needs_calibration(db_client, me, db):
    fail(enter(db_client, me[0]), 409, "CALIBRATION_REQUIRED")
    assert db.scalar(select(CourseEntry).where(CourseEntry.user_id == me[1])) is None


def test_entry_takes_a_seat(db_client, me, db):
    calibrate(db, me[1])
    e = data(enter(db_client, me[0]))
    assert e["mapInstanceId"] == "map_crs_test_a" and e["courseId"] == "crs_test_a"
    assert 0 <= e["entryPositionM"] <= 6671
    assert e["realtime"]["url"] == "ws://testserver/v1/realtime"
    claims = tokens.decode_realtime(e["realtime"]["token"])
    assert claims["sub"] == me[1] and claims["map"] == "map_crs_test_a"
    assert db.scalar(select(CourseEntry.course_id).where(CourseEntry.user_id == me[1])) == "crs_test_a"
    other = signup(db_client, "k_77")
    assert data(db_client.get("/v1/courses/crs_test_a", headers=other))["runnersNow"] == 1


def test_viewer_is_not_counted(db_client, me, db):
    """목록·상세는 보는 사람을 빼고 셈: 맵에서 막 나와 앱의 leave보다 상세 요청이 먼저 닿아도 나를 1명으로 안 보임."""
    calibrate(db, me[1])
    data(enter(db_client, me[0]))
    assert data(db_client.get("/v1/courses/crs_test_a", headers=me[0]))["runnersNow"] == 0
    listed = {x["courseId"]: x["runnersNow"] for x in data(db_client.get("/v1/courses", headers=me[0]))}
    assert listed["crs_test_a"] == 0


def test_entering_another_course_moves_the_seat(db_client, me, db):
    calibrate(db, me[1])
    data(enter(db_client, me[0]))
    data(enter(db_client, me[0], "crs_test_d"))
    other = signup(db_client, "k_77")
    counts = {x["courseId"]: x["runnersNow"] for x in data(db_client.get("/v1/courses", headers=other))}
    assert counts["crs_test_a"] == 0 and counts["crs_test_d"] == 1


def test_21st_person_is_refused(db_client, me, db):
    calibrate(db, me[1])
    others = [add_user(db) for _ in range(20)]
    for uid in others[:10]:
        add_entry(db, uid, age=STALE)                # 방에 붙어 있는 10명
        hub.join("map_crs_test_a", "crs_test_a", 6671, uid, uid)
    for uid in others[10:19]:
        add_entry(db, uid)                           # 입장만 한 9명
    add_entry(db, others[19], age=STALE)             # 오래전 입장, 방에 없음 → 안 셈
    data(enter(db_client, me[0]))                    # 나 말고 19명 → 들어감
    data(enter(db_client, me[0]))                    # 이미 들어온 사람이 다시 들어와도 됨

    hub.join("map_crs_test_a", "crs_test_a", 6671, others[19], "x")  # 나 말고 20명
    fail(enter(db_client, me[0]), 409, "COURSE_FULL")
    data(enter(db_client, me[0], "crs_test_d"))  # 다른 코스는 들어감


def test_full_check_comes_after_calibration(db_client, me, db):
    for _ in range(20):
        add_entry(db, add_user(db))
    fail(enter(db_client, me[0]), 409, "CALIBRATION_REQUIRED")


def test_concurrent_entries_never_exceed_max(db_client, db, monkeypatch):
    """19명이 있을 때 세 명이 동시에 들어오면 한 명만 들어간다(코스 줄 잠금)."""
    for _ in range(19):
        add_entry(db, add_user(db))
    newcomers = [signup(db_client, f"k_{30 + i}") for i in range(3)]
    for h in newcomers:
        calibrate(db, user_id_of(h))

    barrier = threading.Barrier(3, timeout=10)
    original_course, original_count = courses_router._active_course, occupancy.count_present

    def course_at_once(*args, **kwargs):             # 세 요청이 동시에 잠금을 시도하게
        if "lock" in kwargs:
            barrier.wait()
        return original_course(*args, **kwargs)

    def slow_count(*args, **kwargs):                 # 세고 나서 쓰기 전까지 틈을 벌림(잠금이 없으면 셋 다 19명을 봄)
        out = original_count(*args, **kwargs)
        time.sleep(0.3)
        return out

    monkeypatch.setattr(courses_router, "_active_course", course_at_once)
    monkeypatch.setattr(courses_router, "count_present", slow_count)
    results = run_together([lambda c, h=h: enter(c, h) for h in newcomers])
    assert sorted(r.status_code for r in results) == [201, 409, 409], [r.text for r in results]
    assert db.scalar(select(func.count()).select_from(CourseEntry).where(CourseEntry.course_id == "crs_test_a")) == 20


@pytest.mark.parametrize("method,path", [
    ("GET", "/v1/courses"), ("GET", "/v1/courses/crs_test_a"), ("POST", "/v1/courses/crs_test_a/entries")])
def test_needs_real_login(db_client, method, path):
    fail(db_client.request(method, path), 401, "UNAUTHORIZED")
    fail(db_client.request(method, path, headers=bearer("demo")), 401, "UNAUTHORIZED")
    first = data(db_client.post("/v1/auth/kakao", json={"kakaoAccessToken": "k_9"}))
    fail(db_client.request(method, path, headers=bearer(first["signupToken"])), 403, "SIGNUP_REQUIRED")
