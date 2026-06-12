using System.Collections;
using UnityEngine;

/// <summary>
/// Escaping 단계 시작 시 사람 형태 Host를 제거하고 같은 위치에 괴물 프리팹을 스폰합니다.
/// 기존 대화 종료 후 → ScreenFader FadeIn → 교체 → FadeOut 순으로 연출됩니다.
/// </summary>
public class HostTransformer : MonoBehaviour
{
    [Header("Host 오브젝트 (사람 형태 - 씬에 있는 GameObject)")]
    public GameObject humanHostObject;

    [Header("괴물 프리팹 (EscapingMonsterAI가 붙어있어야 함)")]
    public GameObject monsterHostPrefab;

    [Header("페이드 시간")]
    public float fadeInDuration = 1f;
    public float fadeOutDuration = 1f;
    public float holdDuration = 0.3f;   // 검은 화면 유지 시간

    // 스폰된 괴물 참조 (외부에서 접근 가능)
    public static EscapingMonsterAI SpawnedMonster { get; private set; }

    private void Start()
    {
        // GameStateManager 이벤트 구독
        if (GameStateManager.Instance != null)
            GameStateManager.Instance.OnPhaseChanged += OnPhaseChanged;
    }

    private void OnDestroy()
    {
        if (GameStateManager.Instance != null)
            GameStateManager.Instance.OnPhaseChanged -= OnPhaseChanged;
    }

    private void OnPhaseChanged(GamePhase phase)
    {
        if (phase == GamePhase.Escaping)
            StartCoroutine(TransformRoutine());
    }

    private IEnumerator TransformRoutine()
    {
        // 1. 페이드 인 (화면 검게)
        if (ScreenFader.Instance != null)
            yield return ScreenFader.Instance.FadeIn(fadeInDuration);

        // 2. 검은 화면 동안 교체
        Vector3 spawnPosition = Vector3.zero;
        Quaternion spawnRotation = Quaternion.identity;

        if (humanHostObject != null)
        {
            spawnPosition = humanHostObject.transform.position;
            spawnRotation = humanHostObject.transform.rotation;
            Destroy(humanHostObject);
        }

        if (monsterHostPrefab != null)
        {
            GameObject monsterObj = Instantiate(monsterHostPrefab, spawnPosition, spawnRotation);
            SpawnedMonster = monsterObj.GetComponent<EscapingMonsterAI>();
            Debug.Log("[HostTransformer] 괴물 스폰 완료");
        }

        yield return new WaitForSeconds(holdDuration);

        // 3. 페이드 아웃 (화면 밝아짐)
        if (ScreenFader.Instance != null)
            yield return ScreenFader.Instance.FadeOut(fadeOutDuration);
    }
}
