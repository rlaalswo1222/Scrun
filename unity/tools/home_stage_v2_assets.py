"""홈 v2 시험(계획 0092) 무대 그림을 만든다.

원본은 민재 시안(프로토 12/03 홈을 S22로 캡처 → GPT 이미지로 다시 그림)을 Higgsfield Seedream 5.5로 고친 두 장(12/04):
  STAGE      캐릭터·인공위성·UI를 뺀 언덕·러닝머신·로켓·은하수(2880²)
  SATELLITE  인공위성만, 투명 배경(2048²)
앱은 그 위에 Unity 실시간 아바타를 얹는다(HomeStage.cs StageLayout.V2).

  HomeStageV2.png      무대 1200²(앱 390 pt 폭의 3배쯤). 위 22%는 투명으로 흐려 HomeSkyV2와 잇고, 아래 10%는 이름판 밑으로 흐림
  HomeStageRailV2.png  러닝머신 앞 손잡이만(밝기로 하늘을 뺌). 아바타 위에 얹는 층
  HomeSatellite.png    인공위성(긴 변 256). 홈에서 천천히 떠다님
  HomeAvatarShadow.png 아바타 발밑 부드러운 타원 그림자(192×48)
  HomeRunButton.png    달리기 시작 버튼 바탕(8×104): 시안 버튼에서 잰 세로 그라데이션 위 (81,137,227) → 아래 (46,105,210)
  AmbStar.png          반짝이는 별(32²): 가운데 점 + 빛 번짐(프로토 .amb .st: 지름 s, box-shadow 3s → 칸 5s)
  AmbStarBig.png       큰 별(64²): 위 + 십자 빛줄기(프로토 .st.big::before·after, 길이 7s → 칸 7s)
  AmbShoot.png         별똥별 줄기(256×8): 왼쪽 머리가 밝고 오른쪽으로 사라짐(프로토 .shoot 130×2)
  HomeSkyV2.png        화면 전체 하늘(786×1703, BgBase와 같은 2배 크기): 무대 하늘 색 그라데이션 + 별

    .venv\\Scripts\\python unity/tools/home_stage_v2_assets.py
"""
import io
import pathlib
import urllib.request

import numpy as np
from PIL import Image, ImageFilter

CDN = "https://d8j0ntlcm91z4.cloudfront.net/user_3MpldJK848ZvGnMBb3GK43qAsAi/"
STAGE = CDN + "hf_20261203_164620_98c791c1-cf3d-484c-8f70-c2e38d4ed1b3.png"
SATELLITE = CDN + "hf_20261203_164813_67d1ca27-5023-47fb-8ceb-0f568200f5ae.png"
OUT = pathlib.Path(__file__).resolve().parents[1] / "TestRun/Assets/Scrun/App/UI/Images/Space"

SIZE = 1200          # 무대 그림 한 변(px)
APP_W = 390.0        # 앱 패널 폭(pt) = 무대 한 변
# 앞 손잡이 자리(원본 2880² 좌표). HomeStage.cs StageLayout.V2 RailBox = 이 값 × 390/2880
RAIL_SRC = (1150, 1830, 1420, 1895)


def fetch(url: str) -> Image.Image:
    req = urllib.request.Request(url, headers={"User-Agent": "scrun-assets"})
    with urllib.request.urlopen(req) as r:
        return Image.open(io.BytesIO(r.read())).convert("RGBA")


def fade(img: Image.Image, top: float, bottom: float) -> Image.Image:
    """위 0→top 구간은 0→1로, 아래 bottom→1 구간은 1→0으로 알파를 곱한다(부드러운 smoothstep)."""
    px = np.array(img).astype(np.float32)
    h = px.shape[0]
    t = np.arange(h) / (h - 1)
    a = np.clip(t / top, 0, 1)
    b = np.clip((1 - t) / (1 - bottom), 0, 1)
    k = a * a * (3 - 2 * a) * (b * b * (3 - 2 * b))
    px[..., 3] *= k[:, None]
    return Image.fromarray(px.round().astype(np.uint8))


def rail(stage: Image.Image) -> Image.Image:
    """손잡이 상자만 잘라 밝기로 하늘(어두운 남색)을 투명하게."""
    s = SIZE / stage.width
    box = tuple(round(v * s) for v in RAIL_SRC)
    crop = stage.resize((SIZE, SIZE), Image.LANCZOS).crop(box)
    px = np.array(crop).astype(np.float32)
    lum = px[..., :3].mean(axis=2)
    alpha = np.clip((lum - 55) / 85, 0, 1)
    px[..., 3] = alpha * 255
    out = Image.fromarray(px.round().astype(np.uint8))
    print("rail box px", box, "pt", tuple(round(v * APP_W / SIZE, 1) for v in (box[0], box[1], box[2] - box[0], box[3] - box[1])))
    return out


def satellite(img: Image.Image) -> Image.Image:
    a = np.array(img)[..., 3]
    ys, xs = np.where(a > 8)
    crop = img.crop((xs.min(), ys.min(), xs.max() + 1, ys.max() + 1))
    crop.thumbnail((256, 256), Image.LANCZOS)
    return crop


