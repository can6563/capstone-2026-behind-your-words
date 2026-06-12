using UnityEngine;

public class MinimapCamera : MonoBehaviour
{
    [Header("타겟 설정")]
    public Transform target;       // 플레이어
    public Transform mainCamera;   // 마우스로 회전하는 메인 카메라

    [Header("카메라 설정")]
    public float height = 20f;       // 플레이어 위 높이
    public float cameraSize = 30f;   // 직교 카메라 범위

    [Header("미니맵 아이콘")]
    public Transform minimapIcon;    // 플레이어 위치에 표시할 아이콘
    public float iconHeight = 2f;    // 플레이어 위에 띄울 높이

    private Camera minimapCam;

    void Awake()
    {
        minimapCam = GetComponent<Camera>();
        minimapCam.orthographic = true;
        minimapCam.orthographicSize = cameraSize;
    }

    void LateUpdate()
    {
        if (target == null || mainCamera == null) return;

        // 1. 카메라 위치: 플레이어 바로 위
        transform.position = new Vector3(
            target.position.x,
            target.position.y + height,
            target.position.z
        );

        // 2. 카메라 회전: 메인 카메라의 Y축 회전만 따라감
        float cameraYaw = mainCamera.eulerAngles.y;
        transform.rotation = Quaternion.Euler(90f, cameraYaw, 0f);

        // 3. 미니맵 아이콘 위치/회전: 플레이어 위에 고정
        if (minimapIcon != null)
        {
            minimapIcon.position = new Vector3(
                target.position.x,
                target.position.y + iconHeight,
                target.position.z
            );
            minimapIcon.rotation = Quaternion.Euler(90f, cameraYaw, 0f);
        }
    }
}
