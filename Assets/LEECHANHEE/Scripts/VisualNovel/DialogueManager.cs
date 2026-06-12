using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using VisualNovel.Data;

namespace VisualNovel
{
    /// <summary>
    /// Orchestrates a conversation with one AI-driven character:
    /// builds the layered system prompt from the character persona, keeps the
    /// running history, drives the trust value, and pushes results to the UI.
    /// The actual replies are generated freely by Gemini in-character.
    /// </summary>
    public class DialogueManager : MonoBehaviour
    {
        [Header("Wiring (assigned by the bootstrap)")]
        public GeminiClient client;
        [Tooltip("진행 상태(일차·신뢰도·사라진 인물). 있으면 신뢰도가 세션에 영속되고 day/worldContext가 여기서 온다.")]
        public GameSession session;
        public VisualNovelUI ui;
        public TypewriterEffect typewriter;
        [Tooltip("Optional procedural SFX. If set, drives typewriter blips + submit sound.")]
        public DialogueAudio audioFx;

        [Header("Data-driven setup (preferred)")]
        [Tooltip("The 13-layer global protocol stack. If set, used as the top of the system prompt.")]
        public ProtocolLayerSet protocolLayers;
        [Tooltip("Structured character profile. If set, takes precedence over the legacy persona text below.")]
        public CharacterProfile profile;
        [Tooltip("Optional dialogue index. Leading scripted lines play as an intro, then free AI chat begins.")]
        public DialogueScript script;

        [Header("Character (legacy fallback)")]
        public string characterName = "소피아";
        public Sprite portrait;

        [Tooltip("Character persona guideline (the pre-written JSON). Fed to the model as part of the system prompt.")]
        [TextArea(6, 40)]
        public string personaJson = DefaultPersonaSofia;

        [Range(0, 100)]
        public int startTrust = 35;

        [Tooltip("Name shown on the plate for Player-spoken intro lines.")]
        public string playerName = "나";
        [Tooltip("플레이어(유저/탐정) 대사 페이지에 띄울 초상화. 지문엔 안 뜨고, 유저 발언에만. 비우면 슬롯 숨김.")]
        public Sprite playerPortrait;
        [Tooltip("상황 이미지(POV) 조회용. 첫 대면 CG 등 SituationImageById로 꺼낸다. Bootstrap이 연결.")]
        public Data.GameConfig gameConfig;

        [Tooltip("Directive used when the authored intro hands off to free AI chat, if the script " +
                 "has no directive of its own. Makes the character recap the situation + goal first.")]
        [TextArea(2, 4)] public string introHandoffDirective = "";

        [Header("Auto-return to roster (turn-based)")]
        [Tooltip("자유 대화가 이 횟수만큼 진행되면(턴이 지나면) 자동으로 캐릭터 선택 화면으로 돌아간다. " +
                 "0이면 끔. ESC 대신 이 턴 수로 복귀가 트리거된다.")]
        public int turnsUntilReturn = 3;
        [Tooltip("마지막 대사를 다 보여준 뒤 선택 화면으로 돌아가기까지의 대기(초).")]
        public float returnDelaySeconds = 1.5f;

        [Header("같은 날 재대화(미리 만든 짧은 재인사)")]
        [Tooltip("같은 날 다시 말 걸 때 AI 대신 출력할 짧은 재인사 대사들(하나 무작위). AI 호출이 없어 응답 대기에 안 빠진다.")]
        [TextArea(1, 2)] public string[] sameDayReentryLines = new[]
        {
            "…다시 오셨네요. 더 하실 얘기가 있나요?",
            "또 뵙는군요. …무슨 일이죠?",
            "돌아오셨군요. 편하게 말씀하세요.",
            "음, 아직 가지 않으셨군요. 무엇이 궁금하신가요?",
        };

        /// <summary>Raised when the dialogue panel closes (so the selection screen can return).</summary>
        public event System.Action OnClosed;

        [Header("일차별 대화 턴 예산 (목숨바)")]
        [Tooltip("일차별 대화(턴) 리소스. index 0 = Day1. 예: 30/20/10/10. " +
                 "이번 일차 턴을 다 쓰면 자동으로 선택 화면 복귀. (테스트 중엔 Day1만 봐도 됨)")]
        public int[] dayTurnBudgets = { 30, 20, 10, 10 };

        [Header("인트로 직후 대표 응답 선택지 (script.openingSuggestions 가 비었을 때 기본값)")]
        [Tooltip("인트로가 끝나면 상단에 띄울 '내 첫 대답' 후보들. 누르면 그 문장이 내 발언으로 전송된다. " +
                 "script(DialogueScript)에 openingSuggestions가 있으면 그쪽이 우선.")]
        public string[] defaultOpeningSuggestions =
        {
            "그래, 뭘 도와주면 되는데?",
            "도와주기 전에, 하나만 물어봐도 돼?",
            "사탕 준다고? 그럼 도와줄게.",
        };

        [Header("Layer 11 — local response filter (cost saver)")]
        [Tooltip("Answer trivial/repetitive/hostile turns locally with zero API cost.")]
        public bool useLocalFilter = true;

        [Header("이벤트 이미지(인트로 CG)")]
        [Tooltip("노드의 imageSeconds가 0일 때 쓰는 기본 표시 시간(초). 처음 임팩트 컷은 노드에서 3 정도로 올린다.")]
        public float defaultImageSeconds = 1f;
        [Tooltip("CG 페이드 인/아웃 시간(초).")]
        public float imageFadeSeconds = 0.5f;

        [Header("Debug")]
        [Tooltip("On-screen self-diagnosis overlay (toggle with F1 at runtime).")]
        public bool showDebugOverlay = false;
        string lastPath = "-";

        public void ToggleDebug() => showDebugOverlay = !showDebugOverlay;

        // 추천 답변(상단 선택지) 표시 ON/OFF. L키로 토글. 화면 가림 거슬리면 끈다.
        bool suggestionsVisible = true;
        void ApplySuggestions() => ui.SetSuggestions(suggestionsVisible ? currentSuggestions : null);
        public void ToggleSuggestions() { suggestionsVisible = !suggestionsVisible; ApplySuggestions(); }

        enum Flow { Intro, FreeChat }
        const string ContinueLabel = "계속 ▸";

        int trust;
        bool busy;
        Flow flow = Flow.FreeChat;
        int playhead = -1;
        int freeTurns;          // 자유 대화에서 지나간 AI 응답(턴) 수.
        int currentDay = 1;     // 현재 일차(1~). ctx.day와 동기화.
        int turnsUsedThisDay;   // 이번 일차에 소모한 대화(API) 턴. 우상단 목숨바에 표시.

        int DayBudget => dayTurnBudgets != null && dayTurnBudgets.Length > 0
            ? dayTurnBudgets[Mathf.Clamp(currentDay - 1, 0, dayTurnBudgets.Length - 1)]
            : 30;

        // ADV 페이지 진행 상태: 지문 페이지 → [진행] → 대사 페이지.
        enum Page { None, Narration, Dialogue }
        Page page = Page.None;
        string pendingDialogue = "";   // 지문 페이지를 넘긴 뒤 출력할 대사.
        bool returnAfterDialogue;      // 이번 대사 페이지가 끝나면 로스터로 복귀할지.
        string[] currentSuggestions = System.Array.Empty<string>();
        // history는 '현재 인물의 최근 원문 턴(mem.recent)'을 가리킨다. 인물 전환 시 그 인물의 기억으로 다시 묶인다.
        List<ChatMessage> history = new();
        readonly DialogueContext ctx = new();
        LocalResponseFilter filter;

        // 3계층 기억. 세션이 있으면 인물별 기억을 빌려오고, 없으면 로컬 폴백을 쓴다(재방문 맥락 유지 P1).
        ConversationMemory mem;
        readonly ConversationMemory localMem = new();
        const int MaxRecent = 12;   // 최근 원문 턴 상한(넘으면 오래된 것 요약으로 접음)
        const int KeepRecent = 6;   // 요약 후 남겨둘 최근 턴 수
        bool leaveVisible;          // 'K → 다른 장소로 이동' 버튼 노출 상태
        bool nightPending;          // 이번 일차 턴 예산을 다 써서 자동 밤 전환이 필요한지
        bool dayInitialized;        // 이 매니저 인스턴스가 session.day와 첫 동기화를 했는지(워프로 새로 생겨도 그날 압축 오발 방지)
        bool sameDayRevisit;        // 이번 진입이 '같은 날 재대화'인지 — 풀 인트로 대신 짧은 재인사 한 줄

        // 이번 진입에 재생할 인트로(첫인상/재회/기본) — SelectIntro()가 일차·첫만남 여부로 고른다.
        List<DialogueNode> activeNodes;       // 재생할 인트로 노드(없으면 null)
        string activeIntroSituation = "";     // 이 인트로 한정 상황 인지 메모
        string activeFreeChatDirective = "";  // 인트로 종료 후 자유대화 지시
        bool introToPlay;                     // BeginConversation에서 인트로를 재생할지
        Coroutine waitingAnim;                // API 응답 대기 중 점(.) 애니메이션

        /// <summary>턴 소진으로 밤 전환이 필요한지 읽고 플래그를 비운다(부트스트랩이 대화 종료 시 확인).</summary>
        public bool ConsumeNightPending() { bool n = nightPending; nightPending = false; return n; }

        [Header("Wiring (assigned by the bootstrap)")]
        [Tooltip("플레이어 일지 UI. K=조기 이탈, J=일지 토글에 쓰인다.")]
        public JournalUI journalUI;

        public bool HasStarted { get; private set; }

