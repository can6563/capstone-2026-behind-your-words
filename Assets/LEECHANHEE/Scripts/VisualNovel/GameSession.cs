using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using VisualNovel.Data;

namespace VisualNovel
{
    /// <summary>
    /// Authoritative per-playthrough state — ONE instance per player, no statics, so multiple
    /// concurrent sessions never collide. Tracks day/phase/repair and, for every character,
    /// trust + alive/removed status. Removals ("사라진 인물") are processed HERE on the Unity
    /// side (never by the AI). Composes the dynamic world-context injected into every prompt so
    /// surviving NPCs know what day it is and who has disappeared.
    ///
    /// This also fixes the old "memory/trust reset on revisit" bug: trust now persists in the
    /// session, not in DialogueManager (which used to reset it every Configure()).
    /// </summary>
    public class GameSession : MonoBehaviour
    {
        public enum Phase { Day, Night }

        [Serializable]
        public class CharState
        {
            public string id;
            public string displayName;
            public int trust;
            public bool isAlive = true;
            public int removedDay = -1;   // 사라진 일차 (-1 = 생존)
            public string cause = "";     // 퇴장 사유(서술용)
            public bool goalAchieved = false; // (구) 전체 목표 1회 달성 여부 — 호환용
            // 런타임 배정된 페르소나(에셋 안 건드림). 정답(인간)=B, 나머지=A.
            public CharacterProfile.PersonaVariantKind assignedVariant = CharacterProfile.PersonaVariantKind.A;
            // 날짜별 목표를 달성한 일차 목록(예: [1,2] = 1·2일차 목표 완료).
            public List<int> daysGoalAchieved = new();
        }

        [Header("Progress")]
        public int day = 1;
        public Phase phase = Phase.Day;
        [Range(0, 100)] public int repairPercent = 0;
        [Tooltip("B(정답/인간)로 배정된 캐릭터 id. 게임 로직 전용 — 프롬프트엔 절대 안 들어간다. Day{humanDecideDay} 전엔 '미정'.")]
        public string humanCharacterId = "C04_MIA";
        [Tooltip("켜면 결정 시점에 생존 후보 중 무작위(가중)로 정답(인간=B)을 뽑는다. 끄면 위 humanCharacterId 고정(테스트, 죽었으면 추첨 대체).")]
        public bool randomizeHuman = false;
        [Tooltip("정답(인간=B)을 며칠차에 결정할지. 시작 즉시 결정하면 인간을 일찍 죽이는 불상사가 생겨 Day3로 늦춘다.")]
        public int humanDecideDay = 3;
        [Tooltip("마지막 날. 이 날 밤 = 클라이맥스 '누가 괴물?' 최종판정. 5명·매밤1명제거면 Day4에 딱 2명 생존.")]
        public int finalDay = 4;
        /// <summary>마지막 날(이 날 밤은 일반 처형 대신 클라이맥스 판정으로 분기).</summary>
        public bool IsFinalDay => day >= finalDay;
        /// <summary>정답(인간=B)이 이미 결정됐는가. Day{humanDecideDay} 진입 시 1회 true가 된다.</summary>
        public bool HumanDecided { get; private set; }

        GameConfig config;
        readonly Dictionary<string, CharState> states = new();
        readonly Dictionary<string, CharacterProfile> profiles = new();   // 인물 명단 블록(서로 아는 정보)용
        // 관리인(에이바 등 hideOnSelect) — 선택/지목 대상에서 제외한다. 명단 정보엔 남는다.
        readonly HashSet<string> hostIds = new();
        readonly List<string> removedOrder = new();
        // 인물별 3계층 대화 기억(재방문/다음 날에도 유지). 인물 전환·하루 넘김에도 살아 있다.
        readonly Dictionary<string, ConversationMemory> memories = new();
        // 밤에 사라진 인물이 남긴 물건(아이템 드랍).
        readonly List<string> inventory = new();
        public IReadOnlyList<string> Inventory => inventory;

