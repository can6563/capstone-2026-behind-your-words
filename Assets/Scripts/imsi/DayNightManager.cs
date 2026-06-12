using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class DayNightManager : MonoBehaviour
{
    public static DayNightManager Instance { get; private set; }

    [Header("현재 상태")]
    public int currentDay = 1;
    public bool isNight = false;

    [Header("대화 제한")]
    public int maxTalksPerDay = 5;
    private int talksUsedToday = 0;

    [Header("연결")]
    public DayItemSpawner itemSpawner;
    public NightVoteUI nightVoteUI;
    public FinalEscapeUI finalEscapeUI;
    public CharacterSkillSystem characterSkillSystem;
    public BriefingOrchestrator briefingOrchestrator;

    [Header("밤 나레이션 대화 (날짜별, 검은화면에서 재생)")]
    public DialogueData[] nightNarrationDialogues; // 인덱스 0 = 1일차 밤

    [Header("4일차 탈출씬 대화")]
    public DialogueData escapeSceneDialogue;

    [Header("낮 시작 스폰포인트")]
    public Transform daySpawnPoint;
    public GameObject player;

    private HashSet<string> deadCharacters = new HashSet<string>();
    private bool itemDeliveredToday = false;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    private void Start() { StartDay(); }

    public void StartDay()
    {
        isNight = false;
        talksUsedToday = 0;
        itemDeliveredToday = false;
        Debug.Log($"[DayNight] {currentDay}일차 낮 시작 (생존자: {5 - deadCharacters.Count}명)");
        if (itemSpawner != null) itemSpawner.SpawnForDay(currentDay);
        if (briefingOrchestrator != null) briefingOrchestrator.MoveNPCsToInvestigating();
    }

    public bool CanTalk() => !isNight && talksUsedToday < maxTalksPerDay;
    public void OnTalkUsed() { talksUsedToday++; Debug.Log($"[DayNight] 대화 {talksUsedToday}/{maxTalksPerDay}"); }
    public bool IsToday() => itemDeliveredToday;

    public void OnItemDelivered(string toCharacterName)
    {
        if (itemDeliveredToday) return;
        itemDeliveredToday = true;
        Debug.Log($"[DayNight] {toCharacterName}에게 아이템 전달");
    }

    public void TryGoToNight()
    {
        if (isNight) return;

        

        int aliveCount = 5 - deadCharacters.Count;
        if (aliveCount <= 2)
        {
            StartCoroutine(EscapeSequence());
            return;
        }

        isNight = true;
        // 새 연출: 흑백 전환 + 상황 이미지 + '누굴 죽일 것인가' 선택지(NightVoteSequence). 없으면 옛 슬롯 패널로 폴백.
        var alive = GetAliveCharacters();
        if (NightVoteSequence.Instance != null)
            NightVoteSequence.Instance.Begin(alive, currentDay, idx =>
            {
                if (idx >= 0 && idx < alive.Count) OnVoteSelected(alive[idx]);
            });
        else if (nightVoteUI != null)
            nightVoteUI.Show(new List<string>(deadCharacters), OnVoteSelected);
    }



    private void OnVoteSelected(string characterName)
    {
        deadCharacters.Add(characterName);
        if (characterSkillSystem != null) characterSkillSystem.KillCharacter(characterName);
        StartCoroutine(NightRoutine());
    }

    private IEnumerator NightRoutine()
    {
        if (ScreenFader.Instance != null && ScreenFader.Instance.blackScreen != null)
            yield return ScreenFader.Instance.FadeIn();

        // 밤 나레이션 (검은 화면 + 미니 대화창)
        int narIdx = currentDay - 1;
        if (nightNarrationDialogues != null && narIdx >= 0 && narIdx < nightNarrationDialogues.Length
            && nightNarrationDialogues[narIdx] != null && DialogueManager.Instance != null)
        {
            bool done = false;
            DialogueManager.Instance.StartDialogue(nightNarrationDialogues[narIdx], () => done = true);
            yield return new WaitUntil(() => done);
        }

        currentDay++;
        DisableDeadNPCs();
        MovePlayerToSpawn();

        if (ScreenFader.Instance != null && ScreenFader.Instance.blackScreen != null)
            yield return ScreenFader.Instance.FadeOut();

        StartDay();
    }

    private IEnumerator EscapeSequence()
    {
        if (escapeSceneDialogue != null && DialogueManager.Instance != null)
        {
            bool done = false;
            DialogueManager.Instance.StartDialogue(escapeSceneDialogue, () => done = true);
            yield return new WaitUntil(() => done);
        }
        // Escaping 페이즈 전환은 외부에서 처리
        if (itemSpawner != null) itemSpawner.SpawnForDay(currentDay);
        Debug.Log("[DayNight] 탈출 아이템 스폰 - 배로 이동하세요");
    }

    public void TriggerFinalVote()
    {
        var alive = GetAliveCharacters();
        if (finalEscapeUI != null)
            finalEscapeUI.Show(alive, OnFinalSelected);
    }

    private void OnFinalSelected(string characterName)
    {
        Debug.Log($"[DayNight] 최종 선택: {characterName}");
        GameStateManager.Instance?.SetPhase(GamePhase.Escaping);
    }

    private void MovePlayerToSpawn()
    {
        if (player == null || daySpawnPoint == null) return;
        Rigidbody rb = player.GetComponent<Rigidbody>();
        if (rb != null) { rb.velocity = Vector3.zero; rb.position = daySpawnPoint.position; }
        player.transform.position = daySpawnPoint.position;
        player.transform.rotation = daySpawnPoint.rotation;
    }

    private void DisableDeadNPCs()
    {
        var npcs = FindObjectsOfType<NPCInteraction>();
        foreach (var npc in npcs)
            if (deadCharacters.Contains(npc.gameObject.name))
                npc.gameObject.SetActive(false);
    }

    public List<string> GetAliveCharacters()
    {
        var all = new List<string> { "Lucas", "Sofia", "Mia", "Liam", "Elena" };
        all.RemoveAll(n => deadCharacters.Contains(n));
        return all;
    }

    public bool IsDead(string name) => deadCharacters.Contains(name);
    public List<string> GetDeadCharacters() => new List<string>(deadCharacters);
}