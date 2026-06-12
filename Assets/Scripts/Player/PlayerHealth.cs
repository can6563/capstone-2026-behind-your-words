using UnityEngine;

public class PlayerHealth : Health
{
    [Header("피격 둔화")]
    [Tooltip("피격 시 이동속도 배수(0.5=절반).")]
    public float hitSlowMultiplier = 0.5f;
    public float hitSlowDuration = 1.2f;

    // 모든 괴물 공격 = 1 데미지(HP 3 → 3대) + 닿는 순간 둔화.
    public override void TakeDamage(float amount)
    {
        if (IsDead || amount <= 0f) return;
        base.TakeDamage(1f);
        if (!IsDead)
        {
            var move = GetComponent<PlayerMovement>();
            if (move != null) move.ApplySlow(hitSlowMultiplier, hitSlowDuration);
        }
    }

    protected override void Die()
    {
        if (IsDead) return;

        base.Die();

        PlayerMovement movement = GetComponent<PlayerMovement>();
        if (movement != null) movement.enabled = false;

        ItemManager itemManager = GetComponent<ItemManager>();
        if (itemManager != null) itemManager.enabled = false;

        Debug.Log("플레이어의 조작이 중단되었습니다.");
    }
}