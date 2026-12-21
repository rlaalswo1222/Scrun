from enum import Enum
from typing import Optional

from pydantic import Field

from ..core.model import CamelModel


class CourseType(str, Enum):
    LOOP_3D = "LOOP_3D"
    VIDEO = "VIDEO"  # 실사 영상 코스(우선순위 최하위). 자리만


class Course(CamelModel):
    course_id: str
    name: str
    type: CourseType
    length_m: int = Field(description="한 바퀴(루프) 또는 전체(영상) 길이")
    runners_now: int = Field(description="그 맵에 지금 있는 사람 수(봇·묻는 사람 제외). 실시간 방에 붙은 사람(끊긴 지 30초 안 포함) + 입장 2분 안에 아직 안 붙은 사람")
    thumbnail_url: Optional[str] = Field(description="없으면 null(앱 기본 그림)")


class CourseDetail(Course):
    description: str
    mood: str = Field(description="분위기 한 줄")
    max_runners_per_map: int = Field(description="맵 인스턴스당 최대 인원(20)")


class RealtimeAccess(CamelModel):
    """그 맵의 실시간 방 접속 정보(ADR-0010 FastAPI WebSocket, 메시지 모양은 docs/api/realtime.md)."""

    url: str = Field(description="WebSocket 주소(wss://…/v1/realtime). 토큰은 Authorization: Bearer 헤더로")
    token: str = Field(description="이 맵에만 붙는 토큰(6시간). 만료되면 다시 입장")


# 맵 입장·같이 달리기의 trimMode(계획 0116, core/distance_trim.TRIM_ASK·TRIM_KEEP)
TRIM_MODE_PATTERN = "^(ask|keep)$"


class NearFriend(CamelModel):
    user_id: str = Field(description="같이 달리는 친구")
    behind_m: float = Field(description="친구 뒤 이만큼에 선다(m). 앱은 3·2·1이 끝날 때 친구의 그때 위치로 다시 맞춤(계획 0047)")


class MapEntry(CamelModel):
    map_instance_id: str
    course_id: str
    entry_position_m: float = Field(description="입장 위치(코스 시작점부터 m, [0, 코스 길이)). 일반 입장은 그 맵에 달리는 사람이 있으면 한 명의 20–40m 뒤, 없으면 랜덤. 같이 달리기는 친구 뒤 nearFriend.behindM")
    realtime: Optional[RealtimeAccess] = Field(None, description="실시간 방 접속 정보. 진짜 서버는 늘 줌(스텁 예시에도 있음)")
    near_friend: Optional[NearFriend] = Field(None, description="같이 달리기(POST /friends/{userId}/run-together)로 들어왔을 때만. 일반 입장은 null")
    distance_trim: float = Field(1.0, description="거리 배율(계획 0116). 앱은 이 맵에 있는 동안 센서 속도에 곱함(달리는 중엔 안 바꿈). "
                                 "계기판 인증으로 0.9–1.1 안에서 조금씩 배움, 배운 게 없으면 1")
    recalibrate_suggested: bool = Field(False, description="계기판과 계속 같은 방향으로 어긋나 다시 보정을 권함(trimMode=ask일 때만). "
                                        "true면 자리를 잡지 않았음 → 앱은 \"다시 보정할까요?\"를 묻고 [다시 보정하기]면 보정 뒤, "
                                        "[이대로 달리기]면 trimMode=keep으로 다시 입장")
