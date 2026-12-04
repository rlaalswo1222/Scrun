# 러닝 HUD 사례: 우리 HUD에 가져올 점 (12/04)

> **내부 참고용.** 보고서에는 "Zwift 분석"이라고 쓰지 않는다(유사 서비스 사례로만). 아래는 **공개 자료**(Zwift 도움말·공식 소식·리뷰)와 기존 `zwift_benchmark.md` 10절(2020 공개 스크린샷 관찰)만 쓴다. 수치는 없다.
> 표기: **[공개]** 출처가 있는 사실 / **[가설]** 우리 앱에 맞을 거라는 추측(사용성 시험 전) / **[제안]** 우리 HUD에 바꿀 것

## 1. Zwift 러닝 HUD에 무엇이 있나 [공개]

| 자리 | 보여 주는 것 | 출처 |
|---|---|---|
| 메뉴 옆 구간 기록 | 1마일 구간 시간. **0.25마일마다** 갱신해 "페이스대로 가는지" 확인. 아래에 칼로리·평균 페이스·이번 세션 최고 1마일 | [Zwift 러닝 HUD 안내][hud] |
| 왼쪽 | 하드웨어가 보낸 **지금 값**: 분당 걸음 수, 분/마일 페이스, 심박(센서가 있으면), 심박 구간별 머문 분 | [hud], [forum] |
| 가운데 | 거리·시간 등(움직인 시간만 셈, 멈추면 시계도 멈춤) | [hud] |
| 오른쪽 위 | 미니맵 | [hud] |
| 오른쪽 | **주변 러너 목록**: 각 러너의 속도·페이스, 대략 몇 m 앞·뒤인지, 이번 달리기 길이, 국적 | [hud] |
| 아래 | 경사 색 고도 그래프 | `zwift_benchmark.md` 10절 |
| 액션 바 | **기본은 숨김**, 화면을 누르거나 위 화살표로 꺼냄 | [hud] |
| 레벨 | 달려서 얻은 경험치로 레벨, 다음 레벨까지 주황 진행 막대 | [hud] |

- **HUD를 다 끄는 옵션**(2021): 속도·거리·시간·심박과 오른쪽 러너 이름 목록을 모두 숨김. "느낌으로 달리기(RPE)"용. 워크아웃 모드에선 못 끔. 끄면 "1분 뒤에서 따라오는 사람"을 못 본다는 단점도 적음 [naked]
- **러닝 HUD는 설정을 못 바꿈**(자전거는 두 HUD를 고를 수 있음, 2026-05 포럼) [custom]
- 자전거 HUD 개편(2024-09, v1.73): 칸에 보일 값을 고르게 하고, 옆 목록을 13명 → 9명으로 줄임 [refresh]
- **속도가 러닝머신 계기판과 안 맞는다는 불만이 많다**고 Zwift가 직접 씀(풋팟이 보통 더 느리게 잼). 속도가 달리는 중에도 출렁일 수 있다고 함 [footpod]
- 워크아웃 목표를 페이스가 아니라 **러닝머신 속도(mph)** 로 보여 줌. 리뷰어는 "러닝머신이 속도로 맞추니 그 편이 낫지만 페이스도 같이 보이면 좋겠다"는 취지 [dcr2020]
- 화면이 커야 잘 보임: 리뷰는 "태블릿에서 가장 낫다" [runpod]

## 2. 우리 HUD와 다른 조건 [공개 + 우리 결정]

- 우리는 **폰 하나를 계기판에 올려놓고** 달린다(ADR-0004·0006). Zwift는 TV·태블릿·노트북이 흔하다 → 같은 양을 넣으면 우리 화면에선 글자가 작아진다
- 우리 속도는 **센서 추정값**이고 정확한 값은 계기판 인증 결과로 준다(BL-12 ②). Zwift도 풋팟 속도가 계기판과 어긋나 불만이 많았다 → 큰 숫자 속도를 그대로 보여 주면 "계기판이랑 다르네"가 첫 인상이 될 위험 [가설]
- 우리 코스는 평지라 고도 그래프가 필요 없다(ADR-0013)
- 심박 센서가 없다(에어팟은 심박을 주지 않음)

## 3. 가져올 점 (우선순위 순)