        public void Init()
        {
            typewriter.Init(ui.DialogueText);
            if (audioFx != null) typewriter.OnCharacter = audioFx.OnCharacter;
            filter = new LocalResponseFilter { enabled = useLocalFilter };
            ui.OnSubmitText += SendPlayer;
            ui.OnChoiceClicked += OnChoice;
            ui.OnSkipClicked += SkipIntro;
            ui.OnLeaveClicked += LeaveWithFarewell;
            ui.OnDialogueClick += OnAdvanceKey;   // 대사 '패널' 클릭만 진행(빈 공간 클릭·일지 위 클릭은 무시)
            // 일지가 열리면 대사창을 숨기고, 닫히면 되살린다(겹쳐 보임 방지).
            // 일지를 열어도 대사창은 그대로 둔다(나란히 비교용). 일지가 위 캔버스(130)라 겹치면 클릭은 일지가 먼저 받는다.
            // (예전엔 여기서 ui.SetContentVisible(!open)으로 대사창을 숨겼음 — 제거.)
            ApplyProfile();
        }

        /// <summary>
        /// Switch to a different character (e.g. when the player picks a panel on the
        /// selection screen) and reset the conversation state for a fresh start.
        /// </summary>
        public void Configure(CharacterProfile newProfile, DialogueScript newScript)
        {
            profile = newProfile;
            script = newScript;
            ApplyProfile();
        }

        /// <summary>Shared world/goal text (from GameConfig) injected into every prompt.</summary>
        public void SetWorldContext(string text) => ctx.worldContext = text ?? "";

        // Re-applies the current profile and clears all per-conversation state.
        bool standingShown;   // 이번 대화에서 큰 스탠딩이 이미 등장했는지(첫 NPC 대사에 1회 페이드 등장)

        /// <summary>큰 스탠딩을 첫 NPC 대사 시점에 1회 페이드 등장시킨다(대화 시작 연출). 이후 대화 끝까지 유지.</summary>
        void RevealStanding()
        {
            if (standingShown) return;
            standingShown = true;
            if (ui != null) ui.SetStanding(profile != null ? profile.standing : null, fade: true);
        }

        void ApplyProfile()
        {
            HasStarted = false;
            busy = false;
            flow = Flow.FreeChat;
            playhead = -1;
            freeTurns = 0;
            page = Page.None;
            pendingDialogue = "";
            returnAfterDialogue = false;
            leaveVisible = false;
            nightPending = false;
            currentSuggestions = System.Array.Empty<string>();

            // A structured profile, when present, drives the displayed name/portrait/trust.
            if (profile != null)
            {
                characterName = string.IsNullOrEmpty(profile.displayName) ? characterName : profile.displayName;
                portrait = profile.portrait; // 작은 프로필(대사창 옆 고정, 화자별 SetPortrait) — 원형 그대로
                startTrust = profile.startTrust;
                ctx.location = profile.locationName;
            }

            // 이 인물의 3계층 기억을 빌려온다(재방문해도 유지). history는 그 '최근 원문' 리스트를 가리킨다.
            // → ApplyProfile은 더 이상 대화 원문을 지우지 않는다(과거 맥락 소실 버그 수정, P1).
            string memId = profile != null ? profile.characterId : null;
            mem = (session != null && !string.IsNullOrEmpty(memId)) ? session.GetMemory(memId) : localMem;
            history = mem.recent;

            // 워프로 매니저가 새로 생겼을 수 있다(씬 리로드). 첫 동기화는 압축 없이 session.day만 맞춘다
            // — 안 그러면 새 매니저의 currentDay(기본1)와 어긋나 '전날 압축'이 잘못 발동한다.
            if (session != null && !dayInitialized) { dayInitialized = true; currentDay = session.day; }
            // 진짜 날이 넘어갔으면 전날을 압축(턴 재장전은 GameSession.AdvanceDay가 함).
            else if (session != null && session.day != currentDay)
            {
                int prevDay = currentDay;
                currentDay = session.day;
                CompactPreviousDay(mem, prevDay); // 전날 대화를 2~3줄로 압축(메모용)
            }
            // 그날 누적 턴을 세션에서 복원 — 워프·F 재대화로 매니저가 새로 생겨도 이어진다. 새 날은 세션이 0.
            // (세션 없으면 로컬 turnsUsedThisDay 그대로 둔다.)
            if (session != null) turnsUsedThisDay = session.turnsUsedThisDay;

            // Fresh conversation: clear the local filter's budget / banish lock / counters,
            // otherwise a session-wide budget (30 API turns) or banish lock would leak across
            // characters and make every reply the same canned line.
            if (filter != null) { filter.enabled = useLocalFilter; filter.ResetConversation(); }

            // 신뢰도는 세션에 영속(있으면) → 인물 재방문해도 유지(기억유지 P1). 없으면 startTrust.
            trust = (session != null && profile != null) ? session.GetTrust(profile.characterId, startTrust) : startTrust;
            ctx.trust = trust;
            ctx.nodeDirective = "";
            // 이번 진입에 어떤 인트로(첫인상/재회/기본)를 쓸지 일차·첫만남 여부로 고른다. ctx.introContext도 여기서 세팅.
            SelectIntro();
            ui.SetNamePlateVisible(true);
            ui.SetName(characterName);
            ui.SetPortrait(portrait);
            standingShown = false;          // 큰 스탠딩은 첫 NPC '대사'에서 등장(연출). 진입 시엔 숨김.
            ui.SetStanding(null);
            ui.SetBackground(profile != null ? profile.locationBackground : null);   // 장소 배경(즉시, 나갈 때까지 유지)
            ui.SetNight(session != null && session.phase == GameSession.Phase.Night); // 밤이면 틴트
            ui.SetTrust(trust);
            // 인물 진입 시 이전 대화의 마지막 대사가 박스에 남는 문제 방지(재방문/인물 전환 모두).
            // 인트로/첫 대사는 이 직후 PlayLine 등으로 다시 채워지므로 깜빡임 없음.
            if (typewriter != null && typewriter.IsTyping) typewriter.Complete();
            if (ui.DialogueText != null) ui.DialogueText.text = "";
            ui.ClearSuggestions();
            ui.SetAdvanceHint(false);
            ui.SetInputRowVisible(true); // shown by default; the intro flow hides it per-line

            // 일차/턴 게이지 동기화. turnsUsedThisDay는 '일차' 자원이라 인물 전환 시 리셋하지 않는다.
            ctx.day = currentDay;
            ui.SetTurnGauge(currentDay, turnsUsedThisDay, DayBudget);
            ui.SetSkipVisible(false); // 인트로 진입 시에만 켠다
            ui.SetLeaveVisible(false);
            if (journalUI != null) journalUI.Close();
        }

        /// <summary>이번 진입에 재생할 인트로를 '몇 번째 만남'인지로 고른다.
        /// - 1번째 만남: 첫인상 = script.nodes.
        /// - 2~4번째 만남: script.MeetingIntro(N)이 대사를 가지면 그걸, 없으면 인트로 없이 바로 대화.
        /// 빈 슬롯은 자동 폴백(사용자가 나중에 채우면 자연히 재생됨). active*/introToPlay/ctx.introContext 세팅.</summary>
        void SelectIntro()
        {
            // 폴백 기본값: 첫인상 nodes / 기본 상황·지시.
            activeNodes = script != null ? script.nodes : null;
            activeIntroSituation = (script != null && !string.IsNullOrWhiteSpace(script.introSituation))
                ? script.introSituation : (introHandoffDirective ?? "");
            activeFreeChatDirective = script != null ? script.freeChatDirective : "";
            introToPlay = false;

            // 같은 날 이미 만난(풀 인트로 본) 인물에게 재대화 → 풀 인트로 스킵. 짧은 재인사는 BeginConversation에서.
            sameDayRevisit = (session != null && mem != null && mem.meetCount > 0 && mem.lastMeetDay == session.day);
            if (sameDayRevisit) { ctx.introContext = activeIntroSituation; return; }

            if (script == null) { ctx.introContext = activeIntroSituation; return; }

            // 이번이 몇 번째 만남인지(새 날 첫 대화마다 +1; 아직 이번 만남 기록 전이라 +1).
            int meeting = (mem != null ? mem.meetCount : 0) + 1;

            if (meeting <= 1)
            {
                // 첫 만남 = 첫인상(nodes).
                introToPlay = activeNodes != null && activeNodes.Count > 0;
            }
            else
            {
                // 2~4번째(초과는 4번째 슬롯 재사용 시도) 만남 인트로.
                var v = script.MeetingIntro(Mathf.Min(meeting, 4));
                if (v != null && v.nodes != null && v.nodes.Count > 0)
                {
                    activeNodes = v.nodes;
                    if (!string.IsNullOrWhiteSpace(v.introSituation)) activeIntroSituation = v.introSituation;
                    if (!string.IsNullOrWhiteSpace(v.freeChatDirective)) activeFreeChatDirective = v.freeChatDirective;
                    introToPlay = true;
                }
                else
                {
                    // 이번 만남용 인트로 대사가 없음 → 인트로 스킵, 바로 자유대화.
                    // (슬롯이 상황/지시만 줬으면 그건 반영해 맥락 유지)
                    activeNodes = null;
                    if (v != null && !string.IsNullOrWhiteSpace(v.introSituation)) activeIntroSituation = v.introSituation;
                    if (v != null && !string.IsNullOrWhiteSpace(v.freeChatDirective)) activeFreeChatDirective = v.freeChatDirective;
                }
            }

            ctx.introContext = activeIntroSituation;
        }

        /// <summary>Open the panel and, on first open, ask the character to greet the player.</summary>
        // 인물ID → '첫만남' POV 파일명(=situationImages id). 파일명은 직업 약칭이라 ID로 하드코딩 매핑.
        static string FirstMeetCgId(string characterId)
        {
            if (string.IsNullOrEmpty(characterId)) return null;
            if (characterId.StartsWith("C01")) return "간호사_첫만남";      // 소피아
            if (characterId.StartsWith("C02")) return "생태연구원_첫만남";  // 엘레나
            if (characterId.StartsWith("C03")) return "선박엔지니어_첫만남"; // 리암
            if (characterId.StartsWith("C04")) return "지도제작자_첫만남";   // 미아
            if (characterId.StartsWith("C05")) return "소방관_첫만남";       // 카이
            return null;   // C06 에이바 등은 첫만남 POV 없음
        }

