using System;
using System.Collections.Generic;

namespace VisualNovel
{
    /// <summary>
    /// Structured single turn returned by the AI, parsed from JSON.
    /// The schema is enforced server-side via Gemini's responseSchema.
    /// </summary>
    [Serializable]
    public class NpcTurn
    {
        public string narration;        // 지문/나레이션: 객관적 상황·행동 서술. 이름표 없이 별도 페이지로 먼저 출력.
        public string reply;            // 대사: 캐릭터가 입으로 말하는 말만. 이름표와 함께 다음 페이지로 출력.
        public int trustDelta;          // Change in trust this turn (roughly -20..+20).
        public string[] suggestions;    // Suggested "good" player replies, offered as clickable choices.
        public string emotionPrimary;   // Primary emotion from the character's palette (layer 09).
        public string emotionSecondary; // Secondary emotion from the palette.
        public bool goalAchieved;       // 플레이어가 이번에 이 인물의 '목표'를 완료하도록 도왔다고 모델이 판단하면 true.
    }

    /// <summary>One message in the running conversation history.</summary>
    public class ChatMessage
    {
        public enum Role { Player, Npc }
        public readonly Role role;
        public readonly string text;
        public ChatMessage(Role role, string text) { this.role = role; this.text = text; }
    }

    // ---- Gemini REST response shapes (only the fields we actually read) ----
    [Serializable] public class GeminiResponse { public GeminiCandidate[] candidates; }
    [Serializable] public class GeminiCandidate { public GeminiContent content; }
    [Serializable] public class GeminiContent { public GeminiPart[] parts; }
    [Serializable] public class GeminiPart { public string text; }
}
