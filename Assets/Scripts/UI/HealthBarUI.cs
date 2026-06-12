using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class HealthBarUI : MonoBehaviour
{
    [Header("Target")]
    [SerializeField] private PlayerHealth targetPlayerHealth;

    [Header("UI")]
    [SerializeField] private Image fillImage;      // Image Type: Filled 로 설정된 빨간 바
    [SerializeField] private TMP_Text percentText; // (선택) 퍼센트 텍스트

    private void OnEnable()
    {
        if (targetPlayerHealth != null)
            targetPlayerHealth.OnHealthChanged += OnHealthChanged;

        Refresh();
    }

    private void OnDisable()
    {
        if (targetPlayerHealth != null)
            targetPlayerHealth.OnHealthChanged -= OnHealthChanged;
    }

    private void OnHealthChanged(float current, float max)
    {
        Refresh();
    }

    private void Refresh()
    {
        if (fillImage == null || targetPlayerHealth == null) return;

        float ratio = targetPlayerHealth.GetNormalizedHp();
        fillImage.fillAmount = ratio;

        if (percentText != null)
            percentText.text = $"{Mathf.RoundToInt(ratio * 100f)}%";
    }
}