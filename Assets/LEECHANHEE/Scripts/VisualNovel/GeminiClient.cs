using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace VisualNovel
{
    /// <summary>
    /// Thin client for Google AI Studio (Gemini) generateContent REST API.
    /// Asks the model for a structured <see cref="NpcTurn"/> via JSON response mode.
    ///
    /// The system prompt is split into a STABLE part (protocol + static profile, identical
    /// every turn) and a VOLATILE part (live trust/scene state). When
    /// <see cref="useContextCaching"/> is on, the stable part is uploaded once to Gemini's
    /// explicit context cache and reused across turns — the big 13-layer block is then billed
    /// at the discounted cache rate instead of full price every turn. If caching is off or
    /// unavailable, it falls back to sending the whole prompt inline (unchanged behavior).
    /// Everything here is plain REST (no SDK) so it transplants by copying the folder.
    /// </summary>
    public class GeminiClient : MonoBehaviour
    {
        [Tooltip("API key from Google AI Studio (aistudio.google.com/apikey). " +
                 "Leave EMPTY to keep the key out of the scene/source — it is then resolved " +
                 "from env var or a local key file (see resolveKeyFromEnvOrFile).")]
        public string apiKey = "";

        [Tooltip("When apiKey is empty, resolve it (in order) from: env GEMINI_API_KEY, " +
                 "env-pointed file GEMINI_API_KEY_FILE, <project>/gemini.key (Editor), " +
                 "or persistentDataPath/gemini.key (builds). Keeps the key portable and unleaked.")]
        public bool resolveKeyFromEnvOrFile = true;

        [Tooltip("Model id. 기본 gemini-3.5-flash(GA·고지능). 빠름 우선이면 gemini-2.5-flash. " +
                 "런타임에 우하단 '모델' 버튼으로 전환 가능(ModelSelectorUI).")]
        public string model = "gemini-3.5-flash";

        [Tooltip("Gemini 3 thinking level: \"low\" (cheap, good for dialogue), \"high\" (deep reasoning), " +
                 "or empty for the model default. Lower = fewer billed thinking tokens.")]
        public string thinkingLevel = "low";

        [Tooltip("응답 최대 토큰. 지연/과다출력 방지용. 너무 낮으면 JSON이 잘려 파싱 실패하니 여유있게 둘 것.")]
        public int maxOutputTokens = 1024;

        [Header("Resilience (503/429/overload)")]
        [Tooltip("자동 재시도 횟수 (503/429/5xx/네트워크 오류 시 지수 백오프).")]
        public int maxRetries = 4;
        [Tooltip("첫 재시도 대기 시간(초). 이후 2배씩 증가. 429(RPM)는 분당 리셋이라 여유 있게.")]
        public float retryBaseDelay = 2.5f;
        [Tooltip("기본 모델이 계속 과부하면 전환할 대체 모델. 비우면 폴백 안 함.")]
        public string fallbackModel = "gemini-2.5-flash";

        [Header("Context caching (cost saver)")]
        [Tooltip("Cache the big stable prompt server-side and reuse it each turn (~70% input cost cut). " +
                 "Falls back to inline automatically if the model/quota doesn't support caching.")]
        public bool useContextCaching = false;
        [Tooltip("How long Gemini keeps the cached prompt alive, in seconds.")]
        public int cacheTtlSeconds = 1800;

        const string Base = "https://generativelanguage.googleapis.com/v1beta/";

        // Cached resolution so we don't hit the disk/env every turn.
        string resolvedKey;
        bool resolvedOnce;

        /// <summary>The key actually used for requests: the inline field if set, else env/file.</summary>
        public string EffectiveKey
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(apiKey)) return apiKey.Trim();
                if (!resolveKeyFromEnvOrFile) return "";
                if (!resolvedOnce) { resolvedKey = ResolveExternalKey(); resolvedOnce = true; }
                return resolvedKey;
            }
        }

        public bool HasKey => !string.IsNullOrWhiteSpace(EffectiveKey);

        // Where the resolved key came from (for the F1 self-diagnostic overlay).
        public string KeySource { get; private set; } = "none";

        // Looks for the key outside the scene so it never has to be committed/shared.
        string ResolveExternalKey()
        {
            // 1. Environment variable (best for CI / per-machine setup).
            string env = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
            if (!string.IsNullOrWhiteSpace(env)) { KeySource = "env GEMINI_API_KEY"; return env.Trim(); }

            // 2. A file path pointed at by an env var.
            string envFile = Environment.GetEnvironmentVariable("GEMINI_API_KEY_FILE");
            string k = ReadKeyFile(envFile);
            if (!string.IsNullOrEmpty(k)) { KeySource = "file (GEMINI_API_KEY_FILE)"; return k; }

            // 3. <project root>/gemini.key — handy in the Editor (Application.dataPath ends with /Assets).
            try
            {
                string projectRoot = Directory.GetParent(Application.dataPath)?.FullName;
                if (!string.IsNullOrEmpty(projectRoot))
                {
                    string path = Path.Combine(projectRoot, "gemini.key");
                    k = ReadKeyFile(path);
                    if (!string.IsNullOrEmpty(k)) { KeySource = "file (<project>/gemini.key)"; return k; }
                }
            }
            catch (Exception e) { Debug.LogWarning("[VisualNovel] project key path failed: " + e.Message); }

            // 4. persistentDataPath/gemini.key — works in standalone builds.
            k = ReadKeyFile(Path.Combine(Application.persistentDataPath, "gemini.key"));
            if (!string.IsNullOrEmpty(k)) { KeySource = "file (persistentDataPath/gemini.key)"; return k; }

            KeySource = "none";
            return "";
        }

        // Reads a key file. Accepts a bare key, "GEMINI_API_KEY=...", or "key=..."; skips blanks/# comments.
        static string ReadKeyFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "";
            try
            {
                if (!File.Exists(path)) return "";
                foreach (var raw in File.ReadAllLines(path))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    int eq = line.IndexOf('=');
                    if (eq > 0 && line.Substring(0, eq).ToUpperInvariant().Contains("KEY"))
                        return line.Substring(eq + 1).Trim();
                    return line; // bare key on its own line
                }
            }
            catch (Exception e) { Debug.LogWarning("[VisualNovel] key file read failed (" + path + "): " + e.Message); }
            return "";
        }

        // Explicit-cache state (per session).
        string cachedName;          // "cachedContents/xxxx" once created
        int cachedForHash;          // hash of the stable text the cache holds
        bool cacheDisabled;         // set if caching failed once — stop retrying this session

        /// <summary>Send one turn. <paramref name="stableSystem"/> is cacheable; <paramref name="volatileState"/> changes each turn.</summary>
        public void SendTurn(string stableSystem, string volatileState, List<ChatMessage> history,
                             Action<NpcTurn> onSuccess, Action<string> onError)
        {
            StartCoroutine(SendRoutine(stableSystem, volatileState, history, onSuccess, onError));
        }

        // ---- lightweight one-shot helpers (memory summary / farewell / last words) ----

        [Serializable] public class MemorySummary { public string summary; public string[] notes; }

        /// <summary>오래된 대화를 압축해 누적 요약 + 영속 노트로 만든다(3계층 기억의 b/c층).</summary>
        public void Summarize(string priorSummary, string foldText, Action<MemorySummary> onDone, Action<string> onError)
        {
            StartCoroutine(SummarizeRoutine(priorSummary, foldText, onDone, onError));
        }

        IEnumerator SummarizeRoutine(string priorSummary, string foldText, Action<MemorySummary> onDone, Action<string> onError)
        {
            if (!HasKey) { onError?.Invoke("no key"); yield break; }

            string sys = "너는 비주얼노벨 대화의 '기억 압축기'다. 아래 [기존 요약]과 [새 대화]를 합쳐, " +
                         "인물이 다음에 대화를 이어갈 때 알아야 할 맥락만 간결한 한국어로 정리하라. " +
                         "summary: 3~5문장 누적 요약. notes: 플레이어가 밝힌 사실·약속·갈등 등 '꼭 기억할' 짧은 항목 배열(최대 6개). 군더더기 금지.";
            string user = "[기존 요약]\n" + (string.IsNullOrWhiteSpace(priorSummary) ? "(없음)" : priorSummary) +
                          "\n\n[새 대화]\n" + foldText;

            var sb = new StringBuilder(foldText.Length + 512);
            sb.Append('{');
            sb.Append("\"systemInstruction\":{\"parts\":[{\"text\":\"").Append(Esc(sys)).Append("\"}]},");
            sb.Append("\"contents\":[{\"role\":\"user\",\"parts\":[{\"text\":\"").Append(Esc(user)).Append("\"}]}],");
            sb.Append("\"generationConfig\":{")
              .Append("\"temperature\":0.3,")
              .Append("\"maxOutputTokens\":512,")
              .Append("\"responseMimeType\":\"application/json\",")
              .Append("\"responseSchema\":{\"type\":\"OBJECT\",\"properties\":{")
              .Append("\"summary\":{\"type\":\"STRING\"},")
              .Append("\"notes\":{\"type\":\"ARRAY\",\"items\":{\"type\":\"STRING\"}}},")
              .Append("\"required\":[\"summary\"]}");
            string think = ThinkingConfigJson(model);
            if (!string.IsNullOrEmpty(think)) sb.Append(think);
            sb.Append("}}");

            string url = Base + "models/" + model + ":generateContent?key=" + UnityWebRequest.EscapeURL(EffectiveKey);
            using (var req = new UnityWebRequest(url, "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(sb.ToString()));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                yield return req.SendWebRequest();

                if (req.result != UnityWebRequest.Result.Success)
                { onError?.Invoke($"HTTP {req.responseCode} {req.error}"); yield break; }

                try
                {
                    var resp = JsonUtility.FromJson<GeminiResponse>(req.downloadHandler.text);
                    string inner = resp?.candidates != null && resp.candidates.Length > 0
                        ? resp.candidates[0].content?.parts?[0].text : null;
                    var ms = string.IsNullOrEmpty(inner) ? null : JsonUtility.FromJson<MemorySummary>(inner);
                    if (ms == null || string.IsNullOrWhiteSpace(ms.summary)) { onError?.Invoke("parse"); yield break; }
                    ms.notes ??= Array.Empty<string>();
                    onDone?.Invoke(ms);
                }
                catch (Exception e) { onError?.Invoke("parse: " + e.Message); }
            }
        }

        /// <summary>한 줄 대사 등 단발 텍스트 생성(작별 인사·유언용). 구조화 없이 순수 텍스트를 돌려준다.</summary>
        public void GenerateText(string system, string user, Action<string> onDone, Action<string> onError, int maxTokens = 160)
        {
            StartCoroutine(GenerateTextRoutine(system, user, onDone, onError, maxTokens));
        }

        IEnumerator GenerateTextRoutine(string system, string user, Action<string> onDone, Action<string> onError, int maxTokens)
        {
            if (!HasKey) { onError?.Invoke("no key"); yield break; }

            var sb = new StringBuilder(1024);
            sb.Append('{');
            if (!string.IsNullOrEmpty(system))
                sb.Append("\"systemInstruction\":{\"parts\":[{\"text\":\"").Append(Esc(system)).Append("\"}]},");
            sb.Append("\"contents\":[{\"role\":\"user\",\"parts\":[{\"text\":\"").Append(Esc(user)).Append("\"}]}],");
            sb.Append("\"generationConfig\":{\"temperature\":0.9,\"maxOutputTokens\":").Append(maxTokens);
            string think = ThinkingConfigJson(model);   // ",\"thinkingConfig\":{...}" (선행 콤마 포함) 또는 null
            if (!string.IsNullOrEmpty(think)) sb.Append(think);
            sb.Append("}}");

            string url = Base + "models/" + model + ":generateContent?key=" + UnityWebRequest.EscapeURL(EffectiveKey);
            using (var req = new UnityWebRequest(url, "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(sb.ToString()));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                yield return req.SendWebRequest();

                if (req.result != UnityWebRequest.Result.Success)
                { onError?.Invoke($"HTTP {req.responseCode} {req.error}"); yield break; }

                try
                {
                    var resp = JsonUtility.FromJson<GeminiResponse>(req.downloadHandler.text);
                    string text = resp?.candidates != null && resp.candidates.Length > 0
                        ? resp.candidates[0].content?.parts?[0].text : null;
                    if (string.IsNullOrWhiteSpace(text)) { onError?.Invoke("empty"); yield break; }
                    onDone?.Invoke(text.Trim());
                }
                catch (Exception e) { onError?.Invoke("parse: " + e.Message); }
            }
        }

        IEnumerator SendRoutine(string stableSystem, string volatileState, List<ChatMessage> history,
                                Action<NpcTurn> onSuccess, Action<string> onError)
        {
            if (!HasKey)
            {
                onError?.Invoke("API key not found. Set it on the component, or provide env GEMINI_API_KEY " +
                                "/ a gemini.key file in the project root.");
                yield break;
            }

            bool wantCache = useContextCaching && !cacheDisabled;

            // Ensure a cache exists for the current stable prompt (lazy, recreated if it changed).
            if (wantCache)
            {
                int hash = stableSystem.GetHashCode();
                if (cachedName == null || cachedForHash != hash)
                {
                    yield return EnsureCache(stableSystem, hash);
                    if (cacheDisabled) wantCache = false; // creation failed → fall back this and future calls
                }
            }

            string useModel = model;
            int attempt = 0;
            bool fellBack = false;

            while (true)
            {
                // Fallback runs uncached (the cache was built for the original model).
                string body = wantCache
                    ? BuildCachedBody(cachedName, volatileState, history, useModel)
                    : BuildInlineBody(stableSystem + "\n" + volatileState, history, useModel);

                string url = Base + "models/" + useModel + ":generateContent?key=" + UnityWebRequest.EscapeURL(EffectiveKey);
                UnityWebRequest.Result result;
                long code;
                string errText;
                using (var req = new UnityWebRequest(url, "POST"))
                {
                    req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                    req.downloadHandler = new DownloadHandlerBuffer();
                    req.SetRequestHeader("Content-Type", "application/json");
                    yield return req.SendWebRequest();

                    result = req.result;
                    code = req.responseCode;
                    errText = req.error + "\n" + req.downloadHandler.text;

                    if (result == UnityWebRequest.Result.Success)
                    {
                        NpcTurn turn = ParseTurn(req.downloadHandler.text, out string perr);
                        if (turn == null) { onError?.Invoke(perr); yield break; }
                        onSuccess?.Invoke(turn);
                        yield break;
                    }
                }

                // Transient server/overload/network errors are retryable; 4xx (except 429) are not.
                bool retryable = result == UnityWebRequest.Result.ConnectionError
                              || code == 429 || code == 500 || code == 502 || code == 503 || code == 504;

                if (retryable && attempt < maxRetries)
                {
                    attempt++;
                    float delay = retryBaseDelay * Mathf.Pow(2, attempt - 1);
                    Debug.LogWarning($"[VisualNovel] {useModel} HTTP {code} — {attempt}/{maxRetries} 재시도 ({delay:0.0}s 후)…");
                    yield return new WaitForSecondsRealtime(delay);
                    continue;
                }

                if (retryable && !fellBack && !string.IsNullOrEmpty(fallbackModel) && fallbackModel != useModel)
                {
                    fellBack = true;
                    useModel = fallbackModel;
                    wantCache = false;
                    attempt = 0;
                    Debug.LogWarning($"[VisualNovel] 기본 모델 과부하 지속 — 대체 모델 '{fallbackModel}'로 전환.");
                    continue;
                }

                onError?.Invoke($"HTTP {code} {errText}");
                yield break;
            }
        }

        // Create (or refresh) an explicit context cache holding the stable system prompt.
        IEnumerator EnsureCache(string stableSystem, int hash)
        {
            string url = Base + "cachedContents?key=" + UnityWebRequest.EscapeURL(EffectiveKey);
            var sb = new StringBuilder(stableSystem.Length + 256);
            sb.Append("{\"model\":\"models/").Append(model).Append("\",")
              .Append("\"systemInstruction\":{\"parts\":[{\"text\":\"").Append(Esc(stableSystem)).Append("\"}]},")
              .Append("\"ttl\":\"").Append(Mathf.Max(60, cacheTtlSeconds)).Append("s\"}");

            using (var req = new UnityWebRequest(url, "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(sb.ToString()));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                yield return req.SendWebRequest();

                if (req.result != UnityWebRequest.Result.Success)
                {
                    // Most common: prompt below the model's cache minimum, or model/quota unsupported.
                    Debug.LogWarning("[VisualNovel] Context caching unavailable, using inline prompt. " +
                                     $"HTTP {(int)req.responseCode}: {req.downloadHandler.text}");
                    cacheDisabled = true;
                    cachedName = null;
                    yield break;
                }

                var resp = JsonUtility.FromJson<CacheCreateResponse>(req.downloadHandler.text);
                if (resp == null || string.IsNullOrEmpty(resp.name))
                {
                    Debug.LogWarning("[VisualNovel] Cache create returned no name, using inline prompt.");
                    cacheDisabled = true;
                    yield break;
                }
                cachedName = resp.name;
                cachedForHash = hash;
                Debug.Log($"[VisualNovel] Context cache ready: {cachedName} (ttl {cacheTtlSeconds}s).");
            }
        }

        // ---- body builders ----

        string BuildInlineBody(string systemPrompt, List<ChatMessage> history, string activeModel)
        {
            var sb = new StringBuilder(8192);
            sb.Append('{');
            sb.Append("\"systemInstruction\":{\"parts\":[{\"text\":\"").Append(Esc(systemPrompt)).Append("\"}]},");
            AppendContents(sb, history, null);
            sb.Append(',');
            AppendGenerationConfig(sb, activeModel);
            sb.Append('}');
            return sb.ToString();
        }

        // Cached: no systemInstruction (it lives in the cache); the volatile state is prepended
        // to the latest user turn so role alternation stays valid.
        string BuildCachedBody(string cacheName, string volatileState, List<ChatMessage> history, string activeModel)
        {
            var sb = new StringBuilder(4096);
            sb.Append('{');
            sb.Append("\"cachedContent\":\"").Append(Esc(cacheName)).Append("\",");
            AppendContents(sb, history, volatileState);
            sb.Append(',');
            AppendGenerationConfig(sb, activeModel);
            sb.Append('}');
            return sb.ToString();
        }

        // Writes "contents":[...]. If volatilePrefix is set, it's prepended to the LAST user message.
        static void AppendContents(StringBuilder sb, List<ChatMessage> history, string volatilePrefix)
        {
            int lastUser = -1;
            if (!string.IsNullOrEmpty(volatilePrefix))
                for (int i = history.Count - 1; i >= 0; i--)
                    if (history[i].role == ChatMessage.Role.Player) { lastUser = i; break; }

            sb.Append("\"contents\":[");
            for (int i = 0; i < history.Count; i++)
            {
                var m = history[i];
                string role = m.role == ChatMessage.Role.Player ? "user" : "model";
                string text = (i == lastUser)
                    ? "[현재 상태 갱신 — 이 정보를 반영해 답하라]\n" + volatilePrefix + "\n\n" + m.text
                    : m.text;
                if (i > 0) sb.Append(',');
                sb.Append("{\"role\":\"").Append(role).Append("\",\"parts\":[{\"text\":\"")
                  .Append(Esc(text)).Append("\"}]}");
            }
            sb.Append(']');
        }

        // 모델별 thinking 설정 JSON 조각을 만든다(앞에 콤마 포함, 없으면 null).
        //  · gemini-3*       → thinkingLevel(low/high)
        //  · gemini-2.5-flash → thinkingBudget:0 (thinking 끔 → 응답 지연 대폭 감소)
        //  · 그 외           → 생략(모델 기본값)
        string ThinkingConfigJson(string model)
        {
            if (string.IsNullOrEmpty(model)) return null;
            if (model.StartsWith("gemini-3", StringComparison.OrdinalIgnoreCase))
                return string.IsNullOrEmpty(thinkingLevel)
                    ? null
                    : ",\"thinkingConfig\":{\"thinkingLevel\":\"" + thinkingLevel + "\"}";
            if (model.IndexOf("2.5-flash", StringComparison.OrdinalIgnoreCase) >= 0)
                return ",\"thinkingConfig\":{\"thinkingBudget\":0}";
            return null;
        }

        void AppendGenerationConfig(StringBuilder sb, string activeModel)
        {
            sb.Append("\"generationConfig\":{")
                .Append("\"temperature\":0.9,")
                .Append("\"maxOutputTokens\":").Append(maxOutputTokens).Append(",")
                .Append("\"responseMimeType\":\"application/json\",")
                .Append("\"responseSchema\":{")
                    .Append("\"type\":\"OBJECT\",")
                    .Append("\"properties\":{")
                        .Append("\"narration\":{\"type\":\"STRING\"},")
                        .Append("\"reply\":{\"type\":\"STRING\"},")
                        .Append("\"trustDelta\":{\"type\":\"INTEGER\"},")
                        .Append("\"suggestions\":{\"type\":\"ARRAY\",\"items\":{\"type\":\"STRING\"}},")
                        .Append("\"emotionPrimary\":{\"type\":\"STRING\"},")
                        .Append("\"emotionSecondary\":{\"type\":\"STRING\"},")
                        .Append("\"goalAchieved\":{\"type\":\"BOOLEAN\"}")
                    .Append("},")
                    .Append("\"required\":[\"reply\",\"trustDelta\",\"suggestions\"],")
                    .Append("\"propertyOrdering\":[\"narration\",\"reply\",\"trustDelta\",\"suggestions\",\"emotionPrimary\",\"emotionSecondary\",\"goalAchieved\"]")
                .Append('}');
            // 모델별 thinking 제어(지연/비용 절감). 2.5-flash는 thinking을 꺼서 응답을 빠르게.
            string thinkJson = ThinkingConfigJson(activeModel);
            if (!string.IsNullOrEmpty(thinkJson)) sb.Append(thinkJson);
            sb.Append('}');
        }

        static NpcTurn ParseTurn(string responseJson, out string error)
        {
            error = null;
            try
            {
                var resp = JsonUtility.FromJson<GeminiResponse>(responseJson);
                if (resp?.candidates == null || resp.candidates.Length == 0)
                { error = "No candidates in Gemini response:\n" + responseJson; return null; }

                var parts = resp.candidates[0].content?.parts;
                if (parts == null || parts.Length == 0)
                { error = "No content parts in Gemini response."; return null; }

                string inner = parts[0].text;
                var turn = JsonUtility.FromJson<NpcTurn>(inner);
                if (turn == null || string.IsNullOrEmpty(turn.reply))
                { error = "Could not parse NpcTurn from:\n" + inner; return null; }

                turn.suggestions ??= Array.Empty<string>();
                return turn;
            }
            catch (Exception e)
            {
                error = "Parse error: " + e.Message + "\n" + responseJson;
                return null;
            }
        }

        static string Esc(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length + 16);
            foreach (char c in s)
            {
                switch (c)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '"': sb.Append("\\\""); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.ToString();
        }

        [Serializable] class CacheCreateResponse { public string name; }
    }
}