        /// <summary>3D ItemManager의 인벤토리(배 부품 bool + 소비아이템 카운트)를 직렬화해 보관하는 스냅샷.
        /// DontDestroyOnLoad로 씬(워프)을 넘어가도 유지되고, Save/Load로 디스크에도 백업된다.
        /// ItemManager가 줍기/사용 때 SetItemSnapshot으로 갱신, 씬 로드 때 이 값으로 자기 상태를 복원한다.</summary>
        public string itemSnapshot = "";

        /// <summary>전역 메모장(인물 무관 자유 기록). DontDestroyOnLoad로 씬 넘어가도 유지 + Save/Load로 디스크 백업.</summary>
        public string playerNotepad = "";

        /// <summary>메모장 갱신 + 즉시 디스크 저장(앱 재시작에도 복원).</summary>
        public void SetNotepad(string text)
        {
            playerNotepad = text ?? "";
            PlayerPrefs.SetInt(SaveP + "exists", 1);
            PlayerPrefs.SetString(SaveP + "notepad", playerNotepad);
            PlayerPrefs.Save();
        }

        /// <summary>3D ItemManager가 호출: 인벤토리 스냅샷 갱신 + 즉시 디스크 백업(앱 재시작에도 복원).</summary>
        public void SetItemSnapshot(string snap)
        {
            itemSnapshot = snap ?? "";
            PlayerPrefs.SetInt(SaveP + "exists", 1);
            PlayerPrefs.SetString(SaveP + "items", itemSnapshot);
            PlayerPrefs.Save();
        }

        /// <summary>상태 변경(제거/일차 전환/수리) 시 UI 갱신용.</summary>
        public event Action OnChanged;

        public int RemovedCount => removedOrder.Count;
        public IReadOnlyList<string> RemovedOrder => removedOrder;

        public void Init(GameConfig cfg)
        {
            config = cfg;
            states.Clear();
            profiles.Clear();
            hostIds.Clear();
            removedOrder.Clear();
            memories.Clear();
            inventory.Clear();
            day = 1;
            phase = Phase.Day;
            conversationDoneDay = -1;
            turnsUsedThisDay = 0;
            HumanDecided = false;
            if (cfg == null) return;

            var ids = new List<string>();
            foreach (var e in cfg.roster)
            {
                var p = e?.profile;
                if (p == null || string.IsNullOrEmpty(p.characterId) || states.ContainsKey(p.characterId)) continue;
                states[p.characterId] = new CharState
                {
                    id = p.characterId,
                    displayName = p.displayName,
                    trust = p.startTrust
                };
                profiles[p.characterId] = p;

                // 관리인(hideOnSelect 또는 id에 AVA 포함)은 선택/지목/정답 후보에서 제외한다.
                bool isHost = e.hideOnSelect ||
                    (p.characterId != null && p.characterId.ToUpperInvariant().Contains("AVA"));
                if (isHost) hostIds.Add(p.characterId);
                else ids.Add(p.characterId);
            }

            // ⚠ 시작 시엔 정답(인간)을 결정하지 않는다 — 일찍 죽이는 불상사 방지. 전원 A로 발언.
            // Day1~2 일지 항목(surfaceDay 1·2)은 A==B(차이 없음)라 단서가 새지 않는다.
            // 진짜 갈림(A≠B)은 surfaceDay 3+ 항목 → Day{humanDecideDay} 진입 시 DecideHuman()에서 결정·반영.
            foreach (var kv in states)
                kv.Value.assignedVariant = CharacterProfile.PersonaVariantKind.A;
            Debug.Log($"[GameSession] 정답(인간) 미정 — Day {humanDecideDay}에 생존 후보 중 결정한다.");
        }

