# 유니티 근전도 C# 코드 공부 노트 (2026-12-22)

ESP32가 Firebase로 보낸 근전도 값을 유니티가 받아서 **막대(%)**와 **힘 조절 점수**로 바꾸는 코드를 한 덩어리씩 설명했어요.
아두이노 쪽은 [ESP32-근전도-아두이노-코드-공부.md](ESP32-근전도-아두이노-코드-공부.md), 작업 과정은 [작업정리-2026-12-21-근전도-무선.md](작업정리-2026-12-21-근전도-무선.md)를 보세요.
코드는 이 문서를 쓴 시점의 일부를 옮긴 것이고, 실제 파일이 원본이에요.

## 0. 먼저 알아 둘 것

### 언어: 유니티는 C#, 아두이노는 C++

둘 다 C 언어에서 나와서 `if`, `for`, `while`, `{ }`, 세미콜론(`;`)이 거의 같아요. 다른 점만 보면:

| | 아두이노 (C++) | 유니티 (C#) |
|---|---|---|
| 기본 뼈대 | `setup()` 한 번, `loop()` 반복 | `Awake()`·`Start()` 한 번, `Update()` 매 화면(프레임)마다 |
| 숫자 | `int`, `float` | `int`, `float` (끝에 `f`: `0.15f`) |
| 글자 | `String` | `string` |
| 메모리 | 직접 신경 씀 | 알아서 정리(가비지 컬렉션) |
| 묶음 | `struct` | `class`(대부분), `struct` |
| 기다리기 | `delay()`, `vTaskDelay()` | 코루틴 `yield return` (아래 설명) |

그래서 순서는 **C# 기초 → 유니티 기본(MonoBehaviour)** 이 좋아요. C를 따로 먼저 배울 필요는 없어요.

### 유니티 스크립트의 기본 뼈대

```csharp
public class 이름 : MonoBehaviour   // 게임 오브젝트에 붙일 수 있는 스크립트
{
    [SerializeField] float 값 = 1f;   // 인스펙터 칸으로 보이는 변수
    void Awake()  { }   // 만들어질 때 한 번 (가장 먼저)
    void Start()  { }   // 첫 화면 전에 한 번
    void Update() { }   // 화면이 그려질 때마다 (1초에 30~60번)
}
```

- `[SerializeField]`: 인스펙터에 칸이 생겨요. **씬에 저장된 칸 값이 코드에 적은 값보다 우선**이에요. 그래서 코드를 고쳐도 인스펙터 값은 손으로 바꿔야 할 때가 있어요
- `[Header]`, `[Tooltip]`: 인스펙터에 제목·설명을 달아요

### 전체 흐름

```
Firebase (stations/station1/emg = {"l":12,"r":5,"ms":...})
  ├─ WebGL 빌드: firebase_link.js → SendMessage("MiriBridge","OnEmg", json) → PoseBridge.OnEmg
  └─ 에디터:     PoseBridge.EditorStreamRealEmg (Firebase 스트림 직접 받기)
        ↓ InjectEmg → EmgReceived 이벤트
  MuscleActivation : 센서 숫자 → 0~1 (휴식·최대 보정, 부드럽게)
        ↓ NormalizedLeft
  GripCoach : 막대 표시, 단계 진행, 힘 조절 점수
```

| 파일 | 역할 |
|---|---|
| `Assets/Scripts/Squat/Data/EmgFrame.cs` | 값 하나를 담는 그릇 |
| `Assets/Scripts/Squat/Bridge/PoseBridge.cs` | 바깥(웹·Firebase)에서 값 받기 |
| `Assets/Scripts/Squat/Core/MuscleActivation.cs` | 0~1로 바꾸기, 보정, 끊김 판단 |
| `Assets/Scripts/Squat/Core/GripCoach.cs` | 주먹 쥐기 체험 진행과 점수 |

## 1. 값을 담는 그릇: EmgFrame

```csharp
using System;

namespace MiriSquat
{
    // [추가] Firebase/ESP32에서 OnEmg로 넘어오는 고정 JSON 구조
    [Serializable]
    public struct EmgFrame
    {
        public float l;  // 왼쪽 채널(GPIO34) 근전도 엔벨로프 (0~4095). 허벅지 또는 주먹 쥐기용 아래팔 센서
        public float r;  // 오른쪽 채널(GPIO35) 근전도 엔벨로프 (0~4095)
        public long ms;  // ESP32 millis()
    }
}
```

- `struct`: 값 몇 개를 묶은 작은 그릇. ESP32가 보내는 JSON `{"l":..,"r":..,"ms":..}`과 **이름이 똑같아야** 자동으로 채워져요
- `[Serializable]`: 유니티의 `JsonUtility`가 JSON 글자를 이 그릇으로 바꿀 수 있게 하는 표시
- `namespace MiriSquat`: 우리 코드끼리 이름이 겹치지 않게 묶는 성(姓) 같은 것

## 2. 값 받기: PoseBridge

### 2-1. WebGL 빌드에서 받는 입구

```csharp
public void OnEmg(string json)
{
    if (string.IsNullOrEmpty(json)) return;
    try
    {
        var frame = JsonUtility.FromJson<EmgFrame>(json);
        InjectEmg(frame);
    }
    catch (Exception e)
    {
        Debug.LogWarning($"[PoseBridge] OnEmg 파싱 실패: {e.Message}");
    }
}
```

```csharp
public void InjectEmg(EmgFrame frame)
{
    LastEmg = frame;
    lastEmgTime = Time.unscaledTime;
    EmgReceived?.Invoke(frame);
}
```

- 웹 페이지의 자바스크립트(`firebase_link.js`)가 `SendMessage("MiriBridge", "OnEmg", 글자)`를 부르면 이 함수가 실행돼요. 그래서 씬에 **MiriBridge라는 이름의 오브젝트**가 있어야 해요
- `JsonUtility.FromJson<EmgFrame>(json)`: JSON 글자 → EmgFrame 그릇
- `try { } catch { }`: 이상한 글자가 와도 게임이 멈추지 않게 오류를 잡아요
- `EmgReceived?.Invoke(frame)`: **이벤트**. "값 왔어요!" 하고 듣고 있는 모든 스크립트(MuscleActivation 등)에 알려 줘요. `?.`는 "듣는 사람이 없으면 그냥 넘어가"라는 뜻

### 2-2. 에디터에서 Firebase 스트림 직접 받기

에디터에는 웹 페이지가 없어서 Firebase를 직접 읽어요. 처음엔 0.2초마다 물어봤는데(폴링) 요청 한 번이 오래 걸려 실제로는 0.5~0.7초에 한 번만 바뀌었어요. 그래서 **Firebase가 바뀔 때마다 밀어 주는 스트림(SSE)**으로 바꿨어요. Firebase는 이런 줄을 계속 보내요:

```
event: put
data: {"path":"/","data":{"l":11,"ms":261168,"r":3}}
```

```csharp
class SseLineHandler : DownloadHandlerScript
{
    readonly StringBuilder pending = new StringBuilder();
    readonly Action<string> onData;
    public bool GotAny { get; private set; }

    public SseLineHandler(Action<string> onData) : base(new byte[4096])
    {
        this.onData = onData;
    }

    protected override bool ReceiveData(byte[] bytes, int length)
    {
        if (bytes == null || length <= 0) return true;
        pending.Append(Encoding.UTF8.GetString(bytes, 0, length));
        while (true)
        {
            string text = pending.ToString();
            int nl = text.IndexOf('\n');
            if (nl < 0) break;
            string line = text.Substring(0, nl).TrimEnd('\r');
            pending.Remove(0, nl + 1);
            if (line.StartsWith("data:"))
            {
                GotAny = true;
                onData(line.Substring(5).Trim());
            }
        }
        return true;
    }
}
```

- `DownloadHandlerScript`를 상속(`:`)해서 "받는 중간중간" 글자를 처리해요. 보통 다운로드는 다 받은 뒤에야 볼 수 있어서 끝없이 오는 스트림엔 맞지 않아요
- `StringBuilder pending`: 덜 온 줄을 모아 두는 곳. 줄바꿈(`\n`)이 오면 한 줄로 잘라 `data:`로 시작하는 줄만 넘겨요
- `Action<string> onData`: "줄이 오면 이 함수를 불러 줘"라고 함수를 변수처럼 넘긴 것

```csharp
IEnumerator EditorStreamRealEmg()
{
    long lastMs = long.MinValue;
    bool first = true;
    Debug.Log($"[PoseBridge] 에디터에서 실제 근전도 스트림 시작: {editorEmgUrl}");

    void HandleData(string json)
    {
        // 연결 유지용 "null"과 일부만 바뀐 값(path가 "/"가 아님)은 건너뛴다. ESP32는 항상 전체를 PUT한다
        if (string.IsNullOrEmpty(json) || json == "null") return;
        SseMessage msg;
        try { msg = JsonUtility.FromJson<SseMessage>(json); }
        catch (Exception) { return; }
        if (msg.path != "/") return;
        var frame = msg.data;
        // 처음 받는 값은 예전에 남아 있던 값일 수 있어 기준으로만 쓴다
        if (first) { lastMs = frame.ms; first = false; return; }
        if (frame.ms == lastMs) return;
        lastMs = frame.ms;
        InjectEmg(frame);
    }

    while (editorReadRealEmg)
    {
        var handler = new SseLineHandler(HandleData);
        using (var req = new UnityWebRequest(editorEmgUrl, UnityWebRequest.kHttpVerbGET, handler, null))
        {
            req.SetRequestHeader("Accept", "text/event-stream");
            req.timeout = 0; // 스트림은 계속 열려 있어야 한다
            yield return req.SendWebRequest();
            // 여기 오면 연결이 끊긴 것. 잠깐 쉬고 다시 연결한다
            if (logIncomingFrames || !handler.GotAny)
                Debug.LogWarning($"[PoseBridge] 근전도 스트림 끊김, 다시 연결: {req.error}");
        }
        yield return new WaitForSecondsRealtime(1f);
    }
}
```

- `IEnumerator` + `yield return`: **코루틴**. 게임을 멈추지 않고 "기다렸다가 이어서 하기"를 할 수 있어요. `yield return req.SendWebRequest()`는 연결이 끝날 때까지 기다려요(스트림이라 보통 계속 열려 있음)
- `void HandleData(...)`: 함수 안에 만든 함수(로컬 함수). 바깥의 `first`, `lastMs`를 같이 써요
- 처음 받은 값은 예전에 남아 있던 값일 수 있어 **기준으로만** 쓰고, 그다음부터 `ms`(ESP32 시간)가 바뀐 것만 넣어요. 그래서 ESP32를 끄면 값이 멈춰요
- 연결이 끊기면 1초 쉬고 다시 연결해요 (`while`)
- `#if UNITY_EDITOR ... #endif`: 에디터에서만 들어가는 코드. 빌드에는 안 들어가요

## 3. 0~1로 바꾸기: MuscleActivation

### 3-1. 설정 칸

```csharp
[Header("▼ [정규화·연결 설정]")]
[Tooltip("값을 부드럽게 만드는 시간(초). 값이 오는 간격과 상관없이 같은 느낌이 나게 시간 기준으로 계산한다. 0이면 받은 값 그대로")]
[SerializeField] float smoothingSeconds = 0.15f;
[SerializeField] float minCalibrationSpan = 30f; // 최소 rest + 30 보장 (2026-12-21 실측: 휴식 약 40, 주먹 쥠 200 이상)
[Tooltip("이 시간 동안 값이 안 오면 끊김으로 본다. WebGL에서는 Firebase로 0.5~1초에 한 번 오므로 3초 이상 (3초보다 작게 넣어도 3초로 씀)")]
[SerializeField] float disconnectTimeoutSeconds = 3.0f;
const float MinDisconnectTimeoutSeconds = 3.0f;
[SerializeField] float defaultRestValue = 5f;   // 보정 전 기본 휴식값 (2026-12-22 잡음 필터 펌웨어, 아래팔 쉴 때 2~8)
[SerializeField] float defaultMaxValue = 100f;  // 보정 전 기본 최대값 (쥘 때 50~100)
```

| 칸 | 뜻 |
|---|---|
| Smoothing Seconds | 막대가 부드럽게 따라가는 시간. 0이면 받은 값 그대로 |
| Min Calibration Span | 휴식~최대 차이가 너무 작으면(잡음뿐이면) 이만큼은 있다고 봄 |
| Disconnect Timeout Seconds | 이 시간 동안 값이 없으면 '센서 확인 중' |
| Default Rest / Max Value | **보정 전**에 0% / 100%로 보는 센서 숫자 |

### 3-2. 값이 올 때마다

```csharp
void OnEmgReceived(EmgFrame frame)
{
    float now = Time.unscaledTime;
    float dt = lastReceiveTime >= 0f ? now - lastReceiveTime : 0f;
    lastReceiveTime = now;
    IsConnected = true;
    RawLeft = frame.l;
    RawRight = frame.r;

    if (restCalibrating)
    {
        restSumL += frame.l;
        restSumR += frame.r;
        restSamples++;
    }

    if (peakCapturing || recording)
    {
        // 연습 또는 측정 중 기존 max보다 큰 값이 들어오면 max 자동 갱신
        if (frame.l > maxL) maxL = frame.l;
        if (frame.r > maxR) maxR = frame.r;
    }

    float spanL = Mathf.Max(minCalibrationSpan, maxL - restL);
    float spanR = Mathf.Max(minCalibrationSpan, maxR - restR);

    float rawNormL = Mathf.Clamp01((frame.l - restL) / spanL);
    float rawNormR = Mathf.Clamp01((frame.r - restR) / spanR);

    // 시간 기준 부드럽게: 값이 0.1초마다 오든 1초마다 오든 같은 반응 속도
    // (예전엔 받을 때마다 30%씩만 따라가서, 0.6초 간격이면 화면이 2초 가까이 늦었다)
    float alpha = (smoothingSeconds <= 0f || dt <= 0f) ? 1f : 1f - Mathf.Exp(-dt / smoothingSeconds);
    NormalizedLeft = alpha * rawNormL + (1f - alpha) * NormalizedLeft;
    NormalizedRight = alpha * rawNormR + (1f - alpha) * NormalizedRight;

    if (recording)
    {
        sumLeft += NormalizedLeft;
        sumRight += NormalizedRight;
        sampleCount++;
        if (NormalizedLeft > PeakLeft) PeakLeft = NormalizedLeft;
        if (NormalizedRight > PeakRight) PeakRight = NormalizedRight;
    }
}
```

- **%(0~1) 계산 공식**: `(지금 값 − 휴식값) ÷ (최대값 − 휴식값)`. 예: 휴식 5, 최대 100, 지금 50 → (50−5)÷95 ≈ 0.47 = 47%
- `Mathf.Clamp01(x)`: 0보다 작으면 0, 1보다 크면 1로 잘라요
- **시간 기준 부드럽게**: `alpha = 1 − e^(−지난시간/0.15)`. 값이 0.1초마다 오든 1초마다 오든 같은 빠르기로 따라가요. 새 값을 `alpha`만큼, 예전 값을 `1−alpha`만큼 섞어요
- `recording`일 때는 평균·최고값도 같이 모아요

### 3-3. 보정(사람마다 0%·100% 다시 재기)

```csharp
public void BeginRestCalibration()
{
    restCalibrating = true;
    peakCapturing = false;
    restSumL = 0f;
    restSumR = 0f;
    restSamples = 0;
}

public void EndRestCalibration()
{
    restCalibrating = false;
    if (restSamples > 0)
    {
        restL = restSumL / restSamples;
        restR = restSumR / restSamples;
    }
    maxL = restL + minCalibrationSpan;
    maxR = restR + minCalibrationSpan;
}

// 연습 1회 동안 최대값 수집
public void BeginPracticePeakCapture()
{
    peakCapturing = true;
}

public void EndPracticePeakCapture()
{
    peakCapturing = false;
    maxL = Mathf.Max(maxL, restL + minCalibrationSpan);
    maxR = Mathf.Max(maxR, restR + minCalibrationSpan);
}
```

- 휴식 보정: 2초 동안 들어온 값을 다 더해서(`restSum`) 개수로 나눠 평균 → 이 사람의 0%
- 최대 보정: 꽉 쥐는 동안 가장 큰 값을 기억(`OnEmgReceived` 안의 `if (frame.l > maxL)`) → 이 사람의 100%
- 사람마다 피부·패드 위치·힘이 달라서 **매번 다시 재는 게** 중요해요

### 3-4. 끊김 판단

```csharp
void Update()
{
    float timeout = Mathf.Max(disconnectTimeoutSeconds, MinDisconnectTimeoutSeconds);
    IsConnected = lastReceiveTime >= 0f && (Time.unscaledTime - lastReceiveTime) <= timeout;
}
```

- 마지막으로 값을 받은 시간에서 3초가 넘게 지나면 `IsConnected = false` → 화면에 '센서 확인 중'

## 4. 체험 진행과 점수: GripCoach

### 4-1. 보정 단계 (코루틴)

```csharp
IEnumerator CalibrateRoutine()
{
    repText.SetText("");
    countdownText.SetText("");
    feedbackText.SetText("");

    // 1) 손을 편히 편 상태의 기준값
    phaseText.SetText("손을 편하게 펴세요");
    guideText.SetText("손에 힘을 빼고 2초만 가만히 계세요.");
    Say("손에 힘을 빼세요.");
    if (activation != null) activation.BeginRestCalibration();
    yield return new WaitForSeconds(restCalibSeconds);
    if (activation != null)
    {
        activation.EndRestCalibration();
        activation.BeginPracticePeakCapture();
    }

    // 2) 한 번 꽉 쥐어 내 최대 힘을 잡는다 (이 값이 100%)
    phaseText.SetText("한 번 꽉 쥐어 보세요!");
    guideText.SetText("편한 만큼 꽉 쥐어 보세요. 숨은 참지 말고 내쉬세요.");
    Say("주먹을 꽉 쥐세요!");
    float t = maxCalibSeconds;
    while (t > 0f)
    {
        countdownText.SetText(Mathf.CeilToInt(t).ToString());
        t -= Time.deltaTime;
        yield return null;
    }
    if (activation != null) activation.EndPracticePeakCapture();

    phaseText.SetText("좋아요! 손을 펴세요");
    countdownText.SetText("");
    yield return new WaitForSeconds(Mathf.Max(1.5f, Say("좋아요. 손을 펴세요.")));

    routine = null;
    EnterCountdown();
}
```

- 코루틴으로 "힘 빼고 2초 → 꽉 쥐기 3초 → 손 펴기"를 순서대로 진행해요
- `yield return new WaitForSeconds(2)`: 2초 기다리기. `yield return null`: 다음 화면까지 한 칸 기다리기(카운트다운을 매 화면 갱신)
- `activation.BeginRestCalibration()`처럼 MuscleActivation의 보정 함수를 불러요
- `Say(...)`: 음성 안내

### 4-2. 한 회 시작: 목표 구간 정하기

```csharp
void EnterSqueeze()
{
    CurrentPhase = Phase.Squeeze;
    repIndex++;
    phaseRemain = SqueezeSeconds;
    holdTimer = 0f;
    inBandTimer = 0f;
    countedTimer = 0f;
    lastFeedbackCode = "";
    lastPublishedRemain = -1;
    repText.SetText($"{repIndex} / {totalReps}회");
    feedbackText.SetText("");
    if (BandMode)
    {
        currentBandCenter = (bandTargets != null && bandTargets.Length > 0)
            ? bandTargets[(repIndex - 1) % bandTargets.Length]
            : 0.4f;
        string word = StrengthWord(currentBandCenter);
        phaseText.SetText($"{word} 쥐세요 · 초록 칸에 맞추기");
        Say($"{word} 쥐세요.");
    }
    else
    {
        phaseText.SetText("꽉 쥐세요!");
        Say("꽉!");
    }
}
```

- `bandTargets = {0.30, 0.50, 0.40, 0.60, 0.40}`: 회마다 목표 힘(내 최대의 30%, 50%…). `%`(나머지)로 5개를 돌려 써요
- 목표 구간 = 목표 ± `bandHalfWidth`(기본 0.10). 예: 40%면 30~50%가 초록 칸
- `$"{word} 쥐세요"`: 문자열 안에 변수를 넣는 C# 문법

### 4-3. 쥐는 동안 매 화면: 초록 칸 안에 있었던 시간 재기

```csharp
void UpdateSqueezeBand(bool connected)
{
    phaseRemain -= Time.deltaTime;
    float elapsed = SqueezeSeconds - phaseRemain;
    bool inBand = connected && Level >= BandLow && Level <= BandHigh;
    if (elapsed >= bandGraceSeconds)
    {
        countedTimer += Time.deltaTime;
        if (inBand) inBandTimer += Time.deltaTime;
    }

    int remainInt = Mathf.Max(0, Mathf.CeilToInt(phaseRemain));
    countdownText.SetText(remainInt > 0 ? remainInt.ToString() : "");
    PublishRemain(remainInt);

    if (!connected) SetFeedback("nosignal", "센서 신호가 없어요. 직원을 불러 주세요", disconnectedColor);
    else if (inBand) SetFeedback("inband", "딱 좋아요! 그대로 유지하세요", feedbackGoodTextColor);
    else if (Level > BandHigh) SetFeedback("over", "너무 세요. 힘을 조금 빼세요", feedbackTextColor);
    else SetFeedback("under", "조금 더 쥐어 보세요", feedbackTextColor);

    if (phaseRemain <= 0f) EnterRelease();
}
```

- `Time.deltaTime`: 지난 화면에서 지금까지 걸린 시간(초). 매 화면 더하면 "몇 초 동안"이 돼요
- 처음 `bandGraceSeconds`(1.2초)는 힘을 맞추는 준비 시간이라 점수에 안 넣어요
- `inBandTimer`(초록 칸 안에 있던 시간) ÷ `countedTimer`(잰 전체 시간) = 점수의 재료
- 피드백 문구도 여기서: 칸 안이면 "딱 좋아요", 넘으면 "너무 세요", 모자라면 "조금 더"

### 4-4. 한 회 끝: 점수 매기기

```csharp
void EnterRelease()
{
    CurrentPhase = Phase.Release;
    phaseRemain = releaseSeconds;
    relaxedTimer = 0f;
    lastPublishedRemain = -1;

    if (BandMode)
    {
        int score = countedTimer > 0.01f ? Mathf.RoundToInt(100f * inBandTimer / countedTimer) : 0;
        repScores.Add(score);
        if (score >= 70) SuccessCount++;
        string msg = score >= 80 ? "아주 정확해요!" : score >= 50 ? "잘 맞췄어요" : "다음엔 막대를 보면서 천천히 맞춰요";
        SetFeedback("score" + repIndex, $"{repIndex}회 힘 조절 {score}점 · {msg}", score >= 50 ? feedbackGoodTextColor : feedbackTextColor);
        Debug.Log($"[GripCoach] {repIndex}회 목표 {Mathf.RoundToInt(BandLow * 100)}~{Mathf.RoundToInt(BandHigh * 100)}% 점수 {score} (구간 안 {inBandTimer:0.0}초 / {countedTimer:0.0}초)");
        Say($"{score}점. 손을 펴세요.");
        phaseText.SetText("손을 펴세요");
        if (remoteBridge != null) remoteBridge.UpdateInfo(Mathf.CeilToInt(releaseSeconds), SuccessCount);
        return;
    }
    // ... (아래는 예전 '3초 버티기' 방식)
}
```

- **점수 = 100 × 초록 칸 안 시간 ÷ 잰 시간**. 3.8초 중 1.9초를 맞췄으면 50점
- `Mathf.RoundToInt`: 반올림해서 정수로
- `repScores.Add(score)`: 회차별 점수를 목록(`List<int>`)에 모아 결과 화면에서 "56 → 29 → …"처럼 보여 줘요
- `조건 ? A : B`: 조건이 맞으면 A, 아니면 B (삼항 연산자)

### 점수의 뜻 (말할 때 주의)

이 점수는 **"같은 자리에서 힘을 원하는 만큼 조절하는 정확도"**예요. 근력(kg)을 잰 게 아니고, 몇 번 했다고 근력이 늘었다고 말할 수도 없어요. 결과 화면에도 "악력(kg) 측정이나 진단이 아니에요"라고 써 두었어요.

## 5. 인스펙터에서 바꿔 볼 것

| 스크립트 | 칸 | 바꾸면 |
|---|---|---|
| GripCoach | Score Mode | Band(힘 조절 점수) / Hold(예전 3초 버티기) |
| GripCoach | Band Half Width | 0.1 → 0.15: 초록 칸이 넓어져 쉬워짐 |
| GripCoach | Band Squeeze Seconds | 5 → 8: 맞출 시간이 늘어남 |
| GripCoach | Band Targets | 회마다 목표 힘(0~1) 바꾸기 |
| MuscleActivation | Smoothing Seconds | 작게: 빠르고 떨림 / 크게: 부드럽고 느림 |
| PoseBridge | Editor Read Real Emg | 끄면 에디터에서 G 키 가짜 값 |
| PoseBridge | Editor Use Stream | 끄면 예전 폴링 방식 |

## 6. 공부 순서 추천

1. **C# 기초**: 변수·자료형(`int`, `float`, `bool`, `string`), `if`/`for`/`while`, 함수, 배열·`List<T>`, `class`
2. **유니티 기본**: `MonoBehaviour`, `Awake`/`Start`/`Update`, 인스펙터와 `[SerializeField]`, `Time.deltaTime`
3. **우리 코드에 나온 것**: 코루틴(`IEnumerator`, `yield return`), 이벤트(`event Action<T>`), `JsonUtility`, `UnityWebRequest`
4. 직접 해 보기: `Debug.Log($"값 {frame.l}");`를 `OnEmgReceived`에 넣어 콘솔에서 숫자가 들어오는 걸 보기
