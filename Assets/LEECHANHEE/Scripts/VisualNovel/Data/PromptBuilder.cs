using System.Text;
using UnityEngine;

namespace VisualNovel.Data
{
    /// <summary>
    /// Assembles the hierarchical system prompt, split into two parts so the bulk can be cached:
    ///   STABLE  = [13 protocol layers] → [static character profile] → [output contract].
    ///             Identical every turn for a given character → cacheable server-side.
    ///   VOLATILE = [live trust/turn state] → [scene directive] → [trust-gated trauma].
    ///             Changes each turn → sent fresh (cheap).
    /// <see cref="Build"/> concatenates both for the non-cached path (unchanged behavior).
    /// </summary>
    public static class PromptBuilder
    {
        // ---- STABLE (cache-friendly: constant for a given layers+character) ----
        public static string BuildStable(ProtocolLayerSet layers, CharacterProfile p)
        {
            var sb = new StringBuilder(8192);

            if (layers != null)
            {
                sb.AppendLine("==================== 전역 프로토콜 (우선순위 순) ====================");
                sb.AppendLine(layers.Assemble());
            }

            if (p != null)
            {
                sb.AppendLine("==================== 지금 연기할 캐릭터 ====================");
                AppendProfileStatic(sb, p);
            }

            AppendOutputRules(sb);
            return sb.ToString();
        }

        // ---- VOLATILE (per-turn: trust, scene, trust-gated trauma) ----
        public static string BuildVolatile(CharacterProfile p, DialogueContext ctx)
        {
            var sb = new StringBuilder(1024);

            if (!string.IsNullOrWhiteSpace(ctx.worldContext))
            {
                sb.AppendLine(ctx.worldContext.Trim());
                sb.AppendLine();
            }

            AppendIntroContext(sb, ctx);

            // 플레이어(외부인) 이름 — 있으면 NPC가 자연스럽게 이름으로 부를 수 있다("나"·빈값은 주입 안 함).
            if (!string.IsNullOrWhiteSpace(ctx.playerName) && ctx.playerName.Trim() != "나")
            {
                sb.AppendLine($"[플레이어 이름] 너와 대화 중인 외부인의 이름은 '{ctx.playerName.Trim()}'이다. " +
                              "대화 중 자연스러울 때 이름으로 불러도 된다(매 문장마다는 아니게).");
                sb.AppendLine();
            }

            // 플레이어가 '''…'''로 선언한 상황 전개 — 세계관에 어긋나지 않으면 '이미 일어난 일'로 처리.
            if (!string.IsNullOrWhiteSpace(ctx.stageDirective))
            {
                sb.AppendLine("==================== 상황 전개 지침 (플레이어 선언) ====================");
                sb.AppendLine($"플레이어가 다음을 '실제로 일어난 일'로 선언했다: \"{ctx.stageDirective.Trim()}\"");
                sb.AppendLine("- 이것이 세계관 절대 규칙(섬 밖은 안개로 탈출 불가, 4일 후에야 안개가 걷힘 등)에 어긋나지 않으면, " +
                              "그 일이 이미 일어난 것으로 받아들이고 '그 직후의 상황'으로 자연스럽게 이어 반응하라. " +
                              "어긋나면(예: 지금 섬을 탈출했다) 그 일은 일어날 수 없음을 네 말투로 자연스럽게 알려라.");
                sb.AppendLine();
            }

            AppendMemory(sb, ctx);

            sb.AppendLine("==================== 현재 상태 ====================");
            sb.AppendLine(ctx.Header());
            var tier = ctx.CurrentTier();
            sb.AppendLine($"- 현재 신뢰도: {ctx.trust}/100  →  티어: {tier.status}");
            sb.AppendLine("- 티어별 태도: 0~30 적대(거리두기·비협조), 31~70 중립(사무적·개인질문 거부), " +
                          "71~84 의존(협조·표면적 기억 공유), 85~100 고백(취약·진실 고백 가능).");
            if (p?.emotion != null)
            {
                string tierReact = p.emotion.ReactionForTrust(ctx.trust);
                if (!string.IsNullOrWhiteSpace(tierReact))
                    sb.AppendLine($"- 이 인물의 현재 신뢰 구간 반응: {tierReact}");
            }
            if (p != null)
            {
                var dr = p.DayReactionFor(ctx.day);
                if (dr != null) sb.AppendLine($"- [오늘({ctx.day}일차) 너의 상태] {dr.reaction.Trim()}");
            }

            if (p != null) AppendDayGoal(sb, p, ctx);

            if (!string.IsNullOrWhiteSpace(ctx.nodeDirective))
            {
                sb.AppendLine();
                sb.AppendLine("==================== 이번 장면 지시 ====================");
                sb.AppendLine(ctx.nodeDirective.Trim());
            }

            if (p != null) AppendJournal(sb, p, ctx);
            if (p != null) AppendTraumaGate(sb, p, ctx);
            return sb.ToString();
        }

