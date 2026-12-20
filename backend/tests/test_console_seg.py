"""7세그먼트 글자 거르기(seg.drop_ghosts, 12/08): 꺼진 자리 "8"·켜진 숫자 안의 가짜 숫자. 모델 없이 그린 그림과 상자로.

앱 com.scrun.consoleocr SegReader.DropGhosts와 같은 계산(앱 쪽 같은 경우는 Scrun.App.Tests ConsoleOcrGhostTests)."""
import numpy as np
import pytest

pytest.importorskip("onnxruntime")   # seg.py가 맨 위에서 불러옴(서버 이미지·requirements에는 있음)

from app.console_ocr.seg import CLASSES, drop_ghosts, read_text  # noqa: E402

DOT = CLASSES.index(".")


def det(x0, x1, cls, score, y0=10, y1=60):
    return [x0, y0, x1, y1, score, CLASSES.index(cls) if isinstance(cls, str) else cls]


def panel(cells, bg=(20, 20, 20)):
    """가로 200 × 세로 70 그림, cells = (x0, x1, BGR 색)마다 그 칸을 칠함."""
    img = np.full((70, 200, 3), bg, np.uint8)
    for x0, x1, color in cells:
        img[10:60, x0:x1] = color
    return img


RED, GHOST = (40, 40, 230), (150, 160, 175)   # 켜진 빨간 LED / 꺼진 획이 비친 베이지(채도 25)


def test_dim_leading_eight_is_dropped():
    # 13 mini 앱 사진(0.07 km)과 같은 모양: 꺼진 "8" + 켜진 0 . 0 7
    img = panel([(0, 30, GHOST), (40, 70, RED), (72, 78, RED), (80, 110, RED), (120, 150, RED)])
    dets = np.array([det(0, 30, "8", 0.45), det(40, 70, "0", 0.84), det(72, 78, ".", 0.74, 50, 60),
                     det(80, 110, "0", 0.91), det(120, 150, "7", 0.87)], np.float32)
    assert read_text(dets, nms=False) == "80.07"
    assert read_text(drop_ghosts(dets, img), nms=False) == "0.07"


def test_narrow_digit_inside_a_lit_digit_is_dropped():
    # 켜진 "0"의 왼쪽 세로 획을 "1"로 한 번 더 읽음: IoU는 0.5 아래라 NMS를 지나가지만 가로로 자기 폭의 70%가 겹침
    img = panel([(40, 70, RED), (80, 110, RED)])
    dets = np.array([det(35, 50, "1", 0.50), det(40, 70, "0", 0.84), det(80, 110, "7", 0.9)], np.float32)
    assert read_text(drop_ghosts(dets, img), nms=False) == "07"


def test_side_by_side_digits_are_kept():
    img = panel([(10, 40, RED), (44, 74, RED)])
    dets = np.array([det(10, 40, "1", 0.6), det(44, 74, "2", 0.9)], np.float32)   # 살짝 붙어도(겹침 0) 둘 다
    assert read_text(drop_ghosts(dets, img), nms=False) == "12"


def test_colorless_display_is_not_filtered():
    # 흰 LED·LCD: 가장 선명한 숫자도 채도가 GHOST_MIN_TOP 아래 → 채도로 못 가리니 그대로(예전과 같은 읽기)
    img = panel([(0, 30, (120, 120, 120)), (40, 70, (235, 235, 235))])
    dets = np.array([det(0, 30, "8", 0.45), det(40, 70, "3", 0.9)], np.float32)
    assert read_text(drop_ghosts(dets, img), nms=False) == "83"


def test_dim_dot_between_ghosts_goes_too():
    img = panel([(0, 30, GHOST), (32, 38, GHOST), (40, 70, RED)])
    dets = np.array([det(0, 30, "8", 0.45), det(32, 38, ".", 0.6, 50, 60), det(40, 70, "5", 0.9)], np.float32)
    assert read_text(drop_ghosts(dets, img), nms=False) == "5"


def test_empty():
    assert len(drop_ghosts(np.zeros((0, 6), np.float32), panel([]))) == 0
