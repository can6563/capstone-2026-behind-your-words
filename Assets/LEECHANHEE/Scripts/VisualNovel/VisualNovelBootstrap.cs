using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using VisualNovel.Data;

namespace VisualNovel
{
    /// <summary>
    /// One-stop entry point. Add this single component to an empty GameObject,
    /// fill in the API key + character, and press Play. It creates the UI,
    /// the Gemini client and the dialogue manager at runtime and wires them up.
    /// </summary>
    [AddComponentMenu("Visual Novel/Visual Novel Dialogue System")]
    public class VisualNovelBootstrap : MonoBehaviour
    {
        [Header("Gemini (Google AI Studio)")]
        [Tooltip("Leave EMPTY to keep the key out of the scene — it is then read from " +
                 "env GEMINI_API_KEY or a gemini.key file (see resolveKeyFromEnvOrFile).")]
        public string apiKey = "";
        [Tooltip("When apiKey is empty, resolve it from env GEMINI_API_KEY / GEMINI_API_KEY_FILE / " +
                 "<project>/gemini.key / persistentDataPath/gemini.key.")]
        public bool resolveKeyFromEnvOrFile = true;
        public string model = "gemini-3.5-flash";
        [Tooltip("thinking level: low (cheap/fast) / high (deep) / empty. 2.5-flash는 자동으로 thinking off(빠름).")]
        public string thinkingLevel = "low";
        [Tooltip("우하단 모델 선택 버튼에 표시할 대화 모델 목록(2.5 Flash 이상). 클릭하면 순환 전환된다.")]
        public string[] dialogueModels = { "gemini-2.5-flash", "gemini-2.5-pro", "gemini-3.5-flash" };

        [Header("Cost savers")]
        [Tooltip("Cache the big stable prompt server-side, reuse each turn (~70% input cost cut). " +
                 "Needs a working key to verify; falls back to inline if unsupported.")]
        public bool useContextCaching = false;
        [Tooltip("Layer 11: answer trivial/repetitive/hostile turns locally with zero API cost.")]
        public bool useLocalFilter = true;

        [Header("Data-driven setup (preferred)")]
        [Tooltip("Game framing + character roster. If set, Play opens the character-selection panel " +
                 "instead of a single character, and feeds the shared world/goal context to every chat.")]
        public GameConfig gameConfig;
        [Tooltip("The 13-layer global protocol stack asset.")]
        public ProtocolLayerSet protocolLayers;
        [Tooltip("Structured character profile asset. Overrides the legacy fields below.")]
        public CharacterProfile profile;
        [Tooltip("Optional intro dialogue script (scripted lines first, then free AI chat).")]
        public DialogueScript script;

        [Header("Character (legacy fallback)")]
        public string characterName = "소피아";
        public Sprite portrait;
        [Range(0, 100)] public int startTrust = 35;
        [Tooltip("Drag one of the character JSON files here (overrides the text box below).")]
        public TextAsset personaFile;
        [Tooltip("Leave empty to use the baked-in default persona (소피아).")]
        [TextArea(4, 30)] public string personaJson = "";

        [Header("Controls")]
        [Tooltip("Key that opens/closes the dialogue panel.")]
        public Key toggleKey = Key.Tab;
        [Tooltip("Key that fast-forwards the typewriter / advances scripted intro lines.")]
        public Key advanceKey = Key.Space;
        [Tooltip("추천 답변(상단 선택지) 표시를 켜고 끄는 키. 입력칸에 타이핑 중일 땐 동작 안 함(글자 입력 우선).")]
        public Key suggestionsToggleKey = Key.L;
        [Tooltip("플레이어 일지(인물 정보)를 여닫는 키.")]
        public Key journalKey = Key.J;
        [Tooltip("소지품(인벤토리)을 여닫는 키.")]
        public Key inventoryKey = Key.I;
        [Tooltip("전역 메모장을 여닫는 키(인물 무관 자유 기록, 씬·재시작에도 저장).")]
        public Key memoKey = Key.M;
        [Tooltip("제한된 턴 안에서 다른 인물에게 가고 싶을 때: '다른 장소로 이동' 버튼을 띄우는 키. 클릭하면 작별 후 복귀.")]
        public Key leaveKey = Key.K;
        [Tooltip("밤으로 건너뛰는 키(수동 스킵). 대화 중이든 선택 화면이든 누르면 '밤 — 지목' 단계로 간다.")]
        public Key nightKey = Key.N;
        [Tooltip("대사창(화면 하단 대사 묶음)만 내렸다 올리는 토글 키. (U는 탐색씬 이동으로 옮김 → 기본 H). 입력칸 타이핑 중엔 무시.")]
        public Key hideDialogueKey = Key.H;
        [Tooltip("대화 끝내고 '3D 탐색씬'으로 이동하는 키(기본 U). 작별 후 외부 탐색씬 로드. 자유 왕복(하루 대화 소진 안 함). " +
                 "GameConfig.exploreSceneName 미연결이면 제자리 선택 화면으로 폴백.")]
        public Key exploreKey = Key.U;
        [Tooltip("대화 끝내기(탐방용) 키. 누르면 작별 후 '오늘 대화' 소진(같은 날 재대화 불가, 이동/밤만). 기본 F8.")]
        public Key endTalkKey = Key.F8;
        public bool openOnStart = false;
        [Tooltip("비우면 선택 화면. 인물 id(예 C06_AVA)를 넣으면 그 인물과 '바로 대화'(선택 화면 건너뜀) — SCENE1 에이바 인트로용.")]
        public string startCharacterId = "";
        [Tooltip("SCENE2용: 이 PlayerPrefs 키(예 byw_talk_target)에 담긴 인물 id로 도착 즉시 자동 대화. " +
                 "장소선택에서 고른 사람이 들어옴. startCharacterId가 비었을 때만 사용.")]
        public string startCharacterPrefKey = "";
        [Tooltip("3D 병합 장소 모드(SCENE1·SCENE2): 켜면 대화 닫을 때 로스터 안 띄우고 3D 자유 탐방으로 넘어감. " +
                 "장소선택/이동 패널에서 인물 고르면 그 장소(exploreSceneName=SCENE2)로 워프 로드. 끄면 순수 2D 단일씬.")]
        public bool selectLoadsExploreScene = false;

