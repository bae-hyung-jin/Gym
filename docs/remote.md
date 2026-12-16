# 리모컨

리모컨 문서 세 개(`remote-screens.md`, `remote-pairing.md`, `remote2.md`)를 2026-12-17에 이 파일 하나로 합쳤어요. 내용은 옮기기만 하고 바꾸지 않았어요.

1. 리모컨 화면은 어디서 만들어지나 (2026-12-16): 화면 문구·버튼을 고치는 곳
2. 리모컨 짝짓기 (2026-12-13): 화면마다 4자리 연결 번호
3. 새 리모컨 remote2 (2026-12-17): 버튼 화면, 맨 위 '메인으로', 시험법

1장의 `stations/station1/ui`·`input`은 짝짓기 전 경로예요. 지금은 2장처럼 `stations/{번호}/ui`·`input`을 써요.

## 1. 리모컨 화면은 어디서 만들어지나

### 한눈에

| 무엇 | 어디 | 고치는 곳 |
|---|---|---|
| 리모컨 페이지 자체 | 웹 페이지예요(Unity가 아니에요). Git `Tools/remote/`의 `index.html`, `remote.js`, `remote.css`, `config.js` → 서버 `~/public/remote/` → `https://seowon2003.duckdns.org/s202210674/remote/` | 파일을 고쳐 서버 `~/public/remote/`에 덮어써요. Unity 빌드는 다시 할 필요 없어요 |
| 화면 제목·부제·버튼 목록·문구 | 큰 화면 Unity 빌드가 Firebase `stations/station1/ui`로 보내요. 헬스장·첫 화면·GX룸은 `Assets/script/GymRemoteController.cs`, 의자(SquatStation)·주먹 쥐기(GripStation)는 `Assets/Scripts/Squat/Core/ExperienceFlow.cs`·`GripCoach.cs`가 보내요 | C#을 고치고 WebGL을 다시 빌드해서 서버 `~/public/seowon/Build/`를 바꿔요 |
| 버튼 색 | `remote.js`의 `BUTTON_COLOR`(버튼 id → `yellow`/`green`/`red`/`navy`/`soon`, 없으면 베이지) | `remote.js` |
| 버튼 모양·배치 | `remote.css`(`.opt-btn`, 개수별 `.options.count-N`). 버튼은 7개까지 보여요(`remote.js`의 `slice(0, 7)`) | `remote.css` |
| 리모컨이 누른 버튼 | 리모컨이 `stations/station1/input`에 `{id, seq, ts}`를 쓰면, 큰 화면이 `GymRemoteController.OnRemoteOption` 또는 `ExperienceFlow.ProcessOption`에서 받아요 | 새 버튼 id를 만들면 이 두 곳 중 맞는 곳에 `case`를 더해요 |

`GymRemoteController`는 씬 오브젝트가 아니에요. intro·AIGym·GXStudio 씬이 열리면 코드가 `MiriBridge` 오브젝트를 만들어 붙여요. 그래서 인스펙터에는 나오지 않아요.

### 화면별 버튼

- **첫 화면** (`GymRemoteController.IntroOptions`): 큰 화면 intro Card와 같은 이름·순서예요. `체험 시작하기` → `사용 방법 보기` → `의자 앉았다 일어나기` → `주먹 꽉 쥐기`.
  - 의자 버튼은 intro 씬 `Btn_SquatStation`의 Button **Interactable**을 따라가요. 꺼져 있으면 리모컨에도 나오지 않아요. 큰 화면의 "준비 중" 배지는 자식 `ComingSoonBadge`예요.
  - `사용 방법 보기`는 큰 화면의 같은 버튼(`사용방법보기`)을 대신 눌러 `HowToPopup`을 열어요. 리모컨에는 `사용 방법 안내` / `확인했어요`가 나오고, 누르면 팝업의 닫기 버튼(`btn`)을 눌러요. 큰 화면에서 직접 닫아도 리모컨이 첫 화면으로 돌아와요.
  - 리모컨의 `체험 시작하기`는 큰 화면의 확인 창(AiNoticePopup) 없이 바로 헬스장으로 가요(원래 동작).
