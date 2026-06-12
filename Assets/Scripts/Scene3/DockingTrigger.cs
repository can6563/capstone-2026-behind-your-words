using System.Collections;
using UnityEngine;

/// <summary>
/// 선착장 클라이맥스 트리거.
/// 범위 진입 시 다수 괴물 동시 스폰 (스웜 모드 - 시야 무시 강제 추적)
/// 배에 F키 상호작용 시 탈출 성공
/// </summary>
public class DockingTrigger : MonoBehaviour
{
    // ─────────────────────────────────────────
    //  스웜 스폰
    // ─────────────────────────────────────────
    [Header("스웜 스폰 (선착장 진입 시)")]
    [Tooltip("스폰 포인트 배열 - 원하는 만큼 추가 가능")]
    public Transform[] swarmSpawnPoints;   // 10개 기본 (유동적)
    public GameObject swarmMonsterPrefab;  // 스폰할 괴물 프리팹
    public float swarmSpawnInterval = 0.1f; // 스폰 포인트 간 딜레이 (동시 느낌)

    [Header("클라이맥스 사운드")]
    public AudioClip climaxMusic;
    public AudioSource bgmAudioSource;

    // ─────────────────────────────────────────
    //  탈출 배
    // ─────────────────────────────────────────
    [Header("탈출 배")]
    public GameObject boatInteractHint;    // 힌트 오브젝트 (범위 내 표시)
    public string escapeItemName = "";     // 필요한 아이템 이름 (빈 칸이면 아이템 불필요)

    [Header("탈출 연출")]
    public float fadeOutDuration = 1.5f;
    public string nextSceneName = "";      // 클리어 씬 이름 (빈 칸이면 그냥 페이드만)

    [Header("선착장 부활 지점 (죽으면 여기 근처 랜덤)")]
    [Tooltip("부활 기준점. 비우면 이 트리거 위치 = 선착장 입구. 외곽으로 빼고 싶으면 빈 오브젝트 하나 만들어 꽂기.")]
    public Transform respawnAnchor;
    [Tooltip("기준점에서 이 반경 안 랜덤 위치로 부활(선착장 외곽 느낌).")]
    public float respawnRadius = 12f;

    // ─────────────────────────────────────────
    //  내부 상태
    // ─────────────────────────────────────────
    private bool swarmTriggered = false;
    private bool playerNearBoat = false;
    private ItemManager playerItemManager;

    private void Start()
    {
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
            playerItemManager = playerObj.GetComponent<ItemManager>();

        if (boatInteractHint != null) boatInteractHint.SetActive(false);
    }

    // ─────────────────────────────────────────
    //  선착장 범위 진입 → 스웜 스폰
    // ─────────────────────────────────────────
    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        if (!swarmTriggered)
        {
            swarmTriggered = true;
            StartCoroutine(SpawnSwarmRoutine());
            if (ChaseDialogue.Instance != null) ChaseDialogue.Instance.Play("dock");   // 선착장 진입+스웜 생성 → 대사
            RespawnAvaNearDock();   // 따돌렸어도 선착장에선 랜덤 위치로 에이바 재등장
            // ★선착장 도착 → 부활 지점을 선착장 근처로 옮김(이전 벙커/라커박스로 멀리 안 가게). 죽으면 반경 안 랜덤.
            Vector3 anchor = respawnAnchor != null ? respawnAnchor.position : transform.position;
            SavePoint.Set(anchor, respawnRadius);
        }

