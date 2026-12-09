from datetime import datetime, timezone
from typing import Optional

from fastapi import APIRouter, Depends, Query, Request, Response
from sqlalchemy import select
from sqlalchemy.exc import IntegrityError
from sqlalchemy.orm import Session

from ..core import accounts, growth
from ..core import nickname as nick
from ..core import timezones as tz
from ..core.kakao import KakaoClient, get_kakao
from ..core.security import current_user, signup_or_user_id
from ..db.ids import new_id
from ..db.models import Calibration as CalibrationRow
from ..db.models import User
from ..db.session import get_db
from ..core.envelope import Envelope, error_responses, ok
from ..core.errors import ApiError, ErrorCode
from ..schemas.user import (
    Calibration,
    PLACE_ID_PATTERN,
    CalibrationUpload,
    Me,
    MeUpdate,
    NicknameCheck,
    Settings,
    SettingsUpdate,
    WeeklyGoal,
    WeeklyGoalUpdate,
)

router = APIRouter(prefix="/v1", tags=["User"])
E = ErrorCode
AUTH = (E.UNAUTHORIZED, E.TOKEN_EXPIRED, E.SIGNUP_REQUIRED)   # 코드 묶음, 문서는 error_responses 한 번에(dict 합치기는 같은 상태 코드를 덮어씀)


@router.get(
    "/users/nickname/check",
    summary="닉네임 사용 가능 여부",
    description="화면 A-06, H-01 · BL-1. 가입용 토큰으로도 됨. 가입·내 정보 수정과 같은 판정: "
    f"정규화(NFKC·앞뒤 공백 제거) → 형식({nick.FORMAT_RULE}, 아니면 INVALID) → 금칙어(NOT_ALLOWED) → 중복(DUPLICATED). "
    "로그인한 사람의 지금 닉네임은 사용 가능. 응답의 nickname은 정규화된 값",
    response_model=Envelope[NicknameCheck],
    responses=error_responses(E.VALIDATION_ERROR, E.UNAUTHORIZED, E.TOKEN_EXPIRED),
)
def nickname_check(request: Request, nickname: str = Query(min_length=1, max_length=nick.RAW_MAX_LEN),
                   user_id: Optional[str] = Depends(signup_or_user_id), db: Session = Depends(get_db)):
    name, problem = nick.check(db, nickname, exclude_user_id=user_id)
    return ok(request, {"nickname": name, "available": problem is None, "reason": problem.value if problem else None})


@router.get("/users/me", summary="내 정보", description="화면 B-01, H-01 · BL-36",
            response_model=Envelope[Me], responses=error_responses(*AUTH))
def get_me(request: Request, user: User = Depends(current_user)):
    return ok(request, _me_out(user))


@router.patch(
    "/users/me",
    summary="내 정보 수정",
    description="화면 H-01 · BL-36 · 계획 0028. 보낸 칸만 바뀜(빈 본문이면 그대로, null은 안 보낸 것과 같음). "
    "닉네임은 가입·닉네임 확인과 같은 판정(정규화 → 형식 400 → 금칙어 400 → 중복 409), 지금 내 닉네임은 사용 가능. "
    f"시간대는 {tz.RULE}(주간 목표 주기 계산용)",
    response_model=Envelope[Me],
    responses=error_responses(*AUTH, E.VALIDATION_ERROR, E.NICKNAME_DUPLICATED, E.NICKNAME_NOT_ALLOWED),
)
def patch_me(body: MeUpdate, request: Request, user: User = Depends(current_user), db: Session = Depends(get_db)):
    if body.nickname is not None:
        user.nickname = nick.require_usable(db, body.nickname, exclude_user_id=user.id)  # 가입과 같은 최종 판정
    if body.height_cm is not None:
        user.height_cm = body.height_cm
    if body.weight_kg is not None:
        user.weight_kg = body.weight_kg
    if body.timezone is not None:
        user.timezone = body.timezone
    try:
        db.commit()
    except IntegrityError:
        db.rollback()
        # 검사와 저장 사이에 다른 사람이 같은 닉네임을 가져감(lower(nickname) 유일 인덱스). 다른 제약이면 그대로 500
        if body.nickname is not None and nick.is_taken(db, nick.normalize(body.nickname), exclude_user_id=user.id):
            raise ApiError(E.NICKNAME_DUPLICATED)
        raise
    return ok(request, _me_out(user))