- **"어디 운동 기구를 보실래요?"** (`GymRemoteController.ShowGymParts`): `맞춤 코스 선택`, 부위 4개, `의자 앉았다 일어나기`, `주먹 꽉 쥐기`.
  - 의자 버튼은 코드 맨 위 `SquatReadyOnParts`로 켜고 꺼요(지금 `true`). `false`로 바꾸면 회색 "준비 중"(`squat_soon`, 눌리지 않음)이 돼요.
- **의자 체험 대기** (`ExperienceFlow.GoIdle`): 큰 화면은 이 단계에서 `panelSafety`("의자 앉았다 일어나기 체험", `시작할게요`)와 오른쪽 위 `메인으로`를 보여 줘요. 리모컨도 `시작할게요` / `메인으로`예요.
- **의자 체험 확인** (`ExperienceFlow.EnterSafety`): 큰 화면은 같은 `panelSafety`라서 리모컨 버튼도 `시작할게요`예요. 리모컨에만 `← 뒤로`가 더 있어요.

### 2026-12-16 리모컨/큰 화면 차이 수정 (브랜치 `claude/gym-parts-grip-button`)

형진님이 "리모컨 하고 실제 화면하고 다른데?"라고 하신 건 브라우저 캐시 때문이 아니었어요. 서버 코드가 보내는 그대로였어요.
서버에 `Cache-Control`이 없어 브라우저가 잠깐 예전 파일을 쓸 수는 있어요. 이상하면 강력 새로고침해요.

| 화면 | 큰 화면 | 고치기 전 리모컨 | 지금 리모컨 |
|---|---|---|---|
| 첫 화면 | 체험 시작하기, 사용 방법 보기, 의자 앉았다 일어나기, 주먹 꽉 쥐기 | 체험 시작하기, 의자 앉았다 일어나기 **(AI 코칭)**, 주먹 꽉 쥐기 **(근력센서)** (사용 방법 보기 없음, 제목 "미리와봄에 오신 걸 환영해요!") | 큰 화면과 같은 4개, 제목 "미리와봄 / 어르신들의 건강생활을 보다 쉽게" |
| 의자 체험 대기 | "의자 앉았다 일어나기 체험", 시작할게요, (오른쪽 위) 메인으로 | "안녕하세요! 운동 체험을 해 볼까요?", 앉았다 일어나기, **주먹 꽉 쥐기**, 메인으로 | "의자 앉았다 일어나기 체험", 시작할게요, 메인으로 |
| 의자 체험 확인 | 같은 패널, 시작할게요 | 확인했어요, ← 뒤로 | 시작할게요, ← 뒤로 |

음성 안내도 "준비되면 시작할게요를 눌러 주세요"로 바꿨어요.

## 2. 리모컨 짝짓기 (화면마다 연결 번호)

### 무엇이 문제였나

큰 화면(Unity WebGL)과 리모컨 페이지가 모두 Firebase의 같은 칸 `stations/station1`을 썼다.
그래서 리모컨 주소(`https://seowon2003.duckdns.org/s202210674/remote/`)를 연 사람은 누구나,
다른 사람이 플레이 중인 화면의 버튼을 눌러 장면을 바꿀 수 있었다.

### 바뀐 방식

1. 큰 화면이 켜질 때 **4자리 연결 번호**를 새로 만든다(예: `4827`). 다른 화면이 최근 10분 안에 쓴 번호는 피한다.
   같은 탭에서 새로 고침하면 번호를 그대로 쓴다(`sessionStorage`).
2. 큰 화면 **왼쪽 아래**에 번호와 QR이 뜬다. QR은 `리모컨주소?code=4827`로 연결된다.
   리모컨이 붙으면 작은 초록 배지 "리모컨 연결됨 · 4 8 2 7"로 줄어든다.
