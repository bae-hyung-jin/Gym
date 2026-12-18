# server-remote2 브랜치

지금 서버에 올라가 있는 게임(`974c250`, station1 고정)을 새 리모컨 remote2와 맞추려고 만든 브랜치다.

## 들어 있는 것

- `974c250`: 지금 서버 게임
- `14b32ba` 체리픽: 리모컨 짝짓기(큰 화면마다 4자리 연결 번호와 QR, `WebGLTemplates/MiriSquat/miri`)
- `miri/config.js`: `remoteUrl`은 처음에 `.../s202210674/remote2/`로 바꿨다가, 서버에서 remote2를 `remote` 이름으로 올리면서 `.../s202210674/remote/`로 되돌렸다(아래 '리모컨 이름 바꾸기'). `stationId`는 근전도(ESP32)가 쓰는 경로라 `"station1"` 그대로다.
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

## 리모컨 이름 바꾸기: remote2를 서버의 `remote`로 (2026-12-17 04:58 KST)

옛 리모컨을 지우고 새 리모컨 remote2를 `~/public/remote` 이름으로 올렸다. 큰 화면 QR 주소가 다시 `/s202210674/remote/`가 된다.

- 백업: `~/backups/2026-12-17_0458_before-remote-rename/`에 `seowon`, `remote`(옛 리모컨), `remote2`를 통째로 복사했다. `diff -rq`로 원본과 같은지 확인한 뒤에만 지웠다. 기존 백업은 건드리지 않았다.
- 서버에서 바꾼 것
  - `~/public/remote`(옛 리모컨)와 `~/public/remote2`를 지웠다.
  - 새 `~/public/remote`에 `Tools/remote2`의 `index.html`, `remote2.css`, `remote2.js`를 올렸다.
  - 옛 리모컨의 `config.js`(2026-12-05)는 백업에서 가져와 같은 폴더에 다시 넣었다.
  - `~/public/seowon/miri/config.js`를 다시 올렸다.
- 코드에서 바꾼 것 (`server-remote2` 브랜치)
  - `Tools/remote2/remote2.js`: Firebase 설정을 `../remote/config.js` 대신 같은 폴더의 `./config.js`에서 불러온다.
  - `Tools/remote2/config.js`: 새로 넣었다. `Tools/remote/config.js`를 복사한 것이고, `firebaseConfig`가 서버의 것과 같다.
  - `Assets/WebGLTemplates/MiriSquat/miri/config.js`, `build_web/miri/config.js`: `remoteUrl`을 `/s202210674/remote2/`에서 `/s202210674/remote/`로 되돌렸다.
  - 다시 빌드하지 않았다. `build_web`에서는 `miri/config.js`만 바뀌고, 나머지는 04:57에 올린 `4e776be` 빌드 그대로다.
- PC의 `Tools/remote`, 서버의 홈페이지 파일과 다른 폴더, `main`은 건드리지 않았다.
- 확인
  - 서버 `seowon` 파일 22개와 `remote` 파일 3개의 md5가 로컬과 같았다.
  - curl로 열어 본 결과
    - `/s202210674/seowon/` 200
    - `/s202210674/remote/` 200
    - `/s202210674/remote/config.js` 200
    - `remote2.js`, `remote2.css` 200
    - `/s202210674/remote2/` 404(없음)
  - 서버 `seowon/miri/config.js`의 `remoteUrl`이 `.../s202210674/remote/`이다.
- 되돌리기: 백업 폴더의 `seowon`, `remote`, `remote2`를 `~/public/`에 다시 복사한다.

## 맞춤 코스 '이 기구 체험하기' 자세 오류와 태블릿 위치 (2026-12-17)

**증상**: 아이패드 리모컨에서 '맞춤 코스' → '이 기구 체험하기'(레그 익스텐션)를 누르면 사람이 의자에 앉기는 하지만, 다리가 발목 패드 뒤로 들어가지 않고 노란 다리 레버가 무릎 옆에서 앞으로 튀어나와 보였다. 설명 태블릿(스탠드)도 기구 앞에서 사람을 가렸다.

