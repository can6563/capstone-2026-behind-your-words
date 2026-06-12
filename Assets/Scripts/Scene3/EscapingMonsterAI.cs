using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Escaping 씬 전용 괴물 AI.
/// 상태: Chase(추적) → Patrol(순찰) 전환, FOV 시야 판정, 공격, 3D 발소리
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
public class EscapingMonsterAI : MonoBehaviour
{
    // ─────────────────────────────────────────
    //  상태 열거형
    // ─────────────────────────────────────────
    public enum State { Chase, Patrol, Attack }

    [Header("현재 상태 (디버그용 읽기 전용)")]
    [SerializeField] private State currentState = State.Chase;

    // ─────────────────────────────────────────
    //  이동
    // ─────────────────────────────────────────
    [Header("이동 속도")]
    [Tooltip("플레이어 walkSpeed보다 약간 느리게 설정 (기본 walkSpeed=5f 기준)")]
    public float chaseSpeed = 4f;          // 추적 속도 (플레이어보다 느림)
    public float patrolSpeed = 2.5f;       // 순찰 속도
    public float swarmSpeed = 7f;          // 클라이맥스 스웜 전용 (강제 추적)

    // ─────────────────────────────────────────
    //  시야 (FOV)
    // ─────────────────────────────────────────
    [Header("시야 (FOV)")]
    public float viewRadius = 12f;         // 시야 거리
    [Range(0f, 360f)]
    public float viewAngle = 110f;         // 시야 각도 (부채꼴)
    public LayerMask playerMask;           // Player 레이어
    public LayerMask obstacleMask;         // 벽/장애물 레이어

    // ─────────────────────────────────────────
    //  어그로 해제
    // ─────────────────────────────────────────
    [Header("어그로 해제")]
    public float loseTargetTime = 5f;      // 시야 밖 유지 시간 → 순찰 전환

    // ─────────────────────────────────────────
    //  순찰
    // ─────────────────────────────────────────
    [Header("순찰")]
    public float patrolMoveTime = 5f;      // 랜덤 방향으로 이동하는 시간
    public float patrolLookTime = 3f;      // 두리번거리는 시간
    public float patrolLookSpeed = 60f;    // 두리번거릴 때 회전 속도 (도/초)

    // ─────────────────────────────────────────
    //  공격
    // ─────────────────────────────────────────
    [Header("공격")]
    public float attackTriggerDistance = 2f;  // 공격 시작 거리
    public float attackWindup = 0.7f;          // 공격 선딜레이
    public float attackRadius = 1.5f;          // 타격 판정 반경
    public float attackDamage = 20f;
    public float attackCooldown = 2f;
    public LayerMask playerHitMask;

    [Header("공격 사운드")]
    public AudioClip hitSound;

    // ─────────────────────────────────────────
    //  발소리 (3D 거리 기반)
    // ─────────────────────────────────────────
    [Header("발소리 (3D)")]
    public AudioSource footstepAudioSource;
    [Tooltip("Spatial Blend = 1 (완전 3D), Max Distance를 Inspector에서 설정하세요")]
    public AudioClip footstepClip;

    // ─────────────────────────────────────────
    //  스웜 모드 (클라이맥스 - 시야 무시, 강제 추적)
    // ─────────────────────────────────────────
    [Header("스웜 모드")]
    [Tooltip("true면 FOV 무시하고 무조건 플레이어 추적 (DockingTrigger에서 활성화)")]
    public bool isSwarmMode = false;

    // ─────────────────────────────────────────
    //  내부 변수
    // ─────────────────────────────────────────
    private NavMeshAgent agent;
    private Transform player;
    private PlayerHealth playerHealth;

    private bool isAttacking = false;
    private float lastAttackTime = -999f;
    private float outOfSightTimer = 0f;

    // 막힘 감지
    private float stuckTimer = 0f;
    private Vector3 lastPosition;
    private const float StuckCheckTime = 2f;   // 이 시간 동안 안 움직이면 막힌 것으로 판정
    private const float StuckMoveDist = 0.15f; // 이 거리 미만이면 안 움직인 것으로 판정

