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
constexpr float BASELINE_FOLLOW = 0.001f;       // 1ms마다 0.1%씩 = 약 1초에 걸쳐 가운데 값을 따라감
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
// 측정 (코어 0): 1ms마다 읽고, 가운데에서 떨어진 정도를 0.1초 평균
// ------------------------------------------------------------
void sampleTask(void*) {
  // 처음 0.5초 평균으로 가운데 값 시작점 잡기 (그 뒤로는 계속 따라감)
  float baseL = 0, baseR = 0;
  for (int i = 0; i < 500; i++) {
    baseL += analogRead(PIN_EMG_LEFT);
    baseR += analogRead(PIN_EMG_RIGHT);
    vTaskDelay(1);
  }
  baseL /= 500.0f;
  baseR /= 500.0f;

  static int bufL[ENVELOPE_WINDOW] = {0};
  static int bufR[ENVELOPE_WINDOW] = {0};
  long sumL = 0, sumR = 0;
  int idx = 0;

  TickType_t lastWake = xTaskGetTickCount();
  for (;;) {
    int rawL = analogRead(PIN_EMG_LEFT);
    int rawR = analogRead(PIN_EMG_RIGHT);

    baseL += (rawL - baseL) * BASELINE_FOLLOW;
    baseR += (rawR - baseR) * BASELINE_FOLLOW;

    int devL = abs(rawL - (int)baseL);
    int devR = abs(rawR - (int)baseR);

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
