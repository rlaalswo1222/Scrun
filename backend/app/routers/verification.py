"""계기판 인증(BL-16 ⑤⑥, BL-17, BL-18, 계획 0038). 끝난 러닝(PENDING)을 VERIFIED·UNVERIFIED로 정한다.

- **폰이 읽고 바로 인증, 서버는 뒤에서 검증만**(ADR-0016, 계획 0089): 읽기·다시 찍기·값 확인(맞아요·틀렸어요)은 모두 폰.
  앱은 맞아요를 누르면 사진(브래킷 여러 장) + 폰이 읽은 값 + 시도 내역을 device로 한 번에 보낸다. 서버는 OCR을 기다리지 않고
  그 값으로 센서와 대조(core/verification.compare)해 정하고, 사진은 메모리 줄(core/device_check)에서 다시 읽어 다르면 미인증으로 바꾼다.
  서버가 대신 읽는 길은 없다(옛 사진 API `photo`·`confirm`은 앱이 바뀐 뒤 지움, 계획 0089 3단계)
- 사진은 메모리에서만(디스크에 안 씀) 읽고 버려짐, 해시만 남김
- 건너뛰기: 촬영 없이 마무리·촬영 시간 초과·다시 찍기 포기(폰이 다 쓴 것 포함) → UNVERIFIED. 포기는 폰 시도 내역의 마지막 이유로
- 마감(서버가 종료를 받은 뒤 설정 시간, core/run_access)은 요청이 도착한 때로 판단. 지났으면 기록은 UNVERIFIED(TIMEOUT)로 닫히고
  사진은 계속 VERIFICATION_CLOSED(앱이 skip TIMEOUT으로 닫은 기록은 처음 결과)
- 한 번 정해지면 바뀌지 않는다(서버 검증으로 미인증이 되는 것만 예외). 응답을 못 받은 앱이 다시 보내면 처음 결과를 돌려준다
- 사진 본문은 내 기록·끝난 러닝을 확인한 뒤에 읽는다(그동안 DB 연결을 잡지 않음)
- DB의 옛 사진 API 줄(method PHOTO, status CONFIRM_REQUIRED, confirmed)은 과거 기록이라 그대로 둠
"""
import hashlib
import logging
from datetime import datetime
from typing import NamedTuple, Optional

from fastapi import APIRouter, Depends, Request
from pydantic import ValidationError
from sqlalchemy import func, select
from sqlalchemy.orm import Session
from starlette.formparsers import MultiPartException, MultiPartParser

from ..core import device_check, metrics
from ..core.config import settings
from ..core.envelope import Envelope, error_responses, ok
from ..core.errors import ApiError, ErrorCode, invalid
from ..core.growth import rewards_for, settle
from ..core.ocr import ConsoleRead, OcrEngine, Photo, get_ocr
from ..core.run_access import (ACTIVE, DISCARDED, PENDING, TIMEOUT, UNVERIFIED, close_expired, is_expired, my_run, now_utc,
                               verification_deadline)
from ..core.security import current_user
from ..core.verification import Outcome, compare, plausible
from ..db.ids import new_id
from ..db.models import Run, User, Verification
from ..db.session import get_db, get_sessionmaker
from ..schemas.verification import (AttemptAnswer, DeviceAttempt, DeviceRead, SkipRequest, UnverifiedReason,
                                    VerificationResult, VerificationStatus)

router = APIRouter(prefix="/v1", tags=["Verification"])
log = logging.getLogger("scrun.verification")
E = ErrorCode
POLICY = settings.verification
S, R = VerificationStatus, UnverifiedReason
# 문서는 error_responses 한 번에(dict를 합치면 같은 상태 코드 409가 덮어써짐)
ERR_CODES = (E.UNAUTHORIZED, E.TOKEN_EXPIRED, E.SIGNUP_REQUIRED, E.RUN_NOT_FOUND, E.FORBIDDEN,
             E.VALIDATION_ERROR, E.RUN_NOT_FINISHED, E.VERIFICATION_CLOSED, E.SERVICE_UNAVAILABLE)
ERRS = error_responses(*ERR_CODES)
OUTCOME = ("\n\n다시 찍기(RETAKE_REQUIRED)·미인증(UNVERIFIED)은 오류가 아니라 200 + status. "
           "이미 정해진 기록에 다시 보내면 처음 결과를 그대로 돌려준다(응답을 못 받은 앱의 재시도).")
