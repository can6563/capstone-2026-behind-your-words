using UnityEngine;
using UnityEngine.EventSystems;

namespace VisualNovel
{
    /// <summary>창(패널)을 드래그로 옮긴다. raycastTarget이 켜진 배경 이미지에 붙이면
    /// 그 빈 영역을 잡고 끌 수 있다(자식 버튼·스크롤은 각자 처리). 일지/소지품 등 비교용 창 이동에 쓴다.</summary>
    public class VnDraggableWindow : MonoBehaviour, IDragHandler
    {
        public RectTransform target;   // 움직일 대상(비우면 자기 자신)
        Canvas canvas;

        void Awake()
        {
            if (target == null) target = transform as RectTransform;
            canvas = GetComponentInParent<Canvas>();
        }

        public void OnDrag(PointerEventData e)
        {
            if (target == null) return;
            float s = (canvas != null && canvas.scaleFactor > 0f) ? canvas.scaleFactor : 1f;
            target.anchoredPosition += e.delta / s;   // 화면 픽셀 → 캔버스 단위 보정
        }
    }
}
