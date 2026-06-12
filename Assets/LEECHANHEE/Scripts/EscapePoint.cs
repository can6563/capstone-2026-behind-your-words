using System.Collections;
using UnityEngine;

/// <summary>배 근처 반경에 들어오면 "탈출하기 [F]" 프롬프트를 띄우고, F로 탈출을 진행한다.
/// 배부품(requiredItem="All" = 4개)이 있으면 페이드 후 EndingManager로 엔딩 분기. 없으면 안내만.
/// 배(boat_4 등)에 붙인다. 팀원 DockingTrigger의 스웜 스폰은 그대로 두고, 탈출 표시·확정만 담당.</summary>
public class EscapePoint : MonoBehaviour
{
    [Tooltip("탈출 프롬프트가 뜨고 F가 먹는 반경(m).")]
    public float radius = 6f;
    [Tooltip("탈출에 필요한 아이템(ItemManager.HasItemByName). 'All'=배부품 4개. 비우면 조건 없음.")]
    public string requiredItem = "All";
    public float fadeTime = 1.2f;

    Transform player;
    ItemManager playerItems;
    bool escaped;
    GUIStyle style;

    void Start()
    {
        var p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) { player = p.transform; playerItems = p.GetComponent<ItemManager>(); }
    }

    bool InRange => player != null && Vector3.Distance(player.position, transform.position) <= radius;
    bool HasItems => playerItems == null || string.IsNullOrEmpty(requiredItem) || playerItems.HasItemByName(requiredItem);

    void Update()
    {
        if (escaped) return;
        if (player == null) { var p = GameObject.FindGameObjectWithTag("Player"); if (p != null) { player = p.transform; playerItems = p.GetComponent<ItemManager>(); } return; }
        if (!InRange || InputBlocker.IsBlocked) return;

        if (Input.GetKeyDown(KeyCode.F))
        {
            if (!HasItems)   // 부품 부족 → 실패 대사("끄으... 왜 출발을" + 에이바) 후 못 감
            {
                if (ChaseDialogue.Instance != null) ChaseDialogue.Instance.Play("boat_fail");
                return;
            }
            escaped = true;
            if (ChaseDialogue.Instance != null) ChaseDialogue.Instance.Play("boat_ok");   // 성공 대사
            StartCoroutine(EscapeRoutine());
        }
    }

    IEnumerator EscapeRoutine()
    {
        InputBlocker.Block();
        if (ScreenFader.Instance != null) yield return ScreenFader.Instance.FadeIn(fadeTime);

        if (VisualNovel.EndingManager.Instance != null)
            VisualNovel.EndingManager.Instance.PlayEscapeEnding();   // 정답×탈출 분기 → 임시영상 → StartScene
        else
            Time.timeScale = 0f;   // 폴백
    }

    void OnGUI()
    {
        if (escaped || !InRange) return;
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label) { fontSize = 36, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        }
        string msg = HasItems ? "[ F ]  탈출하기" : "배 부품이 더 필요하다…";
        Color col = HasItems ? new Color(1f, 0.95f, 0.5f) : new Color(1f, 0.55f, 0.55f);
        float w = 700, h = 60, x = (Screen.width - w) / 2f, y = Screen.height * 0.70f;
        // 그림자 → 본문
        style.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
        GUI.Label(new Rect(x + 2, y + 2, w, h), msg, style);
        style.normal.textColor = col;
        GUI.Label(new Rect(x, y, w, h), msg, style);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, radius);
    }
}