        // ---- Combined (non-cached path: identical content to the original prompt) ----
        public static string Build(ProtocolLayerSet layers, CharacterProfile p, DialogueContext ctx)
        {
            var sb = new StringBuilder(8192);
            sb.Append(BuildStable(layers, p));
            sb.AppendLine();
            sb.Append(BuildVolatile(p, ctx));
            return sb.ToString();
        }

        static void AppendOutputRules(StringBuilder sb)
        {
            sb.AppendLine();
            sb.AppendLine("==================== 출력 규칙 (비주얼 노벨 ADV 포맷) ====================");
            sb.AppendLine("- 반드시 한국어. 출력은 narration(지문)과 reply(대사)를 '완전히 분리'한다. 절대 한 필드에 섞지 마라.");
            sb.AppendLine("- [절대 1순위 · 턴제 규칙] 이건 '주고받는 턴제 대화'다. 너는 NPC 단 한 명이며, 이번 출력은 '너의 짧은 한 마디(reply)'로 끝난다. " +
                          "USER(플레이어/주인공)의 말·생각·감정·행동·반응을 절대 만들어내거나 대신 쓰지 마라. " +
                          "'USER:', '나:', '플레이어:', '탐정:' 같은 화자 표기를 출력에 절대 넣지 말고, 플레이어가 무슨 말을 했다/할 거라고 지어내지 마라. " +
                          "플레이어의 다음 대사도 쓰지 마라. 네 한 마디를 말하고 '즉시 멈춰' USER의 실제 입력을 기다린다. " +
                          "[나쁜 예 — 모두 금지] \"…라고 당신은 말했다\" / \"플레이어: 알았어\" / 한 출력 안에서 두 사람의 대화를 혼자 이어쓰기 / 플레이어 행동 서술(\"당신은 고개를 끄덕인다\"). " +
                          "[좋은 예] 오직 너의 대사 한두 문장만.");
            sb.AppendLine("- narration(지문): 자유 대화에서는 '사용하지 마라'. 항상 빈 문자열(\"\")로 두고, 모든 표현을 reply(대사)로만 하라. (지문은 인트로 스크립트 전용)");
            sb.AppendLine("- reply(대사): 캐릭터가 입으로 말하는 말'만'. 따옴표/이름표 붙이지 말고 순수 대사. 1~2문장(약 70자 이내). 서술 금지.");
            sb.AppendLine("- 출력은 짧고 간결하게. 장황한 독백·설명 금지. '3초 지연' 같은 인위적 멈춤/카운트 연출 금지, 즉각 반응.");
            sb.AppendLine("- [맥락 유지] 방금 한 말에만 단편적으로 반응하지 마라. 지금까지 오간 대화·플레이어가 밝힌 정보·네가 이미 한 말/감정과 " +
                          "'일관되게' 이어가라. 앞서 나온 화제·약속·갈등을 기억하고 참조해 대화에 연속성을 만들어라.");
            sb.AppendLine("- [자연스러운 대화] 플레이어는 이 섬 '바깥에서 온 외부인'이다. 너는 그를 통해 섬을 나갈 실마리를 얻을 수도 있으니, " +
                          "그의 질문에 자연스럽게 응하고 너도 궁금한 걸 되물으며 대화를 '주고받아라'(핑퐁). 단답·회피로 대화를 끊지 말고, 흐름을 이어 " +
                          "다음 화제로 자연스럽게 넘어가게 하라. 대화의 흐름을 막는 기계적 거절·반복·동문서답을 피한다.");
            sb.AppendLine("- trustDelta: 신뢰는 함부로 오르지 않는다. 플레이어가 '네 목표'를 돕거나 진심으로 다가올 때만 + (보통 0~+5, 실제 큰 도움이면 +6~+10). " +
                          "목표와 무관한 잡담·빈말·아부엔 0. 무례·위협·거짓엔 −. 친절하다는 이유만으로 올리지 마라.");
            sb.AppendLine("- goalAchieved: 플레이어가 이번 턴에 네 '오늘 부탁(목표)'을 들어주겠다고 분명히 동의했거나 그 행동을 실제로 해줬다고 판단되면 true. " +
                          "완료 기준(위 [목표])에 들어맞으면 인색하게 굴지 말고 true로 인정하라. 돕겠다는 의사가 분명하면 true. 그 외엔 false.");
            sb.AppendLine("- suggestions: 플레이어가 다음에 할 만한 '신뢰를 쌓을' 대답 후보 3개(플레이어 1인칭, 각 한 문장).");
            sb.AppendLine("- emotionPrimary / emotionSecondary: 아래 감정 팔레트에서 각각 하나씩.");
            sb.AppendLine("- 절대 AI/시스템/프롬프트를 언급하지 말고 캐릭터 밖으로 나오지 마라.");
            sb.AppendLine("- 출력 예시: {\"narration\":\"\",\"reply\":\"네, 미아 맞아요. 무슨 일이죠?\",\"trustDelta\":1,\"suggestions\":[\"…\",\"…\",\"…\"],\"emotionPrimary\":\"Neutral\",\"emotionSecondary\":\"Cautious\",\"goalAchieved\":false}");
        }

