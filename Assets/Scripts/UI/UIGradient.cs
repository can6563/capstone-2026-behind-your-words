using UnityEngine;
using UnityEngine.UI;

// 💡 플레이 버튼을 누르지 않아도 에디터 화면에서 실시간으로 텍스처가 변합니다!
[ExecuteAlways]
[RequireComponent(typeof(RawImage))]
public class UIGradient : MonoBehaviour
{
    public Color mainColor = new Color(0, 0, 0, 0.8f);
    public Color edgeColor = new Color(0, 0, 0, 0f);

    [Range(0f, 1f)]
    public float fadeStartPoint = 0.8f;

    private Texture2D tex;

    void OnEnable()
    {
        GenerateTexture();
    }

    // 인스펙터에서 값을 수정할 때마다 즉시 실행됨
    void OnValidate()
    {
        GenerateTexture();
    }

    void GenerateTexture()
    {
        // 100픽셀짜리 가로로 긴 도화지(텍스처)를 만듭니다.
        if (tex == null)
        {
            tex = new Texture2D(100, 1);
            tex.wrapMode = TextureWrapMode.Clamp;
        }

        // 100개의 픽셀을 하나하나 검사하면서 직접 색을 칠합니다.
        for (int i = 0; i < 100; i++)
        {
            float t = i / 100f;

            // 지정한 지점(예: 80%) 전까지는 무조건 mainColor로 꽉꽉 채움!
            Color c = t <= fadeStartPoint ? mainColor :
                      Color.Lerp(mainColor, edgeColor, (t - fadeStartPoint) / (1f - fadeStartPoint));

            tex.SetPixel(i, 0, c);
        }
        tex.Apply(); // 칠한 픽셀 저장

        // RawImage에 방금 그린 텍스처를 덮어씌웁니다.
        RawImage rawImage = GetComponent<RawImage>();
        if (rawImage != null)
        {
            rawImage.texture = tex;
        }
    }
}