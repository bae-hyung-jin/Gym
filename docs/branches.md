# 브랜치 정리 (2026-12-13)

2026-12-13에 브랜치를 정리했어요. 최신본이던 `feature/squat-mvp`의 이름을 `main`으로 바꿨고, 다른 브랜치는 지우기 전에 `archive/*` 태그로 남겼어요.

## 지금 브랜치

| 브랜치 | 내용 |
|---|---|
| `main` | 기본·작업 브랜치. 옛 `feature/squat-mvp` 그대로예요 (이력 유지) |
| `claude/survey-two-paths` | 불편 부위 설문 두 갈래 흐름 (PR #4). 에디터 확인 뒤 병합 예정 |

## 보관 태그 (지운 브랜치)

태그는 지운 브랜치의 마지막 커밋을 가리켜요. 다시 필요하면 `git switch -c 새이름 archive/태그이름`으로 되살릴 수 있어요.

| 태그 | 커밋 | 마지막 작업 | 담긴 것 |
|---|---|---|---|
| `archive/main-2026-11-18` | `aa0a694` | 2026-11-18 | 옛 `main`. 11-07까지의 초기 헬스장(Gemini 코칭, TTS, 코치 아바타) + 케이블 머신 모델. 지금 `main`과 이력이 이어지지 않아요 |
| `archive/ui-theme` | `b3880e2` | 2026-11-18 | 옛 main 위의 랫풀다운 동작·리깅 개선과 `UiKit.Theme` 색·글자 크기 통일 (PR #2, 닫음) |
| `archive/latpulldown-polish` | `f5e968a` | 2026-11-18 | 옛 main 위의 랫풀다운 개선과 디클라인 벤치 모델 (PR #1, 닫음) |
| `archive/UI개선` | `49f9690` | 2026-11-25 | 1차 최종(11-26) 시점. 전부 지금 `main`에 들어 있어요 (PR #3, 닫음) |
| `archive/remote-mirror-alt` | `28fb8df` | 2026-12-01 | 큰 화면 버튼을 아이패드에 그대로 비추는 다른 리모컨 방식 (`RemoteMirror.cs`, `BridgeBootstrap.cs`). `main`에는 안 들어갔어요 |

## 옮겨 온 것

- 케이블 머신 `Assets/Gym/FunctionalTrainer.fbx`, `_blender/make_functional_trainer.py` (옛 main에서)
- 디클라인 벤치 `Assets/Gym/DeclineBench.fbx`, `_blender/make_decline_bench.py` (latpulldown-polish에서)

두 모델은 아직 씬에 배치하지 않았어요.

## 이력이 두 갈래였던 이유

옛 `main` 계열(`main`, `ui-theme`, `latpulldown-polish`)은 2026-10-29에 시작했어요. 2026-11-18 16:39에 프로젝트를 새로 올리면서 공통 조상이 없는 새 이력(`UI개선` → `feature/squat-mvp`)이 생겼어요. 그래서 옛 브랜치는 병합하지 않고 필요한 파일만 복사했어요.