        [Header("정답(인간) 배정")]
        [Tooltip("켜면 시작 시 로스터에서 무작위로 1명을 정답(인간=B)으로 배정. 끄면 GameSession.humanCharacterId 고정(테스트).")]
        public bool randomizeHuman = false;

        [Header("Auto-return to roster (turn-based)")]
        [Tooltip("자유 대화가 이 횟수만큼 지나면(턴이 지나면) 자동으로 캐릭터 선택 화면으로 복귀. " +
                 "0이면 끔. ESC가 아니라 이 턴 수로 복귀가 트리거된다.")]
        public int turnsUntilReturn = 3;
        [Tooltip("마지막 대사를 보여준 뒤 선택 화면으로 돌아가기까지의 대기(초).")]
        public float returnDelaySeconds = 1.5f;

        [Header("Sound")]
        [Tooltip("Synthesized blip SFX + mute toggle (no audio files needed).")]
        public bool enableSound = true;
        [Range(0f, 1f)] public float soundVolume = 0.25f;

        DialogueManager manager;
        GameSession session;
        bool sessionPersisted;   // 탐색씬에서 런타임으로 복귀한 경우(기존 세션 재사용 → Init 생략)
        bool pendingExplore;     // U로 대화 떠나는 중 → 닫히면 탐색씬 로드
        bool openingMovePanel;   // K로 장소이동 로스터 여는 중 → 대화 닫히면 Explore 말고 로스터로
        GameConfig.RosterEntry currentEntry;   // 이 장소에서 대화 중/대화했던 인물(F로 재대화 대상)
        bool nightFromDialogue;  // 밤 지목을 대화 중에 열었는지(취소 시 대화로 복귀할지 판단)
        VisualNovelUI ui;
        CharacterSelectUI select;
        JournalUI journal;
        InventoryUI inventory;
        MemoUI memo;
        TypewriterEffect typewriter;
        DialogueAudio audioFx;

        // App-level UI state machine (only meaningful when a GameConfig drives the select screen).
        // ESC: Confirm→Select (cancel modal). Dialogue: ESC ignored — 복귀는 턴 경과로 자동.
        enum AppState { Select, Confirm, Dialogue, Explore }
        AppState state = AppState.Select;

        // 에이바 재대화: 1번째(또는 튜토리얼 직후) = 인트로, 2번째부터 = 랜덤 매크로 한 줄.
        // static이라 SCENE1↔SCENE2 재로드에도 유지(새 게임=세션 새로 만들 때 Awake에서 0으로 리셋).
        const string AvaId = "C06_AVA";
        static int s_avaTalkCount = 0;
        static readonly string[] AvaMacros =
        {
            "가이아 섬에 오신 걸 환영합니다, 탐정님.",
            "탐정님만 믿겠습니다.",
            "부디… 인간을 꼭 찾아주십시오.",
            "편안한 밤 되십시오.",
            "당신의 눈을 믿으세요, 탐정님.",
            "거짓을 가려내는 건 결국 사람의 몫입니다.",
        };

