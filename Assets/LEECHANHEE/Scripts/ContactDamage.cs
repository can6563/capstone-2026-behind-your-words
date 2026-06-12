using UnityEngine;

/// <summary>괴물의 '피격 부위' — 작은 트리거 콜라이더에 플레이어가 닿을 때마다 1 데미지.
/// PlayerHealth.TakeDamage가 무조건 1로 클램프 + 둔화까지 처리하므로 여기선 호출만. 같은 플레이어 연속타격은 쿨다운으로 제한.
/// 괴물(EscapingMonster/Swarm)에 SphereCollider(isTrigger) + 이 스크립트를 붙인다. HP바(HealthBarUI)는 자동 반영.</summary>
[RequireComponent(typeof(Collider))]
public class ContactDamage : MonoBehaviour
{
    [Tooltip("한 번 닿을 때 데미지(PlayerHealth가 1로 클램프).")]
    public float damage = 1f;
    [Tooltip("같은 대상 연속 타격 간격(초). 닿아있는 동안 이 간격으로 1씩.")]
    public float hitCooldown = 1f;
    float lastHit = -999f;

    void Reset()
    {
        var col = GetComponent<Collider>();
        if (col != null) col.isTrigger = true;
    }

    void OnTriggerEnter(Collider other) { TryHit(other); }
    void OnTriggerStay(Collider other) { TryHit(other); }

    void TryHit(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        if (Time.time < lastHit + hitCooldown) return;
        var ph = other.GetComponent<PlayerHealth>();
        if (ph == null || ph.IsDead) return;
        lastHit = Time.time;
        ph.TakeDamage(damage);   // 1뎀 + 둔화(PlayerHealth가 처리) → HP바 자동 갱신
        if (AudioManager.Instance != null) AudioManager.Instance.PlayAttackHit();
    }
}