1. **주변 러너 줄을 "앞뒤 한 명씩"으로 유지하고, 간격이 줄고 있는지 보이게** [제안]
   Zwift 목록은 여러 명·여러 값이라 작은 폰엔 과하다. 우리는 지금 앞·뒤 1명씩(이름·페이스·m)이라 방향은 맞다. 더할 것은 **간격이 줄어드는 중인지**(화살표·색) 하나. Zwift 소식이 HUD를 끄면 "따라오는 사람을 못 본다"를 단점으로 꼽은 것처럼, 달리는 동기는 수치보다 추격감 [가설]
2. **구간 기록 알림(1km마다, 짧게)** [제안]
   Zwift는 구간 기록을 늘 띄워 둔다. 우리는 화면이 작으니 상시 목록 대신 **1km 지날 때 3초 토스트**("1km 6:12")로. 이미 있는 구간 알림(D-24·D-25)·토스트 줄을 그대로 쓴다
3. **속도는 "계기판 비교용"이 아니라 "추세"로** [제안, GPT와 정할 QA #6에 근거로]
   Zwift조차 계기판과 다른 숫자 때문에 불만이 많았다 [footpod]. 우리는 추정값이라 더 조심해야 한다. 선택지:
   (a) 지금처럼 숨김, (b) 페이스를 대략 구간(예: "6분대")으로, (c) km/h를 보여 주되 "추정" 표시. 계기판이 km/h를 보여 주므로 숫자를 보이면 단위는 km/h가 비교하기 쉽다 [dcr2020]. **정확도 실측(`docs/speed/README.md`) 범위 안에서만** 고른다
4. **조작은 숨겨 두고 누르면 꺼내기** [제안]
   Zwift 액션 바는 기본 숨김. 우리 HUD의 일시정지 버튼은 계속 필요하지만, 앞으로 버튼(응원·표시 등)을 늘린다면 화면을 누를 때만 꺼내는 줄로. 달리며 폰을 누르기 어려우므로 꺼낸 버튼은 크게 [가설]
5. **"간단히 보기" 한 번 누르기** [제안, 뒤로 미룸]
   Zwift의 HUD 끄기처럼 거리·시간만 남기는 모드. 출시 전 필수는 아님. 사용성 시험에서 "화면이 복잡하다"가 나오면 그때
6. **레벨 진행은 HUD가 아니라 결과 화면에** [제안]
   Zwift는 HUD에 레벨 막대를 둔다. 우리는 인증해야 경험치가 들어가므로(`backend/app/core/growth.py`) 달리는 중 막대는 오해를 부른다 → 결과·홈에서만

가져오지 않을 것: 고도 그래프(평지), 심박·심박 구간(센서 없음), 칼로리(추정 근거 약함), 여러 명 목록(화면 작음), 국적 표시.

## 4. 다음 할 일
- QA #6(속도·페이스 표시)을 위 3번 선택지로 정한다(GPT 의견 + 팀). 정하면 계획 문서로
- 1·2번은 작은 작업이라 HUD 계획 하나로 묶을 수 있음

## 출처
[hud]: https://www.zwift.com/video/how-to-running/hud-display-run "Zwift, Using the Heads Up Display when Running (support.zwift.com으로 넘어감, 본문은 검색 결과 인용으로 확인)"
[forum]: https://forums.zwift.com/t/running-hud/154148 "Zwift 포럼 Running HUD, 2019-11"
[naked]: https://www.zwift.com/news/26080-running-naked-on-zwift "Zwift 소식 Running Naked on Zwift, 2021-05-13"
[custom]: https://forums.zwift.com/t/customizable-workout-hud-may-2026/668331 "Zwift 포럼 Customizable Workout HUD, 2026-05"
[refresh]: https://zwiftinsider.com/hud-refresh-closer-look "Zwift Insider, HUD Refresh Closer Look, 2024-05 (2024-09 갱신)"
[footpod]: https://www.zwift.com/news/19339-smart-treadmills-vs-footpods "Zwift 소식 Smart Treadmills vs Footpods"
[dcr2020]: https://dcrainmaker.com/2020/01/running-structured-workout.html "DC Rainmaker, 2020-01"
[runpod]: https://www.techradar.com/reviews/zwift-runpod "TechRadar, Zwift RunPod review"

- [Zwift 러닝 HUD 안내][hud] · [포럼 Running HUD][forum] · [Running Naked on Zwift][naked] · [Customizable Workout HUD][custom] · [HUD Refresh Closer Look][refresh] · [Smart Treadmills vs Footpods][footpod] · [DC Rainmaker 2020][dcr2020] · [TechRadar RunPod][runpod]
