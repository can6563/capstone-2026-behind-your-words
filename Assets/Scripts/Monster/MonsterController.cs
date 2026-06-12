using System.Collections;
using UnityEngine;
using UnityEngine.AI; // 💡 네비메시를 쓰기 위해 다시 부활!

[RequireComponent(typeof(NavMeshAgent))] // 💡 리지드바디 대신 네비메시 에이전트 필수!
public class MonsterController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform target;
    [SerializeField] private Transform attackPoint;

    [Header("Move")]
    [SerializeField] private float moveSpeed = 3.5f; // 네비메시에 맞게 속도 살짝 올림
    [SerializeField] private float stopDistance = 1.6f;

    [Header("Attack")]
    [SerializeField] private LayerMask playerLayer;
    [SerializeField] private float attackTriggerDistance = 2.0f;
    [SerializeField] private float attackRadius = 1.0f;
    [SerializeField] private float attackWindup = 0.7f;
    [SerializeField] private float attackCooldown = 1.5f;
    [SerializeField] private float attackDamage = 15f;

    [Header("Special Reactions")]
    [SerializeField] private float noiseInvestigateDuration = 4f;
    [SerializeField] private float alarmMoveSpeedMultiplier = 1.8f;

    private NavMeshAgent agent; // 💡 길찾기 인공지능
    private PlayerHealth playerHealth;

    private bool isAttacking;
    private bool isStunned;
    private float lastAttackTime = -999f;

    private float speedMultiplier = 1f;
    private float slowTimer;
    private float rootTimer;
    private float stunTimer;
    private float investigateTimer;
    private float alarmTimer;
    private Vector3 investigatePosition;

    private Collider[] attackHits = new Collider[10]; // 덤으로 NonAlloc 바구니도!
    private WaitForSeconds attackWindupWait;
    public bool isChasingPlayer => !isStunned && investigateTimer <= 0f;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();

        if (target == null)
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                target = playerObj.transform;
                playerHealth = playerObj.GetComponent<PlayerHealth>();
            }
        }
        else
        {
            playerHealth = target.GetComponent<PlayerHealth>();
        }

        if (attackPoint == null) attackPoint = transform;

        // 에이전트 기본 세팅
        agent.stoppingDistance = stopDistance;
        attackWindupWait = new WaitForSeconds(attackWindup);
    }

    private void Update()
    {
        if (target == null) return;

        UpdateStatusTimers();

        if (playerHealth != null && playerHealth.IsDead)
        {
            agent.isStopped = true;
            return;
        }

        // 기절, 속박, 공격 중일 때는 멈춤
        if (isStunned || isAttacking || IsRooted())
        {
            agent.isStopped = true;
            return;
        }
        else
        {
            agent.isStopped = false;
        }

        // 💡 속도 적용 및 똑똑한 길찾기 이동
        agent.speed = GetCurrentMoveSpeed();
        agent.SetDestination(GetCurrentMoveTarget());

        // 공격 범위 체크
        float distanceToPlayer = Vector3.Distance(transform.position, target.position);
        if (!isAttacking && Time.time >= lastAttackTime + attackCooldown && distanceToPlayer <= attackTriggerDistance)
        {
            StartCoroutine(AttackRoutine());
        }
    }

    private void UpdateStatusTimers()
    {
        if (rootTimer > 0f) rootTimer -= Time.deltaTime;

        if (slowTimer > 0f)
        {
            slowTimer -= Time.deltaTime;
            if (slowTimer <= 0f) speedMultiplier = 1f;
        }

        if (stunTimer > 0f)
        {
            stunTimer -= Time.deltaTime;
            if (stunTimer <= 0f) isStunned = false;
        }

        if (investigateTimer > 0f) investigateTimer -= Time.deltaTime;
        if (alarmTimer > 0f) alarmTimer -= Time.deltaTime;
    }

    private bool IsRooted() => rootTimer > 0f;

    private Vector3 GetCurrentMoveTarget()
    {
        // 소리나 알람이 울리면 그쪽으로, 아니면 무조건 플레이어에게!
        if (investigateTimer > 0f) return investigatePosition;
        return target.position;
    }

    private float GetCurrentMoveSpeed()
    {
        float result = moveSpeed * speedMultiplier;
        if (alarmTimer > 0f) result *= alarmMoveSpeedMultiplier;
        return result;
    }

    private IEnumerator AttackRoutine()
    {
        isAttacking = true;
        agent.isStopped = true;

        // 💡 new 대신 만들어둔 변수 재사용!
        yield return attackWindupWait;

        if (isStunned)
        {
            isAttacking = false;
            yield break;
        }

        Vector3 center = attackPoint != null ? attackPoint.position : transform.position + transform.forward * attackRadius;

        // 💡 폭탄처럼 몬스터 공격도 NonAlloc으로 최적화!
        int hitCount = Physics.OverlapSphereNonAlloc(center, attackRadius, attackHits, playerLayer, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < hitCount; i++)
        {
            PlayerHealth hitPlayerHealth = attackHits[i].GetComponentInParent<PlayerHealth>();
            if (hitPlayerHealth != null && !hitPlayerHealth.IsDead)
            {
                hitPlayerHealth.TakeDamage(attackDamage);
                break; // 한 명 때렸으면 끝
            }
        }

        lastAttackTime = Time.time;
        isAttacking = false;
    }

    // --- 외부에서 호출되는 상태 이상 기믹들 ---
    public void ApplySlow(float multiplier, float duration)
    {
        speedMultiplier = Mathf.Clamp(multiplier, 0.05f, 1f);
        slowTimer = Mathf.Max(slowTimer, duration);
    }

    public void ApplyRoot(float duration) => rootTimer = Mathf.Max(rootTimer, duration);

    public void StunMonster(float stunTime)
    {
        stunTimer = Mathf.Max(stunTimer, stunTime);
        isStunned = true;
        isAttacking = false;
        StopAllCoroutines();
        if (agent.isActiveAndEnabled) agent.isStopped = true;
    }

    public void InvestigateNoise(Vector3 noisePosition)
    {
        investigatePosition = noisePosition;
        investigateTimer = Mathf.Max(investigateTimer, noiseInvestigateDuration);
    }

    public void OnAlarmTriggered(Vector3 alarmPosition, float duration)
    {
        alarmTimer = Mathf.Max(alarmTimer, duration);
        investigatePosition = alarmPosition;
        investigateTimer = Mathf.Max(investigateTimer, Mathf.Min(duration, noiseInvestigateDuration));
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, attackTriggerDistance);

        Gizmos.color = Color.red;
        Vector3 center = attackPoint != null ? attackPoint.position : transform.position + transform.forward * attackRadius;
        Gizmos.DrawWireSphere(center, attackRadius);
    }
}