@router.delete(
    "/users/me",
    status_code=204,
    summary="계정 삭제",
    description="화면 H-10 · BL-48 · 계획 0058. 카카오 연결을 끊은 뒤 모든 데이터 삭제(기록·인증·레벨·친구·주간 목표·보정값, "
    "친구 기록의 '함께 달린 러너' 줄 포함), 유예 없이 바로. 카카오가 응답하지 않으면 아무것도 지우지 않고 503. "
    "성공 뒤 그 사람의 액세스·리프레시 토큰은 모두 401",
    responses=error_responses(*AUTH, E.SERVICE_UNAVAILABLE),
)
def delete_me(user: User = Depends(current_user), db: Session = Depends(get_db),
              kakao: KakaoClient = Depends(get_kakao)):
    user_id = user.id
    kakao_id = accounts.kakao_id_of(db, user_id)
    db.rollback()   # 카카오를 기다리는 동안(최대 5초) DB 연결을 쥐고 있지 않게(리뷰)
    if kakao_id is not None:
        kakao.unlink(kakao_id)   # 실패하면 SERVICE_UNAVAILABLE, 아무것도 안 지움
    accounts.delete_user(db, user_id, "앱에서 계정 삭제")
    return Response(status_code=204)


@router.get("/users/me/settings", summary="설정 보기", description="화면 H-10 · BL-36. 알림은 폰 로컬이라 서버에 없음",
            response_model=Envelope[Settings], responses=error_responses(*AUTH))
def get_settings(request: Request, user: User = Depends(current_user)):
    return ok(request, _settings_out(user))


@router.patch("/users/me/settings", summary="설정 바꾸기",
              description="화면 H-10 · BL-36, BL-40 · 계획 0028. 보낸 칸만 바뀜(빈 본문이면 그대로, null은 안 보낸 것과 같음)",
              response_model=Envelope[Settings], responses=error_responses(*AUTH, E.VALIDATION_ERROR))
def patch_settings(body: SettingsUpdate, request: Request, user: User = Depends(current_user),
                   db: Session = Depends(get_db)):
    if body.feed_share_default is not None:
        user.feed_share_default = body.feed_share_default
    db.commit()
    return ok(request, _settings_out(user))


@router.get(
    "/users/me/calibration",
    summary="내 보정값",
    description="화면 A-11, D-07, H-09 · BL-4, BL-10. 가장 최근에 올린 보정. 없으면 data=null → 맵 입장 전에 보정 화면으로. "
    "placeId를 주면 그 헬스장(폰이 만든 장소 ID, 계획 0115)의 가장 최근 보정만(그 장소 것이 없으면 null). "
    "안 주면 장소와 상관없이 가장 최근 것(옛 빌드·마이 화면)",
    response_model=Envelope[Optional[Calibration]],
    responses=error_responses(*AUTH, E.VALIDATION_ERROR),
)
def get_calibration(request: Request, user: User = Depends(current_user), db: Session = Depends(get_db),
                    place_id: Optional[str] = Query(default=None, alias="placeId", pattern=PLACE_ID_PATTERN, max_length=64)):
    row = _latest_calibration(db, user.id, place_id)
    return ok(request, _calibration_out(row) if row else None)


@router.put(
    "/users/me/calibration",
    summary="보정값 올리기",
    description="화면 A-15, H-09 · BL-4. 계산은 폰, 서버는 보관만(model은 해석하지 않음). 이력으로 쌓이고 가장 최근 것이 현재 보정. "
    "올린 뒤부터 맵 입장(CALIBRATION_REQUIRED 해제, 장소와 상관없이 보정이 하나라도 있으면). OCR 값은 받지 않음(독립성 원칙). "
    "placeId는 폰이 만든 헬스장 ID(계획 0115, 좌표는 받지 않음), 없으면 장소 없는 보정. "
    "보정 단계(6·8·10 km/h vs 걷기 1 + 달리기 3점)는 PRD 검토 대기",
    response_model=Envelope[Calibration],
    responses=error_responses(*AUTH, E.VALIDATION_ERROR),
)
def put_calibration(body: CalibrationUpload, request: Request, user: User = Depends(current_user),
                    db: Session = Depends(get_db)):
    # 이력으로 쌓는다(가장 최근 것이 현재 보정, docs/api/data_model.md). 덮어쓰지 않음
    up = body.model_dump(by_alias=True, mode="json")
    row = CalibrationRow(id=new_id(), user_id=user.id, points=up["points"], model=up["model"], device=up["device"],
                         place_id=up.get("placeId"))
    db.add(row)
    db.commit()
    db.refresh(row)
    return ok(request, _calibration_out(row))


