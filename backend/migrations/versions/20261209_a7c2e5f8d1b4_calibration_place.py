"""calibration place

보정에 헬스장 ID 칸(place_id)을 더한다(계획 0115, ADR-0005 "사람 × 헬스장마다 저장").
ID는 폰이 만든 무작위 값이고 좌표는 폰에만 둔다(서버는 어디인지 모름). 이미 있는 보정은 null(장소 없음)로 남는다.
계획 0110 마이그레이션(f3a8d1c6b2e9)도 부모가 e6c1a9d3f7b2라, 나중에 머지하는 쪽이 down_revision을 앞의 것으로 바꾼다.

Revision ID: a7c2e5f8d1b4
Revises: e6c1a9d3f7b2
Create Date: 2026-12-09 15:00:00

"""
from typing import Sequence, Union

import sqlalchemy as sa
from alembic import op


# revision identifiers, used by Alembic.
revision: str = 'a7c2e5f8d1b4'
down_revision: Union[str, Sequence[str], None] = 'e6c1a9d3f7b2'
branch_labels: Union[str, Sequence[str], None] = None
depends_on: Union[str, Sequence[str], None] = None


def upgrade() -> None:
    op.add_column("calibrations", sa.Column("place_id", sa.Text(), nullable=True))
    op.create_index("ix_calibrations_user_id_place_id_created_at", "calibrations",
                    ["user_id", "place_id", "created_at"])


def downgrade() -> None:
    op.drop_index("ix_calibrations_user_id_place_id_created_at", table_name="calibrations")
    op.drop_column("calibrations", "place_id")
