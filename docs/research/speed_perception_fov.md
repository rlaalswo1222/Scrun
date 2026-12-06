# 러닝머신 화면 속도감: 화면 흐름 배율·시야각(FOV) 근거 (12/06 조사)

계획 0107(빨라지면 시야각 넓히기)의 근거. 우리 상황: 폰을 계기판에 올려 3인칭 아바타를 봄, 속도 4–16 km/h, "9–10 km/h에서 빠른 느낌이 안 난다"(12/06 민재·멘토 질문). **폰 화면에서 직접 시험한 연구는 못 찾음 → 아래 수치를 우리 앱에 옮기는 건 모두 가설.** 2차 인용(원문 미확인)은 표시함.

## 1. 실제 속도와 같은 화면 흐름은 느리게 느껴진다
- **Caramenti 외 2018**(PLOS ONE, 러닝머신 달리기, 대형 스크린 수평 80°): 같게 느끼려면 화면 흐름이 8 km/h 1.23배(유의 아님), **10 km/h 1.32배, 12 km/h 1.43배**. 빠를수록 배율이 커짐, 사람마다 0.78–2.64배. https://journals.plos.org/plosone/article?id=10.1371/journal.pone.0195781
  - 같은 논문이 인용한 걷기 연구(2차): Powell 외(100°) 평균 1.93배, Durgin 외 1.15–1.46배
- **Caramenti 외 2019**(Frontiers in Psychology, 8·12 km/h): 과소지각이 가운데 30°만 보이면 41%, 전체(약 70°) 12%, 주변만 10% → **좁은 시야일수록 더 느리게 느낌**. https://www.frontiersin.org/journals/psychology/articles/10.3389/fpsyg.2019.02344/full
  - 같은 논문이 인용(2차): Nilsson 외 2014 제자리걷기 VR, 자연스러운 배율 90°에서 1.67–2.03배, 25°에서 2.14–2.64배
- **Banton 외 2005**(Presence, HMD 약 50°, 걷기 4.8 km/h): 정면을 보면 크게 과소지각, 시선을 아래·옆으로 돌려 주변 흐름을 보면 정확해짐(50% 수치는 Caramenti 2019 인용). https://works.swarthmore.edu/fac-psychology/1
- **Durgin, Gigone, Scott 2005**: 걷는 동안엔 보이는 흐름이 걷는 속도만큼 일부 빼져 더 느리게 보임 → 러닝머신 위 사용자에게 그대로 해당. https://works.swarthmore.edu/fac-psychology/46
- 우리 폰(계산): 6.1인치(약 14.1×6.5 cm)를 50–70 cm에서 보면 가로 화면 수평 약 11–16° → 위 연구의 가장 좁은 조건(25–30°)보다 좁음 → "안 빠르다"는 예상되는 현상(가설)

## 2. 카메라 시야각을 넓히면 빨라 보인다
- **Diels & Parkes 2010**(운전 시뮬레이터): 화면 크기는 그대로, 카메라 시야각 ÷ 화면 시야각 비율 0.83·1·1.17·1.33. 1(정확)에서 속도를 과소지각, 비율이 클수록 오차가 줄고 최적 약 1.22. https://pureportal.coventry.ac.uk/en/publications/geometric-field-of-view-manipulations-affect-perceived-speed-in-d/
- **Holm, Skovhus, Kraus 2017**(3인칭 레이싱 40명): 카메라 시야각을 넓히면 지각 속도가 유의하게 오름, 강한 모션블러는 오히려 낮춤, 카메라를 높이면 고속에서만 오름(초록만 확인, 수치 미확인). https://doi.org/10.1007/978-3-319-55834-9_14
- **Sharan 외 2013**: 레이싱 게임 모션블러는 지각 속도·재미를 못 바꿈. https://people.csail.mit.edu/lavanya/motionblur.html
- **Larish & Flach 1990**: 자기 속도 판단은 무늬가 지나가는 빈도(edge rate)와 눈높이 대비 흐름 속도 둘 다 쓰고, 지나가는 빈도의 설명력이 더 큼 → 계획 0083의 촘촘한 경계봉·LED와 같은 방향. https://corescholar.libraries.wright.edu/psychology/367
- 게임 사례(MotoGP 개발자 Hargreaves 2007: 카메라를 낮추고 길가 물체를 붙이고 바닥 무늬를 거칠게 → 실제 속도를 낮춰도 더 빨라 보임. Holm의 "높이면 빨라짐"과 방향이 엇갈려 직접 비교 필요). https://www.shawnhargreaves.com/blog/vrrroom-whoosh.html
- 속도에 따라 시야각을 넓히는 게임: Minecraft Java는 질주 등 시야각 변화를 접근성 설정 "FOV Effects" 0–100%로 줄이거나 끔(https://bugs-legacy.mojang.com/browse/MC-259197), Echo Point Nova 개발 회고(빠를수록 넓힘, 끄는 옵션, 각도 수치는 없음, https://gamedeveloper.com/design/deep-dive-the-movement-of-echo-point-nova). **각도 범위·전환 시간을 수치로 밝힌 1차 자료는 못 찾음**, 실내 운동 앱이 이렇게 하는지도 확인 못 함

## 3. 멀미
- 넓은 실제 시야는 멀미를 늘림(운전 시뮬레이터 60 → 180°, Lin 외 2002). https://research.polyu.edu.hk/en/publications/effects-of-field-of-view-on-presence-enjoyment-memory-and-simulat/
- 움직일 때 시야를 좁히면 멀미가 줄어듦(Fernandes & Feiner 2016, HMD). https://spectrum.ieee.org/dynamic-field-of-view-restriction-makes-virtual-reality-less-barfy
- Apple: 확대·축소, 주변부 움직임, 깊이감 효과가 대표적 멀미 요인 → "동작 줄이기" 설정이면 끄라고 권함. https://developer.apple.com/help/app-store-connect/manage-app-accessibility/reduced-motion-evaluation-criteria
- 게임 접근성 지침: 시야각 조절 가능하게, 걸음과 안 맞는 흔들림·모션블러·카메라 흔들림은 멀미 요인. https://gameaccessibilityguidelines.com/?p=3295 , https://learn.microsoft.com/en-us/gaming/accessibility/xbox-accessibility-guidelines/117
- 폰은 실제 시야가 15° 안팎이라 시야 때문의 멀미 위험은 낮을 것(가설). 다만 시야각이 계속 커졌다 작아지면(속도 추정 흔들림) Apple이 말하는 "확대·축소"가 됨 → 천천히·떨림 없이

## 우리 앱에 주는 것(가설)
- 10–12 km/h에서 화면 흐름 약 1.3–1.4배(대형 스크린 기준, 폰은 시야가 더 좁아 더 필요할 수 있음) → 계획 0083의 **세계 속도 ×1.4(장치는 있고 꺼 둠)**가 이 범위. 시야각은 그 위에 더하는 수단
- 모션블러는 쓰지 않음, 길가 물체·바닥 무늬 촘촘히(0083에서 함)
- 기본값은 앱 안 비교 실험으로 정함(6·9·12 km/h에서 "실제 속도처럼 느껴지는 쪽" 고르기, Caramenti 방식)
