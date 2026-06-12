using UnityEngine;

// 💡 IInteractable을 달아줍니다!
public class ItemObject : MonoBehaviour, IInteractable
{
    public ItemData itemData;

    // 플레이어가 좌클릭하면 이 함수가 알아서 실행됩니다.
    public void Interact(ItemManager playerItemManager)
    {
        if (itemData != null)
        {
            // 플레이어 가방에 넣기 시도
            bool added = playerItemManager.TryAddItem(itemData);
            if (added) Destroy(gameObject); // 성공하면 맵에서 삭제
        }
    }
}