<div align="center">

<img src="unity/TestRun/Assets/Scrun/App/UI/Images/CharacterRun.png" width="120" alt="스크런 캐릭터" />

# 스크런 (Scrun)

**러닝머신에 폰을 올려놓고 이어폰만 끼면, 우주를 함께 달린다**

폰과 무선 이어폰의 움직임 센서만으로 러닝머신 속도를 추정하고,<br/>
그 속도로 내 아바타가 가상 코스를 달리며 여러 사람과 같은 맵에서 함께 달리는 앱

</div>

![달리는 화면](docs/readme/run.jpg)

<br/>

## 🌌 서비스 소개

러닝머신 달리기는 지루하다. 가상 코스를 달리게 해 주는 서비스들은 있지만 대개 발에 다는 센서나 블루투스를 지원하는 러닝머신이 있어야 한다.

스크런은 **이미 가진 것만** 쓴다.

- 📱 폰은 러닝머신 **계기판 위에 그냥 올려놓는다.** 거치대나 따로 입력할 것이 없다
- 🎧 **무선 이어폰**(에어팟)의 머리 움직임 센서를 함께 읽는다
- 🏃 두 센서로 걸음과 충격을 읽어 **지금 달리는 속도**를 추정하고, 그 속도로 아바타가 달린다
- 👥 같은 코스에 들어온 사람들, 친구, 페이스 봇과 **실시간으로 함께** 달린다
- 📸 다 달리면 **계기판을 찍어 인증**한다. 인증한 거리만 레벨과 인증 마크에 반영된다

속도 추정 방법은 [docs/speed/README.md](docs/speed/README.md)에 있다.

> **실측 수치는 프로젝트 결과보고서가 기준이다.** 저장소의 `docs/`·`data/`에 있는 실측 기록은 개발하는 동안 팀원끼리 인수인계와 중간 점검을 위해 남긴 일부다. 마지막 측정(사람·러닝머신 교차 검증, 속도 연속 측정, 헬스장 계기판 인증, 사용성 테스트)의 원본은 올리지 않았으므로, 같은 실험이라도 저장소의 값이 보고서와 다를 수 있다.

<br/>

## ✨ 주요 기능

### 1. 함께 달리기

팀이 직접 만든 **우주 루프** 코스(한 바퀴 3 km, 구름 위·화성·숲 호수·얼음·달 기지 5구간)를 달린다. 같은 맵의 러너마다 머리 위 이름표에 레벨과 어림 속도가 보이고, 미니맵과 앞뒤 간격 카드로 누가 얼마나 앞서 있는지 알 수 있다. 사람이 적을 때는 일정한 페이스로 달리는 페이스 봇이 빈자리를 채운다.

### 2. 홈 · 코스

| 홈 | 코스 |
|:---:|:---:|
| <img src="docs/readme/home.jpg" width="260" /> | <img src="docs/readme/course.jpg" width="260" /> |
| 이번 주 목표와 내 레벨·러닝복 | 지금 달리는 사람, 친구, 코스 길이 |

### 3. 기록 · 친구 · 성장

| 기록 | 친구 | 마이 |
|:---:|:---:|:---:|
| <img src="docs/readme/records.jpg" width="240" /> | <img src="docs/readme/friends.jpg" width="240" /> | <img src="docs/readme/my.jpg" width="240" /> |
| 누적 기록과 달력. 인증한 날은 실선, 미인증은 점선 | 친구가 달리고 있으면 바로 같이 달리기 | 인증 거리로 레벨이 오르고 러닝복이 6단계로 바뀜 |

### 4. 그 밖에

- **고스트 러너**: 어제의 나와 함께 달린다(나에게만 보임)
- **계기판 인증**: 달린 뒤 계기판을 찍으면 폰이 숫자를 읽고 서버가 센서 기록과 맞춰 본다
- **달리다 앱이 꺼져도**: 다음에 켤 때 그 기록을 이어서 인증하거나 저장한다

> 화면은 Unity 에디터에서 개발 서버에 붙여 찍었다(12/06). 기록·이름은 테스트 계정 값이다.

<br/>

## 👥 Team

