"""1시간 달리기 폰 상태 분석(계획 0111, 발표 T6): 속도 기록 CSV의 battery·charging·thermal·fps·brightness 칸.

CSV는 속도 분석과 같은 파일(개발 빌드 아이폰 Documents/run-log/speed-*.csv). 꺼내는 명령은 speed_trace.py 맨 위.
측정 조건(밝기·저전력 모드·배터리 성능 상태·와이파이/LTE·같이 달린 사람 수)은 같은 폴더 note.md에.

    python speed_trace.py ... 와 따로:  python device_trace.py <csv> [--expect 60] [--out 그림.png]

숫자:
- 배터리: 첫·끝 값, 시간당 소모(%/시간, 충전 중 줄은 뺌. 첫·끝 차 ÷ 시간과 직선 맞춤 기울기 둘 다).
  iOS 앱이 읽는 값은 5% 단위로 끊긴다고 알려져 있음(가설) → 값이 바뀐 순간 목록도 찍음. 발표 표 숫자는
  상태 표시줄 %(1% 단위)와 설정 → 배터리 앱별 사용량을 쓰고, 이 결과는 모양 확인용
- 발열: 단계(0 보통·1 조금·2 뜨거움·3 매우 뜨거움)별 처음 오른 때와 머문 시간
- fps: 전체 평균·하위 5%, 5분 구간별 평균·하위 5%, 25 미만 줄 수(앱은 30 fps 목표)
- 끊김: 줄 사이가 2초 넘게 빈 곳(백그라운드·멈춤), 기록 길이가 --expect분보다 짧으면 "일찍 끝남"(앱 종료 의심)
- 밝기: 최소·최대(측정 중 바뀌었으면 경고)
- 화면을 덜 그린 때: 일시정지 시간, 같은 폴더 measure-events.csv(계획 0039)의 발열·배터리 경고(I-12)·측정 끊김(D-15).
  이 창이 뜨면 맵이 흐려지며 맵 카메라가 꺼져서, 그 뒤 fps·배터리는 실제 달리기보다 가볍게 재짐 → 그림에 세로선으로 표시
"""
import argparse
import csv
import math
import sys
from pathlib import Path

THERMAL = ["보통", "조금 따뜻", "뜨거움", "매우 뜨거움"]   # iOS ProcessInfo.ThermalState 0–3
GAP_SEC = 2.0
FPS_LOW = 25.0


def num(v):
    return float(v) if v not in ("", None) else math.nan


def load(path: Path) -> list[dict]:
    with path.open(encoding="utf-8") as f:
        rows = list(csv.DictReader(f))
    if rows and "battery" not in rows[0]:
        sys.exit("battery 칸이 없음: 계획 0111 전 빌드의 기록")
    out = []
    for r in rows:
        out.append({
            "t": float(r["wall_sec"]), "run": float(r["run_sec"]), "paused": r["paused"] == "1", "mark": bool(r.get("mark")),
            "battery": num(r["battery"]), "charging": r["charging"] == "1",
            "thermal": int(r["thermal"]) if r["thermal"] != "" else None,
            "fps": num(r["fps"]), "brightness": num(r["brightness"]),
        })
    return out


def pct(xs, q):
    xs = sorted(x for x in xs if not math.isnan(x))
    if not xs:
        return math.nan
    i = (len(xs) - 1) * q
    lo, hi = math.floor(i), math.ceil(i)
    return xs[lo] + (xs[hi] - xs[lo]) * (i - lo)


def mean(xs):
    xs = [x for x in xs if not math.isnan(x)]
    return sum(xs) / len(xs) if xs else math.nan


def battery(rows):
    pts = [(r["t"], r["battery"] * 100) for r in rows if not math.isnan(r["battery"]) and not r["charging"]]
    res = {"charging_rows": sum(r["charging"] for r in rows), "steps": []}
    if len(pts) < 2:
        return res
    (t0, b0), (t1, b1) = pts[0], pts[-1]
    hours = (t1 - t0) / 3600
    res.update(start=b0, end=b1, hours=hours, per_hour=(b0 - b1) / hours if hours > 0 else math.nan)
    n = len(pts)
    mt, mb = sum(t for t, _ in pts) / n, sum(b for _, b in pts) / n
    var = sum((t - mt) ** 2 for t, _ in pts)
    res["fit_per_hour"] = -sum((t - mt) * (b - mb) for t, b in pts) / var * 3600 if var > 0 else math.nan
    prev = b0
    for t, b in pts:
        if b != prev:
            res["steps"].append((t, prev, b))
            prev = b
    return res


