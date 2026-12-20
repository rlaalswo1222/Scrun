"""친구 0명 화면(G-04) 출발대 무대 그림(계획 0094)을 상준 프로토타입에서 받아 앱 그림으로 만든다.

프로토 friends.js 빈 화면은 home.js padMini({ astro: true, pose: 'greet', slot: true })이고, 주소에 mat이 없으면
받침대 pad2_base_clean + 로켓 pad2_rocket(상준 Blender 렌더, 393×398.5 pt의 2배 = 786×797)에 3D 우주복 캐릭터 동작 묶음
motion_astro_lv2_*(hero_pad2.py ASTRO=1 → pack_pad_motion.py)를 얹는다.

  UI/Images/Space/FriendsPad.png   바닥 빛(.pad-floor) + 받침대 + 로켓 한 장(캐릭터는 로켓보다 앞이지만 서로 겹치지 않음)
  UI/Images/Space/FriendsGlow.png  무대 뒤 파란 빛(.stage-glow). 밝기 숨쉬기는 PadAstro가 함(그라데이션이라 1배·무압축)
  Resources/Friends/AstroIdle.png  쉬기 반복 48장(8열, 한 장 226×458 = 113×229 pt의 2배)
  Resources/Friends/AstroWave.png  손 흔들기 58장(8열, 한 장 276×458)

    .venv\\Scripts\\python unity/tools/friends_pad_assets.py
"""
import io
import pathlib
import urllib.request

import numpy as np
from PIL import Image

BASE = "https://scrun-prototype.vercel.app/img/"
APP = pathlib.Path(__file__).resolve().parents[1] / "TestRun/Assets/Scrun/App"
SCALE = 2  # 프로토 무대 그림은 pt의 2배


def fetch(name: str) -> Image.Image:
    req = urllib.request.Request(BASE + name + ".webp", headers={"User-Agent": "scrun-assets"})
    with urllib.request.urlopen(req) as r:
        return Image.open(io.BytesIO(r.read())).convert("RGBA")


def radial(size, center, radii, rgb, alpha, end):
    """CSS radial-gradient(ellipse, rgba(rgb, alpha) 0, transparent end): 타원 거리 0→end에서 알파가 alpha→0."""
    w, h = size
    y, x = np.mgrid[0:h, 0:w].astype(np.float32) + 0.5
    d = np.sqrt(((x - center[0]) / radii[0]) ** 2 + ((y - center[1]) / radii[1]) ** 2)
    a = np.clip(1 - d / end, 0, 1) * alpha
    px = np.zeros((h, w, 4), np.uint8)
    px[..., 0], px[..., 1], px[..., 2] = rgb
    px[..., 3] = np.round(a * 255).astype(np.uint8)
    return Image.fromarray(px, "RGBA")


def main():
    base, rocket = fetch("pad2_base_clean"), fetch("pad2_rocket")
    w, h = base.size  # 786×797
    # .pad-floor: left 30 top 345, 333×56, radial-gradient(closest-side, rgb(47 111 228 / .42), transparent)
    fx, fy, fw, fh = (v * SCALE for v in (30, 345, 333, 56))
    floor = radial((fw, fh), (fw / 2, fh / 2), (fw / 2, fh / 2), (47, 111, 228), 0.42, 1.0)
    pad = Image.new("RGBA", (w, h))
    pad.alpha_composite(floor, (fx, fy))
    pad.alpha_composite(base)
    pad.alpha_composite(rocket)
    pad.save(APP / "UI/Images/Space/FriendsPad.png", optimize=True)

    # .stage-glow: inset 0(393×398.5), radial-gradient(ellipse 46% 52% at 50% 60%, rgb(47 111 228 / .34), transparent 70%)
    gw, gh = 393, 399
    glow = radial((gw, gh), (gw * 0.5, gh * 0.6), (gw * 0.46, gh * 0.52), (47, 111, 228), 0.34, 0.7)
    glow.save(APP / "UI/Images/Space/FriendsGlow.png", optimize=True)

    out = APP / "Resources/Friends"
    out.mkdir(parents=True, exist_ok=True)
    for src, dst in (("motion_astro_lv2_idle", "AstroIdle"), ("motion_astro_lv2_wave", "AstroWave")):
        fetch(src).save(out / f"{dst}.png", optimize=True)
        print(dst, Image.open(out / f"{dst}.png").size)


if __name__ == "__main__":
    main()
