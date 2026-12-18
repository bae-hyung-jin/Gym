# 리모컨 짝짓기 (화면마다 연결 번호)

## 무엇이 문제였나

큰 화면(Unity WebGL)과 리모컨 페이지가 모두 Firebase의 같은 칸 `stations/station1`을 썼다.
그래서 리모컨 주소(`https://seowon2003.duckdns.org/s202210674/remote/`)를 연 사람은 누구나,
다른 사람이 플레이 중인 화면의 버튼을 눌러 장면을 바꿀 수 있었다.

## 바뀐 방식

1. 큰 화면이 켜질 때 **4자리 연결 번호**를 새로 만든다(예: `4827`). 다른 화면이 최근 10분 안에 쓴 번호는 피한다.
   같은 탭에서 새로 고침하면 번호를 그대로 쓴다(`sessionStorage`).
2. 큰 화면 **오른쪽 위 버튼 왼쪽**에 작은 알약 배지(`리모컨 4 8 2 7 QR`)가 뜬다. `체험 끝내기 · 요약`과 겹치지 않는다.
   배지를 누르면 화면 중앙에 큰 QR 팝업(`리모컨주소?code=4827`)이 열리고, 리모컨이 붙으면 팝업이 자동으로 닫히며 배지도 "리모컨 연결됨 · 4 8 2 7"로 바뀐다.
3. 리모컨은 QR로 열면 바로 연결되고, 주소만 열면 숫자 버튼 화면이 나온다. 4자리를 다 누르면 바로 연결한다.
4. ui·input은 `stations/{번호}` 아래에서만 주고받는다. 다른 번호의 리모컨은 이 화면에 닿지 않는다.
5. 같은 번호에 **먼저 들어온 리모컨**이 `stations/{번호}/owner`에 자기 id를 적는다.
   큰 화면은 owner가 아닌 리모컨의 입력을 무시하고, 늦게 들어온 리모컨에는 "다른 리모컨이 쓰고 있어요"가 뜬다.
   리모컨 id는 기기에 저장(`localStorage`)되어, 같은 휴대폰은 새로 고침해도 다시 이어진다.
6. 큰 화면 탭을 닫거나 인터넷이 끊기면 그 번호의 ui·input·owner가 지워진다(`onDisconnect`). 리모컨은 "큰 화면을 찾고 있어요"와 "번호 다시 넣기" 버튼을 보여 준다.
7. 근전도(ESP32)는 기기에 고정된 `stations/station1/emg`를 그대로 쓴다. 번호와 상관없다.

리모컨을 바꾸고 싶으면 큰 화면을 닫았다 다시 연다(새 탭에서 열면 새 번호가 나온다).

C# 코드는 바꾸지 않았다. 모두 `RemoteBridge`의 기존 `MiriPublishUi`/`OnRemote` 경로를 그대로 쓴다.

## 바뀐 파일

| 파일 | 내용 |
|---|---|
| `Assets/WebGLTemplates/MiriSquat/miri/firebase_link.js` | 번호 만들기, 번호·QR 배지, owner 구독, owner 아닌 입력 무시, 끊기면 정리 |
| `Assets/WebGLTemplates/MiriSquat/miri/config.js` | `remoteUrl` 추가 (QR이 가리키는 리모컨 주소) |
| `Assets/WebGLTemplates/MiriSquat/miri/style.css` | 오른쪽 위 작은 연결 배지와 중앙 QR 팝업 모양 |
| `Assets/WebGLTemplates/MiriSquat/index.html` | QR 라이브러리(`qrcode-generator` 1.4.4, jsDelivr) 불러오기. 못 불러오면 번호만 뜬다 |
| `Tools/remote/remote.js`, `index.html`, `remote.css`, `config.js` | 번호 넣기 화면(숫자 버튼), `?code=` 읽기, owner 등록, 입력에 리모컨 id(`cid`) 포함 |
| `Tools/firebase/database.rules.json` | `stations/{번호}/owner` 규칙 추가 |

## 서버에 반영하는 순서 (형진)

세 가지를 올려야 한다. 순서는 1 → 2 → 3이 좋다.

1. **Firebase 규칙**: `Tools/firebase`에서 `firebase deploy --only database`
   (콘솔에서 하려면 Realtime Database → 규칙에 `database.rules.json` 내용을 붙여 넣고 게시).
   규칙을 올리기 전에도 번호로 나뉘는 것은 동작한다. 다만 owner 칸을 못 써서 "먼저 들어온 리모컨만" 잠금은 빠진다.
2. **리모컨 페이지**: `Tools/remote/`의 4개 파일(`index.html`, `remote.js`, `remote.css`, `config.js`)을
   서버의 `s202210674/remote/` 폴더에 덮어쓴다.
3. **큰 화면 WebGL**: Unity에서 다시 빌드해 서버에 올린다. (WebGL 템플릿만 바뀌었으니 빌드만 다시 하면 된다)
   다른 주소에 리모컨을 올렸다면 빌드 전에 `miri/config.js`의 `remoteUrl`을 그 주소로 바꾼다.

1~3 중 2만 먼저 올리면, 옛 큰 화면(번호 없음)과는 연결이 안 된다. 2와 3은 같이 올린다.

## 확인할 것 (클라우드에서는 실행해 보지 못했다)

- [ ] 큰 화면을 열면 왼쪽 아래에 번호 4자리와 QR이 뜨는지. Unity 화면의 버튼·안내와 겹치지 않는지 (겹치면 `style.css`의 `#miri-pair` 위치를 바꾼다)
- [ ] 휴대폰 카메라로 QR을 찍으면 리모컨이 열리고 바로 버튼이 나오는지
- [ ] 큰 화면 배지가 "리모컨 연결됨"으로 줄어드는지 (규칙 올린 뒤)
- [ ] 리모컨 주소만 열면 숫자 버튼이 나오고, 4자리를 누르면 연결되는지. 틀린 번호면 "큰 화면을 찾고 있어요"와 "번호 다시 넣기"가 나오는지
- [ ] 두 번째 휴대폰으로 같은 번호를 넣으면 "다른 리모컨이 쓰고 있어요"가 뜨고, 눌러도 큰 화면이 안 바뀌는지 (규칙 올린 뒤)
- [ ] 큰 화면 두 개를 따로 열면 번호가 다르고, 각 리모컨이 자기 화면만 바꾸는지
- [ ] 큰 화면 새로 고침 뒤에도 번호가 같고, 쓰던 리모컨이 그대로 이어지는지
- [ ] F3 디버그 오버레이에서 `Remote: ONLINE`, `EMG` 값이 예전처럼 나오는지
- [ ] F12 콘솔에 `[MiriFirebase] 리모컨 연결 번호 ####`가 찍히는지
