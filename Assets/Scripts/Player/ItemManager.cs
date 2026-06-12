using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class ItemManager : MonoBehaviour
{
    [System.Serializable]
    public class UseItemSlot
    {
        public ItemType itemType;
        public ItemData itemData;
        public Image iconImage;
        public TMP_Text countText;
    }

    [Header("Use Item Slots (4개)")]
    public UseItemSlot[] useItemSlots;

    [Header("선택 아이템 UI")]
    public Image selectedItemDisplay;

    [Header("Inventory Settings")]
    public int maxItemCount = 5;

    [Header("Quest Item Slots (4개)")]
    public Image[] questSlotImages;
    public Color filledQuestColor = Color.white;
    public Color emptyQuestColor = new Color(1f, 1f, 1f, 0.2f);

    [Header("Controllers")]
    public ThrowController throwController;

    private Dictionary<ItemType, int> itemCounts = new Dictionary<ItemType, int>();
    private ItemType? selectedItemType = null;
    [HideInInspector] public Warehouse currentWarehouse = null;
    private PlayerMovement playerMovement;
    private PlayerHealth playerHealth;
    private bool isAiming = false;
    private Collider[] interactionColliders = new Collider[20];

    // 탈출 아이템 보유 여부를 bool로 관리
    public bool hasEnginePart = false;
    public bool hasFuelTank = false;
    public bool hasCommEquipment = false;
    public bool hasRouteMap = false;

    // ── 인벤토리 영속(디커플): 백업은 VN 측 ItemBackup 컴포넌트가 담당한다. ──
    // ItemManager는 GameSession을 모른다. 줍기/사용/제거 때 OnInventoryChanged 이벤트만 쏘고,
    // ItemBackup이 그걸 듣고 GameSession에 스냅샷을 저장/복원한다(씬 왕복·앱 재시작 유지).
    // ⚠ 이 이벤트 + Export/ImportSnapshot은 백업이 의존한다 — 팀 원본으로 덮어쓰면 ItemBackup이
    //    컴파일에러로 즉시 알려준다(조용한 데이터손실 방지).
    public event System.Action OnInventoryChanged;

    private void Start()
    {
        playerMovement = GetComponent<PlayerMovement>();
        playerHealth = GetComponent<PlayerHealth>();
        foreach (var slot in useItemSlots)
            itemCounts[slot.itemType] = 0;
        UpdateUI();
        // 복원(ImportSnapshot)은 ItemBackup이 ItemManager 초기화 다음 프레임에 호출한다.
    }

    /// <summary>현재 인벤토리(배 부품 bool + 소비아이템 카운트)를 한 줄 문자열로 직렬화.</summary>
    public string ExportSnapshot()
    {
        var sb = new StringBuilder();
        sb.Append(hasEnginePart ? '1' : '0').Append(hasFuelTank ? '1' : '0')
          .Append(hasCommEquipment ? '1' : '0').Append(hasRouteMap ? '1' : '0').Append('|');
        foreach (var kv in itemCounts)
            if (kv.Value > 0) sb.Append(kv.Key).Append('=').Append(kv.Value).Append(',');
        return sb.ToString();
    }

    /// <summary>직렬화 문자열로 인벤토리 복원.</summary>
    public void ImportSnapshot(string snap)
    {
        if (string.IsNullOrEmpty(snap)) return;
        var parts = snap.Split('|');
        if (parts[0].Length >= 4)
        {
            hasEnginePart    = parts[0][0] == '1';
            hasFuelTank      = parts[0][1] == '1';
            hasCommEquipment = parts[0][2] == '1';
            hasRouteMap      = parts[0][3] == '1';
        }
        var keys = new List<ItemType>(itemCounts.Keys);
        foreach (var k in keys) itemCounts[k] = 0;
        if (parts.Length > 1 && !string.IsNullOrEmpty(parts[1]))
            foreach (var entry in parts[1].Split(','))
            {
                if (string.IsNullOrEmpty(entry)) continue;
                var kvp = entry.Split('=');
                if (kvp.Length == 2 && System.Enum.TryParse<ItemType>(kvp[0], out var t) && int.TryParse(kvp[1], out var c))
                    itemCounts[t] = c;
            }
        if (selectedItemType == null)
        {
            var avail = GetAvailableItemTypes();
            if (avail.Count > 0) selectedItemType = avail[0];
        }
    }

    private void Update()
    {
        if (InputBlocker.IsBlocked) return;
        if (playerMovement != null && playerMovement.isSnared) return;
        if (playerHealth != null && playerHealth.IsDead) return;
        if (currentWarehouse != null && currentWarehouse.isBeingOperated)
        {
            if (Input.GetMouseButtonDown(1)) { currentWarehouse.StopOperation(); currentWarehouse = null; }
            return;
        }
        HandleInteraction();
        HandleAimAndThrow();
        HandleSelection();
        HandleDirectItemUse();
    }

    // 1·2·3·4 키 = 아이템 '선택(활성화)'. 실제 사용은 우클릭(힐=즉시, 던지기=조준 후 떼기).
    // 1=아드레날린 2=구급키트 3=섬광탄 4=소음탄.
    private void HandleDirectItemUse()
    {
        if (Input.GetKeyDown(KeyCode.Alpha1)) SelectByType(ItemType.Adrenaline);
        else if (Input.GetKeyDown(KeyCode.Alpha2)) SelectByType(ItemType.FirstAidKit);
        else if (Input.GetKeyDown(KeyCode.Alpha3)) SelectByType(ItemType.Flashbang);
        else if (Input.GetKeyDown(KeyCode.Alpha4)) SelectByType(ItemType.NoiseBomb);
    }

    /// <summary>번호 키로 그 아이템을 '선택'만 한다(보유 시). 사용은 우클릭에서.</summary>
    private void SelectByType(ItemType t)
    {
        if (GetCount(t) <= 0) return;     // 없으면 선택 안 됨
        selectedItemType = t;
        CancelAiming();
        UpdateUI();
    }

    /// <summary>HUD가 현재 선택 아이템을 강조 표시하려고 읽는다.</summary>
    public ItemType? SelectedItemType => selectedItemType;

    private void UseConsumableByType(ItemType t)
    {
        if (GetCount(t) <= 0) return;
        UseItemSlot slot = GetSlot(t);
        if (slot?.itemData == null) return;
        if (IsThrowable(t))
        {
            if (slot.itemData.throwablePrefab != null && throwController != null)
            {
                throwController.ThrowItem(slot.itemData.throwablePrefab);
                ConsumeItem(t);
            }
        }
        else if (ExecuteImmediateItem(slot.itemData))
        {
            ConsumeItem(t);
        }
    }

    private void HandleInteraction()
    {
        if (!Input.GetKeyDown(KeyCode.F)) return;
        int hitCount = Physics.OverlapSphereNonAlloc(transform.position, 3f, interactionColliders);
        IInteractable nearest = null;
        float nearestSqrDist = float.MaxValue;
        for (int i = 0; i < hitCount; i++)
        {
            IInteractable interactable = interactionColliders[i].GetComponent<IInteractable>();
            if (interactable != null)
            {
                float sqrDist = (interactionColliders[i].transform.position - transform.position).sqrMagnitude;
                if (sqrDist < nearestSqrDist) { nearestSqrDist = sqrDist; nearest = interactable; }
            }
        }
        nearest?.Interact(this);
    }

    private void HandleSelection()
    {
        if (Input.GetKeyDown(KeyCode.E)) CycleSelection(+1);
        else if (Input.GetKeyDown(KeyCode.Q)) CycleSelection(-1);
    }

    private void CycleSelection(int direction)
    {
        List<ItemType> available = GetAvailableItemTypes();
        if (available.Count <= 1) return;
        int current = selectedItemType.HasValue ? available.IndexOf(selectedItemType.Value) : 0;
        selectedItemType = available[(current + direction + available.Count) % available.Count];
        CancelAiming();
        UpdateUI();
    }

    private List<ItemType> GetAvailableItemTypes()
    {
        var result = new List<ItemType>();
        foreach (var slot in useItemSlots)
            if (GetCount(slot.itemType) > 0) result.Add(slot.itemType);
        return result;
    }

    private void HandleAimAndThrow()
    {
        if (!selectedItemType.HasValue) return;
        UseItemSlot currentSlot = GetSlot(selectedItemType.Value);
        if (currentSlot?.itemData == null) return;
        bool isThrowable = IsThrowable(selectedItemType.Value);

        if (isThrowable)
        {
            if (Input.GetMouseButton(1))
            {
                isAiming = true;
                if (playerMovement != null) playerMovement.isAiming = true;
                if (throwController != null) throwController.DrawTrajectory();
            }
            if (Input.GetMouseButtonUp(1) && isAiming)
            {
                if (currentSlot.itemData.throwablePrefab != null && throwController != null)
                {
                    throwController.ThrowItem(currentSlot.itemData.throwablePrefab);
                    ConsumeItem(selectedItemType.Value);
                }
            }
        }
        else
        {
            if (Input.GetMouseButtonUp(1))
            {
                bool consumed = ExecuteImmediateItem(currentSlot.itemData);
                if (consumed) ConsumeItem(selectedItemType.Value);
            }
        }
        if (!Input.GetMouseButton(1) && isAiming) CancelAiming();
    }

    private bool ExecuteImmediateItem(ItemData item)
    {
        switch (item.itemType)
        {
            case ItemType.Adrenaline:
                if (playerMovement == null) return false;
                playerMovement.ApplyAdrenaline(item.value > 0f ? item.value : 1.5f, item.duration > 0f ? item.duration : 5f);
                if (AudioManager.Instance != null) AudioManager.Instance.PlayGulp();
                return true;
            case ItemType.FirstAidKit:
                if (playerHealth == null) return false;
                playerHealth.Heal(item.value > 0f ? item.value : 25f);
                if (AudioManager.Instance != null) AudioManager.Instance.PlayGulp();
                return true;
            default:
                return false;
        }
    }

    private void ConsumeItem(ItemType type)
    {
        itemCounts[type]--;
        if (itemCounts[type] <= 0)
        {
            List<ItemType> available = GetAvailableItemTypes();
            selectedItemType = available.Count > 0 ? available[0] : (ItemType?)null;
        }
        CancelAiming();
        UpdateUI();
        OnInventoryChanged?.Invoke();   // 소비 후 저장
    }

    private void CancelAiming()
    {
        isAiming = false;
        if (playerMovement != null) playerMovement.isAiming = false;
        if (throwController != null) throwController.CancelAim();
    }

    public bool TryAddItem(ItemData itemData)
    {
        if (itemData == null) return false;

        // 탈출 아이템은 bool로 관리
        switch (itemData.itemType)
        {
            case ItemType.EnginePart: hasEnginePart = true; break;
            case ItemType.FuelTank: hasFuelTank = true; break;
            case ItemType.CommEquipment: hasCommEquipment = true; break;
            case ItemType.RouteMap: hasRouteMap = true; break;
            default:
                // 일반 아이템 처리
                if (GetTotalItemCount() >= maxItemCount)
                {
                    Debug.Log($"아이템 최대 {maxItemCount}개");
                    return false;
                }
                if (!itemCounts.ContainsKey(itemData.itemType)) itemCounts[itemData.itemType] = 0;
                itemCounts[itemData.itemType]++;
                if (!selectedItemType.HasValue) selectedItemType = itemData.itemType;
                break;
        }

        if (AudioManager.Instance != null) AudioManager.Instance.PlayItemPickup();   // 획득 SFX
        UpdateUI();
        OnInventoryChanged?.Invoke();   // 주운 즉시 GameSession에 저장(+백업)
        return true;
    }
    public void RemoveItem(ItemType itemType)
    {
        switch (itemType)
        {
            case ItemType.EnginePart: hasEnginePart = false; break;
            case ItemType.FuelTank: hasFuelTank = false; break;
            case ItemType.CommEquipment: hasCommEquipment = false; break;
            case ItemType.RouteMap: hasRouteMap = false; break;
        }
        UpdateUI();
        OnInventoryChanged?.Invoke();   // 전달/소모 후 저장
    }

    public bool HasAllEscapeItems()
    {
        return hasEnginePart && hasFuelTank && hasCommEquipment && hasRouteMap;
    }

    /// <summary>개발자: 소비 아이템 4종을 각 count개씩 지급(F11 디버그). 인게임과 동일 로직, 수량만 채움.</summary>
    public void DevGiveConsumables(int count)
    {
        foreach (var slot in useItemSlots)
            itemCounts[slot.itemType] = count;
        var avail = GetAvailableItemTypes();
        if (avail.Count > 0) selectedItemType = avail[0];
        UpdateUI();
        OnInventoryChanged?.Invoke();
    }

    /// <summary>탈출 부품 4종을 한 번에 보유 처리(벙커 미니게임 성공 보상 등). 백업 이벤트도 발생.</summary>
    public void GrantAllEscapeParts()
    {
        hasEnginePart = hasFuelTank = hasCommEquipment = hasRouteMap = true;
        UpdateUI();
        OnInventoryChanged?.Invoke();
    }

    /// <summary>이름(또는 ItemType 이름)으로 보유 여부 조회. SCENE3 DockingTrigger가 escapeItemName으로 쓴다.
    /// 배 부품 4종은 bool로, 소비 아이템은 카운트>0으로 판정. "All"이면 4부품 전부 보유.</summary>
    public bool HasItemByName(string itemName)
    {
        if (string.IsNullOrEmpty(itemName)) return true;
        switch (itemName.Trim())
        {
            case "All": case "ALL": return HasAllEscapeItems();
            case "EnginePart": case "Engine": case "엔진부품": return hasEnginePart;
            case "FuelTank": case "연료탱크": return hasFuelTank;
            case "CommEquipment": case "통신장비": return hasCommEquipment;
            case "RouteMap": case "항로지도": return hasRouteMap;
        }
        if (System.Enum.TryParse<ItemType>(itemName, out var t)) return GetCount(t) > 0;
        return false;
    }

    public void UpdateUI()
    {
        UpdateUseItemSlots();
        UpdateQuestUI();
    }

    private void UpdateUseItemSlots()
    {
        foreach (var slot in useItemSlots)
            if (slot.countText != null) slot.countText.text = GetCount(slot.itemType).ToString();

        if (selectedItemDisplay != null)
        {
            bool hasSelection = selectedItemType.HasValue;
            selectedItemDisplay.enabled = hasSelection;
            if (hasSelection)
            {
                UseItemSlot slot = GetSlot(selectedItemType.Value);
                if (slot?.iconImage != null)
                    selectedItemDisplay.sprite = slot.iconImage.sprite;
            }
        }
    }

    private void UpdateQuestUI()
    {
        if (questSlotImages == null) return;
        UpdateQuestSlot(0, hasEnginePart);
        UpdateQuestSlot(1, hasFuelTank);
        UpdateQuestSlot(2, hasCommEquipment);
        UpdateQuestSlot(3, hasRouteMap);
    }

    private void UpdateQuestSlot(int index, bool hasItem)
    {
        if (index >= questSlotImages.Length || questSlotImages[index] == null) return;
        Image slotImage = questSlotImages[index];

        if (hasItem)
        {
            slotImage.color = filledQuestColor;
            slotImage.enabled = true;
        }
        else
        {
            slotImage.enabled = true;
            slotImage.color = emptyQuestColor;
        }
    }

    private UseItemSlot GetSlot(ItemType type)
    {
        foreach (var slot in useItemSlots)
            if (slot.itemType == type) return slot;
        return null;
    }

    private int GetCount(ItemType type) => itemCounts.ContainsKey(type) ? itemCounts[type] : 0;
    /// <summary>소비템 HUD용 공개 개수 접근자.</summary>
    public int GetItemCount(ItemType type) => GetCount(type);
    private int GetTotalItemCount() { int t = 0; foreach (var c in itemCounts.Values) t += c; return t; }
    private bool IsThrowable(ItemType t) => t == ItemType.Flashbang || t == ItemType.NoiseBomb;
    private bool IsQuestItem(ItemType t) => t == ItemType.EnginePart || t == ItemType.FuelTank
                                         || t == ItemType.CommEquipment || t == ItemType.RouteMap;
}
