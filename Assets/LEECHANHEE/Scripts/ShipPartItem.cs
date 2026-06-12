using UnityEngine;

namespace VisualNovel
{
    /// <summary>장소에 숨긴 '배 부품' 아이템(5개 중 하나, 인물별). 주우면 GameSession에 영속 기록.
    /// 이미 주운 부품은 다음 날/재방문으로 씬이 다시 로드돼도 Start에서 스스로 사라진다(리스폰 X).
    /// IInteractable이라 근접+F로 줍힌다(저쪽 ItemManager가 처리). 콜라이더 필요.</summary>
    [RequireComponent(typeof(Collider))]
    public class ShipPartItem : MonoBehaviour, IInteractable
    {
        [Tooltip("이 배 부품의 주인 인물ID (예 C01_SOFIA).")]
        public string characterId;
        [Tooltip("줍기 연출(선택).")]
        public GameObject pickupVfx;

        void Start()
        {
            var gs = Object.FindObjectOfType<GameSession>();
            if (gs != null && !string.IsNullOrEmpty(characterId) && gs.HasShipPart(characterId))
                Destroy(gameObject);   // 이미 주운 부품 → 다시 안 생김
        }

        public void Interact(ItemManager playerItemManager)
        {
            var gs = Object.FindObjectOfType<GameSession>();
            if (gs == null || string.IsNullOrEmpty(characterId)) return;
            gs.SetShipPartCollected(characterId, true);
            gs.Save();
            Debug.Log($"[ShipPart] {characterId} 배 부품 획득 ({gs.ShipPartCollected()}/{gs.ShipPartTotal()})");
            if (pickupVfx != null) Instantiate(pickupVfx, transform.position, Quaternion.identity);
            Destroy(gameObject);
        }
    }
}
