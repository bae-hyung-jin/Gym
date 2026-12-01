using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace MiriSquat
{
    // P3-5: 모니터 상단 고정 안내("👉 옆의 아이패드를 눌러 주세요" / 오프라인 안내) 및
    // 아이패드 선택 항목 0.5초 노랑 강조 표시 담당 HUD
    public class StationHud : MonoBehaviour
    {
        [Header("▼ [연결 참조]")]
        [SerializeField] RemoteBridge remoteBridge;

        [Header("▼ [모니터 상단 배너 (선택 연결)]")]
        [SerializeField] UiTextSlot remoteBannerText;
        [SerializeField] Image remoteBannerBg;
        [SerializeField] UiTextSlot stepTitleText;
        [SerializeField] UiTextSlot stepSubText;

        [Header("▼ [아이패드 선택 시 0.5초 노랑 강조 배지 (선택 연결)]")]
        [SerializeField] GameObject highlightBadgeRoot;
        [SerializeField] Image highlightBadgeBg;
        [SerializeField] UiTextSlot highlightBadgeText;
        [SerializeField] float highlightDuration = 0.5f;

        [Header("▼ [색상]")]
        [SerializeField] Color onlineBannerColor = new Color(1.00f, 0.77f, 0.19f, 1f);  // #FFC531
        [SerializeField] Color offlineBannerColor = new Color(0.85f, 0.32f, 0.25f, 1f);
        [SerializeField] Color highlightColor = new Color(1.00f, 0.77f, 0.19f, 1f);     // #FFC531

        Coroutine hideRoutine;

        void Awake()
        {
            if (remoteBridge == null) remoteBridge = GetComponent<RemoteBridge>() ?? RemoteBridge.Instance;
            if (highlightBadgeRoot != null) highlightBadgeRoot.SetActive(false);
        }

        void OnEnable()
        {
            if (remoteBridge == null) remoteBridge = RemoteBridge.Instance;
            if (remoteBridge != null)
            {
                remoteBridge.OnlineStatusChanged += OnOnlineChanged;
                remoteBridge.UiPublished += OnUiPublished;
                RefreshBanner(remoteBridge.IsOnline);
                if (remoteBridge.CurrentUi != null) OnUiPublished(remoteBridge.CurrentUi);
            }
        }

        void OnDisable()
        {
            if (remoteBridge != null)
            {
                remoteBridge.OnlineStatusChanged -= OnOnlineChanged;
                remoteBridge.UiPublished -= OnUiPublished;
            }
        }

        void OnOnlineChanged(bool online)
        {
            RefreshBanner(online);
        }

        void OnUiPublished(RemoteUiPayload ui)
        {
            if (ui == null) return;
            stepTitleText.SetText(ui.title);
            stepSubText.SetText(ui.sub);
            RefreshBanner(remoteBridge == null || remoteBridge.IsOnline);
        }

        void RefreshBanner(bool online)
        {
            if (!online)
            {
                remoteBannerText.SetText("아이패드 연결 중이에요");
                if (remoteBannerBg != null) remoteBannerBg.color = offlineBannerColor;
                return;
            }

            bool hasOptions = remoteBridge != null && remoteBridge.CurrentUi != null
                              && remoteBridge.CurrentUi.options != null && remoteBridge.CurrentUi.options.Count > 0;
            remoteBannerText.SetText(hasOptions ? "👉 옆의 아이패드를 눌러 주세요" : "큰 화면을 보며 천천히 움직여 주세요");
            if (remoteBannerBg != null) remoteBannerBg.color = onlineBannerColor;
        }

        public void ShowSelectionHighlight(string optionId, string label)
        {
            if (highlightBadgeRoot == null) return;
            highlightBadgeRoot.SetActive(true);
            if (highlightBadgeBg != null) highlightBadgeBg.color = highlightColor;
            highlightBadgeText.SetText($"선택됨: {label}");

            if (hideRoutine != null) StopCoroutine(hideRoutine);
            hideRoutine = StartCoroutine(HideHighlightLater());
        }

        IEnumerator HideHighlightLater()
        {
            yield return new WaitForSeconds(highlightDuration);
            if (highlightBadgeRoot != null) highlightBadgeRoot.SetActive(false);
            hideRoutine = null;
        }
    }
}
