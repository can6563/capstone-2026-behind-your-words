using System.Collections;
using UnityEngine;

// 게임 단계가 바뀔 때 페이드 + 플레이어 이동을 자동 처리
// 빈 오브젝트에 부착 후 Inspector에서 각 단계의 spawn point 설정
public class PhaseTransition : MonoBehaviour
{
    [System.Serializable]
    public class PhaseSpawn
    {
        public GamePhase phase;
        public Transform spawnPoint;
    }

    [Header("단계별 이동 위치")]
    public PhaseSpawn[] phaseSpawns;

    [Header("Player")]
    public GameObject player;

    [Header("Fade 시간")]
    public float fadeDuration = 1.0f;

    private void OnEnable()
    {
        if (GameStateManager.Instance != null)
            GameStateManager.Instance.OnPhaseChanged += HandlePhaseChanged;
    }

    private void OnDisable()
    {
        if (GameStateManager.Instance != null)
            GameStateManager.Instance.OnPhaseChanged -= HandlePhaseChanged;
    }

    private void Start()
    {
        // OnEnable이 GameStateManager.Awake보다 먼저 실행될 수 있어서
        // Start에서 한 번 더 시도
        if (GameStateManager.Instance != null)
        {
            GameStateManager.Instance.OnPhaseChanged -= HandlePhaseChanged;
            GameStateManager.Instance.OnPhaseChanged += HandlePhaseChanged;
        }
    }

    private void HandlePhaseChanged(GamePhase newPhase)
    {
        Transform target = GetSpawnFor(newPhase);
        if (target == null) return;   // 해당 단계에 이동 지점이 설정 안 됐으면 무시

        StartCoroutine(FadeAndTeleport(target));
    }

    private Transform GetSpawnFor(GamePhase phase)
    {
        foreach (var ps in phaseSpawns)
            if (ps.phase == phase) return ps.spawnPoint;
        return null;
    }

    private IEnumerator FadeAndTeleport(Transform target)
    {
        // 페이드 인 (화면 검게)
        yield return ScreenFader.Instance.FadeIn(fadeDuration);

        // 검은 상태에서 플레이어 이동
        if (player != null)
        {
            Rigidbody rb = player.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.velocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.position = target.position;
            }
            player.transform.position = target.position;
            player.transform.rotation = target.rotation;
        }

        // 짧은 정지
        yield return new WaitForSecondsRealtime(0.2f);

        // 페이드 아웃 (화면 돌아옴)
        yield return ScreenFader.Instance.FadeOut(fadeDuration);
    }
}