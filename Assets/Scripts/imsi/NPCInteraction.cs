using UnityEngine;

[System.Serializable]
public class PhaseDialogue
{
    public GamePhase phase;
    public DialogueData dialogue;
}

public class NPCInteraction : MonoBehaviour
{
    [Header("단계별 대화")]
    public PhaseDialogue[] phaseDialogues;

    [Header("대화 제한 초과 시 대체 대화")]
    public DialogueData fallbackDialogue;

    [Header("주최자 설정")]
    public bool isHost = false;
    public DialogueData hostReadyDialogue;    // 밤 전환 시 대화

    [Header("아이템 수령 NPC")]
    public bool isItemReceiver = false;
    public string[] requiredItemNames = new string[0]; // 날짜별 아이템 이름들 (ItemData.itemName과 일치)
    public DialogueData itemReceivedDialogue;

    [Header("상호작용 설정")]
    public float interactionRadius = 2.5f;
    public GameObject hintObject;

    private Transform player;
    private ItemManager playerItemManager;
    private bool playerInRange = false;

    private void Start()
    {
        Debug.Log("NPCInteraction Start 실행됨");
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            player = playerObj.transform;
            playerItemManager = playerObj.GetComponent<ItemManager>();
        }
        if (hintObject != null) hintObject.SetActive(false);
    }

    private void Update()
    {
        if (player == null) return;
        if (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueActive) return;

        float dist = Vector3.Distance(transform.position, player.position);
        bool inRange = dist <= interactionRadius;

        if (inRange != playerInRange)
        {
            playerInRange = inRange;
            if (hintObject != null) hintObject.SetActive(inRange);
        }
        if (playerInRange && Input.GetKeyDown(KeyCode.F) && !InputBlocker.IsBlocked)
        {
            Debug.Log("TriggerDialogue 실행!");
            TriggerDialogue();
        }
    }

    private void TriggerDialogue()
    {
        // 주최자 처리 - Investigating 단계일 때만 밤 전환
        if (isHost)
        {
            GamePhase phase = GameStateManager.Instance != null ? GameStateManager.Instance.CurrentPhase : GamePhase.Intro;
            if (phase == GamePhase.Investigating)
            {
                DialogueData d = hostReadyDialogue ?? GetDialogueForCurrentPhase();
                if (d != null)
                {
                    PlayDialogue(d, () => DayNightManager.Instance?.TryGoToNight());
                }
                else
                {
                    DayNightManager.Instance?.TryGoToNight();
                }
                return;
            }
            // 다른 단계에서는 일반 phaseDialogue 사용
        }

        // 아이템 수령 NPC
        // 아이템 수령 NPC
        if (isItemReceiver && playerItemManager != null)
        {
            bool alreadyDelivered = DayNightManager.Instance != null && DayNightManager.Instance.IsToday();
            if (!alreadyDelivered)
            {
                ItemType? foundItem = null;
                foreach (var name in requiredItemNames)
                {
                    // 문자열 이름 대신 ItemType으로 매핑해서 확인
                    if (System.Enum.TryParse<ItemType>(name, out var type))
                    {
                        bool hasItem = false;
                        switch (type)
                        {
                            case ItemType.EnginePart: hasItem = playerItemManager.hasEnginePart; break;
                            case ItemType.FuelTank: hasItem = playerItemManager.hasFuelTank; break;
                            case ItemType.CommEquipment: hasItem = playerItemManager.hasCommEquipment; break;
                            case ItemType.RouteMap: hasItem = playerItemManager.hasRouteMap; break;
                        }

                        if (hasItem)
                        {
                            foundItem = type;
                            break;
                        }
                    }
                }

                if (foundItem.HasValue)
                {
                    playerItemManager.RemoveItem(foundItem.Value);
                    DayNightManager.Instance?.OnItemDelivered(gameObject.name);
                    if (itemReceivedDialogue != null)
                    {
                        PlayDialogue(itemReceivedDialogue, null);
                        return;
                    }
                }
            }
        }


        // 일반 대화: 5회 제한
        if (DayNightManager.Instance != null && !DayNightManager.Instance.CanTalk())
        {
            if (fallbackDialogue != null) PlayDialogue(fallbackDialogue, null);
            return;
        }

        DialogueData dialogue = GetDialogueForCurrentPhase();
        if (dialogue == null) return;

        PlayDialogue(dialogue, () => DayNightManager.Instance?.OnTalkUsed());
    }

    private void PlayDialogue(DialogueData data, System.Action onEnd)
    {
        if (hintObject != null) hintObject.SetActive(false);
        DialogueManager.Instance?.StartDialogue(data, () =>
        {
            onEnd?.Invoke();
            if (playerInRange && hintObject != null) hintObject.SetActive(true);
        });
    }

    private DialogueData GetDialogueForCurrentPhase()
    {
        if (GameStateManager.Instance == null || phaseDialogues == null) return null;
        GamePhase current = GameStateManager.Instance.CurrentPhase;
        foreach (var pd in phaseDialogues)
            if (pd.phase == current) return pd.dialogue;
        return null;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, interactionRadius);
    }
}
