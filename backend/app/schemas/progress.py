from typing import Optional

from pydantic import Field

from ..core.model import CamelModel, UtcDatetime


class Impact(CamelModel):
    impact_id: str
    name: str
    unlock_at_count: int = Field(description="이 인증 횟수에 자동 해금")
    unlocked: bool


class RunTotals(CamelModel):
    """끝난 기록 전체 누적(기록 탭 F-01). 기록 목록(GET /runs)과 같은 기록·같은 값이라 미인증·인증 대기도 포함.
    레벨·인증 마크는 인증 완료만 쓰니 xpM·verifiedCount와 다를 수 있음."""

    runs: int = Field(description="끝난 기록 수(인증 대기·완료·미인증)")
    distance_m: int = Field(description="공식 거리 합(m)")
    duration_s: int = Field(description="공식 시간 합(초)")
    first_started_at: Optional[UtcDatetime] = Field(default=None, description="가장 처음 시작한 기록의 시작 시각. 기록이 없으면 null")
    last_started_at: Optional[UtcDatetime] = Field(default=None, description="가장 최근 시작한 기록의 시작 시각. 기록이 없으면 null")


class Progress(CamelModel):
    level: int
    xp_m: int = Field(description="경험치 = 인증 완료 기록의 누적 거리(m). 줄지 않음")
    next_level_at_m: Optional[int] = Field(default=None, description="다음 레벨 경험치. 임계값은 서버 설정")
    next_level_remaining_m: Optional[int] = None
    outfit_stage: int = Field(ge=1, le=6, description="러닝복 세트 단계(Lv.6에서 완성, 이후는 배지 프레임)")
    verified_count: int = Field(description="인증 완료 횟수(인증 마크)")
    impacts: list[Impact]
    selected_impact_id: Optional[str] = None
    level_starts_m: list[int] = Field(default_factory=list,
                                      description="레벨별 시작 경험치(m, Lv.1 = 0부터). 결과 화면 경험치 바·레벨 표가 서버 임계값을 그대로 쓰게")
    totals: RunTotals = Field(description="끝난 기록 전체 누적(미인증 포함, 기록 탭 F-01)")


class ImpactSelect(CamelModel):
    impact_id: Optional[str] = Field(description="해금한 임팩트만. null이면 끄기")


class WeeklyGoalReflect(CamelModel):
    counted: bool = Field(description="이번 운동이 주간 목표 1회로 인정됐는지(인증 완료 + 5분 이상)")
    done_count: int
    target_count: Optional[int] = None


class Rewards(CamelModel):
    """결과 화면(E-11) 연출용. 미인증이면 경험치·횟수 변화 없음."""

    xp_before_m: int
    xp_after_m: int
    level_before: int
    level_after: int
    leveled_up: bool
    outfit_stage_after: int
    next_level_remaining_m: Optional[int] = None
    impacts_unlocked: list[Impact]
    weekly_goal: WeeklyGoalReflect