        void Awake()
        {
            ui = gameObject.AddComponent<VisualNovelUI>();
            var client = gameObject.AddComponent<GeminiClient>();
            typewriter = gameObject.AddComponent<TypewriterEffect>();
            manager = gameObject.AddComponent<DialogueManager>();
            // GameSession은 2D↔3D 씬 왕복에도 살아남아야 한다(기억·신뢰·A/B 보존). 전용 GO + DontDestroyOnLoad.
            // 탐색씬 다녀와 복귀하면 이미 떠 있는 세션을 재사용(상태·기억 그대로), 없으면 새로 만든다.
            session = FindFirstObjectByType<GameSession>();
            sessionPersisted = session != null;
            if (!sessionPersisted)
            {
                var sgo = new GameObject("GameSession (persistent)");
                session = sgo.AddComponent<GameSession>();
                s_avaTalkCount = 0;   // 새 게임(새 세션) → 에이바 대화 카운트 리셋(인트로부터)
            }
            journal = gameObject.AddComponent<JournalUI>();
            inventory = gameObject.AddComponent<InventoryUI>();
            memo = gameObject.AddComponent<MemoUI>();

            client.apiKey = apiKey;
            client.resolveKeyFromEnvOrFile = resolveKeyFromEnvOrFile;
            client.model = model;
            client.thinkingLevel = thinkingLevel;
            client.useContextCaching = useContextCaching;

            // 기존 자체 채팅 소리(DialogueAudio: 타이핑음 + PlaySubmit) 제거 — 이제 AudioManager의 PlayDialogueNext로 통일(중복 출력 방지).
            // (enableSound 토글은 남겨두되 DialogueAudio는 더 만들지 않는다.)

            manager.client = client;
            manager.session = session;
            manager.gameConfig = gameConfig;   // 상황 이미지(첫 대면 POV 등) 조회용
            manager.ui = ui;
            manager.journalUI = journal;
            manager.typewriter = typewriter;
            manager.useLocalFilter = useLocalFilter;
            manager.protocolLayers = protocolLayers;
            manager.profile = profile;
            manager.script = script;
            manager.characterName = characterName;
            manager.portrait = portrait;
            manager.startTrust = startTrust;
            manager.turnsUntilReturn = turnsUntilReturn;
            manager.returnDelaySeconds = returnDelaySeconds;
            if (personaFile != null && !string.IsNullOrWhiteSpace(personaFile.text)) manager.personaJson = personaFile.text;
            else if (!string.IsNullOrWhiteSpace(personaJson)) manager.personaJson = personaJson;

            ui.Build();
            journal.Build();
            journal.SetModelOptions(client, dialogueModels);   // 추억 탭에서 대화 모델 선택(+저장값 적용)
            inventory.Build();
            manager.Init();

            // With a GameConfig, Play opens the selection panel and routes picks here.
            if (gameConfig != null)
            {
                session.randomizeHuman = randomizeHuman;
                if (sessionPersisted)
                {
                    // 같은 실행 내 씬 왕복(2D↔3D) — 상태·기억 그대로(DontDestroyOnLoad). 옛 UI 구독만 정리.
                    session.ClearChangeListeners();
                }
                else
                {
                    // 콜드 스타트(에디터 Play / .exe 실행) = 새 게임. 합친 프로젝트에선 왕복이 DontDestroyOnLoad로
                    // 유지되므로, 메모리에 세션이 없다는 건 곧 '처음 시작'을 뜻한다 → 이전 PlayerPrefs 저장을 지우고 새로.
                    // (별도 빌드에서 '이어하기'가 필요하면 타이틀의 Continue 버튼이 session.Load()를 호출하면 된다.)
                    DontDestroyOnLoad(session.gameObject);
                    session.ClearSave();
                    session.Init(gameConfig);
                    session.ClearItems();
                }
                manager.playerName = gameConfig.playerName;
                manager.playerPortrait = gameConfig.playerPortrait;
                manager.introHandoffDirective = gameConfig.introHandoffDirective;
                manager.SetWorldContext(gameConfig.BuildWorldContext());
                select = gameObject.AddComponent<CharacterSelectUI>();
                select.session = session;
                select.gemini = client;
                select.dialogueUI = ui;
                select.Build(gameConfig);
                select.OnChosen += OnCharacterChosen;
                select.OnConfirmOpened += () => state = AppState.Confirm;
                select.OnConfirmCancelled += () => state = AppState.Select;
                // 밤 지목 취소 → 대화로 복귀(대사창 복원). 로스터로 안 감.
                select.OnNightCancelled += () =>
                {
                    if (nightFromDialogue && ui != null) ui.SetContentVisible(true);
                    nightFromDialogue = false;
                };
                // 밤 처형 완료 → 대화 닫고 다음 날 로스터로.
                select.OnNightExecuted += () =>
                {
                    nightFromDialogue = false;
                    if (state == AppState.Dialogue && ui.IsVisible) manager.Close();
                    state = AppState.Select;
                    if (select != null) select.Show();
                };
                manager.OnClosed += OnDialogueClosed;
            }
        }

        /// <summary>3D 가드용: 지금 대화 화면이 떠 있는가(InputBlocker로 3D 멈출 때 판단).</summary>
        public bool IsDialogueActive => state == AppState.Dialogue;