        /// <summary>정답(인간=B)을 결정한다. Day{humanDecideDay} 진입 시 AdvanceDay가 1회 호출.
        /// 생존한 후보(미아/엘레나/소피아) 중 가중치를 재정규화해 추첨한다. 리암·카이는 후보 아님.
        /// 고정 모드(randomizeHuman=false)면 humanCharacterId가 살아있을 때 그대로 쓰고, 죽었으면 추첨으로 대체.</summary>
        public void DecideHuman()
        {
            if (HumanDecided) return;

            // 생존한 '지목 가능' 인물(관리인 제외) = 추첨 풀 / 폴백 풀.
            var living = new List<string>();
            foreach (var kv in states)
                if (kv.Value.isAlive && !hostIds.Contains(kv.Key)) living.Add(kv.Key);
            if (living.Count == 0) { Debug.LogWarning("[GameSession] 인간 결정 불가 — 생존자가 없다."); return; }

            string chosen;
            if (randomizeHuman)
                chosen = PickWeightedHuman(living);   // 생존 후보 가중 재정규화. 후보 전멸 시 균등 폴백.
            else
                chosen = (IsAlive(humanCharacterId) && !hostIds.Contains(humanCharacterId))
                    ? humanCharacterId                // 고정 인간이 살아있으면 그대로
                    : PickWeightedHuman(living);      // 죽었으면 추첨으로 대체

            humanCharacterId = chosen;
            foreach (var kv in states)
                kv.Value.assignedVariant = (kv.Key == humanCharacterId)
                    ? CharacterProfile.PersonaVariantKind.B
                    : CharacterProfile.PersonaVariantKind.A;
            HumanDecided = true;
            Debug.Log($"[GameSession] (Day {day}) 정답(인간=B) 결정 = {humanCharacterId}. 나머지는 A.");
            OnChanged?.Invoke();
        }

        // 인간(정답) 후보와 가중치. 미아가 조금 높지만 거의 동등: 미아40 / 엘레나30 / 소피아30. 리암·카이는 인간이 되지 않는다.
        static readonly (string id, int weight)[] HumanWeights =
        {
            ("C04_MIA", 40), ("C02_ELENA", 30), ("C01_SOFIA", 30),
        };
        string PickWeightedHuman(List<string> roster)
        {
            int total = 0;
            foreach (var c in HumanWeights) if (roster.Contains(c.id)) total += c.weight;
            if (total <= 0) return roster[UnityEngine.Random.Range(0, roster.Count)];  // 후보가 하나도 없으면 균등 폴백
            int r = UnityEngine.Random.Range(0, total);
            foreach (var c in HumanWeights)
            {
                if (!roster.Contains(c.id)) continue;
                if (r < c.weight) return c.id;
                r -= c.weight;
            }
            return roster[0];
        }

        /// <summary>[개발자용] 현재 누가 인간(B)이고 누가 모방(A)인지 한눈에. 디버그 패널에만 쓴다(프롬프트엔 절대 안 들어감).</summary>
        public string DebugRosterString()
        {
            var sb = new StringBuilder();
            sb.AppendLine("◆ [DEV] 정체 (플레이어엔 안 보임)");
            if (!HumanDecided) sb.AppendLine($"(아직 미정 — Day {humanDecideDay}에 결정. 현재 전원 모방(A) 발언)");
            foreach (var kv in states)
            {
                var s = kv.Value;
                bool human = s.assignedVariant == CharacterProfile.PersonaVariantKind.B;
                string mark = human ? "★ 인간(B)" : "· 모방(A)";
                string alive = s.isAlive ? "" : "  (사라짐)";
                sb.AppendLine($"{mark}  {s.displayName}{alive}");
            }
            return sb.ToString().TrimEnd();
        }

        public CharState Get(string id)
            => (!string.IsNullOrEmpty(id) && states.TryGetValue(id, out var s)) ? s : null;

