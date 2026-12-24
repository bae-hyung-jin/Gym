using System;
using System.Collections;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;

// Gemini에 질문하고 답을 문자열로 돌려준다. 키는 StreamingAssets/gemini_key.txt 한 줄(Git 제외 파일)에서 읽는다.
public class GeminiClient : MonoBehaviour
{
    // GeminiClient.cs 상단 모델 선언부
    // 무료 등급 한도: gemini-4-hydrogen은 분당 5회·하루 20회라 금방 막힌다.
    // 그래서 분당 15회·하루 500회인 gemini-3.5-flash-lite를 메인으로, 같은 한도의 gemini-3.1-flash-lite를 폴백으로 쓴다.
    [SerializeField] string model = "gemini-3.5-flash-lite";
    [SerializeField] string fallbackModel = "gemini-3.1-flash-lite"; // 대체: 503/429 발생 시 넘어갈 폴백 모델

    // 429(한도 초과)를 낸 모델은 잠시 건너뛴다. 연속으로 막히면 1분 → 5분 → 30분으로 늘린다.
    static readonly System.Collections.Generic.Dictionary<string, float> blockedUntil = new();
    static readonly System.Collections.Generic.Dictionary<string, int> strikeCount = new();
    static readonly float[] CooldownSteps = { 60f, 300f, 1800f };

    static bool IsBlocked(string m) =>
        blockedUntil.TryGetValue(m, out var t) && Time.realtimeSinceStartup < t;

    static void MarkResult(string m, long code)
    {
        if (code == 429)
        {
            strikeCount.TryGetValue(m, out var n);
            float wait = CooldownSteps[Mathf.Min(n, CooldownSteps.Length - 1)];
            strikeCount[m] = n + 1;
            blockedUntil[m] = Time.realtimeSinceStartup + wait;
            Debug.LogWarning($"[Gemini] {m} 한도 초과(429) - {wait:0}초 동안 건너뜁니다.");
        }
        else if (code == 200)
        {
            strikeCount.Remove(m);
            blockedUntil.Remove(m);
        }
    }
    [TextArea, SerializeField] string systemPrompt =
        "너는 어르신을 돕는 헬스장 AI 트레이너다. 두세 문장으로 쉽고 다정하게 한국어로 답한다. " +
        "현재 헬스장에는 체스트프레스, 플레이트 로디드 벤치프레스, 랫풀다운, 풀업바, 암컬 머신, 파워 레그프레스, 레그 익스텐션, 라잉 레그컬, 힙 어덕션, V-스쿼트, 천국의 계단(스텝밀) 총 11종 기구와 GX룸이 있으니 질문과 불편 부위에 맞춰 다양한 기구를 골고루 추천해 줘. " +
        "'광배근' 같은 어려운 말 대신 '등 근육'처럼 쉬운 말을 쓴다. 아프다는 말이 나오면 운동을 멈추고 쉬게 하며, 병이나 치료는 단정하지 않는다. " +
        "횟수를 권할 때는 10회 안팎으로 가볍게, 쉬었다 해도 된다고 말한다.";

    // ---- API 키와 중계 서버 ----
    // 빌드(웹·PC)에는 키를 넣지 않는다. 빌드는 우리 서버의 nginx 중계(relayUrl)로 보내고, 서버가 키를 붙여 Google에 전달한다.
    // 에디터에서만 프로젝트 폴더의 UserSettings/gemini_key.txt(Git 제외)를 읽어 Google에 바로 보낸다.
    public const string EditorKeyPath = "UserSettings/gemini_key.txt";
    const string GoogleBase = "https://generativelanguage.googleapis.com/v1beta/";

    [Tooltip("빌드에서 쓸 Gemini 중계 주소. 끝은 /로 끝난다. Tools/server/nginx-gemini-relay.conf 참고")]
    [SerializeField] string relayUrl = DefaultRelayUrl;
    const string DefaultRelayUrl = "https://seowon2003.duckdns.org/gemini/";
    [Tooltip("켜면 에디터에서도 키 파일 대신 중계 서버를 쓴다 (중계 서버 테스트용)")]
    [SerializeField] bool useRelayInEditor = false;
    [Tooltip("비워 둔다. 씬에 저장되어 Git에 올라가고 빌드에도 들어간다. 키는 UserSettings/gemini_key.txt에 둔다")]
    [SerializeField] string fallbackApiKey;

