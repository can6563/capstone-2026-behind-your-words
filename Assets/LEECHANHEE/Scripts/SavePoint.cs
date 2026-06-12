using UnityEngine;

/// <summary>추격씬 세이브포인트. 플레이어가 트리거에 닿으면 그 지점을 '재시작 위치'로 기록한다.
/// 죽으면 Scene3ChaseStarter가 마지막 세이브포인트(없으면 시작점)에서 부활시킨다.
/// 콜라이더(isTrigger) 필요. 여러 개 두면 진행할수록 갱신.</summary>
[RequireComponent(typeof(Collider))]
public class SavePoint : MonoBehaviour
{
    public static Vector3 CheckpointPos;
    public static bool HasCheckpoint;
    public static float CheckpointRadius;   // >0 = 부활 시 이 지점 반경 안 랜덤 위치(선착장용). 0 = 정확히 그 지점.

    /// <summary>체크포인트 설정(통일 진입점). radius>0이면 부활 시 그 반경 안 랜덤.</summary>
    public static void Set(Vector3 pos, float radius = 0f)
    {
        CheckpointPos = pos; CheckpointRadius = radius; HasCheckpoint = true;
    }

    [Tooltip("닿았을 때 한 번만 알림(디버그).")]
    public bool logOnReach = true;
    bool reached;

    void Reset()
    {
        var col = GetComponent<Collider>();
        if (col != null) col.isTrigger = true;
    }

    void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        Set(transform.position);   // 일반 세이브포인트 = 정확히 그 지점(반경 0)
        if (logOnReach && !reached) { reached = true; Debug.Log($"[SavePoint] 체크포인트 갱신: {name}"); }
    }

    /// <summary>새 게임/씬 진입 시 체크포인트 초기화(필요 시).</summary>
    public static void Clear() { HasCheckpoint = false; CheckpointRadius = 0f; }
}