        public int GetTrust(string id, int fallback) => Get(id)?.trust ?? fallback;
        public void SetTrust(string id, int value) { var s = Get(id); if (s != null) s.trust = Mathf.Clamp(value, 0, 100); }
        public bool IsAlive(string id) { var s = Get(id); return s == null || s.isAlive; }

        /// <summary>런타임 배정된 페르소나(A/B). 일지 해석에 쓰인다. 없으면 A.</summary>
        public CharacterProfile.PersonaVariantKind VariantFor(string id)
            => Get(id)?.assignedVariant ?? CharacterProfile.PersonaVariantKind.A;

        /// <summary>인물별 대화 기억(없으면 생성). 재방문/다음 날에도 같은 객체가 유지된다(P1).</summary>
        public ConversationMemory GetMemory(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (!memories.TryGetValue(id, out var m)) { m = new ConversationMemory(); memories[id] = m; }
            return m;
        }

        public bool IsDayGoalAchieved(string id, int day) { var s = Get(id); return s != null && s.daysGoalAchieved.Contains(day); }
        public void MarkDayGoalAchieved(string id, int day) { var s = Get(id); if (s != null && !s.daysGoalAchieved.Contains(day)) s.daysGoalAchieved.Add(day); }

        /// <summary>(구) 밤 드랍용. 현재 미사용 — 아이템은 탐색씬 bool로 이전. 호환을 위해 남겨둠.</summary>
        public void AddItem(string item)
        {
            if (!string.IsNullOrWhiteSpace(item)) { inventory.Add(item.Trim()); OnChanged?.Invoke(); }
        }

        // ──────────── 탐색 아이템 (외부 3D 탐색씬에서 줍는다. 보유 여부 = 씬 간 공유 PlayerPrefs bool) ────────────
        // 죽음 드랍 폐기. 인물을 죽여도 그 '장소'에 가야만 얻는다(위치 기준). 아이템은 5명 중 2명 장소에만.
        public static string ItemKey(string charId) => "byw_item_" + charId;

        /// <summary>이 장소(인물)의 탐색 아이템을 획득했는가. 외부 씬이 PlayerPrefs로 기록한 값을 읽는다.</summary>
        public bool HasItem(string charId)
            => !string.IsNullOrEmpty(charId) && PlayerPrefs.GetInt(ItemKey(charId), 0) == 1;

        /// <summary>탐색 아이템 획득/회수 기록. 보통 외부 탐색씬이 호출하지만, 디버그·연동용으로 여기도 노출.</summary>
        public void SetItemCollected(string charId, bool got = true)
        {
            if (string.IsNullOrEmpty(charId)) return;
            PlayerPrefs.SetInt(ItemKey(charId), got ? 1 : 0);
            PlayerPrefs.Save();
            OnChanged?.Invoke();
        }

        /// <summary>이 게임에 배치된 탐색 아이템 목록(아이템이 있는 인물/장소만) + 획득 여부.</summary>
        public IEnumerable<(string id, string name, string desc, bool got)> ExploreItems()
        {
            foreach (var kv in profiles)
            {
                var p = kv.Value;
                if (p != null && !string.IsNullOrWhiteSpace(p.exploreItem))
                    yield return (kv.Key, p.exploreItem.Trim(), p.exploreItemDesc ?? "", HasItem(kv.Key));
            }
        }

        // ──────────── 배 부품 (인물별 shipPart, 5개. 단서와 별도 키. 한 번 주우면 영속 → 다음날 리스폰 X) ────────────
        public static string ShipKey(string charId) => "byw_ship_" + charId;

        public bool HasShipPart(string charId)
            => !string.IsNullOrEmpty(charId) && PlayerPrefs.GetInt(ShipKey(charId), 0) == 1;

        public void SetShipPartCollected(string charId, bool got = true)
        {
            if (string.IsNullOrEmpty(charId)) return;
            PlayerPrefs.SetInt(ShipKey(charId), got ? 1 : 0);
            PlayerPrefs.Save();
            OnChanged?.Invoke();
        }

