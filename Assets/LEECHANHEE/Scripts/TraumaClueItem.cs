using UnityEngine;

namespace VisualNovel
{
    /// <summary>장소에 숨긴 '트라우마 단서' 아이템. 주우면 그 인물의 단서를 GameSession에 영속 기록한다
    /// (배 부품과 달리 ItemManager 인벤토리가 아니라 인물별 단서 — 대화에서 '단서 제시'에 쓰임).
    /// IInteractable이라 조준점 클릭/F 둘 다로 주울 수 있다. WorldItem과 같은 자리(콜라이더 필요).</summary>
    [RequireComponent(typeof(Collider))]
    public class TraumaClueItem : MonoBehaviour, IInteractable
    {
        [Tooltip("이 단서의 주인 인물ID (예 C01_SOFIA). 주우면 그 인물 단서로 기록.")]
        public string characterId;
        [Tooltip("줍기 연출(선택): 생성할 이펙트 프리팹.")]
        public GameObject pickupVfx;

        void Start()
        {
            var gs = Object.FindObjectOfType<GameSession>();
            if (gs != null && !string.IsNullOrEmpty(characterId) && gs.HasItem(characterId))
                Destroy(gameObject);   // 이미 주운 단서 → 다음 날/재방문에도 다시 안 생김(리스폰 X)
        }

        // ItemManager 파라미터는 인터페이스 규격일 뿐, 단서는 GameSession으로 들어간다.
        public void Interact(ItemManager playerItemManager)
        {
            var gs = Object.FindObjectOfType<GameSession>();
            if (gs == null || string.IsNullOrEmpty(characterId))
            {
                Debug.LogWarning($"[TraumaClue] GameSession 없음 또는 characterId 미지정 ({name})");
                return;
            }
            gs.SetItemCollected(characterId, true);   // 영속(PlayerPrefs "byw_item_<id>")
            gs.Save();                                 // 디스크 백업
            Debug.Log($"[TraumaClue] {characterId} 단서 획득");
            if (pickupVfx != null) Instantiate(pickupVfx, transform.position, Quaternion.identity);
            Destroy(gameObject);
        }
    }
}