**원인**
- 앉히는 코드는 두 길 모두 같다. 리모컨 `start_ex` → `ExerciseStation.StartFromRemote()` → `Begin()`. 기구도 같은 `FindStationByKeyword("익스텐션")`으로 찾는다.
- 두 길의 차이는 하나다. 자유 체험은 기구를 고를 때 `TeleportPlayerToStation`으로 사람을 기구 앞(관찰 자리)에 먼저 옮긴다. 맞춤 코스는 옮기지 않고 그 자리에서 바로 시작한다.
- `Begin()`은 기구 Animator를 0프레임으로 맞춘 뒤(`machine.Update(0f)`) 시범자 엉덩이(`demoHips`) 위치를 읽고, 그 자리에 사람 엉덩이를 맞춘다.
- 그런데 기구 Animator가 `CullUpdateTransforms`(씬 `m_CullingMode: 1`)라서, 기구가 카메라에 안 보이면 `Update(0f)`가 뼈를 움직이지 않는다.
- 그래서 맞춤 코스처럼 기구가 화면 밖일 때 시작하면 엉덩이 위치를 옛 값으로 읽고, 사람 다리가 패드와 레버에서 어긋난다.
- 이 문제는 2026-12-02 `9d77e7e`에서 `machine.cullingMode = AnimatorCullingMode.AlwaysAnimate`로 고쳤었다. 하지만 2026-12-03 Unity 자동 커밋 `050944a`가 그 줄을 지웠다. main에도 그 줄이 없어서, main도 같은 문제가 있다.

**고친 곳**
- `Assets/script/ExerciseStation.cs` `Begin()`: `machine.enabled = true; machine.speed = 0f;` 바로 위에 `machine.cullingMode = AnimatorCullingMode.AlwaysAnimate;`를 넣었다. 기구 0프레임 자세와 엉덩이 위치가 화면에 보이는지와 상관없이 맞게 된다.
- 태블릿: main의 `76bedba`(태블릿 위치 조정)만 체리픽했다(`8aa0cdc`).
  - `AIGym.unity`의 `TabletStand_*` 11개 위치·각도만 바꾼다. 바꾼 뒤 11개 모두 main과 같다.
  - 새 설문·짝짓기 말고 다른 기능은 가져오지 않았다.
  - 레그 익스텐션 태블릿은 main에서도 위치(-8.4, 0, 8.1)는 그대로이고 각도만 90°에서 165°로 돌렸다. 그래도 가리면 위치를 따로 옮겨야 한다.
- 플레이로 확인하지는 않았다. 다시 빌드한 `build_web`은 서버에 올리지 않았다.

## 리모컨으로 맞춤 코스(불편 부위 → 추천 결과 → 기구 체험) 가기 (2026-12-17)

**증상**: 큰 화면을 마우스로 누르면 '맞춤 코스 선택' → 불편 부위 선택 → 추천 운동(결과 창) → 코스 시작이 정상이다. 아이패드 리모컨(서버 `~/public/remote` = `Tools/remote2`)으로는 그 화면으로 가지 못했다.

**원인** (리모컨 페이지가 아니라 게임 쪽 `GymRemoteController`가 보내는 화면 문제)
- 리모컨이 모르는 type(다중 선택 등)은 없다. 리모컨은 `PublishUi`가 보내는 `step`·`title`·`sub`·`options`(버튼 목록)만 그린다.
- 예전 흐름은 다음과 같았다.
  1. `gym_parts`에서 `part_survey`를 누른다.
  2. `DismissOnboardingIfNeeded()` → `DoorSurvey.StartFreeExplore()`가 큰 화면 온보딩(설문) 창을 닫고 자유 탐색 모드로 바꾼다.
  3. 리모컨에만 `gym_survey`(pain_* 5개, 한 개 고르기)가 뜬다.
  4. 부위를 누르면 `StartRoute` → `DoorSurvey.StartRouteFor`가 결과 창 없이 바로 코스를 시작한다.
- 그래서 큰 화면에는 설문 창·추천 결과 창이 한 번도 뜨지 않고, 리모컨에도 '추천 운동' 단계가 없었다. 큰 화면과 리모컨의 흐름이 서로 달랐다.