3. 리모컨은 QR로 열면 바로 연결되고, 주소만 열면 숫자 버튼 화면이 나온다. 4자리를 다 누르면 바로 연결한다.
4. ui·input은 `stations/{번호}` 아래에서만 주고받는다. 다른 번호의 리모컨은 이 화면에 닿지 않는다.
5. 같은 번호에 **먼저 들어온 리모컨**이 `stations/{번호}/owner`에 자기 id를 적는다.
   큰 화면은 owner가 아닌 리모컨의 입력을 무시하고, 늦게 들어온 리모컨에는 "다른 리모컨이 쓰고 있어요"가 뜬다.
   리모컨 id는 기기에 저장(`localStorage`)되어, 같은 휴대폰은 새로 고침해도 다시 이어진다.
6. 큰 화면 탭을 닫거나 인터넷이 끊기면 그 번호의 ui·input·owner가 지워진다(`onDisconnect`). 리모컨은 "큰 화면을 찾고 있어요"와 "번호 다시 넣기" 버튼을 보여 준다.
7. 근전도(ESP32)는 기기에 고정된 `stations/station1/emg`를 그대로 쓴다. 번호와 상관없다.

리모컨을 바꾸고 싶으면 큰 화면을 닫았다 다시 연다(새 탭에서 열면 새 번호가 나온다).

C# 코드는 바꾸지 않았다. 모두 `RemoteBridge`의 기존 `MiriPublishUi`/`OnRemote` 경로를 그대로 쓴다.

### 바뀐 파일

| 파일 | 내용 |
|---|---|
| `Assets/WebGLTemplates/MiriSquat/miri/firebase_link.js` | 번호 만들기, 번호·QR 배지, owner 구독, owner 아닌 입력 무시, 끊기면 정리 |
| `Assets/WebGLTemplates/MiriSquat/miri/config.js` | `remoteUrl` 추가 (QR이 가리키는 리모컨 주소) |
| `Assets/WebGLTemplates/MiriSquat/miri/style.css` | 왼쪽 아래 번호 배지 모양 |
| `Assets/WebGLTemplates/MiriSquat/index.html` | QR 라이브러리(`qrcode-generator` 1.4.4, jsDelivr) 불러오기. 못 불러오면 번호만 뜬다 |
| `Tools/remote/remote.js`, `index.html`, `remote.css`, `config.js` | 번호 넣기 화면(숫자 버튼), `?code=` 읽기, owner 등록, 입력에 리모컨 id(`cid`) 포함 |
| `Tools/firebase/database.rules.json` | `stations/{번호}/owner` 규칙 추가 |

### 서버에 반영하는 순서 (형진)

세 가지를 올려야 한다. 순서는 1 → 2 → 3이 좋다.

1. **Firebase 규칙**: `Tools/firebase`에서 `firebase deploy --only database`
   (콘솔에서 하려면 Realtime Database → 규칙에 `database.rules.json` 내용을 붙여 넣고 게시).
   규칙을 올리기 전에도 번호로 나뉘는 것은 동작한다. 다만 owner 칸을 못 써서 "먼저 들어온 리모컨만" 잠금은 빠진다.
2. **리모컨 페이지**: `Tools/remote/`의 4개 파일(`index.html`, `remote.js`, `remote.css`, `config.js`)을
   서버의 `s202210674/remote/` 폴더에 덮어쓴다.
3. **큰 화면 WebGL**: Unity에서 다시 빌드해 서버에 올린다. (WebGL 템플릿만 바뀌었으니 빌드만 다시 하면 된다)
   다른 주소에 리모컨을 올렸다면 빌드 전에 `miri/config.js`의 `remoteUrl`을 그 주소로 바꾼다.

1~3 중 2만 먼저 올리면, 옛 큰 화면(번호 없음)과는 연결이 안 된다. 2와 3은 같이 올린다.

### 확인할 것 (클라우드에서는 실행해 보지 못했다)