    string apiKey;   // 에디터에서 Google에 바로 보낼 때만 채워진다
    bool useRelay;   // true면 키 없이 relayUrl로 보낸다
    bool keyResolved;

    void ResolveKey()
    {
        if (keyResolved) return;
        keyResolved = true;

        // 씬에 예전 중계 주소(hyungjin.duckdns.org, 지금은 응답 없음)가 저장돼 있으면 현재 서버로 바꾼다
        if (string.IsNullOrEmpty(relayUrl) || relayUrl.Contains("hyungjin.duckdns.org"))
            relayUrl = DefaultRelayUrl;

#if UNITY_EDITOR
        if (!useRelayInEditor)
        {
            try
            {
                if (System.IO.File.Exists(EditorKeyPath))
                    apiKey = System.IO.File.ReadAllText(EditorKeyPath).Trim();
            }
            catch (Exception e) { Debug.LogWarning($"[GeminiClient] 키 파일을 읽지 못했습니다: {e.Message}"); }

            if (string.IsNullOrEmpty(apiKey) && !string.IsNullOrEmpty(fallbackApiKey))
                apiKey = fallbackApiKey.Trim();

            if (!string.IsNullOrEmpty(apiKey)) return;
            Debug.LogWarning($"[GeminiClient] {EditorKeyPath}가 없어 중계 서버({relayUrl})를 씁니다.");
        }
#else
        // 빌드: 실수로 Inspector에 키를 넣은 경우에만 직접 호출한다(권장하지 않음).
        if (!string.IsNullOrEmpty(fallbackApiKey)) { apiKey = fallbackApiKey.Trim(); return; }
#endif
        useRelay = !string.IsNullOrEmpty(relayUrl);
    }

    // 키를 쓸 수 있거나 중계 서버가 있으면 true
    bool CanCall { get { ResolveKey(); return useRelay || !string.IsNullOrEmpty(apiKey); } }

    string Endpoint(string path) => (useRelay ? (relayUrl.EndsWith("/") ? relayUrl : relayUrl + "/") : GoogleBase) + path;

    UnityWebRequest NewPost(string path, byte[] body, int timeout)
    {
        var req = new UnityWebRequest(Endpoint(path), "POST");
        req.uploadHandler = new UploadHandlerRaw(body);
        req.downloadHandler = new DownloadHandlerBuffer();
        req.SetRequestHeader("Content-Type", "application/json");
        if (!useRelay) req.SetRequestHeader("x-goog-api-key", apiKey);
        // 중계 서버를 거치면 첫 요청이 8초 가까이 걸릴 때가 있어 최소 15초를 준다
        req.timeout = useRelay ? Mathf.Max(timeout, 15) : timeout;
        return req;
    }

    void Awake()
    {
        // 씬에 한도가 낮은 모델(하루 20회 이하)이나 예전 모델명이 저장돼 있으면 무료 한도가 넉넉한 모델로 바꾼다.
        // 결제를 설정해 gemini-4-hydrogen을 다시 쓰려면 아래 목록에서 빼고 Inspector에서 지정한다.
        if (string.IsNullOrEmpty(model) || model == "gemini-4-hydrogen" || model == "gemini-3.8-flash" || model == "gemini-3.6-flash" || model == "gemini-3.5-flash" || model.StartsWith("gemini-2.") || model.StartsWith("gemini-1."))
            model = "gemini-3.5-flash-lite";
        if (string.IsNullOrEmpty(fallbackModel) || fallbackModel == model || fallbackModel == "gemini-4-hydrogen" || fallbackModel == "gemini-3.5-flash" || fallbackModel == "gemini-3.1-pro" || fallbackModel.StartsWith("gemini-2.") || fallbackModel.StartsWith("gemini-1."))
            fallbackModel = model == "gemini-3.1-flash-lite" ? "gemini-3.5-flash-lite" : "gemini-3.1-flash-lite";

        ResolveKey();
    }

