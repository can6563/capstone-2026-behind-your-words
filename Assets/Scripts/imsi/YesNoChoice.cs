using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class YesNoChoice : MonoBehaviour
{
    [Header("직접 연결")]
    public Image yesImage;
    public Image noImage;
    public TMP_Text yesText;
    public TMP_Text noText;

    [Header("색상 / 크기")]
    public Color selectedColor = Color.yellow;
    public Color normalColor = Color.white;
    public float selectedSize = 50f;
    public float normalSize = 36f;

    private Action onYes, onNo;
    private bool active = false;
    private int current = 0;

    private void Awake() { SetChildrenVisible(false); }

    private void Update()
    {
        if (!active) return;
        if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.RightArrow))
        {
            current = 1 - current;
            Refresh();
        }
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space))
            Confirm();
    }

    public void Show(Action yes, Action no)
    {
        onYes = yes; onNo = no;
        current = 0;
        active = true;

        Transform parent = transform.parent;
        while (parent != null && parent.GetComponent<Canvas>() == null)
        {
            parent.gameObject.SetActive(true);
            parent = parent.parent;
        }
        gameObject.SetActive(true);
        SetChildrenVisible(true);
        Refresh();
    }

    public void Hide()
    {
        active = false;
        SetChildrenVisible(false);
        gameObject.SetActive(false);
    }

    private void Confirm()
    {
        Hide();
        if (current == 0) onYes?.Invoke();
        else onNo?.Invoke();
    }

    private void SetChildrenVisible(bool show)
    {
        if (yesImage != null) yesImage.gameObject.SetActive(show);
        if (noImage != null) noImage.gameObject.SetActive(show);
        if (yesText != null) yesText.gameObject.SetActive(show);
        if (noText != null) noText.gameObject.SetActive(show);
    }

    private void Refresh()
    {
        if (yesImage != null) yesImage.color = current == 0 ? selectedColor : normalColor;
        if (noImage != null) noImage.color = current == 1 ? selectedColor : normalColor;
        if (yesText != null) { yesText.color = current == 0 ? selectedColor : normalColor; yesText.fontSize = current == 0 ? selectedSize : normalSize; }
        if (noText != null) { noText.color = current == 1 ? selectedColor : normalColor; noText.fontSize = current == 1 ? selectedSize : normalSize; }
    }
}