# verifications.method(마감으로 닫힌 것은 시도가 아니라 줄 없음). PHOTO는 옛 사진 API 줄(과거 기록에만)
DEVICE, SKIP = "DEVICE", "SKIP"
JPEG_MAGIC = b"\xff\xd8\xff"
MB = 1024 * 1024


# ---------- 사진 받기 ----------
READ_FIELD_MAX = 16 * 1024   # 폰이 읽은 값 JSON(시도 내역 포함) 상한
BODY_LIMIT = POLICY.max_photos * POLICY.max_photo_bytes + 64 * 1024 + READ_FIELD_MAX  # 사진 + multipart 머리 + read 칸


class _InMemoryParser(MultiPartParser):
    """요청 크기 상한까지는 임시 파일(디스크)로 넘기지 않는다(Starlette 기본은 1 MB부터 디스크). 이 API에서만 씀."""

    spool_max_size = BODY_LIMIT


async def _parse_photos(request: Request) -> tuple[list[Photo], Optional[str]]:
    """multipart `photos`(JPEG 1–3장) + 글자 칸 `read` 하나 → (사진 바이트, read 글자). 크기는 본문을 읽기 전에 Content-Length로 거른다."""
    length = request.headers.get("content-length", "")
    if not length.isascii() or not length.isdigit():
        raise invalid("photos", "Content-Length가 있어야 합니다")
    if int(length) > BODY_LIMIT:
        raise invalid("photos", f"사진이 너무 큽니다(한 장 {POLICY.max_photo_bytes // MB} MB, {POLICY.max_photos}장까지)")
    if not request.headers.get("content-type", "").startswith("multipart/form-data"):
        raise invalid("photos", "multipart/form-data로 보내야 합니다")
    allowed = {"photos", "read"}
    parser = _InMemoryParser(request.headers, request.stream(), max_files=POLICY.max_photos, max_fields=1,
                             max_part_size=READ_FIELD_MAX)
    try:
        form = await parser.parse()
    except MultiPartException as e:
        raise invalid("photos", f"사진과 read 칸 하나만 보냅니다(사진 {POLICY.max_photos}장까지, {e.message})") from None
    try:
        if set(form.keys()) - allowed:
            raise invalid("photos", f"{'·'.join(sorted(allowed))} 말고 다른 칸이 있습니다")
        read = form.get("read")
        if read is not None and not isinstance(read, str):
            raise invalid("read", "read는 글자(JSON) 칸입니다")
        files = form.getlist("photos")
        if not files:
            raise invalid("photos", "사진이 없습니다")
        photos = []
        for f in files:
            if isinstance(f, str):
                raise invalid("photos", "photos는 파일 칸입니다")
            data = await f.read()
            if len(data) > POLICY.max_photo_bytes:
                raise invalid("photos", f"한 장이 {POLICY.max_photo_bytes // MB} MB를 넘습니다(가이드 영역만 잘라 줄여 보내기)")
            if not data.startswith(JPEG_MAGIC):
                raise invalid("photos", "JPEG 사진이 아닙니다")
            photos.append(Photo(data, f.filename or ""))
        return photos, read
    finally:
        await form.close()


def device_target(runId: str, request: Request, user: User = Depends(current_user), db: Session = Depends(get_db)) -> None:
    """폰이 읽은 인증(ADR-0016)의 본문을 읽기 전에: 도착 시각, 내 기록·끝난 러닝. 엔진이 없어도 받음(서버는 검증만)."""
    request.state.arrived = now_utc()
    _finished(my_run(db, runId, user))
    # 사진 본문(최대 수 MB, 느린 LTE)을 읽는 동안 DB 연결·트랜잭션을 잡고 있지 않게(#55 리뷰: 동시 업로드 15개면 연결이 바닥남)
    db.rollback()


class DeviceBody(NamedTuple):
    photos: list[Photo]
    read: DeviceRead


async def read_device(request: Request, _: None = Depends(device_target)) -> DeviceBody:
    photos, text = await _parse_photos(request)
    if not text:
        raise invalid("read", "폰이 읽은 값(read)이 없습니다")
    try:
        return DeviceBody(photos, DeviceRead.model_validate_json(text))
    except ValidationError as e:
        first = e.errors()[0]
        where = ".".join(str(x) for x in first.get("loc", ())) or "read"
        raise invalid("read", f"read 칸이 올바르지 않습니다({where}: {first.get('msg', '')})") from None


