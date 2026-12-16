using System;
using System.Collections;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace MiriSquat
{
    // P4-2: 4칸 결과 카드 (1. 오늘 횟수 / 2. 연령대 기준 비교 + 범위 막대 / 3. 근육 사용 / 4. AI 코칭 한마디 + 면책 문구)
    public class ResultCard : MonoBehaviour
    {
        [Header("▼ [데이터·클라이언트 참조]")]
        [SerializeField] ChairStandNorms normsAsset;
        [SerializeField] CoachClient coachClient;

        [Header("▼ [4칸 결과 카드 텍스트 (TMP 또는 UI Text 연결)]")]
        [SerializeField] UiTextSlot card1CountText;       // 1칸: 오늘 횟수 (크게)
        [SerializeField] UiTextSlot card2NormText;        // 2칸: 연령대 기준 비교 + 체력 나이(참고용)
        [SerializeField] UiTextSlot card3MuscleText;      // 3칸: 양쪽 허벅지 근육 사용 (평균·최고·좌우 차이)
        [SerializeField] UiTextSlot card4CoachText;       // 4칸: AI 코칭 한마디
        [SerializeField] UiTextSlot citationText;         // 기준표 출처 작은 글씨
        [SerializeField] UiTextSlot disclaimerText;       // 하단 면책 문구

        [Header("▼ [2칸 범위 막대 (선택 연결)]")]
        [SerializeField] RectTransform normBarTrack;
        [SerializeField] RectTransform normBarMarker;

        [Header("▼ [실생활 도움 유머 일러스트 (선택)]")]
        [SerializeField] UnityEngine.UI.Image benefitIllustration;
        [SerializeField] UiTextSlot benefitHumorText;

        [Header("▼ [이미지 저장 시 숨길 버튼 묶음 (선택)]")]
        [SerializeField] GameObject buttonsToHideOnCapture;

        const string Disclaimer = "이 결과는 건강 진단이 아닌 참고용입니다. 운동 전 몸 상태는 의료진과 상의하세요.";

#if UNITY_WEBGL && !UNITY_EDITOR
        // 기존 Assets/Plugins/WebGL/FileDownload.jslib 의 DownloadFile 재사용
        [DllImport("__Internal")] static extern void DownloadFile(string name, byte[] data, int size);
#endif

        ChairStandNorms runtimeNorms;

        public ChairStandNorms ActiveNorms
        {
            get
            {
                if (normsAsset != null) return normsAsset;
                if (runtimeNorms == null) runtimeNorms = ChairStandNorms.CreateRuntimeDefault();
                return runtimeNorms;
            }
        }

        public void ShowResult(
            int count,
            int startAge,
            bool isFemale,
            string discomfortCode,
            float avgLeft,
            float avgRight,
            float peakLeft,
            float peakRight,
            bool hadEmg,
            string[] feedbackTags)
        {
            var eval = ActiveNorms.Evaluate(startAge, isFemale, count);

            // 1칸: 오늘 횟수
            card1CountText.SetText($"{count}회");

            // 2칸: 연령대 기준 비교 + 체력 나이(참고용) + 다음 목표
            card2NormText.SetText($"{eval.levelSummary}\n{eval.levelDetail}\n체력 나이: {eval.fitnessAgeText}\n다음 목표: {eval.nextGoalCount}회");
            UpdateNormBar(eval.barPosition01);

            // 3칸: 허벅지 근육 사용 (왼/오른 평균·최고, 좌우 차이 표시)
            if (hadEmg || avgLeft > 0.01f || avgRight > 0.01f)
            {
                int al = Mathf.RoundToInt(avgLeft * 100f);
                int ar = Mathf.RoundToInt(avgRight * 100f);
                int pl = Mathf.RoundToInt(peakLeft * 100f);
                int pr = Mathf.RoundToInt(peakRight * 100f);
                string balance = Mathf.Abs(al - ar) >= 15
                    ? (al > ar ? "\n왼쪽 다리를 조금 더 많이 쓰셨어요." : "\n오른쪽 다리를 조금 더 많이 쓰셨어요.")
                    : "\n양쪽 다리를 고르게 잘 쓰셨어요.";
                card3MuscleText.SetText($"왼쪽 허벅지 평균 {al}% (최고 {pl}%)\n오른쪽 허벅지 평균 {ar}% (최고 {pr}%){balance}");
            }
            else
            {
                card3MuscleText.SetText("허벅지 띠 없이 측정했어요\n(카메라 자세 측정으로 잘 마쳤어요!)");
            }

            // 출처 및 면책 문구 + 유머러스한 실생활 도움 한마디
            citationText.SetText(eval.sourceCitation);
            disclaimerText.SetText(Disclaimer);
            benefitHumorText.SetText(PickLifeHumor(eval.levelCode));
            if (benefitIllustration != null)
            {
                benefitIllustration.preserveAspect = true;
                benefitIllustration.gameObject.SetActive(benefitIllustration.sprite != null);
            }

            // 4칸: Claude AI 코칭 한마디 (P4-4 지정 로딩 문구 -> 응답/기본 문구)
            card4CoachText.SetText("코치가 한마디 준비 중이에요…");
            Speech.Say($"수고하셨어요! 서른 초 동안 {Speech.KoreanCount(count)} 번 일어나셨고, {eval.levelSummary}.");

            var req = new CoachClient.CoachRequest
            {
                count = count,
                ageGroup = eval.ageGroupCode,
                sex = isFemale ? "F" : "M",
                level = eval.levelCode,
                discomfort = string.IsNullOrEmpty(discomfortCode) ? "none" : discomfortCode,
                muscleL = Mathf.Round(avgLeft * 100f) / 100f,
                muscleR = Mathf.Round(avgRight * 100f) / 100f,
                feedback = feedbackTags ?? Array.Empty<string>(),
            };

            if (coachClient != null)
            {
                int stopCountAtRequest = Speech.StopCount; // [추가] 답이 오기 전에 화면이 바뀌면 읽지 않는다
                coachClient.RequestCoaching(req, (coachText) =>
                {
                    card4CoachText.SetText(coachText);
                    if (Speech.StopCount == stopCountAtRequest) Speech.Say(coachText);
                });
            }
            else
            {
                string localFallback = CoachClient.PickFallback(req);
                card4CoachText.SetText(localFallback);
            }
        }

        void UpdateNormBar(float pos01)
        {
            if (normBarTrack == null || normBarMarker == null) return;
            float w = normBarTrack.rect.width;
            if (w <= 1f) return;
            float x = Mathf.Lerp(-w * 0.5f, w * 0.5f, Mathf.Clamp01(pos01));
            var p = normBarMarker.anchoredPosition;
            p.x = x;
            normBarMarker.anchoredPosition = p;
        }

        static string PickLifeHumor(string levelCode)
        {
            if (levelCode == "above")
                return "소파에서 로켓 발사! '아이고 무릎이야' 없이 계단도 두 칸씩 거뜬해요!";
            if (levelCode == "below")
                return "시작이 반! 매일 TV 광고 시간마다 5번씩만 일어나도 걸음이 확 가벼워져요!";
            return "지하철 빈자리 쟁탈전 우승 예약! 방바닥에서도 짚지 않고 번쩍 일어나는 튼튼한 하체!";
        }

        // 버튼 OnClick()에 연결: 결과 카드 PNG 저장
        public void SaveResultImage()
        {
            StartCoroutine(CaptureAndSaveRoutine());
        }

        IEnumerator CaptureAndSaveRoutine()
        {
            if (buttonsToHideOnCapture != null) buttonsToHideOnCapture.SetActive(false);
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            if (buttonsToHideOnCapture != null) buttonsToHideOnCapture.SetActive(true);

            byte[] png = tex.EncodeToPNG();
            Destroy(tex);

            string fileName = $"미리와봄_스쿼트결과_{DateTime.Now:yyyyMMdd_HHmm}.png";
#if UNITY_WEBGL && !UNITY_EDITOR
            DownloadFile(fileName, png, png.Length);
#else
            string path = Path.Combine(Application.persistentDataPath, fileName);
            File.WriteAllBytes(path, png);
            Debug.Log($"[ResultCard] 이미지 저장 완료: {path}");
#endif
        }
    }
}