def sky(w: int = 786, h: int = 1703, seed: int = 92) -> Image.Image:
    """무대 하늘 위쪽 색(11,18,45)에서 아래로 조금 더 어둡게 + 작은 별. 별은 무대 그림처럼 드문드문, 큰 별엔 살짝 번짐."""
    t = np.linspace(0, 1, h)[:, None]
    top = np.array([12, 19, 48], np.float32)
    bottom = np.array([7, 11, 30], np.float32)
    px = np.repeat((top + (bottom - top) * t)[:, None, :].reshape(h, 1, 3), w, axis=1)
    base = Image.fromarray(px.round().astype(np.uint8), "RGB")

    rng = np.random.default_rng(seed)
    stars = Image.new("L", (w, h), 0)
    sp = stars.load()
    for _ in range(140):
        x, y = int(rng.integers(0, w)), int(rng.integers(0, h))
        v = int(rng.integers(90, 230))
        r = 1 if rng.random() < 0.8 else 2
        for dx in range(-r + 1, r):
            for dy in range(-r + 1, r):
                if 0 <= x + dx < w and 0 <= y + dy < h:
                    sp[x + dx, y + dy] = max(sp[x + dx, y + dy], v)
    glow = stars.filter(ImageFilter.GaussianBlur(2.2))
    light = np.maximum(np.array(stars, np.float32), np.array(glow, np.float32) * 1.6)[..., None] / 255
    tint = np.array([215, 225, 255], np.float32)
    out = np.array(base, np.float32) * (1 - light) + tint * light
    return Image.fromarray(out.round().astype(np.uint8), "RGB")


def shadow(w: int = 192, h: int = 48) -> Image.Image:
    """가운데 진하고 가장자리로 흐려지는 타원(최대 알파 .5), 그림자 색은 밤 언덕 짙은 초록·남색."""
    y, x = np.mgrid[0:h, 0:w]
    d = np.sqrt(((x - (w - 1) / 2) / (w / 2)) ** 2 + ((y - (h - 1) / 2) / (h / 2)) ** 2)
    a = np.clip(1 - d, 0, 1) ** 1.6 * 0.5
    px = np.zeros((h, w, 4), np.float32)
    px[..., :3] = (8, 16, 22)
    px[..., 3] = a * 255
    return Image.fromarray(px.round().astype(np.uint8))


def run_button(w: int = 8, h: int = 104) -> Image.Image:
    """시안(GPT 이미지 884 폭) 버튼 세로 색: 위 (81,137,227) → 가운데 (61,121,220) → 아래 (46,105,210), 거의 직선이라 두 끝만.
    USS엔 그라데이션이 없어 그림으로(52 pt 버튼의 2배 높이)."""
    top = np.array([81, 137, 227], np.float32)
    bottom = np.array([46, 105, 210], np.float32)
    t = np.linspace(0, 1, h)[:, None, None]
    px = np.repeat(top + (bottom - top) * t, w, axis=1)
    return Image.fromarray(px.round().astype(np.uint8), "RGB")


def star(size: int = 32, core: float = 0.2, glow: float = 0.42) -> np.ndarray:
    """흰 점(반지름 core·반 크기) + 가우스 번짐. 알파만 쓰고 색은 앱이 틴트."""
    y, x = np.mgrid[0:size, 0:size]
    r = np.hypot(x - (size - 1) / 2, y - (size - 1) / 2) / (size / 2)
    a = np.clip((core - r) / 0.06 + 0.5, 0, 1)
    a = np.maximum(a, np.exp(-(r / glow) ** 2 * 3) * 0.55)
    return a


def amb_star() -> Image.Image:
    a = star(32)
    px = np.zeros((32, 32, 4), np.uint8)
    px[..., :3] = 255
    px[..., 3] = np.round(a * 255)
    return Image.fromarray(px)


def amb_star_big(size: int = 64) -> Image.Image:
    """칸 = 7s, 점 지름 s → 점 반지름 1/7. 십자 줄기는 가운데가 밝고 끝으로 사라짐, 굵기 1 pt ≈ 칸의 1/18."""
    a = star(size, core=1 / 7, glow=0.3)
    y, x = np.mgrid[0:size, 0:size]
    c = (size - 1) / 2
    t = 1 - np.abs(x - c) / c                       # 가로 줄기 밝기(가운데 1 → 끝 0)
    w = np.clip(1 - np.abs(y - c) / (size / 36), 0, 1)
    h = np.clip(t, 0, 1) * w
    v = np.clip(1 - np.abs(y - c) / c, 0, 1) * np.clip(1 - np.abs(x - c) / (size / 36), 0, 1)
    a = np.maximum(a, np.maximum(h, v) * 0.9)
    px = np.zeros((size, size, 4), np.uint8)
    px[..., :3] = 255
    px[..., 3] = np.round(a * 255)
    return Image.fromarray(px)


def amb_shoot(w: int = 256, h: int = 8) -> Image.Image:
    x = np.linspace(0, 1, w)[None, :]
    y = np.abs(np.linspace(-1, 1, h))[:, None]
    a = (1 - x) ** 1.4 * np.clip(1.25 - y, 0, 1)
    px = np.zeros((h, w, 4), np.uint8)
    px[..., :3] = 255
    px[..., 3] = np.round(np.clip(a, 0, 1) * 255)
    return Image.fromarray(px)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    stage = fetch(STAGE)
    assert stage.size == (2880, 2880), stage.size
    fade(stage.resize((SIZE, SIZE), Image.LANCZOS), top=0.22, bottom=0.90).save(OUT / "HomeStageV2.png", optimize=True)
    rail(stage).save(OUT / "HomeStageRailV2.png", optimize=True)
    satellite(fetch(SATELLITE)).save(OUT / "HomeSatellite.png", optimize=True)
    shadow().save(OUT / "HomeAvatarShadow.png", optimize=True)
    sky().save(OUT / "HomeSkyV2.png", optimize=True)
    run_button().save(OUT / "HomeRunButton.png", optimize=True)
    amb_star().save(OUT / "AmbStar.png", optimize=True)
    amb_star_big().save(OUT / "AmbStarBig.png", optimize=True)
    amb_shoot().save(OUT / "AmbShoot.png", optimize=True)
    print("ok", OUT)


if __name__ == "__main__":
    main()
