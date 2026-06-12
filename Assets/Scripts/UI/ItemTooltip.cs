using UnityEngine;
using UnityEngine.UI;
using TMPro;

// explainImage 오브젝트에 붙이는 스크립트
public class ItemTooltip : MonoBehaviour
{
    [Header("UI 연결")]
    public Image itemImage;       // explainImage > ExplaneImage
    public TMP_Text  descriptionText; // explainImage > Text (Legacy)

    private void Start()
    {
        gameObject.SetActive(false);
    }

    public void Show(Sprite icon, string description)
    {
        if (itemImage != null)       itemImage.sprite = icon;
        if (descriptionText != null) descriptionText.text = description;
        gameObject.SetActive(true);
    }

    public void Hide()
    {
        gameObject.SetActive(false);
    }
}
