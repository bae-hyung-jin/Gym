using System;

namespace MiriSquat
{
    // [추가] Firebase/ESP32에서 OnEmg로 넘어오는 고정 JSON 구조
    [Serializable]
    public struct EmgFrame
    {
        public float l;  // 왼쪽 허벅지 근전도 엔벨로프 (0~4095)
        public float r;  // 오른쪽 허벅지 근전도 엔벨로프 (0~4095)
        public long ms;  // ESP32 millis()
    }
}
