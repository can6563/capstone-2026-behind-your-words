namespace VisualNovel.Data
{
    /// <summary>Mutable runtime state injected into the system prompt each turn.</summary>
    public class DialogueContext
    {
        public int day = 1;
        public string phase = "밤";            // 낮 / 밤
        public string location = "";
        public int repairPercent = 0;
        public int trust = 35;
        public string playerName = "";   // 외부인(플레이어) 이름 — 있으면 NPC가 자연스레 부른다.

        // Optional per-scene directive (from a Scripted/AI dialogue node).
        public string nodeDirective = "";

        // 플레이어가 '''…''' 로 선언한 '상황 전개 지침'(이번 턴 한정). 세계관에 어긋나지 않으면 일어난 일로 처리.
        public string stageDirective = "";

        // 인트로에서 확립된 상황(인지용). 대화 내내 주입되어 NPC가 상황·핵심 목표를 잃지 않게 한다.
        public string introContext = "";

        // Optional shared world/goal context (from GameConfig). Injected each turn.
        public string worldContext = "";

        // '오늘(ctx.day) 목표'를 플레이어가 이미 이뤄줬는지(세션에서 매 턴 갱신). 달성 전엔 비협조·회피, 후엔 개방적.
        public bool goalAchieved = false;

        // 플레이어가 이 인물의 트라우마 단서(triggerObject)를 '실제로 제시'했는지. 트라우마 '말로 하는 고백'의 필수 조건.
        // (신뢰가 아무리 높아도 이게 false면 진실은 행동으로만 새어나오고 말로는 나오지 않는다.)
        public bool traumaTriggerPresented = false;

        // 트라우마 점진 고백 단계(0=아직 / 1~5). 신뢰+단서 충족 시 매 턴 1씩 오르는 '공개 허용 상한'.
        // 5단계에 걸쳐 마지못해 조금씩만 → 핵심 트라우마 완전 해금엔 최소 5턴이 든다.
        public int traumaStage = 0;

        // 3계층 기억(세션에서 매 턴 갱신). 재방문/다음 날에도 맥락이 이어지도록 프롬프트에 주입한다.
        public string rollingSummary = "";          // 오래된 대화의 누적 요약
        public System.Collections.Generic.List<string> memoryNotes;  // 꼭 기억할 영속 사실 노트
        public System.Collections.Generic.List<string> playerMemos;  // 유저가 적은 '추억'(수동적: 언급되면 기억)

        // 런타임 A/B 배정(세션이 결정). 일지 항목 해석에 쓰인다. 에셋 activeVariant는 폴백.
        public CharacterProfile.PersonaVariantKind activeVariant = CharacterProfile.PersonaVariantKind.A;

        public struct Tier { public string status; public int min, max; }

        // Mirrors 05_Behavioral_Calibration tiers.
        public static Tier TierFor(int trust)
        {
            if (trust <= 30) return new Tier { status = "Hostile(적대)", min = 0, max = 30 };
            if (trust <= 70) return new Tier { status = "Neutral(중립)", min = 31, max = 70 };
            if (trust <= 84) return new Tier { status = "Reliant(의존)", min = 71, max = 84 };
            return new Tier { status = "Confession_Ready(고백가능)", min = 85, max = 100 };
        }

        public Tier CurrentTier() => TierFor(trust);
        public string Header() => $"[Day {day} / {phase} / {location} / Repair: {repairPercent}%]";
    }
}
