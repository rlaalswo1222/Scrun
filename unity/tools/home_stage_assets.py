"""홈 B-01 무대 그림(계획 0091 PR 3)을 상준 프로토타입 12/03판에서 받아 앱 그림으로 만든다.

프로토 그림은 상준이 Blender로 렌더한 팀 그림(hero_avatar.py, home_planets_layer.py)이고, 앱은 그 위에 Unity 실시간 아바타를 얹는다
(HomeStage.cs). 캐릭터가 든 장면 묶음(tread_lv2_*)은 Lv.2 옷만 있어 쓰지 않는다.

  HomeStage.png      캐릭터 없는 지구·러닝머신·로켓(tread_base_r4, 1292²). 프로토 CSS 마스크(아래 60%→94% 투명)를 그림에 굽는다
                     (UI Toolkit에는 그라데이션 마스크가 없음)
  HomeStageRail.png  러닝머신 앞쪽 손잡이만 잘라 아바타 위에 얹는 층(프로토 장면에서도 손잡이가 팔 앞을 지남)
  HomePlanets.png    이번 주 카드 밑 행성 층(home_planets_1203, 393×330 pt의 3배)
  OrbDone.png        이번 주 궤도 카드의 달린 칸 구슬(orb_done)

    .venv\\Scripts\\python unity/tools/home_stage_assets.py
"""
import io
import pathlib
import urllib.request

import numpy as np
from PIL import Image

BASE = "https://scrun-prototype.vercel.app/img/"
OUT = pathlib.Path(__file__).resolve().parents[1] / "TestRun/Assets/Scrun/App/UI/Images/Space"

# 앞 손잡이 자리(1292² 무대 좌표). HomeStage.cs RailBox와 같은 값
RAIL = (545, 566, 641, 594)


def fetch(name: str) -> Image.Image:
    req = urllib.request.Request(BASE + name + ".webp", headers={"User-Agent": "scrun-assets"})
    with urllib.request.urlopen(req) as r:
        return Image.open(io.BytesIO(r.read())).convert("RGBA")


def stage(base: Image.Image) -> Image.Image:
    """CSS mask-image: linear-gradient(180deg, #000 60%, transparent 94%)를 알파에 곱한다."""
    px = np.array(base)
    h = px.shape[0]
    t = np.arange(h) / (h - 1)
    k = np.clip(1 - (t - 0.60) / 0.34, 0, 1)
    px[..., 3] = np.round(px[..., 3] * k[:, None]).astype(np.uint8)
    return Image.fromarray(px)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    base = fetch("tread_base_r4")
    assert base.size == (1292, 1292), base.size
    stage(base).save(OUT / "HomeStage.png", optimize=True)
    base.crop(RAIL).save(OUT / "HomeStageRail.png", optimize=True)
    planets = fetch("home_planets_1203")
    planets.save(OUT / "HomePlanets.png", optimize=True)
    fetch("orb_done").save(OUT / "OrbDone.png", optimize=True)
    print("ok", OUT)


if __name__ == "__main__":
    main()
