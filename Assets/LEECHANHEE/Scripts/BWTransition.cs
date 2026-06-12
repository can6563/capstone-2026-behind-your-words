using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>화면 전체 흑백(그레이스케일) 전환 — URP Color Adjustments(채도 -100)를 Volume weight로 페이드.
/// 밤 처형·에이바 각성 같은 연출을 '씬 전환되듯' 흑백으로 감쌀 때 쓴다. 런타임에 Volume·프로필을 직접 만들어 에셋 불필요.
///   BWTransition.Instance.Fade(true)  → 컬러 → 흑백
///   BWTransition.Instance.Fade(false) → 흑백 → 컬러
/// 카메라에 Post Processing이 꺼져 있으면 자동으로 켠다.</summary>
[DefaultExecutionOrder(-50)]
public class BWTransition : MonoBehaviour
{
    public static BWTransition Instance;

    [Tooltip("흑백 전환 기본 시간(초).")]
    public float defaultDuration = 0.6f;

    Volume volume;
    ColorAdjustments color;
    Coroutine routine;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
        Build();
    }

    void Build()
    {
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        color = profile.Add<ColorAdjustments>(true);
        color.saturation.overrideState = true;
        color.saturation.value = -100f;            // weight 1일 때 완전 흑백

        volume = gameObject.GetComponent<Volume>() ?? gameObject.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 100f;
        volume.weight = 0f;
        volume.profile = profile;

        EnsurePostProcessing();
    }

    /// <summary>메인 카메라(및 모든 카메라)에 Post Processing 켜기 — 안 켜면 Volume이 안 먹는다.</summary>
    public void EnsurePostProcessing()
    {
        foreach (var cam in Camera.allCameras)
        {
            var data = cam.GetUniversalAdditionalCameraData();
            if (data != null) data.renderPostProcessing = true;
        }
    }

    /// <summary>즉시 흑백 정도 설정(0=컬러, 1=완전 흑백).</summary>
    public void SetGray(float weight01)
    {
        if (volume != null) volume.weight = Mathf.Clamp01(weight01);
    }

    /// <summary>흑백(on=true) / 컬러(on=false)로 페이드. duration<=0이면 기본값.</summary>
    public void Fade(bool on, float duration = -1f)
    {
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(FadeRoutine(on ? 1f : 0f, duration > 0f ? duration : defaultDuration));
    }

    public IEnumerator FadeRoutine(float target, float duration)
    {
        if (volume == null) yield break;
        EnsurePostProcessing();
        float from = volume.weight, t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            volume.weight = Mathf.Lerp(from, target, t / duration);
            yield return null;
        }
        volume.weight = target;
    }
}