        /// <summary>3D 가드용(확장): 내 2D UI(대화·밤 지목·일지·소지품) 중 하나라도 떠 있나.
        /// 떠 있으면 3D 카메라/이동을 멈추고 커서를 푼다 — 2D 패널은 카메라 안 움직이게.
        /// 셋 다 닫혀(Explore) 있으면 false → 3D 자유 탐방.</summary>
        public bool IsModalActive =>
            (state == AppState.Dialogue && ui != null && ui.IsVisible)
            || (select != null && (select.IsVisible || select.IsNightOpen || select.IsConfirmOpen))
            || (journal != null && journal.IsOpen)
            || (inventory != null && inventory.IsOpen)
            || (memo != null && memo.IsOpen);

        void Start()
        {
            EnsureItemBackup();   // 이 씬의 플레이어(ItemManager)에 백업 컴포넌트 보장
            if (gameConfig != null)
            {
                // startCharacterId 지정 시(예 SCENE1=에이바) 선택 화면 건너뛰고 그 인물과 바로 대화.
                if (!string.IsNullOrEmpty(startCharacterId))
                {
                    var e = FindRosterEntry(startCharacterId);
                    // SCENE1 첫 진입: 에이바 대화 전에 튜토리얼(있으면) 먼저 띄우고 닫히면 대화 시작. 탐색복귀(sessionPersisted) 땐 생략.
                    if (e != null) { StartCoroutine(TutorialThenDialogue(e)); return; }   // 에이바 직행 — 워프 분기 안 탐
                }
                // SCENE2: 장소선택에서 고른 인물(pref)과 도착 즉시 자동 대화.
                if (!string.IsNullOrEmpty(startCharacterPrefKey))
                {
                    string pid = PlayerPrefs.GetString(startCharacterPrefKey, "");
                    var e = FindRosterEntry(pid);
                    if (e != null) { StartDialogueWith(e); return; }
                }
                state = AppState.Select; select.Show();
            }
            else if (openOnStart) manager.BeginConversation();
        }

        /// <summary>SCENE1 첫 진입: 에이바 대화 전에 팀원 PPT 슬라이드(TutorialManager: 이미지+화살표)를 띄우고,
        /// 닫으면(X) 대화 시작. 탐색 복귀(sessionPersisted)거나 패널/슬라이드 없으면 생략하고 바로 대화.</summary>
        IEnumerator TutorialThenDialogue(GameConfig.RosterEntry e)
        {
            if (!sessionPersisted)
            {
                var tm = Object.FindObjectOfType<TutorialManager>();
                if (tm != null && tm.slides != null && tm.slides.Length > 0)
                {
                    bool done = false;
                    System.Action h = null;
                    h = () => { done = true; tm.OnTutorialClosed -= h; };
                    tm.OnTutorialClosed += h;
                    // GameStartManager 인트로 페이드(검은화면)가 끝나길 잠깐 대기 — 튜토리얼이 검은화면/전환 뒤에 안 가리게
                    yield return new WaitForSecondsRealtime(1.2f);
                    tm.OpenTutorial();
                    yield return new WaitUntil(() => done);
                }
            }
            // 에이바면 카운트 분기(1번째=인트로, 2번째+=매크로), 아니면 일반 대화.
            if (e.profile != null && e.profile.characterId == AvaId) BeginAvaTalk(e);
            else StartDialogueWith(e);
        }

        /// <summary>에이바 대화: 1번째(인트로 포함) = 정식 인트로 대화, 2번째부터 = 랜덤 매크로 한 줄.</summary>
        void BeginAvaTalk(GameConfig.RosterEntry e)
        {
            if (e == null || e.profile == null) { StartDialogueWith(e); return; }
            s_avaTalkCount++;
            if (s_avaTalkCount <= 1)
            {
                // 처음 = 선택형 스크립트 인트로(LLM 아님). 끝나면 Close→OnDialogueClosed→탐색.
                currentEntry = e;
                if (select != null) select.Hide();
                state = AppState.Dialogue;
                if (AudioManager.Instance != null) AudioManager.Instance.PlayCharBGM(e.profile.characterId);
                Sprite firstCG = gameConfig != null ? gameConfig.SituationImageById("첫만남") : null;   // 첫 만남 POV(있으면)
                manager.PlayAvaIntro(e.profile, firstCG);
                return;
            }

            // 2번째부터: 랜덤 매크로 한 줄(LLM 안 씀). 이름+초상 보이고 ~2.2초 뒤 자동 닫힘 → 탐색 복귀.
            currentEntry = e;
            if (select != null) select.Hide();
            string nm = !string.IsNullOrEmpty(e.profile.displayName) ? e.profile.displayName : "에이바";
            string macro = AvaMacros[Random.Range(0, AvaMacros.Length)];
            state = AppState.Dialogue;
            manager.ShowMacroLine(e.profile, nm, e.profile.portrait, macro, 2.2f);
        }

