using UnityEngine;

namespace VisualNovel
{
    /// <summary>3D 씬에서 내 대화(VisualNovelBootstrap)가 떠 있는 동안 3D 플레이어/카메라 입력을 막고
    /// 커서를 풀어 내 UI를 쓸 수 있게 한다. 저쪽의 정적 InputBlocker를 사용(이동·FPS카메라·아이템 전부 차단).
    /// VisualNovelBootstrap과 같은 GameObject에 붙인다. (Bootstrap 자체는 InputBlocker를 참조하지 않아 포터블 유지)</summary>
    [RequireComponent(typeof(VisualNovelBootstrap))]
    public class Vn3DDialogueGuard : MonoBehaviour
    {
        VisualNovelBootstrap bootstrap;
        bool blocked;

        void Awake() { bootstrap = GetComponent<VisualNovelBootstrap>(); }

        void LateUpdate()
        {
            // 대화뿐 아니라 밤 지목·일지·소지품 등 내 2D UI가 하나라도 떠 있으면 3D 멈춤(카메라 고정).
            bool active = bootstrap != null && bootstrap.IsModalActive;

            if (active && !blocked) { InputBlocker.Block(); blocked = true; }
            else if (!active && blocked) { InputBlocker.Unblock(); blocked = false; }

            // 대화 중엔 FPS가 매 프레임 잠그는 커서를 LateUpdate에서 도로 푼다(내 UI 클릭/타이핑 가능).
            if (active)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        void OnDisable() { if (blocked) { InputBlocker.Unblock(); blocked = false; } }
    }
}
