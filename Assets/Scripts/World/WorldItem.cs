using UnityEngine;

public class WorldItem : MonoBehaviour, IInteractable
{
    public ItemData itemData;

    public void Interact(ItemManager playerItemManager)
    {
        if (itemData == null) return;

        bool added = playerItemManager.TryAddItem(itemData);
        if (added)
        {
            Debug.Log($"{itemData.itemName} È¹µæ!");
            Destroy(gameObject); // ¼º°øÇÏ¸é ¸Ê¿¡¼­ Á¦°Å
        }
    }
}
