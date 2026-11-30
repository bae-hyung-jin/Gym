using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiriSquat
{
    // [추가] 인스펙터에서 TMP_Text와 일반 UI Text 중 편한 쪽을 연결해도 모두 동작하는 공용 텍스트 슬롯
    [Serializable]
    public struct UiTextSlot
    {
        public TMP_Text tmp;
        public Text legacy;

        public void SetText(string value)
        {
            if (tmp != null) tmp.text = value;
            if (legacy != null) legacy.text = value;
        }

        public void SetColor(Color color)
        {
            if (tmp != null) tmp.color = color;
            if (legacy != null) legacy.color = color;
        }
    }
}