**고친 곳** (게임 쪽에서 버튼을 보내는 방식으로 맞췄다)
- `DoorSurvey.cs`: 리모컨용 입구 3개와 도우미 1개를 넣었다.
  - `OpenSurveyFromRemote()`: 큰 화면 `Btn_ReopenSurvey` OnClick과 같은 순서다. 운동을 조용히 끝내고 `OnBoardCanvas`를 켠 뒤, `WelcomePopup`·`ResultPopup`을 끄고 `SurveyPopup`을 켠다.
  - `ShowResultFromRemote(pain, out title)`: 큰 화면 '분석받기'(`OnClickAnalyze`)와 같이 `BuildRoute`로 코스를 만들고, 결과 창(`ResultPopup`)에 제목·코스·안내를 채워 띄운다. 큰 화면에서 눌러 둔 선택은 지운다.
  - `StartRouteFromRemote()`: 결과 창의 '추천 코스로 시작하기'(`StartRecommendedRoute`)와 같다.
  - `ShowOnly(popup)`: 온보딩 창 안에서 Welcome·설문·결과 중 하나만 켠다.
- `GymRemoteController.cs`
  - `part_survey`: 큰 화면 설문 창을 열고 리모컨 `gym_survey`를 보인다. 큰 화면 창을 닫지 않는다.
  - `pain_*`: `ShowRouteResult`로 큰 화면에 결과 창을 띄우고, 리모컨에 새 화면 `gym_result`를 보낸다.
    - 제목은 코스 제목, 부제는 '기구 → 기구 → …'다.
    - 버튼은 `route_start` '추천 코스로 시작하기'와 `part_survey` '← 다시 고르기'다.
    - 결과 창이 없으면 예전처럼 바로 코스를 시작한다.
  - `route_start`: 코스를 시작하고 `gym_route`를 보인다. 거기서 '이 기구 체험하기'(`start_ex`)를 누를 수 있다.
  - `pain_none`, `back_parts`: 열어 둔 설문·결과 창을 닫고(자유 탐색) 부위 화면으로 간다.
- `Tools/remote2/remote2.js`: 시험 모드에 `?demo=survey`, `?demo=result`만 더했다. 화면 그리기 코드는 고치지 않았다.
- 확인한 것
  - WebGL 빌드에서 컴파일 오류가 없다.
  - `?demo=` 데이터 5개(parts, intro, measure, survey, result)가 버튼 7개 이하이고, '메인으로'가 보이는 화면과 숨는 화면이 맞다.
- 확인하지 못한 것
  - 이 PC에 Playwright가 없고 로컬 서버도 막혀서, 리모컨 화면을 브라우저로 열어 보지 못했다.
  - 큰 화면과 아이패드를 함께 쓰는 실제 동작도 플레이로 보지 않았다.

## 운동 완료 리모컨 화면에서 '의자 앉았다 일어나기' 뺌 (2026-12-17)

- 고친 곳: `GymRemoteController.ShowGymBenefit()`(`gym_benefit`)에서 `go_squat` 버튼을 뺐다. 이제 버튼은 `계속 둘러보기` 하나다.
- 이유: 큰 화면 `WorkoutBenefitPopup`에는 닫기 버튼 하나뿐이라 리모컨과 달랐다. 기구 운동을 막 끝낸 화면에서 다른 씬(SquatStation)으로 바로 넘어가는 것도 흐름에 맞지 않았다.
- 의자 체험은 부위 화면에서 고를 수 있다. 처음으로 가려면 맨 위 `메인으로`를 누른다.
- `remote-parts-buttons`에도 같은 줄을 고쳤다.

## 서버 배포: 리모컨 맞춤 코스·앉는 자세·태블릿 (2026-12-17 05:25 KST)

- 올린 빌드: `737d88d`. `6def31c`(리모컨 부위 선택 → 추천 결과, `99ad1f9` 앉는 자세, `8aa0cdc` 태블릿)에 운동 완료 화면 '의자 앉았다 일어나기' 버튼 빼기를 더한 것이다.
  - `6def31c`만으로 만든 빌드는 다음 빌드(`737d88d`)가 `build_web`에 덮어써서 남아 있지 않았다. 형진 확인을 받고 `737d88d`로 올렸다.
  - 빌드 결과: Unity 6000.6.8f1 batchmode, 컴파일 오류 0개, 성공(90.2 MB 보고, `build_web` 74 MB).
