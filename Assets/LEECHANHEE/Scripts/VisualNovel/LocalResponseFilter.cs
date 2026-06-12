using System.Collections.Generic;
using VisualNovel.Data;

namespace VisualNovel
{
    /// <summary>
    /// Implements layer 11 (Turn Budget &amp; Cooldown Manager) entirely on the Unity side, so
    /// trivial / repetitive / hostile interactions are answered locally at ZERO API token cost.
    /// The <see cref="DialogueManager"/> consults this before every free-chat API call.
    ///
    /// Rules (from 11_Turn_Budget_&amp;_Cooldown_Manager.json):
    ///  • short input (&lt; 5 chars)         → canned dummy line by trust tier
    ///  • same input repeated 3× in 5 turns → irritation line
    ///  • trust &lt; 20 for 3 turns straight  → banish line + close, lock for N turns
    ///  • daily turn budget (default 30)     → only real API turns count; dummies are exempt
    /// Pure C# (no Unity types beyond the data SOs) → transplants with the folder.
    /// </summary>
    public class LocalResponseFilter
    {
        public bool enabled = true;

        // Tunables (mirror the protocol; safe defaults).
        public int shortInputMaxChars = 4;          // "< 5" → length <= 4
        public int lowTrustThreshold = 20;
        public int consecutiveLowTrustLimit = 3;
        public int banishLockTurns = 10;
        public int repetitionWindow = 5;
        public int repetitionThreshold = 3;
        public int dailyTurnBudget = 30;

        public enum Outcome { CallApi, LocalReply, Banish }
        public struct Result { public Outcome outcome; public string reply; public string reason; }

        int consecutiveLowTrust;
        int banishLockRemaining;
        int apiTurnsUsed;
        int neutralRot, hostileRot, irritationRot, lockRot;
        readonly List<string> recentInputs = new();

        public int ApiTurnsUsed => apiTurnsUsed;

        static readonly string[] IrritationLines =
        {
            "그건 방금 대답했어. 너 고장 났어?",
            "같은 말 그만 반복해. 거슬려.",
            "내 대답은 30초 전이랑 똑같아.",
        };
        static readonly string[] LockedLines =
        {
            "[문이 안에서 잠겨 있다.]",
            "[무거운 발소리가 너를 무시한 채 멀어진다.]",
            "[그 사람은 네 쪽을 쳐다보지도 않는다.]",
        };
        static readonly string[] GlobalNeutral = { "…지금은 좀 바빠.", "용건 있어?", "할 말 있으면 빨리." };
        static readonly string[] GlobalHostile = { "뭐.", "조용히 해.", "날 좀 내버려 둬." };
        static readonly string BudgetExhausted = "[오늘은 더 이야기할 기운이 없다. 밤이 오고 있다…]";

        public Result Evaluate(string input, int trust, CharacterProfile profile)
        {
            string norm = Normalize(input);

            // 0) Already banished/locked → keep refusing locally until the lock expires.
            if (banishLockRemaining > 0)
            {
                banishLockRemaining--;
                return Local(Rotate(LockedLines, ref lockRot), "locked");
            }

            // 1) Daily turn budget (filtered turns below don't count).
            if (apiTurnsUsed >= dailyTurnBudget)
                return Local(BudgetExhausted, "budget");

            bool hostileTier = trust < lowTrustThreshold;

            // 2) Low-trust consecutive banishment.
            if (hostileTier)
            {
                consecutiveLowTrust++;
                if (consecutiveLowTrust >= consecutiveLowTrustLimit)
                {
                    consecutiveLowTrust = 0;
                    banishLockRemaining = banishLockTurns;
                    return new Result { outcome = Outcome.Banish, reply = "여기서 나가. 다시는 오지 마.", reason = "banish" };
                }
            }
            else consecutiveLowTrust = 0;

            // 3) Short input → cheap canned line by tier.
            if (norm.Length <= shortInputMaxChars)
                return Local(PickDummy(profile, hostileTier), "short");

            // 4) Repetitive input → irritation line.
            RecordInput(norm);
            if (CountRecent(norm) >= repetitionThreshold)
                return Local(Rotate(IrritationLines, ref irritationRot), "repeat");

            // Otherwise: a real API call is warranted (and it consumes the daily budget).
            apiTurnsUsed++;
            return new Result { outcome = Outcome.CallApi, reply = null, reason = "api" };
        }

        /// <summary>Reset per-conversation/day counters (e.g. on a new day phase).</summary>
        public void ResetDay()
        {
            apiTurnsUsed = 0;
            consecutiveLowTrust = 0;
            recentInputs.Clear();
        }

        /// <summary>
        /// Full reset for a fresh conversation (new character / re-open). Unlike <see cref="ResetDay"/>
        /// this also clears the banish lock and rotation indices so a new chat starts clean.
        /// </summary>
        public void ResetConversation()
        {
            apiTurnsUsed = 0;
            consecutiveLowTrust = 0;
            banishLockRemaining = 0;
            recentInputs.Clear();
            neutralRot = hostileRot = irritationRot = lockRot = 0;
        }

        // ---- helpers ----

        Result Local(string reply, string reason) => new() { outcome = Outcome.LocalReply, reply = reply, reason = reason };

        string PickDummy(CharacterProfile p, bool hostile)
            => hostile ? Rotate(GlobalHostile, ref hostileRot) : Rotate(GlobalNeutral, ref neutralRot);

        static string Rotate(IReadOnlyList<string> arr, ref int idx)
        {
            if (arr == null || arr.Count == 0) return "…";
            string s = arr[idx % arr.Count];
            idx++;
            return s;
        }

        void RecordInput(string norm)
        {
            recentInputs.Add(norm);
            while (recentInputs.Count > repetitionWindow) recentInputs.RemoveAt(0);
        }

        int CountRecent(string norm)
        {
            int c = 0;
            foreach (var s in recentInputs) if (s == norm) c++;
            return c;
        }

        static string Normalize(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Trim().ToLowerInvariant().Replace(" ", "");
        }
    }
}
