# 새 리모컨 (Tools/remote2)

옛 리모컨(`Tools/remote`)을 고치지 않고 새로 만드는 리모컨이에요. 옛 것은 그대로 둬요.
작업 브랜치: `remote-parts-buttons` (확인 후 main에 합침)

## 하는 일
리모컨은 두 가지만 해요. 어떤 버튼이 나올지는 유니티(`GymRemoteController`)가 정해요.
1. `render(ui)`: 유니티가 보낸 화면 `{ step, title, sub, options: [{ id, label, disabled? }] }`을 그린다
2. `send(id)`: 누른 버튼의 id를 보낸다 (`메인으로` = `go_intro`)

## 화면 구조
- 맨 위: `메인으로` 버튼 (스크롤해도 위에 붙어 있음, 첫 화면 `intro`에서는 숨김)
- 그 아래: 제목 · 설명
- 가운데: 버튼 목록
  - 휴대폰: 1줄, 버튼 글자 26px · 높이 84px
  - 아이패드(가로 700px 이상): 2줄, 첫 버튼은 한 줄 전체, 글자 32~42px · 높이 112px

## 파일
- `index.html`: 화면 틀 (맨 위 바, 제목, 설명, 버튼 자리)
- `remote2.css`: 크기 · 1줄/2줄 바꾸기
- `remote2.js`: 그리기 · 보내기

## 시험하는 법 (아직 유니티와 연결 전)
- `index.html`을 브라우저로 열면 시험용 부위 화면(버튼 7개)이 나와요.
- 주소 끝에 `?demo=intro`를 붙이면 첫 화면이 나오고 `메인으로`가 숨겨져요.
- F12 콘솔에서 버튼을 누르면 `[remote2] send part_back`처럼 찍혀요.
- F12 기기 모드에서 iPhone · iPad로 바꿔 크기를 봐요.

## 다음 할 일
1. Firebase 연결: `stations/{번호}/ui` 듣기 → `render`, `send`가 `stations/{번호}/input`에 `{ id, seq, ts }` 적기 (설정은 `Tools/remote/config.js` 같이 씀). 처음엔 주소 `?code=1234`로 연결.
2. 4자리 번호 숫자판, 먼저 들어온 리모컨만 조종(owner)
3. 측정 화면(남은 횟수 등), 기다림 화면
4. 서버 `public` 아래에 올리고 아이패드 · 휴대폰 실기기 확인