    [Serializable] class Part { public string text; public bool thought; } // [수정] 생각(thought) 파트 구분용 필드 추가
    [Serializable] class Content { public Part[] parts; }
    [Serializable] class ThinkingCfg { public string thinkingLevel = "LOW"; } // [추가] Gemini 4 내부 생각 토큰을 줄여 빠르게 응답
    [Serializable] class GenCfg { public int maxOutputTokens = 2048; }        // [수정] 생각 토큰 + 한국어 답변이 중간에 안 잘리게 320 -> 2048 확대
    [Serializable] class GenCfg4 { public int maxOutputTokens = 2048; public ThinkingCfg thinkingConfig = new ThinkingCfg(); }
    [Serializable] class Request { public Content system_instruction; public Content[] contents; public GenCfg generationConfig = new GenCfg(); }
    [Serializable] class Request4 { public Content system_instruction; public Content[] contents; public GenCfg4 generationConfig = new GenCfg4(); }
    [Serializable] class Candidate { public Content content; }
    [Serializable] class Response { public Candidate[] candidates; }

    // 질문 하나를 보내고 답(또는 오류 문구)을 onDone으로 돌려준다.
    // system을 넘기면 기본 역할(systemPrompt: 헬스장 기구 추천 트레이너) 대신 그 역할로 답한다.
    public void Ask(string question, Action<string> onDone, string system = null) => StartCoroutine(AskRoutine(question, onDone, system));

    // 화면에 띄우고 읽어 줄 코칭용: 한국어로만 답하게 하고, 영어·베트남어 같은 라틴 문자 단어가 섞이면 한 번 다시 묻는다.
    // 그래도 섞이면 "[오류] 외국어"를 돌려줘 부르는 쪽이 기구별 기본 문구를 쓰게 한다.
    const string KoreanOnlyRule = "\n반드시 한국어로만 답해. 영어나 베트남어 등 다른 언어 단어는 한 글자도 쓰지 마.";

    public void AskKorean(string question, Action<string> onDone, string system = null)
    {
        Ask(question + KoreanOnlyRule, first =>
        {
            if (first.StartsWith("[오류]") || !HasForeignWord(first)) { onDone(first); return; }
            Debug.LogWarning("[GeminiClient] 외국어가 섞여 다시 요청합니다: " + first);
            Ask(question + KoreanOnlyRule, second =>
                onDone(second.StartsWith("[오류]") || !HasForeignWord(second) ? second : "[오류] 외국어"), system);
        }, system);
    }

    // 라틴 문자(악센트 문자 포함: sâu 등)가 한 글자라도 있으면 true
    public static bool HasForeignWord(string text) =>
        System.Text.RegularExpressions.Regex.IsMatch(text ?? "", "[A-Za-z\u00C0-\u024F\u1E00-\u1EFF]");

