using UnityEngine;

/// <summary>지하실 클리어 후 선착장(boat_4) 안내 — '빡빡한 복도 투명벽' 대신:
///   · 목적지(선착장)를 빛기둥(빔) + 바닥 빨강 디스크로 '강조'(미니맵에도 빨간 점).
///   · 투명벽은 '반대로 너무 멀어질 때만' — 선착장 기준 (출발~선착장 거리 + 여유) 밖으로 나가면 되민다.
///     평소 길찾기는 자유롭게. 잘못된 방향으로 크게 새면 파트너가 "거긴 길 아니야! 이쪽, 빨리!!"(wrong).
/// MansionBarrier.Cleared일 때만 작동.</summary>
public class DockPathGuide : MonoBehaviour
{
    [Tooltip("선착장(목적지). 비우면 boat_4 자동.")]
    public Transform dock;
    [Tooltip("지하창고(출발). 비우면 Capsule 자동.")]
    public Transform basement;
    [Tooltip("선착장에서 '출발지 거리 + 이 여유(m)'보다 멀어지면(반대로 감) 막는다. 크게 잡아 느슨하게.")]
    public float strayMargin = 30f;
    [Tooltip("선착장 반경 이 안에선 안내 해제(도착 직전 자유).")]
    public float dockReleaseRadius = 14f;
    [Tooltip("목적지 강조(빛기둥+디스크) 생성.")]
    public bool showMarker = true;

    Transform player;
    float lastWrong = -999f;
    GameObject markerRoot;

    void Start()
    {
        // boat_4는 클라이맥스 전까지 DockingTrigger가 비활성해 둬서 GameObject.Find로 안 잡힌다 →
        // 비활성이어도 찾도록 EscapePoint(=boat_4에 붙음)로 폴백 검색.
        if (dock == null)
        {
            var d = GameObject.Find("boat_4");
            if (d != null) dock = d.transform;
            else { var ep = FindObjectOfType<EscapePoint>(true); if (ep != null) dock = ep.transform; }
        }
        if (basement == null) { var b = GameObject.Find("Capsule"); if (b != null) basement = b.transform; }
        var p = GameObject.FindGameObjectWithTag("Player"); if (p != null) player = p.transform;
    }

    void Update()
    {
        if (!MansionBarrier.Cleared) return;
        if (markerRoot == null && showMarker && dock != null) CreateMarker();
        if (player == null) { var p = GameObject.FindGameObjectWithTag("Player"); if (p != null) player = p.transform; return; }
        if (dock == null || basement == null) return;

        Vector3 a = Flat(basement.position), b = Flat(dock.position), pl = Flat(player.position);
        float plToDock = Vector3.Distance(pl, b);
        if (plToDock <= dockReleaseRadius) return;                       // 코앞이면 자유

        float allow = Vector3.Distance(a, b) + strayMargin;             // 출발~선착장 + 여유 = 허용 반경
        if (plToDock > allow)
        {
            // 반대로/너무 멀어짐 → 선착장 중심 반경 allow 구로 부드럽게 되민다.
            Vector3 dir = pl - b; dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return;
            Vector3 clamped = b + dir.normalized * allow;
            clamped.y = player.position.y;
            var rb = player.GetComponent<Rigidbody>();
            if (rb != null) { rb.velocity = Vector3.zero; rb.position = clamped; }
            player.position = clamped;

            if (Time.time > lastWrong + 5f)
            {
                lastWrong = Time.time;
                if (ChaseDialogue.Instance != null) ChaseDialogue.Instance.Play("wrong");
            }
        }
    }

    void CreateMarker()
    {
        markerRoot = new GameObject("[DockMarker]");
        markerRoot.transform.position = dock.position;

        // ① 바닥 빨강 디스크(미니맵에 빨간 점 + 바닥 테두리 느낌)
        var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        disc.name = "DiscMarker";
        var dc = disc.GetComponent<Collider>(); if (dc != null) Destroy(dc);
        disc.transform.SetParent(markerRoot.transform);
        disc.transform.position = dock.position + Vector3.up * 0.4f;
        disc.transform.localScale = new Vector3(8f, 0.12f, 8f);
        Paint(disc, new Color(1f, 0.15f, 0.15f));

        // ② 빛기둥(목적지 강조) — 멀리서도 보이게
        var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        beam.name = "BeamMarker";
        var bc = beam.GetComponent<Collider>(); if (bc != null) Destroy(bc);
        beam.transform.SetParent(markerRoot.transform);
        beam.transform.position = dock.position + Vector3.up * 14f;
        beam.transform.localScale = new Vector3(1.1f, 14f, 1.1f);
        Paint(beam, new Color(1f, 0.85f, 0.3f));
    }

    static void Paint(GameObject go, Color c)
    {
        var r = go.GetComponent<Renderer>();
        if (r == null) return;
        var sh = Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
        var m = new Material(sh) { color = c };
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    void OnDrawGizmosSelected()
    {
        if (dock == null) return;
        Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.5f);
        float r = basement != null ? Vector3.Distance(Flat(basement.position), Flat(dock.position)) + strayMargin : strayMargin;
        Gizmos.DrawWireSphere(dock.position, r);
    }
}
