from enum import Enum
from typing import Optional

from pydantic import Field, field_validator

from ..core.model import CamelModel, UtcDatetime
from .common import RunStats
from .progress import Rewards


class VerificationStatus(str, Enum):
    VERIFIED = "VERIFIED"
    UNVERIFIED = "UNVERIFIED"
    RETAKE_REQUIRED = "RETAKE_REQUIRED"  # 진행 중 상태, 저장되지 않음: 다른 기록에 쓴 사진(폰이 다시 찍음)
    # 옛 사진 API의 CONFIRM_REQUIRED(값 확인)는 계획 0089에서 지움. DB 시도 줄에는 과거 기록으로 남음


class UnverifiedReason(str, Enum):
    MISMATCH = "MISMATCH"  # 계기판과 센서 차이가 허용 오차 초과
    UNSUPPORTED_CONSOLE = "UNSUPPORTED_CONSOLE"  # OCR 불가 계기판(엔진이 판단했거나 다시 찍기를 다 써도 못 읽음)
    SKIPPED = "SKIPPED"  # 촬영 없이 마무리
    TIMEOUT = "TIMEOUT"  # 촬영 제한 시간 초과
    RETAKE_GIVEN_UP = "RETAKE_GIVEN_UP"
    SERVER_MISMATCH = "SERVER_MISMATCH"  # 폰이 읽어 인증 완료였는데 서버가 같은 사진을 다르게 읽음(ADR-0016, 뒤에서 바뀜)


class ComparisonRow(CamelModel):
    item: str = Field(description="distance 또는 duration")
    console: Optional[float] = None
    sensor: float
    diff_ratio: Optional[float] = Field(default=None, description="(계기판 − 센서) / 계기판")
    ok: bool = Field(description="허용 범위 안인지. 시간은 일시정지가 있었으면 위쪽을 쉰 만큼 넓혀 봄")


class VerificationResult(CamelModel):
    status: VerificationStatus
    reason: Optional[UnverifiedReason] = Field(default=None, description="UNVERIFIED면 미인증 사유, RETAKE_REQUIRED면 null(다른 기록에 쓴 사진)")
    console: Optional[RunStats] = Field(default=None, description="계기판 값(정해진 기록: 폰이 읽고 맞아요를 누른 값, 서버 검증으로 미인증이 됐으면 서버가 읽은 값)")
    sensor: RunStats
    comparison: list[ComparisonRow] = Field(description="센서 대조 표. 계기판 값 없이 정해졌으면(건너뛰기 등)·다시 찍기면 빈 목록")
    retake_deadline: Optional[UtcDatetime] = Field(default=None, description="재촬영 필요일 때 마감 시각")
    retakes_left: Optional[int] = Field(default=None, description="쓰지 않음(다시 찍기 횟수는 폰이 셈, ADR-0016). 늘 null")
    rewards: Optional[Rewards] = Field(default=None, description="정해졌을 때(인증 완료·미인증) 성장 반영 결과(계획 0048, GET /runs/{runId}/rewards와 같음). 다시 찍기는 null")


class SkipReason(str, Enum):
    SKIPPED = "SKIPPED"
    TIMEOUT = "TIMEOUT"
    RETAKE_GIVEN_UP = "RETAKE_GIVEN_UP"


class AttemptAnswer(str, Enum):
    """맞아요 전 폰 시도 한 번의 끝(ADR-0016): 폰이 읽었으면 사용자 답(틀렸어요), 못 읽었으면 폰 읽기 결과.
    맞아요는 시도 내역이 아니라 그 요청 자체(device의 distanceM·durationS)."""
    WRONG = "WRONG"              # 틀렸어요 → 다시 찍기
    UNREADABLE = "UNREADABLE"    # 폰이 못 읽음 → 다시 찍기
    UNSUPPORTED = "UNSUPPORTED"  # 폰이 읽을 수 없는 계기판으로 판단


MAX_ATTEMPTS = 20   # 남기는 시도 내역 상한. 틀렸어요는 횟수를 안 세 마감까지 늘 수 있음 → 넘으면 거절하지 않고 최근 것만(리뷰 11/30)


def _recent(v):
    return v[-MAX_ATTEMPTS:] if isinstance(v, list) else v
MAX_DEVICE_DISTANCE_M = 200_000
MAX_DEVICE_DURATION_S = 24 * 3600


class DeviceAttempt(CamelModel):
    distance_m: Optional[int] = Field(default=None, ge=0, le=MAX_DEVICE_DISTANCE_M, description="폰이 읽은 거리(못 읽었으면 null)")
    duration_s: Optional[int] = Field(default=None, ge=0, le=MAX_DEVICE_DURATION_S, description="폰이 읽은 시간(못 읽었으면 null)")
    answer: AttemptAnswer


class DeviceRead(CamelModel):
    """`POST …/verification/device`의 `read` 칸(JSON 글자). 폰이 읽고 사용자가 "맞아요"를 누른 값."""
    distance_m: int = Field(ge=1, le=MAX_DEVICE_DISTANCE_M, description="폰이 읽은 계기판 거리(m)")
    duration_s: int = Field(ge=1, le=MAX_DEVICE_DURATION_S, description="폰이 읽은 계기판 시간(초)")
    attempts: list[DeviceAttempt] = Field(default_factory=list,
                                          description=f"이번 기록에서 이 요청 전 시도들(못 읽음·틀렸어요), 오래된 것부터. {MAX_ATTEMPTS}개가 넘으면 최근 것만 남김")
    app_version: Optional[str] = Field(default=None, max_length=32)
    model_version: Optional[str] = Field(default=None, max_length=128, description="폰 읽기 엔진·모델 버전(앱: 패키지 버전 + 세 모델 파일 이름)")

    _attempts = field_validator("attempts", mode="before")(lambda v: _recent(v))


class SkipRequest(CamelModel):
    reason: SkipReason
    attempts: list[DeviceAttempt] = Field(default_factory=list,
                                          description="폰이 읽는 앱(ADR-0016): 이번 기록의 시도들. 포기(RETAKE_GIVEN_UP)에서 "
                                                      f"마지막 시도가 UNSUPPORTED면 미인증 이유가 UNSUPPORTED_CONSOLE. {MAX_ATTEMPTS}개가 넘으면 최근 것만")

    _attempts = field_validator("attempts", mode="before")(lambda v: _recent(v))

