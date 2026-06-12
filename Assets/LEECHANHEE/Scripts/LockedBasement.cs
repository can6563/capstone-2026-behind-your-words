using UnityEngine;

/// <summary>SCENE1/2의 잠긴 지하실 — 콜라이더(투명벽)로 진입을 막고, 가까이 가면 나레이션 지문을 띄운다.
/// "굳게 닫힌 문. 왜인지 익숙한 지하실이다." 지하실 입구(문)에 붙여 BoxCollider로 통로를 막는다.</summary>
[RequireComponent(typeof(Collider))]
public class LockedBasement : MonoBehaviour
{
    [TextArea] public string narration = "굳게 닫힌 문. 왜인지 익숙한 지하실이다.";
    [Tooltip("이 거리 안으로 다가오면 나레이션 표시(m).")]
    public float narrationRadius = 5f;
    public float showSeconds = 3.5f;

    Transform player;
    GUIStyle style;
    float showUntil = -1f;
    float cooldownUntil = -1f;

    void Reset()
    {
        var c = GetComponent<Collider>();
        if (c != null) c.isTrigger = false;   // 투명벽: 막는다(트리거 아님)
    }

    void Start()
    {
        var p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) player = p.transform;
    }

    void Update()
    {
        if (player == null) { var p = GameObject.FindGameObjectWithTag("Player"); if (p != null) player = p.transform; return; }
        if (Time.time < cooldownUntil) return;
        if (Vector3.Distance(player.position, transform.position) <= narrationRadius)
        {
            showUntil = Time.time + showSeconds;
            cooldownUntil = Time.time + showSeconds + 1.5f;   // 연속 도배 방지
        }
    }

    void OnGUI()
    {
        if (Time.time > showUntil) return;
        if (style == null)
            style = new GUIStyle(GUI.skin.label) { fontSize = 30, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Italic, wordWrap = true };
        float w = 820, h = 80, x = (Screen.width - w) / 2f, y = Screen.height * 0.70f;
        style.normal.textColor = new Color(0f, 0f, 0f, 0.7f);
        GUI.Label(new Rect(x + 2, y + 2, w, h), narration, style);
        style.normal.textColor = new Color(0.88f, 0.88f, 0.93f);
        GUI.Label(new Rect(x, y, w, h), narration, style);
    }
}
