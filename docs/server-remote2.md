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
