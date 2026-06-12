using UnityEngine;

// 임시 디버그용 - 나중에 삭제
// 6=EnginePart 7=FuelTank 8=CommEquipment 9=RouteMap 0=전체제거
public class DebugItemGiver : MonoBehaviour
{
    [Header("탈출 아이템 데이터 (순서: EnginePart/FuelTank/CommEquipment/RouteMap)")]
    public ItemData[] escapeItems; // 4개

    private ItemManager itemManager;

    private void Start()
    {
        itemManager = FindObjectOfType<ItemManager>();
    }

    private void Update()
    {
        if (itemManager == null) return;

        if (Input.GetKeyDown(KeyCode.Alpha6) && escapeItems.Length > 0)
        { itemManager.TryAddItem(escapeItems[0]); Debug.Log("[Debug] EnginePart 추가"); }

        if (Input.GetKeyDown(KeyCode.Alpha7) && escapeItems.Length > 1)
        { itemManager.TryAddItem(escapeItems[1]); Debug.Log("[Debug] FuelTank 추가"); }

        if (Input.GetKeyDown(KeyCode.Alpha8) && escapeItems.Length > 2)
        { itemManager.TryAddItem(escapeItems[2]); Debug.Log("[Debug] CommEquipment 추가"); }

        if (Input.GetKeyDown(KeyCode.Alpha9) && escapeItems.Length > 3)
        { itemManager.TryAddItem(escapeItems[3]); Debug.Log("[Debug] RouteMap 추가"); }

        if (Input.GetKeyDown(KeyCode.Alpha0))
        {
            // bool 기반 RemoveItem 호출
            itemManager.RemoveItem(ItemType.EnginePart);
            itemManager.RemoveItem(ItemType.FuelTank);
            itemManager.RemoveItem(ItemType.CommEquipment);
            itemManager.RemoveItem(ItemType.RouteMap);

            Debug.Log("[Debug] 탈출아이템 전체 제거");
        }
    }
}
