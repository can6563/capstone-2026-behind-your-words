using UnityEngine;

public class ThrowableExplosive : MonoBehaviour
{
    [SerializeField] private ItemType explosiveType;
    [SerializeField] private float effectRadius = 10f;
    [SerializeField] private float effectDuration = 3f;
    [SerializeField] private float destroyDelay = 10f;

    private Collider[] hitColliders = new Collider[20];
    private bool hasExploded = false;

    private void Start()
    {
        Destroy(gameObject, destroyDelay);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (hasExploded || collision.gameObject.CompareTag("Player")) return;
        Explode();
    }

    private void Explode()
    {
        if (hasExploded) return;
        hasExploded = true;

        int hitCount = Physics.OverlapSphereNonAlloc(transform.position, effectRadius, hitColliders);

        // 같은 괴물의 자식 콜라이더가 여러 개여도 한 번만 효과 주게 중복 방지.
        var applied = new System.Collections.Generic.HashSet<IThrowableTarget>();
        for (int i = 0; i < hitCount; i++)
        {
            // 괴물 종류 안 가리고 IThrowableTarget 구현체면 효과(MonsterAI·EscapingMonsterAI·SwarmMonsterAI·JerkyChase).
            IThrowableTarget target = hitColliders[i].GetComponentInParent<IThrowableTarget>();
            if (target != null && applied.Add(target)) ApplyEffect(target);
        }

        Destroy(gameObject);
    }

    private void ApplyEffect(IThrowableTarget target)
    {
        switch (explosiveType)
        {
            case ItemType.Flashbang:
                target.OnFlashbang(effectDuration);
                if (AudioManager.Instance != null) AudioManager.Instance.PlayFlashbang();
                break;
            case ItemType.NoiseBomb:
                target.OnNoiseBomb(transform.position);
                if (AudioManager.Instance != null) AudioManager.Instance.PlayFlare();
                break;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, effectRadius);
    }
}