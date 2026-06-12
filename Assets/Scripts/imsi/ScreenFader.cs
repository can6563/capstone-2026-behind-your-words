using System.Collections;
using System;
using UnityEngine;
using UnityEngine.UI;

// Canvas에 있는 Black Screen Image에 부착
public class ScreenFader : MonoBehaviour
{
    public static ScreenFader Instance { get; private set; }

    [Header("Fade Image (검은 전체화면 Image)")]
    public Image blackScreen;

    [Header("기본 페이드 시간")]
    public float defaultDuration = 1.0f;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    // 화면을 검게 (alpha 0 → 1)
    public IEnumerator FadeIn(float duration = -1f)
    {
        if (blackScreen == null) { Debug.LogWarning("[ScreenFader] blackScreen이 연결되지 않았습니다!"); yield break; }
        float d = duration > 0 ? duration : defaultDuration;
        blackScreen.gameObject.SetActive(true);
        yield return FadeAlpha(0f, 1f, d);
    }

    // 화면을 밝게 (alpha 1 → 0)
    public IEnumerator FadeOut(float duration = -1f)
    {
        if (blackScreen == null) { Debug.LogWarning("[ScreenFader] blackScreen이 연결되지 않았습니다!"); yield break; }
        float d = duration > 0 ? duration : defaultDuration;
        yield return FadeAlpha(1f, 0f, d);
        blackScreen.gameObject.SetActive(false);
    }

    // 페이드인 → 콜백 → 페이드아웃
    public IEnumerator FadeTransition(Action onBlack, float fadeInDuration = -1f, float holdSeconds = 0.1f, float fadeOutDuration = -1f)
    {
        yield return FadeIn(fadeInDuration);
        onBlack?.Invoke();
        yield return new WaitForSecondsRealtime(holdSeconds);
        yield return FadeOut(fadeOutDuration);
    }

    private IEnumerator FadeAlpha(float from, float to, float duration)
    {
        float t = 0f;
        SetAlpha(from);
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            SetAlpha(Mathf.Lerp(from, to, t / duration));
            yield return null;
        }
        SetAlpha(to);
    }

    private void SetAlpha(float alpha)
    {
        if (blackScreen == null) return;
        Color c = blackScreen.color;
        c.a = alpha;
        blackScreen.color = c;
    }
}