        public void BeginConversation()
        {
            ui.SetVisible(true);
            if (HasStarted) return;
            HasStarted = true;

            bool firstVisit = mem == null || mem.meetCount == 0;
            // (첫 대면 POV는 대화 시작에 자동으로 안 띄움 — 유저가 고른 '특정 인트로 줄'에 eventImage로 붙인다.)
            // '만남'(meetCount·lastMeetDay)은 새 날 첫 대화에만 기록. 같은 날 재대화는 만남으로 안 친다.
            if (!sameDayRevisit && mem != null)
            {
                mem.meetCount++;
                if (session != null) mem.lastMeetDay = session.day;
            }

            if (sameDayRevisit)
            {
                // 같은 날 재대화: 풀 인트로도 AI호출도 없이 '미리 만든 짧은 재인사 한 줄'을 출력하고 자유대화로.
                // (AI를 부르지 않으니 응답 대기에 안 빠진다 — 엘레나 무한대기 버그 해결.)
                ShowSameDayReentry();
            }
            else if (introToPlay && activeNodes != null && activeNodes.Count > 0)
            {
                // 이번 만남 인트로 재생(첫인상 또는 2~4번째 재회).
                flow = Flow.Intro;
                playhead = -1;
                ui.SetSkipVisible(true); // 미리 작성된 인트로 동안 Skip 버튼 노출
                AdvanceIntro();
            }
            else if (firstVisit && (activeNodes == null || activeNodes.Count == 0))
            {
                // 첫 방문인데 첫인상 대사가 전혀 없음 → 시드 후 AI가 첫 마디.
                flow = Flow.FreeChat;
                history.Add(new ChatMessage(ChatMessage.Role.Player,
                    "[상황: 안개 낀 섬. 플레이어가 방금 당신에게 다가와 처음 마주쳤다. 캐릭터로서 첫 마디를 건네라.]"));
                if (mem != null) mem.introPlayed = true;
                RequestTurn();
            }
            else
            {
                // 재방문(또는 이번 만남 인트로 없음): 인트로/시드 없이 기억 기반 자유대화.
                flow = Flow.FreeChat;
                EnterFreeChat(activeFreeChatDirective);
            }
        }

        // 같은 날 재대화: 미리 만든 재인사 한 줄(AI 없음)을 NPC 대사로 출력 → 끝나면 자유대화 입력 대기.
        void ShowSameDayReentry()
        {
            flow = Flow.FreeChat;
            string line = "…다시 오셨네요.";
            if (sameDayReentryLines != null && sameDayReentryLines.Length > 0)
                line = sameDayReentryLines[UnityEngine.Random.Range(0, sameDayReentryLines.Length)];

            ui.SetNamePlateVisible(true);
            ui.SetName(characterName);
            ui.SetPortrait(portrait);
            RevealStanding();                 // 첫 NPC 대사에 큰 스탠딩 등장(연출)
            ui.SetNarrationStyle(false);
            ui.SetSkipVisible(false);
            ui.SetAdvanceHint(false);
            ui.ClearSuggestions();
            ui.SetInputRowVisible(false);
            ui.SetInteractable(false);
            Rec(ChatMessage.Role.Npc, line);  // 기억에도 남김
            typewriter.Play(line, () => EnterFreeChat(activeFreeChatDirective));   // 다 찍히면 자유대화 입력 대기
        }

        // ---- intro (scripted) flow ----

        void AdvanceIntro()
        {
            if (ui != null) ui.HideImage();   // 이전 줄의 유지형 CG(첫만남 POV 등)를 넘어갈 때 내린다
            int count = activeNodes != null ? activeNodes.Count : 0;
            do { playhead++; }
            while (playhead < count && !activeNodes[playhead].PassesTrust(trust));

            if (playhead >= count) { EnterFreeChat(activeFreeChatDirective); return; }

            var node = activeNodes[playhead];
            if (node.kind == DialogueNode.NodeKind.AI)
            {
                EnterFreeChat(string.IsNullOrWhiteSpace(node.directive) ? activeFreeChatDirective : node.directive);
                return;
            }
            PlayLine(node);
        }

        void PlayLine(DialogueNode node)
        {
            // 이벤트 CG: 이 노드에 이미지가 있으면 페이드인→유지→페이드아웃(유지시간은 노드별 조절).
            if (node.eventImage != null)
                ui.ShowImage(node.eventImage, -1f, imageFadeSeconds, false);   // 비율유지·상단정렬, 클릭(다음 줄)으로 넘어갈 때까지 유지

            if (node.trustDelta != 0)
            {
                trust = Mathf.Clamp(trust + node.trustDelta, 0, 100);
                ctx.trust = trust;
                ui.SetTrust(trust);
                if (session != null && profile != null) session.SetTrust(profile.characterId, trust);
            }

            // Speaker drives the name plate + how the line is recorded in history,
            // so the AI knows what was already said (and by whom) before free chat begins.
            switch (node.speaker)
            {
                case DialogueNode.Speaker.Player:
                    ui.SetNamePlateVisible(true);
                    ui.SetName(playerName);
                    ui.SetPortrait(playerPortrait);   // 유저 대사 → 유저 초상화(이름표와 일치)
                    Rec(ChatMessage.Role.Player, node.text);
                    break;
                case DialogueNode.Speaker.Narration:
                    ui.SetNamePlateVisible(false); // 지문: no name plate
                    ui.SetPortrait(null);             // 지문 → 초상화 없음
                    Rec(ChatMessage.Role.Player, $"[장면: {node.text}]");
                    break;
                default: // Npc
                    ui.SetNamePlateVisible(true);
                    ui.SetName(characterName);
                    ui.SetPortrait(portrait);         // 인물 대사 → 그 인물 초상화
                    RevealStanding();                 // 첫 NPC 대사에 큰 스탠딩 등장(연출)
                    Rec(ChatMessage.Role.Npc, node.text);
                    break;
            }

            ui.SetInteractable(true);
            ui.ClearSuggestions();
            // Intro is a fixed, scripted situation: no free typing. The player only advances
            // (Space / click) or, if the line offers fixed choices, picks one.
            ui.SetInputRowVisible(false);

            bool hasChoices = node.choices != null && node.choices.Count > 0;
            currentSuggestions = hasChoices ? node.choices.ToArray() : new[] { ContinueLabel };

            if (hasChoices)
                typewriter.Play(node.text, () => { ui.SetAdvanceHint(false); ui.SetSuggestions(currentSuggestions); });
            else
                // No buttons for a plain "continue" line — just the Space/click hint.
                typewriter.Play(node.text, () => { ui.ClearSuggestions(); ui.SetAdvanceHint(true); });
        }

        void EnterFreeChat(string directive)
        {
            flow = Flow.FreeChat;
            ui.HideImage();   // 인트로 CG가 떠 있으면 자유대화 진입 시 정리
            if (mem != null) mem.introPlayed = true;   // 인트로 종료 → 다음 방문부터 생략
            ctx.nodeDirective = directive ?? "";
            ui.SetNamePlateVisible(true);
            ui.SetName(characterName);
            ui.SetPortrait(portrait);
            ui.SetNarrationStyle(false);
            // 인트로(스크립트 인사)가 이미 끝났다. → AI를 '자동 호출하지 않는다'.
            // 상단에 대표 응답 선택지를 띄우고, 입력칸을 활성화해 '내 첫 대답'을 기다린다.
            // (플레이어가 선택지를 누르거나 직접 입력하면 그때 비로소 미아가 응답한다.)
            ui.SetAdvanceHint(false);
            ui.SetSkipVisible(false);
            currentSuggestions = ResolveOpeningSuggestions();
            ui.SetInputRowVisible(true);
            ui.SetInteractable(true);
            ApplySuggestions();
            ui.FocusInput();
        }

        // 인트로 직후 띄울 대표 응답 선택지: script에 있으면 그걸, 없으면 매니저 기본값.
        string[] ResolveOpeningSuggestions()
        {
            if (script != null && script.openingSuggestions != null && script.openingSuggestions.Count > 0)
                return script.openingSuggestions.ToArray();
            return defaultOpeningSuggestions ?? System.Array.Empty<string>();
        }

        // Combine a scene directive with the global "recap situation + shared goal" handoff,
        // so the first free-chat turn rewinds the starting situation and core objective.
        string HandoffDirective(string sceneDirective)
        {
            if (string.IsNullOrWhiteSpace(introHandoffDirective)) return sceneDirective ?? "";
            if (string.IsNullOrWhiteSpace(sceneDirective)) return introHandoffDirective;
            return sceneDirective.Trim() + "\n" + introHandoffDirective.Trim();
        }

        /// <summary>하단 Skip 버튼: 미리 작성된 인트로를 건너뛰되 '마지막 인덱스 대사'는 화면에 띄운다.
        /// (그 전 대사들은 조용히 기억에만 반영 → 맥락 유지, 화면엔 마지막 한 줄.)</summary>
        void SkipIntro()
        {
            if (flow != Flow.Intro || busy) return;
            if (typewriter.IsTyping) typewriter.Complete();
            if (activeNodes == null || activeNodes.Count == 0)
            { EnterFreeChat(activeFreeChatDirective); return; }

            // 신뢰 조건을 통과하는 '대사(Line)' 노드 중 가장 마지막 인덱스.
            int last = -1;
            for (int i = 0; i < activeNodes.Count; i++)
            {
                var n = activeNodes[i];
                if (n.kind == DialogueNode.NodeKind.Line && n.PassesTrust(trust)) last = i;
            }
            if (last < 0) { EnterFreeChat(activeFreeChatDirective); return; }

            // 마지막 대사 이전 노드들: 화면 없이 기억(history)+신뢰도에만 반영.
            for (int i = 0; i < last; i++)
            {
                var n = activeNodes[i];
                if (n.kind != DialogueNode.NodeKind.Line || !n.PassesTrust(trust)) continue;
                if (n.trustDelta != 0) trust = Mathf.Clamp(trust + n.trustDelta, 0, 100);
                RecordNodeHistory(n);
            }
            ctx.trust = trust;
            ui.SetTrust(trust);
            if (session != null && profile != null) session.SetTrust(profile.characterId, trust);

            // 마지막 대사는 평소처럼 재생(PlayLine이 trustDelta·history·UI 처리). 이어서 Space로 자유 대화 진입.
            playhead = last;
            PlayLine(activeNodes[last]);
        }

