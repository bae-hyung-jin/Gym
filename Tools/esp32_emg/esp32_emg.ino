// 미리와봄 ESP32 2채널 허벅지 근전도(EMG) -> Firebase Realtime Database 펌웨어 (P5-3)
// 보드: ESP32 Dev Module (Arduino IDE)
// 배선(납땜 없음, 수-암 점퍼선):
//   센서 VCC -> 3V3, GND -> GND
//   왼쪽 센서 SIG -> GPIO34 (ADC1_CH6), 오른쪽 센서 SIG -> GPIO35 (ADC1_CH7)
//   ※ ADC2 핀은 WiFi와 충돌하므로 반드시 ADC1 핀만 사용

#include <WiFi.h>
#include <HTTPClient.h>
#include <WiFiClientSecure.h>
#include "secrets.h" // secrets.example.h를 복사해 WIFI_SSID, WIFI_PASSWORD, FIREBASE_DB_URL 입력 (깃 제외)

#ifndef STATION_ID
#define STATION_ID "station1"
#endif

constexpr int PIN_EMG_LEFT  = 34; // ADC1
constexpr int PIN_EMG_RIGHT = 35; // ADC1

constexpr unsigned long SAMPLE_INTERVAL_US = 1000; // 1kHz (1ms)
constexpr int ENVELOPE_WINDOW = 100;               // 100ms 이동평균 엔벨로프
constexpr unsigned long SEND_INTERVAL_MS = 125;    // 8Hz (초당 8회 Firebase PUT, 5~10Hz 규격)
constexpr unsigned long WIFI_RETRY_MS = 5000;
constexpr float BASELINE_FOLLOW = 0.001f;           // 1ms마다 0.1%씩 = 약 1초에 걸쳐 기준선 따라감

float baselineL = 2048.0f;
float baselineR = 2048.0f;

int bufL[ENVELOPE_WINDOW] = {0};
int bufR[ENVELOPE_WINDOW] = {0};
long sumL = 0;
long sumR = 0;
int bufIdx = 0;

unsigned long lastSampleUs = 0;
unsigned long lastSendMs = 0;
unsigned long lastWifiCheckMs = 0;

WiFiClientSecure secureClient;
HTTPClient http;
String firebaseEndpoint;

void connectWiFi() {
  if (WiFi.status() == WL_CONNECTED) return;
  WiFi.mode(WIFI_STA);
  WiFi.begin(WIFI_SSID, WIFI_PASSWORD);
  Serial.print("WiFi 연결 중");
  unsigned long start = millis();
  while (WiFi.status() != WL_CONNECTED && millis() - start < 10000) {
    delay(250);
    Serial.print(".");
  }
  Serial.println(WiFi.status() == WL_CONNECTED ? "\nWiFi 연결됨!" : "\nWiFi 연결 대기(루프에서 재시도)");
}

void calibrateBaseline() {
  // 처음 2초(2000샘플) 평균을 기준선으로 측정
  long accL = 0, accR = 0;
  for (int i = 0; i < 2000; i++) {
    accL += analogRead(PIN_EMG_LEFT);
    accR += analogRead(PIN_EMG_RIGHT);
    delayMicroseconds(1000);
  }
  baselineL = accL / 2000.0f;
  baselineR = accR / 2000.0f;
  Serial.printf("기준선 보정 완료: L=%.1f, R=%.1f\n", baselineL, baselineR);
}

void setup() {
  Serial.begin(115200);
  analogReadResolution(12); // 0~4095
  analogSetPinAttenuation(PIN_EMG_LEFT, ADC_11db);
  analogSetPinAttenuation(PIN_EMG_RIGHT, ADC_11db);

  calibrateBaseline();
  connectWiFi();

  secureClient.setInsecure(); // 전시 시연용 간편 HTTPS
  firebaseEndpoint = String(FIREBASE_DB_URL);
  if (firebaseEndpoint.endsWith("/")) firebaseEndpoint.remove(firebaseEndpoint.length() - 1);
  // 4-2 고정 경로: stations/{sid}/emg
  firebaseEndpoint += "/stations/";
  firebaseEndpoint += STATION_ID;
  firebaseEndpoint += "/emg.json";

  http.setReuse(true);
  http.setTimeout(1500);
  Serial.printf("Firebase endpoint: %s\n", firebaseEndpoint.c_str());
}

void loop() {
  unsigned long nowUs = micros();
  if (nowUs - lastSampleUs >= SAMPLE_INTERVAL_US) {
    lastSampleUs = nowUs;

    int rawL = analogRead(PIN_EMG_LEFT);
    int rawR = analogRead(PIN_EMG_RIGHT);

    // 기준선(가운데 값)을 천천히 따라가게 함 (약 1초). 센서 가운데 값이 조금씩 흘러가도
    // 숫자가 혼자 올라가지 않게 한다 (2026-12-21 실측: 가운데 약 1640에서 천천히 이동)
    baselineL += (rawL - baselineL) * BASELINE_FOLLOW;
    baselineR += (rawR - baselineR) * BASELINE_FOLLOW;
    int rectL = abs(rawL - (int)baselineL);
    int rectR = abs(rawR - (int)baselineR);

    sumL -= bufL[bufIdx];
    sumR -= bufR[bufIdx];
    bufL[bufIdx] = rectL;
    bufR[bufIdx] = rectR;
    sumL += rectL;
    sumR += rectR;
    bufIdx = (bufIdx + 1) % ENVELOPE_WINDOW;
  }

  unsigned long nowMs = millis();

  // 와이파이 끊기면 주기적으로 자동 재접속
  if (WiFi.status() != WL_CONNECTED && nowMs - lastWifiCheckMs >= WIFI_RETRY_MS) {
    lastWifiCheckMs = nowMs;
    WiFi.disconnect();
    WiFi.begin(WIFI_SSID, WIFI_PASSWORD);
  }

  // 8Hz (125ms마다) Firebase REST PUT + 시리얼 플로터 출력
  if (nowMs - lastSendMs >= SEND_INTERVAL_MS) {
    lastSendMs = nowMs;
    int envL = constrain((int)(sumL / ENVELOPE_WINDOW), 0, 4095);
    int envR = constrain((int)(sumR / ENVELOPE_WINDOW), 0, 4095);

    // 아두이노 시리얼 플로터 확인용
    Serial.printf("l:%d,r:%d\n", envL, envR);

    if (WiFi.status() == WL_CONNECTED && firebaseEndpoint.startsWith("https://")) {
      String payload = "{\"l\":" + String(envL) + ",\"r\":" + String(envR) + ",\"ms\":" + String(nowMs) + "}";
      if (http.begin(secureClient, firebaseEndpoint)) {
        http.addHeader("Content-Type", "application/json");
        int code = http.PUT(payload);
        if (code <= 0) {
          http.end(); // 오류 시 연결 초기화 후 다음 주기에 재시도
        }
      }
    }
  }
}