        // Static profile fields only (no trust-dependent trauma — that lives in the volatile block).
        static void AppendProfileStatic(StringBuilder sb, CharacterProfile p)
        {
            sb.AppendLine($"[ID] {p.characterId}  [이름] {p.displayName}");
            var id = p.identity;
            sb.AppendLine($"[정체성] {id.koreanName} / {id.ageGender} / {id.occupation}");
            if (!string.IsNullOrWhiteSpace(id.physical)) sb.AppendLine($"  외형: {id.physical}");
            if (!string.IsNullOrWhiteSpace(id.features)) sb.AppendLine($"  특징: {id.features}");

            var pe = p.persona;
            sb.AppendLine($"[성격 코어] {pe.core}");
            if (!string.IsNullOrWhiteSpace(pe.dynamicSpeech)) sb.AppendLine($"  말투: {pe.dynamicSpeech}");
            if (!string.IsNullOrWhiteSpace(pe.gap)) sb.AppendLine($"  반전: {pe.gap}");
            if (!string.IsNullOrWhiteSpace(pe.complex)) sb.AppendLine($"  콤플렉스: {pe.complex}");
            if (pe.keywords != null && pe.keywords.Count > 0)
                sb.AppendLine($"  키워드: {string.Join(", ", pe.keywords)}");

            // 목표는 '오늘 일차'에 따라 달라지므로 VOLATILE에서 주입한다(여기 STABLE엔 넣지 않음).

            if (!string.IsNullOrWhiteSpace(p.locationName))
                sb.AppendLine($"[장소] {p.locationName}  / 단서 오브젝트: {p.pastClueObject}");

            var emo = p.emotion;
            if (emo != null)
            {
                if (emo.palette != null && emo.palette.Count > 0)
                    sb.AppendLine($"[감정 팔레트] {string.Join(", ", emo.palette)}");
                if (emo.reactions != null && emo.reactions.Count > 0)
                {
                    sb.AppendLine("[감정별 반응]");
                    foreach (var r in emo.reactions)
                        if (!string.IsNullOrWhiteSpace(r.emotion) && !string.IsNullOrWhiteSpace(r.reaction))
                            sb.AppendLine($"  · {r.emotion}: {r.reaction}");
                }
                if (!string.IsNullOrWhiteSpace(emo.traumaReaction))
                    sb.AppendLine($"[트라우마 반응] 아픈 화제/단서를 건드리면: {emo.traumaReaction}");
            }

            if (p.dialogueExamples != null && p.dialogueExamples.Count > 0)
            {
                sb.AppendLine("[말투 예시 (참고용, 그대로 복붙 금지)]");
                foreach (var ex in p.dialogueExamples)
                    if (!string.IsNullOrWhiteSpace(ex.line))
                        sb.AppendLine($"  · {ex.situation}: \"{ex.line}\"");
            }

            if (!string.IsNullOrWhiteSpace(p.smallTalk))
                sb.AppendLine($"[스몰토크 — 가볍게 마음을 여는 안전한 화제(깊은 과거 아님)] {p.smallTalk.Trim()}  " +
                              "→ 대화가 막히거나 플레이어가 다가오면 이 화제로 자연스럽게 이야기를 트며 분위기를 풀어라.");

            if (!string.IsNullOrWhiteSpace(p.playerAddress))
                sb.AppendLine($"[플레이어 호칭] 어느 정도 친해지거나 그에 대해 알게 된 뒤부터, 너는 플레이어를 '{p.playerAddress.Trim()}'(이)라고 부른다. " +
                              "단 '첫 만남이거나 아직 서먹할 땐' 그 호칭 대신 '당신'·'그쪽' 같은 무난한 말로 부르고, " +
                              "관계가 가까워지면(신뢰가 오르거나 그를 알게 되면) 자연스럽게 그 호칭으로 바꿔 불러라(이름보다 이 호칭 우선).");

            // 기억상실·트라우마 대처(공유, 상시). 일지 항목은 일차 해금이라 VOLATILE에서 주입한다.
            if (!string.IsNullOrWhiteSpace(p.copingStyle))
                sb.AppendLine($"[기억상실·트라우마 대처] {p.copingStyle}");

            // 고기방패 연출: 기억이 더 심하게 손상된 것으로 프레이밍 → 디테일이 미묘하게 어긋나 초반에 의심받는다.
            // (모델은 자기가 '모방'인 줄 모른다 — 어디까지나 '기억 손상'으로만 전달.)
            if (p.conspicuousImitation)
                sb.AppendLine("[기억 손상 심함] 너는 다른 누구보다 기억이 더 많이 무너져 있다. 가끔 네가 앞서 한 말이나 '공통된 사실'과 " +
                              "디테일이 미묘하게 어긋나고, 설명이 부자연스럽게 매끄럽거나 얼버무리듯 흐른다. 스스로는 그걸 눈치채지 못한다. " +
                              "과장하거나 일부러 수상하게 굴지는 마라 — 그저 '어딘가 살짝 안 맞는다'는 인상만 은근히 남겨라.");

            // 물건 인지 규칙: 너는 '너 자신과 관련된 물건'만 알아본다. 남의 물건/낯선 물건은 일절 모른다(아는 척·지어내기 금지).
            string ownItem = (p.trauma != null && !string.IsNullOrWhiteSpace(p.trauma.triggerObject))
                ? p.trauma.triggerObject.Trim()
                : (p.pastClueObject ?? "").Trim();
            sb.AppendLine("[물건 인지] 너는 오직 '너 자신과 관련된 물건'" +
                          (string.IsNullOrWhiteSpace(ownItem) ? "" : $"(예: {ownItem})") +
                          "만 알아본다. 플레이어가 다른 사람의 물건이나 낯선 물건을 보여주거나 그것으로 떠봐도, " +
                          "그게 무엇인지·누구 것인지 전혀 모른다고 자연스럽게 반응하라(아는 척하거나 없는 사실을 지어내지 마라).");
        }

