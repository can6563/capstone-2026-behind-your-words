using System.Collections.Generic;

namespace VisualNovel
{
    /// <summary>
    /// 3계층 대화 기억(인물 1명분). 인물별로 GameSession이 보관하므로 재방문/다음 날에도
    /// 대화 맥락이 유지된다(P1). 계층:
    ///   (a) recent       — 최근 원문 턴(그대로 모델에 보냄).
    ///   (b) rollingSummary — recent가 넘치면 오래된 턴을 압축해 누적하는 요약(영속).
    ///   (c) notes        — 요약이 회전돼도 남는 '꼭 기억할 사실' 노트(영속, 매 재방문 재주입).
    /// </summary>
    public class ConversationMemory
    {
        public readonly List<ChatMessage> recent = new();
        public string rollingSummary = "";
        public readonly List<string> notes = new();

        /// <summary>유저가 일지 메모에 직접 적은 '추억'. AI는 이걸 우선 기억하되, 플레이어가 먼저 언급하기
        /// 전까진 스스로 꺼내지 않는다(수동적). 대화 새로 시작/재시작(Clear) 시 비워진다.</summary>
        public readonly List<string> playerMemos = new();

        /// <summary>전체 대화 백로그(트림하지 않음). 메모 탭에서 스크롤로 다 본다.</summary>
        public readonly List<ChatMessage> backlog = new();
        /// <summary>backlog와 같은 인덱스의 '그 대화가 일어난 일차'. 백로그를 Day별로 묶어 보여주는 데 쓴다.</summary>
        public readonly List<int> backlogDays = new();
        /// <summary>하루 단위로 2~3줄 압축한 기억("Day N: …"). 날이 넘어갈 때 생성.</summary>
        public readonly List<string> dailyDigests = new();
        /// <summary>backlog 중 어디까지 하루 압축에 반영했는지(인덱스).</summary>
        public int digestedUntil = 0;

        /// <summary>요약 API 호출 진행 중(중복 호출 방지).</summary>
        public bool summarizing;

        /// <summary>인트로(첫 인사)를 이미 본 인물인지 — 재방문 땐 인트로 생략하고 기억으로 이어간다.</summary>
        public bool introPlayed;

        /// <summary>이 인물을 만난 횟수. 0 = 아직 한 번도 안 만남. '새 날 첫 대화'마다 +1.
        /// 인트로는 이 값으로 고른다: 1번째=첫인상(nodes), 2~4번째=laterMeetings[meeting].</summary>
        public int meetCount = 0;

        /// <summary>이 인물과 '만남(풀 인트로)'을 한 마지막 일차. 같은 날 F로 재대화하면 풀 인트로 대신
        /// 짧은 재인사 한 줄만 주고 맥락으로 이어간다. -1 = 아직 만난 적 없음.</summary>
        public int lastMeetDay = -1;

        /// <summary>플레이어가 이 인물의 트라우마 단서(triggerObject)를 실제로 제시/언급한 적이 있는지.
        /// 트라우마를 '말로' 고백하기 위한 필수 조건(신뢰만으론 불충분).</summary>
        public bool traumaTriggerSeen = false;

        /// <summary>트라우마 점진 고백 단계(0~5). 단서 제시 + 신뢰 충분일 때 매 턴 1씩 올라가는 공개 허용 상한.
        /// 5단계에 걸쳐 조금씩만 → 완전 해금엔 최소 5턴 필요.</summary>
        public int traumaConfessStage = 0;

        public bool IsEmpty => recent.Count == 0 && string.IsNullOrEmpty(rollingSummary) && notes.Count == 0;

        public void Clear()
        {
            recent.Clear();
            rollingSummary = "";
            notes.Clear();
            playerMemos.Clear();
            backlog.Clear();
            backlogDays.Clear();
            dailyDigests.Clear();
            digestedUntil = 0;
            summarizing = false;
            introPlayed = false;
            meetCount = 0;
            lastMeetDay = -1;
            traumaTriggerSeen = false;
            traumaConfessStage = 0;
        }

        /// <summary>중복 없이 노트를 추가(영속 사실).</summary>
        public void AddNote(string note)
        {
            if (string.IsNullOrWhiteSpace(note)) return;
            note = note.Trim();
            if (!notes.Contains(note)) notes.Add(note);
            // 노트가 너무 불어나면 오래된 것부터 정리(최근 24개 유지).
            while (notes.Count > 24) notes.RemoveAt(0);
        }
    }
}