- 백업: `~/backups/2026-12-17_0525_before-survey-remote/`에 `seowon`, `remote`를 통째로 복사하고 `diff -rq`로 같은지 확인했다. 기존 백업은 건드리지 않았다.
- 키 검사: 키가 든 것은 `miri/config.js`의 Firebase 웹 설정 `apiKey`뿐이었다. 이 값은 원래 공개되는 값이고, Gemini 키는 없었다. `remoteUrl`은 `.../s202210674/remote/`이다.
- 올린 것
  - `build_web`(`index.html`, `Build/`, `StreamingAssets/`, `miri/`) → `~/public/seowon`
  - `Tools/remote2`의 `index.html`, `remote2.css`, `remote2.js` → `~/public/remote`
  - 서버 `remote/config.js`는 그대로 뒀다. `remote2.js`는 `./config.js`를 불러온다.
  - `public/remote2`는 만들지 않았다. 홈페이지 파일과 다른 폴더는 건드리지 않았다.
- 확인
  - md5: `seowon` 파일 22개와 `remote` 파일 3개가 로컬과 모두 같았다.
  - curl로 열어 본 결과
    - `/s202210674/seowon/` 200
    - `/s202210674/remote/` 200
    - `remote2.js`, `remote2.css`, `remote/config.js` 200
    - `/s202210674/remote2/` 404
  - 서버 `remote2.js`에 `./config.js`를 불러오는 줄과 `gym_result`가 들어 있다.
- 되돌리기: 백업 폴더의 `seowon`, `remote`를 `~/public/`에 다시 복사한다.
- 남은 확인: 아이패드에서 '맞춤 코스 선택' → 부위 → '추천 코스로 시작하기' → '이 기구 체험하기'가 되는지, 레그 익스텐션 자세와 태블릿 위치가 괜찮은지 실기기에서 본다.

## 리모컨 맞춤 코스에서 기구 시범 영상 보기 (2026-12-17)

**흐름**: 리모컨에서 '맞춤 코스 선택' → 불편한 부위 → 추천 결과(`gym_result`) → '▶ n단계 영상' → 큰 화면에서 시범 영상 재생 → 리모컨 '다시 보기' / '닫기'. 코스를 시작한 뒤에도 현재 단계(`gym_route`)에서 '▶ 시범 영상 보기'를 누를 수 있다.

**영상 파일**
- 위치: `Assets/StreamingAssets/RoutineVideos/{동작 id}.mp4`
  - 형진이 `HomeDemo`가 아니라 기존 `RoutineVideos` 폴더에 넣었다. 그래서 이 폴더를 그대로 쓴다.
  - 옛 이름(`leg_extension_b`, `arm_curl_c` 등) 11개는 지웠다. 그중 10개는 내용이 같고 이름만 바뀐 것이다.
- 파일 12개: `leg_ext`, `arm_curl`, `chest`(새 영상), `adduct`, `lat`, `leg_curl`, `pullup`, `chair_stand`(새 영상), `leg_press`, `v_squat`, `bench_press`, `stair_climber`
  - 합계 약 49 MB이고, 가장 큰 파일은 6.4 MB다. GitHub 한 파일 한도 100 MB 안이다.
- 새 id 4개(`leg_press`, `v_squat`, `bench_press`, `stair_climber`)는 이미 맞춤 코스 단계 이름(파워 레그프레스, V-스쿼트, 플레이트 로디드 벤치프레스, 천국의 계단)과 연결된다.
- `chair_stand`(의자 앉았다 일어나기)는 맞춤 코스 단계가 아니라 연결하지 않았다. 'GX룸 의자 스트레칭'은 다른 동작이다. `pullup`은 자유 탐색 기구라서 코스에는 나오지 않는다.

**고친 곳**
- `DoorSurvey.cs`
  - `MachineClips`를 새 파일 이름으로 바꿨다. 기존 큰 화면 '루틴 영상보기'(웹 팝업으로 이어 재생)도 새 파일을 쓴다.
  - `ClipFor(step)`를 더했다. 코스 단계 이름을 영상 id로 바꾸고, 영상이 없으면 null을 준다.