        /// <summary>씬의 플레이어(ItemManager)에 ItemBackup이 없으면 붙인다 → 인벤토리 영속(디커플 백업).
        /// 수동으로 씬마다 컴포넌트 달 필요 없이 부트스트랩이 보장한다.</summary>
        static void EnsureItemBackup()
        {
            var im = Object.FindObjectOfType<ItemManager>();
            if (im != null && im.GetComponent<ItemBackup>() == null)
                im.gameObject.AddComponent<ItemBackup>();
        }

        GameConfig.RosterEntry FindRosterEntry(string id)
        {
            if (gameConfig == null || gameConfig.roster == null) return null;
            foreach (var e in gameConfig.roster)
                if (e != null && e.profile != null && e.profile.characterId == id) return e;
            return null;
        }

        void OnCharacterChosen(GameConfig.RosterEntry entry)
        {
            if (entry == null || entry.profile == null) return;

            // 허브 모드(SCENE1): 선택화면에서 인물 고름 = 그 장소로 워프(SCENE2 로드). 누구 만날지 PlayerPrefs로 넘김.
            // (OnCharacterChosen은 이제 선택화면 OnChosen에서만 옴 — 에이바 직행은 StartDialogueWith라 여기 안 옴.)
            if (selectLoadsExploreScene
                && gameConfig != null && !string.IsNullOrWhiteSpace(gameConfig.exploreSceneName)
                && Application.CanStreamedLevelBeLoaded(gameConfig.exploreSceneName))
            {
                if (session != null) session.Save();
                PlayerPrefs.SetString("byw_talk_target", entry.profile.characterId);
                PlayerPrefs.SetString("byw_spawn_loc", entry.profile.characterId);
                PlayerPrefs.Save();
                SceneManager.LoadScene(gameConfig.exploreSceneName);
                return;
            }

            StartDialogueWith(entry);
        }

        // 실제 대화 시작(워프 분기 없음). 에이바 직행/장소 미연결 폴백 둘 다 여기로.
        void StartDialogueWith(GameConfig.RosterEntry entry)
        {
            if (entry == null || entry.profile == null) return;
            currentEntry = entry;   // F로 재대화할 대상 기억
            if (select != null) select.Hide();

            // 사라진 인물의 장소: 대화 대신 '배경 + 지문 한 줄'만 보여주고, 2초 뒤 닫고 3D 탐색으로.
            if (selectLoadsExploreScene && session != null && !session.IsAlive(entry.profile.characterId))
            {
                state = AppState.Dialogue;   // 지문 보는 동안 가드가 3D 멈춤(2D 배경 연출). 닫히면 OnDialogueClosed→Explore.
                manager.ShowLocationNarration(entry.profile,
                    "수상할 정도로 인기척이 없는 장소. 무언가 익숙한 듯한 느낌이다.", 2f);
                return;
            }

            manager.SetWorldContext(gameConfig.BuildWorldContext());
            manager.Configure(entry.profile, entry.introScript);
            manager.BeginConversation();
            state = AppState.Dialogue;
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCharBGM(entry.profile.characterId);   // 인물별 대화 BGM
        }

        void OnDialogueClosed()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.StopCharBGM();   // 대화 끝 → 인물 BGM 정지
            // U로 대화를 떠나는 중이었다면 작별이 끝난 지금 탐색씬으로 이동.
            if (pendingExplore) { pendingExplore = false; GoToExploreScene(); return; }
            // K로 장소이동 로스터를 여는 중이었다면 Explore 대신 로스터를 띄운다.
            if (openingMovePanel)
            {
                openingMovePanel = false;
                state = AppState.Select;
                if (select != null) select.Show();
                return;
            }
            // 3D 병합 장소(SCENE1/2): 대화 닫으면 로스터 안 띄우고 3D 자유 탐방으로(아이템 수집).
            // 이동(K)·밤(N)은 별도 키로 따로. 가드가 IsModalActive=false 감지 → 3D 입력/카메라 복귀.
            if (selectLoadsExploreScene)
            {
                state = AppState.Explore;
                // 일차 턴 소진으로 닫힌 거면 밤 지목 오버레이는 여전히 자동으로(+ 에이바 앞 리스폰).
                if (select != null && manager.ConsumeNightPending()) { RespawnAtAvaForNight(); OpenNightOrClimax(); }
                return;
            }
            state = AppState.Select;
            if (select != null) select.Show();
            // 이번 일차 턴을 다 써서 닫혔다면 자동으로 '밤 — 지목' 단계로.
            if (select != null && manager.ConsumeNightPending()) OpenNightOrClimax();
        }