        // 노드를 화면 없이 history에만 기록(스킵 시 맥락 유지용). PlayLine의 기록 분기와 동일 규칙.
        void RecordNodeHistory(DialogueNode node)
        {
            switch (node.speaker)
            {
                case DialogueNode.Speaker.Player:
                    Rec(ChatMessage.Role.Player, node.text); break;
                case DialogueNode.Speaker.Narration:
                    Rec(ChatMessage.Role.Player, $"[장면: {node.text}]"); break;
                default:
                    Rec(ChatMessage.Role.Npc, node.text); break;
            }
        }

        // ---- 'K → 다른 장소로 이동' 조기 이탈 + 작별 인사 ----

        /// <summary>K키: 자유 대화 중 '다른 장소로 이동 ▶' 버튼을 토글한다.</summary>
        public void ToggleLeavePrompt()
        {
            if (flow != Flow.FreeChat || busy) return;
            leaveVisible = !leaveVisible;
            ui.SetLeaveVisible(leaveVisible);
        }

        /// <summary>대화 끝내기(탐방용): 작별 인사(이동과 거의 동일) 후 복귀하되, '오늘의 대화'를 소진해 같은 날 재대화를 막는다.
        /// 이후엔 장소 이동(탐방)이나 밤만 가능. → 하루에 대화는 딱 한 번.</summary>
        public void EndConversationForExploration()
        {
            if (busy || flow != Flow.FreeChat) return;
            if (session != null) session.EndDayConversation();   // 오늘 대화 소진
            LeaveWithFarewell();                                  // 작별 멘트(leaveLine) + 로스터 복귀
        }

        /// <summary>대화를 떠나 '3D 탐색씬'으로 — 작별만 하고(하루 대화 소진 X = 자유 왕복) 닫는다.
        /// 자유 대화 중일 때만 시작되며, 시작했으면 true(닫힌 뒤 Bootstrap이 탐색씬 로드).</summary>
        public bool LeaveForExploration()
        {
            if (busy || flow != Flow.FreeChat) return false;
            LeaveWithFarewell();
            return true;
        }

        /// <summary>이동 버튼 클릭: 인물이 맥락과 무관한 짧은 작별 인사를 한 뒤 선택 화면으로 복귀.</summary>
        void LeaveWithFarewell()
        {
            if (busy || flow != Flow.FreeChat) return;
            busy = true;
            leaveVisible = false;
            ui.SetLeaveVisible(false);
            ui.ClearSuggestions();
            ui.SetAdvanceHint(false);
            ui.SetInteractable(false);
            ui.DialogueText.text = "…";

            string fallback = "…그래. 또 보자. 조심하고.";
            // 고정 작별 멘트가 있으면 그걸 즉시(AI 호출 안 함 → 빠름). 없으면 AI/기본.
            if (profile != null && !string.IsNullOrWhiteSpace(profile.leaveLine))
            {
                ShowFarewell(profile.leaveLine.Trim());
            }
            else if (client != null && client.HasKey)
            {
                string sys = "너는 비주얼노벨 등장인물이다. 플레이어가 지금 다른 곳으로 떠난다. " +
                             "직전 대화 맥락과 상관없이, 너의 말투를 살려 '짧은 작별 인사' 한 마디만 하라. " +
                             "한 문장, 따옴표·이름표·지문 없이 순수 대사만.";
                string user = $"인물 이름: {characterName}. 작별 인사 한 문장.";
                client.GenerateText(sys, user, ShowFarewell, _ => ShowFarewell(fallback));
            }
            else ShowFarewell(fallback);
        }

        void ShowFarewell(string line)
        {
            busy = false;
            string say = string.IsNullOrWhiteSpace(line) ? "…그럼, 또 봐요." : line.Trim();
            Rec(ChatMessage.Role.Npc, say);   // 기억·백로그에 남겨 재방문 시 이어지게
            returnAfterDialogue = true;     // 대사 끝나면 로스터로 복귀(턴은 소모하지 않음)
            currentSuggestions = System.Array.Empty<string>();
            pendingDialogue = say;
            ShowDialoguePage();
        }

        /// <summary>J키: 플레이어 일지(오늘까지 해금된 정보)를 토글한다.</summary>
        public void ToggleJournal()
        {
            if (journalUI == null || profile == null) return;
            int d = session != null ? session.day : currentDay;
            var v = session != null ? session.VariantFor(profile.characterId) : profile.activeVariant;
            // 오늘의 부탁(미션) + 달성 여부 + 소지품을 일지에 함께 보여준다(편의성).
            var g = profile.EffectiveDayGoal(d);
            string mission = g != null ? g.description : null;
            bool missionDone = session != null && session.IsDayGoalAchieved(profile.characterId, d);
            // 소지품 = 외부 탐색씬에서 주운(획득한) 아이템들. 죽음 드랍 폐기 후 bool 기준.
            System.Collections.Generic.List<string> inv = null;
            if (session != null)
            {
                inv = new System.Collections.Generic.List<string>();
                foreach (var it in session.ExploreItems()) if (it.got) inv.Add(it.name);
            }
            journalUI.Toggle(profile, d, v, mission, missionDone, inv, mem, characterName);
        }

        // ---- 3계층 기억: 최근 원문이 넘치면 오래된 턴을 요약(b)+노트(c)로 접는다 ----

        void MaybeSummarize()
        {
            if (mem == null || mem.summarizing) return;
            if (mem.recent.Count <= MaxRecent) return;

            int foldCount = mem.recent.Count - KeepRecent;
            if (foldCount <= 0) return;
            string foldText = BuildFoldText(mem.recent.GetRange(0, foldCount));

            // 키가 없으면 API 없이 로컬로 단순 압축(맥락 소실 방지). 있으면 Gemini로 깔끔히 요약.
            if (client == null || !client.HasKey) { LocalFold(foldCount, foldText); return; }

            mem.summarizing = true;
            var target = mem;   // 비동기 도중 인물이 바뀌어도 올바른 기억에 쓰도록 캡처
            string prior = mem.rollingSummary;
            client.Summarize(prior, foldText,
                ms =>
                {
                    target.rollingSummary = ms.summary;
                    if (ms.notes != null) foreach (var n in ms.notes) target.AddNote(n);
                    int remove = Mathf.Min(foldCount, target.recent.Count - KeepRecent);
                    if (remove > 0) target.recent.RemoveRange(0, remove);
                    target.summarizing = false;
                },
                _ =>
                {
                    target.summarizing = false;
                    LocalFold(foldCount, foldText, target);   // 실패 시 로컬 폴백
                });
        }

        // API 없이(또는 실패 시) 오래된 대화를 요약 문자열에 단순 누적하고 앞쪽 원문을 제거한다.
        void LocalFold(int foldCount, string foldText, ConversationMemory target = null)
        {
            target ??= mem;
            if (target == null) return;
            string add = foldText.Length > 600 ? foldText.Substring(foldText.Length - 600) : foldText;
            target.rollingSummary = string.IsNullOrEmpty(target.rollingSummary) ? add : target.rollingSummary + "\n" + add;
            if (target.rollingSummary.Length > 1500)
                target.rollingSummary = target.rollingSummary.Substring(target.rollingSummary.Length - 1500);
            int remove = Mathf.Min(foldCount, target.recent.Count - KeepRecent);
            if (remove > 0) target.recent.RemoveRange(0, remove);
        }

        // history(=mem.recent)와 backlog(전체, 트림 안 함)에 동시에 기록. 숨김 시드 등은 직접 history.Add를 쓴다.
        void Rec(ChatMessage.Role role, string text)
        {
            var m = new ChatMessage(role, text);
            history.Add(m);
            if (mem != null)
            {
                mem.backlog.Add(m);
                mem.backlogDays.Add(session != null ? session.day : currentDay);   // 일차별 묶음용
            }
        }

        // '''…''' 안의 '상황 전개 지침'을 꺼낸다(없으면 null).
        static string ExtractDirective(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            int a = text.IndexOf("'''", System.StringComparison.Ordinal);
            if (a < 0) return null;
            int b = text.IndexOf("'''", a + 3, System.StringComparison.Ordinal);
            if (b < 0) return null;
            string inner = text.Substring(a + 3, b - (a + 3)).Trim();
            return inner.Length > 0 ? inner : null;
        }

        // 하루가 넘어갈 때, 그 인물의 '직전 날' 대화 백로그를 2~3줄로 압축해 dailyDigests에 보관(메모용).
        void CompactPreviousDay(ConversationMemory m, int prevDay)
        {
            if (m == null || m.digestedUntil >= m.backlog.Count) return;
            int from = m.digestedUntil;
            var slice = m.backlog.GetRange(from, m.backlog.Count - from);
            m.digestedUntil = m.backlog.Count;
            string raw = BuildFoldText(slice);
            if (string.IsNullOrWhiteSpace(raw)) return;

            if (client == null || !client.HasKey)
            {
                string local = raw.Replace("\n", " ");
                if (local.Length > 140) local = local.Substring(0, 140) + "…";
                m.dailyDigests.Add($"Day {prevDay}: {local}");
                return;
            }
            var target = m;
            client.GenerateText(
                "다음 하루치 대화를 2~3줄로 압축 요약하라. 핵심 사건·약속·감정만 간결하게, 인사말·군더더기 제외.",
                raw,
                s => target.dailyDigests.Add($"Day {prevDay}: {(string.IsNullOrWhiteSpace(s) ? "(요약 없음)" : s.Trim())}"),
                _ => { string l = raw.Replace("\n", " "); if (l.Length > 140) l = l.Substring(0, 140) + "…"; target.dailyDigests.Add($"Day {prevDay}: {l}"); },
                220);
        }

