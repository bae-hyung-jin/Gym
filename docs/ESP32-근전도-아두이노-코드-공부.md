# ESP32 근전도 아두이노 코드 공부 노트 (2026-12-22)

아두이노를 처음 하는 사람이 우리 근전도 펌웨어(`Tools/esp32_emg/esp32_emg.ino`)를 한 덩어리씩 읽어 볼 수 있게 정리했어요.
작업 과정은 [작업정리-2026-12-21-근전도-무선.md](작업정리-2026-12-21-근전도-무선.md)에 있어요. 맨 아래에 코드 전문이 있어요.

## 0. 먼저 알아 둘 것

### 아두이노 코드의 기본 뼈대

아두이노 코드(스케치, `.ino`)는 함수 두 개가 꼭 있어요.

```cpp
void setup() {  // 전원이 켜질 때 딱 한 번 실행
}
void loop() {   // setup이 끝나면 끝없이 반복 실행
}
```

우리 코드도 `setup()`에서 와이파이·센서를 준비하고, `loop()`에서 계속 값을 보내요.

### 우리 기판: ESP32 DevKit

- 아두이노 우노보다 빠르고 **와이파이가 들어 있는** 기판이에요
- 두뇌(코어)가 **2개**라서 일을 나눠 맡길 수 있어요 (코어 0, 코어 1)
- 핀으로 전압을 읽어 숫자로 바꿔요(ADC). 0V → 0, 3.3V → 4095 (12비트)
- 아두이노 IDE에서 보드는 **ESP32 Dev Module**을 골라요

### 배선

| 센서 선 | ESP32 핀 | 뜻 |
|---|---|---|
| 빨강 | 3V3 | 센서에 3.3V 전기 주기 |
| 검정 | GND | 0V 기준(땅) |
| 노랑 | GPIO34 | 센서 신호 읽는 곳 |

ESP32의 ADC2 핀(GPIO 0, 2, 4, 12~15, 25~27)은 와이파이를 켜면 못 써요. 그래서 ADC1 핀(32~39) 중 34·35를 써요.

### 근전도 신호는 어떻게 생겼나

센서는 근육의 아주 작은 전기를 키워서 보내요. 2026-12-21에 직접 찍어 보니:

- 가운데 약 **1640** 위아래로 흔들리는 파도 모양
- 힘을 빼면 조금(±70), 주먹을 쥐면 크게(±500) 흔들려요
- 그래서 "숫자 자체"가 아니라 **"얼마나 크게 흔들리나"**를 재면 힘의 크기가 돼요

### 전체 흐름

```
[코어 0] 1초에 1000번 읽기 → 잡음 거르기 → 흔들림 크기의 0.1초 평균 → envLeft에 저장
[코어 1] envLeft를 꺼내 → 시리얼 모니터에 출력 → 0.1초마다 Firebase로 보내기
```

## 1. 준비: 라이브러리, 설정값, 공용 변수

```cpp
#include <WiFi.h>
#include <HTTPClient.h>
#include <WiFiClientSecure.h>
#include "secrets.h" // secrets.example.h를 복사해 WIFI_SSID, WIFI_PASSWORD, FIREBASE_DB_URL 입력 (깃 제외)

#ifndef STATION_ID
#define STATION_ID "station1"
#endif

constexpr int PIN_EMG_LEFT  = 34; // ADC1
constexpr int PIN_EMG_RIGHT = 35; // ADC1

constexpr int ENVELOPE_WINDOW = 100;            // 1ms x 100 = 최근 0.1초 평균
constexpr float SAMPLE_HZ = 1000.0f;            // 1ms마다 측정
constexpr float MAINS_HZ = 60.0f;               // 한국 콘센트 주파수 (일본 동쪽·유럽이면 50)
constexpr float HIGHPASS_HZ = 20.0f;            // 이보다 느린 흔들림(기준선)은 버림
constexpr float NOTCH_Q = 8.0f;                 // 클수록 좁게 뺀다
constexpr unsigned long SEND_INTERVAL_MS = 100; // 최대 초당 10번 (실제로는 인터넷 왕복 시간만큼 느려짐)
constexpr unsigned long PRINT_INTERVAL_MS = 50; // 시리얼 플로터 출력 (초당 20번)
constexpr unsigned long WIFI_RETRY_MS = 5000;

// 측정 코어가 쓰고 전송 코어가 읽는 값
volatile int envLeft = 0;
volatile int envRight = 0;

WiFiClientSecure secureClient;
HTTPClient http;
String firebaseEndpoint;

unsigned long lastSendMs = 0;
unsigned long lastPrintMs = 0;
unsigned long lastWifiTryMs = 0;
bool wasConnected = false;
```