- [ ] 큰 화면을 열면 왼쪽 아래에 번호 4자리와 QR이 뜨는지. Unity 화면의 버튼·안내와 겹치지 않는지 (겹치면 `style.css`의 `#miri-pair` 위치를 바꾼다)
- [ ] 휴대폰 카메라로 QR을 찍으면 리모컨이 열리고 바로 버튼이 나오는지
- [ ] 큰 화면 배지가 "리모컨 연결됨"으로 줄어드는지 (규칙 올린 뒤)
- [ ] 리모컨 주소만 열면 숫자 버튼이 나오고, 4자리를 누르면 연결되는지. 틀린 번호면 "큰 화면을 찾고 있어요"와 "번호 다시 넣기"가 나오는지
- [ ] 두 번째 휴대폰으로 같은 번호를 넣으면 "다른 리모컨이 쓰고 있어요"가 뜨고, 눌러도 큰 화면이 안 바뀌는지 (규칙 올린 뒤)
- [ ] 큰 화면 두 개를 따로 열면 번호가 다르고, 각 리모컨이 자기 화면만 바꾸는지
- [ ] 큰 화면 새로 고침 뒤에도 번호가 같고, 쓰던 리모컨이 그대로 이어지는지
- [ ] F3 디버그 오버레이에서 `Remote: ONLINE`, `EMG` 값이 예전처럼 나오는지
- [ ] F12 콘솔에 `[MiriFirebase] 리모컨 연결 번호 ####`가 찍히는지

## 3. 새 리모컨 remote2

### 하는 일

`Tools/remote`(옛 리모컨)를 그대로 복사한 뒤 버튼 화면을 고친 새 리모컨이다. Firebase로 주고받는 방식과 연결 번호(4자리) 짝짓기는 옛 리모컨과 같다. `Tools/remote`는 건드리지 않았다.

- 설정은 옛 것을 같이 쓴다: `remote2.js`가 `../remote/config.js`를 불러온다.
- 콘솔 로그 접두어는 `[remote2]`이다.
- 맨 위 **메인으로** 버튼: 누르면 버튼을 누를 때와 같은 흐름(`press`)으로 `stations/{번호}/input`에 `{ id: "go_intro", seq: 지금 seq }`를 보낸다.

### 화면 구조

```
main#app
├─ header.top-bar (sticky, 맨 위에 붙어 있음)
│   └─ button#home-btn.home-btn  "메인으로"
├─ header.header   제목·부제(단계 배지)
├─ section#options 버튼 목록
├─ section#measure 측정(남은 시간·횟수)
├─ section#waiting 기다림 안내
└─ section#pair    번호판
div#offline-overlay 끊김 안내
```

- **메인으로를 숨기는 경우**: 연결 전, 번호 화면, 기다림 화면, `ui.step`이 `"intro"`일 때, `ui.options`에 `go_intro`가 이미 있을 때. 숨길 때는 `visibility:hidden`이라 자리가 남는다.
- **버튼 목록**
  - 휴대폰(가로 700px 미만): 버튼을 한 줄에 하나씩 놓는다. 높이 84px, 글자 26px. 내용이 길면 페이지가 스크롤된다.
  - 가로 700px 이상: 한 줄에 두 개씩 놓는다. 높이 112px, 글자 `clamp(32px,4vw,44px)`. 화면은 한 장에 고정된다.
  - 공통: 첫 버튼은 한 줄을 다 쓴다. 첫 버튼 뒤에 남은 버튼 수가 홀수이면 마지막 버튼도 한 줄을 다 쓴다.
- 버튼 색, 측정 화면, 번호판, 끊김 안내는 옛 리모컨과 같다.

### 시험법

```
cd Tools
python -m http.server 8000
```

브라우저로 `http://localhost:8000/remote2/?demo=parts`를 연다. 시험 모드에서는 Firebase에 붙지 않고 가짜 `ui`로 화면을 그린다. 버튼을 누르면 콘솔에만 찍힌다.

| demo | 화면 |
|---|---|
| `parts` | 부위 선택 버튼 7개(맞춤 코스 선택, 가슴 · 팔 운동, 등 · 바른 자세, 허벅지 · 무릎, 계단 · 숨 차는 체력, 의자 앉았다 일어나기, 주먹 꽉 쥐기) |
| `intro` | 처음 화면(메인으로 숨김) |
| `measure` | 측정 화면(30초, 5회) |
| `pair` | 번호판(메인으로 숨김) |