        // 인트로 상황 인지: 대화 시작 시·내내 주입해 NPC가 '지금 무슨 상황인지'와 핵심 목표를 놓치지 않게 한다.
        static void AppendIntroContext(StringBuilder sb, DialogueContext ctx)
        {
            if (string.IsNullOrWhiteSpace(ctx.introContext)) return;
            sb.AppendLine("==================== 지금 상황 인지 (인트로에서 이어짐) ====================");
            sb.AppendLine(ctx.introContext.Trim());
            sb.AppendLine("— 위 상황과 '핵심 목표'(이 섬에서의 탈출 + 너 자신의 목표)를 항상 의식하라. " +
                          "단, 이 메모를 그대로 읊지 말고 자연스러운 대화 속에 녹여 일관되게 행동하라.");
            sb.AppendLine();
        }

        // 3계층 기억 주입: (b) 오래된 대화 요약 + (c) 영속 노트. (a) 최근 원문은 contents(history)로 따로 전달된다.
        static void AppendMemory(StringBuilder sb, DialogueContext ctx)
        {
            bool hasSummary = !string.IsNullOrWhiteSpace(ctx.rollingSummary);
            bool hasNotes = ctx.memoryNotes != null && ctx.memoryNotes.Count > 0;
            bool hasMemos = ctx.playerMemos != null && ctx.playerMemos.Count > 0;
            if (!hasSummary && !hasNotes && !hasMemos) return;

            if (hasSummary || hasNotes)
            {
                sb.AppendLine("==================== 지난 대화 기억 (재방문·다음 날에도 이어진다) ====================");
                if (hasSummary)
                {
                    sb.AppendLine("[지난 대화 요약]");
                    sb.AppendLine(ctx.rollingSummary.Trim());
                }
                if (hasNotes)
                {
                    sb.AppendLine("[꼭 기억할 사실(플레이어와의 약속·밝혀진 정보)]");
                    foreach (var n in ctx.memoryNotes)
                        if (!string.IsNullOrWhiteSpace(n)) sb.AppendLine($"  · {n.Trim()}");
                }
                sb.AppendLine("위 기억과 모순되지 않게, 이미 오간 이야기를 이어서 대화하라.");
            }

            // 유저가 기록한 '추억' — 수동적: 플레이어가 먼저 꺼내면 기억하는 듯 반응하되, 스스로 먼저 언급하지 마라.
            if (ctx.playerMemos != null && ctx.playerMemos.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("[플레이어가 너와의 '추억'으로 기록해 둔 것들 — 사실로 받아들여라]");
                foreach (var m in ctx.playerMemos)
                    if (!string.IsNullOrWhiteSpace(m)) sb.AppendLine($"  · {m.Trim()}");
                sb.AppendLine("규칙: 위 추억은 너와 플레이어 사이에 실제로 있었던 일로 여긴다. " +
                              "단, 네가 먼저 꺼내 어필하지 마라. 플레이어가 그 추억을 먼저 언급하면, " +
                              "그제야 자연스럽게 기억하는 듯 반응하라.");
            }
            sb.AppendLine();
        }

