using UnityEngine;

// 배 오브젝트에 부착 - 모든 탈출 아이템 들고 Space 누르면 최종 투표
[RequireComponent(typeof(Collider))]
public class BoatTrigger : MonoBehaviour
{
    [Header("힌트 오브젝트 (범위 안에 있을 때 표시)")]
    public GameObject hintObject;

    private bool playerInRange = false;
    private ItemManager playerItemManager;

    private void Start()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) playerItemManager = p.GetComponent<ItemManager>();
        if (hintObject != null) hintObject.SetActive(false);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        playerInRange = true;
        if (hintObject != null) hintObject.SetActive(true);
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        playerInRange = false;
        if (hintObject != null) hintObject.SetActive(false);
    }

    private void Update()
    {
        if (!playerInRange || InputBlocker.IsBlocked) return;
        if (!Input.GetKeyDown(KeyCode.F)) return; // F키로 변경

        if (playerItemManager != null)
        {
            // 모든 탈출 아이템 보유 여부 확인
            if (!playerItemManager.HasAllEscapeItems())
            {
                Debug.Log("[BoatTrigger] 모든 탈출 아이템이 필요합니다!");
                return;
            }

            // 네 가지 아이템 모두 제거
            playerItemManager.RemoveItem(ItemType.EnginePart);
            playerItemManager.RemoveItem(ItemType.FuelTank);
            playerItemManager.RemoveItem(ItemType.CommEquipment);
            playerItemManager.RemoveItem(ItemType.RouteMap);
        }

        // 최종 투표 시작
        DayNightManager.Instance?.TriggerFinalVote();
    }
}