        // 배 힌트 표시
        if (boatInteractHint != null) boatInteractHint.SetActive(true);
        playerNearBoat = true;
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        playerNearBoat = false;
        if (boatInteractHint != null) boatInteractHint.SetActive(false);
    }

    // 선착장 도착 → 에이바(NPC/HM)를 선착장 근처 랜덤 위치에 재등장시켜 우릴 노리게.
    private void RespawnAvaNearDock()
    {
        var ava = GameObject.Find("NPC/HM");
        if (ava == null) return;
        if (!ava.activeSelf) ava.SetActive(true);
        Vector2 r = Random.insideUnitCircle * 18f;
        Vector3 spot = transform.position + new Vector3(r.x, 1f, r.y);
        if (UnityEngine.AI.NavMesh.SamplePosition(spot, out var hit, 30f, UnityEngine.AI.NavMesh.AllAreas)) spot = hit.position;
        ava.transform.position = spot;
        var ag = ava.GetComponent<UnityEngine.AI.NavMeshAgent>();
        if (ag != null && ag.isOnNavMesh) ag.Warp(spot);
    }

    // ─────────────────────────────────────────
    //  Update - 배 상호작용 감지
    // ─────────────────────────────────────────
    private void Update()
    {
        if (!playerNearBoat || InputBlocker.IsBlocked) return;
        if (!Input.GetKeyDown(KeyCode.F)) return;

        // 아이템 체크 (설정된 경우)
        if (!string.IsNullOrEmpty(escapeItemName) && playerItemManager != null)
        {
            if (!playerItemManager.HasItemByName(escapeItemName))
            {
                Debug.Log("[DockingTrigger] 탈출 아이템 없음!");
                return;
            }
        }

        // 탈출!
        StartCoroutine(EscapeRoutine());
    }

    // ─────────────────────────────────────────
    //  스웜 스폰 코루틴
    // ─────────────────────────────────────────
    private IEnumerator SpawnSwarmRoutine()
    {
        Debug.Log("[DockingTrigger] 클라이맥스! 괴물 스웜 스폰 시작");
        if (AudioManager.Instance != null) AudioManager.Instance.OnMonsterAppear();   // 스웜 등장 BGM

        // 클라이맥스 BGM
        if (bgmAudioSource != null && climaxMusic != null)
        {
            bgmAudioSource.clip = climaxMusic;
            bgmAudioSource.Play();
        }

        // 각 스폰 포인트에서 괴물 스폰
        foreach (var spawnPoint in swarmSpawnPoints)
        {
            if (spawnPoint == null || swarmMonsterPrefab == null) continue;

            Instantiate(swarmMonsterPrefab, spawnPoint.position, spawnPoint.rotation);

            yield return new WaitForSeconds(swarmSpawnInterval);
        }

        // 씬에 이미 있던 Host 괴물도 스웜 모드로 전환
        if (HostTransformer.SpawnedMonster != null)
            HostTransformer.SpawnedMonster.EnableSwarmMode();

        Debug.Log("[DockingTrigger] 스웜 스폰 완료");
    }

    // ─────────────────────────────────────────
    //  탈출 코루틴
    // ─────────────────────────────────────────
    private IEnumerator EscapeRoutine()
    {
        Debug.Log("[DockingTrigger] 탈출 성공!");

        InputBlocker.Block();

        // 페이드 아웃
        if (ScreenFader.Instance != null)
            yield return ScreenFader.Instance.FadeIn(fadeOutDuration);

        // ── 엔딩 분기(VN): EndingManager 있으면 정답×탈출 조합으로 엔딩 재생. 없으면 기존 동작(아래). ──
        if (VisualNovel.EndingManager.Instance != null)
        {
            VisualNovel.EndingManager.Instance.PlayEscapeEnding();
            yield break;
        }

        // 씬 전환 or 게임 클리어 처리
        if (!string.IsNullOrEmpty(nextSceneName))
        {
            UnityEngine.SceneManagement.SceneManager.LoadScene(nextSceneName);
        }
        else
        {
            // 씬 이름 없으면 게임 정지 (임시)
            Debug.Log("[DockingTrigger] 탈출 완료! 게임 클리어");
            Time.timeScale = 0f;
        }
    }

    // ─────────────────────────────────────────
    //  Gizmos
    // ─────────────────────────────────────────
    private void OnDrawGizmosSelected()
    {
        if (swarmSpawnPoints == null) return;

        Gizmos.color = Color.red;
        foreach (var sp in swarmSpawnPoints)
        {
            if (sp == null) continue;
            Gizmos.DrawWireSphere(sp.position, 0.6f);
            Gizmos.DrawLine(transform.position, sp.position);
        }
    }
}