- `#include`: 남이 만든 기능 묶음(라이브러리)을 가져와요. `WiFi.h`는 와이파이, `HTTPClient.h`는 인터넷 요청, `WiFiClientSecure.h`는 https
- `#include "secrets.h"`(원본 파일 위쪽): 와이파이 이름·비밀번호를 **다른 파일**에서 가져와요. 비밀번호가 깃허브에 안 올라가게 하려고 나눴어요. 그 파일엔 `#define` 다섯 줄만 있어야 해요
- `#define 이름 값`: 이름을 값으로 바꿔 치기. `#ifndef`는 "아직 정해지지 않았으면"이라는 뜻
- `constexpr`: 바뀌지 않는 숫자(상수). 핀 번호, 측정 간격 같은 걸 한곳에 모아 두면 고치기 쉬워요
- `volatile int envLeft`: 코어 0이 쓰고 코어 1이 읽는 값. `volatile`은 "다른 곳에서 언제든 바뀔 수 있으니 매번 새로 읽어라"라는 표시예요

## 2. 잡음 거르는 필터

```cpp
struct Biquad {
  float b0 = 1, b1 = 0, b2 = 0, a1 = 0, a2 = 0;
  float z1 = 0, z2 = 0;
  float process(float x) {
    float y = b0 * x + z1;
    z1 = b1 * x - a1 * y + z2;
    z2 = b2 * x - a2 * y;
    return y;
  }
};

Biquad makeNotch(float f0) {
  float w = 2.0f * PI * f0 / SAMPLE_HZ;
  float alpha = sinf(w) / (2.0f * NOTCH_Q);
  float c = cosf(w);
  float a0 = 1.0f + alpha;
  Biquad f;
  f.b0 = 1.0f / a0; f.b1 = -2.0f * c / a0; f.b2 = 1.0f / a0;
  f.a1 = -2.0f * c / a0; f.a2 = (1.0f - alpha) / a0;
  return f;
}

Biquad makeHighpass(float fc) {
  float w = 2.0f * PI * fc / SAMPLE_HZ;
  float alpha = sinf(w) / (2.0f * 0.7071f);
  float c = cosf(w);
  float a0 = 1.0f + alpha;
  Biquad f;
  f.b0 = (1.0f + c) / 2.0f / a0; f.b1 = -(1.0f + c) / a0; f.b2 = (1.0f + c) / 2.0f / a0;
  f.a1 = -2.0f * c / a0; f.a2 = (1.0f - alpha) / a0;
  return f;
}

constexpr int FILTER_COUNT = 4;
struct ChannelFilter {
  Biquad stages[FILTER_COUNT];
  void init() {
    stages[0] = makeHighpass(HIGHPASS_HZ);
    stages[1] = makeNotch(MAINS_HZ);
    stages[2] = makeNotch(MAINS_HZ * 2);
    stages[3] = makeNotch(MAINS_HZ * 3);
  }
  float process(float x) {
    for (int i = 0; i < FILTER_COUNT; i++) x = stages[i].process(x);
    return x;
  }
};
```

- **왜 필요했나**: ESP32를 PC에 꽂으면 PC 접지 덕분에 잡음이 작았어요. 보조배터리로 켜니 팔이 안테나처럼 **콘센트 전기(60Hz)** 잡음을 받아서, 힘을 안 줘도 1000이 넘게 나왔어요
- **Hz(헤르츠)**: 1초에 몇 번 흔들리나. 한국 콘센트는 1초에 60번 흔들려요. 근육 신호는 20~450Hz에 넓게 퍼져 있어요
- `Biquad`: 숫자를 하나 넣으면 걸러진 숫자 하나가 나오는 작은 계산기. 앞의 값 2개(`z1`, `z2`)를 기억해서 계산해요
- `makeHighpass(20)`: 20Hz보다 **느린** 흔들림(가운데 값이 천천히 움직이는 것)을 버려요
- `makeNotch(60)`: 60Hz **딱 그 근처만** 콕 집어 빼요. 120Hz·180Hz는 60Hz의 배수로 같이 생기는 잡음이라 같이 빼요
- 계수(`b0, b1, a1…`)는 오디오 분야에서 널리 쓰는 공식(RBJ Audio EQ Cookbook)을 그대로 썼어요. 외울 필요는 없어요
- 결과: 보조배터리로 켜도 쉴 때 2~8, 쥘 때 50~100

