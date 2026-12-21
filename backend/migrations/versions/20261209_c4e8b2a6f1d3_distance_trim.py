"""distance trim

거리 배율(계획 0116): 보정 한 건마다 배율 하나(distance_trims)를 두고 계기판 인증으로 ±10% 안에서 조금씩 배운다.
맵 입장·러닝에 그때 준 배율과 보정을 남긴다(원본 센서 거리 = sensor_distance_m ÷ 배율). 이미 있는 기록은 null(배율 없이 달림).
계획 0110 마이그레이션(f3a8d1c6b2e9)은 아직 develop에 없음: 그쪽이 나중에 머지되면 down_revision을 이것(c4e8b2a6f1d3)으로 바꾼다.

Revision ID: c4e8b2a6f1d3
Revises: a7c2e5f8d1b4
Create Date: 2026-12-09 20:00:00

"""
from typing import Sequence, Union

import sqlalchemy as sa
from alembic import op
from sqlalchemy.dialects import postgresql


# revision identifiers, used by Alembic.
revision: str = 'c4e8b2a6f1d3'
down_revision: Union[str, Sequence[str], None] = 'a7c2e5f8d1b4'
branch_labels: Union[str, Sequence[str], None] = None
depends_on: Union[str, Sequence[str], None] = None


def upgrade() -> None:
    op.create_table(
        "distance_trims",
        sa.Column("calibration_id", sa.Text(), sa.ForeignKey("calibrations.id", ondelete="CASCADE"), primary_key=True),
        sa.Column("user_id", sa.Text(), sa.ForeignKey("users.id", ondelete="CASCADE"), nullable=False),
        sa.Column("log_trim", sa.Double(), nullable=False),
        sa.Column("var", sa.Double(), nullable=False),
        sa.Column("n", sa.Integer(), nullable=False),
        sa.Column("recent", postgresql.JSONB(), nullable=False),
        sa.Column("recalibrate", sa.Boolean(), nullable=False),
        sa.Column("updated_at", sa.DateTime(timezone=True), server_default=sa.func.now(), nullable=False),
    )
    op.create_index("ix_distance_trims_user_id", "distance_trims", ["user_id"])
    for table in ("course_entries", "runs"):
        op.add_column(table, sa.Column("calibration_id", sa.Text(),
                                       sa.ForeignKey("calibrations.id", ondelete="SET NULL"), nullable=True))
        op.add_column(table, sa.Column("distance_trim", sa.Double(), nullable=True))
    op.add_column("runs", sa.Column("trim_learned", sa.Boolean(), server_default=sa.text("false"), nullable=False))


def downgrade() -> None:
    op.drop_column("runs", "trim_learned")
    for table in ("runs", "course_entries"):
        op.drop_column(table, "distance_trim")
        op.drop_column(table, "calibration_id")
    op.drop_index("ix_distance_trims_user_id", table_name="distance_trims")
    op.drop_table("distance_trims")