        /// <summary>현재 상태를 저장하고 외부 3D 탐색씬을 로드한다. 씬이 비었거나 빌드에 없으면
        /// 제자리에서 선택 화면으로 돌아가고 안내(합치기 전에도 안 깨진다).</summary>
        void GoToExploreScene()
        {
            if (session != null) session.Save();   // 디스크 백업(별도 빌드/재시작 대비). 런타임은 DontDestroyOnLoad로 보존.
            string scene = gameConfig != null ? gameConfig.exploreSceneName : null;
            if (!string.IsNullOrWhiteSpace(scene) && Application.CanStreamedLevelBeLoaded(scene))
            {
                SceneManager.LoadScene(scene);
                return;
            }
            // 폴백: 외부 씬 미연결 — 제자리에서 선택 화면으로.
            if (ui != null && ui.IsVisible) manager.Close();
            state = AppState.Select;
            if (select != null) select.Show();
            if (ui != null) ui.ToggleCenterToast(string.IsNullOrWhiteSpace(scene)
                ? "[탐색] 외부 3D 씬 미연결 — GameConfig.exploreSceneName 지정 필요"
                : $"[탐색] 씬 '{scene}' 이(가) Build Settings에 없음");
        }

        // 장소 이동 패널(K): 3D 병합 모드 통일 진입점. 대화 중이면 닫고, 탐방(Explore) 중이면 바로 로스터를 띄운다.
        // 로스터에서 인물 고르면 OnCharacterChosen 워프 분기로 그 장소(SCENE2) 로드. 이미 떠 있으면 닫아 토글.
        void OpenLocationMovePanel()
        {
            if (select == null) return;
            if (select.IsVisible) { select.Hide(); state = AppState.Explore; return; }   // 토글로 닫기
            if (state == AppState.Dialogue && ui != null && ui.IsVisible)
            {
                openingMovePanel = true;   // 닫힌 뒤 OnDialogueClosed가 Explore 말고 로스터를 띄우게.
                manager.Close();
                return;
            }
            state = AppState.Select;
            select.Show();
        }

        // 밤으로 전환(N키): 대화를 닫지 않고 '장소 위 오버레이'로 밤 지목을 띄운다(일지처럼).
        // 취소하면 대화로 복귀, 실제 처형해야 다음 날 로스터로 간다.
        void GoToNight()
        {
            if (gameConfig == null || select == null) return;
            if (AudioManager.Instance != null) AudioManager.Instance.OnEnterNight();   // 밤 BGM
            nightFromDialogue = (state == AppState.Dialogue && ui.IsVisible);
            if (nightFromDialogue) ui.SetContentVisible(false);  // 대화 장소는 그대로 두고 대사창만 숨김
            RespawnAtAvaForNight();    // 밤이 오면 3D 플레이어를 에이바(Host) 앞으로 자동 리스폰
            OpenNightOrClimax();   // 독립 캔버스(102) 반투명 오버레이 — 로스터/시작화면 안 뜸
        }

        // 밤 진입 시 3D 플레이어를 에이바 앞으로(앞에서만 리스폰). 3D 병합 씬에만 SceneArrivalWarp가 있다.
        void RespawnAtAvaForNight()
        {
            var warp = FindObjectOfType<SceneArrivalWarp>();
            if (warp != null) warp.RespawnAtNight();
        }

        /// <summary>밤 진입 분기: 마지막 날(Day{finalDay})이면 일반 지목 대신 클라이맥스 '누가 괴물?' 최종판정으로,
        /// 그 전이면 평소대로 밤 지목 모달. 모든 밤 트리거(턴소진 자동·N키)가 이걸 거친다.</summary>
        void OpenNightOrClimax()
        {
            if (select == null) return;
            if (session != null && session.IsFinalDay) select.StartFinalClimax();   // 마지막 날 = 클라이맥스
            else select.OpenNightModal();
        }

        // Single ESC entry point. Confirm modal cancels; dialogue ignores ESC (턴 경과로 복귀).
        void HandleEscape()
        {
            // 밤 지목 오버레이가 떠 있으면 ESC는 그것만 취소(대화로 복귀).
            if (select != null && select.IsNightOpen) { select.CancelNight(); return; }
            // 메모장/소지품/일지가 열려 있으면 ESC는 그 창만 닫는다(다른 동작 차단).
            if (memo != null && memo.IsOpen) { memo.Close(); return; }
            if (inventory != null && inventory.IsOpen) { inventory.Close(); return; }
            if (journal != null && journal.IsOpen) { journal.Close(); return; }

            // Legacy single-character mode (no select screen): ESC just closes the panel.
            if (gameConfig == null) { if (ui.IsVisible) manager.Close(); return; }

            switch (state)
            {
                case AppState.Dialogue:                 // 요구사항 2: 대화 중 복귀는 ESC가 아니라
                    break;                              // '턴 경과'(DialogueManager.turnsUntilReturn)로
                                                        // 자동 처리한다. 여기서 ESC는 무시.
                case AppState.Confirm:                  // "go to X?" open → cancel it
                    select.CancelConfirm();             // → OnConfirmCancelled (state = Select)
                    break;
                case AppState.Select:                   // 3D 병합: 장소이동 로스터 취소 → 탐방 복귀. 순수 2D: 최상위라 무동작.
                    if (selectLoadsExploreScene && select != null) { select.Hide(); state = AppState.Explore; }
                    break;
            }
        }

