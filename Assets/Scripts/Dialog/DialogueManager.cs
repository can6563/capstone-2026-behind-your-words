using System.Collections;
using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class DialogueManager : MonoBehaviour
{
    public static DialogueManager Instance { get; private set; }

    [Header("패널")]
    public GameObject dialoguePanel;

    [Header("UI 요소 (Minimal UI 아닐 때)")]
    public GameObject backgroundGroup;
    public Image backgroundImage;
    public Image leftCharacterImage;
    public Image rightCharacterImage;
    public Image leftDimOverlay;
    public Image rightDimOverlay;

    [Header("텍스트")]
    public TMP_Text speakerNameText;
    public TMP_Text dialogueBodyText;

    [Header("설정")]
    [Range(0f, 1f)] public float dimAlpha = 0.5f;
    public float textSpeed = 0.03f;

    private DialogueLine[] lines;
    private int currentLine = 0;
    private bool isTyping = false;
    private bool dialogueActive = false;
    private Action onDialogueEnd;
    private GamePhase? phaseToSetAfter = null;
    private bool isMinimalMode = false;
    private Sprite defaultLeftSprite;
    private Sprite defaultRightSprite;
    private Coroutine typingCoroutine;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        dialoguePanel.SetActive(false);
    }

    private void Update()
    {
        if (!dialogueActive) return;
        if (Input.GetKeyDown(KeyCode.Space)) OnSpacePressed();
    }

    public void StartDialogue(DialogueData data, Action onEnd = null)
    {
        if (data == null || data.lines.Length == 0) return;
        isMinimalMode = data.useMinimalUI;
        ApplyVisibilityMode();
        if (!isMinimalMode)
        {
            if (backgroundImage != null && data.backgroundImage != null)
                backgroundImage.sprite = data.backgroundImage;
            defaultLeftSprite = data.defaultLeftSprite;
            defaultRightSprite = data.defaultRightSprite;
        }
        phaseToSetAfter = data.changePhaseAfter ? (GamePhase?)data.nextPhase : null;
        BeginDialogue(data.lines, onEnd);
    }

    public void StartDialogue(DialogueLine[] runtimeLines, Sprite bg, Sprite leftChar, Sprite rightChar, Action onEnd = null)
    {
        if (runtimeLines == null || runtimeLines.Length == 0) return;
        isMinimalMode = false;
        ApplyVisibilityMode();
        if (backgroundImage != null && bg != null) backgroundImage.sprite = bg;
        defaultLeftSprite = leftChar;
        defaultRightSprite = rightChar;
        phaseToSetAfter = null;
        BeginDialogue(runtimeLines, onEnd);
    }

    // 외부에서 강제로 대화창 닫기 (콜백 호출 없이 UI만 닫음)
    public void ForceClose()
    {
        if (typingCoroutine != null) StopCoroutine(typingCoroutine);
        dialogueActive = false;
        dialoguePanel.SetActive(false);
        SetOverlayAlpha(leftDimOverlay, 0f);
        SetOverlayAlpha(rightDimOverlay, 0f);
        InputBlocker.Unblock();
        phaseToSetAfter = null;
        onDialogueEnd = null;
    }

    private void ApplyVisibilityMode()
    {
        bool showBackground = !isMinimalMode;
        if (backgroundGroup != null)
            backgroundGroup.SetActive(showBackground);
        else
        {
            if (backgroundImage != null) backgroundImage.gameObject.SetActive(showBackground);
            if (leftCharacterImage != null) leftCharacterImage.gameObject.SetActive(showBackground);
            if (rightCharacterImage != null) rightCharacterImage.gameObject.SetActive(showBackground);
        }
    }

    private void BeginDialogue(DialogueLine[] lineArray, Action onEnd)
    {
        lines = lineArray;
        currentLine = 0;
        onDialogueEnd = onEnd;
        dialogueActive = true;
        dialoguePanel.SetActive(true);
        InputBlocker.Block();
        ShowLine(currentLine);
    }

    private void OnSpacePressed()
    {
        if (isTyping) SkipTyping();
        else
        {
            currentLine++;
            if (currentLine < lines.Length) ShowLine(currentLine);
            else EndDialogue();
        }
    }

    private void ShowLine(int index)
    {
        DialogueLine line = lines[index];
        if (speakerNameText != null) speakerNameText.text = line.speakerName;
        if (!isMinimalMode)
        {
            if (leftCharacterImage != null)
                leftCharacterImage.sprite = line.leftSpriteOverride != null ? line.leftSpriteOverride : defaultLeftSprite;
            if (rightCharacterImage != null)
                rightCharacterImage.sprite = line.rightSpriteOverride != null ? line.rightSpriteOverride : defaultRightSprite;
            UpdateCharacterDim(line.isLeftSpeaker);
        }
        if (typingCoroutine != null) StopCoroutine(typingCoroutine);
        typingCoroutine = StartCoroutine(TypeText(line.dialogueText));
    }

    private IEnumerator TypeText(string text)
    {
        isTyping = true;
        dialogueBodyText.text = "";
        foreach (char c in text)
        {
            dialogueBodyText.text += c;
            yield return new WaitForSeconds(textSpeed);
        }
        isTyping = false;
    }

    private void SkipTyping()
    {
        if (typingCoroutine != null) StopCoroutine(typingCoroutine);
        dialogueBodyText.text = lines[currentLine].dialogueText;
        isTyping = false;
    }

    private void UpdateCharacterDim(bool isLeftSpeaking)
    {
        SetOverlayAlpha(leftDimOverlay, isLeftSpeaking ? 0f : dimAlpha);
        SetOverlayAlpha(rightDimOverlay, isLeftSpeaking ? dimAlpha : 0f);
    }

    private void SetOverlayAlpha(Image overlay, float alpha)
    {
        if (overlay == null) return;
        Color c = overlay.color;
        c.a = alpha;
        overlay.color = c;
        overlay.gameObject.SetActive(alpha > 0f);
    }

    private void EndDialogue()
    {
        dialogueActive = false;
        dialoguePanel.SetActive(false);
        SetOverlayAlpha(leftDimOverlay, 0f);
        SetOverlayAlpha(rightDimOverlay, 0f);
        InputBlocker.Unblock();
        if (phaseToSetAfter.HasValue && GameStateManager.Instance != null)
        {
            GameStateManager.Instance.SetPhase(phaseToSetAfter.Value);
            phaseToSetAfter = null;
        }
        onDialogueEnd?.Invoke();
        onDialogueEnd = null;
    }

    public bool IsDialogueActive => dialogueActive;
}