using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// Warehouse 구조 기반 금고
// F키로 상호작용 시작 → 진행도 증가 → 30/60/90%마다 QTE 미니게임
// 실패 시 소음 + 지정 스폰 포인트에서 괴물 스폰, 진행도 보존
public class LockBox : MonoBehaviour, IInteractable
{
    [Header("보상 아이템")]
    public ItemData rewardItemData;

    [Header("진행도 설정")]
    public float requiredTime = 25f;        // 100% 채우는 데 걸리는 시간(초)
    public float standDistance = 1.2f;

    [Header("Warehouse UI (퍼센트 표시)")]
    public GameObject warehousePanel;        // ← 여기에 warehouseUI 패널 오브젝트 연결
    public Slider progressBar;
    public TMP_Text progressText;

    [Header("금고 소리")]
    public AudioClip dialSound;
    public AudioSource dialAudioSource;

    [Header("QTE UI (LockUI)")]
    public GameObject lockUI;               // GaugeBar 미니게임 패널
    public RectTransform gaugeFill;         // Gaugefill - 초록색 성공 구간
    public RectTransform gaugeNeedle;       // Gaugeneedle - 좌우로 이동하는 바늘
    public float needleSpeed = 150f;
    public float gaugeWidth = 600f;
    public float fillZoneWidth = 100f;

    [Header("실패 처리")]
    public float noiseRadius = 10f;
    public GameObject monsterPrefab;
    public Transform monsterSpawnPoint;
    public float monsterSpawnDelay = 2f;
    public AudioClip failSound;
    public AudioSource sfxAudioSource;

    // ─────────────────────────────────────────
    //  내부 상태
    // ─────────────────────────────────────────
    [HideInInspector] public bool isBeingOperated = false;
    [HideInInspector] public bool isCompleted = false;

    private float currentProgress = 0f;    // 0 ~ requiredTime, 보존됨
    [HideInInspector] public bool miniGameActive = false;

    // 체크포인트 30/60/90%
    private float[] checkpoints = { 0.3f, 0.6f, 0.9f };
    private bool[] checkpointPassed = { false, false, false };

    private float needleX = 0f;
    private float needleDir = 1f;

    private PlayerMovement player;
    private ItemManager itemManager;

    [Header("F 프롬프트(지하실 근처)")]
    public float promptRange = 3.5f;      // 이 반경 안에서 [F] 안내 + F로 미션 시작
    private GameObject _playerObj;

    // ─────────────────────────────────────────
    //  초기화
    // ─────────────────────────────────────────
    private void Start()
    {
        if (warehousePanel != null) warehousePanel.SetActive(false);
        if (progressBar != null) progressBar.gameObject.SetActive(false);
        if (progressText != null) progressText.text = "";
        if (lockUI != null) lockUI.SetActive(false);
    }

    // ─────────────────────────────────────────
    //  IInteractable - Warehouse와 동일 방식
    // ─────────────────────────────────────────
    public void Interact(ItemManager playerItemManager)
    {
        if (isCompleted || isBeingOperated || miniGameActive) return;   // 미니게임 중 F 줍기로 재시작 방지

        PlayerMovement p = playerItemManager.GetComponent<PlayerMovement>();
        if (p != null) StartOperation(p);
        // 주: 팀 ItemManager.currentWarehouse(=Warehouse 타입) 안 건드림(타입 충돌 회피). G 취소는 이 클래스 Update에서 자체 처리.
    }

    public void StartOperation(PlayerMovement p)
    {
        if (isCompleted) return;

        isBeingOperated = true;
        player = p;
        itemManager = player != null ? player.GetComponent<ItemManager>() : null;

        // 미션 시작(F) → 에이바 사라짐 + 세이브포인트를 여기(F 누른 시점)로.
        if (BunkerSafeZone.Instance != null) BunkerSafeZone.Instance.HideAva();
        SavePoint.Set(transform.position);   // 정확히 그 지점(반경 0)

        // 플레이어 금고 앞으로 스냅
        Vector3 dir = (player.transform.position - transform.position).normalized;
        dir.y = 0f;
        Vector3 snapPos = transform.position + dir * standDistance;
        snapPos.y = player.transform.position.y;
        player.TeleportTo(snapPos);
        player.isOperating = true;
        player.operateTarget = transform;

        // 퍼센트 UI 표시 (warehousePanel이 있으면 패널 전체를, 없으면 슬라이더만)
        if (warehousePanel != null) warehousePanel.SetActive(true);
        if (progressBar != null) progressBar.gameObject.SetActive(true);

        // 다이얼 소리
        if (dialAudioSource != null && dialSound != null)
        {
            dialAudioSource.clip = dialSound;
            dialAudioSource.loop = true;
            dialAudioSource.Play();
        }
    }