- `HomeDemoPlayer.cs`: main에서 가져왔다. 안내 문구만 '시범 영상은 아직 준비 중이에요.'로 줄였다. `VideoPlayer`가 StreamingAssets 주소를 RawImage에 반복 재생하고, 파일이 없거나 재생에 실패하면 안내 문구를 보인다.
- `DemoVideoPanel.cs`(새 파일): 영상 창을 열고(`Show`), 다시 보고(`Replay`), 닫는다(`Close`, `Closed` 이벤트).
- 씬 `AIGym.unity`에 `DemoVideoCanvas`를 더했다.
  - 구성: 정렬 500, `Panel_DemoVideo`(처음에는 꺼짐), 제목, 영상, 안내 문구, `Btn_Replay`/`Btn_Close`
  - 두 버튼의 OnClick은 `DemoVideoPanel.Replay`/`Close`에 연결했다.
  - `Assets/Editor/DemoVideoUiBuilder.cs`(메뉴 Tools > 미리와봄 > 시범 영상 창 만들기)로 한 번 만들어 씬에 저장했다. 실행 중에 UI를 만들지 않는다.
- `GymRemoteController.cs`
  - `gym_result`
    - 부제: 루틴 '1. 가슴 밀기 · 2. …'
    - 버튼: '추천 코스로 시작하기', 영상이 있는 단계마다 '▶ n단계 영상'(`video_{n-1}`), '← 다시 고르기'
    - 버튼은 7개 이하다.
  - `gym_route`: 영상이 있으면 '▶ 시범 영상 보기'(`video_cur`)를 더한다.
  - 새 화면 `gym_video`: '다시 보기'(`video_replay`)와 '닫기'(`video_close`)가 있다. 닫으면 앞 화면(결과 또는 코스 단계)으로 돌아간다. 큰 화면 '닫기'를 눌러도 리모컨이 같이 돌아간다.
- `Tools/remote2/remote2.js`: `?demo=result`에 영상 버튼을 넣고 `?demo=video`를 더했다.

**빌드**
- Unity 6000.6.8f1 batchmode로 빌드했다. 컴파일 오류 0개, 성공(98.5 MB 보고, `build_web` 82 MB, 영상 12개 포함).
- 앞 빌드보다 약 8 MB 늘었다. 늘어난 만큼은 새 영상 `chest`, `chair_stand`다.

**확인하지 못한 것**
- 플레이와 실기기 확인은 하지 않았다. 볼 것:
  - 영상이 재생되는지, 특히 아이패드·크롬에서 소리 없는 자동 재생이 되는지
  - 영상 창이 결과 창과 코스 카드 위에 바르게 뜨는지
- 리모컨 화면은 `?demo=` 데이터만 node로 확인했다. 이 PC에는 Playwright가 없어서 브라우저로 열어 보지 못했다.

## 서버 배포: 시범 영상 (2026-12-17 05:39 KST)

- 올린 빌드: `557c7f6`(시범 영상 기능, 영상 12개 포함, `build_web` 82 MB)
- 백업: `~/backups/2026-12-17_0539_before-demo-video/`에 `seowon`, `remote`를 통째로 복사하고, `diff -rq`로 같은지 확인했다.
- 키 검사: 키가 든 것은 `miri/config.js`의 Firebase `apiKey`뿐이었고, Gemini 키는 없었다. `remoteUrl`은 `.../s202210674/remote/`이다.
- 올린 것
  - `build_web` → `~/public/seowon`
  - `Tools/remote2`의 파일 3개 → `~/public/remote` (서버 `config.js`는 그대로 뒀다)
  - `public/remote2`는 만들지 않았다. 홈페이지 파일은 건드리지 않았다.
- 확인
  - md5: `seowon` 파일 23개와 `remote` 파일 3개가 로컬과 모두 같았다.
  - curl로 열어 본 결과
    - `/seowon/` 200
    - `RoutineVideos/leg_ext.mp4` 200
    - `RoutineVideos/chair_stand.mp4` 200
    - `/remote/`, `remote2.js`, `remote2.css` 200
    - `/remote2/` 404
