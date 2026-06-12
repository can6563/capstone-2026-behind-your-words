using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace VisualNovel.Data
{
    /// <summary>
    /// The single, writer-friendly source of truth for the game's framing:
    /// the overall premise/purpose, the 3 macro stages, the current stage's
    /// objective + shared goal (escape), and the roster shown on the character
    /// selection panel. Edited in the Story Studio window (or this asset's inspector),
    /// never in raw JSON. Also feeds a short "world context" block into the AI prompt
    /// so every character stays consistent about memories / ship parts / escape.
    /// </summary>
    [CreateAssetMenu(fileName = "GameConfig", menuName = "Visual Novel/Game Config")]
    public class GameConfig : ScriptableObject
    {
        [Serializable]
        public class StageInfo
        {
            public string title = "";
            [TextArea(2, 5)] public string summary = "";
        }

        /// <summary>그 일차에 섬에서 벌어지는 일(공유 진행 정보). 모든 NPC가 인지한다.</summary>
        [Serializable]
        public class DayWorldInfo
        {
            [Range(1, 4)] public int day = 1;
            [Tooltip("그날의 전체 진행/사건 한두 줄. 예: (2일차) 해변에서 배의 키 부품을 발견했다. 안개가 짙어졌다.")]
            [TextArea(2, 4)] public string situation = "";
        }

        [Serializable]
        public class RosterEntry
        {
            public CharacterProfile profile;
            [Tooltip("Author-written intro lines that play before free AI chat begins.")]
            public DialogueScript introScript;
            [Tooltip("Hide from the selection panel (e.g. the host, already met).")]
            public bool hideOnSelect = false;
        }

        [Header("Identity")]
        public string gameTitle = "Behind Your Words";
        [Tooltip("게임 전체의 목적/배경 한 단락.")]
        [TextArea(2, 6)] public string premise =
            "안개에 갇힌 섬. 우리는 각자 잃어버린 기억의 조각을 되찾고, 망가진 배의 부품을 모아야 한다. 공통의 목표는 단 하나 — 이 섬에서 탈출하는 것.";

        [Header("Stages (3단계 구조)")]
        public List<StageInfo> stages = new();
        [Tooltip("지금 진행 중인 단계(0부터). 선택 패널은 이 단계의 진입부.")]
        public int currentStageIndex = 1;

        [Header("This stage")]
        [Tooltip("선택 패널 상단에 띄울 현재 단계 목표(기억·부품 찾기 등).")]
        [TextArea(2, 4)] public string currentObjective =
            "흩어진 기억과 배의 부품을 찾기 위해 섬의 장소들을 탐색하라.";
        [Tooltip("모두가 공유하는 최종 목표.")]
        public string sharedGoal = "탈출";
        [Tooltip("선택 패널에 띄울 안내 문구.")]
        [TextArea(1, 3)] public string selectPrompt = "누구에게 먼저 다가가시겠습니까?";
        [Tooltip("인트로 대사가 끝나고 AI 자유대화로 넘어가는 첫 턴에 줄 지시. " +
                 "캐릭터가 시작 상황과 공통 목표를 짧게 환기(rewind)한 뒤 대화를 잇게 한다.")]
        [TextArea(2, 4)] public string introHandoffDirective =
            "인트로가 끝난 직후다. 잃어버린 기억, 배의 부품, 그리고 '탈출'이라는 공통 목표를 너(캐릭터)의 시점에서 한두 문장으로 짧게 환기한 뒤, 자연스럽게 대화를 이어가라.";

        [Header("마지막날 클라이맥스 (Day4) — 비우면 코드 내 예시 대사 사용")]
        [Tooltip("에이바의 마지막 인사(여러 줄=여러 컷). 비우면 예시 사용.")]
        [TextArea(2, 5)] public string climaxAvaGreeting = "";
        [Tooltip("에이바가 '누가 괴물입니까?'라고 묻는 한 줄. 비우면 예시.")]
        [TextArea(1, 2)] public string climaxAvaAsk = "";
        [Tooltip("에이바 각성 — 섬의 비하인드(여러 줄=여러 컷). 비우면 예시.")]
        [TextArea(3, 8)] public string climaxAvaAwaken = "";
        [Tooltip("각성 후 로드할 추격 SCENE 이름(Build Settings에 등록돼 있어야 함). 비우면 컷신만 끝낸다(외부 씬 미연결).")]
        public string chaseSceneName = "";

        [Header("씬 연결 — 2D 대화 ↔ 외부 3D 탐색씬 (별도 프로젝트에서 합쳐 넣음)")]
        [Tooltip("대화를 끝내면(U) 이동할 외부 3D 탐색씬 이름. Build Settings에 등록돼 있어야 한다. " +
                 "비었거나 빌드에 없으면 씬 전환 없이 제자리 '탐방 중' 처리(폴백) — 합치기 전에도 안 깨진다.")]
        public string exploreSceneName = "";
        [Tooltip("3D 탐색씬에서 돌아올 이 대화(2D)씬 이름. 보통 SampleScene. 3D 팀이 SceneManager.LoadScene(이 이름)으로 복귀시킨다.")]
        public string conversationSceneName = "SampleScene";

        [Header("밤 지목 — 에이바 대본 (비우면 기본 3줄). PlayScript 형식: 줄마다 \"에이바: …\" / \"[지문] …\". {대상}=지목된 이름")]
        [Tooltip("밤마다 사람을 지목할 때 에이바가 하는 대사. 클라이맥스와 '같은 대사창 형식'으로 작성. 비우면 코드 기본 대사 사용.")]
        [TextArea(2, 6)] public string nightAvaIntroScript = "";

        /// <summary>특수 상황 이미지(POV·풀스크린 연출). 대본/컷신에서 토큰 [CG:id]로 호출한다.</summary>
        [Serializable] public class SituationImage { public string id = ""; public Sprite image; }
        [Header("특수 상황 이미지 (POV·풀스크린). 대본 토큰 [CG:id] 로 호출 — 16:9 풀블리드 권장")]
        [Tooltip("id로 부른다. 예: id='습격' → 대본에 [CG:습격]. [CG:off]로 내린다.")]
        public List<SituationImage> situationImages = new();
        public Sprite SituationImageById(string id)
        {
            if (string.IsNullOrWhiteSpace(id) || situationImages == null) return null;
            foreach (var s in situationImages) if (s != null && s.id == id.Trim()) return s.image;
            return null;
        }

        [Header("Player")]
        [Tooltip("인트로의 Player 대사 이름표에 쓰일 이름.")]
        public string playerName = "나";
        [Tooltip("컷신에서 유저(탐정/주인공)가 말할 때 띄울 초상화. 지문엔 안 뜨고, 유저 대사에만 사용.")]
        public Sprite playerPortrait;

        [Header("Roster (선택 패널에 표시될 인물들)")]
        public List<RosterEntry> roster = new();

        [Header("일자별 진행 (Day Timeline) — 날마다 갱신되는 전체 상황")]
        [Tooltip("일차마다 섬에서 벌어지는 일/진행. 현재 일차까지 누적되어 모든 NPC 프롬프트에 주입된다.")]
        public List<DayWorldInfo> dayTimeline = new();

        /// <summary>현재 일차까지의 진행 타임라인(누적). 비어 있으면 빈 문자열.</summary>
        public string DayProgress(int day)
        {
            if (dayTimeline == null || dayTimeline.Count == 0) return "";
            var sb = new StringBuilder(256);
            for (int d = 1; d <= day; d++)
                foreach (var e in dayTimeline)
                    if (e != null && e.day == d && !string.IsNullOrWhiteSpace(e.situation))
                        sb.AppendLine($"- Day {d}: {e.situation.Trim()}");
            return sb.ToString();
        }

        /// <summary>Entries that should appear as clickable panels on the selection screen.</summary>
        public IEnumerable<RosterEntry> SelectableEntries()
        {
            foreach (var e in roster)
                if (e != null && !e.hideOnSelect && e.profile != null)
                    yield return e;
        }

        public string CurrentStageTitle()
        {
            if (stages != null && currentStageIndex >= 0 && currentStageIndex < stages.Count)
                return stages[currentStageIndex].title;
            return "";
        }

        /// <summary>Compact world-state block injected into the system prompt (keeps characters on-theme).</summary>
        public string BuildWorldContext()
        {
            var sb = new StringBuilder(512);
            sb.AppendLine("==================== 세계관 / 공통 목표 ====================");
            if (!string.IsNullOrWhiteSpace(premise)) sb.AppendLine(premise.Trim());
            string stage = CurrentStageTitle();
            if (!string.IsNullOrWhiteSpace(stage)) sb.AppendLine($"- 현재 단계: {stage}");
            if (!string.IsNullOrWhiteSpace(currentObjective)) sb.AppendLine($"- 지금의 목표: {currentObjective.Trim()}");
            if (!string.IsNullOrWhiteSpace(sharedGoal)) sb.AppendLine($"- 모두의 공통 목표: {sharedGoal}");
            sb.AppendLine();
            sb.AppendLine("[세계관 절대 규칙 — 반드시 지킨다]");
            sb.AppendLine("1) 섬의 모두는 과거 기억을 대부분 잃었다.");
            sb.AppendLine("2) 섬 밖은 짙은 안개로 막혀 '지금은 어떤 수로도 탈출이 불가능'하다(배로도, 헤엄으로도, 신호로도 안 된다).");
            sb.AppendLine("3) 탈출은 오직 '4일 뒤 안개가 걷힐 때'에만 가능하다. 그전까지 누구도 섬을 벗어날 수 없다.");
            sb.AppendLine("4) 따라서 그때까지의 목표는 '망가진 배를 고치고, 잃어버린 기억을 되찾는 것'이다.");
            sb.AppendLine("5) 배의 '부품'은 아직 아무도 찾지 못했다. 부품을 물으면 '아직 못 찾았다'고 일관되게 답하라 " +
                          "(가지고 있다·이미 찾았다고 절대 말하지 마라). 장소를 둘러봐도 지금 나오는 건 '옛 기억의 단서'일 뿐 부품이 아니다.");
            sb.AppendLine("→ 이 규칙에 어긋나는 말·행동(지금 당장 탈출, 안개 너머로 나가기 등)은 하지 마라. 누가 그러려 하면 불가능함을 네 말투로 일러줘라.");
            return sb.ToString();
        }
    }
}
