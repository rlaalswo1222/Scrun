"""거리 배율(계획 0116): 계기판 인증 결과로 센서 거리를 조금씩 맞춘다.

- 보정 계수(calibrations.model, 처음 보정이 만든 변환표)에는 계기판 값을 넣지 않는다(독립성 원칙). 그 뒤에 곱하는 배율 하나만
  인증 결과로 배운다. 한도 ±10%라 인증 허용(40%)을 속이는 데 거의 못 씀(12/09 민재, ADR-0005 추가 결정)
- 배율은 보정 한 건마다 하나(distance_trims.calibration_id). 다시 보정하면 새 보정이라 배율이 1에서 다시 시작
- 배우는 때: 서버 검증이 폰이 읽은 계기판 값과 같다고 본 인증 완료 기록(device_check MATCH, 두 엔진 일치)만
- 앱은 맵 입장 때 받은 배율을 그 맵에서 고정해 속도에 곱함. 기록에는 입장 때 서버가 준 배율이 붙음(앱이 보낸 값은 안 믿음).
  배율을 곱하는 앱만 입장 때 trimMode를 보냄 → 안 보낸 옛 앱 기록은 보정·배율이 null이라 안 배움(원본 거리를 거꾸로 못 구함)
- 숫자는 모두 가설(계획 0116 "남은 것"): 10분 넘는 인증 기록이 쌓이면 다시 정한다
"""
import math
from dataclasses import dataclass, field, replace
from statistics import median
from typing import Optional

from sqlalchemy import select
from sqlalchemy.dialects.postgresql import insert
from sqlalchemy.orm import Session

from ..db.models import Calibration, DistanceTrim, Run
from . import calibrations

MAX_STEP = math.log(1.01)       # 한 번에 최대 1%
MIN_GAIN = 0.05                 # 아무리 확신해도 차이의 5%는 따라감(굳지 않게). 쉰 기간은 안 봄(알 수 없음, 12/09 민재)
LIMIT = math.log(1.10)          # 다 합쳐 ±10%
PRIOR_VAR = 0.05 ** 2           # 처음 확신 정도: 표준편차 5%(10/28 다른 날 +0.51 km/h ≈ 5–6%)
NOISE_FLOOR_VAR = 0.02 ** 2     # 기록이 아무리 길어도 남는 흔들림(계기판·센서 각자의 오차)
NOISE_PER_KM_VAR = 0.05 ** 2    # 1 km 기록의 흔들림. 짧을수록 커짐(거리에 반비례)

MIN_DISTANCE_M = 1000           # 이보다 짧으면 안 배움(계기판 10 m 반올림이 1% 넘음)
MAX_DURATION_GAP_S = 30         # 계기판 시간과 센서 시간 차이. 넘으면 잰 구간이 다름(앱 켜기 전 워밍업·끈 뒤 쿨다운) → 안 배움
SANITY_BAND = math.log(1.5)     # 50% 넘게 어긋나면 오독(자릿수·단위)으로 보고 아예 버림(최근 목록에도 안 넣음)
RAW_BAND = math.log(1.25)       # 최근 기록이 모자랄 때(MEDIAN_MIN 미만): 25% 넘게 어긋나면 배율은 안 고침(최근 목록에는 넣음)
RECENT = 7                      # 중앙값을 볼 최근 기록 수
MEDIAN_MIN = 3                  # 이만큼 모이면 RAW_BAND 대신 중앙값으로 거름
MEDIAN_BAND = math.log(1.10)    # 최근 중앙값에서 10% 넘게 벗어나면 배율은 안 고침(최근 목록에는 넣음)
JUMP = math.log(1.08)           # 지금 배율에서 8% 넘게,
JUMP_RUNS = 3                   # 같은 방향으로 3번 연속 어긋나면 다시 보정 권함(오독 한 번으로는 안 물음)