    IEnumerator AskRoutine(string question, Action<string> onDone, string system)
    {
        if (!CanCall)
        {
            Debug.LogWarning("[GeminiClient] API 키와 중계 서버가 없어 기구별 폴백 코칭으로 전환합니다.");
            onDone("[오류] API 키 없음");
            yield break;
        }

        var sysInstr = new Content { parts = new[] { new Part { text = string.IsNullOrEmpty(system) ? systemPrompt : system } } };
        var usrCont  = new[] { new Content { parts = new[] { new Part { text = question } } } };
        long lastCode = 0;

        // 시도할 모델 후보 목록 (우선순위 순서)
        var models = new System.Collections.Generic.List<string>();
        void AddM(string m) { if (!string.IsNullOrEmpty(m) && !models.Contains(m)) models.Add(m); }
        AddM(model);
        AddM(fallbackModel);

        foreach (var m in models)
        {
            if (IsBlocked(m)) { lastCode = 429; continue; }

            // [수정] Gemini 4 모델에는 thinkingLevel=LOW를 함께 보내 응답 속도를 높이고 문장 잘림을 방지
            string jsonStr = m.StartsWith("gemini-4")
                ? JsonUtility.ToJson(new Request4 { system_instruction = sysInstr, contents = usrCont })
                : JsonUtility.ToJson(new Request  { system_instruction = sysInstr, contents = usrCont });
            var json = Encoding.UTF8.GetBytes(jsonStr);

            using var req = NewPost($"models/{m}:generateContent", json, 7);
            Debug.Log($"[Gemini] 질문 전송: {m}{(useRelay ? " (중계 서버)" : "")}");
            yield return req.SendWebRequest();
            MarkResult(m, req.responseCode);

            if (req.result == UnityWebRequest.Result.Success)
            {
                var res = JsonUtility.FromJson<Response>(req.downloadHandler.text);
                var ok = res?.candidates != null && res.candidates.Length > 0 && res.candidates[0].content?.parts?.Length > 0;
                if (ok)
                {
                    // [수정] 최신 Gemini는 답변을 여러 parts 조각으로 나눠 보내므로 thought를 제외한 모든 텍스트 조각을 이어 붙인다
                    var sb = new StringBuilder();
                    foreach (var p in res.candidates[0].content.parts)
                        if (!p.thought && !string.IsNullOrEmpty(p.text)) sb.Append(p.text);
                    var fullText = sb.ToString().Trim();
                    if (!string.IsNullOrEmpty(fullText))
                    {
                        Debug.Log($"[Gemini] {m} 응답 성공");
                        onDone(fullText);
                        yield break;
                    }
                }
            }

            lastCode = req.responseCode;
            Debug.LogWarning($"[Gemini] {m} 응답 코드: {lastCode} - {req.error}");
            // 503(과부하) 또는 429(속도제한) 발생 시 대기하지 않고 다음 후보 모델로 즉시 전환
        }

        // [수정] 모든 모델 실패 시 [오류] 접두어를 반환해 DoorSurvey의 기구별 맞춤 폴백 코칭이 정확히 실행되도록 함
        onDone($"[오류] {lastCode}");
    }

    // ---- [추가] Gemini 4 + Google Search Grounding으로 실제 유튜브 운동 영상 검색 ----
    [Serializable] class SearchTool { public string type = "google_search"; }
    [Serializable] class SearchInterReq
    {
        public string model;
        public string input;
        public SearchTool[] tools;
    }
    [Serializable] class SearchCitation { public string type; public string url; public string title; }
    [Serializable] class SearchContent { public string type; public string text; public SearchCitation[] annotations; }
    [Serializable] class SearchStep { public string type; public SearchContent[] content; }
    [Serializable] class SearchInterRes { public SearchStep[] steps; }

    static readonly Regex YouTubeIdRegex = new Regex(
        @"(?:youtube\.com\/(?:watch\?v=|embed\/|shorts\/)|youtu\.be\/)([A-Za-z0-9_-]{11})",
        RegexOptions.Compiled);

    // 불편 부위와 추천 기구에 맞는 실제 유튜브 시니어 운동 영상을 구글 검색으로 찾아 (url, 설명) 반환한다.
    // 못 찾으면 ("", "")을 돌려주어 DoorSurvey의 검수된 안전 영상으로 자동 폴백된다.
    public void SearchYouTubeVideo(string discomfortSummary, string recommendedRoute, Action<string, string> onDone)
        => StartCoroutine(SearchYouTubeRoutine(discomfortSummary, recommendedRoute, onDone));

