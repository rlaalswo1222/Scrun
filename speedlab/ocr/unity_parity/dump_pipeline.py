"""서버 계기판 읽기 전체(앞뒤 처리 + 규칙)의 기준값을 만든다(계획 0089 3단계: C# 옮김과 비교).

    python -I dump_pipeline.py <출력 폴더> <합성 폴더> [--tensors 이름,이름]

사진: backend/tests/data/console_synth_sample.jpg + <합성 폴더>/*.jpg(console_synth.py) + 앱 크기(긴 변 2048로 키워 JPEG)
+ 노출만 다른 브래킷(앱 크기 사진을 어둡게·밝게). 사진마다 서버가 하는 그대로 cv2.imdecode(IMREAD_COLOR) → 그 BGR 픽셀을
raw/<이름>.bgr로 남기고(Unity가 같은 픽셀을 넣게), ConsoleReader.read 결과를 result.json에 적는다.
묶음은 서버 pool.read_job(같은 값 두 장이면 멈춤) → core.ocr.combine 그대로.
--tensors: 그 사진들의 모델 입력을 tensors/<이름>/NNN_<모델>_in.bin(float32)으로(앞 처리 비교용).
manifest.json은 Unity 쪽(JsonUtility)이 읽는 사진·묶음 목록.
"""
import json
import sys
import time
from pathlib import Path

import cv2
import numpy as np
import onnxruntime as ort

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT / "backend"))

SAMPLE = ROOT / "backend" / "tests" / "data" / "console_synth_sample.jpg"
APP_SIDE = 2048          # 앱이 보내는 사진 긴 변(계획 0081)
BRACKETS = 10            # 노출 브래킷 묶음 수(앱 크기 사진 앞에서부터)
MIXED = 5                # 서로 다른 계기판 세 장 묶음 수(값이 갈리는 경우)

calls: list = []
capture = {"on": False}
_orig_run = ort.InferenceSession.run


def _model(sess) -> str:
    low = str(getattr(sess, "_model_path", "") or "").lower()
    return "yolox" if "yolox" in low else "det" if "det" in low else "rec" if "rec" in low else "other"


def _run(self, output_names, input_feed, run_options=None):
    out = _orig_run(self, output_names, input_feed, run_options)
    if capture["on"]:
        (x,) = input_feed.values()
        calls.append((_model(self), np.asarray(x)))
    return out


ort.InferenceSession.run = _run

from app.console_ocr.field import ConsoleReader  # noqa: E402
from app.console_ocr.pool import MODEL, read_job  # noqa: E402
from app.core.ocr import BadPhoto, combine  # noqa: E402
from rapidocr.ch_ppocr_det import TextDetector  # noqa: E402

det_boxes: list = []
_orig_det = TextDetector.__call__


def _det(self, img):
    r = _orig_det(self, img)
    det_boxes.append({"inShape": list(img.shape[:2]),
                      "boxes": [] if r.boxes is None else np.asarray(r.boxes).round(3).tolist(),
                      "scores": [] if r.scores is None else [round(float(s), 6) for s in r.scores]})
    return r


TextDetector.__call__ = _det


def decode(data: bytes):
    """pool.serve의 decode와 같음(cv2.imdecode IMREAD_COLOR: EXIF 방향도 적용)."""
    try:
        return cv2.imdecode(np.frombuffer(data, np.uint8), cv2.IMREAD_COLOR)
    except cv2.error:
        return None


def make_photos(out: Path, synth: Path) -> tuple[list, list]:
    """(이름, JPEG 경로) 목록과 묶음 목록을 만든다. 앱 크기·브래킷 사진은 out/photos에 새로 쓴다."""
    pdir = out / "photos"
    pdir.mkdir(parents=True, exist_ok=True)
    photos = [("sample", SAMPLE)]
    synth_files = sorted(synth.glob("*.jpg"))
    photos += [(f"s{f.stem[-4:]}", f) for f in synth_files]
    app = []
    for name, f in [("sample", SAMPLE)] + [(f"s{f.stem[-4:]}", f) for f in synth_files]:
        img = cv2.imread(str(f))
        h, w = img.shape[:2]
        r = APP_SIDE / max(h, w)
        big = cv2.resize(img, (int(round(w * r)), int(round(h * r))), interpolation=cv2.INTER_CUBIC)
        p = pdir / f"a_{name}.jpg"
        cv2.imwrite(str(p), big, [cv2.IMWRITE_JPEG_QUALITY, 90])
        app.append((f"a_{name}", p))
    photos += app
    batches = [{"name": "sample_x2", "photos": ["sample", "sample"]}]   # 서버 시험(test_ocr_engine)과 같은 묶음
    for name, p in app[1:1 + BRACKETS]:
        img = cv2.imread(str(p))
        names = [name]
        for tag, alpha in (("lo", 0.6), ("hi", 1.4)):
            q = pdir / f"{name}_{tag}.jpg"
            cv2.imwrite(str(q), cv2.convertScaleAbs(img, alpha=alpha), [cv2.IMWRITE_JPEG_QUALITY, 90])
            photos.append((f"{name}_{tag}", q))
            names.append(f"{name}_{tag}")
        batches.append({"name": f"bracket_{name}", "photos": names})   # 앱처럼 0 EV 먼저
    for k in range(MIXED):
        names = [n for n, _ in photos[1 + 3 * k:4 + 3 * k]]
        batches.append({"name": f"mixed_{k}", "photos": names})
    return photos, batches