    // 순찰 코루틴 추적
    private Coroutine patrolCoroutine;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        agent.stoppingDistance = attackTriggerDistance * 0.8f;

        // 인스펙터에서 레이어 마스크를 설정하지 않은 경우 자동 설정
        if (playerHitMask == 0) playerHitMask = LayerMask.GetMask("Player");
        if (playerMask == 0)    playerMask    = LayerMask.GetMask("Player");
        if (obstacleMask == 0)  obstacleMask  = LayerMask.GetMask("Map", "Ground", "Default");

        // 발소리 AudioSource 설정
        if (footstepAudioSource != null)
        {
            footstepAudioSource.spatialBlend = 1f;
            footstepAudioSource.loop = true;
            footstepAudioSource.clip = footstepClip;
        }
    }

    private void Start()
    {
        // 플레이어 탐색
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            player = playerObj.transform;
            playerHealth = playerObj.GetComponent<PlayerHealth>();
        }

        // 공중에 스폰된 경우 NavMesh 위 착지 지점 탐색 후 워프 (반경 넉넉하게)
        NavMeshHit hit;
        if (NavMesh.SamplePosition(transform.position, out hit, 50f, NavMesh.AllAreas))
            agent.Warp(hit.position);

        lastPosition = transform.position;
        SetState(State.Chase);
    }

    private void Update()
    {
        if (player == null) return;
        if (playerHealth != null && playerHealth.IsDead)
        {
            agent.isStopped = true;
            StopFootsteps();
            return;
        }

        // 스웜 모드는 FOV 무시하고 무조건 추적
        if (isSwarmMode)
        {
            agent.speed = swarmSpeed;
            agent.isStopped = false;
            agent.SetDestination(player.position);
            TryAttack();
            return;
        }

        switch (currentState)
        {
            case State.Chase:  UpdateChase();  break;
            case State.Patrol: UpdatePatrol(); break;
            case State.Attack: break; // AttackRoutine 코루틴이 처리
        }

        UpdateFootsteps();
    }

    // ─────────────────────────────────────────
    //  Chase 업데이트
    // ─────────────────────────────────────────
    private void UpdateChase()
    {
        TryAttack();

        bool canSeePlayer = CanSeePlayer();

        if (canSeePlayer) outOfSightTimer = 0f;
        else
        {
            outOfSightTimer += Time.deltaTime;
            if (outOfSightTimer >= loseTargetTime)
            {
                outOfSightTimer = 0f;
                stuckTimer = 0f;
                SetState(State.Patrol);
                return;
            }
        }

        agent.speed = chaseSpeed;
        agent.isStopped = false;
        MoveTowardPlayer();
        CheckStuck();
    }

    // 플레이어 방향으로 이동. 직접 경로가 없으면 NavMesh에서 가장 가까운 지점으로
    private void MoveTowardPlayer()
    {
        agent.SetDestination(player.position);

        // 경로가 불완전하면(NavMesh 끊김) 플레이어 방향 NavMesh 위 가장 가까운 지점으로
        if (agent.pathStatus == NavMeshPathStatus.PathPartial ||
            agent.pathStatus == NavMeshPathStatus.PathInvalid)
        {
            NavMeshHit hit;
            if (NavMesh.SamplePosition(player.position, out hit, 25f, NavMesh.AllAreas))
                agent.SetDestination(hit.position);
        }
    }

    // 같은 자리에서 일정 시간 이상 안 움직이면 NavMesh 위 가까운 지점으로 워프
    private void CheckStuck()
    {
        if (isAttacking) { stuckTimer = 0f; lastPosition = transform.position; return; }

        float moved = Vector3.Distance(transform.position, lastPosition);
        if (moved < StuckMoveDist)
        {
            stuckTimer += Time.deltaTime;
            if (stuckTimer >= StuckCheckTime)
            {
                stuckTimer = 0f;
                // 플레이어 쪽으로 이동 가능한 NavMesh 위치 찾아서 워프
                NavMeshHit hit;
                Vector3 toward = (player.position - transform.position).normalized;
                Vector3 tryPos = transform.position + toward * 3f;
                if (NavMesh.SamplePosition(tryPos, out hit, 5f, NavMesh.AllAreas))
                    agent.Warp(hit.position);
            }
        }
        else
        {
            stuckTimer = 0f;
            lastPosition = transform.position;
        }
    }

    // ─────────────────────────────────────────
    //  Patrol 업데이트 (코루틴이 실제 동작)
    // ─────────────────────────────────────────
    private void UpdatePatrol()
    {
        // 순찰 중에도 플레이어 시야 체크 → 발견 시 즉시 추적
        if (CanSeePlayer())
        {
            if (patrolCoroutine != null) StopCoroutine(patrolCoroutine);
            SetState(State.Chase);
        }
    }

    // ─────────────────────────────────────────
    //  순찰 코루틴 (이동 5초 + 두리번거리기 3초 반복)
    // ─────────────────────────────────────────
    private IEnumerator PatrolRoutine()
    {
        while (currentState == State.Patrol)
        {
            // ── 랜덤 방향 이동 ──
            Vector3 randomDir = GetRandomPatrolDirection();
            NavMeshHit navHit;
            Vector3 destination = transform.position + randomDir * 8f;

            // NavMesh 위의 유효한 지점 찾기
            if (NavMesh.SamplePosition(destination, out navHit, 5f, NavMesh.AllAreas))
                destination = navHit.position;

            agent.speed = patrolSpeed;
            agent.isStopped = false;
            agent.SetDestination(destination);

            float elapsed = 0f;
            while (elapsed < patrolMoveTime && currentState == State.Patrol)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }

            if (currentState != State.Patrol) yield break;

            // ── 두리번거리기 ──
            agent.isStopped = true;
            yield return StartCoroutine(LookAroundRoutine());

            if (currentState != State.Patrol) yield break;
        }
    }

    /// <summary>
    /// 두리번거리기: 좌우로 고개를 돌리며 FOV도 같이 회전
    /// </summary>
    private IEnumerator LookAroundRoutine()
    {
        Quaternion originalRot = transform.rotation;
        float elapsed = 0f;
        float halfTime = patrolLookTime * 0.5f;

        // 오른쪽으로
        while (elapsed < halfTime)
        {
            transform.Rotate(Vector3.up, patrolLookSpeed * Time.deltaTime);
            elapsed += Time.deltaTime;
            yield return null;
        }

        elapsed = 0f;
        // 왼쪽으로 (반대)
        while (elapsed < patrolLookTime)
        {
            transform.Rotate(Vector3.up, -patrolLookSpeed * Time.deltaTime);
            elapsed += Time.deltaTime;
            yield return null;
        }

        elapsed = 0f;
        // 원위치로
        while (elapsed < halfTime)
        {
            transform.Rotate(Vector3.up, patrolLookSpeed * Time.deltaTime);
            elapsed += Time.deltaTime;
            yield return null;
        }
    }

    // ─────────────────────────────────────────
    //  공격
    // ─────────────────────────────────────────
    private void TryAttack()
    {
        if (isAttacking) return;
        if (Time.time < lastAttackTime + attackCooldown) return;
        float dist = Vector3.Distance(transform.position, player.position);
        if (dist > attackTriggerDistance) return;

        StartCoroutine(AttackRoutine());
    }

    private IEnumerator AttackRoutine()
    {
        isAttacking = true;
        agent.isStopped = true;
        currentState = State.Attack;

        // 선딜레이 (공격 모션 시간)
        yield return new WaitForSeconds(attackWindup);

        // 타격 판정 - 이 시점에 범위 내에 있어야 맞음
        Collider[] hits = Physics.OverlapSphere(transform.position + transform.forward * attackRadius * 0.5f,
                                                 attackRadius, playerHitMask, QueryTriggerInteraction.Ignore);
        foreach (var hit in hits)
        {
            PlayerHealth ph = hit.GetComponentInParent<PlayerHealth>();
            if (ph != null && !ph.IsDead)
            {
                ph.TakeDamage(attackDamage);
                if (AudioManager.Instance != null) AudioManager.Instance.PlayAttackHit();

                // 피격 사운드
                if (hitSound != null)
                    AudioSource.PlayClipAtPoint(hitSound, transform.position);

                Debug.Log("[EscapingMonster] 플레이어 공격 명중!");
                break;
            }
        }

        lastAttackTime = Time.time;
        isAttacking = false;

        // 공격 후 다시 추적
        SetState(State.Chase);
    }

    // ─────────────────────────────────────────
    //  FOV 시야 판정
    // ─────────────────────────────────────────
    /// <summary>
    /// 플레이어가 시야각 내에 있고, 중간에 장애물이 없으면 true
    /// </summary>
    private bool CanSeePlayer()
    {
        if (player == null) return false;

        Vector3 dirToPlayer = (player.position - transform.position);
        float distance = dirToPlayer.magnitude;

        // 거리 체크
        if (distance > viewRadius) return false;

        // 각도 체크 (부채꼴)
        float angle = Vector3.Angle(transform.forward, dirToPlayer.normalized);
        if (angle > viewAngle * 0.5f) return false;

        // 레이캐스트 - 장애물 체크
        if (Physics.Raycast(transform.position + Vector3.up * 1f,
                            dirToPlayer.normalized,
                            distance,
                            obstacleMask,
                            QueryTriggerInteraction.Ignore))
            return false; // 장애물에 막힘

        return true;
    }

    // ─────────────────────────────────────────
    //  발소리 3D
    // ─────────────────────────────────────────
    private void UpdateFootsteps()
    {
        if (footstepAudioSource == null) return;

        bool isMoving = agent.velocity.magnitude > 0.5f;
        if (isMoving && !footstepAudioSource.isPlaying)
            footstepAudioSource.Play();
        else if (!isMoving && footstepAudioSource.isPlaying)
            footstepAudioSource.Pause();
    }

    private void StopFootsteps()
    {
        if (footstepAudioSource != null && footstepAudioSource.isPlaying)
            footstepAudioSource.Stop();
    }

    // ─────────────────────────────────────────
    //  유틸
    // ─────────────────────────────────────────
    private void SetState(State newState)
    {
        currentState = newState;

        if (newState == State.Patrol)
        {
            if (patrolCoroutine != null) StopCoroutine(patrolCoroutine);
            patrolCoroutine = StartCoroutine(PatrolRoutine());
        }
    }

    /// <summary>
    /// 앞/뒤/좌/우 중 랜덤 방향 반환
    /// </summary>
    private Vector3 GetRandomPatrolDirection()
    {
        Vector3[] directions = {
            transform.forward,
            -transform.forward,
            transform.right,
            -transform.right
        };
        return directions[Random.Range(0, directions.Length)];
    }

    /// <summary>
    /// DockingTrigger에서 호출 - 스웜 모드 활성화 (FOV 무시, 강제 추적)
    /// </summary>
    public void EnableSwarmMode()
    {
        isSwarmMode = true;
        if (patrolCoroutine != null) StopCoroutine(patrolCoroutine);
        agent.isStopped = false;
        if (AudioManager.Instance != null) AudioManager.Instance.OnMonsterAppear();   // 괴물 등장 BGM
        Debug.Log("[EscapingMonster] 스웜 모드 활성화!");
    }

    // ─────────────────────────────────────────
    //  Gizmos (에디터 시각화)
    // ─────────────────────────────────────────
    private void OnDrawGizmosSelected()
    {
        // 시야 거리
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, viewRadius);

        // 시야각 (부채꼴 양쪽 끝 방향)
        Gizmos.color = Color.cyan;
        Vector3 leftDir = Quaternion.Euler(0, -viewAngle * 0.5f, 0) * transform.forward;
        Vector3 rightDir = Quaternion.Euler(0, viewAngle * 0.5f, 0) * transform.forward;
        Gizmos.DrawLine(transform.position, transform.position + leftDir * viewRadius);
        Gizmos.DrawLine(transform.position, transform.position + rightDir * viewRadius);

        // 공격 범위
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackTriggerDistance);
    }
}
