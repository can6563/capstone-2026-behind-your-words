using UnityEngine;

// 낮마다 지정된 아이템을 지정된 위치에 하나씩 스폰
public class DayItemSpawner : MonoBehaviour
{
    [System.Serializable]
    public class DaySpawnEntry
    {
        public int day;                // 몇 일차에 스폰할지
        public ItemData itemData;      // 스폰할 아이템
        public Transform spawnPoint;   // 스폰 위치
        [HideInInspector] public GameObject spawnedObject; // 생성된 오브젝트 추적
    }

    [Header("날짜별 아이템 스폰 설정")]
    public DaySpawnEntry[] entries;

    [Header("아이템 오브젝트 프리팹 (ItemObject 스크립트 포함)")]
    public GameObject itemObjectPrefab;

    public void SpawnForDay(int day)
    {
        foreach (var entry in entries)
        {
            // 이전 날 스폰된 거 제거
            if (entry.spawnedObject != null)
                Destroy(entry.spawnedObject);

            if (entry.day != day) continue;
            if (entry.spawnPoint == null || entry.itemData == null) continue;

            // ItemObject 프리팹 생성
            if (itemObjectPrefab != null)
            {
                entry.spawnedObject = Instantiate(itemObjectPrefab, entry.spawnPoint.position, entry.spawnPoint.rotation);
                var itemObj = entry.spawnedObject.GetComponent<WorldItem>();
                if (itemObj != null) itemObj.itemData = entry.itemData;
                Debug.Log($"[DayItemSpawner] {day}일차 아이템 스폰: {entry.itemData.itemName}");
            }
        }
    }
}
