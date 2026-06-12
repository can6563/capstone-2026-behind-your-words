using UnityEngine;
using UnityEngine.AI;

/// <summary>지하실 안전 — 거리 기반 아님. LockBox(지하실 금고)가 이벤트로 호출한다.
///   · 금고에 처음 F(미션 시작) → HideAva(): 에이바 사라짐(미션 집중).
///   · 미션 실패 / 성공으로 끝남 → ShowAvaNearby(): 지하실 오브젝트 근처에서 에이바 재등장(추격 재개).
/// 이 컴포넌트를 지하실 오브젝트(Capsule)에 붙이면 그 위치 근처에서 에이바가 등장한다.</summary>
public class BunkerSafeZone : MonoBehaviour
{
    public static BunkerSafeZone Instance;
    [Tooltip("추격 괴물(NPC/HM). 비우면 런타임에 자동 탐색.")]
    public GameObject ava;

    void Awake() { Instance = this; }
    void Start() { if (ava == null) ava = GameObject.Find("NPC/HM"); }

    /// <summary>미션 시작(F) → 에이바 사라짐.</summary>
    public void HideAva()
    {
        if (ava == null) ava = GameObject.Find("NPC/HM");
        if (ava != null) ava.SetActive(false);
        Debug.Log($"[SafeZone] HideAva — ava={(ava != null ? ava.name : "NULL")}");
    }

    /// <summary>미션 끝(실패/성공) → 지하실 오브젝트 근처에서 에이바 재등장.</summary>
    public void ShowAvaNearby()
    {
        if (ava == null) ava = GameObject.Find("NPC/HM");
        if (ava == null) { Debug.LogWarning("[SafeZone] ShowAvaNearby — ava NULL! (NPC/HM 못찾음)"); return; }
        if (!ava.activeSelf) ava.SetActive(true);

        // 지하실 오브젝트 옆 → NavMesh 스냅(반경 점점 키워서 반드시 바닥에 안착).
        Vector3 spot = transform.position + new Vector3(2.5f, 0.5f, 2.5f);
        bool snapped = false;
        foreach (float radius in new[] { 6f, 15f, 30f, 60f })
            if (NavMesh.SamplePosition(spot, out var hit, radius, NavMesh.AllAreas)) { spot = hit.position; snapped = true; break; }

        ava.transform.position = spot;
        var ag = ava.GetComponent<NavMeshAgent>();
        if (ag != null && ag.isOnNavMesh) ag.Warp(spot);
        Debug.Log($"[SafeZone] ShowAvaNearby — 에이바 등장 @{spot} (navmesh스냅={snapped}, active={ava.activeSelf})");
    }
}
