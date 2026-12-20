# speedlab: 속도 분석 Python 코드

러닝머신 속도 추정을 분석하는 Python 코드. 지금 실험(SpeedLab 앱·아이폰 실시간 계산)의 결론과 실측값은 [docs/speed/README.md](../docs/speed/README.md)에 있다.

| 파일·폴더 | 내용 |
|---|---|
| `fusion_live.py` | 실시간 속도 계산. 아이폰 `SpeedEstimator.swift`와 한 쌍이라 바꾸면 둘 다 바꾼다 |
| `api.py`, `live.py` | 실험 서버(`server.py`)에 붙는 속도 기록 API·실시간 분석(기록은 `data/runs/<id>/`) |
| `exp/` | 실험별 분석 스크립트(에어팟 공중 시간·보정 설계·융합 등) |
| `golden/` | 다시 돌려 볼 기준 기록·모델 |
| `ocr/` | 계기판 숫자 읽기 실험([ocr/README.md](ocr/README.md)) |
| `loaders.py`, `dsp.py`, `models.py`, `camera.py` | 아래 옛 phyphox 도구가 쓰는 코드 |

## 옛 속도 실험 도구 (phyphox, analyze.py)

> 처음 검증할 때 쓰던 도구다. 지금은 SpeedLab 앱으로 실험한다. 기록을 남기려고 README에서 이 파일로 옮겼다(12/06).

거치대에 올린 폰의 진동(phyphox)과 전면 카메라 영상만으로 러닝머신 속도를 얼마나 정확히 맞힐 수 있는지 처음 검증하던 도구.
`속도 = 케이던스 × 보폭`에서 보폭을 정하는 네 가지 방식을 비교한다.

| 모델 | 방식 |
|---|---|
| `height_only` | 키로만 보폭 추정 (보정 없음) |
| `single_point` | 한 가지 속도(10km/h)로 보정한 보폭을 모든 속도에 사용 |
| `multi_cadence` | 여러 속도로 보정: 보폭 = a + b × 케이던스 |
| `multi_features` | 여러 속도로 보정 + 진폭·충격 보조지표 (릿지 회귀) |

명령은 모두 저장소 루트에서 `.venv\Scripts\python`으로 실행한다.

### 1. 기록하기

1. S22에 **phyphox** 설치 → "가속도 (g 포함)" 실험 선택
2. 폰을 러닝머신 거치대에 올리고 기록 시작
3. 8 → 9 → 10 → 11 → 12 km/h를 60초씩 (보정용), 이어서 9.5 → 11.5 km/h를 60초씩 (평가용)
4. 속도를 바꾼 시각을 기록지에 적는다 (phyphox 화면의 경과 시간 기준)
5. 기록 정지 → 내보내기 → **CSV (Comma, decimal point)** → zip 파일을 노트북 `data/`에 복사
6. `data/segments_template.csv`를 복사해서 실제 시각으로 고친다

카메라도 볼 거라면 팀원 폰(또는 S22를 다른 기록 때)으로 전면에서 상반신을 촬영한다.
걸음 수 정답이 필요하면 영상에서 30초 동안 걸음 수를 세서 ×2 한 값을 `true_cadence_spm`에 적는다.

### 2. 분석하기

```powershell
# 시간에 따른 걸음 수 그래프: 구간 시각을 확인하거나 고칠 때
.venv\Scripts\python analyze.py timeline data\run1.zip data\run1_segments.csv

# 보정 방식별 속도 오차 비교 (키 cm)
.venv\Scripts\python analyze.py evaluate data\run1.zip data\run1_segments.csv --height 175

# 에어팟처럼 샘플링이 낮은 센서라면? 25Hz로 낮춰서 다시 평가
.venv\Scripts\python analyze.py evaluate data\run1.zip data\run1_segments.csv --height 175 --fs 25

# 카메라: 영상 → 머리 움직임 CSV → 같은 방식으로 평가
.venv\Scripts\python analyze.py camera data\run1.mp4
.venv\Scripts\python analyze.py evaluate data\run1_camera.csv data\run1_segments.csv --height 175 --offset -3
```

- `--trim 10`: 속도를 바꾼 직후 몇 초를 버릴지 (기본 10초, 러닝머신 가속 구간)
- `--offset`: 영상과 센서 기록의 시작 시각이 다를 때 보정. 영상이 3초 늦게 시작했으면 `-3`.
  기록 시작 직후 제자리 점프 3번을 해두면 양쪽 그래프에서 시작점을 맞추기 쉽다.

결과는 `results/<기록파일 이름>/`에 저장된다.

| 파일 | 내용 |
|---|---|
| `evaluate.png` | 걸음 수 변화, 실제 속도 vs 추정 속도, 모델별 오차율 |
| `summary.csv` | 모델별 MAPE(평균 오차율), 최대 오차, 편향 |
| `predictions.csv` | 평가 구간별 예측값 |
| `features.csv` | 구간별 케이던스, 신뢰도(quality 0–1), 진폭, 충격 |

### 실제 데이터 없이 코드 확인

```powershell
.venv\Scripts\python tools\make_synthetic.py
.venv\Scripts\python analyze.py evaluate data\synthetic\accel.csv data\synthetic\segments.csv --height 175
```

가짜 데이터는 "빨라질수록 보폭이 늘어나는" 가정으로 만들었기 때문에 `multi_cadence`가 이기는 게 당연하다.
코드가 제대로 도는지 확인하는 용도일 뿐이고, 실제 결론은 러닝머신 데이터로 내야 한다.

### 구조

```
analyze.py            명령줄 도구 (timeline / evaluate / camera)
speedlab/loaders.py   phyphox zip·csv, 구간 기록표 읽기
speedlab/dsp.py       필터링, 주축 투영, 자기상관으로 케이던스 추정
speedlab/models.py    보폭 모델 4종과 평가
speedlab/camera.py    MediaPipe로 영상에서 코·어깨 높이 추출
tools/make_synthetic.py  테스트용 가짜 데이터
```
