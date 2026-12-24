# 미리와봄

경로당에서 헬스 기구 없이, 두 팀이 다 같이 웃으면서 하는 근력센서 대결이에요.

이 브랜치(`miri-v2`)는 2026-12-24에 새로 시작했어요. 예전 3D 헬스장은 `20261218` 브랜치에 그대로 있어요.

## 1. 지금 어디까지 왔나

진행률: **0%** (9단계 중 0단계 완료). 새 게임 코드는 아직 없어요. 초록은 끝난 것, 빨강은 안 된 것이에요.

```mermaid
flowchart LR
  G[저장소 새로 정리]:::done --> S0[0 준비]:::todo --> S1[1 센서 동작 시험]:::todo --> S2[2 공통 틀]:::todo --> S3[3 빨래 짜기]:::todo --> S4[4 물동이 나르기]:::todo --> S5[5 장단 맞추기]:::todo --> S6[6 줄다리기]:::todo --> S7[7 MVP 점검]:::todo --> S8[8 경로당 시험]:::todo
  classDef done fill:#2F7D3A,color:#fff,stroke:#2F7D3A
  classDef todo fill:#C0392B,color:#fff,stroke:#C0392B
```

단계마다 할 일과 끝나는 기준은 [docs/개발계획.md](docs/개발계획.md)에 있어요.

## 2. 처음 한 번 할 일

Unity **6000.6.8f1**을 써요. 예전 폴더는 그대로 두고 새 폴더에 받아요.

```
git clone --single-branch --branch miri-v2 https://github.com/bae-hyung-jin/Gym.git Miri
cd Miri
```

Firebase 값은 저장소에 올리지 않아요. 예시 파일을 복사해서 값을 채워요.

| 예시 파일 | 복사해서 만들 파일 |
|---|---|
| `Assets/WebGLTemplates/MiriSquat/miri/config.example.js` | 같은 폴더의 `config.js` |
| `Tools/remote2/config.example.js` | 같은 폴더의 `config.js` |
| `Tools/esp32_emg/secrets.example.h` | 같은 폴더의 `secrets.h` |

예전 폴더에 값이 든 `config.js`와 `secrets.h`가 있으면 같은 위치로 복사하면 돼요. 앞의 두 `config.js`는 예전 폴더에서도 경로가 같아요.

에디터에서 진짜 센서 값을 보려면 `UserSettings/emg_url.txt`에 `https://(데이터베이스 주소)/stations/station1/emg.json` 한 줄을 적어요. 없으면 `G` 키로 가짜 값을 써요.

그다음 `Assets/Reused/Scenes/GripStation.unity`를 열고 플레이해요.

## 3. 폴더

| 폴더 | 내용 |
|---|---|
| `Assets/Reused/` | 예전 프로젝트에서 가져온 것. 주먹 쥐기 화면과 센서, 리모컨 코드 |
| `Assets/Miri/` | 새로 만드는 것은 모두 여기에. 아직 없고 2단계에서 만들어요 |
| `Assets/WebGLTemplates/`, `Assets/Plugins/` | 웹 빌드와 Firebase 연결 |
| `Tools/esp32_emg/` | 센서 펌웨어 |
| `Tools/remote2/` | 아이패드 리모컨 |
| `docs/` | 계획과 설명 |