- 남은 것
  - 서버 `seowon/StreamingAssets/RoutineVideos`에 남아 있던 옛 이름 영상 11개(`*_a/_b/_c.mp4`)는 형진 확인 뒤 지웠다(05:4x). 지우기 전에 백업 폴더의 같은 파일과 `cmp`로 같은지 확인했고, 새 이름 12개만 남았다.

## 시범 영상 창을 큰 화면·리모컨 하나로 맞춤 (2026-12-17)

- **증상:** 형진 확인 결과, 큰 화면과 리모컨의 영상과 UI가 달랐다.
  - 큰 화면 결과 창 '루틴 영상보기'는 예전 웹 팝업(jslib, 코스 전체를 이어서 재생)을 열었다.
  - 리모컨 '▶ n단계 영상'은 새 Unity 창(한 단계만, 다시 보기/닫기)을 열었다.
  - 루틴 글자도 달랐다. 큰 화면은 `1단계 · 앉아서 가슴 운동 (체스트프레스)`, 리모컨은 `1. 앉아서 가슴 운동`이었다.
  - 시작 버튼 문구도 달랐다. 큰 화면은 '추천 코스 시작하기', 리모컨은 '추천 코스로 시작하기'였다.
- **고친 것: Unity 창 하나로 통일했다.**
  - `DemoVideoPanel`
    - 코스 목록을 받아 영상 있는 단계를 차례로 보여 준다.
    - 버튼: `< 이전 단계 / 다시 보기 / 다음 단계 > / 닫기`
    - 첫 단계에서는 이전 단계 버튼을, 마지막 단계에서는 다음 단계 버튼을 끈다.
    - `Changed` 이벤트가 있다.
  - `DemoVideoUiBuilder`로 `DemoVideoCanvas`를 다시 만들었다. 버튼 4개는 OnClick을 `Prev/Replay/Next/Close`에 연결했다.
  - `DoorSurvey`
    - `OpenRoutineVideo`(큰 화면 '루틴 영상보기')가 먼저 `OpenCourseVideo(0)`로 Unity 창을 연다. 창이 없을 때만 예전 웹 팝업을 연다.
    - `RouteLines()`는 결과 창 루틴 글자와 같은 줄들을 준다.
  - `GymRemoteController`
    - `gym_result`
      - 부제: `RouteLines()`
      - 버튼: '추천 코스 시작하기', '루틴 영상보기'(`video_course`), '← 다시 고르기'
    - `gym_route`: '루틴 영상보기'(`video_cur`)는 지금 단계부터 보여 준다.
    - `gym_video`: 영상 창 버튼과 같은 이름·순서다(`video_prev/replay/next/close`). 큰 화면에서 열거나 넘기거나 닫아도 `Changed`/`Closed`로 리모컨이 따라간다.
    - 단계별 `video_{n}` 버튼은 없앴다.
  - `Tools/remote2`
    - `remote2.css` `.sub`에 `white-space: pre-line`을 더했다. 루틴을 줄마다 보이게 하려는 것이다.
    - `remote2.js`의 `?demo=result`, `?demo=video`를 새 버튼에 맞췄다.

## 서버 배포: 영상 창 통일 (2026-12-17 05:57 KST)

- 올린 빌드: `464c7fa`(컴파일 오류 0개, 98.5 MB)
- 백업: `~/backups/2026-12-17_0557_before-video-unify/`. `diff -rq`로 같은지 확인했다.
- 키 검사: 키가 든 것은 Firebase `apiKey`뿐이었고, Gemini 키는 없었다. `remoteUrl`은 `/s202210674/remote/`이다.
- 올린 것: `build_web` → `~/public/seowon`, `Tools/remote2` 파일 3개 → `~/public/remote`
- 확인
  - md5: 모두 로컬과 같았다.
  - curl: `/seowon/`, `chest.mp4`, `/remote/`, `remote2.js`, `remote2.css`는 200, `/remote2/`는 404
- 확인하지 못한 것: 이번 빌드는 브라우저로 열어 보지 않았다.

