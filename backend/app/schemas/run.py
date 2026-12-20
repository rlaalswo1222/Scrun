from enum import Enum
from typing import Annotated, Optional

from pydantic import Field, model_validator

from ..core.model import CamelModel, UtcDatetime
from ..realtime.hub import MAX_KMH as MAX_SPEED_KMH  # 실시간 방과 같은 속도 상한
from .common import RunStats, Verification


class GoalType(str, Enum):
    DISTANCE = "DISTANCE"
    TIME = "TIME"
    NONE = "NONE"


class Goal(CamelModel):
    type: GoalType
    value: Optional[int] = Field(default=None, gt=0, description="DISTANCE면 m, TIME이면 초. NONE이면 비움")

    @model_validator(mode="after")
    def _value_matches_type(self):
        if (self.type == GoalType.NONE) != (self.value is None):
            raise ValueError("DISTANCE·TIME이면 value가 있어야 하고, NONE이면 비워야 합니다")
        return self


class RunStartRequest(CamelModel):
    client_run_id: str = Field(min_length=1, description="앱이 만든 ID. 같은 값이 다시 오면 처음 결과를 돌려줌")
    map_instance_id: str
    goal: Goal
    ghost_run_id: Optional[str] = Field(default=None, description="고스트로 쓸 내 기록")
    started_at: UtcDatetime


class RunStarted(CamelModel):
    run_id: str
    client_run_id: str
    started_at: UtcDatetime


MAX_SAMPLES_PER_UPLOAD = 7200  # 한 묶음 최대 2시간(1초 간격). 앱은 60초마다 올림(계획 0037)
Speed = Annotated[float, Field(ge=0, le=MAX_SPEED_KMH)]


class SpeedSeries(CamelModel):
    interval_s: float = Field(gt=0, description="칸 간격(초)")
    speeds_kmh: list[float]


class SamplesUpload(SpeedSeries):  # 받을 때만 칸 수·속도 범위를 좁힘(응답의 그래프용 시계열은 30초 간격도 씀)
    interval_s: float = Field(gt=0, le=10, description="칸 간격(초). 앱은 1초")
    speeds_kmh: list[Speed] = Field(min_length=1, max_length=MAX_SAMPLES_PER_UPLOAD)
    offset_s: float = Field(default=0, ge=0, le=86400,
                            description="이 묶음의 시작 시각(달린 시간 기준 초, 일시정지 구간은 빠짐). 나눠 올릴 때")


class RunFinishRequest(CamelModel):
    ended_at: UtcDatetime
    sensor: RunStats = Field(description="센서로 잰 거리·시간")
    sent_at: Optional[UtcDatetime] = Field(
        default=None, description="앱이 이 요청을 보낸 시각(앱 시계). sentAt − endedAt이 멈춘 뒤 지난 시간: 10분을 넘으면 인증 없이 바로 "
        "미인증(앱이 꺼졌다 늦게 복구, 계획 0052). 둘 다 앱 시계라 폰 시계가 틀려도 차이는 맞음. 없으면 방금 끝난 것으로 봄")


class RunSummary(CamelModel):
    run_id: str
    started_at: UtcDatetime
    course_id: str
    course_name: str
    distance_m: int = Field(description="공식 값: 인증 완료면 계기판, 미인증이면 센서")
    duration_s: int
    avg_pace_s_per_km: Optional[int] = None
    verification: Verification
    shared: bool = Field(description="친구 피드 공유 여부")
    verification_deadline: Optional[UtcDatetime] = Field(
        default=None, description="인증 대기(PENDING)일 때 계기판 인증 마감(서버가 종료를 받은 뒤 10분). 폰이 읽는 동안(ADR-0016) "
        "서버에 묻지 않고도 남은 시간을 보이려고. 그 밖에는 null")


class CompanionKind(str, Enum):
    RUNNER = "RUNNER"
    FRIEND = "FRIEND"
    BOT = "BOT"


class Companion(CamelModel):
    nickname: str
    kind: CompanionKind


class OfficialSource(str, Enum):
    CONSOLE = "CONSOLE"
    SENSOR = "SENSOR"


class RunDetail(RunSummary):
    goal: Goal = Field(description="시작할 때 고른 목표(결과·기록 상세의 \"목표\" 칸)")
    official_source: OfficialSource
    sensor: RunStats
    console: Optional[RunStats] = Field(default=None, description="계기판에서 읽은 값(사진을 읽었을 때. 값이 어긋난 미인증이어도 있음)")
    speed_series: SpeedSeries = Field(description="그래프용으로 줄인 시계열")
    companions: list[Companion]
    ghost_run_id: Optional[str] = None


class RunUpdate(CamelModel):
    shared: bool = Field(description="공유만 바꿀 수 있음. 기록 값 수정은 없음(PRD)")


class ActiveRun(CamelModel):
    run: Optional[RunSummary] = Field(default=None, description="끝나지 않은 러닝. 없으면 null")
    recoverable_until: Optional[UtcDatetime] = Field(default=None, description="앱 종료 후 24시간")
    last_active_at: Optional[UtcDatetime] = Field(
        default=None, description="마지막 갱신(시작·시계열 올리기) 시각. 폰에 진행 기록이 없을 때 앱이 종료 시각으로 씀(계획 0052)")


class GhostTrack(CamelModel):
    run_id: str
    distance_m: int
    duration_s: int
    speed_series: SpeedSeries
