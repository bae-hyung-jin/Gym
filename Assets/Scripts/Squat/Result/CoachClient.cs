using System;
using System.Collections;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace MiriSquat
{
    // P4-4: 결과 카드에 넣을 AI 코칭 한마디를 받아오는 C# 클라이언트
    // 순서: ① /coach Worker(Tools/coach-worker, 주소가 있을 때만) → ② 헬스장과 같은 Gemini 중계 서버(GeminiClient) → ③ 미리 써 둔 문장 6개
    // API 키는 어느 쪽이든 서버에만 있다. (2026-12-24: Worker를 올린 적이 없어 늘 ③만 나오던 것을 ②로 연결)
    public class CoachClient : MonoBehaviour
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern string MiriGetCoachUrl();
#endif

        [Header("▼ [Cloudflare Worker 주소 (선택. WebGL은 config.js 우선, 비면 Gemini 중계 서버를 쓴다)]")]
        [Tooltip("내 컴퓨터 주소(127.0.0.1)는 에디터에서만 쓴다. 빌드에서는 건너뛴다")]
        [SerializeField] string workerUrl = "http://127.0.0.1:8787/coach";
        [SerializeField] int timeoutSeconds = 6;

        [Header("▼ [Gemini 중계 서버 코칭]")]
        [Tooltip("비워 두면 씬에서 찾고, 없으면 이 오브젝트에 자동으로 붙인다")]
        [SerializeField] GeminiClient geminiClient;
        [Tooltip("이 시간 안에 답이 없으면 미리 써 둔 문장을 쓴다. 결과 화면은 30초 뒤 처음으로 돌아가므로 그보다 짧게 둔다")]
        [SerializeField] float geminiTimeoutSeconds = 12f;

        const int MaxCoachLength = 140; // 카드 4칸에 넘치는 긴 답은 쓰지 않는다

        // Tools/coach-worker/src/index.js의 SYSTEM_PROMPT와 같은 규칙
        const string CoachSystemPrompt =
            "너는 65세 이상 어르신에게 의자에서 앉았다 일어나기 결과를 알려 주는 다정한 한국어 코치다. " +
            "반드시 존댓말로 2문장 이내, 60자 안팎으로 답한다. " +
            "칭찬을 먼저 하고, 다음에 해 볼 한 가지를 부드럽게 알려 준다. " +
            "진단·질병·약 이야기와 헬스장 기구 추천은 하지 않는다. 제목, 목록, 기호 없이 문장만 쓴다.";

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
            string url = string.IsNullOrWhiteSpace(workerUrl) ? "" : workerUrl.Trim();
#if !UNITY_EDITOR
            // 씬에 저장된 내 컴퓨터 주소는 방문자 기기에서는 절대 열리지 않는다
            if (url.Contains("127.0.0.1") || url.Contains("localhost")) url = "";
#endif
            return url;
        }

        IEnumerator SendRoutine(CoachRequest req, Action<string> onComplete)
        {
            string answer = null;

            string url = ResolveWorkerUrl();
            if (!string.IsNullOrEmpty(url))
                yield return AskWorker(url, req, t => answer = t);

            if (string.IsNullOrEmpty(answer))
                yield return AskGemini(req, t => answer = t);

            activeRequest = null;
            onComplete?.Invoke(string.IsNullOrEmpty(answer) ? PickFallback(req) : answer);
        }

        // ① Worker: 성공했을 때만 onAnswer를 부른다
        IEnumerator AskWorker(string url, CoachRequest req, Action<string> onAnswer)
        {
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
                            onAnswer(resp.text.Trim());
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning($"[CoachClient] Worker 응답 파싱 실패: {e.Message}");
                    }
                }
                else
                {
                    Debug.Log($"[CoachClient] Worker 응답 없음({www.error})");
                }
            }
        }

        // ② Gemini: 쓸 수 있는 답일 때만 onAnswer를 부른다. 시간이 지나 온 답은 버린다
        IEnumerator AskGemini(CoachRequest req, Action<string> onAnswer)
        {
            if (geminiClient == null) geminiClient = FindAnyObjectByType<GeminiClient>();
            if (geminiClient == null) geminiClient = gameObject.AddComponent<GeminiClient>();

            string reply = null;
            geminiClient.AskKorean(BuildQuestion(req), r => reply = r ?? "", CoachSystemPrompt);

            float deadline = Time.unscaledTime + geminiTimeoutSeconds;
            while (reply == null && Time.unscaledTime < deadline) yield return null;

            string text = CleanReply(reply);
            if (string.IsNullOrEmpty(text))
                Debug.Log($"[CoachClient] Gemini 답을 쓸 수 없어 기본 문장 사용 ({(reply == null ? "시간 초과" : reply)})");
            else
                onAnswer(text);
        }

        // 오류 표시("[오류] ..."), 빈 답, 너무 긴 답은 ""로 돌려준다
        public static string CleanReply(string reply)
        {
            if (string.IsNullOrWhiteSpace(reply) || reply.StartsWith("[오류]")) return "";
            string t = reply.Replace("*", "").Replace("\r", "").Replace("\n", " ").Trim();
            return t.Length > MaxCoachLength ? "" : t;
        }

        // 결과 숫자를 질문 문장으로 바꾼다 (Tools/coach-worker의 buildUserPrompt와 같은 내용)
        public static string BuildQuestion(CoachRequest d)
        {
            string level = d.level == "above" ? "연령 기준보다 높음" : d.level == "within" ? "연령 기준 안" : "연령 기준보다 조금 낮음";
            string discomfort = d.discomfort == "knee" ? "무릎 불편" : d.discomfort == "back" ? "허리 불편" : "특이 불편 없음";

            var notes = new StringBuilder();
            if (d.feedback != null)
            {
                foreach (string tag in d.feedback)
                {
                    string kor = tag == "lean" ? "상체 숙임" : tag == "asym" ? "좌우 다리 불균형" : tag == "fast" ? "속도가 조금 빠름" : tag == "hidden" ? "화면 벗어남" : "";
                    if (kor.Length == 0) continue;
                    if (notes.Length > 0) notes.Append(", ");
                    notes.Append(kor);
                }
            }

            string q = "30초 의자에서 일어서기 결과:\n" +
                $"- 연령대/성별: {d.ageGroup}세 {(d.sex == "F" ? "여성" : "남성")}\n" +
                $"- 횟수: {d.count}회 ({level})\n" +
                $"- 불편 부위: {discomfort}\n";
            // 허벅지 센서를 안 쓰면 둘 다 0이다. "0% 썼다"는 틀린 말이 나오지 않게 뺀다
            if (d.muscleL > 0f || d.muscleR > 0f)
                q += $"- 허벅지 근육 사용: 왼쪽 {Mathf.RoundToInt(d.muscleL * 100f)}%, 오른쪽 {Mathf.RoundToInt(d.muscleR * 100f)}%\n";
            q += $"- 자세 메모: {(notes.Length > 0 ? notes.ToString() : "특별한 자세 오류 없음")}\n" +
                "이 결과를 보고 어르신께 드릴 다정한 코칭 한마디만 써 줘.";
            return q;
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