| 김민재 | 김지환 | 고상준 |
| :---: | :---: | :---: |
| <img src="https://github.com/rlaalswo1222.png" width="120" /> | <img src="https://github.com/jhwn223.png" width="120" /> | <img src="https://github.com/shape-0218.png" width="120" /> |
| **리드 · 풀스택** | **풀스택 · 3D · 데이터** | **PM · UI** |
| 속도 추정, 앱 뼈대, 실시간 함께 달리기, 서버 공통 | 계기판 촬영·인증, 기록·고스트, 맵·성능 | 기획, Figma, UI 키트, 맵 방향 |
| [@rlaalswo1222](https://github.com/rlaalswo1222) | [@jhwn223](https://github.com/jhwn223) | [@shape-0218](https://github.com/shape-0218) |

<br/>

## 🛠️ Tech

| 영역 | 기술 |
|---|---|
| 앱 | <img src="https://skillicons.dev/icons?i=unity,cs,swift" /> Unity 6 (URP, UI Toolkit), iOS 네이티브 플러그인(Swift, CoreMotion·에어팟 머리 움직임) |
| 서버 | <img src="https://skillicons.dev/icons?i=py,fastapi,postgres,docker" /> FastAPI, WebSocket, PostgreSQL, Docker Compose, Caddy |
| 운영 | <img src="https://skillicons.dev/icons?i=prometheus,grafana,sentry" /> Prometheus, Loki, Grafana, Sentry, UptimeRobot |
| 협업 | <img src="https://skillicons.dev/icons?i=github,figma,notion" /> GitHub, Figma, Notion |

기술을 고른 이유는 [docs/adr/](docs/adr/)에 하나씩 적어 두었다.

<br/>

## 🏗️ 시스템 구조

```mermaid
flowchart LR
    subgraph Phone["아이폰 (계기판 위)"]
        Sensor["CoreMotion<br/>폰 + 에어팟 센서"] --> Speed["속도 추정<br/>(Swift)"]
        Speed --> App["Unity 앱<br/>UI Toolkit · 3D 맵 · 아바타"]
        Camera["계기판 촬영<br/>숫자 읽기(Swift)"] --> App
    end

    subgraph Server["서버 (Oracle Cloud, Docker Compose)"]
        Caddy["Caddy<br/>HTTPS"] --> API["api<br/>REST (FastAPI)"]
        Caddy --> RT["realtime<br/>WebSocket 방 · 페이스 봇"]
        Caddy --> OCR["ocr<br/>계기판 인증"]
        API --> DB[("PostgreSQL")]
        RT --> DB
        OCR --> DB
    end

    App -- "로그인 · 코스 · 기록 · 친구" --> Caddy
    App -- "같이 달리기 위치·속도" --> Caddy
    App -- "인증 사진 · 읽은 값" --> Caddy
    Kakao["카카오 로그인"] -.-> App
    Server -.-> Mon["Prometheus · Loki · Grafana<br/>Sentry · UptimeRobot"]
```

<br/>

## 📂 저장소 안내

| 위치 | 내용 |
|---|---|
| [`unity/TestRun`](unity/TestRun) | Unity 앱. 우리 코드는 `Assets/Scrun/`(앱 `App/`, 우주 루프 맵 `SpaceLoop/`), iOS 플러그인 `Assets/Plugins/iOS/` |
| [`backend/`](backend) | 서버 ([README](backend/README.md)) |
| [`speedlab/`](speedlab) | 속도 분석 Python 코드 ([README](speedlab/README.md)) |
| [`docs/`](docs) | 계획(`plans/`), 기술 결정(`adr/`), 속도 실험(`speed/`), Unity 구조(`unity/`), API(`api/`) |
| [`data/`](data) | 개발 중 실험 기록(일부) |
| `run3d/`, `maptest/`, `ios/`, `coursegen/`, `tools/` | 옛 프로토타입과 실험 도구(참고용) |

**개발 시작하기**: [docs/setup.md](docs/setup.md) (큰 파일 받기, Unity 열기, 에디터에서 앱 돌려 보기)<br/>
**작업 규칙과 문서 지도**: [CLAUDE.md](CLAUDE.md) · **각자 하던 일**: [handoff/](handoff/)

<br/>

## 🎯 Git 규칙

`develop`에서 `feat/이름` 브랜치를 따서 작업하고 `develop`으로 PR을 연다. `main`은 발표·출시 때만 합친다. 커밋 첫 줄은 `유형: 제목`(한글)이다.

| 유형 | 언제 |
|---|---|
| ✨ `Feat` | 새 기능 |
| 🐛 `Fix` | 버그 수정 |
| 📝 `Docs` | 문서 |
| 🎨 `Design` | UI 디자인(USS, 화면 배치) |
| 💄 `Style` | 코드 모양만, 동작 변화 없음 |
| ♻️ `Refactor` | 동작은 같고 구조만 개선 |
| ✅ `Test` | 테스트 |
| 🔧 `Chore` | 빌드·패키지·설정 |

전체 규칙(`Comment`·`Rename`·`Remove` 등)은 [docs/git_convention.md](docs/git_convention.md). 검사기는 `git config core.hooksPath tools/githooks`로 켠다.