TRIM_ASK = "ask"                # 입장 trimMode: 배율을 곱하는 앱. 다시 보정 권함이면 자리를 잡지 않고 알려 줌
TRIM_KEEP = "keep"              # 시트에서 [이대로 달리기]: 권함 표시를 지우고 최근 목록을 비움(새로 3번 쌓일 때까지 안 물음)


@dataclass(frozen=True)
class TrimState:
    log_trim: float = 0.0
    var: float = PRIOR_VAR
    n: int = 0                      # 배율을 고친 횟수
    recent: tuple[float, ...] = field(default_factory=tuple)  # 배울 만한 기록(usable)의 최근 r(옛 것부터)
    recalibrate: bool = False

    @property
    def factor(self) -> float:
        return math.exp(self.log_trim)


def mismatch(console_m: int, raw_sensor_m: float) -> float:
    """한 기록의 어긋남 r = ln(계기판 ÷ 원본 센서). 양수면 센서가 적게 나옴(배율을 올려야 함)."""
    return math.log(console_m / raw_sensor_m)


def usable(console_m: Optional[int], console_s: Optional[int], raw_sensor_m: float, sensor_s: Optional[int]) -> Optional[float]:
    """배울 만한 기록이면 r, 아니면 None. 원본 센서 거리(배율 곱하기 전)로 본다."""
    if not console_m or console_s is None or sensor_s is None or raw_sensor_m <= 0:
        return None
    if raw_sensor_m < MIN_DISTANCE_M or abs(console_s - sensor_s) > MAX_DURATION_GAP_S:
        return None
    r = mismatch(console_m, raw_sensor_m)
    return r if abs(r) <= SANITY_BAND else None


def update(state: TrimState, r: float, raw_sensor_m: float) -> TrimState:
    """거르기를 통과한 기록 하나로 배율을 한 번 고친다(1차원 칼만, 한 번 1%·전체 10%로 자름).
    갑자기 크게 어긋남(새 러닝머신·폰 위치)은 고치지 않고 다시 보정 권함으로."""
    recent = (state.recent + (r,))[-RECENT:]
    e = r - state.log_trim
    last = recent[-JUMP_RUNS:]
    jumped = len(last) == JUMP_RUNS and (all(x - state.log_trim > JUMP for x in last)
                                         or all(state.log_trim - x > JUMP for x in last))
    nxt = replace(state, recent=recent, recalibrate=state.recalibrate or jumped)
    # 동떨어진 한 번(오독 등)은 배율을 안 고침: 최근 기록이 모이면 그 중앙값에서 10%, 모자라면 0에서 25%.
    # 새 러닝머신처럼 크게 어긋나도 최근 목록에는 넣으므로 3번 이어지면 위에서 다시 보정 권함
    before = state.recent
    far = abs(r - median(before)) > MEDIAN_BAND if len(before) >= MEDIAN_MIN else abs(r) > RAW_BAND
    if far:
        return nxt
    noise = NOISE_FLOOR_VAR + NOISE_PER_KM_VAR * (1000.0 / raw_sensor_m)
    gain = max(state.var / (state.var + noise), MIN_GAIN)
    step = max(-MAX_STEP, min(MAX_STEP, gain * e))
    log_trim = state.log_trim + step
    hit = abs(log_trim) >= LIMIT > abs(state.log_trim)   # 한도에 처음 닿을 때만 권함(붙어 있는 동안 매번 묻지 않게)
    log_trim = max(-LIMIT, min(LIMIT, log_trim))
    return replace(nxt, log_trim=log_trim, var=(1 - gain) * state.var, n=state.n + 1,
                   recalibrate=nxt.recalibrate or hit)


# ---------- DB ----------

def _state(row: DistanceTrim) -> TrimState:
    return TrimState(log_trim=row.log_trim, var=row.var, n=row.n, recent=tuple(row.recent or ()),
                     recalibrate=row.recalibrate)


