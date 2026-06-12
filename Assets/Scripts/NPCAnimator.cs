using UnityEngine;

[RequireComponent(typeof(Animator))]
public class NPCAnimator : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Animator animator;
    [Tooltip("속도를 측정할 대상. 비워두면 자기 자신의 Transform을 사용")]
    [SerializeField] private Transform target;

    [Header("Animation Thresholds")]
    [Tooltip("이 속도 이상이면 걷기 시작")]
    [SerializeField] private float walkThreshold = 0.1f;
    [Tooltip("이 속도 이상이면 뛰기로 전환")]
    [SerializeField] private float runThreshold = 3f;
    [Tooltip("Animator Float 보간 시간 (부드럽게 전환)")]
    [SerializeField] private float animDampTime = 0.1f;

    [Header("State (Auto Managed)")]
    [SerializeField] private float currentSpeed;
    [SerializeField] private bool isDead = false;

    // 외부에서 속도를 직접 넣어주고 싶을 때 사용
    private float? externalSpeed = null;

    // 위치 추적용 (Transform 이동 방식 자동 감지)
    private Vector3 lastPosition;

    // Animator 파라미터 해시
    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int IsMovingHash = Animator.StringToHash("isMoving");
    private static readonly int IsRunningHash = Animator.StringToHash("isRunning");
    private static readonly int DieTriggerHash = Animator.StringToHash("Die");

    private void Awake()
    {
        if (animator == null) animator = GetComponent<Animator>();
        if (target == null) target = transform;
        lastPosition = target.position;
    }

    private void Update()
    {
        if (isDead) return;

        // 속도 계산: 외부에서 값을 넣어줬으면 그걸 사용, 아니면 위치 변화로 계산
        if (externalSpeed.HasValue)
        {
            currentSpeed = externalSpeed.Value;
        }
        else
        {
            Vector3 delta = target.position - lastPosition;
            delta.y = 0f; // 수평 속도만 측정
            currentSpeed = delta.magnitude / Time.deltaTime;
            lastPosition = target.position;
        }

        UpdateAnimator();
    }

    private void UpdateAnimator()
    {
        if (animator == null) return;

        bool isMoving = currentSpeed > walkThreshold;
        bool isRunning = currentSpeed > runThreshold;

        // Float 방식 (Blend Tree나 Float 조건용)
        animator.SetFloat(SpeedHash, currentSpeed, animDampTime, Time.deltaTime);

        // Bool 방식 (상태 분기용)
        animator.SetBool(IsMovingHash, isMoving);
        animator.SetBool(IsRunningHash, isRunning);
    }

    // ==========================================
    // 외부 호출용 함수들
    // ==========================================

    /// <summary>
    /// 외부에서 속도값을 직접 전달 (NavMeshAgent.velocity.magnitude 등)
    /// 호출하지 않으면 Transform 위치 변화로 자동 계산
    /// </summary>
    public void SetSpeed(float speed)
    {
        externalSpeed = speed;
    }

    /// <summary>
    /// 외부 속도 입력 해제 → 다시 Transform 자동 감지로 돌아감
    /// </summary>
    public void ClearExternalSpeed()
    {
        externalSpeed = null;
    }

    /// <summary>
    /// 죽는 모션 발동
    /// </summary>
    public void Die()
    {
        if (isDead) return;
        isDead = true;

        if (animator != null)
        {
            // 죽을 때는 이동 애니메이션 끄기
            animator.SetFloat(SpeedHash, 0f);
            animator.SetBool(IsMovingHash, false);
            animator.SetBool(IsRunningHash, false);

            // Die Trigger 발동
            animator.SetTrigger(DieTriggerHash);
        }

        Debug.Log($" [{gameObject.name}] 사망 애니메이션 발동");
    }

    /// <summary>
    /// 부활 / 리셋 (필요 시)
    /// </summary>
    public void Revive()
    {
        isDead = false;
        if (animator != null) animator.ResetTrigger(DieTriggerHash);
    }
}