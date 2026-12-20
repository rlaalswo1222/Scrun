from datetime import date
from enum import Enum
from typing import Any, Optional

from pydantic import Field, StrictBool, field_validator

from ..core import nickname as nick
from ..core import timezones as tz
from ..core.model import CamelModel, UtcDatetime


class Me(CamelModel):
    user_id: str
    nickname: str
    height_cm: int
    weight_kg: int
    friend_code: str = Field(description="친구 추가용 코드")
    timezone: str
    created_at: UtcDatetime


class MeUpdate(CamelModel):
    """보낸 칸만 바뀜."""

    nickname: Optional[str] = Field(default=None, min_length=1, max_length=nick.RAW_MAX_LEN, description=nick.FORMAT_RULE)
    height_cm: Optional[int] = Field(default=None, ge=100, le=230)
    weight_kg: Optional[int] = Field(default=None, ge=20, le=250)
    timezone: Optional[str] = Field(default=None, max_length=tz.MAX_LEN, description=tz.RULE)

    @field_validator("nickname")
    @classmethod
    def _nickname(cls, v: Optional[str]) -> Optional[str]:
        return None if v is None else nick.validate_field(v)

    @field_validator("timezone")
    @classmethod
    def _timezone(cls, v: Optional[str]) -> Optional[str]:
        return None if v is None else tz.validate_field(v)


class NicknameReason(str, Enum):
    INVALID = "INVALID"  # 형식(길이·글자)
    NOT_ALLOWED = "NOT_ALLOWED"  # 금칙어
    DUPLICATED = "DUPLICATED"


class NicknameCheck(CamelModel):
    nickname: str = Field(description="서버가 정규화한 닉네임(가입 때 이대로 저장됨)")
    available: bool
    reason: Optional[NicknameReason] = Field(default=None, description="쓸 수 없을 때 이유")


class Settings(CamelModel):
    feed_share_default: bool = Field(description="새 기록을 피드에 공유할지 기본값(PRD: 켜짐)")


class SettingsUpdate(CamelModel):
    """보낸 칸만 바뀜."""

    feed_share_default: Optional[StrictBool] = Field(default=None, description="true/false만(\"yes\"·1 같은 값은 400)")


class Gait(str, Enum):
    WALK = "WALK"
    RUN = "RUN"


class CalibrationPoint(CamelModel):
    speed_kmh: float = Field(gt=0, le=25, description="안내한 러닝머신 속도")
    gait: Gait
    duration_s: int = Field(gt=0)


PLACE_ID_PATTERN = r"^pl_[A-Za-z0-9]{8,60}$"


class CalibrationUpload(CamelModel):
    points: list[CalibrationPoint] = Field(min_length=1, description="보정한 구간들")
    model: dict[str, Any] = Field(
        description="폰 SpeedEstimator가 만든 보정값(계수 등). 서버는 해석하지 않고 보관만. OCR 값은 넣지 않음(독립성 원칙)"
    )
    device: str = Field(description="보정한 폰 기종. 기종이 바뀌면 재보정 안내에 씀")
    place_id: Optional[str] = Field(
        default=None, pattern=PLACE_ID_PATTERN, max_length=64,
        description="폰이 만든 무작위 헬스장 ID(계획 0115). 좌표는 폰에만 있고 서버는 받지 않음. "
        "없으면(null) 장소 없이 올린 보정(위치를 모름·옛 빌드)",
    )


class Calibration(CalibrationUpload):
    created_at: UtcDatetime


class WeeklyGoalCycle(CamelModel):
    cycle_start: date
    target_count: int
    done_count: int


class WeeklyGoal(CamelModel):
    target_count: Optional[int] = Field(default=None, ge=1, le=7, description="목표를 안 정했으면 null")
    cycle_start: Optional[date] = Field(default=None, description="이번 주기 시작일(설정일부터 7일 단위)")
    cycle_end: Optional[date] = None
    done_count: int = Field(description="이번 주기 인정 횟수(인증 완료 + 3분 이상)")
    days_left: Optional[int] = None
    next_target_count: Optional[int] = Field(default=None, description="변경 예약값. 다음 주기부터 적용")
    ran_today: bool = Field(default=False, description="오늘(사용자 시간대) 끝난 러닝 중 1회로 인정된 것(인증 완료 + 3분 이상)이 "
                            "있는지. 목표가 없으면 false. 홈 B-01 \"오늘 달렸어요\"")
    history: list[WeeklyGoalCycle] = Field(description="이번 주기 앞의 주기 최대 7개(설정일 전은 없음), 옛 것부터. 이번 주기와 합쳐 H-07 최근 8주")


class WeeklyGoalUpdate(CamelModel):
    target_count: int = Field(ge=1, le=7)
