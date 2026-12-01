using System;

namespace MiriSquat
{
    // [추가] 브라우저 MediaPipe JS에서 OnPose로 넘어오는 고정 JSON 구조
    [Serializable]
    public struct PoseFrame
    {
        public float t;     // 초 단위 시간 (performance.now() / 1000)
        public bool ok;     // 사람이 잡혔는지 (vis >= 0.5)
        public float lk;    // 왼 무릎 각도(도)
        public float rk;    // 오른 무릎 각도(도)
        public float lean;  // 상체 기울기(도, 0 = 꼿꼿)
        public float vis;   // 하체 가시성 평균 (0~1)
    }
}
