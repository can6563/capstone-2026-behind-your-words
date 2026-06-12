using UnityEngine;
using UnityEngine.AI;

/// <summary>에이바(괴물) 전용 — 부드럽게 쫓지 않고 '멈췄다가 툭 순간이동' 하듯 다가온다(공포 연출).
/// NavMeshAgent 스무스 이동을 끄고, hopInterval마다 플레이어 쪽으로 hopDistance만큼 NavMesh 위로 순간이동.
/// EscapingMonsterAI(스무스 추격)는 비활성화. 데미지는 ContactDamage가 담당.
/// (외부에서 transform.position을 옮기면 그 자리에서 이어서 hop — 위치를 강제로 되돌리지 않는다.)</summary>
[RequireComponent(typeof(NavMeshAgent))]
public class JerkyChase : MonoBehaviour, IThrowableTarget
{
    [Tooltip("순간이동 사이 멈춰있는 시간(초). 작을수록 빠르게 다가옴.")]
    public float hopInterval = 0.65f;
    [Tooltip("한 번에 순간이동하는 거리(m).")]
    public float hopDistance = 3.2f;
    [Tooltip("이 거리 안이면 더 안 다가오고 멈춤(접촉 피격 거리).")]
    public float stopDistance = 1.4f;

    Transform player;
    NavMeshAgent agent;
    float timer;
    float stunnedUntil = -1f;        // 섬광탄: 이 시각까지 순간이동 멈춤
    float divertUntil = -1f;         // 소음폭탄: 이 시각까지 소리 위치로 유인
    Vector3 divertPos;

    void Start()
    {
        var p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) player = p.transform;
        agent = GetComponent<NavMeshAgent>();
        if (agent != null) { agent.updatePosition = false; agent.updateRotation = false; }   // 스무스 이동만 끔(isStopped는 오프메시 에러라 안 건드림)
        var smooth = GetComponent<EscapingMonsterAI>();   // 스무스 추격 끄고 이걸로 대체
        if (smooth != null) smooth.enabled = false;
    }

    void Update()
    {
        if (player == null) { var p = GameObject.FindGameObjectWithTag("Player"); if (p != null) player = p.transform; return; }

        if (Time.time < stunnedUntil) return;   // 섬광탄 기절 — 그 자리에 멈춤

        // 소음폭탄 유인 중이면 플레이어 대신 소리 위치로. 끝나면 다시 플레이어.
        bool diverting = Time.time < divertUntil;
        Vector3 target = diverting ? divertPos : player.position;

        float dist = Vector3.Distance(transform.position, target);
        if (dist <= stopDistance) { FacePlayer(); return; }   // 붙으면 멈춤 → ContactDamage가 때림

        timer += Time.deltaTime;
        if (timer < hopInterval) return;   // 멈춰있는 구간(위치 안 건드림)

        timer = 0f;
        Vector3 dir = target - transform.position; dir.y = 0f;
        if (dir.sqrMagnitude > 0.01f) dir.Normalize();
        Vector3 want = transform.position + dir * hopDistance;
        if (NavMesh.SamplePosition(want, out var hit, 5f, NavMesh.AllAreas))
        {
            transform.position = hit.position;             // 툭! 순간이동
            if (agent != null && agent.isOnNavMesh) agent.Warp(hit.position);
        }
        FacePlayer();
    }

    // ── IThrowableTarget ── 섬광탄=순간이동 멈춤(기절), 소음폭탄=소리 위치로 잠깐 유인
    public void OnFlashbang(float duration) { stunnedUntil = Time.time + duration; }
    public void OnNoiseBomb(Vector3 position) { divertPos = position; divertUntil = Time.time + 2.5f; }

    void FacePlayer()
    {
        if (player == null) return;
        Vector3 d = player.position - transform.position; d.y = 0f;
        if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(d);
    }
}