## 3. 측정 (코어 0)

```cpp
void sampleTask(void*) {
  // 처음 0.5초 평균으로 가운데 값을 잡아 빼고 시작한다 (필터가 처음에 크게 튀지 않게)
  float baseL = 0, baseR = 0;
  for (int i = 0; i < 500; i++) {
    baseL += analogRead(PIN_EMG_LEFT);
    baseR += analogRead(PIN_EMG_RIGHT);
    vTaskDelay(1);
  }
  baseL /= 500.0f;
  baseR /= 500.0f;

  ChannelFilter filterL, filterR;
  filterL.init();
  filterR.init();

  static int bufL[ENVELOPE_WINDOW] = {0};
  static int bufR[ENVELOPE_WINDOW] = {0};
  long sumL = 0, sumR = 0;
  int idx = 0;
  int warmup = 300; // 필터가 자리 잡는 0.3초 동안은 0으로 둔다

  TickType_t lastWake = xTaskGetTickCount();
  for (;;) {
    int rawL = analogRead(PIN_EMG_LEFT);
    int rawR = analogRead(PIN_EMG_RIGHT);

    float yL = filterL.process(rawL - baseL);
    float yR = filterR.process(rawR - baseR);

    int devL = warmup > 0 ? 0 : (int)fabsf(yL);
    int devR = warmup > 0 ? 0 : (int)fabsf(yR);
    if (warmup > 0) warmup--;

    sumL += devL - bufL[idx];
    sumR += devR - bufR[idx];
    bufL[idx] = devL;
    bufR[idx] = devR;
    idx = (idx + 1) % ENVELOPE_WINDOW;

    envLeft = constrain((int)(sumL / ENVELOPE_WINDOW), 0, 4095);
    envRight = constrain((int)(sumR / ENVELOPE_WINDOW), 0, 4095);

    vTaskDelayUntil(&lastWake, 1); // 1ms (1kHz)
  }
}
```

- `void sampleTask(void*)`: 코어 0에서 혼자 계속 도는 함수(태스크). `for (;;)`는 끝없는 반복이에요
- 처음 0.5초: 500번 읽어서 평균을 내 **가운데 값**을 잡아요. 그래서 켤 때 팔에 힘을 빼고 있어야 해요
- `analogRead(34)`: 34번 핀 전압을 0~4095 숫자로 읽어요
- `filterL.process(raw - base)`: 가운데 값을 빼고 필터에 넣어요
- `fabsf(y)`: 절댓값. 위로 흔들리든 아래로 흔들리든 "얼마나 멀리"만 봐요
- **0.1초 평균(이동 평균)**: 최근 100개를 상자(`bufL`)에 넣어 두고, 새 값이 들어오면 가장 옛날 값을 빼고 더해요. 매번 100개를 다 더하지 않아서 빨라요
- `warmup`: 필터가 처음 0.3초 동안 출렁여서 그동안은 0으로 둬요
- `vTaskDelayUntil(&lastWake, 1)`: 정확히 1ms(0.001초)마다 한 번씩 돌게 기다려요 → 1초에 1000번 측정

## 4. 와이파이 연결과 재접속

