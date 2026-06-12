using System.Collections;
using UnityEngine;
using UnityEngine.AI;

public class BriefingOrchestrator : MonoBehaviour
{
    [System.Serializable]
    public class NPCSlot
    {
        public Transform npc;
        public Transform briefingPoint;
        public Transform investigatingPoint;
    }

    [Header("NPC 위치 설정")]
    public NPCSlot[] npcSlots;

    [Header("Investigation 시작 시 활성화할 UI들")]
    public GameObject[] uisToEnable;

    [Header("게임 설명 패널 (Space 누르면 사라짐)")]
    public GameObject tutorialPanel;

    private void Start()
    {
        if (GameStateManager.Instance != null)
            GameStateManager.Instance.OnPhaseChanged += OnPhaseChanged;

        // 이미 BeforeBriefing 이상이면 즉시 브리핑 위치로 이동
        if (GameStateManager.Instance != null)
        {
            GamePhase p = GameStateManager.Instance.CurrentPhase;
            if (p == GamePhase.BeforeBriefing) MoveNPCsToBriefing();
            else if (p == GamePhase.Investigating) MoveNPCsToInvestigating();
        }
    }

    private void OnDestroy()
    {
        if (GameStateManager.Instance != null)
            GameStateManager.Instance.OnPhaseChanged -= OnPhaseChanged;
    }

    private void OnPhaseChanged(GamePhase phase)
    {
        if (phase == GamePhase.BeforeBriefing)
            MoveNPCsToBriefing();
        else if (phase == GamePhase.Investigating)
            StartCoroutine(InvestigatingRoutine());
    }

    private void MoveNPCsToBriefing()
    {
        foreach (var slot in npcSlots)
        {
            if (slot.npc == null || slot.briefingPoint == null) continue;
            WarpNPC(slot.npc, slot.briefingPoint);
        }
    }

    // DayNightManager에서 낮 시작마다 직접 호출
    public void MoveNPCsToInvestigating()
    {
        foreach (var slot in npcSlots)
        {
            if (slot.npc == null || slot.npc.gameObject.activeInHierarchy == false) continue;
            if (slot.investigatingPoint == null) continue;
            WarpNPC(slot.npc, slot.investigatingPoint);
        }
    }

    private IEnumerator InvestigatingRoutine()
    {
        MoveNPCsToInvestigating();

        foreach (var ui in uisToEnable)
            if (ui != null) ui.SetActive(true);

        // 튜토리얼은 GameStartManager.InitGameplay 게이트(살아있는 흐름)가 담당 — 여기선 안 띄움(이중 방지).
        yield break;
    }

    private void WarpNPC(Transform npc, Transform target)
    {
        NavMeshAgent agent = npc.GetComponent<NavMeshAgent>();
        if (agent != null && agent.isActiveAndEnabled)
            agent.Warp(target.position);
        else
            npc.position = target.position;
        npc.rotation = target.rotation;
    }
}