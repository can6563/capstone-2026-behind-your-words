using System;
using UnityEngine;
using UnityEngine.UI;

// "아니오" 선택 후 화면 우측에 떠있는 "이동하기" 버튼
public class MovePromptButton : MonoBehaviour
{
    [Header("UI")]
    public GameObject buttonObject;   // 버튼 GameObject
    public Button button;             // Button 컴포넌트

    private Action onClickAction;

    private void Awake()
    {
        if (buttonObject != null) buttonObject.SetActive(false);
        if (button != null) button.onClick.AddListener(OnClicked);
    }

    public void Show(Action onClick)
    {
        onClickAction = onClick;
        if (buttonObject != null) buttonObject.SetActive(true);
    }

    public void Hide()
    {
        if (buttonObject != null) buttonObject.SetActive(false);
        onClickAction = null;
    }

    private void OnClicked()
    {
        Hide();
        onClickAction?.Invoke();
    }
}
