"""서버 기준값(dump_pipeline.py)과 C# ConsoleReader 결과(ParityRunner)를 비교한다(계획 0089 3단계).

    python -I compare_pipeline.py <dump 폴더> [backend=CPU] [> 결과.txt]

(1) 같은 BGR 픽셀: 사진마다 최종 상태·거리·시간(통과 기준), 글자 영역(상자·인식 글자·점수), 영역별 7세그먼트·숫자
(2) Unity가 JPEG을 직접 디코드(Texture2D.LoadImage): 최종 값이 달라진 사진 수(참고)
(3) 묶음(read_job + combine) 결과, (4) -tensors로 남긴 모델 입력 차이, (5) 시간(참고)
"""
import json
import statistics
import sys
from pathlib import Path

import numpy as np


def final(p):
    return p["status"], p["distance_m"], p["duration_s"]


def main() -> None:
    ref = Path(sys.argv[1])
    backend = sys.argv[2] if len(sys.argv) > 2 else "CPU"
    srv = json.loads((ref / "result.json").read_text(encoding="utf-8"))
    cs = json.loads((ref / f"unity_result_{backend}.json").read_text(encoding="utf-8"))
    sp = {p["name"]: p for p in srv["photos"]}
    cp = {p["name"]: p for p in cs["photos"]}
    names = [p["name"] for p in srv["photos"]]

    same_final, diff_final = 0, []
    box_diff, txt_diff, score_maxd, line_count_diff = [], [], 0.0, []
    reg_rec, reg_seg, reg_num, reg_name, reg_count = [], [], [], [], []
    n_regions = 0
    for n in names:
        s, c = sp[n], cp.get(n)
        if c is None:
            diff_final.append((n, final(s), "없음"))
            continue
        if final(s) == final(c):
            same_final += 1
        else:
            diff_final.append((n, final(s), final(c), s["why"], c["why"]))
        so, co = s["ocr"], c["ocr"]
        if len(so.get("txts", [])) != len(co["txts"]):
            line_count_diff.append((n, len(so.get("txts", [])), len(co["txts"])))
        else:
            for i, (bt, ct) in enumerate(zip(so["txts"], co["txts"])):
                sb = np.asarray(so["boxes"][i], np.float64).reshape(-1)
                cb = np.asarray(co["boxes"][i], np.float64).reshape(-1)
                d = float(np.abs(sb - cb).max())
                if d > 1e-3:
                    box_diff.append((n, i, d))
                if bt != ct:
                    txt_diff.append((n, i, bt, ct, so["scores"][i], co["scores"][i]))
                score_maxd = max(score_maxd, abs(so["scores"][i] - co["scores"][i]))
        sr, cr = s["regions"], c["regions"]
        n_regions += len(sr)
        if len(sr) != len(cr):
            reg_count.append((n, len(sr), len(cr)))
            continue
        for i, (a, b) in enumerate(zip(sr, cr)):
            if a["rec"] != b["rec"]:
                reg_rec.append((n, i, a["rec"], b["rec"]))
            if (a["seg"] or "") != (b["seg"] or ""):
                reg_seg.append((n, i, a["seg"], b["seg"], a["rec"]))
            if a["number"] != b["number"] or list(a["cands"]) != list(b["cands"]):
                reg_num.append((n, i, a["cands"], b["cands"]))
            if a["name"] != b["name"] or a["how"] != b["how"] or a["kind"] != b["kind"]:
                reg_name.append((n, i, (a["kind"], a["name"], a["how"]), (b["kind"], b["name"], b["how"])))

    out = []
    w = out.append
    w(f"backend={cs['backend']} 모델 올리기 {cs['loadSeconds']:.2f}초")
    w(f"(1) 같은 BGR 픽셀: 최종 상태·거리·시간 같음 {same_final}/{len(names)}장"
      f" (서버 READ {sum(sp[n]['status'] == 'READ' for n in names)}장)")
    for d in diff_final:
        w(f"    다름 {d}")
    w(f"    글자 영역(RapidOCR 출력) 개수 다른 사진 {len(line_count_diff)}장 {line_count_diff[:5]}")
    w(f"    상자 좌표 다른 영역 {len(box_diff)}개 {box_diff[:5]}")
    w(f"    인식 글자 다른 영역 {len(txt_diff)}개 {txt_diff[:10]}")
    w(f"    인식 점수 최대 차이 {score_maxd:.5f}")
    w(f"    field 영역(합친 뒤) {n_regions}개: 개수 다른 사진 {len(reg_count)} {reg_count[:5]}, rec 다름 {len(reg_rec)} {reg_rec[:5]},"
      f" 7세그먼트 다름 {len(reg_seg)} {reg_seg[:10]}, 숫자 후보 다름 {len(reg_num)} {reg_num[:5]},"
      f" 라벨·짝 다름 {len(reg_name)} {reg_name[:5]}")

    jp = [(n, cp[n]["unityJpeg"]) for n in names if n in cp and "unityJpeg" in cp[n]]
    if jp:
        changed = [(n, final(sp[n]), final(u), round(u["meanAbsDiff"], 3)) for n, u in jp if final(sp[n]) != final(u)]
        mads = [u["meanAbsDiff"] for _, u in jp if u["meanAbsDiff"] >= 0]
        w(f"(2) Unity JPEG 디코드: 최종 값 다른 사진 {len(changed)}/{len(jp)}장, 픽셀 평균 절대 차이 중앙값"
          f" {statistics.median(mads):.3f}(최대 {max(mads):.3f}, 0–255)")
        for c in changed:
            w(f"    {c}")

    sb = {b["name"]: b for b in srv["batches"]}
    same_b = 0
    w("(3) 묶음")
    for b in cs["batches"]:
        s = sb[b["name"]]
        ok = (s["status"], s["distance_m"], s["duration_s"], s["readCount"]) == \
             (b["status"], b["distance_m"], b["duration_s"], b["readCount"])
        same_b += ok
        if not ok:
            w(f"    다름 {b['name']}: 서버 {s['status']} {s['distance_m']} {s['duration_s']} {s['readCount']}장"
              f" / C# {b['status']} {b['distance_m']} {b['duration_s']} {b['readCount']}장")
    w(f"    같음 {same_b}/{len(cs['batches'])}묶음(상태·거리·시간·읽은 장 수)")

    tdir, cdir = ref / "tensors", ref / "tensors_cs"
    if tdir.exists() and cdir.exists():
        w("(4) 모델 입력(서버 vs C#)")
        for d in sorted(tdir.iterdir()):
            man = json.loads((d / "manifest.json").read_text(encoding="utf-8"))
            cshapes = {}
            if (cdir / d.name / "shapes.txt").exists():
                for line in (cdir / d.name / "shapes.txt").read_text().split("\n"):
                    if line:
                        i, m, sh = line.split()
                        cshapes[int(i)] = (m, [int(x) for x in sh.split(",")])
            rows = []
            for e in man:
                i, m = e["i"], e["model"]
                cf = cdir / d.name / f"{i:03d}_{m}_in.bin"
                if i not in cshapes or cshapes[i][0] != m or not cf.exists():
                    rows.append(f"{i:03d} {m} C# 없음/순서 다름({cshapes.get(i)})")
                    continue
                if cshapes[i][1] != e["shape"]:
                    rows.append(f"{i:03d} {m} 모양 다름 서버 {e['shape']} C# {cshapes[i][1]}")
                    continue
                a = np.fromfile(d / f"{i:03d}_{m}_in.bin", np.float32)
                b = np.fromfile(cf, np.float32)
                diff = np.abs(a - b)
                rows.append(f"{i:03d} {m} {e['shape']} 최대 차이 {diff.max():.4g}, 다른 값 {(diff > 1e-6).sum()}/{a.size}")
            w(f"  {d.name}: 서버 {len(man)}번, C# {len(cshapes)}번")
            for r in rows:
                w("    " + r)

    w("(5) 시간(이 노트북, 참고값)")
    c_sec = [cp[n]["seconds"] for n in names if n in cp]
    s_sec = [sp[n]["seconds"] for n in names]
    w(f"    사진 한 장: C# 중앙값 {statistics.median(c_sec):.2f}초(최대 {max(c_sec):.2f}), 서버(onnxruntime 1스레드) 중앙값 {statistics.median(s_sec):.2f}초")
    for key in ("detSeconds", "recSeconds", "segSeconds"):
        w(f"      C# {key} 중앙값 {statistics.median(cp[n][key] for n in names if n in cp):.3f}초")
    br = [b for b in cs["batches"] if b["name"].startswith("bracket_")]
    if br:
        w(f"    브래킷 세 장 묶음(같은 값 두 장이면 멈춤): C# 중앙값 {statistics.median(b['seconds'] for b in br):.2f}초"
          f"(읽은 장 수 {[b['readCount'] for b in br]})")
    text = "\n".join(out)
    sys.stdout.buffer.write((text + "\n").encode("utf-8"))


if __name__ == "__main__":
    main()