        string BuildFoldText(List<ChatMessage> msgs)
        {
            var sb = new StringBuilder(512);
            foreach (var m in msgs)
            {
                string who = m.role == ChatMessage.Role.Player ? "플레이어" : characterName;
                sb.Append(who).Append(": ").AppendLine(m.text);
            }
            return sb.ToString();
        }

        // ---- input routing (depends on flow) ----

        void OnChoice(int index)
        {
            if (busy || inScriptedAva) return;
            if (currentSuggestions == null || index < 0 || index >= currentSuggestions.Length) return;
            string choice = currentSuggestions[index];

            if (flow == Flow.Intro)
            {
                if (choice != ContinueLabel) Rec(ChatMessage.Role.Player, choice);
                AdvanceIntro();
                return;
            }
            SendPlayer(choice);
        }

        /// <summary>
        /// Space/Enter "advance" key. While the typewriter is running it fast-forwards;
        /// when a scripted line is fully shown with only the "계속 ▸" prompt, it advances.
        /// Does nothing for AI free-chat replies (the player must type or pick a suggestion).
        /// </summary>
        public void OnAdvanceKey()
        {
            if (busy || inScriptedAva) return;
            if (typewriter.IsTyping) { typewriter.Complete(); return; }   // 1차 클릭: 타자기 빨리감기
            // 지문 페이지를 다 봤으면 → 대사 페이지로 (ADV 표준).
            if (page == Page.Narration) { ui.SetAdvanceHint(false); ShowDialoguePage(); return; }
            if (flow == Flow.Intro && currentSuggestions.Length == 1 && currentSuggestions[0] == ContinueLabel)
            {
                if (AudioManager.Instance != null) AudioManager.Instance.PlayDialogueNext();
                OnChoice(0);
            }
        }

        void SendPlayer(string text)
        {
            if (busy || inScriptedAva) return;
            if (leaveVisible) { leaveVisible = false; ui.SetLeaveVisible(false); }  // 발화하면 '이동' 프롬프트 닫기
            if (audioFx != null) audioFx.PlaySubmit();
            if (AudioManager.Instance != null) AudioManager.Instance.PlayDialogueNext();
            if (typewriter.IsTyping) typewriter.Complete();

            if (flow == Flow.Intro)
            {
                Rec(ChatMessage.Role.Player, text);
                AdvanceIntro();
                return;
            }

            // 트라우마 단서 제시 감지: 플레이어가 이 인물의 triggerObject를 언급/제시하면 기억에 표시(고백 게이트의 필수 조건).
            if (mem != null && profile != null && profile.trauma != null
                && !mem.traumaTriggerSeen
                && !string.IsNullOrWhiteSpace(profile.trauma.triggerObject)
                && ContainsKeyword(text, profile.trauma.triggerObject.Trim()))
            {
                mem.traumaTriggerSeen = true;
                Debug.Log($"[트라우마] {characterName}: 단서 '{profile.trauma.triggerObject.Trim()}' 제시 인지 → 신뢰 충분 시 점진 고백 가능.");
            }

            // '''…''' 상황 전개 지침: 그 안의 내용을 '일어난 일'로 처리(세계관 위배 아니면) + 미션 통과는 '이 선언' 안에서만 판정.
            string directive = ExtractDirective(text);
            if (directive != null)
            {
                PassMissionByDeclaration(directive);   // (A) '''선언''' 안에 키워드+수행 표현 → 통과
                ctx.stageDirective = directive;        // 이번 턴 프롬프트에 주입
                Rec(ChatMessage.Role.Player, $"[전개] {directive}");
                lastPath = "상황 전개 지침 → API";
                RequestTurn();
                return;
            }

            // (B 경로는 NPC 응답을 받은 뒤 OnTurn에서 CheckMissionByReply로 판정한다 — 여기서 플레이어 입력은 검사하지 않는다.)
            // Layer 11: answer trivial/repetitive/hostile turns locally (no API, no budget).
            if (filter != null && filter.enabled)
            {
                var v = filter.Evaluate(text, trust, profile);
                if (v.outcome == LocalResponseFilter.Outcome.Banish)
                {
                    lastPath = "추방(banish) — API 호출 안 함";
                    Debug.Log("[VisualNovel] LocalFilter → BANISH (no API). 이유: 저신뢰 연속. useLocalFilter를 끄면 API로만 동작합니다.");
                    ShowLocalLine(v.reply);
                    StartCoroutine(CloseAfter(2.5f));
                    return;
                }
                if (v.outcome == LocalResponseFilter.Outcome.LocalReply)
                {
                    lastPath = $"로컬:{v.reason} — API 호출 안 함";
                    Debug.Log($"[VisualNovel] LocalFilter → 로컬 응답 (API 호출 안 함). 이유='{v.reason}', API턴 {filter.ApiTurnsUsed}/{filter.dailyTurnBudget}. " +
                              "이유가 'budget'이면 예산 소진(이제 인물 전환/재시작 시 리셋됨). 항상 API로 보내려면 useLocalFilter 끄기.");
                    ShowLocalLine(v.reply);
                    return;
                }
            }

            lastPath = $"API 호출 중… (trust {trust})";
            Debug.Log($"[VisualNovel] → API 호출 (trust {trust}, 입력='{text}').");
            Rec(ChatMessage.Role.Player, text);
            RequestTurn();
        }

        // ── 미션 통과: 두 경로만 인정 ──
        //  (A) '''…''' 선언  안에 '오늘 키워드 + 수행(완료) 표현'이 함께 있음 → 의도적 선언이므로 무조건 통과.
        //  (B) NPC 응답이 '오늘 목표 키워드' + '감사/도움 인정' 표현을 함께 담음 → 맥락상 해결됨(도움받음 ∩ 인지+감사) → 통과.
        //  (지나가듯 키워드만 언급되는 건 통과 안 됨 — A는 수행 표현이, B는 감사 표현이 같이 있어야 함.)

        // 수행/완료 표현(A 선언 판정용). '키워드를 ~수행/완료했다'처럼 쓰여야 통과.
        static readonly string[] DoneVerbs = { "했", "한다", "함", "끝", "완료", "수행", "마쳤", "마치", "해냈", "해결", "이뤘", "이루", "성공" };
        static bool HasDoneVerb(string t)
        {
            foreach (var v in DoneVerbs) if (t.Contains(v)) return true;
            return false;
        }

        // 키워드 매칭: 공백/조사에 강하게. 텍스트에서 공백 제거 후, 키워드를 공백으로 쪼갠 '모든 토큰'이 있으면 true.
        // 예) "바람 측정" → ["바람","측정"] → "덕분에 바람을 측정했어"(→"덕분에바람을측정했어")에 둘 다 있음 → true.
        static bool ContainsKeyword(string text, string keyword)
        {
            if (string.IsNullOrWhiteSpace(text) || string.IsNullOrWhiteSpace(keyword)) return false;
            string norm = text.Replace(" ", "");
            int n = 0;
            foreach (var raw in keyword.Split(' '))
            {
                var tok = raw.Trim();
                if (tok.Length == 0) continue;
                n++;
                if (!norm.Contains(tok)) return false;
            }
            return n > 0;
        }

        // 감사/도움 인정 표현(이게 있어야 '맥락상 해결'로 인정 — 지나가는 키워드 언급만으론 통과 안 됨).
        static readonly string[] ThanksMarkers = { "고마", "감사", "덕분", "덕에", "도와줘서", "도와주셔", "도와준", "도와줬" };
        static bool HasThanks(string t)
        {
            foreach (var m in ThanksMarkers) if (t.Contains(m)) return true;
            return false;
        }

        // 실제 통과 적용(중복 방지 + 보상 + 토스트 + 로그). 오늘 목표가 있어야 통과.
        void ApplyMissionPass(string reason)
        {
            if (session == null || profile == null) return;
            int d = session.day;
            if (session.IsDayGoalAchieved(profile.characterId, d)) return;
            var g = profile.EffectiveDayGoal(d);
            if (g == null) { Debug.Log($"[미션판정] {characterName} Day{d}: 오늘 목표 없음 → 통과 불가 ({reason})."); return; }
            session.MarkDayGoalAchieved(profile.characterId, d);
            int reward = g.trustReward > 0 ? g.trustReward : profile.goalTrustReward;
            trust = Mathf.Clamp(trust + reward, 0, 100);
            ctx.trust = trust;
            ui.SetTrust(trust);
            session.SetTrust(profile.characterId, trust);
            ctx.goalAchieved = true;   // 이번 턴부터 개방 모드로
            ui.ShowCenterToast($"미션 완료!  ({characterName})");
            Debug.Log($"[미션판정] {characterName} Day{d} 목표 통과! ({reason}) +{reward} → 신뢰 {trust}");
        }

        // (A) '''…''' 선언: 선언 안에 '키워드 + 수행(완료) 표현'이 함께 있으면 통과.
        void PassMissionByDeclaration(string directive)
        {
            if (session == null || profile == null) return;
            int d = session.day;
            if (session.IsDayGoalAchieved(profile.characterId, d)) return;
            var g = profile.EffectiveDayGoal(d);
            if (g == null || string.IsNullOrWhiteSpace(g.passKeyword))
            {
                Debug.Log($"[미션판정/선언] {characterName} Day{d}: passKeyword 없음 → 선언 통과 불가.");
                return;
            }
            string kw = g.passKeyword.Trim();
            bool kwHit = ContainsKeyword(directive, kw);
            bool doneHit = HasDoneVerb(directive ?? "");
            Debug.Log($"[미션판정/선언] {characterName} Day{d} | 키워드='{kw}' | 키워드매칭={kwHit} | 수행표현={doneHit} | 선언='{directive}'");
            if (kwHit && doneHit) ApplyMissionPass("'''선언'''(키워드+수행)");
        }