## 루틴 영상보기를 예전 웹 팝업으로 되돌리고 리모컨도 그 팝업으로 통일 (2026-12-17)

- 형진 요청: Unity 영상 창은 딱딱하다. 예전 '루틴 영상보기'(웹 팝업)로 되돌리고, 다시 보기를 넣는다.
- 되돌린 것
  - `AIGym.unity`를 영상 창을 넣기 전(`737d88d`)으로 되돌렸다. 바뀐 것은 `DemoVideoCanvas`뿐이었다.
  - `DemoVideoPanel.cs`, `DemoVideoUiBuilder.cs`, `HomeDemoPlayer.cs`를 지웠다.
  - `DoorSurvey.OpenRoutineVideo`는 다시 웹 팝업(`BuildCoursePlaylist` → `OpenYouTubeModal`)을 연다.
- `YouTubeModal.jslib`
  - 버튼 줄은 `< 이전 / 단계 이름 / 다시 보기 / 다음 >`이다. '다시 보기'는 새로 넣은 버튼이다.
  - 열림, 단계 바뀜, 닫힘마다 `MiriBridge.OnVideoModal`로 상태(JSON)를 알린다.
  - `YouTubeModalCommand(prev|replay|next|close)`로 리모컨이 팝업 버튼을 대신 누른다.
- 리모컨(`GymRemoteController`)
  - `gym_result` '루틴 영상보기'(`video_course`)는 큰 화면 결과 창 버튼과 같은 팝업을 연다.
  - `gym_video`는 팝업 버튼과 같은 이름이다: `< 이전`, `다시 보기`, `다음 >`, `닫고 헬스장으로 돌아가기`.
  - 큰 화면에서 넘기거나 닫아도 리모컨이 따라간다.
  - 큰 화면 코스 카드에 영상 버튼이 없어서 `gym_route`의 영상 버튼을 뺐다.
- 빌드: 컴파일 오류 0개, 98.4 MB

## 리모컨 불편 부위 여러 개 선택 + 분석받기 (2026-12-17)

- **증상:** 큰 화면 설문은 여러 개를 고를 수 있는데, 리모컨은 하나를 누르면 바로 결과로 갔다(`pain_back` 등 → `ShowResultFromRemote`).
- **고친 것:** 리모컨이 큰 화면 설문 버튼을 그대로 누른다. 그래서 규칙이 같다(여러 개 선택, '불편한 곳 없음' 단독, 아무것도 안 고르면 안내).
- `DoorSurvey.cs`
  - `SurveyOptions()`: 설문 창에서 OnClick이 `ToggleOptionButton`인 버튼의 문구와 켜짐 상태를 준다.
  - `ToggleSurveyFromRemote(i)`, `AnalyzeFromRemote()`: 큰 화면 버튼과 같은 함수(`ToggleOptionButton`, `OnClickAnalyze`)를 부른다.
  - `SurveyChanged` 이벤트: 토글할 때와 분석받기의 결과·자유 탐색·안내 분기마다 알린다. 큰 화면 마우스로 눌러도 알린다.
  - `SurveyShown`, `ResultShown`, `PickWarningOn`, `ResultTitle`을 더했다.
  - `ShowResultFromRemote`(하나만 골라 바로 결과)를 지웠다.
- `GymRemoteController.cs`
  - `gym_survey`
    - 버튼: `pain_0`~`pain_4`(큰 화면 문구, 켜지면 `✓ `), '분석받기'(`analyze`), '← 뒤로'
    - 부제: 평소에는 '여러 개 골라도 돼요 · 다 고르면 분석받기', 아무것도 안 고르고 분석받기를 누르면 '불편한 곳을 하나 골라 주세요'
  - `OnSurveyChanged`가 큰 화면 상태를 보고 리모컨 화면을 고른다.
    - 결과 창이 떠 있으면 `gym_result`
    - 설문 창이 떠 있으면 `gym_survey`
    - 둘 다 아니면(자유 탐색) 부위 화면
  - 옛 `pain_back`~`pain_none` 처리, `ShowRouteResult`, `StartRoute`를 지웠다.
- `Tools/remote2/remote2.js`: `?demo=survey`를 새 버튼으로 바꿨다. `analyze`는 노란색으로 보이게 했다.

