using UnityEngine;
using UnityEngine.EventSystems;

// Adrenaline, Medical kit, Noisebomb, FlashBang 오브젝트 각각에 붙이는 스크립트
public class ItemSlotHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Header("이 슬롯의 아이템 정보")]
    public ItemData itemData;

    [Header("툴팁 패널")]
    public ItemTooltip tooltip;

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (tooltip == null || itemData == null) return;
        tooltip.Show(itemData.itemIcon, itemData.itemName + "\n" + itemData.description);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (tooltip != null) tooltip.Hide();
    }
}