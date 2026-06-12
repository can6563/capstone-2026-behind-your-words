using UnityEngine;

public class CameraManager : MonoBehaviour
{
    [Header("Cameras")]
    public GameObject firstPersonCamera;
    public GameObject dialogueCamera;

    // 카메라 회전만 막는 플래그 - 게임 진행에는 영향 없음
    public static bool IsMouseFree { get; private set; } = false;

    void Start()
    {
        EnableFirstPersonView();
    }

    void Update()
    {
        if (InputBlocker.IsBlocked) return;

        // L키: 마우스만 자유/고정 토글 (게임은 계속 진행)
        if (Input.GetKeyDown(KeyCode.L))
        {
            IsMouseFree = !IsMouseFree;
            Cursor.lockState = IsMouseFree ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = IsMouseFree;
        }

        // T키: 1인칭 ↔ 3인칭 전환 (자유 모드 해제)
        if (Input.GetKeyDown(KeyCode.T))
        {
            IsMouseFree = false;
            if (firstPersonCamera != null && firstPersonCamera.activeInHierarchy)
                EnableDialogueView();
            else
                EnableFirstPersonView();
        }
    }

    public void EnableFirstPersonView()
    {
        IsMouseFree = false;
        if (firstPersonCamera != null) firstPersonCamera.SetActive(true);
        if (dialogueCamera != null) dialogueCamera.SetActive(false);

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    public void EnableDialogueView()
    {
        IsMouseFree = false;
        if (firstPersonCamera != null) firstPersonCamera.SetActive(false);
        if (dialogueCamera != null) dialogueCamera.SetActive(true);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }
}