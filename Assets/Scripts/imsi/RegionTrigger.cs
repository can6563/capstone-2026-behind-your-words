using UnityEngine;

[RequireComponent(typeof(Collider))]
public class RegionTrigger : MonoBehaviour
{
    [Header("지역 정보")]
    public string regionName = "지역 이름";
    public string regionId = "region_1";

    private bool visitedForManager = false;
    private bool initialized = false;

    private void Reset()
    {
        Collider col = GetComponent<Collider>();
        if (col != null) col.isTrigger = true;
    }

    private void Start()
    {
        // 1프레임 후부터 트리거 활성화 (스폰 위치 겹침 방지)
        Invoke(nameof(Initialize), 0.2f);
    }

    private void Initialize() { initialized = true; }

    private void OnTriggerEnter(Collider other)
    {
        if (!initialized) return;
        if (!other.CompareTag("Player")) return;

        // 지역 이름은 들어올 때마다 표시 (이름이 비어있으면 표시 안 함 — 지하실 같은 특정 장소만 이름 노출)
        if (!string.IsNullOrWhiteSpace(regionName) && RegionNameUI.Instance != null)
        {
            RegionNameUI.Instance.gameObject.SetActive(true);
            RegionNameUI.Instance.ShowRegionName(regionName);
        }

        // RegionManager 방문 등록은 최초 1회만
        if (!visitedForManager)
        {
            visitedForManager = true;
            if (RegionManager.Instance != null)
                RegionManager.Instance.OnRegionVisited(regionId);
        }
    }

}