        // (B) NPC 응답에 '키워드 + 감사 표현'이 함께 있으면 통과.
        void CheckMissionByReply(NpcTurn turn)
        {
            if (session == null || profile == null || turn == null) return;
            int d = session.day;
            if (session.IsDayGoalAchieved(profile.characterId, d)) return;
            var g = profile.EffectiveDayGoal(d);
            if (g == null || string.IsNullOrWhiteSpace(g.passKeyword)) return;
            string reply = ((turn.reply ?? "") + " " + (turn.narration ?? "")).Trim();
            if (reply.Length == 0) return;
            string kw = g.passKeyword.Trim();
            bool kwHit = ContainsKeyword(reply, kw);
            bool thanksHit = HasThanks(reply);
            Debug.Log($"[미션판정/응답] {characterName} Day{d} | 키워드='{kw}' | 키워드매칭={kwHit} | 감사표현={thanksHit} | 응답='{reply}'");
            if (kwHit && thanksHit) ApplyMissionPass("응답에 키워드+감사");
        }

        // Show a locally-generated line (dummy/irritation/banish) with no network call.
        // 로컬 응답(추방/반복 등)은 지문 없는 순수 대사 → 대사 페이지로 출력. 턴 카운트엔 넣지 않는다.
        void ShowLocalLine(string reply)
        {
            busy = false;
            returnAfterDialogue = false;
            currentSuggestions = System.Array.Empty<string>();
            pendingDialogue = string.IsNullOrEmpty(reply) ? "…" : reply;
            ShowDialoguePage();
        }

        /// <summary>Hide the panel and notify listeners (so the selection screen can return).</summary>
        public void Close()
        {
            ui.SetLeaveVisible(false);
            if (journalUI != null) journalUI.Close();
            StopWaiting();
            ui.HideImage();
            // 신을 떠날 때 마지막 대사 잔재를 지운다(다음 진입/뒤 화면에 비치지 않게).
            if (typewriter != null && typewriter.IsTyping) typewriter.Complete();
            if (ui.DialogueText != null) ui.DialogueText.text = "";
            ui.ClearSuggestions();
            ui.SetAdvanceHint(false);
            page = Page.None;
            pendingDialogue = "";
            ui.SetVisible(false);
            OnClosed?.Invoke();
        }

        IEnumerator CloseAfter(float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
            Close();
        }

        // 응답 대기 연출: '. → .. → ... → .' 반복(시간이 흐르며 기다리는 느낌). '(생각 중)' 문구 대신.
        void StartWaiting()
        {
            StopWaiting();
            waitingAnim = StartCoroutine(WaitingDots());
        }

        void StopWaiting()
        {
            if (waitingAnim != null) { StopCoroutine(waitingAnim); waitingAnim = null; }
        }

        IEnumerator WaitingDots()
        {
            int n = 1;
            while (true)
            {
                if (ui != null && ui.DialogueText != null) ui.DialogueText.text = new string('.', n);
                n = n >= 3 ? 1 : n + 1;
                yield return new WaitForSecondsRealtime(0.45f);
            }
        }

        void RequestTurn()
        {
            busy = true;
            page = Page.None;
            ui.SetInputRowVisible(true);    // 입력칸은 항상 보이게 두고
            ui.SetInteractable(false);      // 대기 중엔 흐리게(비활성)만 — 위치가 사라지지 않음
            ui.SetNamePlateVisible(true);
            ui.SetName(characterName);
            ui.SetPortrait(portrait);
            ui.SetNarrationStyle(false);
            ui.ClearSuggestions();
            ui.SetAdvanceHint(false);
            StartWaiting();   // 응답 대기 — '. → .. → ...' 반복 애니메이션(몰입 유지)

            ctx.trust = trust;
            // 3계층 기억(요약 b + 노트 c) 주입. 최근 원문 a는 history로 전달.
            ctx.rollingSummary = mem != null ? mem.rollingSummary : "";
            ctx.memoryNotes = mem != null ? mem.notes : null;
            ctx.playerMemos = mem != null ? mem.playerMemos : null;
            ctx.playerName = playerName;   // 외부인 이름(있으면 NPC가 부름)
            ctx.activeVariant = profile != null ? profile.activeVariant : CharacterProfile.PersonaVariantKind.A;

            // 트라우마 점진 고백: '단서 제시 + 신뢰 충분'이면 이번 턴마다 공개 허용 단계를 1씩 올린다(최대 5 → 완전 해금에 최소 5턴).
            ctx.traumaTriggerPresented = mem != null && mem.traumaTriggerSeen;
            if (mem != null && profile != null && profile.trauma != null
                && ctx.traumaTriggerPresented && trust >= profile.trauma.confessionTier)
            {
                mem.traumaConfessStage = Mathf.Min(5, mem.traumaConfessStage + 1);
            }
            ctx.traumaStage = mem != null ? mem.traumaConfessStage : 0;
            // 세션이 있으면 일차/페이즈/수리/세계상태(사라진 인물 포함)+런타임 A/B+오늘 목표 달성여부를 최신으로 끌어온다.
            if (session != null)
            {
                ctx.day = session.day;
                ctx.phase = session.phase == GameSession.Phase.Night ? "밤" : "낮";
                ctx.repairPercent = session.repairPercent;
                ctx.worldContext = session.BuildWorldContext(profile != null ? profile.characterId : null);
                if (profile != null)
                {
                    ctx.activeVariant = session.VariantFor(profile.characterId);
                    ctx.goalAchieved = session.IsDayGoalAchieved(profile.characterId, session.day);
                }
            }
            if (protocolLayers != null || profile != null)
            {
                string volatileBlock = PromptBuilder.BuildVolatile(profile, ctx);
                // 검증용: 이번 턴 모델에 '갱신되어' 들어가는 상태 정보를 그대로 콘솔에 노출.
                if (showDebugOverlay)
                    Debug.Log($"[VN 주입 VOLATILE] (Day {currentDay}, 턴 {turnsUsedThisDay}/{DayBudget}, " +
                              $"히스토리 {history.Count}개)\n{volatileBlock}");
                client.SendTurn(PromptBuilder.BuildStable(protocolLayers, profile),
                                volatileBlock, history, OnTurn, OnError);
            }
            else
                client.SendTurn(BuildLegacyPrompt(), "", history, OnTurn, OnError);
        }

        void OnTurn(NpcTurn turn)
        {
            StopWaiting();   // 대기 점 애니메이션 정지(응답 도착)
            ctx.stageDirective = "";   // 상황 전개 지침은 한 턴만 적용
            trust = Mathf.Clamp(trust + turn.trustDelta, 0, 100);
            ctx.trust = trust;
            ui.SetTrust(trust);
            if (session != null && profile != null) session.SetTrust(profile.characterId, trust);

            // (B) 미션 통과 판정: NPC 응답에 '오늘 목표 키워드 + 감사/도움 인정'이 함께 있으면 맥락상 해결로 보고 통과.
            // 모델의 turn.goalAchieved(불리언)는 단순 동조에도 켜져 오판이 많아 통과 근거로 쓰지 않는다(대화 톤 참고용).
            CheckMissionByReply(turn);
            lastPath = $"API OK (Δ{turn.trustDelta}, EMO {turn.emotionPrimary}/{turn.emotionSecondary})";
            if (!string.IsNullOrEmpty(turn.emotionPrimary))
                Debug.Log($"[VisualNovel] EMO: {turn.emotionPrimary} / {turn.emotionSecondary}");

            // 자유 대화에선 지문(narration)을 쓰지 않는다 — 대사(reply)만 표시·기록(가볍고 맥락 깔끔).
            string dialogue = string.IsNullOrWhiteSpace(turn.reply) ? "…" : turn.reply.Trim();
            Rec(ChatMessage.Role.Npc, dialogue);
            MaybeSummarize();   // 최근 원문이 넘치면 오래된 것을 요약(b)/노트(c)로 접는다
            currentSuggestions = turn.suggestions ?? System.Array.Empty<string>();

            // 일차 대화 턴(목숨바)을 하나 소모. 우상단 게이지 갱신.
            // 복귀는 이제 '이번 일차 턴 소진'으로 트리거된다(과거 turnsUntilReturn=3 자동복귀는 폐기).
            // (turnsUntilReturn 필드는 호환용으로 남겨두되 사용하지 않음 — 밤 전환은 이후 단계.)
            freeTurns++;
            turnsUsedThisDay++;
            if (session != null) session.turnsUsedThisDay = turnsUsedThisDay;   // 세션에 기록 → 워프·재대화해도 그날 턴 유지
            ui.SetTurnGauge(currentDay, turnsUsedThisDay, DayBudget);
            returnAfterDialogue = turnsUsedThisDay >= DayBudget;
            if (returnAfterDialogue) nightPending = true;   // 예산 소진 → 닫힌 뒤 자동 밤(지목)으로

            // 지문 없이 바로 대사 페이지로.
            busy = false;
            pendingDialogue = dialogue;
            ShowDialoguePage();
        }

        // 지문 페이지(ADV): 이름표 없이, 연한 이탤릭으로 상황 서술. 입력창은 숨기고 클릭으로 대사 페이지로 진행.
        void ShowNarrationPage(string narration)
        {
            page = Page.Narration;
            ui.SetNamePlateVisible(false);
            ui.SetPortrait(null);            // 지문 → 초상화 없음
            ui.SetNarrationStyle(true);
            ui.SetInputRowVisible(true);
            ui.SetInteractable(false);   // 지문 표시 중엔 입력칸 보이되 흐리게
            ui.ClearSuggestions();
            typewriter.Play(narration, () => ui.SetAdvanceHint(true)); // 다 찍히면 '계속' 힌트
        }

        /// <summary>사라진(죽은) 인물의 장소: 대화 없이 그 장소 '배경' + 지문 한 줄만 보여준다.
        /// 인물 부재라 스탠딩·이름표·초상화 없음. 지문이 다 찍힌 뒤 holdAfter초 지나면 닫고(→ OnClosed)
        /// 호출측(Bootstrap)이 3D 탐색으로 넘긴다.</summary>
        public void ShowLocationNarration(CharacterProfile loc, string line, float holdAfter)
        {
            profile = loc;             // 배경 로드 기준
            standingShown = true;      // 이 연출에선 큰 스탠딩 등장 막기
            if (ui == null) return;
            ui.SetVisible(true);
            ui.SetBackground(loc != null ? loc.locationBackground : null);  // 그 장소 배경
            ui.SetStanding(null, false);     // 인물 없음 — 스탠딩 숨김
            ui.SetNamePlateVisible(false);   // 화자 없음
            ui.SetPortrait(null);
            ui.SetNarrationStyle(true);      // 연한 이탤릭 지문
            ui.SetInputRowVisible(false);
            ui.SetInteractable(false);
            ui.ClearSuggestions();
            ui.SetAdvanceHint(false);
            page = Page.Narration;
            typewriter.Play(line, () => StartCoroutine(CloseAfter(holdAfter)));  // 다 찍히면 holdAfter초 뒤 Close
        }