```cpp
void startWiFi() {
  WiFi.mode(WIFI_STA);
  WiFi.setSleep(false); // 절전 끄기: 전송이 더 빠르고 고르게
  WiFi.begin(WIFI_SSID, WIFI_PASSWORD);
  lastWifiTryMs = millis();
  Serial.println("WiFi 연결 중...");
}

void keepWiFi(unsigned long nowMs) {
  bool connected = WiFi.status() == WL_CONNECTED;
  if (connected && !wasConnected) {
    Serial.printf("WiFi 연결됨! IP=%s\n", WiFi.localIP().toString().c_str());
  }
  if (!connected && wasConnected) {
    Serial.println("WiFi 끊김. 다시 연결할게요");
    http.end();
  }
  wasConnected = connected;

  if (!connected && nowMs - lastWifiTryMs >= WIFI_RETRY_MS) {
    lastWifiTryMs = nowMs;
    WiFi.disconnect();
    WiFi.begin(WIFI_SSID, WIFI_PASSWORD);
  }
}
```

- `WiFi.begin(이름, 비밀번호)`: 공유기에 접속 시작
- `WiFi.setSleep(false)`: 와이파이 절전을 꺼서 전송이 빠르고 고르게
- `keepWiFi`: 매번 연결 상태를 보고, 끊겼으면 **5초마다 다시 접속**해요. 연결된 순간에 IP 주소를 시리얼 모니터에 찍어요

## 5. Firebase로 보내기

```cpp
void sendToFirebase(int l, int r, unsigned long ms) {
  String payload = "{\"l\":" + String(l) + ",\"r\":" + String(r) + ",\"ms\":" + String(ms) + "}";
  if (!http.begin(secureClient, firebaseEndpoint)) return;
  http.addHeader("Content-Type", "application/json");
  int code = http.PUT(payload);
  if (code <= 0 || code >= 400) {
    Serial.printf("전송 실패 (%d) %s\n", code, code > 0 ? "" : http.errorToString(code).c_str());
    http.end(); // 연결을 새로 만들도록 정리
  }
  // 성공하면 end()를 부르지 않고 연결을 다음 전송에 다시 쓴다
}
```

- 보내는 글자: `{"l":12,"r":5,"ms":148261}` (JSON 형식). `l`=왼쪽 힘, `r`=오른쪽 힘, `ms`=ESP32가 켜진 뒤 지난 시간(밀리초)
- `http.PUT(...)`: 그 주소에 값을 **덮어쓰기**. Firebase 주소 끝에 `.json`을 붙이면 이렇게 바로 쓸 수 있어요(REST)
- `code`: 서버의 대답 번호. 200번대는 성공, 400 이상이나 0 이하면 실패
- 성공하면 연결을 끊지 않고 다음에 다시 써서(재사용) 빨라요. 실패하면 `http.end()`로 정리하고 다음에 새로 연결해요

## 6. setup(): 켜질 때 한 번

```cpp
void setup() {
  Serial.begin(115200);
  analogReadResolution(12); // 0~4095
  analogSetPinAttenuation(PIN_EMG_LEFT, ADC_11db);
  analogSetPinAttenuation(PIN_EMG_RIGHT, ADC_11db);

  // 측정은 코어 0에서 따로 (와이파이·전송은 loop가 도는 코어 1)
  xTaskCreatePinnedToCore(sampleTask, "emgSample", 4096, nullptr, 2, nullptr, 0);

  startWiFi();

  secureClient.setInsecure(); // 전시 시연용 간편 HTTPS
  firebaseEndpoint = String(FIREBASE_DB_URL);
  if (firebaseEndpoint.endsWith("/")) firebaseEndpoint.remove(firebaseEndpoint.length() - 1);
  firebaseEndpoint += "/stations/";
  firebaseEndpoint += STATION_ID;
  firebaseEndpoint += "/emg.json?print=silent"; // 응답 내용 없이 204만 받기 (더 빠름)

  http.setReuse(true);
  http.setTimeout(2000);
  Serial.printf("Firebase 주소: %s\n", firebaseEndpoint.c_str());
  Serial.println("처음 0.5초는 팔 힘을 빼고 가만히 있어 주세요");
}
```

- `Serial.begin(115200)`: PC와 대화 속도. 시리얼 모니터 오른쪽 아래도 **115200**으로 맞춰야 글자가 보여요
- `analogReadResolution(12)`: 0~4095로 읽기. `ADC_11db`: 0~3.3V 전체를 읽을 수 있게
- `xTaskCreatePinnedToCore(sampleTask, …, 0)`: 측정 함수를 **코어 0**에 맡겨요. 인터넷 전송이 0.1~0.5초 걸려도 측정은 안 멈춰요
- `secureClient.setInsecure()`: https 인증서 확인을 건너뛰어요. 시연용으로 간단하게 한 것이에요
- `firebaseEndpoint`: 최종 주소 = `FIREBASE_DB_URL` + `/stations/station1/emg.json?print=silent`. `print=silent`는 "대답 내용은 보내지 마"라서 조금 더 빨라요

