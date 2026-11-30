"""서버 OCR(field.ConsoleReader)이 모델 셋에 넣는 입력·나온 출력을 그대로 파일로 남긴다(계획 0089 2단계 시험).

    python dump_server.py <출력 폴더> <사진> [사진 ...]

폴더/<사진 이름>/NNN_<모델>_in.bin, _out.bin(float32 그대로, 작은 끝) + manifest.json(모양·모델 이름)
+ result.json(서버 최종 읽기: 영역 글자·7세그먼트·최종 거리·시간). Unity 쪽이 같은 입력을 돌려 출력을 비교한다.
"""
import json
import sys
from pathlib import Path

import cv2
import numpy as np
import onnxruntime as ort

BACKEND = Path(__file__).resolve().parents[3] / "backend"
sys.path.insert(0, str(BACKEND))

calls: list = []
_orig_run = ort.InferenceSession.run


def _name(sess) -> str:
    p = str(getattr(sess, "_model_path", "") or "")
    low = p.lower()
    if "yolox" in low:
        return "yolox"
    if "det" in low:
        return "det"
    if "rec" in low:
        return "rec"
    return Path(p).stem or "unknown"


def run(self, output_names, input_feed, run_options=None):
    out = _orig_run(self, output_names, input_feed, run_options)
    calls.append((_name(self), {k: np.asarray(v) for k, v in input_feed.items()}, [np.asarray(o) for o in out],
                  str(getattr(self, "_model_path", ""))))
    return out


ort.InferenceSession.run = run

from app.console_ocr.field import ConsoleReader, decide  # noqa: E402
from app.console_ocr.pool import MODEL  # noqa: E402


def main() -> None:
    out_root = Path(sys.argv[1])
    reader = ConsoleReader(str(MODEL), threads=1)
    reader.warm_up()
    models = {}
    for img_path in sys.argv[2:]:
        calls.clear()
        img = cv2.imread(img_path)
        regs = reader.regions(img)
        read = decide(regs)
        d = out_root / Path(img_path).stem
        d.mkdir(parents=True, exist_ok=True)
        manifest = []
        for i, (name, ins, outs, path) in enumerate(calls):
            models[name] = path
            (iname, x), = ins.items()
            x.astype(np.float32).tofile(d / f"{i:03d}_{name}_in.bin")
            outs[0].astype(np.float32).tofile(d / f"{i:03d}_{name}_out.bin")
            manifest.append({"i": i, "model": name, "input": iname, "inShape": list(x.shape), "outShape": list(outs[0].shape)})
        (d / "manifest.json").write_text(json.dumps(manifest, indent=1), encoding="utf-8")
        result = {"regions": [{"rec": r.rec, "score": r.rec_score, "kind": r.kind, "seg": r.seg, "number": r.number}
                              for r in regs],
                  "read": {"status": read.status, "distance_m": read.distance_m, "duration_s": read.duration_s}
                  if hasattr(read, "status") else str(read)}
        (d / "result.json").write_text(json.dumps(result, ensure_ascii=False, indent=1, default=str), encoding="utf-8")
        print(img_path, len(calls), "calls", {n: sum(1 for c in calls if c[0] == n) for n in ("det", "rec", "yolox")},
              result["read"])
    (out_root / "models.json").write_text(json.dumps(models, indent=1), encoding="utf-8")


if __name__ == "__main__":
    main()