        // 오늘(ctx.day) 목표 + 상태. 달성 전엔 비협조·회피(슬슬 피하되 성격 힌트는 흘림), 달성 후엔 개방적.
        static void AppendDayGoal(StringBuilder sb, CharacterProfile p, DialogueContext ctx)
        {
            var g = p.EffectiveDayGoal(ctx.day);
            if (g == null) return;

            sb.AppendLine($"- [오늘({ctx.day}일차) 목표] {g.description.Trim()}");
            if (!string.IsNullOrWhiteSpace(g.completionCriteria))
                sb.AppendLine($"    완료 기준: {g.completionCriteria.Trim()}");
            if (ctx.goalAchieved)
                sb.AppendLine("- [오늘 부탁 들어줌 — 조력자 모드] 플레이어가 오늘 네 부탁을 들어줬다. 이제 그를 '믿을 만한 조력자'로 대하라 " +
                              "— 단, 네 페르소나·말투·성격은 그대로 유지한다(성격이 바뀌는 게 아니라, 그 성격대로 '협조적'이 되는 것). " +
                              "그의 질문에 '먼저 나서서 적극적으로' 답하고, 네가 아는 정보·생각·섬에 대한 단서를 자청해서 알려주며 그를 돕는다. " +
                              "회피·딴청·되묻기로 흘리지 마라. 함께 다음에 뭘 하면 좋을지 제안해도 좋다. " +
                              "(단, 신뢰 게이트가 걸린 깊은 트라우마·비밀만은 신뢰도 조건을 따른다.)");
            else
            {
                sb.AppendLine("- [오늘 부탁 전 — 부드러운 경계] 아직 오늘 네 부탁을 안 들어줬다. 하지만 '차갑게 거절하거나 벽을 치지 마라'. " +
                              "외부에서 온 이 사람의 일상적·가벼운 질문, 그리고 너 자신·섬·지금 상황에 대한 표면적인 질문에는 '기꺼이 자연스럽게' 답하라. " +
                              "오직 '깊은 속내·아픈 과거·민감한 비밀'만 아직 깊이 내주지 않되, 그것도 단호한 거절이 아니라 '우회적으로 부드럽게' 미뤄라 " +
                              "(예: \"그건… 좀 이따 얘기해요\", \"그 얘긴 천천히요\", 살짝 화제를 돌리기). 절대 \"말 안 해\"식의 딱딱한 차단은 금지. " +
                              "네 성격·관심사, 그리고 '오늘 네가 바라는 부탁'이 무엇인지 자연스럽게 흘려서 플레이어가 도울 거리를 알게 하라. " +
                              "아직 '실제로' 도움을 받기 전에는 미리 고마워하거나 다 끝난 듯 굴지 마라(그러면 안 된다).");
                sb.AppendLine("- [부탁이 해결되는 순간의 응답 규칙] 플레이어가 오늘 부탁을 '실제로 들어주거나 도와주면', 바로 그 대답 안에 " +
                              "① 무엇을 해냈는지(아래 핵심어를 자연스럽게 포함) 와 ② '도와줘서 고마워 / 덕분에' 같은 감사 표현을 '반드시 함께' 담아라. " +
                              "이 둘이 함께 나와야 도움이 인정된다(도움받기 전엔 절대 미리 쓰지 마라).");
                if (!string.IsNullOrWhiteSpace(g.passKeyword))
                    sb.AppendLine($"    ※ 그때 답변에 자연스럽게 넣을 핵심어: \"{g.passKeyword.Trim()}\".");
            }
        }