    IEnumerator SearchYouTubeRoutine(string discomfortSummary, string recommendedRoute, Action<string, string> onDone)
    {
        if (!CanCall)
        {
            Debug.LogWarning("[Gemini Search] API 키와 중계 서버가 없어 검수된 기본 영상으로 전환합니다.");
            onDone("", "");
            yield break;
        }

        string prompt =
            $"65세 이상 어르신이 '{discomfortSummary}' 불편함이 있을 때 안전하게 따라 할 수 있는 한국어 유튜브 운동 시범 영상을 구글 검색해서 1개만 찾아줘.\n" +
            $"추천 코스 참고: {recommendedRoute.Replace("\n", ", ")}\n" +
            "반드시 실제 존재하는 youtube.com 또는 youtu.be 전체 주소를 포함하고, 어르신이 이해하기 쉽게 왜 이 영상이 좋은지 1문장으로만 짧게 설명해줘.";

        var reqObj = new SearchInterReq
        {
            model = model,
            input = prompt,
            tools = new[] { new SearchTool() }
        };
        var json = Encoding.UTF8.GetBytes(JsonUtility.ToJson(reqObj));

        using var req = NewPost("interactions", json, 10);

        Debug.Log($"[Gemini Search] 실시간 유튜브 영상 검색 시작 ({model})...");
        yield return req.SendWebRequest();

        if (req.result == UnityWebRequest.Result.Success)
        {
            var res = JsonUtility.FromJson<SearchInterRes>(req.downloadHandler.text);
            string foundUrl = "";
            string foundText = "";

            if (res?.steps != null)
            {
                for (int s = res.steps.Length - 1; s >= 0; s--)
                {
                    var st = res.steps[s];
                    if (st?.type != "model_output" || st.content == null) continue;
                    foreach (var c in st.content)
                    {
                        if (c == null) continue;
                        // 1) 공식 구글 검색 인용(annotations)에서 실제 유튜브 URL 우선 추출
                        if (string.IsNullOrEmpty(foundUrl) && c.annotations != null)
                        {
                            foreach (var a in c.annotations)
                            {
                                if (a != null && !string.IsNullOrEmpty(a.url))
                                {
                                    var m = YouTubeIdRegex.Match(a.url);
                                    if (m.Success)
                                    {
                                        foundUrl = "https://www.youtube.com/watch?v=" + m.Groups[1].Value;
                                        break;
                                    }
                                }
                            }
                        }
                        // 2) 응답 텍스트에서도 유튜브 URL 추출 + 설명 텍스트 수집
                        if (!string.IsNullOrEmpty(c.text))
                        {
                            if (string.IsNullOrEmpty(foundText)) foundText = c.text.Trim();
                            if (string.IsNullOrEmpty(foundUrl))
                            {
                                var m = YouTubeIdRegex.Match(c.text);
                                if (m.Success)
                                    foundUrl = "https://www.youtube.com/watch?v=" + m.Groups[1].Value;
                            }
                        }
                    }
                }
            }

            if (!string.IsNullOrEmpty(foundUrl))
            {
                // URL 문자열을 제거해 깔끔한 한국어 한 줄 설명만 추출
                string cleanDesc = Regex.Replace(foundText, @"https?://\S+", "").Trim();
                if (cleanDesc.Length > 90) cleanDesc = cleanDesc.Substring(0, 90) + "...";
                Debug.Log($"[Gemini Search] 유튜브 영상 발견: {foundUrl}");
                onDone(foundUrl, cleanDesc);
                yield break;
            }
        }
        else
        {
            Debug.LogWarning($"[Gemini Search] 검색 실패 ({req.responseCode}): {req.error}");
        }

        onDone("", "");
    }

    // ---- 음성(TTS) ----
    [SerializeField] string ttsModel = "gemini-3.8-flash-tts";
    [SerializeField] string ttsFallbackModel = "gemini-3.8-flash-lite-tts";
    [SerializeField] string voiceName = "Kore";
    [SerializeField] bool preferGoogleTts = false;
    [SerializeField] bool useGoogleTtsFallback = true;

    [Serializable] class TtsPrebuilt { public string voiceName; }
    [Serializable] class TtsVoiceCfg { public TtsPrebuilt prebuiltVoiceConfig; }
    [Serializable] class TtsSpeechCfg { public TtsVoiceCfg voiceConfig; }
    [Serializable] class TtsGenCfg { public string[] responseModalities; public TtsSpeechCfg speechConfig; }
    [Serializable] class TtsRequest { public Content[] contents; public TtsGenCfg generationConfig; }
    [Serializable] class InlineData { public string mimeType; public string data; }
    [Serializable] class AudioPart { public InlineData inlineData; }
    [Serializable] class AudioContent { public AudioPart[] parts; }
    [Serializable] class AudioCandidate { public AudioContent content; }
    [Serializable] class AudioResponse { public AudioCandidate[] candidates; }