    public void StopOperation()
    {
        if (!isBeingOperated && !miniGameActive) return;

        isBeingOperated = false;
        miniGameActive = false;

        if (player != null)
        {
            player.isOperating = false;
            player.operateTarget = null;
        }

        if (warehousePanel != null) warehousePanel.SetActive(false);
        if (progressBar != null) progressBar.gameObject.SetActive(false);
        if (progressText != null) progressText.text = "";
        if (lockUI != null) lockUI.SetActive(false);
        if (dialAudioSource != null) dialAudioSource.Stop();
    }

    // ─────────────────────────────────────────
    //  Update
    // ─────────────────────────────────────────
    private void Update()
    {
        if (isCompleted) return;

        // 지하실 근처 + 유휴 → F로 미션 시작(상호작용 시스템 의존 없이 직접 보장).
        if (!isBeingOperated && !miniGameActive)
        {
            if (_playerObj == null) _playerObj = GameObject.FindGameObjectWithTag("Player");
            bool near = _playerObj != null && Vector3.Distance(_playerObj.transform.position, transform.position) <= promptRange;
            if (near && Input.GetKeyDown(KeyCode.F) && !InputBlocker.IsBlocked)
            {
                var pm = _playerObj.GetComponent<PlayerMovement>();
                if (pm != null) { StartOperation(pm); return; }
            }
        }

        // 자체 취소(G) — 팀 ItemManager.currentWarehouse 의존을 뺀 대체. 작동/미니게임 중 G로 중단.
        if ((isBeingOperated || miniGameActive) && Input.GetKeyDown(KeyCode.G)) { StopOperation(); if (BunkerSafeZone.Instance != null) BunkerSafeZone.Instance.ShowAvaNearby(); return; }

        // ── 미니게임 중: 바늘 이동 + Space 판정 ──
        if (miniGameActive)
        {
            needleX += needleDir * needleSpeed * Time.deltaTime;
            if (needleX >= gaugeWidth * 0.5f) { needleX = gaugeWidth * 0.5f; needleDir = -1f; }
            if (needleX <= -gaugeWidth * 0.5f) { needleX = -gaugeWidth * 0.5f; needleDir = 1f; }
            if (gaugeNeedle != null)
                gaugeNeedle.anchoredPosition = new Vector2(needleX, gaugeNeedle.anchoredPosition.y);

            if (Input.GetKeyDown(KeyCode.F)) Judge();
            return;
        }

        // ── 진행도 증가 ──
        if (isBeingOperated)
        {
            currentProgress += Time.deltaTime;
            currentProgress = Mathf.Clamp(currentProgress, 0f, requiredTime);
            UpdateUI();
            CheckCheckpoints();
            if (currentProgress >= requiredTime) CompleteOperation();
        }
    }

    // ─────────────────────────────────────────
    //  체크포인트 → 미니게임 발동
    // ─────────────────────────────────────────
    private void CheckCheckpoints()
    {
        float ratio = currentProgress / requiredTime;
        for (int i = 0; i < checkpoints.Length; i++)
        {
            if (!checkpointPassed[i] && ratio >= checkpoints[i])
            {
                checkpointPassed[i] = true;
                StartMiniGame();
                return;
            }
        }
    }

    private void StartMiniGame()
    {
        isBeingOperated = false;    // 진행도 멈춤 (보존)
        miniGameActive = true;

        if (dialAudioSource != null) dialAudioSource.Pause();
        if (player != null) { player.isOperating = false; player.operateTarget = null; }

        // 바늘 초기화
        needleX = -gaugeWidth * 0.5f;
        needleDir = 1f;

        // 성공 존 랜덤 위치
        UpdateFillZone();

        if (lockUI != null) lockUI.SetActive(true);
        Debug.Log($"[LockBox] 미니게임! ({Mathf.RoundToInt(currentProgress / requiredTime * 100f)}%)");
    }

    // ─────────────────────────────────────────
    //  판정
    // ─────────────────────────────────────────
    private void Judge()
    {
        float fillCenter = gaugeFill != null ? gaugeFill.anchoredPosition.x : 0f;
        bool success = Mathf.Abs(needleX - fillCenter) <= fillZoneWidth * 0.5f;

        if (lockUI != null) lockUI.SetActive(false);
        miniGameActive = false;

        if (success)
        {
            // 성공 → 진행도 이어서 계속
            Debug.Log("[LockBox] 성공!");
            isBeingOperated = true;
            if (player != null) { player.isOperating = true; player.operateTarget = transform; }
            if (dialAudioSource != null) dialAudioSource.UnPause();
            if (progressBar != null) progressBar.gameObject.SetActive(true);
        }
        else
        {
            // 실패 → 소음 + 괴물 스폰, 진행도 보존
            Debug.Log("[LockBox] 실패!");
            StopOperation();
            TriggerFailure();
        }
    }

