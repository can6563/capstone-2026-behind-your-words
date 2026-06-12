using System.Collections;
using UnityEngine;

// 밤 나레이션 - 화면 검은 상태에서 대화창만 표시
// DayNightManager에서 호출
public class NightNarrationUI : MonoBehaviour
{
    public static NightNarrationUI Instance { get; private set; }

    [Header("밤 나레이션 대화 목록 (날짜별)")]
    public DialogueData[] narrationByDay; // 인덱스 0 = 1일차 밤

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    // DayNightManager에서 투표 완료 후 호출
    public IEnumerator PlayNarration(int day, System.Action onFinished)
    {
        int idx = day - 1;
        if (idx < 0 || idx >= narrationByDay.Length || narrationByDay[idx] == null)
        {
            onFinished?.Invoke();
            yield break;
        }

        // 화면 검게 유지한 채로 대화창만 표시 (useMinimalUI=true 권장)
        bool done = false;
        DialogueManager.Instance?.StartDialogue(narrationByDay[idx], () => done = true);
        yield return new WaitUntil(() => done);

        onFinished?.Invoke();
    }
}