## 7. loop(): 끝없이 반복

```cpp
void loop() {
  unsigned long nowMs = millis();
  int l = envLeft;
  int r = envRight;

  // 시리얼 플로터 확인용 (도구 -> 시리얼 플로터, 115200)
  if (nowMs - lastPrintMs >= PRINT_INTERVAL_MS) {
    lastPrintMs = nowMs;
    Serial.printf("l:%d,r:%d\n", l, r);
  }

  keepWiFi(nowMs);

  if (WiFi.status() == WL_CONNECTED && nowMs - lastSendMs >= SEND_INTERVAL_MS) {
    lastSendMs = nowMs;
    sendToFirebase(l, r, nowMs);
  }

  delay(1);
}
```

- `millis()`: 켜진 뒤 지난 시간(ms). `now - last >= 간격` 모양으로 "이만큼 지났으면 하기"를 만들어요. `delay()`로 멈추지 않아서 다른 일도 같이 할 수 있어요
- 0.05초마다 `l:12,r:5`를 출력 → **도구 → 시리얼 플로터**에서 그래프로 볼 수 있어요
- 0.1초마다 Firebase로 보내요

## 8. 업로드하는 법

1. `Tools/esp32_emg/secrets.h` 만들기 (설정 5줄만):
   ```cpp
   #pragma once
   #define WIFI_SSID       "와이파이이름"
   #define WIFI_PASSWORD   "와이파이비밀번호"
   #define FIREBASE_DB_URL "https://miriwabom-default-rtdb.asia-southeast1.firebasedatabase.app"
   #define STATION_ID      "station1"
   ```
2. 아두이노 IDE로 `esp32_emg.ino` 열기 → 도구 → 보드: **ESP32 Dev Module**, 포트: ESP32가 꽂힌 COM
3. 업로드(→ 버튼). `Hard resetting via RTS pin...`이 나오면 성공
4. 시리얼 모니터(115200)에서 `WiFi 연결됨!`과 `l:` 숫자 확인
5. 보조배터리로 옮겨 사용 (켜질 때 0.5초는 팔 힘 빼기)

## 9. 자주 난 오류

| 오류·증상 | 이유 | 해결 |
|---|---|---|
| `redefinition of ...` | 같은 코드가 두 탭에 들어 있음(secrets.h에 펌웨어를 붙여넣음) | secrets.h를 설정 5줄만 남기기. 새 스케치는 탭이 하나라 안 생김 |
| `Could not open COM3` | ESP32가 PC에 안 꽂힘, 또는 포트 번호가 바뀜 | 다시 꽂고 도구 → 포트 다시 고르기 |
| 시리얼 모니터에 아무것도 안 나옴 | PC에 안 꽂힘, 속도가 115200이 아님 | 꽂고 115200으로 |
| 첫 줄 오류 | `／/`처럼 전각 기호가 섞임 | 영문 `//`로 |
| 와이파이 연결 안 됨 | 이름·비밀번호 한 글자라도 다름, 5GHz 전용 와이파이 | 정확히 입력, 2.4GHz로 (ESP32는 2.4GHz만) |
| 쉴 때도 숫자가 큼 | 패드가 들뜸, 콘센트 잡음 | 패드 다시 붙이기, 필터 들어간 최신판 쓰기 |
| 혼자 자꾸 재부팅 | 보조배터리가 "쓰는 전기가 적다"고 꺼짐 | 저전류 모드, 또는 AA 건전지 박스 |

## 10. 더 공부해 볼 것

- 숫자 바꿔 보기: `ENVELOPE_WINDOW`를 50으로 하면 더 빠르고 덜 부드러워져요. `NOTCH_Q`를 낮추면 더 넓게 빼요
- 시리얼 플로터로 필터 전·후 비교하기: `Serial.printf`에 `rawL`을 같이 찍어 보기
- 다음에 배울 것: 버튼·LED(`digitalRead`, `digitalWrite`), PWM(`analogWrite`), I2C 센서(가속도 센서 MPU-6050)

