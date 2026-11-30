"""글자 찾기 후처리(DBPostProcess: 문턱·팽창·윤곽·minAreaRect·점수·unclip) 단독 대조용 사례를 만든다(계획 0089 3단계).

    python -I geom_cases.py <출력 폴더> [사례 수=300] [씨앗=1]

무작위 확률 지도(글자 줄 모양 사각형·기운 사각형·타원·잡음, 흐림)를 만들어 RapidOCR 3.10.0 DBPostProcess(서버 설정:
thresh 0.3, box_thresh 0.5, unclip 1.6, 팽창 켬)의 상자·점수를 geom.json에, 지도는 geom/NNN.bin(float32)으로.
C# 쪽(ParityRunner.Geometry)이 같은 지도로 계산해 geom_cs.json → compare는 이 파일 아래 --compare.
"""
import json
import sys
from pathlib import Path

import cv2
import numpy as np
from rapidocr.ch_ppocr_det.utils import DBPostProcess


def make_map(rng) -> np.ndarray:
    ph, pw = int(rng.integers(32, 400)), int(rng.integers(32, 400))
    m = np.zeros((ph, pw), np.float32)
    for _ in range(int(rng.integers(1, 25))):
        v = float(rng.uniform(0.35, 1.0))
        cx, cy = rng.uniform(0, pw), rng.uniform(0, ph)
        w, h = rng.uniform(2, pw * 0.6), rng.uniform(2, ph * 0.3)
        kind = rng.integers(0, 3)
        if kind == 0:
            cv2.rectangle(m, (int(cx), int(cy)), (int(cx + w), int(cy + h)), v, -1)
        elif kind == 1:
            box = cv2.boxPoints(((cx, cy), (w, h), float(rng.uniform(-30, 30))))
            cv2.fillPoly(m, [np.round(box).astype(np.int32)], v)
        else:
            cv2.ellipse(m, (int(cx), int(cy)), (int(w / 2), int(h / 2) + 1), float(rng.uniform(0, 180)), 0, 360, v, -1)
    m += rng.normal(0, 0.08, m.shape).astype(np.float32)
    k = int(rng.choice([1, 3, 5]))
    m = cv2.GaussianBlur(m, (k, k), 0)
    return np.clip(m, 0, 1).astype(np.float32)


def main() -> None:
    out = Path(sys.argv[1])
    n = int(sys.argv[2]) if len(sys.argv) > 2 else 300
    rng = np.random.default_rng(int(sys.argv[3]) if len(sys.argv) > 3 else 1)
    (out / "geom").mkdir(parents=True, exist_ok=True)
    post = DBPostProcess(thresh=0.3, box_thresh=0.5, max_candidates=1000, unclip_ratio=1.6, score_mode="fast",
                         use_dilation=True)
    cases = []
    for i in range(n):
        m = make_map(rng)
        ph, pw = m.shape
        h, w = int(round(ph * rng.uniform(1.0, 3.0))), int(round(pw * rng.uniform(1.0, 3.0)))
        boxes, scores = post(m[None, None], (h, w))
        m.tofile(out / "geom" / f"{i:03d}.bin")
        cases.append({"i": i, "pw": pw, "ph": ph, "w": w, "h": h,
                      "boxes": np.asarray(boxes, np.float64).reshape(-1, 8).tolist(), "scores": [float(s) for s in scores]})
    (out / "geom.json").write_text(json.dumps({"cases": cases}), encoding="utf-8")
    print(n, "cases,", sum(len(c["boxes"]) for c in cases), "boxes")


def compare(out: Path) -> None:
    a = json.loads((out / "geom.json").read_text(encoding="utf-8"))["cases"]
    b = {c["i"]: c for c in json.loads((out / "geom_cs.json").read_text(encoding="utf-8"))["cases"]}
    nbox = same = 0
    worst = 0.0
    diffs = []
    for c in a:
        d = b[c["i"]]
        nbox += len(c["boxes"])
        if len(c["boxes"]) != len(d["boxes"]):
            diffs.append((c["i"], "개수", len(c["boxes"]), len(d["boxes"])))
            continue
        for k, (x, y) in enumerate(zip(c["boxes"], d["boxes"])):
            if x == y:
                same += 1
            else:
                diffs.append((c["i"], k, x, y))
            worst = max(worst, abs(c["scores"][k] - d["scores"][k]))
    lines = [f"상자 {nbox}개 중 같음 {same}, 다름·개수 다른 사례 {len(diffs)}, 점수 최대 차이 {worst:.2e}"]
    lines += [f"   {x}" for x in diffs[:10]]
    sys.stdout.buffer.write((chr(10).join(lines) + chr(10)).encode("utf-8"))


if __name__ == "__main__":
    if "--compare" in sys.argv:
        compare(Path(sys.argv[1]))
    else:
        main()