        /// <summary>배 부품 목록(인물별 shipPart) + 획득 여부. 총 5개(인물 수).</summary>
        public IEnumerable<(string id, string name, bool got)> ShipPartItems()
        {
            foreach (var kv in profiles)
            {
                var p = kv.Value;
                if (p != null && !IsHost(kv.Key) && !string.IsNullOrWhiteSpace(p.shipPart))
                    yield return (kv.Key, p.shipPart.Trim(), HasShipPart(kv.Key));
            }
        }

        public int ShipPartTotal() { int n = 0; foreach (var _ in ShipPartItems()) n++; return n; }
        public int ShipPartCollected() { int n = 0; foreach (var s in ShipPartItems()) if (s.got) n++; return n; }

        /// <summary>인물별 트라우마 '단서' 목록(pastClueObject) + 획득 여부(HasItem).
        /// TraumaClueItem 줍기가 SetItemCollected(id)를 호출하므로 여기 got으로 반영된다.</summary>
        public IEnumerable<(string id, string name, string desc, bool got)> ClueItems()
        {
            foreach (var kv in profiles)
            {
                var p = kv.Value;
                if (p != null && !string.IsNullOrWhiteSpace(p.pastClueObject))
                    yield return (kv.Key, p.pastClueObject.Trim(), p.displayName + "의 단서", HasItem(kv.Key));
            }
        }

        /// <summary>배치된 탐색 아이템 총 개수(설계상 2개).</summary>
        public int TotalItemCount()
        {
            int n = 0;
            foreach (var _ in ExploreItems()) n++;
            return n;
        }

        /// <summary>획득한 탐색 아이템 개수.</summary>
        public int CollectedItemCount()
        {
            int n = 0;
            foreach (var it in ExploreItems()) if (it.got) n++;
            return n;
        }

        /// <summary>새 게임: 외부 탐색씬이 기록하는 아이템 bool + 스포너 수집기록 + 인벤토리 스냅샷을 모두 초기화.
        /// Init 이후(profiles 빌드 후) 호출. ⚠ 이걸 안 지우면 2회차에 소비품·배부품이 안 생성된다.</summary>
        public void ClearItems()
        {
            foreach (var id in profiles.Keys) { PlayerPrefs.DeleteKey(ItemKey(id)); PlayerPrefs.DeleteKey(ShipKey(id)); }
            ConsumableSpawner.ResetCollected();   // byw_consume_* 수집기록
            ShipPartSpawner.ResetAssignment();    // byw_shippart_*(배정+수집)
            itemSnapshot = "";                    // 인벤토리 스냅샷 비우기
            PlayerPrefs.DeleteKey(SaveP + "items");
            PlayerPrefs.Save();
        }

        // ──────────── 씬 왕복용 상태 저장/복원 (PlayerPrefs) ────────────
        // 1순위는 DontDestroyOnLoad 런타임 보존(기억까지 살아남음). 이건 별도 빌드/앱 재시작에도
        // 살아남는 '계약·백업': 일차·신뢰·생존·A/B·수리·아이템(별도 키). 3D 팀도 이 키를 읽을 수 있다.
        const string SaveP = "byw_save_";
        public static bool HasSaveFlag => PlayerPrefs.GetInt(SaveP + "exists", 0) == 1;