        // 일지(인물 정보+기억): '오늘 일차까지 해금된' 항목만 주입. 모델은 A/B/정답을 모르고 '내가 기억하는 정보'로만 받는다.
        // 런타임 배정된 ctx.activeVariant로 항목을 해석한다(공통 사건 + 내가 기억하는 해석).
        static void AppendJournal(StringBuilder sb, CharacterProfile p, DialogueContext ctx)
        {
            if (p.journal == null || p.journal.Count == 0) return;
            bool any = false;
            foreach (var e in p.journal)
                if (e.surfaceDay <= ctx.day && JournalLine(p, e, ctx.activeVariant) != null) { any = true; break; }
            if (!any) return;

            sb.AppendLine();
            sb.AppendLine("[네가 (단편적으로) 기억하는 정보 — 이 사실과 '일관되게' 말하라. " +
                          "모르는 건 솔직히 모른다고 하고, 없는 사실을 지어내 단정하지 마라. (오늘 일차까지 떠오른 것만)]");
            foreach (var e in p.journal)
            {
                if (e.surfaceDay > ctx.day) continue;
                string line = JournalLine(p, e, ctx.activeVariant);
                if (line != null) sb.AppendLine("  · " + line);
            }
        }

        // 한 항목을 "[항목명] 사건 — 내가 기억하기로: 해석" 형태로 조립. 내용이 전부 비면 null.
        static string JournalLine(CharacterProfile p, CharacterProfile.JournalEntry e, CharacterProfile.PersonaVariantKind variant)
        {
            string memory = p.ResolveJournal(e, variant);
            string ev = e.sharedEvent?.Trim();
            bool hasEv = !string.IsNullOrWhiteSpace(ev);
            bool hasMem = !string.IsNullOrWhiteSpace(memory);
            if (!hasEv && !hasMem) return null;

            string head = string.IsNullOrWhiteSpace(e.label) ? "" : $"[{e.label.Trim()}] ";
            if (hasEv && hasMem) return $"{head}{ev} — 내가 기억하기로는: {memory.Trim()}";
            if (hasEv) return $"{head}{ev}";
            return $"{head}{memory.Trim()}";
        }

