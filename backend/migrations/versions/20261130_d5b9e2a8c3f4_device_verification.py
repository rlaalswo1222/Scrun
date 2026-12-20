"""device verification

계기판을 폰이 읽고 바로 인증, 서버는 같은 사진을 뒤에서 다시 읽어 검증만(ADR-0016, 계획 0089).
verifications에 서버가 읽은 값·검증 상태·폰 시도 내역·앱·모델 버전. method DEVICE 줄의 read_*는 폰이 읽은 값.

Revision ID: d5b9e2a8c3f4
Revises: c4e8a1f7b2d9
Create Date: 2026-11-30 18:00:00

"""
from typing import Sequence, Union

from alembic import op
import sqlalchemy as sa
from sqlalchemy.dialects import postgresql


# revision identifiers, used by Alembic.
revision: str = 'd5b9e2a8c3f4'
down_revision: Union[str, Sequence[str], None] = 'c4e8a1f7b2d9'
branch_labels: Union[str, Sequence[str], None] = None
depends_on: Union[str, Sequence[str], None] = None


def upgrade() -> None:
    op.add_column("verifications", sa.Column("server_distance_m", sa.Integer(), nullable=True))
    op.add_column("verifications", sa.Column("server_duration_s", sa.Integer(), nullable=True))
    op.add_column("verifications", sa.Column("server_check", sa.Text(), nullable=True))
    op.add_column("verifications", sa.Column("device_attempts", postgresql.JSONB(astext_type=sa.Text()),
                                             server_default=sa.text("'[]'::jsonb"), nullable=False))
    op.add_column("verifications", sa.Column("app_version", sa.Text(), nullable=True))
    op.add_column("verifications", sa.Column("model_version", sa.Text(), nullable=True))
    # 서버가 다시 뜰 때 기다리던 검증을 "검증 못 함"으로 닫는 데 씀(줄이 메모리라 사라짐)
    op.create_index("ix_verifications_server_check_pending", "verifications", ["server_check"],
                    postgresql_where=sa.text("server_check = 'PENDING'"))


def downgrade() -> None:
    op.drop_index("ix_verifications_server_check_pending", table_name="verifications")
    for c in ("model_version", "app_version", "device_attempts", "server_check", "server_duration_s", "server_distance_m"):
        op.drop_column("verifications", c)
