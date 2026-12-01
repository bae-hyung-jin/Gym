using System;
using System.Collections;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace MiriSquat
{
    // P4-4: Cloudflare Worker(/coach)를 통해 Claude AI 코칭 한마디를 받아오는 C# 클라이언트
    // API 키는 Worker 비밀값에만 두고, 실패·타임아웃·null이면 미리 써 둔 안전한 시니어 코칭 문장 6개 중 선택한다.
    public class CoachClient : MonoBehaviour
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern string MiriGetCoachUrl();
#endif

        [Header("▼ [Cloudflare Worker 주소 (빌드마다 인스펙터에서 변경, WebGL은 config.js 우선)]")]
        [SerializeField] string workerUrl = "http://127.0.0.1:8787/coach";
        [SerializeField] int timeoutSeconds = 6;

        [Serializable]
        public class CoachRequest
        {
            public int count;
            public string ageGroup;    // "70-74"
            public string sex;         // "F" | "M"
            public string level;       // "above" | "within" | "below"
            public string discomfort;  // "none" | "knee" | "back"
            public float muscleL;
            public float muscleR;
            public string[] feedback;
        }

        [Serializable]
        class CoachResponse
        {
            public string text;
        }

        // 미리 써 둔 안전한 시니어 코칭 문장 6개 (Worker 미실행/오류 시 자동 사용)
        static readonly string[] FallbackMessages =
        {
            "오늘도 힘차게 일어나셔서 정말 멋지세요! 다음에도 지금처럼 천천히 호흡하며 이어가 보세요.",
            "기준 범위 안에서 아주 안정적으로 해내셨어요! 발바닥으로 바닥을 고르게 밀며 연습하면 더 탄탄해져요.",
            "끝까지 포기하지 않고 참여하신 것만으로도 훌륭해요! 하루에 다섯 번씩만 꾸준히 해 보셔도 한결 가벼워져요.",
            "무릎을 배려하며 편한 범위로 잘 움직이셨어요! 아프지 않은 높이에서 천천히 반복해 보세요.",
            "상체를 바르게 세우려는 노력이 아주 좋아요! 다음에는 가슴을 살짝 펴고 정면을 보며 일어나 보세요.",
            "양쪽 다리를 열심히 쓰시느라 수고 많으셨어요! 다음에는 양발에 무게를 똑같이 실어 천천히 해 보세요.",
        };

        Coroutine activeRequest;

        public void RequestCoaching(CoachRequest req, Action<string> onComplete)
        {
            if (activeRequest != null) StopCoroutine(activeRequest);
            activeRequest = StartCoroutine(SendRoutine(req, onComplete));
        }

        string ResolveWorkerUrl()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                string cfgUrl = MiriGetCoachUrl();
                if (!string.IsNullOrWhiteSpace(cfgUrl)) return cfgUrl.Trim();
            }
            catch (Exception) { }
#endif
            return string.IsNullOrWhiteSpace(workerUrl) ? "" : workerUrl.Trim();
        }

        IEnumerator SendRoutine(CoachRequest req, Action<string> onComplete)
        {
            string fallback = PickFallback(req);
            string url = ResolveWorkerUrl();

            if (string.IsNullOrWhiteSpace(url))
            {
                onComplete?.Invoke(fallback);
                activeRequest = null;
                yield break;
            }

            string json = JsonUtility.ToJson(req);
            using (var www = new UnityWebRequest(url, "POST"))
            {
                byte[] bodyRaw = Encoding.UTF8.GetBytes(json);
                www.uploadHandler = new UploadHandlerRaw(bodyRaw);
                www.downloadHandler = new DownloadHandlerBuffer();
                www.SetRequestHeader("Content-Type", "application/json");
                www.timeout = Mathf.Max(2, timeoutSeconds);

                yield return www.SendWebRequest();

                if (www.result == UnityWebRequest.Result.Success)
                {
                    try
                    {
                        var resp = JsonUtility.FromJson<CoachResponse>(www.downloadHandler.text);
                        if (resp != null && !string.IsNullOrWhiteSpace(resp.text))
                        {
                            onComplete?.Invoke(resp.text.Trim());
                            activeRequest = null;
                            yield break;
                        }
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning($"[CoachClient] 응답 파싱 실패, 기본 문장 사용: {e.Message}");
                    }
                }
                else
                {
                    Debug.Log($"[CoachClient] Worker 응답 없음({www.error}), 기본 문장 사용");
                }
            }

            onComplete?.Invoke(fallback);
            activeRequest = null;
        }

        public static string PickFallback(CoachRequest req)
        {
            if (req == null) return FallbackMessages[1];
            if (req.discomfort == "knee") return FallbackMessages[3];

            if (req.feedback != null)
            {
                for (int i = 0; i < req.feedback.Length; i++)
                {
                    if (req.feedback[i] == "lean") return FallbackMessages[4];
                    if (req.feedback[i] == "asym") return FallbackMessages[5];
                }
            }

            if (req.level == "above") return FallbackMessages[0];
            if (req.level == "below") return FallbackMessages[2];
            return FallbackMessages[1];
        }
    }
}
