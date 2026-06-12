using UnityEngine;

public class ThirdPersonCamera : MonoBehaviour
{
    [Header("Target & Settings")]
    public Transform target;
    public float mouseSensitivity = 600f;
    public float distance = 4f;
    public float heightOffset = 1.5f;
    public Vector2 pitchMinMax = new Vector2(-40, 85);

    [Header("Player Status")]
    public PlayerMovement playerStatus;

    private float yaw;
    private float pitch;

    void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void LateUpdate()
    {
        if (target == null) return;

        // 메모창 입력 중이거나 마우스 자유 모드면 카메라 회전 안 함
        if (InputBlocker.IsBlocked || CameraManager.IsMouseFree) return;
        if (playerStatus != null && playerStatus.isSnared) return;

        yaw += Input.GetAxis("Mouse X") * mouseSensitivity * Time.deltaTime;
        pitch -= Input.GetAxis("Mouse Y") * mouseSensitivity * Time.deltaTime;
        pitch = Mathf.Clamp(pitch, pitchMinMax.x, pitchMinMax.y);

        transform.eulerAngles = new Vector3(pitch, yaw);
        transform.position = target.position - transform.forward * distance + Vector3.up * heightOffset;
    }
}