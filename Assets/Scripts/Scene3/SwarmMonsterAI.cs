using System.Collections;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class SwarmMonsterAI : MonoBehaviour, IThrowableTarget
{
    [Header("이동")]
    public float chaseSpeed = 6f;

    [Header("공격")]
    public float attackRange = 2f;
    public float attackWindup = 0.7f;
    public float attackDamage = 20f;
    public float attackCooldown = 2f;
    public AudioClip hitSound;

    private NavMeshAgent agent;
    private Transform player;
    private PlayerHealth playerHealth;
    private bool isAttacking = false;
    private float lastAttackTime = -999f;
    private Coroutine stunCoroutine;

    private void Start()
    {
        agent = GetComponent<NavMeshAgent>();
        agent.speed = chaseSpeed;
        agent.stoppingDistance = attackRange * 0.8f;

        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            player = playerObj.transform;
            playerHealth = playerObj.GetComponent<PlayerHealth>();
        }

        // 공중 스폰 시 NavMesh 위로 착지
        NavMeshHit hit;
        if (NavMesh.SamplePosition(transform.position, out hit, 50f, NavMesh.AllAreas))
            agent.Warp(hit.position);
    }

    private void Update()
    {
        if (player == null) return;
        if (playerHealth != null && playerHealth.IsDead) { agent.isStopped = true; return; }
        if (stunCoroutine != null) return;   // 섬광탄 기절 중엔 이동·공격 정지

        float dist = Vector3.Distance(transform.position, player.position);

        if (!isAttacking)
        {
            agent.isStopped = false;
            agent.SetDestination(player.position);

            if (dist <= attackRange && Time.time >= lastAttackTime + attackCooldown)
                StartCoroutine(AttackRoutine());
        }
    }

    private IEnumerator AttackRoutine()
    {
        isAttacking = true;
        agent.isStopped = true;

        yield return new WaitForSeconds(attackWindup);

        // 선딜 후 범위 안에 있으면 데미지
        if (Vector3.Distance(transform.position, player.position) <= attackRange)
        {
            playerHealth?.TakeDamage(attackDamage);
            if (AudioManager.Instance != null) AudioManager.Instance.PlayAttackHit();
            if (hitSound != null)
                AudioSource.PlayClipAtPoint(hitSound, transform.position);
        }

        lastAttackTime = Time.time;
        isAttacking = false;
    }

    // ── IThrowableTarget ── 섬광탄=기절, 소음폭탄=무시(클라이맥스 스웜은 유인 의미 없음)
    public void OnFlashbang(float duration)
    {
        if (stunCoroutine != null) StopCoroutine(stunCoroutine);
        stunCoroutine = StartCoroutine(StunRoutine(duration));
    }

    public void OnNoiseBomb(Vector3 position) { /* 스웜은 소음폭탄 무시 */ }

    private IEnumerator StunRoutine(float duration)
    {
        isAttacking = false;
        if (agent != null) agent.isStopped = true;
        yield return new WaitForSeconds(duration);
        if (agent != null) agent.isStopped = false;
        stunCoroutine = null;
    }
}
