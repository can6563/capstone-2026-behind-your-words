using System.Collections;
using UnityEngine;
using TMPro;

// 지역 이름을 화면에 잠깐 띄우는 UI
// Canvas 위 RegionNameUI 오브젝트에 부착
public class RegionNameUI : MonoBehaviour
{
    public static RegionNameUI Instance { get; private set; }

    [Header("UI 연결")]
    public CanvasGroup canvasGroup;
    public TMP_Text regionNameText;

    [Header("표시 설정")]
    public float fadeInDuration = 0.6f;
    public float holdDuration = 2.0f;
    public float fadeOutDuration = 0.8f;

    private Coroutine currentRoutine;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        canvasGroup.alpha = 0f;
    }

    public void ShowRegionName(string regionName)
    {
        if (currentRoutine != null) StopCoroutine(currentRoutine);
        currentRoutine = StartCoroutine(ShowRoutine(regionName));
    }

    private IEnumerator ShowRoutine(string regionName)
    {
        regionNameText.text = regionName;

        // 페이드 인
        yield return FadeAlpha(0f, 1f, fadeInDuration);

        // 유지
        yield return new WaitForSeconds(holdDuration);

        // 페이드 아웃
        yield return FadeAlpha(1f, 0f, fadeOutDuration);

        currentRoutine = null;
    }

    private IEnumerator FadeAlpha(float from, float to, float duration)
    {
        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            canvasGroup.alpha = Mathf.Lerp(from, to, t / duration);
            yield return null;
        }
        canvasGroup.alpha = to;
    }
}
