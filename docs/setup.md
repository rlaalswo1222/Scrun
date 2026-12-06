# 개발 시작하기

저장소를 처음 받은 사람이 앱을 에디터에서 돌려 보기까지. 서버만 다룬다면 [backend/README.md](../backend/README.md)부터 본다.

## 1. 처음 받았을 때

용량과 라이선스 때문에 일부 파일은 저장소에 없어서 각자 받는다. **Unity를 열기 전에 1–4를 먼저 한다.** 파일 없이 Unity를 열면 짝 없는 `.meta`가 지워지고, 그걸 커밋하면 팀원 쪽 연결(GUID)이 깨진다. 지워졌으면 `git checkout -- <폴더>`로 되살린다.

1. 커밋 규칙 검사기 켜기: `git config core.hooksPath tools/githooks`
2. Poly Haven 에셋(CC0, 약 230 MB): `python unity/tools/polyhaven_fetch.py` → "모두 같은 내용"이 나오면 끝
3. 우주 루프 맵 큰 파일(모델·텍스처·구간 메시, 약 147 MB): `python unity/tools/spaceloop_fetch.py` → "모두 같은 내용"이 나오면 끝
4. Mixamo 동작(무료 Adobe 계정, 원본 재배포 금지라 저장소에 없음): [mixamo.com](https://www.mixamo.com)에서 캐릭터 **Y Bot**의 아래 동작을 Format **FBX for Unity(.fbx)**로 받아 `unity/TestRun/Assets/Scrun/Characters/YBot/`에 **정확히 이 이름**으로 저장한다. 앱 아바타의 서 있기 동작이 `Breathing Idle`을 쓴다
   - `Y Bot@Breathing Idle.fbx` (Skin: **With Skin**)
   - `Y Bot@Walking.fbx`, `Y Bot@Jogging.fbx`, `Y Bot@Slow Run.fbx`, `Y Bot@Standard Run.fbx`, `Y Bot@Fast Run.fbx`, `Y Bot@Sprint.fbx` (Skin: **Without Skin**, In Place가 있으면 켜기)
5. Unity Hub에서 `unity/TestRun` 열기(Unity 6.6, `6000.6.7f1`). 처음엔 Library를 만드느라 오래 걸린다
6. 메뉴 Scrun → Reimport Mixamo Characters

## 2. Python (처음 한 번)

```powershell
py -3.11 -m venv .venv
.venv\Scripts\python -m pip install -r requirements.txt
```

서버 개발 패키지는 [backend/README.md](../backend/README.md) "처음 한 번"에 따로 있다.

## 3. 에디터에서 앱 돌려 보기

1. 로컬 서버 띄우기: [backend/README.md](../backend/README.md) "처음 한 번" → "실행"(포트 8000, 가짜 카카오)
2. Unity에서 `Assets/Scrun/Scenes/App/App.unity`를 열고 Play
3. 로그인·권한·에어팟은 가짜로: 메뉴 Scrun → Fake Native. 서버 주소는 메뉴 Scrun → API 서버(기본 `http://127.0.0.1:8000`)

에디터를 Claude로 조작하는 요령(버튼 누르기·캡처)은 [claude_howto.md](claude_howto.md).

## 4. 아이폰에 설치

Xcode에서 팀 공용 Apple 계정으로 서명한다. 순서는 [CLAUDE.md](../CLAUDE.md) "자주 쓰는 명령"과 [unity/unity_map.md](unity/unity_map.md) "아이폰에 설치".

## 저장소에 없는 것

`Course/Generated`(옛 섬 맵 메시), 빌드 결과물, 공개 데이터(`data/external`), 옛 프로토타입 영상·3D 자료(`run3d/assets`, `run3d/data`), 인증서·키(`certs/`, `backend/.env`, `unity/TestRun/ScrunLocal.json`)

## 옛 섬 맵 (Island01)

처음 만든 섬 맵이다. 12/04부터 앱 빌드에서 뺐다(계획 0097, 파일은 남김). 다시 열어 볼 때만 메뉴 Scrun → Build Island Scene(약 3분)으로 지형·도로·식생을 만든다. 이때 바뀌는 씬·조명 파일은 커밋하지 않고 `git restore unity/TestRun/Assets/Scrun/Scenes`로 되돌린다. 러너 애니메이터 기준점을 다시 재는 법은 [unity/unity_map.md](unity/unity_map.md) "씬 만들기는 러너 애니메이터를 덮어쓰지 않음".
