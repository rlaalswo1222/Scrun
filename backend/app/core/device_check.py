"""서버 검증(ADR-0016, 계획 0089): 폰이 읽어 이미 정한 기록의 사진을 서버가 뒤에서 다시 읽어 폰 값과 맞춰 본다.

- 사용자는 이 줄을 기다리지 않는다(기록은 폰 값으로 이미 정해짐). 그래서 줄이 꽉 차도 503이 아니라 검증만 건너뜀(UNCHECKED)
- 줄은 메모리: 사진을 디스크에 쓰지 않음(BL-17 ③). 읽고 나면 버림. 서버가 다시 뜨면 줄이 사라짐 → 뜰 때 PENDING을 UNCHECKED로
- 일꾼 스레드가 줄 앞에서부터 엔진으로 읽음(진짜 엔진은 자식 프로세스에서, 시간을 넘기면 스스로 끊음, 계획 0046)
- 결과: 서버가 거리·시간을 둘 다 읽었고 폰 값과 같음 → MATCH / 다름 → DIFF, 인증 완료였으면 미인증(SERVER_MISMATCH)으로
  바꾸고 성장을 되돌림 / 서버가 못 읽음·말이 안 되는 값 → UNREADABLE(서버도 실사진 일부를 못 읽으니 조작의 증거가 아님, 그대로 둠) /
  엔진 없음·고장·밀림·시간 초과 → UNCHECKED. 사용자에게 따로 알리지 않음(기록이 미인증으로 보일 뿐)
- 서버가 읽은 값은 판정과 상관없이 남김(말이 안 되는 값도: 폰·서버 비교에 그 경우가 필요, 멘토링 11/26 세 값 기록)
- 센서 값은 안 씀(독립성, 계획 0038): 서버 값은 폰 값과만 비교. MATCH인 인증 완료 기록만 거리 배율을 배움(계획 0116, 판정엔 안 씀)
- 지표 scrun_device_check_*(옛 사진 API OCR 지표 scrun_ocr_*는 그 API와 함께 지움, 계획 0089 3단계)
"""
import logging
import queue
import threading
import time
from dataclasses import dataclass, field
from enum import Enum
from typing import Optional

from sqlalchemy import select, update
from sqlalchemy.orm import Session, sessionmaker

from ..db.models import Run, Verification
from ..schemas.verification import UnverifiedReason
from . import distance_trim, metrics
from .growth import revoke
from .ocr import BadPhoto, ConsoleRead, OcrEngine, Photo, ReadStatus
from .run_access import VERIFIED, unverify
from .verification import plausible

log = logging.getLogger("scrun.device_check")


class ServerCheck(str, Enum):
    """verifications.server_check"""
    PENDING = "PENDING"          # 검증 줄에 있음
    MATCH = "MATCH"              # 서버도 같은 값
    DIFF = "DIFF"                # 서버가 다른 값 → 인증 완료였으면 미인증
    UNREADABLE = "UNREADABLE"    # 서버가 못 읽음(그대로 둠)
    UNCHECKED = "UNCHECKED"      # 검증 못 함(엔진 없음·고장·밀림·줄 꽉 참·서버가 다시 뜸)


@dataclass(frozen=True)
class Job:
    attempt_id: str
    photos: list[Photo]
    engine: OcrEngine
    make_session: sessionmaker
    queued_at: float = field(default_factory=time.perf_counter)


