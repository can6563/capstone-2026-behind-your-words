using System.Collections;
using UnityEngine;

namespace VisualNovel
{
    /// <summary>아이템 영속 백업 담당(VN 측). 팀원 ItemManager는 GameSession을 모르게 디커플하고,
    /// 그 동기화 책임을 이 컴포넌트가 진다. 플레이어(ItemManager 같은 오브젝트)에 붙인다.
    ///   · 줍기/사용/제거 → ItemManager.OnInventoryChanged → ExportSnapshot을 GameSession에 저장(+디스크 백업).
    ///   · 씬 진입 → ItemManager 초기화 다음 프레임에 GameSession 스냅샷을 ImportSnapshot으로 복원.
    /// 이렇게 하면 ItemManager를 팀 원본으로 덮어써도 '조용한 데이터손실'이 아니라 컴파일에러로 드러난다.</summary>
    [RequireComponent(typeof(ItemManager))]
    public class ItemBackup : MonoBehaviour
    {
        ItemManager im;
        GameSession gs;

        void Awake()
        {
            im = GetComponent<ItemManager>();
        }

        void OnEnable()
        {
            if (im != null) im.OnInventoryChanged += Push;
        }

        void OnDisable()
        {
            if (im != null) im.OnInventoryChanged -= Push;
        }

        void Start()
        {
            gs = Object.FindObjectOfType<GameSession>();
            StartCoroutine(RestoreNextFrame());
        }

        /// <summary>ItemManager.Start(슬롯 초기화)가 끝난 다음 프레임에 복원 → 초기화에 덮이지 않게.</summary>
        IEnumerator RestoreNextFrame()
        {
            yield return null;
            if (gs == null) gs = Object.FindObjectOfType<GameSession>();
            if (im != null && gs != null && !string.IsNullOrEmpty(gs.itemSnapshot))
            {
                im.ImportSnapshot(gs.itemSnapshot);   // 복원은 이벤트를 쏘지 않음(피드백 루프 없음)
                im.UpdateUI();
            }
        }

        /// <summary>인벤토리 변동 시 GameSession에 스냅샷 저장(+디스크 백업).</summary>
        void Push()
        {
            if (gs == null) gs = Object.FindObjectOfType<GameSession>();
            if (im != null && gs != null) gs.SetItemSnapshot(im.ExportSnapshot());
        }
    }
}