## 부록: 코드 전문 (`esp32_emg.ino`)

```cpp
// 미리와봄 ESP32 근전도(EMG) -> Firebase Realtime Database 펌웨어 (2026-12-21 다시 씀)
// 보드: ESP32 Dev Module (Arduino IDE)
// 배선(납땜 없음, 수-암 점퍼선):
//   센서 VCC(빨강) -> 3V3, GND(검정) -> GND
//   왼쪽 센서 SIG(노랑) -> GPIO34, 오른쪽 센서 SIG -> GPIO35 (센서 1개면 비워 둠)
//   ※ ADC2 핀은 WiFi와 충돌하므로 반드시 ADC1 핀(32~39)만 사용
//
// 2026-12-21 실측 (SICHIRAY 키트, 아래팔):
//   센서 출력은 가운데 약 1640 위아래로 흔들리는 원래 근전도 파형이다.
//   힘 뺌: 콘센트 잡음 때문에 ±70 정도 규칙적으로 흔들림
//   주먹 쥠: ±500 정도 불규칙하게 크게 흔들림
//   -> 흔들림 크기(가운데에서 떨어진 정도의 평균)를 보내면 된다.
//
// 이번에 바꾼 것
//   1. 측정을 다른 코어에서 따로 돌린다. 인터넷 전송(0.5초쯤 걸림) 중에도 측정이 멈추지 않는다.
//   2. 가운데 값(기준선)을 약 1초에 걸쳐 계속 따라간다. 힘을 안 줘도 숫자가 혼자 올라가던 문제 해결.
//   3. Firebase에 print=silent로 보내 응답을 비우고, 연결을 끊지 않고 재사용한다.
//   4. 와이파이가 끊기면 5초마다 다시 접속한다.
//   5. (2026-12-22) 콘센트 잡음 거르기. PC에 꽂으면 쉴 때 약 15였는데, 휴대폰 충전기·보조배터리로 켜면
//      몸이 PC 접지와 떨어져 60Hz 콘센트 잡음이 크게 들어와 쉴 때도 300~1000이 나왔다(유니티 막대 100%).
//      그래서 20Hz 아래(기준선 흔들림)를 거르고, 60·120·180Hz만 콕 집어 빼는 필터(노치)를 넣었다.
//      근육 신호는 여러 주파수에 넓게 퍼져 있어 거의 그대로 남는다(시뮬레이션: 잡음 0, 근육 신호 약 90% 유지).
//
// 보내는 형식: stations/{STATION_ID}/emg = {"l":0~4095, "r":0~4095, "ms":millis}
// 유니티(MuscleActivation)는 이 l, r 값을 시작할 때 잰 휴식값·최대값으로 0~1로 바꿔 쓴다.

#include <WiFi.h>
#include <HTTPClient.h>
#include <WiFiClientSecure.h>
#include "secrets.h" // secrets.example.h를 복사해 WIFI_SSID, WIFI_PASSWORD, FIREBASE_DB_URL 입력 (깃 제외)

#ifndef STATION_ID
#define STATION_ID "station1"
#endif

constexpr int PIN_EMG_LEFT  = 34; // ADC1
constexpr int PIN_EMG_RIGHT = 35; // ADC1

constexpr int ENVELOPE_WINDOW = 100;            // 1ms x 100 = 최근 0.1초 평균
constexpr float SAMPLE_HZ = 1000.0f;            // 1ms마다 측정
constexpr float MAINS_HZ = 60.0f;               // 한국 콘센트 주파수 (일본 동쪽·유럽이면 50)
constexpr float HIGHPASS_HZ = 20.0f;            // 이보다 느린 흔들림(기준선)은 버림
constexpr float NOTCH_Q = 8.0f;                 // 클수록 좁게 뺀다
constexpr unsigned long SEND_INTERVAL_MS = 100; // 최대 초당 10번 (실제로는 인터넷 왕복 시간만큼 느려짐)
constexpr unsigned long PRINT_INTERVAL_MS = 50; // 시리얼 플로터 출력 (초당 20번)
constexpr unsigned long WIFI_RETRY_MS = 5000;

// 측정 코어가 쓰고 전송 코어가 읽는 값
volatile int envLeft = 0;
volatile int envRight = 0;

WiFiClientSecure secureClient;
HTTPClient http;
String firebaseEndpoint;

unsigned long lastSendMs = 0;
unsigned long lastPrintMs = 0;
unsigned long lastWifiTryMs = 0;
bool wasConnected = false;

// ------------------------------------------------------------
// 필터 (2차 IIR, 계수는 RBJ 오디오 필터 공식)
// ------------------------------------------------------------
struct Biquad {
  float b0 = 1, b1 = 0, b2 = 0, a1 = 0, a2 = 0;
  float z1 = 0, z2 = 0;
  float process(float x) {
    float y = b0 * x + z1;
    z1 = b1 * x - a1 * y + z2;
    z2 = b2 * x - a2 * y;
    return y;
  }
};

Biquad makeNotch(float f0) {
  float w = 2.0f * PI * f0 / SAMPLE_HZ;
  float alpha = sinf(w) / (2.0f * NOTCH_Q);
  float c = cosf(w);
  float a0 = 1.0f + alpha;
  Biquad f;
  f.b0 = 1.0f / a0; f.b1 = -2.0f * c / a0; f.b2 = 1.0f / a0;
  f.a1 = -2.0f * c / a0; f.a2 = (1.0f - alpha) / a0;
  return f;
}

Biquad makeHighpass(float fc) {
  float w = 2.0f * PI * fc / SAMPLE_HZ;
  float alpha = sinf(w) / (2.0f * 0.7071f);
  float c = cosf(w);
  float a0 = 1.0f + alpha;
  Biquad f;
  f.b0 = (1.0f + c) / 2.0f / a0; f.b1 = -(1.0f + c) / a0; f.b2 = (1.0f + c) / 2.0f / a0;
  f.a1 = -2.0f * c / a0; f.a2 = (1.0f - alpha) / a0;
  return f;
}

constexpr int FILTER_COUNT = 4;
struct ChannelFilter {
  Biquad stages[FILTER_COUNT];
  void init() {
    stages[0] = makeHighpass(HIGHPASS_HZ);
    stages[1] = makeNotch(MAINS_HZ);
    stages[2] = makeNotch(MAINS_HZ * 2);
    stages[3] = makeNotch(MAINS_HZ * 3);
  }
  float process(float x) {
    for (int i = 0; i < FILTER_COUNT; i++) x = stages[i].process(x);
    return x;
  }
};

// ------------------------------------------------------------
// 측정 (코어 0): 1ms마다 읽고, 필터를 거친 흔들림 크기를 0.1초 평균
// ------------------------------------------------------------
void sampleTask(void*) {
  // 처음 0.5초 평균으로 가운데 값을 잡아 빼고 시작한다 (필터가 처음에 크게 튀지 않게)
  float baseL = 0, baseR = 0;
  for (int i = 0; i < 500; i++) {
    baseL += analogRead(PIN_EMG_LEFT);
    baseR += analogRead(PIN_EMG_RIGHT);
    vTaskDelay(1);
  }
  baseL /= 500.0f;
  baseR /= 500.0f;

  ChannelFilter filterL, filterR;
  filterL.init();
  filterR.init();

  static int bufL[ENVELOPE_WINDOW] = {0};
  static int bufR[ENVELOPE_WINDOW] = {0};
  long sumL = 0, sumR = 0;
  int idx = 0;
  int warmup = 300; // 필터가 자리 잡는 0.3초 동안은 0으로 둔다

  TickType_t lastWake = xTaskGetTickCount();
  for (;;) {
    int rawL = analogRead(PIN_EMG_LEFT);
    int rawR = analogRead(PIN_EMG_RIGHT);

    float yL = filterL.process(rawL - baseL);
    float yR = filterR.process(rawR - baseR);

    int devL = warmup > 0 ? 0 : (int)fabsf(yL);
    int devR = warmup > 0 ? 0 : (int)fabsf(yR);
    if (warmup > 0) warmup--;

    sumL += devL - bufL[idx];
    sumR += devR - bufR[idx];
    bufL[idx] = devL;
    bufR[idx] = devR;
    idx = (idx + 1) % ENVELOPE_WINDOW;

    envLeft = constrain((int)(sumL / ENVELOPE_WINDOW), 0, 4095);
    envRight = constrain((int)(sumR / ENVELOPE_WINDOW), 0, 4095);

    vTaskDelayUntil(&lastWake, 1); // 1ms (1kHz)
  }
}

// ------------------------------------------------------------
// 와이파이
// ------------------------------------------------------------
void startWiFi() {
  WiFi.mode(WIFI_STA);
  WiFi.setSleep(false); // 절전 끄기: 전송이 더 빠르고 고르게
  WiFi.begin(WIFI_SSID, WIFI_PASSWORD);
  lastWifiTryMs = millis();
  Serial.println("WiFi 연결 중...");
}

void keepWiFi(unsigned long nowMs) {
  bool connected = WiFi.status() == WL_CONNECTED;
  if (connected && !wasConnected) {
    Serial.printf("WiFi 연결됨! IP=%s\n", WiFi.localIP().toString().c_str());
  }
  if (!connected && wasConnected) {
    Serial.println("WiFi 끊김. 다시 연결할게요");
    http.end();
  }
  wasConnected = connected;

  if (!connected && nowMs - lastWifiTryMs >= WIFI_RETRY_MS) {
    lastWifiTryMs = nowMs;
    WiFi.disconnect();
    WiFi.begin(WIFI_SSID, WIFI_PASSWORD);
  }
}

// ------------------------------------------------------------
// Firebase 전송
// ------------------------------------------------------------
void sendToFirebase(int l, int r, unsigned long ms) {
  String payload = "{\"l\":" + String(l) + ",\"r\":" + String(r) + ",\"ms\":" + String(ms) + "}";
  if (!http.begin(secureClient, firebaseEndpoint)) return;
  http.addHeader("Content-Type", "application/json");
  int code = http.PUT(payload);
  if (code <= 0 || code >= 400) {
    Serial.printf("전송 실패 (%d) %s\n", code, code > 0 ? "" : http.errorToString(code).c_str());
    http.end(); // 연결을 새로 만들도록 정리
  }
  // 성공하면 end()를 부르지 않고 연결을 다음 전송에 다시 쓴다
}

void setup() {
  Serial.begin(115200);
  analogReadResolution(12); // 0~4095
  analogSetPinAttenuation(PIN_EMG_LEFT, ADC_11db);
  analogSetPinAttenuation(PIN_EMG_RIGHT, ADC_11db);

  // 측정은 코어 0에서 따로 (와이파이·전송은 loop가 도는 코어 1)
  xTaskCreatePinnedToCore(sampleTask, "emgSample", 4096, nullptr, 2, nullptr, 0);

  startWiFi();

  secureClient.setInsecure(); // 전시 시연용 간편 HTTPS
  firebaseEndpoint = String(FIREBASE_DB_URL);
  if (firebaseEndpoint.endsWith("/")) firebaseEndpoint.remove(firebaseEndpoint.length() - 1);
  firebaseEndpoint += "/stations/";
  firebaseEndpoint += STATION_ID;
  firebaseEndpoint += "/emg.json?print=silent"; // 응답 내용 없이 204만 받기 (더 빠름)

  http.setReuse(true);
  http.setTimeout(2000);
  Serial.printf("Firebase 주소: %s\n", firebaseEndpoint.c_str());
  Serial.println("처음 0.5초는 팔 힘을 빼고 가만히 있어 주세요");
}

void loop() {
  unsigned long nowMs = millis();
  int l = envLeft;
  int r = envRight;

  // 시리얼 플로터 확인용 (도구 -> 시리얼 플로터, 115200)
  if (nowMs - lastPrintMs >= PRINT_INTERVAL_MS) {
    lastPrintMs = nowMs;
    Serial.printf("l:%d,r:%d\n", l, r);
  }

  keepWiFi(nowMs);

  if (WiFi.status() == WL_CONNECTED && nowMs - lastSendMs >= SEND_INTERVAL_MS) {
    lastSendMs = nowMs;
    sendToFirebase(l, r, nowMs);
  }

  delay(1);
}
```