def _attempts_json(attempts: list[DeviceAttempt]) -> list[dict]:
    return [a.model_dump(by_alias=True, mode="json") for a in attempts]


# ---------- 결과 ----------
# 시도 줄 중 기록을 정하지 않은 것. CONFIRM_REQUIRED는 옛 사진 API의 값 확인 줄(과거 기록에만, 계획 0045)
OPEN = (S.RETAKE_REQUIRED.value, "CONFIRM_REQUIRED")


def _result(run: Run, status: str, reason: Optional[str] = None, rows: Optional[list] = None,
            rewards: Optional[dict] = None) -> dict:
    console = None
    if status not in OPEN and run.console_distance_m is not None:
        console = {"distanceM": run.console_distance_m, "durationS": run.console_duration_s}
    return {"status": status, "reason": reason, "console": console,
            "sensor": {"distanceM": run.sensor_distance_m, "durationS": run.sensor_duration_s},
            "comparison": rows or [],
            "retakeDeadline": verification_deadline(run) if status in OPEN else None,
            "rewards": rewards}


def _stored(db: Session, run: Run) -> dict:
    """이미 정해진 기록의 결과(정한 시도의 대조 표)."""
    last = db.scalar(select(Verification).where(Verification.run_id == run.id, Verification.status.not_in(OPEN))
                     .order_by(Verification.created_at.desc()).limit(1))
    return _result(run, run.status, run.unverified_reason, last.comparison if last else [], rewards=rewards_for(db, run))


def _decide_run(db: Session, run: Run, outcome: Outcome) -> None:
    """VERIFIED·UNVERIFIED면 기록 상태를 정하고 성장을 반영한다(공식 값: 인증 완료 = 계기판, 미인증 = finish 때의 센서).
    커밋은 부른 쪽(판정·반영이 한 트랜잭션)."""
    read = outcome.read
    run.status, run.unverified_reason = outcome.status.value, outcome.reason.value if outcome.reason else None
    if read is not None:
        run.console_distance_m, run.console_duration_s = read.distance_m, read.duration_s
    if outcome.status == S.VERIFIED:
        run.official_source = "CONSOLE"
        run.official_distance_m, run.official_duration_s = read.distance_m, read.duration_s
    settle(db, run)


def _save(db: Session, run: Run, outcome: Outcome, method: str, hashes: tuple[str, ...] = (), *,
          attempts: Optional[list[DeviceAttempt]] = None, device: Optional[DeviceRead] = None,
          server_check: Optional[str] = None) -> Verification:
    """한 번의 시도를 기록(정하는 시도면 기록도 정함)하고 커밋. 폰 시도 내역·앱·모델 버전은 폰이 읽는 흐름(ADR-0016)만."""
    read, rows = outcome.read, [r.model_dump(by_alias=True) for r in outcome.rows]
    reason = outcome.reason.value if outcome.reason else None
    if outcome.status.value not in OPEN:
        _decide_run(db, run, outcome)
    attempt = Verification(id=new_id(), run_id=run.id, method=method, status=outcome.status.value, reason=reason,
                           read_distance_m=read.distance_m if read else None,
                           read_duration_s=read.duration_s if read else None, comparison=rows, photo_hashes=list(hashes),
                           device_attempts=_attempts_json(device.attempts if device else (attempts or [])),
                           app_version=device.app_version if device else None,
                           model_version=device.model_version if device else None, server_check=server_check)
    db.add(attempt)
    db.commit()
    return attempt


def _saved(db: Session, run: Run, outcome: Outcome, method: str, hashes: tuple[str, ...] = (), **kw) -> dict:
    """_save 뒤 응답."""
    attempt = _save(db, run, outcome, method, hashes, **kw)
    return _result(run, outcome.status.value, attempt.reason, attempt.comparison, rewards=rewards_for(db, run))


def _finished(run: Run) -> Run:
    if run.status == ACTIVE:
        raise ApiError(E.RUN_NOT_FINISHED)
    if run.status == DISCARDED:
        raise ApiError(E.VERIFICATION_CLOSED)
    return run


def _closed_by_deadline(db: Session, run: Run) -> bool:
    """마감으로 닫힌 기록(앱이 skip TIMEOUT으로 닫은 것과 구분: 그건 SKIP 줄이 있음)."""
    if run.status != UNVERIFIED or run.unverified_reason != TIMEOUT:
        return False
    return db.scalar(select(func.count()).select_from(Verification)
                     .where(Verification.run_id == run.id, Verification.method == SKIP)) == 0


