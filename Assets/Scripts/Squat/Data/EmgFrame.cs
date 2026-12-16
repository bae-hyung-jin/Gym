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
