using UnityEngine;

namespace VisualNovel
{
    /// <summary>ConsumableSpawner가 스폰한 소비 아이템(슬롯 인스턴스). 근접+F로 주우면 ItemManager에 추가되고
    /// 그 슬롯을 'collected'로 PlayerPrefs에 기록 → 다음 날/재방문에 다시 안 생긴다(리스폰 X).
    /// 팀 ConsumableItem 대신 이걸 붙여 '수집 기록'까지 처리한다.</summary>
    public class ConsumableSlotItem : MonoBehaviour, IInteractable
    {
        public ItemData itemData;
        public string collectedKey;

        public void Interact(ItemManager playerItemManager)
        {
            if (playerItemManager == null || itemData == null) return;
            if (playerItemManager.TryAddItem(itemData))
            {
                if (!string.IsNullOrEmpty(collectedKey)) { PlayerPrefs.SetInt(collectedKey, 1); PlayerPrefs.Save(); }
                Debug.Log($"[Consumable] {itemData.itemName} 획득 (slot {collectedKey})");
                Destroy(gameObject);
            }
        }
    }
}
