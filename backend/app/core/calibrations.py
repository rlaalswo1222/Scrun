"""보정 고르기 한 곳(계획 0115·0116): GET /users/me/calibration, 맵 입장의 거리 배율, 앱 MapScreen이 모두 같은 규칙으로 고른다."""
from typing import Optional

from sqlalchemy import select
from sqlalchemy.orm import Session

from ..db.models import Calibration


def latest(db: Session, user_id: str, place_id: Optional[str] = None) -> Optional[Calibration]:
    """가장 최근 보정. place_id를 주면 그 헬스장 것만(없으면 None), 안 주면 장소와 상관없이.
    ID가 시간순(ULID)이라 같은 시각에 두 번 올려도 나중 것이 위."""
    q = select(Calibration).where(Calibration.user_id == user_id)
    if place_id is not None:
        q = q.where(Calibration.place_id == place_id)
    return db.scalar(q.order_by(Calibration.created_at.desc(), Calibration.id.desc()).limit(1))
