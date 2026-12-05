using UnityEngine;
using UnityEngine.UI;

namespace MiriSquat
{
    // P5-2: 양쪽 허벅지 UI 근육 게이지 뷰 (Image fillAmount + "근육 사용 72%", 미연결 시 회색 + "센서 연결 확인 중")
    public class MuscleGaugeView : MonoBehaviour
    {
        [Header("▼ [연결 참조]")]
        [SerializeField] MuscleActivation activation;
        [SerializeField] Image leftGaugeFill;
        [SerializeField] Image rightGaugeFill;
        [SerializeField] UiTextSlot leftPercentText;
        [SerializeField] UiTextSlot rightPercentText;
        [SerializeField] UiTextSlot sensorStatusText;

        [Header("▼ [색상 설정]")]
        [SerializeField] Gradient muscleGradient;
        [SerializeField] Color disconnectedColor = new Color(0.55f, 0.58f, 0.62f, 1f);

        static Sprite fallbackWhiteSprite;

        void Awake()
        {
            if (activation == null) activation = GetComponent<MuscleActivation>();
            EnsureFillable(leftGaugeFill);
            EnsureFillable(rightGaugeFill);

            if (muscleGradient == null || muscleGradient.colorKeys.Length < 2)
            {
                muscleGradient = new Gradient();
                muscleGradient.SetKeys(
                    new[]
                    {
                        new GradientColorKey(new Color(1.00f, 0.94f, 0.45f), 0.0f), // 연노랑
                        new GradientColorKey(new Color(1.00f, 0.58f, 0.10f), 0.5f), // 주황
                        new GradientColorKey(new Color(0.95f, 0.20f, 0.16f), 1.0f), // 빨강
                    },
                    new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) }
                );
            }
        }

        void Update()
        {
            if (activation == null) return;

            bool connected = activation.IsConnected;
            float l = connected ? activation.NormalizedLeft : 0f;
            float r = connected ? activation.NormalizedRight : 0f;

            Color colL = connected ? muscleGradient.Evaluate(l) : disconnectedColor;
            Color colR = connected ? muscleGradient.Evaluate(r) : disconnectedColor;

            if (leftGaugeFill != null)
            {
                leftGaugeFill.fillAmount = connected ? Mathf.Max(0.05f, l) : 1f;
                leftGaugeFill.color = colL;
            }
            if (rightGaugeFill != null)
            {
                rightGaugeFill.fillAmount = connected ? Mathf.Max(0.05f, r) : 1f;
                rightGaugeFill.color = colR;
            }

            if (connected)
            {
                leftPercentText.SetText($"왼쪽 근육 사용 {Mathf.RoundToInt(l * 100f)}%");
                rightPercentText.SetText($"오른쪽 근육 사용 {Mathf.RoundToInt(r * 100f)}%");
                sensorStatusText.SetText("허벅지 띠 연결됨 · 힘을 주면 색이 변해요");
            }
            else
            {
                leftPercentText.SetText("왼쪽 근육 사용 --");
                rightPercentText.SetText("오른쪽 근육 사용 --");
                sensorStatusText.SetText("센서 연결 확인 중");
            }
        }

        static void EnsureFillable(Image img)
        {
            if (img == null) return;
            if (img.sprite == null)
            {
                if (fallbackWhiteSprite == null)
                {
                    var tex = Texture2D.whiteTexture;
                    fallbackWhiteSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
                }
                img.sprite = fallbackWhiteSprite;
            }
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            img.fillOrigin = (int)Image.OriginHorizontal.Left;
        }
    }
}
