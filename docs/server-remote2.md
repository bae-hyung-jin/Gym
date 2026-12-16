# server-remote2 브랜치

지금 서버에 올라가 있는 게임(`974c250`, station1 고정)을 새 리모컨 remote2와 맞추려고 만든 브랜치다.

## 들어 있는 것

- `974c250`: 지금 서버 게임
- `14b32ba` 체리픽: 리모컨 짝짓기(큰 화면마다 4자리 연결 번호와 QR, `WebGLTemplates/MiriSquat/miri`)
- `miri/config.js`: `remoteUrl`을 `https://seowon2003.duckdns.org/s202210674/remote2/`로 바꿨다. `stationId`는 근전도(ESP32)가 쓰는 경로라 `"station1"` 그대로다.
- 리모컨 맨 위 '메인으로'(`go_intro`) 처리
  - `RemoteBridge.HandleInput`: `go_intro`는 화면 목록 검사를 건너뛴다.
  - `ExperienceFlow.ProcessOption`: 맨 앞에서 `go_intro`이면 `OnGoMain()`을 부른다.
  - `8eea977`과 같은 수정이다.
- `Tools/remote2`, `docs/remote2.md`: `8eea977`의 것을 그대로 가져왔다.

## 들어 있지 않은 것

- 새 설문
- 태블릿 위치

이 두 가지는 `remote-parts-buttons`와 `main`에만 있다.

## 빌드

- WebGL 템플릿은 MiriSquat이고, 출력은 `build_web`이다.
- `build_web`과 키 파일은 커밋하지 않는다.
- 서버 업로드는 따로 한다.

## 바뀐 곳과 이유 (974c250 → server-remote2)

| 커밋 | 바뀐 곳 | 이유 |
|---|---|---|
| `1e895e2` (`14b32ba` 체리픽) | `WebGLTemplates/MiriSquat/index.html`, `miri/firebase_link.js`, `miri/style.css`, `miri/config.js`, `Tools/remote/*`, `Tools/firebase/database.rules.json`, `docs/remote-pairing.md`, `docs/README.md` | 큰 화면마다 4자리 연결 번호와 QR을 띄우고, 먼저 들어온 리모컨만 조종하게 하려고. remote2가 이 짝짓기 방식(`stations/{번호}`)을 쓴다. |
| `4e776be` | `miri/config.js`의 `remoteUrl` → `.../s202210674/remote2/` | 큰 화면 QR이 새 리모컨 remote2를 열게 하려고. `stationId "station1"`은 근전도(ESP32) 경로라 그대로 둔다. |
| `4e776be` | `RemoteBridge.HandleInput`: `bool always = id == "go_intro";`, 목록 검사 조건 앞에 `!always &&` | remote2 맨 위 '메인으로'는 화면 버튼 목록에 없는 `go_intro`를 보낸다. 고치기 전에는 "현재 화면에 없는 옵션"으로 버려졌다. seq 검사와 중복 입력 막기는 그대로다. |
| `4e776be` | `ExperienceFlow.ProcessOption` 맨 앞: `if (id == "go_intro") { OnGoMain(); return; }` | 어느 단계에서 눌러도 intro로 가게 하려고. 단계별 `switch`에는 `go_intro`가 없다. |
| `4e776be` | `Tools/remote2/*`, `docs/remote2.md` (`8eea977`에서 그대로) | 서버에 올릴 새 리모컨 파일과 설명을 같은 브랜치에 두려고. |
| `4e776be` | `docs/server-remote2.md` | 이 브랜치 설명(이 문서). |
| `d32306f` | `ProjectSettings.asset`: `il2cppCodeGeneration: WebGL 1`, `managedStrippingLevel: WebGL 2` | `BuildWebGL.Build`가 빌드 전에 부르는 `WebOptimizer`가 넣은 WebGL 릴리스 설정(코드 크기 최적화, 코드 제거 Medium). 다음 빌드도 같은 설정이 되게 커밋했다. |
| `2dfdef2` | `Data/Plugins/lib_burst_generated.wasm` | 빌드할 때 Burst가 다시 만든 파일. 크기는 같다. |
| `2dfdef2` | `.vscode/settings.json`: `dotnet.defaultSolution`을 `AI-Gym.slnx` → `AI-Gym-server.slnx` | Unity가 폴더 이름(`AI-Gym-server`)에 맞춰 다시 쓴 값. 이 브랜치를 `AI-Gym` 폴더에서 열면 Unity가 다시 바꾼다. |

빌드 때 줄바꿈(LF/CRLF)만 바뀐 파일 7개(`Mobile_RPAsset`, `UniversalRenderPipelineGlobalSettings`, `EditorBuildSettings`, `GraphicsSettings`, `ShaderGraphSettings`, `ProjectAuditorSettings`, probuilder `Settings.json`)는 내용 변경이 없어 커밋에 들어가지 않았다.

빌드 결과: Unity 6000.6.8f1 batchmode, 컴파일 오류 0개, 성공(10.4분, 90.2 MB 보고, `build_web` 폴더 74 MB). 서버 업로드와 실기기 확인은 아직 하지 않았다.

`go_intro`가 리모컨에서 유니티까지 가는 흐름도는 [remote2.md](remote2.md)의 "'메인으로' 동작 흐름"에 있다.

## 서버 배포 (2026-12-17 04:57 KST)

- 백업: `~/backups/2026-12-17_0457_before-server-remote2/`에 배포 전 `~/public/seowon`과 `~/public/remote`를 통째로 복사했다(`cp -a`, `diff -rq`로 같은지 확인). 기존 백업은 건드리지 않았다.
- 게임: `server-remote2`의 `4e776be`에서 만든 `build_web`을 `~/public/seowon`에 올렸다(`index.html`, `Build/`, `StreamingAssets/`, `miri/`). 빌드 때 바뀐 WebGL 설정은 `d32306f`로 커밋돼 있다. 올리기 전에 확인한 결과, 키가 든 것은 `miri/config.js`의 Firebase 웹 설정 `apiKey`뿐이었다. 이 값은 원래 공개되는 값이고, Gemini 키 파일은 없었다.
- 리모컨: `Tools/remote2`의 `index.html`, `remote2.css`, `remote2.js`를 새 폴더 `~/public/remote2`에 올렸다. `~/public/remote`는 그대로 뒀다(`remote2`가 `../remote/config.js`를 쓴다).
- 홈페이지 파일(`index.html`, `study.html`, `semester`, `files`)과 다른 폴더는 건드리지 않았다.
- 확인
  - 서버 파일 26개의 md5가 로컬과 모두 같았다.
  - curl로 열어 본 결과
    - `/s202210674/seowon/` 200
    - `/s202210674/remote2/` 200(`remote2.js`, `remote2.css`도 200)
    - `/s202210674/remote/config.js` 200
  - 서버의 `seowon/miri/config.js`에 들어 있는 `remoteUrl`이 `.../s202210674/remote2/`인 것을 확인했다.
- 되돌리기: 백업 폴더의 `seowon`, `remote`를 `~/public/`에 다시 복사하고 `~/public/remote2`를 지운다.
- 남은 확인: 큰 화면 QR로 remote2가 열리는지, 짝짓기가 되는지, '메인으로'를 누르면 intro로 가는지 실기기에서 본다.
