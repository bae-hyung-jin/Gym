# 리모컨(아이패드) 화면은 어디서 만들어지나

## 한눈에

| 무엇 | 어디 | 고치는 곳 |
|---|---|---|
| 리모컨 페이지 자체 | 웹 페이지예요(Unity가 아니에요). Git `Tools/remote/`의 `index.html`, `remote.js`, `remote.css`, `config.js` → 서버 `~/public/remote/` → `https://seowon2003.duckdns.org/s202210674/remote/` | 파일을 고쳐 서버 `~/public/remote/`에 덮어써요. Unity 빌드는 다시 할 필요 없어요 |
| 화면 제목·부제·버튼 목록·문구 | 큰 화면 Unity 빌드가 Firebase `stations/station1/ui`로 보내요. 헬스장·첫 화면·GX룸은 `Assets/script/GymRemoteController.cs`, 의자(SquatStation)·주먹 쥐기(GripStation)는 `Assets/Scripts/Squat/Core/ExperienceFlow.cs`·`GripCoach.cs`가 보내요 | C#을 고치고 WebGL을 다시 빌드해서 서버 `~/public/seowon/Build/`를 바꿔요 |
| 버튼 색 | `remote.js`의 `BUTTON_COLOR`(버튼 id → `yellow`/`green`/`red`/`navy`/`soon`, 없으면 베이지) | `remote.js` |
| 버튼 모양·배치 | `remote.css`(`.opt-btn`, 개수별 `.options.count-N`). 버튼은 7개까지 보여요(`remote.js`의 `slice(0, 7)`) | `remote.css` |
| 리모컨이 누른 버튼 | 리모컨이 `stations/station1/input`에 `{id, seq, ts}`를 쓰면, 큰 화면이 `GymRemoteController.OnRemoteOption` 또는 `ExperienceFlow.ProcessOption`에서 받아요 | 새 버튼 id를 만들면 이 두 곳 중 맞는 곳에 `case`를 더해요 |

`GymRemoteController`는 씬 오브젝트가 아니에요. intro·AIGym·GXStudio 씬이 열리면 코드가 `MiriBridge` 오브젝트를 만들어 붙여요. 그래서 인스펙터에는 나오지 않아요.

## 화면별 버튼

- **첫 화면** (`GymRemoteController.IntroOptions`): 큰 화면 intro Card와 같은 이름·순서예요. `체험 시작하기` → `사용 방법 보기` → `의자 앉았다 일어나기` → `주먹 꽉 쥐기`.
  - 의자 버튼은 intro 씬 `Btn_SquatStation`의 Button **Interactable**을 따라가요. 꺼져 있으면 리모컨에도 나오지 않아요. 큰 화면의 "준비 중" 배지는 자식 `ComingSoonBadge`예요.
  - `사용 방법 보기`는 큰 화면의 같은 버튼(`사용방법보기`)을 대신 눌러 `HowToPopup`을 열어요. 리모컨에는 `사용 방법 안내` / `확인했어요`가 나오고, 누르면 팝업의 닫기 버튼(`btn`)을 눌러요. 큰 화면에서 직접 닫아도 리모컨이 첫 화면으로 돌아와요.
  - 리모컨의 `체험 시작하기`는 큰 화면의 확인 창(AiNoticePopup) 없이 바로 헬스장으로 가요(원래 동작).
- **"어디 운동 기구를 보실래요?"** (`GymRemoteController.ShowGymParts`): `맞춤 코스 선택`, 부위 4개, `의자 앉았다 일어나기`, `주먹 꽉 쥐기`.
  - 의자 버튼은 코드 맨 위 `SquatReadyOnParts`로 켜고 꺼요(지금 `true`). `false`로 바꾸면 회색 "준비 중"(`squat_soon`, 눌리지 않음)이 돼요.
- **의자 체험 대기** (`ExperienceFlow.GoIdle`): 큰 화면은 이 단계에서 `panelSafety`("의자 앉았다 일어나기 체험", `시작할게요`)와 오른쪽 위 `메인으로`를 보여 줘요. 리모컨도 `시작할게요` / `메인으로`예요.
- **의자 체험 확인** (`ExperienceFlow.EnterSafety`): 큰 화면은 같은 `panelSafety`라서 리모컨 버튼도 `시작할게요`예요. 리모컨에만 `← 뒤로`가 더 있어요.

## 2026-12-16 리모컨/큰 화면 차이 수정 (브랜치 `claude/gym-parts-grip-button`)

형진님이 "리모컨 하고 실제 화면하고 다른데?"라고 하신 건 브라우저 캐시 때문이 아니었어요. 서버 코드가 보내는 그대로였어요.
서버에 `Cache-Control`이 없어 브라우저가 잠깐 예전 파일을 쓸 수는 있어요. 이상하면 강력 새로고침해요.

| 화면 | 큰 화면 | 고치기 전 리모컨 | 지금 리모컨 |
|---|---|---|---|
| 첫 화면 | 체험 시작하기, 사용 방법 보기, 의자 앉았다 일어나기, 주먹 꽉 쥐기 | 체험 시작하기, 의자 앉았다 일어나기 **(AI 코칭)**, 주먹 꽉 쥐기 **(근력센서)** (사용 방법 보기 없음, 제목 "미리와봄에 오신 걸 환영해요!") | 큰 화면과 같은 4개, 제목 "미리와봄 / 어르신들의 건강생활을 보다 쉽게" |
| 의자 체험 대기 | "의자 앉았다 일어나기 체험", 시작할게요, (오른쪽 위) 메인으로 | "안녕하세요! 운동 체험을 해 볼까요?", 앉았다 일어나기, **주먹 꽉 쥐기**, 메인으로 | "의자 앉았다 일어나기 체험", 시작할게요, 메인으로 |
| 의자 체험 확인 | 같은 패널, 시작할게요 | 확인했어요, ← 뒤로 | 시작할게요, ← 뒤로 |

음성 안내도 "준비되면 시작할게요를 눌러 주세요"로 바꿨어요.
