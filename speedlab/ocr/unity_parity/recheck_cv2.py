"""서버 기준값을 다른 OpenCV 판으로 다시 읽어 같은지 본다(계획 0089 3단계, 리뷰 11/30).

C# 패키지는 노트북 .venv(cv2 5.1.0)로 뜬 기준값과 대조해 같음을 확인했는데, 운영 OCR 컨테이너는 cv2 5.0.0(aarch64)이다.
같은 BGR 픽셀(`dump_pipeline.py`가 남긴 raw/*.bgr)을 이 파이썬(예: requirements 그대로인 깨끗한 venv)으로 다시 읽어
최종 값·영역(상자·인식 글자·7세그먼트·숫자)이 기존 result.json과 같은지 센다. 같으면 C#도 그 판과 같다.

    <python> -I recheck_cv2.py <ref 폴더> [<ref 폴더> ...]
"""
import json
import sys
from pathlib import Path

import cv2
import numpy as np

BACKEND = Path(__file__).resolve().parents[3] / "backend"
sys.path.insert(0, str(BACKEND))

from app.console_ocr.field import ConsoleReader  # noqa: E402
from app.console_ocr.pool import MODEL  # noqa: E402


def regions(r) -> list:
    return [(np.asarray(g.box).round(3).tolist(), g.rec, g.seg, g.number, g.kind) for g in r.regions]


def main() -> None:
    sys.stdout.reconfigure(encoding="utf-8")
    import onnxruntime
    print("cv2", cv2.__version__, "onnxruntime", onnxruntime.__version__)
    reader = ConsoleReader(str(MODEL), threads=1)
    reader.warm_up()
    total = same_final = same_regions = 0
    diffs = []
    for ref in map(Path, sys.argv[1:]):
        want = json.loads((ref / "result.json").read_text(encoding="utf-8"))["photos"]
        for p in want:
            img = np.fromfile(ref / "raw" / f"{p['name']}.bgr", np.uint8).reshape(p["h"], p["w"], 3)
            r = reader.read(img)
            total += 1
            final = (r.status, r.distance_m, r.duration_s) == (p["status"], p["distance_m"], p["duration_s"])
            mine = regions(r)
            theirs = [(g["box"], g["rec"], g["seg"], g["number"], g["kind"]) for g in p["regions"]]
            reg = mine == theirs
            same_final += final
            same_regions += reg
            if not (final and reg):
                got = f"{r.status} {r.distance_m} {r.duration_s}"
                old = f"{p['status']} {p['distance_m']} {p['duration_s']}"
                diffs.append(f"{ref.name}/{p['name']}: 최종 {'같음' if final else got + ' vs ' + old}, "
                             f"영역 {'같음' if reg else str(len(mine)) + ' vs ' + str(len(theirs)) + '개'}")
    print(f"최종 상태·거리·시간 같음 {same_final}/{total}, 영역(상자·글자·7세그먼트·숫자·라벨) 같음 {same_regions}/{total}")
    for d in diffs[:20]:
        print("  ", d)


if __name__ == "__main__":
    main()