## 손가락 클릭(웹캠 손 커서) 기능 뺌 (2026-12-17)

- **이유:** 아이패드 리모컨으로 진행하는데, 큰 화면 앞에서 손을 들면 웹캠이 손을 잡아 버튼이 저절로 눌렸다(간섭).
- **무엇이었나:** 씬에 저장된 오브젝트가 아니었다.
  - Unity: `Assets/Scripts/Squat/Bridge/HandCursor.cs`
    - 실행할 때 `RuntimeInitializeOnLoadMethod`로 `MiriHandCursor` 오브젝트를 스스로 만든다(DontDestroyOnLoad).
    - 손이 버튼 위에 1.5초 머물면 `onClick`, 에디터 F4 시험 모드도 있었다.
  - 웹: `WebGLTemplates/MiriSquat/miri/pose_runner.js`
    - 스쿼트 씬이 아닐 때도 웹캠 포즈 인식을 `handFps`(15)로 돌렸다.
    - `extractHand` 결과를 `SendMessage("MiriHandCursor", "OnHand", ...)`로 보냈다.
  - 설정: `miri/config.js`의 `handCursor`, `handFps`
- **바꾼 것**
  - `HandCursor.cs`(+ `.meta`)를 지웠다.
  - `pose_runner.js`에서 손 전송(`sendHand`)과 스쿼트 씬 밖 추론을 뺐다. 이제 SquatStation에서만 포즈 인식을 돌린다.
  - `config.js`에서 `handCursor`, `handFps`를 지웠다.
  - `pose_core.js`의 `extractHand`는 쓰는 곳이 없지만 남겨 두었다(`Tools/pose_test`와 같은 파일 모양 유지).
- **그대로 둔 것**
  - 카메라 코칭: SquatStation의 `OnPose` 자세 인식, 미리보기, `PoseBridge`
  - 아이패드 리모컨: Firebase, `RemoteBridge`, `GymRemoteController`
- **서버에 올릴 때:** 서버의 `miri/config.js`에 `handCursor: true`가 남아 있어도 이제 읽지 않는다. `pose_runner.js`를 새 것으로 바꿔야 손 전송이 멈춘다(옛 것이 남으면 없는 `MiriHandCursor`로 보내 콘솔 오류가 난다).
- **확인하지 못한 것:** 클라우드 세션에서 고쳐 Unity 컴파일·WebGL 빌드·브라우저 확인은 하지 않았다.

## 기구 운동 중 사람 손이 바에 안 닿음 (2026-12-19)

**증상**: 맞춤 코스·리모컨으로 등 당기기(랫풀다운)를 시작하면 사람이 의자 앞·아래쪽에 앉아 두 팔만 허공으로 들고, 바(손잡이)는 위에 따로 오르내렸다.

**원인**: 2026-12-17에 고친 기구 Animator 문제와 같다. 이번에는 사람(`Player_Bomio`) Animator다. 이 Animator도 `CullUpdateTransforms`라서, `Begin()`이 시작할 때 몸이 화면에 안 보이면(1인칭) `playerAnim.Update(0f)`가 뼈를 움직이지 않는다. 그래서 서 있는 자세의 엉덩이 위치로 사람 자리를 잡았다.

**고친 곳**: `ExerciseStation.Begin()`에서 사람 Animator를 `AlwaysAnimate`로 바꾸고, `End()`에서 원래 값으로 되돌린다.

**확인**: batch 모드 플레이 테스트로 기구 17대를 차례로 리모컨 방식(`StartFromRemote`)으로 시작했다. 모두 바가 0~1까지 움직였고 횟수가 올라갔다. 사람 손과 시범자 손의 차이는 최대 18 cm였다(랫풀다운 고치기 전 약 50 cm, 고친 뒤 6 cm). 끝나면 Animator가 `CullUpdateTransforms`로 돌아온다. WebGL은 다시 빌드하지 않았다.

**참고**: `GymUI` 오브젝트에 `machine`이 비어 있는 `ExerciseStation`(랫풀다운)이 하나 더 있다. `machine`이 없으면 `Update`가 바로 끝나서 지금은 문제가 없다.
