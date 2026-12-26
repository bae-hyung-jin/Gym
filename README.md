# 미리와봄

경로당에서 함께 겨루고, 3D 헬스장에서 미리 연습하고, 휴대폰을 들고 집과 진짜 헬스장에서 운동하는 서비스예요.

- **경로당:** 두 팀이 근력센서로 대결해요. 헬스 기구가 없어도 돼요.
- **3D 헬스장:** 기구 시범을 보고, 암컬은 센서를 차고 직접 해 봐요.
- **휴대폰:** 집에서는 카메라와 목소리로, 헬스장에서는 센서로 도와줘요.

이 브랜치(`miri-v2`)는 2026-12-24에 새로 시작했어요. 예전 프로젝트 원본은 `20261218` 브랜치에 그대로 있어요.

## 1. 지금 어디까지 왔나

| 무엇 | 진행률 | 상태 |
|---|---|---|
| UX/UI (피그마) | **100%** | 화면을 모두 그리고 버튼을 이어서 피그마에서 눌러 볼 수 있어요. 운동 안내 문장은 전문가 확인 전이라 바뀔 수 있어요 |
| 메인 화면 | **90%** | 디자인을 정했고, 유니티에 넣는 일이 남았어요 |
| 기구 시범 (암컬) | **75%** | 회색 몸과 기구, 짧은 시범 영상을 만들었어요. 전문가 확인과 화면에 넣는 일이 남았어요 |
| 게임 소품 (블렌더) | **100%** | 11개 시안을 모두 만들었어요. 형진 확인과 유니티용으로 가볍게 줄이는 일이 남았어요 |
| 개발 | **7%** | 할 일 42개 중 3개를 했어요. 새 게임 코드는 아직 없어요 |

초록은 끝난 것, 빨강은 안 된 것이에요.

```mermaid
flowchart LR
  G[저장소 새로 정리]:::done --> UI[UX/UI 화면]:::done --> MB[메인 화면 모델링]:::done --> AC[암컬 시범 시안]:::done --> BL[게임 소품 11개 시안]:::done --> S3
  G --> S0[0 준비]:::todo --> S1[1 센서와 휴대폰 시험]:::todo --> S2[2 공통 틀]:::todo --> S3[3 빨래 짜기]:::todo --> S4[4 휴대폰 암컬]:::todo --> S5[5 휴대폰 무릎 펴기]:::todo --> S6[6 나머지 게임 3개]:::todo --> S7[7 MVP 점검]:::todo --> S8[8 써 보기]:::todo
  classDef done fill:#2F7D3A,color:#fff,stroke:#2F7D3A
  classDef todo fill:#C0392B,color:#fff,stroke:#C0392B
```

**다음 할 일:** 형진이 게임 소품 시안을 확인하고, 센서와 휴대폰 시험을 해요. 소품은 [docs/블렌더-게임소품.md](docs/블렌더-게임소품.md), 메인 화면은 [docs/메인화면-제작.md](docs/메인화면-제작.md), 만든 방법은 [docs/블렌더-메인화면-만든-방법.md](docs/블렌더-메인화면-만든-방법.md), 운동 안내 문장의 근거는 [docs/운동안내-근거.md](docs/운동안내-근거.md)에 있어요. 암컬 시범은 [docs/블렌더-기구시범-암컬.md](docs/블렌더-기구시범-암컬.md)에 있어요.

어디까지 했는지 기억이 안 나면 [docs/작업정리-2026-12-26-화면-블렌더.md](docs/작업정리-2026-12-26-화면-블렌더.md)부터 봐요. 단계마다 할 일과 끝나는 기준은 [docs/개발계획.md](docs/개발계획.md)에 있어요.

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
| `Tools/remote/config.example.js` | 같은 폴더의 `config.js` |
| `Tools/remote2/config.example.js` | 같은 폴더의 `config.js` |
| `Tools/esp32_emg/secrets.example.h` | 같은 폴더의 `secrets.h` |

예전 폴더에 값이 든 `config.js`와 `secrets.h`가 있으면 같은 위치로 복사하면 돼요. `config.js` 세 개는 예전 폴더에서도 경로가 같아요.

에디터에서 진짜 센서 값을 보려면 `UserSettings/emg_url.txt`에 `https://(데이터베이스 주소)/stations/station1/emg.json` 한 줄을 적어요. 없으면 `G` 키로 가짜 값을 써요.

AI 트레이너를 에디터에서 쓰려면 `UserSettings/gemini_key.txt`도 예전처럼 만들어요. 없으면 중계 서버를 써요.

그다음 두 장면을 열고 플레이해요.

- 3D 헬스장: `Assets/Reused/Gym3D/Scenes/intro.unity`
- 주먹 쥐기: `Assets/Reused/Scenes/GripStation.unity`

지금은 빌드하면 예전 시작 화면(`intro`)이 먼저 나와요. 새 메인 화면을 만들면 그 화면을 맨 앞에 두고, "무엇을 할까요?"에서 헬스장을 고르면 들어가게 이어요.

## 3. 폴더

| 폴더 | 내용 |
|---|---|
| `Assets/Reused/Gym3D/` | 3D 가상 헬스장. 장면, 기구, 캐릭터, AI 트레이너, 코드 |
| `Assets/Reused/Scripts/`, `Scenes/` | 주먹 쥐기 화면과 센서, 리모컨 코드 |
| `Assets/Resources/`, `Assets/StreamingAssets/` | 헬스장이 실행 중에 불러오는 그림과 운동 영상 |
| `Assets/Miri/` | 새로 만드는 것은 모두 여기에. 아직 없고 2단계에서 만들어요 |
| `Assets/WebGLTemplates/`, `Assets/Plugins/` | 웹 빌드와 Firebase 연결 |
| `Tools/esp32_emg/` | 센서 펌웨어 |
| `Tools/remote/`, `Tools/remote2/` | 아이패드 리모컨 |
| `Tools/server/`, `Tools/pi/` | 서버와 라즈베리파이 배포 |
| `Blender/` | 메인 화면을 만든 블렌더 파일. `Blender/props/`에는 게임 소품 파일 4개가 있어요 |
| `docs/` | 계획과 설명 |
