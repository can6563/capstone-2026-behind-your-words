using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class FinalEscapeUI : MonoBehaviour
{
    [Header("좌측 슬롯")]
    public Image leftPortrait;   // Mask 안에 있는 Image - fullBodyImage 들어감
    public TMP_Text leftNameText;

    [Header("우측 슬롯")]
    public Image rightPortrait;  // Mask 안에 있는 Image - fullBodyImage 들어감
    public TMP_Text rightNameText;

    [Header("캐릭터 데이터 (5명 전부)")]
    public CharacterData[] characterDatas;

    [Header("대화")]
    public DialogueData finalDialogue;

    [Header("색상/크기")]
    public Color selectedColor = Color.yellow;
    public Color normalColor = Color.white;
    public float selectedSize = 50f;
    public float normalSize = 36f;

    private bool active = false;
    private int current = 0; // 0=좌, 1=우
    private string[] aliveNames = new string[2];
    private Action<string> onSelected;

    private void Awake() { gameObject.SetActive(false); }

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

    public void Show(List<string> aliveCharacters, Action<string> onVote)
    {
        onSelected = onVote;
        current = 0;

        aliveNames[0] = aliveCharacters.Count > 0 ? aliveCharacters[0] : "";
        aliveNames[1] = aliveCharacters.Count > 1 ? aliveCharacters[1] : "";

        SetSlot(leftPortrait, leftNameText, aliveNames[0]);
        SetSlot(rightPortrait, rightNameText, aliveNames[1]);

        active = true;
        gameObject.SetActive(true);
        Refresh();

        if (finalDialogue != null && DialogueManager.Instance != null)
            DialogueManager.Instance.StartDialogue(finalDialogue, null);
    }

    public void Hide()
    {
        active = false;
        gameObject.SetActive(false);
    }

    private void SetSlot(Image portrait, TMP_Text nameText, string charName)
    {
        bool hasChar = !string.IsNullOrEmpty(charName);
        if (portrait != null) portrait.gameObject.SetActive(hasChar);
        if (nameText != null) { nameText.gameObject.SetActive(hasChar); nameText.text = charName; }
        if (!hasChar || portrait == null) return;

        foreach (var data in characterDatas)
        {
            if (data != null && data.firstName == charName && data.fullBodyImage != null)
            {
                portrait.sprite = data.fullBodyImage;
                break;
            }
        }
    }

    private void Confirm()
    {
        if (string.IsNullOrEmpty(aliveNames[current])) return;
        string selected = aliveNames[current];
        Hide();
        onSelected?.Invoke(selected);
    }

    private void Refresh()
    {
        if (leftPortrait != null) leftPortrait.color = current == 0 ? Color.white : new Color(0.6f, 0.6f, 0.6f);
        if (leftNameText != null) { leftNameText.color = current == 0 ? selectedColor : normalColor; leftNameText.fontSize = current == 0 ? selectedSize : normalSize; }
        if (rightPortrait != null) rightPortrait.color = current == 1 ? Color.white : new Color(0.6f, 0.6f, 0.6f);
        if (rightNameText != null) { rightNameText.color = current == 1 ? selectedColor : normalColor; rightNameText.fontSize = current == 1 ? selectedSize : normalSize; }
    }
}