def _latest_calibration(db: Session, user_id: str, place_id: Optional[str] = None) -> Optional[CalibrationRow]:
    # ID가 시간순(ULID)이라 같은 시각에 두 번 올려도 나중 것이 위. place_id를 주면 그 장소 것만
    q = select(CalibrationRow).where(CalibrationRow.user_id == user_id)
    if place_id is not None:
        q = q.where(CalibrationRow.place_id == place_id)
    return db.scalar(q.order_by(CalibrationRow.created_at.desc(), CalibrationRow.id.desc()).limit(1))


def _me_out(user: User) -> dict:
    return {"userId": user.id, "nickname": user.nickname, "heightCm": user.height_cm, "weightKg": user.weight_kg,
            "friendCode": user.friend_code, "timezone": user.timezone,
            "createdAt": user.created_at.astimezone(timezone.utc)}  # API 시각은 UTC(Z)


def _settings_out(user: User) -> dict:
    return {"feedShareDefault": user.feed_share_default}


def _calibration_out(row: CalibrationRow) -> dict:
    return {"points": row.points, "model": row.model, "device": row.device, "placeId": row.place_id,
            "createdAt": row.created_at.astimezone(timezone.utc)}  # API 시각은 UTC(Z), DB 연결 시간대와 상관없이


def get_now() -> datetime:
    """주간 목표의 "오늘". 예시 만들기(scripts/real_examples.py)는 예시 날짜로 바꿔 끼운다(courses.get_rng와 같은 방식)."""
    return datetime.now(timezone.utc)


@router.get(
    "/users/me/weekly-goal",
    summary="주간 목표 진행",
    description="화면 B-01, B-02, B-03, H-07 · BL-30. 주기는 설정일부터 7일(사용자 시간대), 1회 = 인증 완료 + 3분 이상(서버 집계). "
    "목표를 안 정했으면 targetCount=null. cycleEnd는 주기 마지막 날(포함), daysLeft는 오늘 포함, "
    "nextTargetCount는 다음 주기부터 적용될 바꾼 목표(없으면 null), history는 이번 주기 앞 최대 7주기(옛 것부터). "
    "설정한 뒤 시간대를 서쪽으로 바꿔 오늘이 설정일 전이면 첫 주기로 봄(daysLeft는 최대 7)",
    response_model=Envelope[WeeklyGoal],
    responses=error_responses(*AUTH),
)
def get_weekly_goal(request: Request, user: User = Depends(current_user), db: Session = Depends(get_db),
                    now: datetime = Depends(get_now)):
    return ok(request, growth.weekly_payload(db, user, now))


@router.put(
    "/users/me/weekly-goal",
    summary="주간 목표 설정·변경",
    description="화면 A-16, H-08 · BL-30. 1에서 7회. 처음 설정은 오늘부터 바로, 변경은 현재 주기가 끝난 뒤 적용(nextTargetCount). "
    "같은 주기에 여러 번 바꾸면 마지막 값, 이번 주기 목표로 되돌리면 예약 없음. 응답은 GET과 같음",
    response_model=Envelope[WeeklyGoal],
    responses=error_responses(*AUTH, E.VALIDATION_ERROR),
)
def put_weekly_goal(body: WeeklyGoalUpdate, request: Request, user: User = Depends(current_user),
                    db: Session = Depends(get_db), now: datetime = Depends(get_now)):
    growth.set_weekly_target(db, user, body.target_count, now)
    db.commit()
    return ok(request, growth.weekly_payload(db, user, now))