def _reopen_if_in_time(db: Session, run: Run, arrived: datetime) -> None:
    """잠근 줄에서: 마감으로 닫혔는데 이 요청은 마감 전에 들어왔으면 다시 열어 이 요청으로 정함(사진을 읽거나 받는 동안
    늦게 온 다른 요청·목록 조회가 닫은 경우, #55 리뷰). 마감 뒤에 들어왔으면 VERIFICATION_CLOSED."""
    if not _closed_by_deadline(db, run):
        return
    if arrived > verification_deadline(run):
        raise ApiError(E.VERIFICATION_CLOSED)
    run.status, run.unverified_reason = PENDING, None


def _close_if_expired(db: Session, run: Run, at: datetime) -> bool:
    """잠근 줄에서: at(요청이 도착한 때)에 마감이 지났으면 UNVERIFIED(TIMEOUT)로 닫음."""
    if not is_expired(run, at):
        return False
    close_expired(db, at, run_id=run.id)
    db.commit()
    db.refresh(run)
    return True


def _reused(db: Session, run: Run, hashes: tuple[str, ...]) -> bool:
    """다른 기록에 쓴 사진이 섞였는지."""
    return db.scalar(select(func.count()).select_from(Verification)
                     .where(Verification.photo_hashes.overlap(list(hashes)), Verification.run_id != run.id)) > 0


def _given_up(attempts: list[DeviceAttempt]) -> Outcome:
    """다시 찍기를 그만두고(또는 폰이 다 쓰고) 미인증으로 저장(E-07·09). 폰 시도 내역의 마지막이 읽을 수 없는 계기판이면 그 이유로."""
    if attempts and attempts[-1].answer == AttemptAnswer.UNSUPPORTED:
        return Outcome(S.UNVERIFIED, R.UNSUPPORTED_CONSOLE)
    return Outcome(S.UNVERIFIED, R.RETAKE_GIVEN_UP)


