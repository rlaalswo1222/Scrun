"""개발 빌드 속도 연속 기록(계획 0090) 분석: 러닝머신 속도 계단 vs 앱 값이 "바뀌는 동안" 어떻게 따라가나.

꺼내기(맥, 개발 빌드 아이폰): 앱이 Documents/run-log/speed-<UTC 시각>_<기록 ID 앞 8자>.csv로 남김
    xcrun devicectl list devices                                   # UDID
    xcrun devicectl device copy from --device <UDID> --domain-type appDataContainer --domain-identifier com.scrun.app \\
        --source Documents/run-log --destination data/runs/<날짜>-trace/
  data/runs/<날짜>-trace/note.md에 사람·키·몸무게·신발·러닝머신 기종·폰 위치·속도 순서·누가 표시를 눌렀는지

실험: 옆 사람이 러닝머신 속도 버튼을 누르는 순간 앱 달리기 화면 개발 상자의 "표시" 버튼을 누름(mark 줄).
    표시 수 = 속도 수 + 1이면 마지막 표시가 끝(러닝머신을 멈춘 순간, 추천), = 속도 수면 표시 i = speeds[i] 시작,
    = 속도 수 − 1이면 첫 속도는 기록 시작부터. 끝 표시가 없으면 --length(구간 길이 초)로 마지막 구간을 자름
    (안 그러면 러닝머신을 멈춘 뒤 걷는 시간까지 마지막 속도 구간에 섞임)

    python speed_trace.py <csv> --speeds 8,10,7 [--length 180] [--settle 20] [--out 그림.png]

숫자(방식별: 보여 준 값·기본·섞기·고치기·폰만):
- 안정 구간: 바뀐 뒤 settle초를 뺀 구간에서 평균(앱 − 러닝머신) = 치우침, 평균 |오차|
- 바뀌는 동안: 바뀐 뒤 settle초 동안 |앱 − 새 속도| 평균. 러닝머신 벨트 자체가 새 속도까지 가는 시간(기종마다 몇 초)도
  여기에 들어감 → "앱 지연"이 아니라 "표시 순간부터 새 속도 기준" 오차라고 적을 것
- 90% 닿는 시간: 표시부터 앱 값이 앞 속도 + 0.9 × 차이를 처음 넘는 때(벨트 가속 시간 포함, 줄 간격 0.5초)
일시정지 줄(paused=1)·걸음 없는 줄(gait=None)·표시 줄 자체는 뺀다. 결과는 표로 찍고, 결론은 docs/speed/README.md에.
같은 CSV 끝의 배터리·발열·fps·밝기 칸(계획 0111)은 device_trace.py로.
"""
import argparse
import csv
import math
import sys
from pathlib import Path

# 방식 → (CSV 열, 그림 이름, 선 모양). 열 이름은 앱 SpeedTraceLog.Header와 약속
COLS = {"shown": ("shown_kmh", "앱(보여 준 값)", "-"), "base": ("base_kmh", "기본", (0, (1, 1))),
        "blend": ("blend_kmh", "섞기", ":"), "fix": ("fix_kmh", "고치기", "-."), "phone": ("phone_kmh", "폰만", "--")}


def load(path: Path) -> list[dict]:
    with path.open(encoding="utf-8") as f:
        rows = list(csv.DictReader(f))
    for r in rows:
        r["t"] = float(r["wall_sec"])
        for k, (c, _, _) in COLS.items():
            v = r.get(c, "")
            r[k] = float(v) if v not in ("", None) else math.nan
    return rows


def segments(rows: list[dict], speeds: list[float], length: float | None = None) -> list[tuple[float, float, float]]:
    """(시작 초, 끝 초, 러닝머신 속도)."""
    marks = [r["t"] for r in rows if r.get("mark")]
    end = rows[-1]["t"]
    n = len(speeds)
    if len(marks) == n + 1:
        starts, end = marks[:-1], marks[-1]
    elif len(marks) == n:
        starts = marks
    elif len(marks) == n - 1:
        starts = [rows[0]["t"]] + marks
    else:
        sys.exit(f"표시 {len(marks)}개, 속도 {n}개: 표시는 속도 수 + 1(끝 포함)·속도 수·속도 수 − 1 중 하나여야 함")
    bounds = starts[1:] + [end]
    if length is not None:
        bounds = [min(b, s + length) for s, b in zip(starts, bounds)]
    return list(zip(starts, bounds, speeds))