### 유니티에서 고친 곳

메인으로 버튼이 보내는 `go_intro`는 지금 화면의 버튼 목록에 없을 때가 많아서, 유니티에서 두 곳을 고쳤다.

1. `RemoteBridge.HandleInput`: `go_intro`이면 지금 목록에 없어도 받는다(`bool always = id == "go_intro";`, 목록 검사 조건 앞에 `!always &&`). seq 검사와 중복 입력 막기는 그대로다.
2. `ExperienceFlow.ProcessOption` 맨 앞에 다음을 넣었다.
   ```csharp
   if (id == "go_intro") { OnGoMain(); return; }
   ```

`GymRemoteController`에는 원래 `case "go_intro"`가 있어서 고치지 않았다. 에디터 컴파일과 플레이 확인은 아직 하지 않았다.

### '메인으로' 동작 흐름

```mermaid
flowchart TD
    A["리모컨 '메인으로' 누름<br/>(remote2.js homeBtn)"] --> B{"버튼이 보이는가?<br/>updateHome"}
    B -- "숨김: 연결 전·번호·기다림 화면,<br/>step=intro, 목록에 go_intro 있음" --> X1[아무 일 없음]
    B -- 보임 --> C["press({id:'go_intro'})<br/>stations/{번호}/input 에<br/>{id, seq: 지금 seq, ts, cid} 저장"]
    C --> D["Unity RemoteBridge.HandleInput"]
    D --> E{"seq == CurrentSeq?"}
    E -- 아니오 --> X2["무시 (이전 화면 입력)"]
    E -- 예 --> F{"이 seq 이미 처리?"}
    F -- 예 --> X3[무시 - 중복 입력]
    F -- 아니오 --> G{"id == go_intro?<br/>(always)"}
    G -- 예 --> I["OptionChosen(id) 이벤트"]
    G -- 아니오 --> H{"지금 화면 목록에 있는 id?"}
    H -- 아니오 --> X4[무시 - 목록에 없는 id]
    H -- 예 --> I
    I --> J{"어느 씬?"}
    J -- 스쿼트 스테이션 --> K["ExperienceFlow.OnRemoteOptionChosen<br/>→ 선택 강조 → ProcessOption"]
    K --> L["맨 앞 if (id == go_intro)<br/>OnGoMain(): 음성 멈춤, intro 씬"]
    J -- 헬스장 --> M["GymRemoteController.OnRemoteOption<br/>case go_intro: 팝업 닫고 intro 씬"]
```

- 리모컨은 버튼을 누를 때 지금 `seq`를 같이 보낸다. 그래서 큰 화면이 이미 다음 화면으로 넘어간 뒤에 들어온 입력은 버려진다. 같은 화면에서 두 번 눌러도 한 번만 처리된다.
- `go_intro`만 "지금 화면 목록에 있는 id인가" 검사를 건너뛴다. 메인으로는 목록 버튼이 아니라 맨 위에 늘 있는 버튼이기 때문이다.
- 스쿼트 스테이션에서는 `ProcessOption`이 단계(`switch (CurrentStep)`)를 보기 전에 `go_intro`를 먼저 처리한다. 그래서 어느 단계에서 눌러도 intro로 간다.
- 스쿼트 스테이션에서 선택 강조가 진행 중일 때(`awaitingTransition`)는 `OnRemoteOptionChosen`이 입력을 받지 않는다. 이때는 한 번 더 누르면 된다.

### 다음 할 일

- 서버 `public/remote2`에 올리기 전에 지금 있는 파일을 백업한다.
- 휴대폰과 아이패드 실기기에서 다음을 확인한다.
  - 버튼이 휴대폰에서는 1줄, 아이패드에서는 2줄로 놓이는지
  - 휴대폰에서 스크롤이 되는지
  - 메인으로 버튼이 맞을 때만 보이고 숨는지
