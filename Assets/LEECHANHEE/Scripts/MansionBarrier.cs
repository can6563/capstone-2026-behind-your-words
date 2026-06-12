using UnityEngine;

/// <summary>저택을 원형 투명벽으로 가둔다 — 지하실 미션을 클리어하기 전엔 이 원 밖으로 못 나간다.
/// 벽에 닿으면(원 밖으로 나가려 하면) 되밀고 "여기 왜 막혀있어?" 대사를 띄운다.
/// LockBox(지하실 금고) 클리어 시 Unlock() → 벽이 뚫려 선착장까지 갈 수 있다.
/// 이 컴포넌트를 저택 중심(스폰 근처)에 두고 radius를 타이트하게 조절한다.</summary>
public class MansionBarrier : MonoBehaviour
{
    public static MansionBarrier Instance;

    [Tooltip("원형 벽 반경(m). 타이트하게.")]
    public float radius = 45f;
    [Tooltip("벽에 막혔을 때 대사.")]
    public string blockedLine = "여기 왜 막혀있어?";
    [Tooltip("이미 뚫렸는가(미션 클리어).")]
    public bool unlocked;

    Transform player;
    float lastLine = -999f;
    float showUntil = -1f;
    GUIStyle style;

    void Awake() { Instance = this; Cleared = false; }   // 새 추격 시작 시 클리어 플래그 리셋(에디터 도메인 잔존 방지)
    void Start() { var p = GameObject.FindGameObjectWithTag("Player"); if (p != null) player = p.transform; }

    void Update()
    {
        if (player == null) { var p = GameObject.FindGameObjectWithTag("Player"); if (p != null) player = p.transform; return; }
        if (unlocked) return;

        Vector3 flat = player.position - transform.position; flat.y = 0f;
        if (flat.magnitude > radius)
        {
            // 원 안으로 되밀기(소프트 벽)
            Vector3 clamped = transform.position + flat.normalized * radius;
            clamped.y = player.position.y;
            var rb = player.GetComponent<Rigidbody>();
            if (rb != null) { rb.velocity = Vector3.zero; rb.position = clamped; }
            player.position = clamped;

            // 막힘 → 파트너·에이바 대사(비차단). 너무 자주 안 뜨게 6초 간격.
            if (Time.time > lastLine + 6f) { lastLine = Time.time; if (ChaseDialogue.Instance != null) ChaseDialogue.Instance.Play("wall"); }
        }
    }

    /// <summary>지하실 미션 클리어됨? (2차 길안내·미니맵 마커가 이 플래그를 본다.)</summary>
    public static bool Cleared;

    /// <summary>지하실 미션 클리어 → 벽 해제. 선착장까지 추격 가능.</summary>
    public void Unlock() { unlocked = true; Cleared = true; }

    void OnGUI()
    {
        if (Time.time > showUntil) return;
        if (style == null)
            style = new GUIStyle(GUI.skin.label) { fontSize = 30, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = true };
        float w = 800, h = 60, x = (Screen.width - w) / 2f, y = Screen.height * 0.68f;
        style.normal.textColor = new Color(0f, 0f, 0f, 0.7f);
        GUI.Label(new Rect(x + 2, y + 2, w, h), blockedLine, style);
        style.normal.textColor = Color.white;
        GUI.Label(new Rect(x, y, w, h), blockedLine, style);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.6f);
        Gizmos.DrawWireSphere(transform.position, radius);
    }
}