        /// <summary>짧은 매크로 대사 한 줄(LLM 안 씀): 화자 이름+초상 보이고 대사 타이핑 → holdAfter초 뒤 자동 닫힘.
        /// 에이바 재대화(2번째부터)용 — 인트로 대신 가벼운 한 마디.</summary>
        public void ShowMacroLine(CharacterProfile prof, string speakerName, Sprite portraitSprite, string line, float holdAfter)
        {
            profile = prof;
            standingShown = true;            // 큰 스탠딩 등장 막기(빠른 한 줄)
            if (ui == null) return;
            ui.SetVisible(true);
            ui.SetBackground(prof != null ? prof.locationBackground : null);
            ui.SetStanding(null, false);
            ui.SetNamePlateVisible(true);    // 화자 이름표 O
            ui.SetName(speakerName);
            ui.SetPortrait(portraitSprite);
            ui.SetNarrationStyle(false);     // 일반(흰색) 대사
            ui.SetInputRowVisible(false);
            ui.SetInteractable(false);
            ui.ClearSuggestions();
            ui.SetAdvanceHint(false);
            page = Page.Narration;           // 닫기 로직 재사용(holdAfter초 뒤 Close → Explore)
            typewriter.Play(line, () => StartCoroutine(CloseAfter(holdAfter)));
        }

        // ──────────────────────────────────────────────────────────────
        //  에이바 첫 대화: 선택형 스크립트 인트로(LLM 안 씀, SCENE2 대화양식)
        //  오프닝 → 3지선다 메뉴(다 들을 때까지 반복) → 클로징 → Close()→탐색.
        // ──────────────────────────────────────────────────────────────
        bool inScriptedAva = false;
        bool avaIntroSkip = false;   // 스킵 버튼/U → 인트로 끝까지 건너뜀

        public void PlayAvaIntro(CharacterProfile prof, Sprite firstMeetCG = null) => StartCoroutine(AvaIntroRoutine(prof, firstMeetCG));

        IEnumerator AvaIntroRoutine(CharacterProfile prof, Sprite firstMeetCG)
        {
            inScriptedAva = true;
            avaIntroSkip = false;
            System.Action skipH = () => avaIntroSkip = true;
            if (ui != null) { ui.OnSkipClicked += skipH; ui.SetSkipVisible(true); }   // SCENE2처럼 스킵 버튼
            profile = prof;
            characterName = (prof != null && !string.IsNullOrEmpty(prof.displayName)) ? prof.displayName : "에이바";
            portrait = prof != null ? prof.portrait : null;

            InputBlocker.Block();                                       // FPS 카메라·이동 정지(메뉴 클릭 가능)
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;

            if (ui != null)
            {
                ui.SetVisible(true);
                ui.SetBackground(prof != null ? prof.locationBackground : null);
                ui.SetNight(false);
                ui.SetSkipVisible(false);
                ui.SetLeaveVisible(false);
                ui.SetInputRowVisible(false);
                ui.ClearSuggestions();
                ui.SetInteractable(false);
                ui.SetNarrationStyle(false);
                if (prof != null && prof.standing != null) ui.SetStanding(prof.standing, true);   // 에이바 스탠딩 등장
            }

            // 첫 만남 POV(있으면) — 풀스크린 상황 이미지로 확 등장, 클릭하면 닫고 대화 시작.
            if (firstMeetCG != null && ui != null)
            {
                ui.ShowImage(firstMeetCG, 999f, 0.5f, true);
                yield return new WaitForSecondsRealtime(0.6f);   // 페이드인 + 최소 노출
                while (!(Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return)))
                    yield return null;
                ui.HideImage();
            }

            string A = characterName;   // 에이바
            string P = playerName;      // 탐정(플레이어)

            // 오프닝
            yield return AvaLine(A, "만나서 반갑습니다. 저는 이 섬의 관리인, 에이바라고 합니다.");
            yield return AvaLine(A, "궁금한 것이 있다면 언제든지 편히 물어봐 주십시오.");

            // 질문 메뉴 — 3개 다 들을 때까지 반복(들은 건 ✓ 표시)
            bool[] heard = new bool[3];
            string[] menu =
            {
                "당신의 정체는 뭐지?",
                "괴물 4명에 인간 1명이라니, 무슨 소리지?",
                "이 섬의 정체는 무엇인가?",
            };
            while (!(heard[0] && heard[1] && heard[2]) && !avaIntroSkip)
            {
                var opts = new string[3];
                for (int i = 0; i < 3; i++) opts[i] = (heard[i] ? "✓ " : "") + menu[i];
                int pick = -1;
                ui.ShowChoiceList("무엇이 궁금하십니까?", opts, idx => pick = idx);
                yield return new WaitUntil(() => pick >= 0 || avaIntroSkip);
                ui.HideChoiceList();
                if (avaIntroSkip) break;
                heard[pick] = true;

                if (pick == 0)
                {
                    yield return AvaLine(A, "앞서 말씀드렸듯, 저는 이 섬의 관리인입니다. 아쉽지만 그 외에는… 말씀드리고 싶어도, 말할 수가 없군요.");
                }
                else if (pick == 1)
                {
                    yield return AvaLine(A, "괴물. ……안 그래도 그것이, 탐정님이 이 섬에 오시게 된 이유입니다.");
                    yield return AvaLine(A, "이 섬엔 오래전부터 원인 모를 이유로 괴물이 나타납니다. 저는 관리인으로서, 그것들이 인간 세상에 나가지 못하도록 막아 왔지요.");
                    yield return AvaLine(A, "헌데 모종의 이유로, 지금 이 섬엔 인간 1명과 괴물 4명이 서로 정체를 숨긴 채 섞여 있습니다. 탐정님께선… 그 인간 한 사람을 찾아주시길 바랍니다.");
                    yield return AvaLine(P, "인간 1명에 괴물 4명? 터무니없는 이야기군.");
                    yield return AvaLine(A, "그럼에도 탐정님은 오시지 않았습니까. 스스로 아시는 거겠죠. 제 말이 진짜라는 걸.");
                }
                else
                {
                    yield return AvaLine(A, "이 섬의 이름은 가이아. 알 수 없는 이유로 매번 괴물이 나타나는 섬입니다.");
                    yield return AvaLine(P, "괴물이 나오는 섬이라고? 그런 곳이라면 진작 유명해졌을 텐데.");
                    yield return AvaLine(A, "유명해질 리가 없죠. 평소엔 짙은 안개에 가려 위치조차 특정할 수 없으니까요.");
                    yield return AvaLine(A, "허나 1년에 딱 두 번, 안개가 걷히는 때가 있습니다. 그 중 한 번이—");
                    yield return AvaLine(P, "내가 온 지금이라는 건가. ……나머지 한 번은?");
                    yield return AvaLine(A, "나흘 후입니다. 그러니 이 섬에서 나가실 수 있는 것도, 나흘 뒤뿐이지요.");
                }
            }

            // 클로징
            yield return AvaLine(P, "그래서, 괴물과 인간을 구별하는 방법은?");
            yield return AvaLine(A, "이야기가 빨라서 좋군요.");
            yield return AvaLine(A, "괴물들은 정체를 숨기려, 남의 기억을 빌려 그 사람을 연기하고 있습니다.");
            yield return AvaLine(A, "그리고 이건, 그들이 위장한 본래 인물들의 기록입니다.");
            yield return AvaLine(null, "몹시 낡은 일지. 여러 사람의 정보가 빼곡히 적혀 있다.");
            yield return AvaLine(A, "괴물은 남을 연기하나, 본디 열등한 존재라 그 연기엔 한계가 있어 기억에 모순이 생깁니다.");
            yield return AvaLine(P, "기억에 오류가 있는 자를 찾으면 된다는 건가.");
            yield return AvaLine(A, "네. 다만, 문제가 하나 있습니다.");
            yield return AvaLine(P, "문제라면?");
            yield return AvaLine(A, "어찌 된 영문인지… 지금은 인간 쪽도 기억에 혼란이 있는 듯하더군요. 그렇기에 어설피 기억에 모순이 있다고 괴물로 단정했다간, 진짜 인간을 지목할 수도 있습니다.");
            yield return AvaLine(P, "다른 괴물을 가려낼 방법은 없고?");
            yield return AvaLine(A, "아쉽게도 없습니다. 게다가 지금 다섯 모두 저를 경계하고 있어, 제가 직접 얻을 정보도 없는 형편이지요. 그래서 탐정님을 부른 겁니다.");
            yield return AvaLine(A, "나흘간 저들과 친분을 쌓고 대화하며, 인간을 찾아주십시오. 그리하면 나흘 뒤, 배로 탈출을 돕겠습니다.");
            yield return AvaLine(P, "구체적으로 뭘 하면 되지?");
            yield return AvaLine(A, "간단합니다. 매일 밤, 괴물로 의심되는 자를 제게 말씀해 주십시오. 그 뒤는 제가 처리하겠습니다.");
            yield return AvaLine(A, "아, 그리고. 저들에겐 망가진 배의 부품을 모아 섬을 나간다고 일러두었습니다. 다섯은 각자 잃은 기억의 단서를 찾아 섬을 자유로이 떠돌고 있지요. 굳이 정체를 들출 필요는 없습니다.");
            yield return AvaLine(A, "부디 인간을 찾아주시길 바랍니다.");
            yield return AvaLine(A, "행운을 빌겠습니다.");

