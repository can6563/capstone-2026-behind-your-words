using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class NightVoteUI : MonoBehaviour
{
    [System.Serializable]
    public class CharacterSlot
    {
        public string characterName;
        public Image portraitImage;
        public TMP_Text nameText;
        public GameObject deadMark;
    }

    [Header("캐릭터 슬롯 (5개)")]
    public CharacterSlot[] slots;

    [Header("주최자 나레이션 대화 (useMinimalUI=true)")]
    public DialogueData voteDialogue;

    [Header("색상")]
    public Color selectedNameColor = Color.yellow;
    public Color normalNameColor = Color.white;
    public Color deadNameColor = new Color(0.5f, 0.5f, 0.5f);

    [Header("크기")]
    public float selectedSize = 50f;
    public float normalSize = 36f;

    private bool active = false;
    private int current = 0;
    private Action<string> onSelected;
    private HashSet<string> deadSet = new HashSet<string>();

    private void Awake() { gameObject.SetActive(false); }

    private void Update()
    {
        if (!active) return;
        if (Input.GetKeyDown(KeyCode.LeftArrow)) Navigate(-1);
        if (Input.GetKeyDown(KeyCode.RightArrow)) Navigate(+1);
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space)) Confirm();
    }

    public void Show(List<string> deadCharacters, Action<string> onVote)
    {
        deadSet = new HashSet<string>(deadCharacters);
        onSelected = onVote;
        current = GetFirstAlive();
        active = true;
        gameObject.SetActive(true);
        Refresh();

        if (voteDialogue != null && DialogueManager.Instance != null)
            DialogueManager.Instance.StartDialogue(voteDialogue, null);
    }

    public void Hide()
    {
        active = false;
        gameObject.SetActive(false);
    }

    private void Navigate(int dir)
    {
        int next = current;
        for (int i = 0; i < slots.Length; i++)
        {
            next = (next + dir + slots.Length) % slots.Length;
            if (!deadSet.Contains(slots[next].characterName)) break;
        }
        current = next;
        Refresh();
    }

    private void Confirm()
    {
        if (deadSet.Contains(slots[current].characterName)) return;
        string selected = slots[current].characterName;
        Hide();
        onSelected?.Invoke(selected);
    }

    private int GetFirstAlive()
    {
        for (int i = 0; i < slots.Length; i++)
            if (!deadSet.Contains(slots[i].characterName)) return i;
        return 0;
    }

    private void Refresh()
    {
        for (int i = 0; i < slots.Length; i++)
        {
            var slot = slots[i];
            bool isDead = deadSet.Contains(slot.characterName);
            bool isSelected = (i == current);

            if (slot.nameText != null)
            {
                slot.nameText.color = isDead ? deadNameColor : (isSelected ? selectedNameColor : normalNameColor);
                slot.nameText.fontSize = isSelected && !isDead ? selectedSize : normalSize;
            }

            if (slot.portraitImage != null)
            {
                if (isDead)
                    // 죽은 캐릭터: 어둡고 채도 없는 회색
                    slot.portraitImage.color = new Color(0.35f, 0.35f, 0.35f, 1f);
                else if (isSelected)
                    // 선택된 캐릭터: 원본 컬러
                    slot.portraitImage.color = Color.white;
                else
                    // 미선택: 흑백 흉내 (채도 낮춤)
                    slot.portraitImage.color = new Color(0.6f, 0.6f, 0.6f, 1f);
            }

            if (slot.deadMark != null)
                slot.deadMark.SetActive(isDead);
        }
    }
}