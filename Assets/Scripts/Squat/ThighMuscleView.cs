using UnityEngine;
using UnityEngine.UI;

namespace MiriSquat
{
    // [추가] T6: 양쪽 3D 허벅지 메시 색상(연노랑->주황->빨강) + UI 근육 게이지 실시간 표시
    public class ThighMuscleView : MonoBehaviour
    {
        [Header("▼ [연결 참조 (인스펙터에서 드래그 연결)]")]
        [SerializeField] MuscleActivation activation;
        [SerializeField] Renderer leftThighRenderer;
        [SerializeField] Renderer rightThighRenderer;

        [Header("▼ [UI 근육 게이지]")]
        [SerializeField] Image leftGaugeFill;
        [SerializeField] Image rightGaugeFill;
        [SerializeField] UiTextSlot leftPercentText;
        [SerializeField] UiTextSlot rightPercentText;
        [SerializeField] UiTextSlot sensorStatusText;

        [Header("▼ [색상 그라데이션 (연노랑 -> 주황 -> 빨강)]")]
        [SerializeField] Gradient muscleGradient;
        [SerializeField] Color disconnectedColor = new Color(0.55f, 0.58f, 0.62f, 1f);
        [Range(0f, 1.5f)] [SerializeField] float emissionBoost = 0.45f;

        static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int PropColor = Shader.PropertyToID("_Color");
        static readonly int PropEmission = Shader.PropertyToID("_EmissionColor");

        MaterialPropertyBlock mpbLeft;
        MaterialPropertyBlock mpbRight;
        static Sprite fallbackWhiteSprite; // [추가] Source Image가 비어 있어도 Filled 게이지가 정상 작동하도록 1x1 흰색 스프라이트

        void Awake()
        {
            mpbLeft = new MaterialPropertyBlock();
            mpbRight = new MaterialPropertyBlock();

            EnsureGaugeFillable(leftGaugeFill);
            EnsureGaugeFillable(rightGaugeFill);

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

            ApplyRendererColor(leftThighRenderer, mpbLeft, colL, connected ? l : 0f);
            ApplyRendererColor(rightThighRenderer, mpbRight, colR, connected ? r : 0f);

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
                leftPercentText.SetText($"왼쪽 허벅지 힘  {Mathf.RoundToInt(l * 100f)}%");
                rightPercentText.SetText($"오른쪽 허벅지 힘  {Mathf.RoundToInt(r * 100f)}%");
                sensorStatusText.SetText("허벅지 띠 연결됨 · 힘을 주면 색이 변해요");
            }
            else
            {
                leftPercentText.SetText("왼쪽 허벅지 힘  --");
                rightPercentText.SetText("오른쪽 허벅지 힘  --");
                sensorStatusText.SetText("허벅지 띠 연결 확인 중 (카메라로만도 가능해요)");
            }
        }

        void ApplyRendererColor(Renderer rend, MaterialPropertyBlock mpb, Color col, float level01)
        {
            if (rend == null) return;
            rend.GetPropertyBlock(mpb);
            mpb.SetColor(PropBaseColor, col);
            mpb.SetColor(PropColor, col);
            mpb.SetColor(PropEmission, col * (level01 * emissionBoost));
            rend.SetPropertyBlock(mpb);
        }

        // [추가] Image.Type.Filled가 스프라이트 없이 100% 꽉 차는 Unity uGUI 특성을 해결
        static void EnsureGaugeFillable(Image img)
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