def thermal(rows):
    first, dwell = {}, {}
    for a, b in zip(rows, rows[1:]):
        lv = a["thermal"]
        if lv is None:
            continue
        first.setdefault(lv, a["t"])
        dt = b["t"] - a["t"]
        dwell[lv] = dwell.get(lv, 0.0) + (dt if dt <= GAP_SEC else 0.0)   # 빈 곳은 그 단계로 세지 않음
    if rows and rows[-1]["thermal"] is not None:
        first.setdefault(rows[-1]["thermal"], rows[-1]["t"])
    return first, dwell


def fps_bins(rows, bin_sec=300):
    live = [r for r in rows if not r["mark"] and not math.isnan(r["fps"])]
    bins = {}
    for r in live:
        bins.setdefault(int(r["t"] // bin_sec), []).append(r["fps"])
    return live, [(k * bin_sec, mean(v), pct(v, 0.05)) for k, v in sorted(bins.items())]


def gaps(rows):
    return [(a["t"], b["t"] - a["t"]) for a, b in zip(rows, rows[1:]) if b["t"] - a["t"] > GAP_SEC]


def events(trace: Path, rows, path: Path | None):
    """measure-events.csv에서 이 달리기 줄만 → (기록 시작 뒤 초, 종류, 내용). 달린 시간(run_sec)을 이 CSV의 wall_sec로 옮김."""
    path = path or trace.with_name("measure-events.csv")
    if not path.exists():
        return None
    run_id = trace.stem.split("_", 1)[1] if "_" in trace.stem else ""   # speed-<시각>_<기록 ID 앞 8자>
    out = []
    with path.open(encoding="utf-8") as f:
        for e in csv.DictReader(f):
            if not run_id or not e["run"].startswith(run_id):
                continue
            sec = float(e["run_sec"])
            at = next((r["t"] for r in rows if r["run"] >= sec), rows[-1]["t"])
            out.append((at, e["kind"], e["detail"]))
    return out


def mmss(t):
    return f"{int(t // 60)}:{int(t % 60):02d}"


def plot(rows, evs, out: Path):
    import matplotlib
    matplotlib.use("Agg")
    import matplotlib.pyplot as plt
    from matplotlib import font_manager
    have = {f.name for f in font_manager.fontManager.ttflist}
    plt.rcParams["font.family"] = [f for f in ("Malgun Gothic", "AppleGothic", "AppleSDGothicNeo") if f in have] or ["sans-serif"]
    plt.rcParams["axes.unicode_minus"] = False
    fig, axes = plt.subplots(3, 1, figsize=(11, 7), sharex=True)
    m = [r["t"] / 60 for r in rows]
    axes[0].plot(m, [r["battery"] * 100 for r in rows], drawstyle="steps-post")
    axes[0].set_ylabel("배터리 %")
    axes[1].plot(m, [r["thermal"] if r["thermal"] is not None else math.nan for r in rows], drawstyle="steps-post")
    axes[1].set_yticks(range(4), THERMAL)
    axes[1].set_ylim(-0.3, 3.3)
    axes[1].set_ylabel("발열")
    live = [r for r in rows if not r["mark"]]
    axes[2].plot([r["t"] / 60 for r in live], [r["fps"] for r in live], lw=0.6)
    axes[2].axhline(30, color="gray", lw=0.6, ls="--")
    axes[2].set_ylabel("fps")
    axes[2].set_xlabel("기록 시작 뒤 분")
    for ax in axes:
        ax.grid(alpha=0.3)
        for at, kind, _ in evs or []:
            if kind in ("발열배터리", "측정끊김"):
                ax.axvline(at / 60, color="red", lw=0.8, ls=":")
    fig.tight_layout()
    fig.savefig(out, dpi=150)
    print("그림:", out)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("csv", type=Path)
    ap.add_argument("--expect", type=float, help="계획한 달리기 길이(분). 기록이 이보다 짧으면 일찍 끝남으로 알림")
    ap.add_argument("--out", type=Path, help="그림 PNG(없으면 csv 옆에 _device.png)")
    ap.add_argument("--events", type=Path, help="measure-events.csv(없으면 csv와 같은 폴더)")
    a = ap.parse_args()
    rows = load(a.csv)
    if not rows:
        sys.exit("줄이 없음")
    f = lambda x, d=1: "-" if x is None or (isinstance(x, float) and math.isnan(x)) else f"{x:.{d}f}"
    length = rows[-1]["t"] - rows[0]["t"]
    print(f"기록 길이 {mmss(length)} ({len(rows)}줄)")
    if a.expect and length < a.expect * 60 - 30:
        print(f"  ! 계획 {a.expect:.0f}분보다 짧게 끝남 → 앱 종료 의심, 다른 speed-*.csv가 이어지는지 확인")

    b = battery(rows)
    print("\n[배터리]")
    if "start" in b:
        print(f"  {f(b['start'], 0)}% → {f(b['end'], 0)}%, {f(b['hours'] * 60, 0)}분")
        print(f"  시간당 소모: 첫·끝 차 {f(b['per_hour'])}%/시간, 직선 맞춤 {f(b['fit_per_hour'])}%/시간")
        for t, p, n in b["steps"]:
            print(f"    {mmss(t)}  {p:.0f}% → {n:.0f}%")
    else:
        print("  값 없음(못 읽었거나 내내 충전 중)")
    if b["charging_rows"]:
        print(f"  ! 충전 중 줄 {b['charging_rows']}개(계산에서 뺌): 충전기를 뽑고 쟀는지 확인")

    first, dwell = thermal(rows)
    print("\n[발열]")
    if not first:
        print("  값 없음")
    for lv in sorted(first):
        print(f"  {lv} {THERMAL[lv]:<6} 처음 {mmss(first[lv])}, 머문 시간 {mmss(dwell.get(lv, 0))}")

    live, bins = fps_bins(rows)
    print("\n[fps]")
    fs = [r["fps"] for r in live]
    print(f"  전체 평균 {f(mean(fs))}, 하위 5% {f(pct(fs, 0.05))}, {FPS_LOW:.0f} 미만 {sum(x < FPS_LOW for x in fs)}줄 / {len(fs)}줄")
    for start, avg, p5 in bins:
        print(f"    {mmss(start):>6}부터 5분: 평균 {f(avg)}, 하위 5% {f(p5)}")

    g = gaps(rows)
    print("\n[끊김]")
    print("  없음" if not g else "\n".join(f"  {mmss(t)}에서 {d:.1f}초 비어 있음" for t, d in g))

    br = [r["brightness"] for r in rows if not math.isnan(r["brightness"])]
    print("\n[밝기]")
    if br:
        lo, hi = min(br), max(br)
        print(f"  {lo:.2f}–{hi:.2f}" + ("  ! 측정 중 밝기가 바뀜(자동 밝기가 켜져 있었는지 확인)" if hi - lo > 0.02 else ""))
    else:
        print("  값 없음")

    print("\n[화면을 덜 그린 때]")
    paused = sum(min(b["t"] - x["t"], GAP_SEC) for x, b in zip(rows, rows[1:]) if x["paused"])
    print(f"  일시정지 {mmss(paused)}")
    evs = events(a.csv, rows, a.events)
    if evs is None:
        print("  measure-events.csv 없음(경고 창이 한 번도 안 떴으면 앱이 안 만듦, 계획 0034)")
    else:
        for at, kind, detail in evs:
            print(f"  {mmss(at)} {kind} {detail}")
        if any(k == "발열배터리" for _, k, _ in evs):
            print("  ! 발열·배터리 경고(I-12)가 떴음: 창이 떠 있는 동안 맵을 안 그려 fps·배터리가 가볍게 재짐(그림 빨간 점선)")

    plot(rows, evs, a.out or a.csv.with_name(a.csv.stem + "_device.png"))


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