        void Update()
        {
            var kb = Keyboard.current;
            // 전역 메모장이 열려 있으면 다른 게임 단축키는 전부 무시(타이핑 보호). 닫기는 ESC 또는 M(입력칸 밖).
            if (memo != null && memo.IsOpen)
            {
                if (kb != null && kb[Key.Escape].wasPressedThisFrame) memo.Close();
                else if (kb != null && kb[memoKey].wasPressedThisFrame && !memo.IsInputFocused) memo.Close();
                return;
            }
            if (kb != null && kb[Key.F1].wasPressedThisFrame) manager.ToggleDebug();
            // [개발자] F8 — 핵심 배 부품 위치만 일자별로(어디서든). Day마다 어느 장소에 무슨 부품. ✓=수집됨.
            if (kb != null && kb[Key.F8].wasPressedThisFrame && ui != null)
            {
                var rep = new System.Text.StringBuilder("[DEV 핵심 배 부품 위치]  (✓=수집)\n");
                for (int d = 1; d <= 4; d++)
                    rep.Append($"Day{d}:  {ShipPartSpawner.ShipForDay(d)}\n");
                ui.ToggleCenterToast(rep.ToString());
            }
            // [개발자 전용] F9 — 토글: 누가 인간(B)/모방(A)인지 중앙 패널로 켜고/끈다(다시 누르면 사라짐).
            if (kb != null && kb[Key.F9].wasPressedThisFrame && session != null && ui != null)
                ui.ToggleCenterToast(session.DebugRosterString());
            // [개발자 전용] F10 — 토글: 마지막날 클라이맥스 점프 패널을 켜고/끈다(다시 누르면 닫힘).
            if (kb != null && kb[Key.F10].wasPressedThisFrame && select != null)
                select.ToggleDevClimax();
            // [개발자 전용] F7 — 탐색 아이템 획득 시뮬레이트(외부 3D 탐색씬 미연결 동안 테스트용).
            // 하나라도 미획득이면 전부 획득 처리, 전부 획득이면 전부 초기화(토글).
            if (kb != null && kb[Key.F7].wasPressedThisFrame && session != null)
            {
                bool anyMissing = false;
                foreach (var it in session.ExploreItems()) if (!it.got) { anyMissing = true; break; }
                foreach (var it in session.ExploreItems()) session.SetItemCollected(it.id, anyMissing);
                if (ui != null) ui.ToggleCenterToast(anyMissing ? "[DEV] 탐색 아이템 전부 획득" : "[DEV] 탐색 아이템 초기화");
            }
            // 대사창(하단 대사 묶음)만 토글 — 버튼 외 전용 키. 입력칸 타이핑 중엔 무시.
            if (kb != null && kb[hideDialogueKey].wasPressedThisFrame && ui != null && ui.IsVisible && !ui.IsInputFocused)
                ui.ToggleDialogueChrome();
            // (endTalkKey=F8은 개발자 아이템현황 키와 충돌 + U로 대체 가능 → 핸들러 비활성. 대화 종료는 U.)
            // 대화 끝내고 '3D 탐색씬'으로 이동(U) — 대화 중이면 작별 후 씬 로드, 선택 화면이면 바로. 자유 왕복(하루 대화 소진 X).
            if (kb != null && kb[exploreKey].wasPressedThisFrame && !ui.IsInputFocused
                && (journal == null || !journal.IsOpen) && (inventory == null || !inventory.IsOpen))
            {
                if (selectLoadsExploreScene)
                {
                    // 3D 병합 장소(SCENE1/2): U → 대화 끝내고 '3D 자유 탐방'으로(로스터/씬로드 X).
                    // 닫히면 OnDialogueClosed가 state=Explore로 → 가드가 3D 입력 풀어줌.
                    if (state == AppState.Dialogue && ui.IsVisible)
                    {
                        if (!manager.LeaveForExploration()) manager.Close();
                    }
                }
                else if (state == AppState.Dialogue && ui.IsVisible)
                {
                    if (manager.LeaveForExploration()) pendingExplore = true;  // 자유대화: 작별 후 전환
                    else GoToExploreScene();                                   // 인트로/대기 중: 바로 전환
                }
                else GoToExploreScene();
            }
            // (재대화는 키가 아니라 'NPC 조준 + 좌클릭'으로 — CrosshairInteractor→NpcInteractable→TalkTo)
            // 추천 답변 토글(L). 입력칸 타이핑 중이면 글자 입력이 우선이라 동작 안 함.
            if (kb != null && kb[suggestionsToggleKey].wasPressedThisFrame && ui.IsVisible && !ui.IsInputFocused
                && (journal == null || !journal.IsInputFocused))
                manager.ToggleSuggestions();
            // 일지(J) 토글 — 대화 패널이 떠 있고 (대사창/메모) 타이핑 중이 아닐 때.
            if (kb != null && kb[journalKey].wasPressedThisFrame && ui.IsVisible && !ui.IsInputFocused
                && (inventory == null || !inventory.IsOpen)
                && (journal == null || !journal.IsInputFocused))
                manager.ToggleJournal();
            // 소지품(I) 토글 — 대화/선택 어디서든(타이핑 중·일지 열림 제외).
            if (kb != null && kb[inventoryKey].wasPressedThisFrame && !ui.IsInputFocused
                && (journal == null || !journal.IsOpen))
                inventory.Toggle(session);
            // 전역 메모장(M) 토글 — 어디서든. 메모/일지 입력칸 타이핑 중엔 'm' 글자 입력 우선이라 토글 안 함(닫기는 ESC/버튼).
            if (kb != null && kb[memoKey].wasPressedThisFrame && !ui.IsInputFocused
                && (memo == null || !memo.IsInputFocused)
                && (journal == null || !journal.IsInputFocused))
                memo.Toggle(session);
            // '장소 이동'(K) — 통일된 단일 진입점.
            //  · 3D 병합 모드(SCENE1/2): 대화 중이든 자유 탐방(Explore) 중이든 K로 장소이동 로스터를 띄운다.
            //  · 순수 2D 모드: 기존 '다른 장소로 이동' 버튼 토글(작별 후 복귀).
            if (kb != null && kb[leaveKey].wasPressedThisFrame && !ui.IsInputFocused
                && (journal == null || !journal.IsOpen) && (inventory == null || !inventory.IsOpen))
            {
                if (selectLoadsExploreScene) OpenLocationMovePanel();
                else if (ui.IsVisible) manager.ToggleLeavePrompt();
            }
            // 밤으로 스킵(N) — 대화/선택 어디서든. 입력칸 타이핑 중엔 무시.
            if (kb != null && kb[nightKey].wasPressedThisFrame && gameConfig != null && !ui.IsInputFocused
                && (journal == null || !journal.IsOpen) && (inventory == null || !inventory.IsOpen))
                GoToNight();
            if (kb != null && kb[toggleKey].wasPressedThisFrame) Toggle();
            // Esc is routed through the FSM: closes the journal, cancels the confirm modal, or leaves the
            // dialogue back to the roster — never both, never a toggle that can soft-lock.
            if (kb != null && kb[Key.Escape].wasPressedThisFrame) HandleEscape();

            // 일지/소지품이 열려 있으면 밑 대화로 클릭/스페이스가 새지 않도록 막는다.
            bool journalOpen = (journal != null && journal.IsOpen) || (inventory != null && inventory.IsOpen);

            // Space (or the configured key) advances scripted lines / fast-forwards the typewriter,
            // but only when the player isn't typing in the input field.
            if (ui.IsVisible && !journalOpen && kb != null && kb[advanceKey].wasPressedThisFrame && !ui.IsInputFocused)
                manager.OnAdvanceKey();

            // (진행 클릭은 '대사 패널'에서만 — VisualNovelUI.OnDialogueClick → OnAdvanceKey로 처리.
            //  빈 공간/일지 위 클릭으론 절대 진행되지 않게 전역 마우스 클릭 진행은 제거함.)
        }

        void Toggle()
        {
            // In selection mode the panel drives character entry; ignore the toggle key.
            if (gameConfig != null) return;
            if (ui.IsVisible) ui.SetVisible(false);
            else manager.BeginConversation();
        }

        /// <summary>3D NPC를 조준+좌클릭했을 때(NpcInteractable) 호출 — 그 인물과 대화 시작/재개.
        /// 탐방(Explore) 중일 때만(대화 중엔 가드가 입력을 막아 호출 안 됨). 같은 날이면 짧은 재인사로 이어감.</summary>
        public void TalkTo(string characterId)
        {
            if (state != AppState.Explore) return;
            var e = FindRosterEntry(characterId);
            if (e == null) e = currentEntry;
            if (e == null) return;
            // 에이바 재대화: 인트로 한 번만, 그 다음부턴 랜덤 매크로. 다른 인물은 일반 대화.
            if (e.profile != null && e.profile.characterId == AvaId) BeginAvaTalk(e);
            else StartDialogueWith(e);
        }

        /// <summary>Call from other game code (e.g. when the player interacts with an NPC).</summary>
        public void Open() => manager.BeginConversation();
        public void Close() => manager.Close();
    }
}