def mean(xs):
    xs = [x for x in xs if not math.isnan(x)]
    return sum(xs) / len(xs) if xs else math.nan


def analyse(rows, segs, settle: float):
    live = [r for r in rows if r.get("paused") != "1" and not r.get("mark") and r.get("gait") != "None"]
    out = []
    prev_v = None
    for start, end, v in segs:
        seg = [r for r in live if start <= r["t"] < end]
        row = {"from": prev_v, "to": v, "start": start, "len": end - start}
        for k in COLS:
            stable = [r[k] - v for r in seg if r["t"] >= start + settle]
            moving = [abs(r[k] - v) for r in seg if r["t"] < start + settle]
            row[f"{k}_bias"] = mean(stable)
            row[f"{k}_mae"] = mean([abs(x) for x in stable])
            row[f"{k}_move_mae"] = mean(moving)
            reach = math.nan
            if prev_v is not None and prev_v != v:
                target = prev_v + 0.9 * (v - prev_v)
                up = v > prev_v
                for r in seg:
                    x = r[k]
                    if not math.isnan(x) and (x >= target if up else x <= target):
                        reach = r["t"] - start
                        break
            row[f"{k}_t90"] = reach
        out.append(row)
        prev_v = v
    return out


def plot(rows, segs, out: Path):
    import matplotlib
    matplotlib.use("Agg")
    import matplotlib.pyplot as plt
    from matplotlib import font_manager
    have = {f.name for f in font_manager.fontManager.ttflist}
    plt.rcParams["font.family"] = [f for f in ("Malgun Gothic", "AppleGothic", "AppleSDGothicNeo") if f in have] or ["sans-serif"]
    plt.rcParams["axes.unicode_minus"] = False
    fig, ax = plt.subplots(figsize=(11, 4.5))
    xs = [r["t"] for r in rows]
    step_t, step_v = [], []
    for s, e, v in segs:
        step_t += [s, e]
        step_v += [v, v]
    ax.plot(step_t, step_v, color="black", lw=2, label="러닝머신")
    for k, (_, name, style) in COLS.items():
        ys = [r[k] for r in rows]
        if any(not math.isnan(y) for y in ys):
            ax.plot(xs, ys, linestyle=style, lw=1.4 if k == "shown" else 0.9, label=name)
    for r in rows:
        if r.get("mark"):
            ax.axvline(r["t"], color="gray", lw=0.6)
    ax.set_xlabel("기록 시작 뒤 초")
    ax.set_ylabel("km/h")
    ax.legend(loc="lower right")
    ax.grid(alpha=0.3)
    fig.tight_layout()
    fig.savefig(out, dpi=150)
    print("그림:", out)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("csv", type=Path)
    ap.add_argument("--speeds", required=True, help="러닝머신 속도 순서, 예: 8,10,7")
    ap.add_argument("--settle", type=float, default=20.0, help="바뀐 뒤 '바뀌는 동안'으로 볼 초")
    ap.add_argument("--length", type=float, help="구간 길이 초(끝 표시가 없을 때 마지막 구간 자르기, 예: 180)")
    ap.add_argument("--out", type=Path, help="그림 PNG(없으면 csv 옆에)")
    a = ap.parse_args()
    rows = load(a.csv)
    if not rows:
        sys.exit("줄이 없음")
    segs = segments(rows, [float(x) for x in a.speeds.split(",")], a.length)
    res = analyse(rows, segs, a.settle)
    f = lambda x, d=2: "-" if x is None or (isinstance(x, float) and math.isnan(x)) else f"{x:.{d}f}"
    print(f"{'구간':>10} {'길이s':>6} | " + " | ".join(f"{k:>5} 치우침 |오차| 이동|오차| 90%s" for k in COLS))
    for r in res:
        head = f"{f(r['from'], 1)}→{f(r['to'], 1):>4} {r['len']:6.0f} | "
        print(head + " | ".join(f"{f(r[k + '_bias']):>11} {f(r[k + '_mae']):>6} {f(r[k + '_move_mae']):>8} {f(r[k + '_t90'], 1):>4}"
                                for k in COLS))
    plot(rows, segs, a.out or a.csv.with_suffix(".png"))


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