    // ─────────────────────────────────────────
    //  실패 처리
    // ─────────────────────────────────────────
    private void TriggerFailure()
    {
        if (sfxAudioSource != null && failSound != null)
            sfxAudioSource.PlayOneShot(failSound);

        // 주변 MonsterController 소음 알림
        Collider[] hits = Physics.OverlapSphere(transform.position, noiseRadius);
        foreach (var hit in hits)
        {
            MonsterController mc = hit.GetComponent<MonsterController>();
            if (mc != null) mc.InvestigateNoise(transform.position);
        }

        // 미션 실패 → 지하실 오브젝트 근처에서 에이바 재등장(추격 재개). 없으면 폴백으로 프리팹 스폰.
        if (BunkerSafeZone.Instance != null) BunkerSafeZone.Instance.ShowAvaNearby();
        else if (monsterPrefab != null && monsterSpawnPoint != null)
            StartCoroutine(SpawnMonsterDelayed());
    }

    private IEnumerator SpawnMonsterDelayed()
    {
        yield return new WaitForSeconds(monsterSpawnDelay);
        Instantiate(monsterPrefab, monsterSpawnPoint.position, monsterSpawnPoint.rotation);
        Debug.Log("[LockBox] 괴물 스폰!");
    }

    // ─────────────────────────────────────────
    //  완료
    // ─────────────────────────────────────────
    private void CompleteOperation()
    {
        isCompleted = true;
        currentProgress = requiredTime;
        StopOperation();

        if (itemManager != null && rewardItemData != null)
            itemManager.TryAddItem(rewardItemData);

        // 벙커 성공 = 배 부품 전부 보유 판정(테스트 + 추후 설계: 금고 안에 핵심 부품이 있던 셈).
        if (itemManager != null) itemManager.GrantAllEscapeParts();

        // 벙커 클리어 → 세이브포인트를 벙커로. 이후 죽으면 벙커부터 재시작.
        SavePoint.Set(transform.position);   // 정확히 그 지점(반경 0)

        // 지하실 미션 클리어 → 저택 원형 투명벽 해제 + 에이바 재등장(지하실 근처). 선착장까지 추격.
        if (MansionBarrier.Instance != null) MansionBarrier.Instance.Unlock();
        if (BunkerSafeZone.Instance != null) BunkerSafeZone.Instance.ShowAvaNearby();
        if (ChaseDialogue.Instance != null) ChaseDialogue.Instance.Play("basement");   // "어딜 가려고!!" + 파트너

        UpdateUI();
        Debug.Log("[LockBox] 금고 열림! (아드레날린 + 배 부품 전부 지급)");
    }

    // ─────────────────────────────────────────
    //  UI
    // ─────────────────────────────────────────
    private void UpdateUI()
    {
        if (progressBar != null)
            progressBar.value = currentProgress / requiredTime;

        if (progressText != null)
        {
            if (isBeingOperated)
                progressText.text = $"{Mathf.FloorToInt(currentProgress / requiredTime * 100f)}%";
            else
                progressText.text = "";
        }
    }

    private void UpdateFillZone()
    {
        if (gaugeFill == null) return;
        float half = gaugeWidth * 0.5f - fillZoneWidth * 0.5f - 10f;
        float posX = Random.Range(-half, half);
        gaugeFill.anchoredPosition = new Vector2(posX, gaugeFill.anchoredPosition.y);
        gaugeFill.sizeDelta = new Vector2(fillZoneWidth, gaugeFill.sizeDelta.y);
    }

    // 지하실 근처에서 [F] 안내 표시(유휴 상태에서만).
    private void OnGUI()
    {
        if (isCompleted || isBeingOperated || miniGameActive) return;
        if (_playerObj == null) return;
        if (Vector3.Distance(_playerObj.transform.position, transform.position) > promptRange) return;

        var style = new GUIStyle(GUI.skin.box)
        {
            fontSize = 26,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        style.normal.textColor = Color.white;
        float w = 380f, h = 58f;
        GUI.Box(new Rect((Screen.width - w) * 0.5f, Screen.height * 0.60f, w, h), "[ F ]  지하실 조사", style);
    }

    // ─────────────────────────────────────────
    //  Gizmos
    // ─────────────────────────────────────────
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, noiseRadius);
        if (monsterSpawnPoint != null)
        {
            Gizmos.color = Color.magenta;
            Gizmos.DrawWireSphere(monsterSpawnPoint.position, 0.5f);
        }
    }
}