            inScriptedAva = false;
            if (ui != null) { ui.OnSkipClicked -= skipH; ui.SetSkipVisible(false); ui.HideChoiceList(); ui.HideImage(); }
            InputBlocker.Unblock();
            Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
            Close();   // OnClosed → Bootstrap이 3D 탐색으로
        }

        // 한 줄 표시 + 클릭/Space로 다음. speaker가 비면 지문(이름표·초상 없음).
        IEnumerator AvaLine(string speaker, string text)
        {
            if (avaIntroSkip) yield break;   // 스킵 중 — 즉시 통과(끝까지 빨리감기)
            // ★대사 안 POV: 줄 맨 앞 [CG:id]=대사창 뒤에 풀 POV 띄움(다음 [CG:off]까지 유지), [CG:off]=내림.
            //   CGLayer가 대사창 아래·스탠딩 위에 렌더되므로 대사는 POV 위에 그대로 읽힌다.
            while (text.StartsWith("[CG:"))
            {
                int e = text.IndexOf(']');
                if (e < 0) break;
                string cgId = text.Substring(4, e - 4).Trim();
                text = text.Substring(e + 1).TrimStart();
                if (ui != null)
                {
                    if (cgId == "off") ui.HideImage();
                    else
                    {
                        var sp = gameConfig != null ? gameConfig.SituationImageById(cgId) : null;
                        if (sp != null) ui.ShowImage(sp, -1f, 0.4f, false);   // hold<0=다음 줄 가도 유지
                        else Debug.LogWarning($"[AvaIntro] POV id 없음: {cgId}");
                    }
                }
            }
            bool narration = string.IsNullOrEmpty(speaker);
            if (ui != null)
            {
                ui.SetLine(narration ? "" : speaker, text, narration);
                ui.SetPortrait(narration ? null : (speaker == playerName ? playerPortrait : portrait));
                ui.SetInteractable(false);
                ui.SetAdvanceHint(true);
            }
            if (AudioManager.Instance != null) AudioManager.Instance.PlayDialogueNext();
            yield return null;   // 직전 줄 넘긴 클릭이 이 줄을 바로 넘기지 않게 1프레임 건너뜀
            while (!(Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return)))
            {
                if (Input.GetKeyDown(KeyCode.U) || avaIntroSkip) { avaIntroSkip = true; break; }   // U=대화 끝내기(스킵)
                yield return null;
            }
            if (ui != null) ui.SetAdvanceHint(false);
        }

        // 대사 페이지(ADV): 이름표 O, 일반 흰색. 대사가 다 나오면 입력창/선택지 활성화(또는 턴 경과 시 복귀).
        void ShowDialoguePage()
        {
            page = Page.Dialogue;
            ui.SetNamePlateVisible(true);
            ui.SetName(characterName);
            ui.SetPortrait(portrait);
            RevealStanding();             // 첫 NPC 대사(자유대화)에 큰 스탠딩 등장(연출)
            ui.SetNarrationStyle(false);
            ui.SetAdvanceHint(false);
            ui.SetInputRowVisible(true);  // 입력칸은 보이되
            ui.SetInteractable(false);    // 대사 출력 중엔 흐리게(입력 차단)
            typewriter.Play(pendingDialogue, () =>
            {
                page = Page.None;
                if (returnAfterDialogue)
                {
                    ui.ClearSuggestions();
                    StartCoroutine(CloseAfter(returnDelaySeconds));
                    return;
                }
                // 캐릭터가 말을 마쳤다 → 이제 플레이어 입력/선택지 활성화.
                ui.SetInputRowVisible(true);
                ui.SetInteractable(true);
                ApplySuggestions();
                ui.FocusInput();
            });
        }

        void OnError(string message)
        {
            StopWaiting();   // 대기 점 애니메이션 정지(오류)
            ctx.stageDirective = "";
            busy = false;
            page = Page.None;
            ui.SetInputRowVisible(true);   // 실패해도 입력칸 복구 → 다시 시도 가능(막힘 방지)
            ui.SetInteractable(true);
            ui.FocusInput();
            // 플레이어한텐 HTTP 코드 노출 안 함(몰입). 429(무료 한도)면 잠시 후 재시도 안내, 그 외는 연결 끊김 안내.
            bool quota = !string.IsNullOrEmpty(message) && message.Contains("429");
            ui.DialogueText.text = quota
                ? "…(잠시 말이 막힌다. 잠깐 뒤 다시 말을 걸어보자.)"
                : "…(연결이 잠시 끊겼다. 다시 말을 걸어보자.)";
            string brief = message != null && message.Length > 70 ? message.Substring(0, 70) + "…" : message;
            lastPath = "ERROR: " + brief;
            Debug.LogError("[VisualNovel] Gemini error: " + message);
        }

        // F1 self-diagnosis overlay: shows which path each turn took + key/trust/budget state.
        void OnGUI()
        {
            if (!showDebugOverlay) return;
            const int w = 560, h = 156;
            var r = new Rect(12, 12, w, h);
            GUI.color = new Color(0f, 0f, 0f, 0.78f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = Color.white;
            string key = client != null && client.HasKey ? $"OK ({client.KeySource})" : "없음!";
            string model = client != null ? client.model : "?";
            int used = filter != null ? filter.ApiTurnsUsed : 0;
            int budget = filter != null ? filter.dailyTurnBudget : 0;
            string info =
                $"[VN Debug]  (F1로 끄기)\n" +
                $"model: {model}   key: {key}   filter: {(useLocalFilter ? "ON" : "OFF")}\n" +
                $"flow: {flow}   trust: {trust}/100   API턴: {used}/{budget}\n" +
                $"Day {currentDay}  턴(목숨바): {turnsUsedThisDay}/{DayBudget}   히스토리: {history.Count}개\n" +
                $"마지막 턴: {lastPath}";
            GUI.Label(new Rect(r.x + 10, r.y + 6, w - 20, h - 12), info);
        }

        // Legacy single-string persona prompt, kept for setups without a CharacterProfile.
        string BuildLegacyPrompt()
        {
            var sb = new StringBuilder(1024);
            sb.AppendLine("너는 안개 낀 섬을 무대로 한 심리 호러 게임 'Behind Your Words'의 등장인물이다.");
            sb.AppendLine("아래 페르소나에 완전히 빙의해 1인칭으로 연기하라. 너는 AI가 아니라 그 인물 자체다.");
            sb.AppendLine();
            sb.AppendLine("[페르소나 지침 (JSON)]");
            sb.AppendLine(personaJson);
            sb.AppendLine();
            sb.AppendLine($"[현재 신뢰도] {trust}/100");
            sb.AppendLine("- 신뢰도는 플레이어를 향한 너의 마음이다. 매 턴 플레이어의 말이 신뢰를 쌓는지(+) 깨는지(-) 판단해 trustDelta로 표현하라.");
            sb.AppendLine("- 보통 변화폭은 -15 ~ +15. 진심 어린 공감/도움은 크게 오르고, 위협·거짓·무례함은 크게 내려간다.");
            sb.AppendLine("- 신뢰도 0~25: 적대·경계(distrust_boundary 톤). 26~60: 평소(idle_normal 톤). 61~100: 의존·친밀(trust_reliant 톤).");
            sb.AppendLine("- 페르소나의 situation_dialogue_examples는 톤 참고용일 뿐, 그대로 복붙하지 말고 상황에 맞게 새로 말하라.");
            sb.AppendLine();
            sb.AppendLine("[출력 규칙]");
            sb.AppendLine("- 반드시 한국어로, 캐릭터의 말투를 살려서 답하라. 1~3문장 정도로 자연스럽게.");
            sb.AppendLine("- reply: 캐릭터가 지금 내뱉는 대사.");
            sb.AppendLine("- trustDelta: 이번 플레이어 발언에 따른 신뢰도 변화 정수.");
            sb.AppendLine("- suggestions: 플레이어가 다음에 할 수 있는 '좋은(신뢰를 쌓을 법한)' 대답 후보 3개. 플레이어 1인칭 시점, 각각 한 문장.");
            sb.AppendLine("- 절대 게임/AI/프롬프트를 언급하지 말고, 캐릭터 밖으로 빠져나오지 마라.");
            return sb.ToString();
        }

        // A baked-in default so the system works out of the box. Replace via the inspector
        // with any of the project's character guideline JSONs (소피아/엘레나/리암/미아/카이/에이바).
        const string DefaultPersonaSofia =
@"{
  ""metadata"": { ""character_id"": ""C01_SOFIA"", ""display_name"": ""소피아"" },
  ""identity"": {
    ""name"": ""소피아 마르티네즈 (Sofia Martinez)"",
    ""age_gender"": ""26F"",
    ""occupation"": ""전직 ER 수간호사"",
    ""physical"": ""162cm, 복숭아빛 피부, 주근깨, 초록 눈, 초록 포니테일, 간호사복"",
    ""features"": ""팔뚝의 주사자국, 라벤더 향수와 소독약 냄새, 유리 주사기, 저혈당 증세""
  },
  ""persona"": {
    ""core"": ""Calm & Fragile."",
    ""dynamic_speech"": ""유약할 땐 힘없는 반말, 패닉 땐 강박적 존댓말"",
    ""complex"": ""살려야 한다는 책임감과 피 공포증 사이의 괴리. 쓸모 있는 존재로 인정받고 싶어 함"",
    ""keywords"": [""피냄새_공포"", ""결벽증"", ""저혈당_발작"", ""약물의존""]
  },
  ""situation_dialogue_examples"": {
    ""idle_normal"": ""맥박... 아직 뛰네. 다행이다. 나랑 같이 있어줘. 혼자 있으면 내 심장 소리가 너무 크게 들려서 싫어."",
    ""trust_reliant"": ""너라면 안심이야. 조금만 더... 가까이 와도 돼. 이대로 조금만 있자."",
    ""distrust_boundary"": ""당신 호흡... 규칙적이지 않아. 거짓말할 때의 빈맥이야. 저리 가, 믿을 수 없어.""
  }
}";
    }
}
