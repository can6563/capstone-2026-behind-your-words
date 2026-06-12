using System.Collections;
using UnityEngine;

public enum TrapType
{
    Alarm,
    VineSnare,
    Collapse,
    Hallucinogen
}

public class Trap : MonoBehaviour
{
    [Header("Trap Type")]
    [SerializeField] private TrapType trapType;

    [Header("Common")]
    [SerializeField] private bool destroyAfterTrigger = true;

    [Header("Alarm")]
    [SerializeField] private float alarmDuration = 5f;

    [Header("Collapse")]
    [SerializeField] private float collapseDamage = 10f;
    [SerializeField] private float collapseDisableDelay = 0.15f;
    [SerializeField] private GameObject collapseTarget;
    [SerializeField] private bool disableRenderersOnCollapse = false;
    [SerializeField] private bool disableCollidersOnCollapse = true;

    private bool triggered = false;
    private MonsterController[] monsters; // Start에서 한 번만 캐싱

    private void Start()
    {
        monsters = FindObjectsOfType<MonsterController>();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (triggered) return;

        PlayerMovement player = other.GetComponentInParent<PlayerMovement>();
        if (player == null) return;

        PlayerHealth playerHealth = other.GetComponentInParent<PlayerHealth>();
        ActivateTrap(player, playerHealth);
    }

    private void ActivateTrap(PlayerMovement player, PlayerHealth playerHealth)
    {
        triggered = true;

        switch (trapType)
        {
            case TrapType.Alarm:
                foreach (var monster in monsters)
                    monster.OnAlarmTriggered(transform.position, alarmDuration);
                break;

            case TrapType.VineSnare:
                player.ApplyVineSnare();
                break;

            case TrapType.Collapse:
                if (playerHealth != null) playerHealth.TakeDamage(collapseDamage);
                StartCoroutine(CollapseRoutine());
                return; // Destroy는 코루틴 끝에서 처리

            case TrapType.Hallucinogen:
                player.ApplyHallucination();
                break;
        }

        if (destroyAfterTrigger) Destroy(gameObject);
    }

    private IEnumerator CollapseRoutine()
    {
        yield return new WaitForSeconds(collapseDisableDelay);

        GameObject targetObject = collapseTarget != null ? collapseTarget : gameObject;

        if (disableCollidersOnCollapse)
            foreach (var col in targetObject.GetComponentsInChildren<Collider>())
                col.enabled = false;

        if (disableRenderersOnCollapse)
            foreach (var rend in targetObject.GetComponentsInChildren<Renderer>())
                rend.enabled = false;

        if (destroyAfterTrigger) Destroy(gameObject);
    }
}