# 미리와봄 라즈베리파이5 키오스크 배포 가이드 (P7)

## 1. 사전 준비
- **OS**: Raspberry Pi OS 64-bit (Desktop)
- **WebGL 빌드 만들기** (`Assets/Editor/BuildWebGL.cs`): 출력은 `Builds/WebGL`(Git에 안 올라감). 템플릿 `MiriSquat`이 `miri/`를 넣는다.
  - 에디터: `Tools > Build WebGL`
  - 명령줄 (Windows, Unity를 닫고 프로젝트 폴더에서):
    ```
    "C:\Program Files\Unity\Hub\Editor\6000.6.7f1\Editor\Unity.exe" -batchmode -quit -projectPath . -buildTarget WebGL -executeMethod BuildWebGL.Build -logFile Builds\webgl_build.log
    ```
  - 선택 인자: `-buildPath <폴더>`, `-noOptimize`(릴리스 최적화 생략), `-development`(개발 빌드). 실패하면 종료 코드 1.
- **WebGL 빌드 복사**: `Builds/WebGL` 폴더 내용을 `~/miriwabom_webgl`에 복사 (`index.html`, `Build/`, `miri/` 포함)
- 실행 권한 부여:
  ```bash
  chmod +x ~/Gym/Tools/pi/start_station.sh ~/Gym/Tools/pi/serve_webgl.py
  ```
- **수동 테스트 실행**:
  ```bash
  ~/Gym/Tools/pi/start_station.sh ~/miriwabom_webgl 8000
  ```

## 2. 부팅 시 자동 실행 (Autostart)
### 방법 A: XDG Autostart (권장, Wayland/X11 공통)
`~/.config/autostart/miriwabom.desktop` 파일을 생성합니다.

```ini
[Desktop Entry]
Type=Application
Name=MiriWaBom Station
Exec=/home/pi/Gym/Tools/pi/start_station.sh /home/pi/miriwabom_webgl 8000
X-GNOME-Autostart-enabled=true
```
*(사용자 이름이 `pi`가 아니면 실제 홈 경로로 수정하세요.)*

### 방법 B: Raspberry Pi OS Bookworm (labwc)
`~/.config/labwc/autostart` 끝에 아래 줄을 추가합니다.
```bash
/home/pi/Gym/Tools/pi/start_station.sh /home/pi/miriwabom_webgl 8000 &
```

## 3. 한국어 음성(TTS) 확인
- 크로미움에서 한국어 `speechSynthesis` 목소리가 없으면 Unity가 `no_korean_voice`를 감지하고 **자막만으로 자동 진행**합니다.
- 필요 시 `espeak-ng` 또는 `speech-dispatcher`를 설치해 테스트할 수 있습니다.

## 4. 성능 측정 및 단계별 최적화 (목표: Unity ≥ 20fps, Pose ≥ 15fps)
키보드 **F3**을 눌러 `DebugOverlay`에서 `Unity FPS`와 `Pose FPS`를 확인합니다. 느리면 아래 순서로 낮춥니다.
1. 모니터 출력 해상도를 `1280×720`으로 낮춤 (라즈베리파이 디스플레이 설정)
2. `miri/config.js`에서 `poseDelegate: "CPU"` 시도 및 `cameraWidth: 320, cameraHeight: 240`, `maxPoseFps: 15`로 조정
3. Unity URP 에셋에서 그림자·후처리(Post-processing) 끄기
4. 3D 허벅지·트레이너 메시 단순화

## 5. 플랜 B: 팀 노트북(맥북)에서 실행
라즈베리파이 성능이 목표에 못 미치면 **같은 WebGL 빌드**를 노트북에서 바로 실행합니다.
```bash
python3 Tools/pi/serve_webgl.py 8000 /path/to/miriwabom_webgl
```
크롬에서 `http://localhost:8000`을 열고 전체 화면(`Cmd+Ctrl+F` 또는 `F11`)으로 전환합니다.
아이패드 리모컨은 Firebase를 통하므로 주소 변경 없이 그대로 동작합니다.

웹캠 손 커서는 스쿼트 씬이 아닐 때도 `handFps`(기본 15)로 포즈 인식을 돌립니다. 라즈베리파이가 느리면 `miri/config.js`에서 `handFps`를 10으로 낮추거나 `handCursor: false`로 끕니다.

## 6. 예비 라즈베리파이 SD 카드 복제
설치와 12/16 리허설 검증이 끝나면 라즈베리파이 메뉴의 **Accessories → SD Card Copier**로 예비 MicroSD 카드에 그대로 복제하고 예비 기기에서 부팅을 1회 확인합니다.
