using System;
using UnityEngine;

public class Health : MonoBehaviour
{
    [SerializeField] protected float maxHp = 100f; // 자식도 쓸 수 있게 protected
    [SerializeField] private bool destroyOnDeath = false;

    public float MaxHp => maxHp;
    public float CurrentHp { get; protected set; } // 자식도 설정 가능하게
    public bool IsDead { get; protected set; }

    public event Action<float, float> OnHealthChanged;
    public event Action OnDied;

    protected virtual void Awake() // 자식이 쓸 수 있게 virtual
    {
        CurrentHp = maxHp;
        NotifyHealthChanged();
    }

    public virtual void TakeDamage(float amount)
    {
        if (IsDead || amount <= 0f) return;

        CurrentHp = Mathf.Max(0f, CurrentHp - amount);
        NotifyHealthChanged();

        if (CurrentHp <= 0f) Die();
    }

    public virtual void Heal(float amount)
    {
        if (IsDead || amount <= 0f) return;

        CurrentHp = Mathf.Min(maxHp, CurrentHp + amount);
        NotifyHealthChanged();
    }

    public float GetNormalizedHp() => maxHp <= 0f ? 0f : CurrentHp / maxHp;

    // 💡 핵심: virtual을 붙여 자식이 재정의할 수 있게 합니다.
    protected virtual void Die()
    {
        if (IsDead) return;
        IsDead = true;
        OnDied?.Invoke();

        if (destroyOnDeath) Destroy(gameObject);
        Debug.Log($"{gameObject.name} 사망");
    }

    protected void NotifyHealthChanged()
    {
        OnHealthChanged?.Invoke(CurrentHp, maxHp);
    }

    /// <summary>부활(세이브포인트 재시작용): 사망 해제 + 체력 만탱 + UI 갱신.</summary>
    public void Revive()
    {
        IsDead = false;
        CurrentHp = maxHp;
        NotifyHealthChanged();
    }
}