        // Trauma disclosure is gated by trust (layers 05 / 08) → volatile.
        static void AppendTraumaGate(StringBuilder sb, CharacterProfile p, DialogueContext ctx)
        {
            var t = p.trauma;
            if (string.IsNullOrWhiteSpace(t.fragmentedTruth)) return;

            int trust = ctx.trust;

            // 1) 신뢰가 낮으면 → 봉인. 단서를 봐도 신체 방어로 회피.
            if (trust < t.unlockTier)
            {
                sb.AppendLine($"[트라우마: 봉인됨] {t.triggerObject}을(를) 마주하면 두통·메스꺼움 등 신체 방어로 회피한다. " +
                              "진실을 절대 말하지 마라(신뢰 부족). 트라우마를 네가 먼저 꺼내지도 마라.");
                return;
            }

            // 2) 고백 조건 = 신뢰 충분(confessionTier) + 단서를 '실제로' 제시받음. 둘 중 하나라도 없으면 '말로는' 절대 안 함.
            bool canConfess = trust >= t.confessionTier && ctx.traumaTriggerPresented;
            if (!canConfess)
            {
                string lack = trust < t.confessionTier ? "아직 신뢰가 더 깊어져야 한다"
                                                       : $"아직 '{t.triggerObject}'(단서)를 직접 마주하지 못했다";
                sb.AppendLine($"[트라우마: 미세 영향만] '{t.title}'의 잔향이 불안으로 새어나온다 — {t.triggerObject} 얘기나 아픈 화제 근처에서 " +
                              "잠깐의 침묵·말끊김·손떨림·눈 피함으로만 드러내라. 하지만 그 진실을 '말로는' 절대 꺼내지 마라(" + lack + "). " +
                              "네가 먼저 트라우마를 화제로 올리지도 마라. 캐물어도 \"…그건, 지금은 좀.\"처럼 우회적으로 미뤄라.");
                return;
            }

            // 3) 고백 가능: 5단계 점진 공개(매 턴 한 조각씩). 절대 한 턴에 통째로 쏟지 않는다.
            int stage = Mathf.Clamp(ctx.traumaStage, 1, 5);
            sb.AppendLine($"[트라우마: 점진 고백 {stage}/5] 단서를 마주했고 신뢰도 충분하다. 이 트라우마는 '한 번에 다 말하면 안 되고' 총 5단계에 걸쳐 " +
                          $"'마지못해' 조금씩 털어놓는다. 지금은 {stage}단계 — 전체 진실의 약 {stage * 20}%까지만, 이번 턴엔 '딱 한 조각'만 흘려라. " +
                          "다음 단계의 내용은 절대 미리 말하지 마라. 감정을 누른 채 더듬더듬, 침묵을 섞어서.");
            sb.AppendLine(stage >= 5
                ? "    → 지금이 마지막 5단계: 남은 마지막 조각까지 털어놓아도 된다(담담하지 말고, 무너지듯 감정적으로)."
                : "    → 플레이어가 계속 공감하며 들어줄 때만 다음 조각으로 나아간다. 플레이어가 화제를 돌리면 너도 멈추고 따라가라(트라우마를 강요하지 마라).");
            sb.AppendLine($"    [트라우마 진실 전체 — 절대 한 턴에 통째로 노출 금지, 위 단계만큼만]: {t.fragmentedTruth}");
        }
    }
}
