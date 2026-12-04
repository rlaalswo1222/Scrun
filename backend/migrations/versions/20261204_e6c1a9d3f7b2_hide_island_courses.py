"""hide island courses

섬 맵(Island01) 코스 4개를 숨긴다(12/04 민재 결정: 맵은 우주 루프 하나만, ADR-0013·계획 0097).
줄은 지우지 않는다: 그 코스로 달린 기록(runs)이 외래 키로 가리키고, 기록·피드 화면에 코스 이름이 계속 나와야 한다.
숨긴 코스는 목록에 안 나오고 상세·입장·같이 달리기가 404(COURSE_NOT_FOUND, routers/courses._active_course).
그 코스의 맵 자리(course_entries)는 지운다(남겨 두면 인원 세기에 남음).

Revision ID: e6c1a9d3f7b2
Revises: d5b9e2a8c3f4
Create Date: 2026-12-04 22:00:00

"""
from typing import Sequence, Union

from alembic import op


# revision identifiers, used by Alembic.
revision: str = 'e6c1a9d3f7b2'
down_revision: Union[str, Sequence[str], None] = 'd5b9e2a8c3f4'
branch_labels: Union[str, Sequence[str], None] = None
depends_on: Union[str, Sequence[str], None] = None


ISLAND = ("crs_lake_loop", "crs_coast_run", "crs_forest_run", "crs_island_tour")
_IDS = ", ".join(f"'{i}'" for i in ISLAND)


def upgrade() -> None:
    op.execute(f"DELETE FROM course_entries WHERE course_id IN ({_IDS})")
    op.execute(f"UPDATE courses SET active = false WHERE id IN ({_IDS})")


def downgrade() -> None:
    op.execute(f"UPDATE courses SET active = true WHERE id IN ({_IDS})")
