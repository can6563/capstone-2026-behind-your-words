using UnityEngine;

public class ConsumableItem : MonoBehaviour, IInteractable
{
    public ItemData itemData;

    public void Interact(ItemManager playerItemManager)
    {
        if (playerItemManager.TryAddItem(itemData))
        {
            Debug.Log($"{itemData.itemName} 사용 가능!");
            Destroy(gameObject);
        }
    }
}