@router.post(
    "/runs/{runId}/verification/device",
    summary="폰이 읽은 계기판 값으로 인증",
    description=(
        "ADR-0016 · 계획 0089, 화면 E-04에서 E-09. **폰이 계기판을 읽고** 사용자가 맞아요를 누른 뒤, 그 사진(브래킷 1–"
        f"{POLICY.max_photos}장, JPEG, 한 장 {POLICY.max_photo_bytes // MB} MB 이하)을 multipart `photos`로, 폰이 읽은 값을 "
        "글자 칸 `read`(JSON: distanceM·durationS·attempts·appVersion·modelVersion)로 한 요청에 보낸다. "
        "서버는 OCR을 기다리지 않고 그 값으로 바로 센서 대조(VERIFIED 또는 UNVERIFIED·MISMATCH) + 성장 반영을 해 응답한다. "
        "못 읽음·틀렸어요·다시 찍기 횟수는 폰이 다루고(서버가 대신 읽지 않음), 포기는 POST …/verification/skip에 attempts와 같이. "
        "**서버 검증**: 응답 뒤 서버가 같은 사진을 다시 읽어, 거리·시간을 둘 다 읽었고 폰 값과 다르면 기록을 UNVERIFIED("
        "SERVER_MISMATCH)로 바꾸고 그 기록이 더한 경험치·인증 횟수를 뺀다(레벨·러닝복이 내려갈 수 있음). 같거나 서버가 못 읽으면 "
        "그대로. 앱은 기록 목록·상세로만 알게 된다. 검증이 밀려도 이 요청은 503이 아니다. "
        "읽은 값이 말이 안 되면(평균 30 km/h 초과·0) VALIDATION_ERROR. 다른 기록에 쓴 사진이 섞이면 RETAKE_REQUIRED(다시 찍기). "
        f"마감(종료를 받은 뒤 {POLICY.deadline_s // 60}분, 요청이 도착한 때 기준)이 지나면 VERIFICATION_CLOSED. "
        "사진은 메모리에서만 읽고 버림(해시만 남김)." + OUTCOME),
    response_model=Envelope[VerificationResult],
    responses=ERRS,
    openapi_extra={"requestBody": {"required": True, "content": {"multipart/form-data": {"schema": {
        "type": "object", "required": ["photos", "read"],
        "properties": {"photos": {"type": "array", "items": {"type": "string", "format": "binary"},
                                  "description": f"폰이 읽은 그 사진(JPEG) 1–{POLICY.max_photos}장"},
                       "read": {"type": "string",
                                "description": 'JSON. 예: {"distanceM":3120,"durationS":1080,"attempts":[{"answer":"UNREADABLE"}],'
                                               '"appVersion":"0.9.0","modelVersion":"yolox7seg-1"}'}}}}}}},
)
def verify_device(runId: str, request: Request, user: User = Depends(current_user), db: Session = Depends(get_db),
                  body: DeviceBody = Depends(read_device), engine: Optional[OcrEngine] = Depends(get_ocr),
                  make_session=Depends(get_sessionmaker)):
    photos, read = body
    arrived = request.state.arrived   # 사진을 다 받기 전, 들어온 때로 마감을 봄(느린 LTE 업로드가 마감을 넘겨도 거절 안 함)
    run = _finished(my_run(db, runId, user, lock=True))
    if run.status == PENDING:
        _close_if_expired(db, run, arrived)
    _reopen_if_in_time(db, run, arrived)
    if run.status != PENDING:
        return ok(request, _stored(db, run))   # 정해진 뒤 응답을 못 받은 재시도
    if not plausible(read.distance_m, read.duration_s):
        raise invalid("read", "읽은 값이 계기판에 뜰 수 없는 값입니다(다시 찍기)")

    hashes = tuple(sorted({hashlib.sha256(p.data).hexdigest() for p in photos}))
    phone = ConsoleRead.read(read.distance_m, read.duration_s)
    if _reused(db, run, hashes):   # 다른 기록에 쓴 사진: 폰이 새로 찍었다면 생길 수 없음 → 다시 찍기(기록은 정하지 않음, 맞아요 표시도 안 함)
        return ok(request, _saved(db, run, Outcome(S.RETAKE_REQUIRED, read=phone), DEVICE, hashes, device=read))

    paused_s = (run.ended_at - run.started_at).total_seconds() - run.sensor_duration_s
    outcome = compare(POLICY, phone, run.sensor_distance_m, run.sensor_duration_s, paused_s)
    check = device_check.ServerCheck
    attempt = _save(db, run, outcome, DEVICE, hashes, device=read,
                    server_check=(check.PENDING if engine else check.UNCHECKED).value)
    attempt.confirmed = True   # 폰에서 맞아요를 누른 값(계획 0045 오독률 집계와 같은 뜻)
    db.commit()
    if engine is None:
        metrics.observe_device_check("unchecked")
    elif not device_check.checker.submit(device_check.Job(attempt.id, photos, engine, make_session)):
        log.warning("서버 검증 줄이 꽉 차 검증을 건너뜀: run=%s", run.id)
        attempt.server_check = check.UNCHECKED.value
        db.commit()
    return ok(request, _result(run, run.status, run.unverified_reason, attempt.comparison, rewards=rewards_for(db, run)))


@router.post(
    "/runs/{runId}/verification/skip",
    summary="인증 없이 마무리",
    description="화면 D-22, E-09, E-10 · BL-16 ⑤, BL-19. 촬영 없이 마무리(SKIPPED)·촬영 시간 초과(TIMEOUT)·다시 찍기 포기"
    "(RETAKE_GIVEN_UP, E-07·09의 미인증으로 저장·폰이 다시 찍기를 다 씀) → UNVERIFIED로 저장, 공식 값은 센서 값. 포기는 "
    "attempts(폰 시도 내역)의 마지막이 UNSUPPORTED면 UNSUPPORTED_CONSOLE로. 나중에 인증할 수 없다. 마감이 지났으면 이유는 TIMEOUT."
    + OUTCOME,
    response_model=Envelope[VerificationResult],
    responses=ERRS,
)
def verify_skip(runId: str, body: SkipRequest, request: Request, user: User = Depends(current_user),
                db: Session = Depends(get_db)):
    arrived = now_utc()  # 잠금을 기다린 시간 말고 도착한 때로 마감을 봄(device와 같게, #55 리뷰)
    run = _finished(my_run(db, runId, user, lock=True))
    if run.status == PENDING and not _close_if_expired(db, run, arrived):
        given_up = body.reason.value == R.RETAKE_GIVEN_UP.value
        outcome = _given_up(body.attempts) if given_up else Outcome(S.UNVERIFIED, R(body.reason.value))
        return ok(request, _saved(db, run, outcome, SKIP, attempts=body.attempts))
    return ok(request, _stored(db, run))
