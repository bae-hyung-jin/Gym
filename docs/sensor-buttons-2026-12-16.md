# 의자·주먹 쥐기 버튼 시연용으로 열기 (2026-12-16)

브랜치 `claude/gym-parts-grip-button`. 18:42에 서버에 올린 빌드의 코드(`local/build-grip-on-pr8`의 `000e4fd`)에서 시작했어요.
그래서 #9(4자리 번호·QR)와 새 설문은 들어 있지 않아요. 그 뒤 커밋 `29f17a8`(태블릿 위치 조정)도 빠져 있어요.

## 바꾼 것

| 곳 | 내용 |
|---|---|
| `Assets/Scenes/intro.unity` | 첫 화면 `Btn_SquatStation`의 Button **Interactable 켬**, 자식 `ComingSoonBadge` 끔. 리모컨 첫 화면에도 의자 버튼이 다시 나와요(`IntroOptions`가 Interactable을 따라요) |
| `Assets/script/GymRemoteController.cs` | 리모컨 "어디 운동 기구를 보실래요?" 화면에 `주먹 꽉 쥐기`(`go_grip`, 메인의 주먹 쥐기와 같은 `GripStation`) 추가. 의자 버튼은 `SquatReadyOnParts`(지금 `true`)로 켜고 끔. `false`로 바꾸면 회색 "준비 중"(`squat_soon`)으로 막히고, 그 코드는 남겨 두었어요 |
| `Tools/remote/remote.js` | 버튼을 7개까지 보여 줌(전에는 6개에서 잘림), `go_grip` 초록색, `squat_soon` 회색으로 눌리지 않게 |
| `Tools/remote/remote.css` | 7개일 때 맨 위 '맞춤 코스 선택'을 한 줄 전체로, 나머지 2개씩. 회색 `soon` 버튼 모양 |

- "어디 운동 기구를 보실래요?" 화면은 **리모컨(아이패드) 페이지**예요. 버튼 목록은 큰 화면 Unity의 `GymRemoteController.ShowGymParts()`가 보내요. `GymRemoteController`는 씬에 없고 코드가 만들어서, 인스펙터 대신 코드의 `SquatReadyOnParts`로 바꿔요.
- 허벅지 센서는 그대로 꺼져 있어요(`SquatStation`·`GripStation` 씬의 `ExperienceFlow.useThighSensor: 0`). 의자 체험은 웹캠만으로 해요.
- 헬스장 GX룸·운동 완료 화면의 `의자 앉았다 일어나기` 버튼은 원래대로예요.

## 서버에 올린 것

- 20:07 주먹 쥐기 버튼(의자는 준비 중)을 올렸어요. 백업은 `~/backups/seowon-before-gripparts-20261216.tar.gz`예요.
- 20:18 의자도 켠 빌드를 다시 올렸어요. 백업은 `~/backups/seowon-before-squaton-20261216.tar.gz`예요.
- 바꾼 파일은 `public/seowon/Build/`(빌드 4개)와 `public/remote/remote.js`·`remote.css`뿐이에요. `seowon/index.html`, `StreamingAssets`, `miri/`, 리모컨 `index.html`·`config.js`, 홈페이지 파일은 해시가 그대로예요.
- 새로 만든 빌드의 `miri/speech.js`는 서버 것과 달라요. 하지만 `miri/`는 올리지 않았어요(서버 `miri/`는 12-03 판 그대로).
- 20:47 리모컨 버튼을 큰 화면과 같게 맞춘 빌드를 올렸어요([remote-screens.md](remote-screens.md)). 백업은 `~/backups/seowon-before-remotematch-20261216.tar.gz`예요.
- 되돌리기: `cd ~/public && rm -rf seowon remote && tar xzf ~/backups/seowon-before-gripparts-20261216.tar.gz`(18:42 빌드 + 12-05 리모컨으로)

## 확인한 것 (헤드리스 Chrome)

실제 `station1`을 덮지 않게, 실제 서버 파일을 쓰되 브라우저에서 `config.js`의 `stationId`만 시험 경로로 바꿨어요. 시험 경로는 끝나고 지웠어요.

- 큰 화면 첫 화면: `의자 앉았다 일어나기`, `주먹 꽉 쥐기`가 둘 다 초록색이고 "준비 중" 배지가 없어요. 직접 클릭하면 각각 의자 체험 안내 화면과 주먹 쥐기(센서 붙이기) 화면으로 가요.
- 리모컨 첫 화면: `체험 시작하기`, `의자 앉았다 일어나기 (AI 코칭)`, `주먹 꽉 쥐기 (근력센서)`가 보여요.
- 리모컨 부위 화면: 7개 버튼이 보이고 맨 아래 줄에 `의자 앉았다 일어나기`, `주먹 꽉 쥐기`가 나란히 있어요(둘 다 초록). 누르면 각각 의자 체험과 주먹 쥐기로 가요.
- 의자를 막은 판(20:07)에서는 `준비 중`을 눌러도 아무 일이 없었어요.
- 확인 못 한 것: 실제 아이패드·웹캠으로 앉았다 일어나기 끝까지, 실제 근력센서