    // Interactions API schema (REST returns steps[].content[] audio blocks)
    [Serializable] class TtsInterContent { public string type = "text"; public string text; }
    [Serializable] class TtsInterInput { public string type = "user_input"; public TtsInterContent[] content; }
    [Serializable] class TtsInterRespFormat { public string type = "audio"; }
    [Serializable] class TtsInterVoice { public string voice; }
    [Serializable] class TtsInterGenCfg { public TtsInterVoice[] speech_config; }
    [Serializable] class TtsInterReq
    {
        public string model;
        public TtsInterInput[] input;
        public TtsInterRespFormat response_format;
        public TtsInterGenCfg generation_config;
    }
    [Serializable] class TtsInterAudio { public string type; public string data; public string mime_type; }
    [Serializable] class TtsInterStep { public string type; public TtsInterAudio[] content; }
    [Serializable] class TtsInterRes { public TtsInterStep[] steps; public TtsInterAudio output_audio; }

    // 글을 음성으로 바꿔 AudioClip으로 돌려준다. 실패하면 null.
    public void Synthesize(string text, Action<AudioClip> onDone) => StartCoroutine(SynthRoutine(text, onDone));

    IEnumerator SynthRoutine(string text, Action<AudioClip> onDone)
    {
        if (preferGoogleTts)
        {
            yield return StartCoroutine(GoogleTtsRoutine(text, onDone));
            yield break;
        }

        if (CanCall)
        {
            // 1. Interactions API 시도 (gemini-3.8-flash-tts / gemini-3.8-flash-lite-tts 공식 REST 규격)
            foreach (var tm in new[] { ttsModel, ttsFallbackModel })
            {
                if (string.IsNullOrEmpty(tm) || IsBlocked(tm)) continue;
                var interBody = new TtsInterReq
                {
                    model = tm,
                    input = new[] { new TtsInterInput { content = new[] { new TtsInterContent { text = text } } } },
                    response_format = new TtsInterRespFormat(),
                    generation_config = new TtsInterGenCfg { speech_config = new[] { new TtsInterVoice { voice = voiceName } } }
                };
                var interJson = Encoding.UTF8.GetBytes(JsonUtility.ToJson(interBody));
                using (var req = NewPost("interactions", interJson, 6))
                {
                    yield return req.SendWebRequest();
                    MarkResult(tm, req.responseCode);
                    if (req.result == UnityWebRequest.Result.Success)
                    {
                        var res = JsonUtility.FromJson<TtsInterRes>(req.downloadHandler.text);
                        TtsInterAudio aud = res?.output_audio;
                        if ((aud == null || string.IsNullOrEmpty(aud.data)) && res?.steps != null)
                        {
                            for (int s = res.steps.Length - 1; s >= 0 && aud == null; s--)
                            {
                                var st = res.steps[s];
                                if (st?.type == "model_output" && st.content != null)
                                {
                                    for (int c = st.content.Length - 1; c >= 0; c--)
                                    {
                                        if (st.content[c]?.type == "audio" && !string.IsNullOrEmpty(st.content[c].data))
                                        {
                                            aud = st.content[c];
                                            break;
                                        }
                                    }
                                }
                            }
                        }
                        if (aud != null && !string.IsNullOrEmpty(aud.data))
                        {
                            var clip = ToClip(Convert.FromBase64String(aud.data), aud.mime_type);
                            if (clip != null) { onDone(clip); yield break; }
                        }
                    }
                    else
                    {
                        Debug.LogWarning($"[Gemini Interactions TTS] {tm} 실패 {req.responseCode} {req.error}");
                    }
                }
            }

            // 2. generateContent API 시도 (대체)
            var body = new TtsRequest
            {
                contents = new[] { new Content { parts = new[] { new Part { text = text } } } },
                generationConfig = new TtsGenCfg
                {
                    responseModalities = new[] { "AUDIO" },
                    speechConfig = new TtsSpeechCfg { voiceConfig = new TtsVoiceCfg { prebuiltVoiceConfig = new TtsPrebuilt { voiceName = voiceName } } }
                }
            };
            var json = Encoding.UTF8.GetBytes(JsonUtility.ToJson(body));
            foreach (var m in new[] { ttsModel, ttsFallbackModel })
            {
                if (string.IsNullOrEmpty(m) || IsBlocked(m)) continue;
                using var req = NewPost($"models/{m}:generateContent", json, 5);
                yield return req.SendWebRequest();
                MarkResult(m, req.responseCode);
                if (req.result == UnityWebRequest.Result.Success)
                {
                    var res = JsonUtility.FromJson<AudioResponse>(req.downloadHandler.text);
                    var d = res?.candidates != null && res.candidates.Length > 0 ? res.candidates[0].content?.parts?[0]?.inlineData : null;
                    if (d != null && !string.IsNullOrEmpty(d.data))
                    {
                        var clip = ToClip(Convert.FromBase64String(d.data), d.mimeType);
                        if (clip != null) { onDone(clip); yield break; }
                    }
                }
            }
        }

        // 3. Google Translate TTS 폴백 (지연 없이 안정적인 음성 출력)
        if (useGoogleTtsFallback)
        {
            Debug.Log($"[GeminiClient] Google TTS로 전환하여 음성을 합성합니다: \"{text}\"");
            yield return StartCoroutine(GoogleTtsRoutine(text, onDone));
            yield break;
        }

        onDone(null);
    }