def apply(db: Session, attempt_id: str, read: Optional[ConsoleRead]) -> Optional[ServerCheck]:
    """서버가 읽은 결과(None = 읽지 못함: 엔진 고장·밀림) → 시도 줄에 남기고, 다르면 기록을 미인증으로. 커밋함."""
    attempt = db.get(Verification, attempt_id)
    if attempt is None:
        return None   # 그 사이 기록·계정이 지워짐
    # 잠금 순서는 다른 판정 경로와 같게 기록 줄 먼저(그 뒤 시도 줄을 다시 읽음)
    run = db.scalar(select(Run).where(Run.id == attempt.run_id).with_for_update().execution_options(populate_existing=True))
    db.refresh(attempt)
    if run is None or attempt.server_check != ServerCheck.PENDING:
        db.rollback()
        return None
    if read is not None and read.status == ReadStatus.READ:
        attempt.server_distance_m, attempt.server_duration_s = read.distance_m, read.duration_s
    if read is None:
        result = ServerCheck.UNCHECKED
    elif read.status != ReadStatus.READ or not plausible(read.distance_m, read.duration_s):
        result = ServerCheck.UNREADABLE   # 소수점·자리를 잘못 읽은 값으로 취소하지 않게
    elif (read.distance_m, read.duration_s) == (attempt.read_distance_m, attempt.read_duration_s):
        result = ServerCheck.MATCH
    else:
        result = ServerCheck.DIFF
    attempt.server_check = result.value
    if result == ServerCheck.MATCH and run.status == VERIFIED and attempt.status == VERIFIED:
        distance_trim.learn(db, run)   # 두 엔진이 같은 계기판 값 → 거리 배율을 조금 고침(계획 0116)
    if result == ServerCheck.DIFF and run.status == VERIFIED and attempt.status == VERIFIED:
        unverify(run, UnverifiedReason.SERVER_MISMATCH.value)
        # 기록의 계기판 값도 서버가 읽은 값으로(폰이 보낸 값은 조작됐을 수 있음, 시도 줄 read_*엔 남음)
        run.console_distance_m, run.console_duration_s = read.distance_m, read.duration_s
        revoke(db, run)
        log.info("서버 검증으로 미인증: run=%s", run.id)   # 값은 로그에 안 씀(DB에만)
    db.commit()
    return result


def close_lost(make_session: sessionmaker) -> int:
    """서버가 뜰 때: 지난 프로세스의 줄에 있던(사라진) 검증을 UNCHECKED로. 줄을 가진 서비스(OCR)가 하나일 때만 부른다."""
    with make_session() as db:
        n = db.execute(update(Verification).where(Verification.server_check == ServerCheck.PENDING.value)
                       .values(server_check=ServerCheck.UNCHECKED.value)).rowcount
        db.commit()
    if n:
        log.warning("서버가 다시 떠서 검증 못 한 인증 %d개", n)
        metrics.observe_device_check("lost", n=n)
    return n


class DeviceChecker:
    # 일꾼 = 읽기 프로세스 수(core/ocr get_ocr, 2). 옛 사진 API(사용자가 기다림)가 있는 동안은 1이었음(계획 0089 3단계에서 지움)
    WORKERS = 2
    MAX_QUEUED = 20    # 사진 최대 4 MB × 3장 × 20 = 240 MB 이하(계획 0072)

    def __init__(self, workers: int = WORKERS, max_queued: int = MAX_QUEUED):
        self.q: queue.Queue = queue.Queue(maxsize=max_queued)
        self.workers = workers
        self._threads: list[threading.Thread] = []
        self._lock = threading.Lock()

    def submit(self, job: Job) -> bool:
        """줄에 넣음. 꽉 찼으면 False(부른 쪽이 UNCHECKED로)."""
        self._start()
        try:
            self.q.put_nowait(job)
            return True
        except queue.Full:
            metrics.observe_device_check("skipped")
            return False

    def join(self) -> None:
        """줄이 빌 때까지(테스트용)."""
        self.q.join()

    def _start(self) -> None:
        with self._lock:
            if self._threads:
                return
            for i in range(self.workers):
                t = threading.Thread(target=self._loop, name=f"device-check-{i}", daemon=True)
                t.start()
                self._threads.append(t)

    def _loop(self) -> None:
        while True:
            job = self.q.get()
            try:
                self._run(job)
            except Exception:
                log.exception("서버 검증 오류")
            finally:
                self.q.task_done()

    def _run(self, job: Job) -> None:
        started = time.perf_counter()
        read: Optional[ConsoleRead]
        try:
            read = job.engine.read(job.photos)
        except BadPhoto:
            read = ConsoleRead(ReadStatus.UNREADABLE)
        except Exception as e:   # EngineUnavailable(밀림·시간 초과)·엔진 고장 → 검증 못 함
            log.warning("서버 검증 읽기 못 함: %s", e)
            read = None
        read_s = time.perf_counter() - started
        with job.make_session() as db:
            result = apply(db, job.attempt_id, read)
        if result is not None:
            metrics.observe_device_check(result.value.lower(), wait_s=started - job.queued_at, read_s=read_s)


checker = DeviceChecker()
