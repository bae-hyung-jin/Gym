# 브랜치 정리 (2026-12-13 기준)

저장소에 브랜치가 7개 있어요. 지운 건 없고, 아래 "제안"은 판단을 돕는 메모예요. 브랜치를 지우거나 합치는 건 직접 확인한 뒤에 해 주세요.

## 한눈에 보기

| 브랜치 | 마지막 커밋 | 상태 | 제안 |
|---|---|---|---|
| `feature/squat-mvp` | 2026-12-04, Bae Hyung jin | 기본 브랜치이자 작업 브랜치 | **유지** |
| `claude/survey-two-paths` | 2026-12-13, Claude | squat-mvp보다 3커밋 앞섬 (PR #4, 초안) | 에디터 확인 후 **병합** |
| `remote-mirror-alt` | 2026-12-01, Claude | squat-mvp보다 1커밋 앞서고 10커밋 뒤처짐 | 쓸지 결정 (쓰면 병합, 아니면 삭제 가능) |
| `UI개선` | 2026-11-25, Bae hyung jin | squat-mvp에 전부 들어 있음 (앞선 커밋 0) | **삭제 가능** (PR #3 닫기) |
| `main` | 2026-11-18, Claude | squat-mvp와 이력이 아예 다름 | 옛 버전 보관용으로 **유지** |
| `ui-theme` | 2026-11-18, Claude | main 계열, main보다 15커밋 앞섬 (PR #2) | 필요한 파일만 옮긴 뒤 **삭제 가능** |
| `latpulldown-polish` | 2026-11-18, Claude | main 계열, main보다 15커밋 앞섬 (PR #1) | 필요한 파일만 옮긴 뒤 **삭제 가능** |

## 먼저 알아 둘 점: 이력이 두 갈래예요

- **main 계열**: `main`, `ui-theme`, `latpulldown-polish`. 2026-10-29에 시작해 2026-11-18에 멈췄어요.
- **squat-mvp 계열**: `feature/squat-mvp`, `UI개선`, `remote-mirror-alt`, `claude/survey-two-paths`. 2026-11-18 16:39에 프로젝트를 새로 올리면서 시작한 이력이에요 (첫 커밋 `UI개선`).

두 계열은 공통 조상이 없어서 GitHub에서 비교나 병합이 안 돼요. 그래서 main 계열 브랜치를 squat-mvp에 그대로 합칠 수는 없고, 필요한 파일만 골라 복사해야 해요. 저장소의 기본 브랜치도 `main`이 아니라 `feature/squat-mvp`예요.

열려 있는 PR은 4개예요.

- #1 `latpulldown-polish` → `main`
- #2 `ui-theme` → `main`
- #3 `feature/squat-mvp` → `UI개선`
- #4 `claude/survey-two-paths` → `feature/squat-mvp` (초안)

## 브랜치별 내용

### feature/squat-mvp (기본·작업 브랜치)

- 마지막 커밋: 2026-12-04 `da094e3` "feat(gemini): seowon2003 서버에 nginx 중계 설치, 게임 중계 주소 변경"
- 담긴 것: `UI개선`의 헬스장·GX룸·온보딩 UI 전부, 어르신 어휘 순화, MediaPipe 의자 스쿼트, 아이패드 리모컨·13단계 흐름·오늘의 기록 보드, 라즈베리파이 배포, 웹캠 손 커서, HTTPS 서버 문서, Gemini 서버 중계.
- `CLAUDE.md`가 작업 브랜치로 지정한 곳이에요.
- 제안: **유지.**

### claude/survey-two-paths

- 마지막 커밋: 2026-12-13 `131f632` "docs(survey): 두 갈래 흐름 그림(SVG)과 Mermaid 흐름도 추가"
- squat-mvp 대비: 3커밋 앞섬, 뒤처진 커밋 없음.
- 담긴 것: 입장 설문에서 불편 부위 → 병원 신호 질문·통증 점수(0~10) → 기구 미리보기 / 맨몸 동작 두 갈래로 나누는 흐름 (`PainPathPlanner.cs`, `DoorSurvey.TwoPath.cs`, `HomeDemoPlayer.cs`), 설명 문서 `docs/survey-two-paths.md`.
- 아직 Unity 에디터에서 컴파일·플레이 확인을 안 했어요.
- 제안: 에디터에서 확인한 뒤 PR #4로 **병합**, 병합 후 삭제 가능.

### remote-mirror-alt

- 마지막 커밋: 2026-12-01 `28fb8df` "아이패드 리모컨으로 모든 절차 진행: RemoteMirror 자동 비추기"
- squat-mvp 대비: 1커밋 앞섬, 10커밋 뒤처짐 (12-01 손 커서부터 12-04 Gemini 중계까지가 없음).
- 담긴 것: 큰 화면의 버튼을 아이패드에 그대로 비춰서 아이패드만으로 모든 단계를 진행하는 방식 (`RemoteMirror.cs`, `BridgeBootstrap.cs`), 기구 앞 '○○ 하기' 배너를 눌러 운동 시작, `remote.js` 꾹 누르기 버튼·2열 격자. 이름처럼 "다른 방식(alt)" 시도예요.
- 이 파일들은 squat-mvp에 없어요. squat-mvp는 그 뒤에 웹캠 손 커서와 '그만하기' 상시 버튼으로 갔어요.
- 제안: 이 방식을 쓸지 결정해 주세요. 쓰면 squat-mvp 위로 다시 올려서(리베이스) 병합하고, `Assets/README.md`·`Tools/remote/remote.js`에서 충돌을 정리해야 해요. 안 쓰면 **삭제 가능**.

### UI개선

- 마지막 커밋: 2026-11-25 `49f9690` "20261126 1차 최종"
- squat-mvp 대비: 앞선 커밋 0, 뒤처진 커밋 14. 이 브랜치의 모든 커밋이 squat-mvp 안에 그대로 있어요.
- 담긴 것: 1차 최종(11-26) 시점의 헬스장·GX룸·온보딩 UI. `docs/미리와봄_개발진행_전체정리.md`와 `docs/미리와봄_최종_작업정리.md`가 이 브랜치를 기준으로 쓰였어요.
- PR #3(`feature/squat-mvp` → `UI개선`)이 열려 있는데, 작업은 squat-mvp에서 계속되니 이 PR은 필요 없어 보여요.
- 제안: PR #3을 닫고 브랜치는 **삭제 가능**. 1차 최종 시점을 남기고 싶으면 브랜치 대신 태그(예: `v1-2026-11-26`)를 붙이는 방법도 있어요.

### main

- 마지막 커밋: 2026-11-18 `aa0a694` "FunctionalTrainer 모델을 참고 이미지에 맞춰 다시 제작" (커밋 71개, 2026-10-29 시작)
- squat-mvp와 이력이 달라서 비교할 수 없어요.
- 담긴 것: 11-07까지의 초기 헬스장(Gemini 코칭, TTS, 코치 아바타, 시니어 안전 문구) + 다용도 케이블 머신 `Assets/Gym/FunctionalTrainer.fbx`·`_blender/make_functional_trainer.py`.
- 루트에 작업 정리 md 파일은 없어요 (모두 squat-mvp에 있었어요).
- 제안: 옛 버전 보관용으로 **유지**. 나중에 기본 브랜치 이름을 정리하고 싶으면 squat-mvp 내용을 main으로 옮기는 방법을 따로 정해야 해요 (이력이 달라 강제로 덮어써야 해서 확인이 꼭 필요해요).

### ui-theme

- 마지막 커밋: 2026-11-18 `b3880e2` "UI 테마 통일: UiKit.Theme로 색·글자 크기 정리"
- main 대비: 15커밋 앞섬, 2커밋 뒤처짐. 뒤처진 2개는 FunctionalTrainer 커밋인데, 같은 내용이 이 브랜치에도 따로 들어 있어요.
- `latpulldown-polish`와는 마지막 1커밋씩만 달라요.
- 담긴 것: 11-17 랫풀다운 동작·리깅 개선, Blender로 다시 만든 트레이너(`TrainerHuman`), 웨이트 스택 정렬, 현대적 헬스케어 UI, 그리고 이 브랜치만의 `UiKit.Theme` 색·글자 크기 통일 (`AiNoticePopup`, `DoorSurvey`, `SummaryCard`, `TrainerChat` 등 수정).
- squat-mvp의 UI는 그 뒤로 새로 짰고 `UiKit.Theme`도 없어서, 이 브랜치 코드는 그대로 쓰기 어려워요.
- 제안: 테마 아이디어만 참고하고 브랜치는 **삭제 가능** (PR #2도 닫기).

### latpulldown-polish

- 마지막 커밋: 2026-11-18 `f5e968a` "디클라인 벤치(DeclineBench) FBX와 생성 스크립트 추가"
- main 대비: 15커밋 앞섬, 2커밋 뒤처짐 (ui-theme와 같은 이유).
- 담긴 것: ui-theme와 같은 11-17 랫풀다운 작업 + 이 브랜치만의 디클라인 벤치 `Assets/Gym/DeclineBench.fbx`·`_blender/make_decline_bench.py`.
- 이 브랜치의 `CLAUDE.md`는 작업 브랜치를 `latpulldown-polish`로 적고 있지만, 지금은 squat-mvp가 작업 브랜치예요.
- 제안: 디클라인 벤치와 케이블 머신(FunctionalTrainer) 모델을 쓸 거라면 그 파일만 squat-mvp로 복사한 뒤 **삭제 가능** (PR #1도 닫기). 두 모델은 squat-mvp에 아직 없어요.

## 정리 순서 제안

1. PR #4 확인 후 병합.
2. `remote-mirror-alt`를 쓸지 결정.
3. FunctionalTrainer·DeclineBench 모델이 필요하면 squat-mvp로 복사.
4. 그다음 `UI개선`, `ui-theme`, `latpulldown-polish`와 PR #1~#3 정리.

브랜치를 지워도 커밋이 바로 사라지진 않지만, GitHub에서 되살리기 번거로우니 하나씩 확인하고 지우는 게 좋아요.
