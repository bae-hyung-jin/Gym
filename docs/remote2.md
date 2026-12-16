# 새 리모컨 remote2

## 하는 일

`Tools/remote`(옛 리모컨)를 그대로 복사한 뒤 버튼 화면을 고친 새 리모컨이다. Firebase로 주고받는 방식과 연결 번호(4자리) 짝짓기는 옛 리모컨과 같다. `Tools/remote`는 건드리지 않았다.

- 설정은 옛 것을 같이 쓴다: `remote2.js`가 `../remote/config.js`를 불러온다.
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
| `pair` | 번호판(메인으로 숨김) |

## 유니티에서 고친 곳

메인으로 버튼이 보내는 `go_intro`는 지금 화면의 버튼 목록에 없을 때가 많아서, 유니티에서 두 곳을 고쳤다.

1. `RemoteBridge.HandleInput`: `go_intro`이면 지금 목록에 없어도 받는다(`bool always = id == "go_intro";`, 목록 검사 조건 앞에 `!always &&`). seq 검사와 중복 입력 막기는 그대로다.
2. `ExperienceFlow.ProcessOption` 맨 앞에 다음을 넣었다.
   ```csharp
   if (id == "go_intro") { OnGoMain(); return; }
   ```

`GymRemoteController`에는 원래 `case "go_intro"`가 있어서 고치지 않았다. 에디터 컴파일과 플레이 확인은 아직 하지 않았다.

## 다음 할 일

- 서버 `public/remote2`에 올리기 전에 지금 있는 파일을 백업한다.
- 휴대폰과 아이패드 실기기에서 다음을 확인한다.
  - 버튼이 휴대폰에서는 1줄, 아이패드에서는 2줄로 놓이는지
  - 휴대폰에서 스크롤이 되는지
  - 메인으로 버튼이 맞을 때만 보이고 숨는지
