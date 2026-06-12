using UnityEngine;

public class ScreenshotCapture : MonoBehaviour
{
    void Update()
    {
        if (Input.GetKeyDown(KeyCode.F12))
        {
            string filename = Application.dataPath + $"/Screenshots/Screenshot_{System.DateTime.Now:yyyyMMdd_HHmmss}.png";
      

            ScreenCapture.CaptureScreenshot(filename, 4);
            Debug.Log($"Ω∫≈©∏∞º¶ ¿˙¿Âµ : {filename}");
        }
    }
}