# 새 리모컨 remote2

## 하는 일

`Tools/remote`(옛 리모컨)를 그대로 복사한 뒤 버튼 화면을 고친 새 리모컨이다. Firebase로 주고받는 방식과 연결 번호(4자리) 짝짓기는 옛 리모컨과 같다. `Tools/remote`는 건드리지 않았다.

- 설정은 같은 폴더의 `config.js`(Firebase 설정)를 `remote2.js`가 불러온다. 서버에서는 이 폴더를 `~/public/remote` 이름으로 올린다(2026-12-17부터, 옛 리모컨을 대신함).
- 콘솔 로그 접두어는 `[remote2]`이다.
- 맨 위 **메인으로** 버튼: 누르면 버튼을 누를 때와 같은 흐름(`press`)으로 `stations/{번호}/input`에 `{ id: "go_intro", seq: 지금 seq }`를 보낸다.

## 화면 구조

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

## 시험법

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
| `survey` | 불편 부위 고르기(맞춤 코스 2/2) |
| `result` | 추천 코스 결과('추천 코스로 시작하기') |
| `pair` | 번호판(메인으로 숨김) |

## 유니티에서 고친 곳

메인으로 버튼이 보내는 `go_intro`는 지금 화면의 버튼 목록에 없을 때가 많아서, 유니티에서 두 곳을 고쳤다.

1. `RemoteBridge.HandleInput`: `go_intro`이면 지금 목록에 없어도 받는다(`bool always = id == "go_intro";`, 목록 검사 조건 앞에 `!always &&`). seq 검사와 중복 입력 막기는 그대로다.
2. `ExperienceFlow.ProcessOption` 맨 앞에 다음을 넣었다.
   ```csharp
   if (id == "go_intro") { OnGoMain(); return; }
   ```

`GymRemoteController`에는 원래 `case "go_intro"`가 있어서 고치지 않았다. 에디터 컴파일과 플레이 확인은 아직 하지 않았다.

## '메인으로' 동작 흐름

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

## 다음 할 일

- 서버 `public/remote2`에 올리기 전에 지금 있는 파일을 백업한다.
- 휴대폰과 아이패드 실기기에서 다음을 확인한다.
  - 버튼이 휴대폰에서는 1줄, 아이패드에서는 2줄로 놓이는지
  - 휴대폰에서 스크롤이 되는지
  - 메인으로 버튼이 맞을 때만 보이고 숨는지