def main() -> None:
    out = Path(sys.argv[1])
    synth = Path(sys.argv[2])
    want_tensors = set()
    if "--tensors" in sys.argv:
        want_tensors = set(sys.argv[sys.argv.index("--tensors") + 1].split(","))
    (out / "raw").mkdir(parents=True, exist_ok=True)
    photos, batches = make_photos(out, synth)
    reader = ConsoleReader(str(MODEL), threads=1)   # 서버 프로세스와 같은 1스레드(ReaderPool threads=1)
    reader.warm_up()
    res_photos, man_photos, data = [], [], {}
    for name, path in photos:
        raw = Path(path).read_bytes()
        data[name] = raw
        img = decode(raw)
        h, w = img.shape[:2]
        (out / "raw" / f"{name}.bgr").write_bytes(np.ascontiguousarray(img).tobytes())
        det_boxes.clear()
        calls.clear()
        capture["on"] = name in want_tensors
        ocr_out = {}
        orig_ocr = reader.ocr

        def spy(x, _o=orig_ocr):
            r = _o(x)
            ocr_out.update({"boxes": [] if r.boxes is None else np.asarray(r.boxes).round(3).tolist(),
                            "txts": list(r.txts or []), "scores": [float(s) for s in (r.scores or [])]})
            return r
        reader.ocr = spy
        t0 = time.perf_counter()
        r = reader.read(img)
        sec = time.perf_counter() - t0
        reader.ocr = orig_ocr
        capture["on"] = False
        if calls:
            td = out / "tensors" / name
            td.mkdir(parents=True, exist_ok=True)
            man = []
            for i, (model, x) in enumerate(calls):
                x.astype(np.float32).tofile(td / f"{i:03d}_{model}_in.bin")
                man.append({"i": i, "model": model, "shape": list(x.shape)})
            (td / "manifest.json").write_text(json.dumps(man), encoding="utf-8")
        regions = [{"box": np.asarray(g.box).round(3).tolist(), "rec": g.rec, "score": g.rec_score, "kind": g.kind,
                    "seg": g.seg, "number": g.number, "cands": g.cands, "name": g.name, "how": g.how, "agree": g.agree}
                   for g in r.regions]
        res_photos.append({"name": name, "w": w, "h": h, "status": r.status, "distance_m": r.distance_m,
                           "duration_s": r.duration_s, "why": r.why, "seconds": round(sec, 3), "det": det_boxes[:1],
                           "ocr": ocr_out, "regions": regions})
        man_photos.append({"name": name, "jpg": str(Path(path).resolve()), "raw": f"raw/{name}.bgr", "w": w, "h": h})
        print(name, f"{w}x{h}", r.status, r.distance_m, r.duration_s, f"{sec:.2f}s", flush=True)
    res_batches = []
    for b in batches:
        job = [data[n] for n in b["photos"]]
        per = read_job(job, decode, reader, log_line=lambda m: None)
        try:
            c = combine(per)
            status, d, t = c.status.value, c.distance_m, c.duration_s
        except BadPhoto:
            status, d, t = "BAD_PHOTO", None, None
        res_batches.append({"name": b["name"], "photos": b["photos"], "readCount": len(per),
                            "perPhoto": [list(p) if p else None for p in per],
                            "status": status, "distance_m": d, "duration_s": t})
        print(b["name"], len(per), status, d, t, flush=True)
    (out / "result.json").write_text(json.dumps({"photos": res_photos, "batches": res_batches}, ensure_ascii=False,
                                                indent=1), encoding="utf-8")
    (out / "manifest.json").write_text(json.dumps({"photos": man_photos, "batches": batches}, ensure_ascii=False,
                                                  indent=1), encoding="utf-8")


if __name__ == "__main__":
    main()
