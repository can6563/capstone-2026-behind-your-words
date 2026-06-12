using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class RegionManager : MonoBehaviour
{
    public static RegionManager Instance { get; private set; }

    [Header("추적할 지역 ID 목록 (5개)")]
    public string[] requiredRegionIds = new string[] {
        "region_1", "region_2", "region_3", "region_4", "region_5"
    };

    [Header("모든 지역 방문 시")]
    public DialogueData hostInviteDialogue;
    public YesNoChoice yesNoChoice;
    public Transform spawnPoint;
    public GameObject player;
    public MovePromptButton movePromptButton; // No 선택 시에만 표시

    private HashSet<string> visited = new HashSet<string>();
    private bool questionAsked = false;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    public void OnRegionVisited(string regionId)
    {
        if (visited.Contains(regionId)) return;
        visited.Add(regionId);
        Debug.Log($"[RegionManager] {regionId} 방문 ({visited.Count}/{requiredRegionIds.Length})");

        if (questionAsked) return;

        if (AllRegionsVisited())
        {
            questionAsked = true;
            StartCoroutine(AskHostQuestion());
        }
    }

    private bool AllRegionsVisited()
    {
        foreach (var id in requiredRegionIds)
            if (!visited.Contains(id)) return false;
        return true;
    }

    private IEnumerator AskHostQuestion()
    {
        // 대화창과 YesNo 동시 표시
        if (hostInviteDialogue != null && DialogueManager.Instance != null)
            DialogueManager.Instance.StartDialogue(hostInviteDialogue, null);

        if (yesNoChoice != null)
            yesNoChoice.Show(OnYes, OnNo);

        yield break;
    }

    private void OnYes()
    {
        // 대화창 강제 닫기
        DialogueManager.Instance?.ForceClose();
        StartCoroutine(MoveToSpawn());
    }

    private void OnNo()
    {
        // No 선택 시에만 이동하기 버튼 표시
        if (movePromptButton != null)
            movePromptButton.Show(() =>
            {
                DialogueManager.Instance?.ForceClose();
                StartCoroutine(MoveToSpawn());
            });
    }

    public IEnumerator MoveToSpawn()
    {
        if (movePromptButton != null) movePromptButton.Hide();

        if (ScreenFader.Instance != null && ScreenFader.Instance.blackScreen != null)
            yield return ScreenFader.Instance.FadeIn();

        if (player != null && spawnPoint != null)
        {
            Rigidbody rb = player.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.velocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.position = spawnPoint.position;
            }
            player.transform.position = spawnPoint.position;
            player.transform.rotation = spawnPoint.rotation;
        }

        if (ScreenFader.Instance != null && ScreenFader.Instance.blackScreen != null)
            yield return ScreenFader.Instance.FadeOut();

        GameStateManager.Instance?.SetPhase(GamePhase.BeforeBriefing);
    }
}