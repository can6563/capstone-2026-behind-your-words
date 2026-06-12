using UnityEngine;
using System.Collections;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(CapsuleCollider))]
public class PlayerMovement : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform orientation;
    [SerializeField] private Animator animator;

    [Header("Move (Speed & Feel)")]
    [SerializeField] private float walkSpeed = 5f;
    [SerializeField] private float runSpeed = 8f;
    [SerializeField] private float groundAcceleration = 15f;
    [SerializeField] private float groundDeceleration = 20f;
    [SerializeField] private float airControl = 3f;

    [Header("Rotation")]
    [SerializeField] private float rotationSpeed = 15f;

    [Header("Jump & Gravity")]
    [SerializeField] private float jumpForce = 7f;
    [SerializeField] private float extraGravity = 15f;
    [SerializeField] private float stickToGroundForce = 10f;
    [SerializeField] private float coyoteTime = 0.15f;

    [Header("Ground Check")]
    [SerializeField] private LayerMask groundMask;
    [SerializeField] private float maxSlopeAngle = 45f;

    [Header("Animation")]
    [SerializeField] private float walkThreshold = 0.1f;
    [SerializeField] private float runThreshold = 7f;

    [Header("States (Auto Managed)")]
    public bool isAiming = false;
    public bool isOperating = false;
    public Transform operateTarget;

    [Header("Trap States")]
    public bool isSnared = false;
    public bool isHallucinating = false;

    private Rigidbody rb;
    private CapsuleCollider capsule;
    private Vector2 moveInput;
    private bool jumpPressed;
    public bool isRunning;
    private bool isMoving;
    private float horizontalSpeed;
    private bool isGrounded;
    private bool isOnSlope;
    private bool jumpConsumed;
    private Vector3 slopeNormal = Vector3.up;
    private float lastGroundedTime = -999f;
    private float lastJumpTime = -999f;
    private Vector3 lastLookDirection;

    private float speedMultiplier = 1f;
    private int clickCountToFree = 0;
    private WaitForSeconds hallucinationWait = new WaitForSeconds(10f);

    private static readonly int PlayerSpeedHash = Animator.StringToHash("PlayerSpeed");
    private static readonly int IsMovingHash = Animator.StringToHash("isMoving");
    private static readonly int IsRunningHash = Animator.StringToHash("isRunning");

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        capsule = GetComponent<CapsuleCollider>();

        if (animator == null) animator = GetComponentInChildren<Animator>();

        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        rb.drag = 0f;
    }

    private void Update()
    {
        if (InputBlocker.IsBlocked)
        {
            moveInput = Vector2.zero; // ★ Doc 2의 수정 유지
            return;
        }

        if (isSnared)
        {
            if (Input.GetMouseButtonDown(0))
            {
                clickCountToFree++;
                if (clickCountToFree >= 30)
                {
                    isSnared = false;
                    Debug.Log("30번 클릭으로 탈출!");
                }
            }
            return;
        }

        if (isOperating) return;

        moveInput.x = Input.GetAxisRaw("Horizontal");
        moveInput.y = Input.GetAxisRaw("Vertical");

        if (isHallucinating)
        {
            moveInput.x = -moveInput.x;
            moveInput.y = -moveInput.y;
        }

        moveInput = Vector2.ClampMagnitude(moveInput, 1f);
        isRunning = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        HandleCrouch();

        if (Input.GetKeyDown(KeyCode.Space)) jumpPressed = true;

        Vector3 currentMoveDir = GetMoveDirection();
        if (currentMoveDir.sqrMagnitude > 0.001f)
            lastLookDirection = currentMoveDir.normalized;
    }

    private void FixedUpdate()
    {
        CheckGroundAndSlope();

        if (isSnared)
        {
            ApplyExtraGravity();
            ApplyGroundStick();
            UpdateAnimation();
            return;
        }

        if (isOperating && operateTarget != null)
        {
            Vector3 lookDir = (operateTarget.position - transform.position).normalized;
            lookDir.y = 0f;
            RotateTowards(lookDir);
            ApplyExtraGravity();
            ApplyGroundStick();
            UpdateAnimation();
            return;
        }

        Vector3 moveDirection = GetMoveDirection();

        if (isAiming && orientation != null)
        {
            Vector3 aimDir = orientation.forward;
            aimDir.y = 0f;
            RotateTowards(aimDir.normalized);
            if (aimDir.sqrMagnitude > 0.001f)
                lastLookDirection = aimDir.normalized;
        }
        else
        {
            if (moveInput.sqrMagnitude > 0.01f)
                RotateTowards(lastLookDirection);
        }

        ApplyMovement(moveDirection);
        ApplyJump();
        ApplyExtraGravity();
        ApplyGroundStick();
        UpdateAnimation();
    }

    private void UpdateAnimation()
    {
        Vector3 horizontalVel = new Vector3(rb.velocity.x, 0f, rb.velocity.z);
        horizontalSpeed = horizontalVel.magnitude;

        if (isSnared || isOperating)
        {
            horizontalSpeed = 0f;
            isMoving = false;
        }
        else
        {
            isMoving = horizontalSpeed > walkThreshold;
        }

        bool isRunningNow = horizontalSpeed > runThreshold;

        if (animator == null) return;

        animator.SetFloat(PlayerSpeedHash, horizontalSpeed, 0.1f, Time.deltaTime);
        animator.SetBool(IsMovingHash, isMoving);
        animator.SetBool(IsRunningHash, isRunningNow);
    }

    private Vector3 GetMoveDirection()
    {
        Vector3 forward = orientation != null ? orientation.forward : Vector3.forward;
        Vector3 right = orientation != null ? orientation.right : Vector3.right;
        forward.y = 0f; right.y = 0f;
        forward.Normalize(); right.Normalize();
        Vector3 moveDir = forward * moveInput.y + right * moveInput.x;
        if (moveDir.sqrMagnitude > 1f) moveDir.Normalize();
        return moveDir;
    }

    private void RotateTowards(Vector3 lookDirection)
    {
        if (lookDirection.sqrMagnitude < 0.0001f) return;
        lookDirection.y = 0f;
        Quaternion targetRotation = Quaternion.LookRotation(lookDirection, Vector3.up);
        rb.MoveRotation(Quaternion.Slerp(rb.rotation, targetRotation, rotationSpeed * Time.fixedDeltaTime));
    }

    private void ApplyMovement(Vector3 moveDirection)
    {
        float targetSpeed = moveDirection.magnitude > 0.01f ? (isRunning ? runSpeed : walkSpeed) : 0f;
        targetSpeed *= speedMultiplier * slowMultiplier * (isCrouching ? crouchSpeedMult : 1f);

        Vector3 targetVelocity = moveDirection * targetSpeed;
        if (isOnSlope) targetVelocity = Vector3.ProjectOnPlane(targetVelocity, slopeNormal);

        Vector3 currentVelocity = isOnSlope
            ? Vector3.ProjectOnPlane(rb.velocity, slopeNormal)
            : new Vector3(rb.velocity.x, 0f, rb.velocity.z);

        Vector3 velocityDiff = targetVelocity - currentVelocity;
        float rate = isGrounded ? (targetSpeed > 0f ? groundAcceleration : groundDeceleration) : airControl;
        rb.AddForce(velocityDiff * rate, ForceMode.Acceleration);
    }

    private void ApplyJump()
    {
        if (!jumpPressed) return;
        jumpPressed = false;
        bool canUseCoyote = Time.time <= lastGroundedTime + coyoteTime;
        bool canJump = (isGrounded || canUseCoyote) && !jumpConsumed;
        if (!canJump) return;
        jumpConsumed = true;
        isGrounded = false;
        isOnSlope = false;
        lastJumpTime = Time.time;
        Vector3 velocity = rb.velocity;
        velocity.y = 0f;
        rb.velocity = velocity;
        rb.AddForce(Vector3.up * jumpForce, ForceMode.Impulse);
    }

    private void ApplyExtraGravity()
    {
        if (!isGrounded) rb.AddForce(Vector3.down * extraGravity, ForceMode.Acceleration);
    }

    private void ApplyGroundStick()
    {
        if (isGrounded && !jumpConsumed && rb.velocity.y <= 0f)
            rb.AddForce(Vector3.down * stickToGroundForce, ForceMode.Acceleration);
    }

    private void CheckGroundAndSlope()
    {
        float scaleY = Mathf.Abs(transform.lossyScale.y);
        float scaleX = Mathf.Abs(transform.lossyScale.x);
        float scaleZ = Mathf.Abs(transform.lossyScale.z);
        float radius = capsule.radius * Mathf.Max(scaleX, scaleZ);
        float halfHeight = Mathf.Max(capsule.height * 0.5f * scaleY, radius);
        Vector3 bottomCenter = transform.TransformPoint(capsule.center) - transform.up * (halfHeight - radius);
        Vector3 checkOrigin = bottomCenter + Vector3.down * 0.05f;

        isGrounded = Physics.CheckSphere(checkOrigin, radius, groundMask, QueryTriggerInteraction.Ignore);
        isOnSlope = false;
        slopeNormal = Vector3.up;

        if (isGrounded && Physics.Raycast(checkOrigin + Vector3.up * 0.1f, Vector3.down, out RaycastHit hit, radius + 0.3f, groundMask))
        {
            float slopeAngle = Vector3.Angle(hit.normal, Vector3.up);
            if (slopeAngle <= maxSlopeAngle)
            {
                isOnSlope = slopeAngle > 0.1f;
                slopeNormal = hit.normal;
                lastGroundedTime = Time.time;
            }
            else isGrounded = false;
        }

        if (isGrounded && Time.time > lastJumpTime + 0.2f) jumpConsumed = false;
    }

    // ==========================================
    // 외부 호출 메서드
    // ==========================================
    public void TeleportTo(Vector3 targetPosition)
    {
        transform.position = targetPosition;
        if (rb != null)
        {
            rb.position = targetPosition;
            rb.velocity = Vector3.zero;
        }
    }

    public void ApplyAdrenaline(float multiplier, float duration)
    {
        StartCoroutine(AdrenalineRoutine(multiplier, duration));
    }

    private IEnumerator AdrenalineRoutine(float multiplier, float duration)
    {
        float elapsed = 0f;
        while (elapsed < 0.2f)
        {
            elapsed += Time.deltaTime;
            speedMultiplier = Mathf.Lerp(1f, multiplier, elapsed / 0.2f);
            yield return null;
        }
        speedMultiplier = multiplier;
        yield return new WaitForSeconds(duration);
        elapsed = 0f;
        while (elapsed < 0.2f)
        {
            elapsed += Time.deltaTime;
            speedMultiplier = Mathf.Lerp(multiplier, 1f, elapsed / 0.2f);
            yield return null;
        }
        speedMultiplier = 1f;
    }

    // 앉기(Ctrl) — 1인칭 자세 낮추기. 카메라 높이 낮추고 이동 느리게. 모든 씬 공통.
    [Header("앉기(Ctrl)")]
    public KeyCode crouchKey = KeyCode.LeftControl;
    public float crouchSpeedMult = 0.5f;
    public float crouchCamHeight = 0.9f;
    [HideInInspector] public bool isCrouching;
    float _standCamHeight = -1f;
    FirstPersonCamera _fpCam;

    void HandleCrouch()
    {
        isCrouching = Input.GetKey(crouchKey) || Input.GetKey(KeyCode.RightControl);
        if (_fpCam == null)
        {
            _fpCam = orientation != null ? orientation.GetComponent<FirstPersonCamera>() : null;
            if (_fpCam == null) _fpCam = FindObjectOfType<FirstPersonCamera>();
            if (_fpCam != null && _standCamHeight < 0f) _standCamHeight = _fpCam.heightOffset;
        }
        if (_fpCam != null && _standCamHeight >= 0f)
            _fpCam.heightOffset = Mathf.Lerp(_fpCam.heightOffset, isCrouching ? crouchCamHeight : _standCamHeight, Time.deltaTime * 10f);
        if (isCrouching) isRunning = false;
    }

    // 피격 둔화 — adrenaline(speedMultiplier)과 독립된 배수. 연속 피격 시 지속시간 갱신.
    private float slowMultiplier = 1f;
    private Coroutine slowCo;
    public void ApplySlow(float multiplier, float duration)
    {
        slowMultiplier = Mathf.Clamp01(multiplier);
        if (slowCo != null) StopCoroutine(slowCo);
        slowCo = StartCoroutine(SlowRoutine(duration));
    }
    private IEnumerator SlowRoutine(float duration)
    {
        yield return new WaitForSeconds(duration);
        slowMultiplier = 1f;
        slowCo = null;
    }

    public void ApplyVineSnare()
    {
        isSnared = true;
        clickCountToFree = 0;
        if (rb != null) rb.velocity = Vector3.zero;
    }

    public void ApplyHallucination()
    {
        StartCoroutine(HallucinationRoutine());
    }

    private IEnumerator HallucinationRoutine()
    {
        isHallucinating = true;
        yield return hallucinationWait;
        isHallucinating = false;
    }

    public void ClearAllStatusEffects()
    {
        isSnared = false;
        isHallucinating = false;
        Debug.Log("모든 상태이상 해제.");
    }
}