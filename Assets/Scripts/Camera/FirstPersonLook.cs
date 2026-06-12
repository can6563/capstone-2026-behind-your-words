using UnityEngine;

public class FirstPersonLook : MonoBehaviour
{
    [Header("Mouse Settings")]
    public float mouseSensitivity = 300f;
    public Transform playerBody;

    private float xRotation = 0f;

    void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void Update()
    {
        // 메모창 입력 중이거나 마우스 자유 모드면 카메라 회전 안 함
        if (InputBlocker.IsBlocked || CameraManager.IsMouseFree) return;

        float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity * Time.deltaTime;
        float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity * Time.deltaTime;

        xRotation -= mouseY;
        xRotation = Mathf.Clamp(xRotation, -90f, 90f);

        transform.localRotation = Quaternion.Euler(xRotation, 0f, 0f);
        playerBody.Rotate(Vector3.up * mouseX);
    }
}