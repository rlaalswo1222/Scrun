from app.testenv import use_test_settings

use_test_settings()  # app보다 먼저(임시 서명 키 + 가짜 카카오)

import pytest
from fastapi.testclient import TestClient

from app.db.testing import TestDatabase
from app.main import app
from app.realtime.hub import hub


# 테스트 전용 코스(운영 코스는 우주 루프 하나뿐이라, 다른 코스로 옮기기·코스별 인원·길이 순 같은 검사에 씀).
# 길이는 옛 섬 코스 4개와 같다(계획 0097: 섬 코스를 숨기면서 테스트가 쓰던 코스를 이것으로 바꿈)
TEST_COURSES = [
    ("crs_test_a", "테스트 코스 A", 6671),
    ("crs_test_b", "테스트 코스 B", 8776),
    ("crs_test_c", "테스트 코스 C", 9695),
    ("crs_test_d", "테스트 코스 D", 10884),
]


def _seed_test_courses(tdb: TestDatabase) -> None:
    from sqlalchemy.dialects.postgresql import insert

    from app.db.models import Course
    rows = [{"id": i, "name": n, "type": "LOOP_3D", "length_m": m, "active": True} for i, n, m in TEST_COURSES]
    with tdb.engine.begin() as conn:
        stmt = insert(Course).values(rows)
        conn.execute(stmt.on_conflict_do_update(index_elements=[Course.id], set_={
            "name": stmt.excluded.name, "length_m": stmt.excluded.length_m, "active": True}))


@pytest.fixture(scope="session")
def test_db():
    tdb = TestDatabase(app).start()
    _seed_test_courses(tdb)
    yield tdb
    tdb.reset()  # 테스트 코스를 가리키는 기록·자리부터(사용자 CASCADE)
    tdb.remove_test_courses()
    tdb.stop()


@pytest.fixture
def db_client(test_db):
    """진짜 API 테스트용: 테스트 DB를 비우고 시작."""
    test_db.reset()
    hub.reset()  # 실시간 방(메모리)도 비움
    return TestClient(app)


@pytest.fixture
def remote_link(monkeypatch):
    """일반 API가 허브를 같은 프로세스가 아니라 내부 API(HTTP)로 부르게 바꿔 끼움(계획 0073, app/realtime/link.py).
    내부 API는 같은 앱(테스트 클라이언트)에 붙어 있어, 실시간 프로세스를 따로 띄운 것과 같은 길을 지난다.
    라우터는 모두 link.hub_link로 부르므로 여기 한 곳만 바꾸면 된다(직접 부르면 test_realtime_link가 실패)."""
    from app.core.config import settings
    from app.realtime import link
    remote = link.RemoteHub("http://testserver", link.internal_token(settings.jwt_secret), client=TestClient(app))
    monkeypatch.setattr(link, "hub_link", remote)
    return remote
