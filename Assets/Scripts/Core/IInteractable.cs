public interface IInteractable
{
    // ItemManager(플레이어)가 자신과 상호작용할 때 실행될 함수
    void Interact(ItemManager playerItemManager);
}