    IEnumerator GoogleTtsRoutine(string text, Action<AudioClip> onDone)
    {
        string encoded = UnityWebRequest.EscapeURL(text);
        string url = "https://translate.google.com/translate_tts?ie=UTF-8&total=1&idx=0&client=tw-ob&tl=ko&q=" + encoded;
        using var www = UnityWebRequestMultimedia.GetAudioClip(url, AudioType.MPEG);
        yield return www.SendWebRequest();
        if (www.result == UnityWebRequest.Result.Success)
        {
            var clip = DownloadHandlerAudioClip.GetContent(www);
            if (clip != null)
            {
                onDone(clip);
                yield break;
            }
        }
        Debug.LogWarning($"[Google TTS 실패] {www.error} (HTTP {www.responseCode})");
        onDone(null);
    }

    // WAV 또는 24kHz 16비트 PCM을 AudioClip으로 바꾼다
    static AudioClip ToClip(byte[] b, string mime)
    {
        int rate = 24000, ch = 1, start = 0;
        int dataLength = b.Length;

        // RIFF WAV 헤더 분석 시 data 크기만큼만 정확히 자름 (후미 잡음 방지)
        if (b.Length > 44 && b[0] == 'R' && b[1] == 'I' && b[2] == 'F' && b[3] == 'F')
        {
            ch = BitConverter.ToInt16(b, 22);
            rate = BitConverter.ToInt32(b, 24);
            for (var i = 12; i + 8 < b.Length;)
            {
                var size = BitConverter.ToInt32(b, i + 4);
                if (b[i] == 'd' && b[i + 1] == 'a' && b[i + 2] == 't' && b[i + 3] == 'a')
                {
                    start = i + 8;
                    dataLength = Mathf.Min(b.Length, start + size);
                    break;
                }
                i += 8 + size;
            }
        }
        else if (mime != null && mime.Contains("rate="))
        {
            int.TryParse(mime.Substring(mime.IndexOf("rate=") + 5).Split(';')[0], out rate);
        }

        var n = (dataLength - start) / 2;
        if (n <= 0) return null;

        var f = new float[n];
        for (var i = 0; i < n; i++)
        {
            f[i] = BitConverter.ToInt16(b, start + i * 2) / 32768f;
        }

        // 끝부분 0.05초 페이드아웃 (화이트 노이즈 제거)
        int fadeLength = Mathf.Min(f.Length, 1200);
        for (int i = 0; i < fadeLength; i++)
        {
            int index = f.Length - 1 - i;
            float fadeRatio = (float)i / fadeLength;
            f[index] *= fadeRatio;
        }

        var clip = AudioClip.Create("trainer_voice", n / ch, ch, rate, false);
        clip.SetData(f, 0);
        return clip;
    }
}