        /// <summary>현재 스칼라 상태를 PlayerPrefs에 저장(씬 떠나기 직전 호출).</summary>
        public void Save()
        {
            PlayerPrefs.SetInt(SaveP + "exists", 1);
            PlayerPrefs.SetInt(SaveP + "day", day);
            PlayerPrefs.SetInt(SaveP + "phase", phase == Phase.Night ? 1 : 0);
            PlayerPrefs.SetInt(SaveP + "repair", repairPercent);
            PlayerPrefs.SetString(SaveP + "items", itemSnapshot ?? "");   // 3D 인벤토리 스냅샷 백업
            PlayerPrefs.SetString(SaveP + "notepad", playerNotepad ?? "");   // 전역 메모장 백업
            PlayerPrefs.SetString(SaveP + "human", humanCharacterId ?? "");
            PlayerPrefs.SetInt(SaveP + "humanDecided", HumanDecided ? 1 : 0);
            PlayerPrefs.SetInt(SaveP + "convDone", conversationDoneDay);
            PlayerPrefs.SetString(SaveP + "removed", string.Join(",", removedOrder));
            foreach (var kv in states)
            {
                var s = kv.Value; string id = kv.Key;
                PlayerPrefs.SetInt(SaveP + "trust_" + id, s.trust);
                PlayerPrefs.SetInt(SaveP + "alive_" + id, s.isAlive ? 1 : 0);
                PlayerPrefs.SetInt(SaveP + "removedDay_" + id, s.removedDay);
                PlayerPrefs.SetInt(SaveP + "variant_" + id, s.assignedVariant == CharacterProfile.PersonaVariantKind.B ? 1 : 0);
                PlayerPrefs.SetString(SaveP + "goals_" + id, string.Join(",", s.daysGoalAchieved));
                PlayerPrefs.SetString(SaveP + "memo_" + id, string.Join("\n", GetMemory(id).playerMemos));  // 일지 메모 디스크 저장
            }
            PlayerPrefs.Save();
            Debug.Log($"[GameSession] 상태 저장(PlayerPrefs) — Day {day}, 인간 {(HumanDecided ? humanCharacterId : "미정")}.");
        }

        /// <summary>저장된 스칼라 상태를 현재 states 위에 덮어쓴다. 반드시 Init(cfg)로 로스터를 만든 뒤 호출.
        /// (런타임 세션이 그대로 살아있으면 부르지 않는다 — 그쪽이 기억까지 보존되니 우선.)</summary>
        public void Load()
        {
            if (!HasSaveFlag) return;
            day = PlayerPrefs.GetInt(SaveP + "day", day);
            phase = PlayerPrefs.GetInt(SaveP + "phase", 0) == 1 ? Phase.Night : Phase.Day;
            repairPercent = PlayerPrefs.GetInt(SaveP + "repair", repairPercent);
            itemSnapshot = PlayerPrefs.GetString(SaveP + "items", itemSnapshot ?? "");   // 3D 인벤토리 복원
            playerNotepad = PlayerPrefs.GetString(SaveP + "notepad", playerNotepad ?? "");   // 전역 메모장 복원
            humanCharacterId = PlayerPrefs.GetString(SaveP + "human", humanCharacterId);
            HumanDecided = PlayerPrefs.GetInt(SaveP + "humanDecided", 0) == 1;
            conversationDoneDay = PlayerPrefs.GetInt(SaveP + "convDone", -1);

            removedOrder.Clear();
            foreach (var id in PlayerPrefs.GetString(SaveP + "removed", "").Split(','))
                if (!string.IsNullOrEmpty(id)) removedOrder.Add(id);

            foreach (var kv in states)
            {
                var s = kv.Value; string id = kv.Key;
                s.trust = PlayerPrefs.GetInt(SaveP + "trust_" + id, s.trust);
                s.isAlive = PlayerPrefs.GetInt(SaveP + "alive_" + id, 1) == 1;
                s.removedDay = PlayerPrefs.GetInt(SaveP + "removedDay_" + id, -1);
                s.assignedVariant = PlayerPrefs.GetInt(SaveP + "variant_" + id, 0) == 1
                    ? CharacterProfile.PersonaVariantKind.B : CharacterProfile.PersonaVariantKind.A;
                s.daysGoalAchieved.Clear();
                foreach (var g in PlayerPrefs.GetString(SaveP + "goals_" + id, "").Split(','))
                    if (int.TryParse(g, out var gi)) s.daysGoalAchieved.Add(gi);
                // 일지 메모 디스크 복원
                var memo = GetMemory(id);
                memo.playerMemos.Clear();
                string msaved = PlayerPrefs.GetString(SaveP + "memo_" + id, "");
                if (!string.IsNullOrEmpty(msaved))
                    foreach (var m in msaved.Split('\n'))
                        if (!string.IsNullOrWhiteSpace(m)) memo.playerMemos.Add(m);
            }
            Debug.Log($"[GameSession] 상태 복원(PlayerPrefs) — Day {day}, 인간 {(HumanDecided ? humanCharacterId : "미정")}.");
        }

