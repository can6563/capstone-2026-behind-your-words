using UnityEngine;

namespace VisualNovel
{
    /// <summary>3D NPC를 조준 + 좌클릭(CrosshairInteractor)하면 이 인물과 대화를 연다(내 대화 시스템).
    /// SceneArrivalWarp가 인물을 장소에 세울 때 characterId와 함께 붙인다.
    /// 저쪽 NPCInteraction은 SceneArrivalWarp가 꺼두므로 F/클릭 충돌 없음. NPC 콜라이더로 레이캐스트됨.</summary>
    public class NpcInteractable : MonoBehaviour, IInteractable
    {
        [Tooltip("이 NPC가 대표하는 인물ID (예 C04_MIA).")]
        public string characterId;

        // ItemManager 파라미터는 인터페이스 규격일 뿐 — 대화는 Bootstrap이 연다.
        public void Interact(ItemManager playerItemManager)
        {
            var bs = Object.FindObjectOfType<VisualNovelBootstrap>();
            if (bs != null) bs.TalkTo(characterId);
        }
    }
}
