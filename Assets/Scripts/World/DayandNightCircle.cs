using UnityEngine;

public class DayAndNightCircle : MonoBehaviour
{
    [Header("Directional Lights")]
    [SerializeField] private Light sunLight;      // ³· (ÅÂ¾ç)
    [SerializeField] private Light nightLight;    // ¹ã (´Þºû/¾ß°£ Á¶¸í)

    [Header("Current State")]
    [SerializeField] private bool isDay = true;   // ÇöÀç ³·ÀÎÁö ¿©ºÎ

    private void Start()
    {
        
        ApplyLightState();
    }
    public void SetDay()
    {
        isDay = true;
        ApplyLightState();
    }
    public void SetNight()
    {
        isDay = false;
        ApplyLightState();
    }
    public void ToggleDayNight()
    {
        isDay = !isDay;
        ApplyLightState();
    }
    private void ApplyLightState()
    {
        if (sunLight != null)
            sunLight.gameObject.SetActive(isDay);

        if (nightLight != null)
            nightLight.gameObject.SetActive(!isDay);
    }


    public bool IsDay => isDay;
}