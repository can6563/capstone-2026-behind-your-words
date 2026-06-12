using System;
using System.Collections.Generic;
using UnityEngine;

namespace VisualNovel.Data
{
    /// <summary>
    /// One step in a character's dialogue index. Two kinds:
    ///  - Line : a fixed authored NPC line (shown verbatim, advanced by a click).
    ///  - AI   : hand control to free Gemini-generated chat (optionally with a directive).
    /// The trust gate fields are here for future "milestone pin" nodes; intro scripts
    /// usually leave them at 0..100 (always shown).
    /// </summary>
    [Serializable]
    public class DialogueNode
    {
        public enum NodeKind { Line, AI }

        /// <summary>Who delivers a fixed Line: the NPC, the player, or off-screen narration (지문).</summary>
        public enum Speaker { Npc, Player, Narration }

        public string id = "";
        public NodeKind kind = NodeKind.Line;

        [Header("Line (fixed)")]
        [Tooltip("NPC = 인물 대사, Player = 플레이어 대사, Narration = 지문/상황설명(이름표 없음).")]
        public Speaker speaker = Speaker.Npc;
        [TextArea(2, 5)] public string text = "";
        [Tooltip("Optional trust change applied when this line is shown.")]
        public int trustDelta = 0;
        [Tooltip("Optional fixed player choices. If empty, a single '계속 ▸' button advances.")]
        public List<string> choices = new();

        [Header("이벤트 이미지(선택) — 페이드인 → 유지 → 페이드아웃")]
        [Tooltip("이 대사에서 띄울 거의 전체화면 CG(여백은 검정 레터박스). 비우면 이미지 없음. " +
                 "원하는 노드(예: 첫 만남, 사탕 주는 순간)에만 넣으면 그 타이밍에 페이드인.")]
        public Sprite eventImage;
        [Tooltip("이미지를 화면에 유지할 시간(초). 0이면 기본값(보통 1초) 사용. 처음 임팩트 컷은 3 정도 추천.")]
        public float imageSeconds = 0f;
        [Tooltip("풀샷(화면 꽉 채움). 켜면 비율 무시하고 화면 전체를 덮는다(가장자리 살짝 잘릴 수 있음). " +
                 "끄면 비율 유지 + 검정 레터박스(영화 느낌).")]
        public bool fullShot = true;

        [Header("AI (free chat)")]
        [Tooltip("Scene directive injected into the system prompt when free chat begins here.")]
        [TextArea(2, 5)] public string directive = "";

        [Header("Show only when trust in range")]
        [Range(0, 100)] public int requireTrustMin = 0;
        [Range(0, 100)] public int requireTrustMax = 100;

        // requireTrustMax==0 은 '상한 없음(100)'으로 본다. (MCP/스튜디오로 만든 노드 기본값 0이 게이트에 막히지 않게)
        public bool PassesTrust(int trust)
        {
            int max = requireTrustMax <= 0 ? 100 : requireTrustMax;
            return trust >= requireTrustMin && trust <= max;
        }
    }

    /// <summary>
    /// A character's dialogue index: an ordered list of nodes. The convention for the
    /// "intro → AI" model is: a few Line nodes (the first encounter), after which the
    /// conversation switches to free AI chat using <see cref="freeChatDirective"/>.
    /// </summary>
    /// <summary>'몇 번째 만남'에서 재생할 인트로 한 묶음(대사 + 상황 인지 메모 + 자유대화 지시).
    /// 첫 만남(1번째)은 DialogueScript.nodes를 쓰고, 여기엔 2~4번째 만남만 넣는다.
    /// 비운 슬롯은 자동 폴백(대사 없으면 그 만남엔 인트로 없이 바로 대화).</summary>
    [Serializable]
    public class IntroVariant
    {
        [Tooltip("몇 번째 만남에서 재생할지(2~4). 1번째(첫인상)는 위 nodes를 쓴다.")]
        [Range(2, 4)] public int meeting = 2;
        [Tooltip("이 만남 한정 '상황 인지 메모'(NPC가 인지하는 배경). 비우면 기본 introSituation 사용. " +
                 "예: (2번째) 지난번 부탁을 들어준 플레이어를 다시 만났다 / (3번째) 그새 누군가 사라졌다.")]
        [TextArea(2, 5)] public string introSituation = "";
        [Tooltip("이 만남의 인트로 대사 노드. 비우면 이번 만남엔 인트로 없이 바로 자유대화로 간다.")]
        public List<DialogueNode> nodes = new();
        [Tooltip("이 만남 후 자유대화로 넘어갈 때의 지시(선택). 비우면 기본 freeChatDirective.")]
        [TextArea(2, 4)] public string freeChatDirective = "";
    }

    [CreateAssetMenu(fileName = "Script_", menuName = "Visual Novel/Dialogue Script")]
    public class DialogueScript : ScriptableObject
    {
        public string characterId = "";
        [Tooltip("1번째 만남(첫인상) 인트로 대사. 2~4번째 만남은 아래 laterMeetings에 넣는다.")]
        public List<DialogueNode> nodes = new();

        [Tooltip("인트로 상황 정보 — 대화 시작 시 NPC가 '숙지'하는 배경. 인트로에서 무슨 일이 있었는지 + 지금 처한 상황을 " +
                 "사실 위주로 적는다(읊는 대사가 아니라 '인지용 메모'). 예: 방금 플레이어와 처음 마주쳤다 / 너는 관측소에서 지도를 그리던 중이었다 / " +
                 "안개로 섬에 갇혔고 기억 일부가 없다. → 매 턴 주입되어 NPC가 상황과 핵심 목표(탈출+자기 목표)를 잃지 않게 한다.")]
        [TextArea(3, 6)] public string introSituation = "";

        [Tooltip("Directive injected once free AI chat begins (after the scripted intro).")]
        [TextArea(2, 5)] public string freeChatDirective = "";

        [Tooltip("인트로 직후 상단에 띄울 '대표 응답 선택지' (플레이어가 첫 마디로 고를 후보). " +
                 "비어 있으면 DialogueManager의 기본 후보를 쓴다. 누르면 그 문장이 내 발언으로 전송된다.")]
        public List<string> openingSuggestions = new();

        [Header("만남 2~4번째 인트로 (첫 만남=위 nodes, 그 이후 재회)")]
        [Tooltip("이 인물을 두 번째·세 번째·네 번째로 만났을 때 재생할 짧은 재회 인트로. " +
                 "각 항목의 meeting(2/3/4)으로 몇 번째 만남인지 지정한다. 해당 만남 항목이 없거나 대사가 비면 " +
                 "그 만남엔 인트로 없이 바로 기억 기반 자유대화로 이어간다. (첫 만남 첫인상은 위 nodes)")]
        public List<IntroVariant> laterMeetings = new();

        /// <summary>'N번째 만남'에 맞는 인트로(없으면 null). 첫 만남(1)은 nodes를 쓰므로 여기선 2~4만 찾는다.</summary>
        public IntroVariant MeetingIntro(int meeting)
        {
            if (laterMeetings != null)
                foreach (var v in laterMeetings)
                    if (v != null && v.meeting == meeting) return v;
            return null;
        }
    }
}