        /// <summary>저장 삭제(새 게임). 아이템 bool은 ClearItems가 따로 지운다.</summary>
        public void ClearSave()
        {
            PlayerPrefs.DeleteKey(SaveP + "exists");
            PlayerPrefs.Save();
        }

        /// <summary>씬 재로드 후 옛 UI 구독을 끊는다(현재 구독자 없지만 안전용).</summary>
        public void ClearChangeListeners() => OnChanged = null;

        public IEnumerable<CharState> Living()
        {
            foreach (var kv in states) if (kv.Value.isAlive) yield return kv.Value;
        }

        /// <summary>관리인(에이바)인지 — 선택/지목 대상에서 제외할 인물.</summary>
        public bool IsHost(string id) => !string.IsNullOrEmpty(id) && hostIds.Contains(id);

        /// <summary>밤에 '사라지게 할 사람'으로 지목 가능한 인물(생존자 중 관리인 제외).</summary>
        public IEnumerable<CharState> Nominatable()
        {
            foreach (var kv in states)
                if (kv.Value.isAlive && !hostIds.Contains(kv.Key)) yield return kv.Value;
        }

        /// <summary>인물을 게임에서 제거(처형/실종). 생존자 프롬프트·선택 화면에 반영된다.</summary>
        public void Remove(string id, string cause = "처형")
        {
            var s = Get(id);
            if (s == null || !s.isAlive) return;
            s.isAlive = false;
            s.removedDay = day;
            s.cause = string.IsNullOrEmpty(cause) ? "사라짐" : cause;
            removedOrder.Add(id);
            Debug.Log($"[GameSession] 제거: {s.displayName}({id}) — Day {day} ({s.cause}).");
            OnChanged?.Invoke();
        }

        /// <summary>그날 소모한 대화(API) 턴. DialogueManager가 씬 리로드(워프)마다 새로 생겨도
        /// 여기 보관돼 유지된다 — 장소 이동·F 재대화해도 그날 턴이 누적·이어진다. 새 날에만 0.</summary>
        public int turnsUsedThisDay = 0;

        public void AdvanceDay()
        {
            day++;
            phase = Phase.Day;
            turnsUsedThisDay = 0;   // 새 날 → 대화 턴 재장전
            // Day{humanDecideDay} 진입 시 정답(인간) 결정. 이때 생존 후보만 대상이라 일찍 죽인 인물은 자동 제외.
            if (!HumanDecided && day >= humanDecideDay) DecideHuman();
            Debug.Log($"[GameSession] 다음 날 → Day {day}.");
            OnChanged?.Invoke();
        }

        /// <summary>이 날(day)에 이미 '대화'를 한 번 끝냈는지. -1 = 아직. 하루 1회 대화 제한에 쓴다.</summary>
        public int conversationDoneDay = -1;
        /// <summary>오늘 대화를 끝냄(탐방 전환) → 같은 날 재대화 불가.</summary>
        public void EndDayConversation() { conversationDoneDay = day; OnChanged?.Invoke(); }
        /// <summary>오늘 아직 대화 가능한가(끝내지 않았는가).</summary>
        public bool CanConverse => conversationDoneDay != day;