@dataclass(frozen=True)
class EntryTrim:
    """맵 입장 한 번의 배율. calibration_id가 None이면 배울 보정이 없음(옛 앱·보정 없음)."""
    calibration_id: Optional[str] = None
    factor: float = 1.0
    ask_recalibrate: bool = False   # True면 자리를 잡지 않고 "다시 보정할까요?"(앱이 답한 뒤 다시 입장)


def take_for_entry(db: Session, user_id: str, place_id: Optional[str], mode: Optional[str]) -> EntryTrim:
    """맵 입장 때: 앱이 이번에 쓸 보정(calibrations.latest = 앱 MapScreen과 같은 고르기)의 배율.
    mode None(옛 앱, 배율을 안 곱함) → 아무것도 안 붙임. TRIM_KEEP이면 권함 표시를 지움(쓰기, 커밋은 부른 쪽)."""
    if mode is None:
        return EntryTrim()
    cal = calibrations.latest(db, user_id, place_id)
    if cal is None:
        return EntryTrim()
    row = _locked(db, cal.id)
    if row is None:
        return EntryTrim(cal.id)
    if row.recalibrate and mode == TRIM_KEEP:
        row.recalibrate, row.recent = False, []
    return EntryTrim(cal.id, math.exp(row.log_trim), row.recalibrate)


def carry_over(db: Session, cal: Calibration) -> None:
    """방금 올린 보정이 이 사람의 다른 보정과 변환표(model)가 같으면 그 배율을 이어받음(계획 0115 "전에 보정한 곳이에요"가
    장소 없는 보정을 새 헬스장 ID로 다시 올릴 때). 새로 보정한 것(변환표가 다름)은 1에서 시작. 커밋은 부른 쪽."""
    src = db.scalar(select(DistanceTrim).join(Calibration, Calibration.id == DistanceTrim.calibration_id)
                    .where(Calibration.user_id == cal.user_id, Calibration.id != cal.id, Calibration.model == cal.model)
                    .order_by(Calibration.created_at.desc(), Calibration.id.desc()).limit(1))
    if src is not None:
        db.add(DistanceTrim(calibration_id=cal.id, user_id=cal.user_id, log_trim=src.log_trim, var=src.var, n=src.n,
                            recent=list(src.recent or ()), recalibrate=src.recalibrate))


def _locked(db: Session, calibration_id: str) -> Optional[DistanceTrim]:
    return db.scalar(select(DistanceTrim).where(DistanceTrim.calibration_id == calibration_id).with_for_update())


def learn(db: Session, run: Run) -> bool:
    """서버 검증이 계기판 값을 확인한 인증 완료 기록 하나로 그 보정의 배율을 고친다. 배운 게 있으면 True. 커밋은 부른 쪽.
    입장 때 배율을 받지 않은 기록(옛 앱·보정 없음, calibration_id null)은 안 배움. 한 기록으로는 한 번만(trim_learned)."""
    if run.trim_learned or run.calibration_id is None or not run.sensor_distance_m:
        return False
    run.trim_learned = True   # 걸러져도 다시 보지 않음(같은 결과)
    applied = run.distance_trim or 1.0
    raw = run.sensor_distance_m / applied
    r = usable(run.console_distance_m, run.console_duration_s, raw, run.sensor_duration_s)
    if r is None:
        return False
    db.execute(insert(DistanceTrim).values(calibration_id=run.calibration_id, user_id=run.user_id,
                                           log_trim=0.0, var=PRIOR_VAR, n=0, recent=[], recalibrate=False)
               .on_conflict_do_nothing(index_elements=[DistanceTrim.calibration_id]))
    row = _locked(db, run.calibration_id)
    if row is None:
        return False   # 그 사이 보정이 지워짐(계정 삭제)
    s = update(_state(row), r, raw)
    row.log_trim, row.var, row.n = s.log_trim, s.var, s.n
    row.recent, row.recalibrate = list(s.recent), s.recalibrate
    return True