        public void SetPhase(Phase p) { phase = p; OnChanged?.Invoke(); }
        public void SetRepair(int percent) { repairPercent = Mathf.Clamp(percent, 0, 100); OnChanged?.Invoke(); }

        /// <summary>매 턴 프롬프트에 주입되는 동적 세계 상태: 세계관 + 현재 일차/페이즈/수리 + 사라진 인물들 + 다른 사람들 정보.
        /// <paramref name="selfId"/>는 말하는 인물(자기 자신은 명단에서 제외).</summary>
        public string BuildWorldContext(string selfId = null)
        {
            var sb = new StringBuilder(768);
            if (config != null) sb.Append(config.BuildWorldContext());
            sb.AppendLine();
            sb.AppendLine("==================== 현재 진행 상황 ====================");
            sb.AppendLine($"- 지금: Day {day} / {(phase == Phase.Night ? "밤" : "낮")} / 배 수리 {repairPercent}%");
            if (config != null)
            {
                string timeline = config.DayProgress(day);
                if (!string.IsNullOrWhiteSpace(timeline))
                {
                    sb.AppendLine("- 지금까지의 진행(섬에서 벌어진 일):");
                    sb.Append(timeline);
                }
            }
            if (removedOrder.Count > 0)
            {
                sb.AppendLine("- 이미 사라진 사람들(생존자인 너는 이 사실을 알고 있다):");
                foreach (var id in removedOrder)
                {
                    var s = Get(id);
                    if (s != null) sb.AppendLine($"    · {s.displayName} — {s.removedDay}일차에 사라졌다.");
                }
                sb.AppendLine("  떠난 이를 자연스럽게 언급할 수 있다(상실감·불안·의심). 사라진 사람이 곁에 있는 것처럼 말하지 마라.");
            }
            AppendRosterKnowledge(sb, selfId);
            return sb.ToString();
        }

        // 살아있는 '다른' 인물들에 대해 이 인물이 아는 공개 정보(이름·성별·나이·직업·장소 자동 + 일자별 publicFacts).
        // → NPC가 다른 인물(예: 엘레나)을 지어내지 않고 사실대로 답한다.
        void AppendRosterKnowledge(StringBuilder sb, string selfId)
        {
            if (profiles.Count == 0) return;
            var lines = new List<string>();
            foreach (var kv in profiles)
            {
                if (kv.Key == selfId || !IsAlive(kv.Key)) continue;   // 자신·사라진 사람 제외
                var p = kv.Value;
                if (p == null) continue;

                var bits = new List<string>();
                var idn = p.identity;
                if (idn != null)
                {
                    if (!string.IsNullOrWhiteSpace(idn.ageGender)) bits.Add(idn.ageGender);
                    if (!string.IsNullOrWhiteSpace(idn.occupation)) bits.Add(idn.occupation);
                }
                if (!string.IsNullOrWhiteSpace(p.locationName)) bits.Add($"주로 {p.locationName}");
                string line = $"· {p.displayName}" + (bits.Count > 0 ? $" — {string.Join(" / ", bits)}" : "");

                if (p.publicFacts != null)
                    foreach (var f in p.publicFacts)
                        if (f != null && f.surfaceDay <= day && !string.IsNullOrWhiteSpace(f.fact))
                            line += $"\n      · {f.fact.Trim()}";
                lines.Add(line);
            }
            if (lines.Count == 0) return;

            sb.AppendLine();
            sb.AppendLine("==================== 섬의 다른 사람들 (네가 아는 정보) ====================");
            sb.AppendLine("아래는 네가 다른 사람들에 대해 아는 사실이다. 그들에 대해 묻거든 이 정보에 맞춰 답하라(특히 성별·직업을 헷갈리지 마라). " +
                          "여기 없는 세부는 지어내지 말고 '잘 모른다'고 하라.");
            foreach (var l in lines) sb.AppendLine(l);
        }
    }
}
