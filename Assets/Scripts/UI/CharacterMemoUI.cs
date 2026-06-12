using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class CharacterMemoUI : MonoBehaviour
{
    [Header("캐릭터 데이터 (Sofia, Lucas, Mia, Liam, Elena 순서)")]
    public CharacterData[] characters;

    [Header("메모창 패널")]
    public GameObject memoPanel;

    [Header("UI 연결")]
    public Image portraitImage;
    public TMP_Text nameText;
    public TMP_Text infoText;
    public TMP_Text storyText;
    public TMP_InputField memoInput;

    [Header("버튼")]
    public Button saveButton;
    public Button closeButton;

    private int currentOpenIndex = -1;
    private const string MEMO_KEY_PREFIX = "CharacterMemo_";

    private void Start()
    {
        memoPanel.SetActive(false);

        if (saveButton != null) saveButton.onClick.AddListener(SaveMemo);
        if (closeButton != null) closeButton.onClick.AddListener(Close);

        // 메모 입력창에 커서가 올라가면 게임 입력 차단, 벗어나면 해제
        if (memoInput != null)
        {
            memoInput.onSelect.AddListener(_ => InputBlocker.Block());
            memoInput.onDeselect.AddListener(_ => InputBlocker.Unblock());
        }
    }

    public void OnCharacterButtonClicked(int index)
    {
        if (currentOpenIndex == index) { Close(); return; }
        Open(index);
    }

    private void Open(int index)
    {
        if (index < 0 || index >= characters.Length) return;

        if (currentOpenIndex != -1) SaveMemo();

        currentOpenIndex = index;
        CharacterData data = characters[index];

        if (portraitImage != null) portraitImage.sprite = data.portrait;
        if (nameText != null) nameText.text = data.firstName;
        if (infoText != null) infoText.text = FormatInfo(data);
        if (storyText != null) storyText.text = FormatStory(data);
        if (memoInput != null) memoInput.text = LoadMemo(data.firstName);

        memoPanel.SetActive(true);
    }

    private void Close()
    {
        if (currentOpenIndex != -1) SaveMemo();
        currentOpenIndex = -1;
        memoPanel.SetActive(false);
        InputBlocker.Unblock(); // 패널 닫힐 때 반드시 해제
    }

    private string FormatInfo(CharacterData data)
    {
        string result =
            $"<b>나이</b>  {data.age}\n\n" +
            $"<b>직업</b>  {data.job}";

        if (data.hasPassive)
            result += $"\n\n<b>패시브</b>\n{data.passiveDescription}";

        if (data.hasActive)
        {
            string cooldownStr = data.activeCooldown >= 60f
                ? $"{(int)(data.activeCooldown / 60f)}분"
                : $"{(int)data.activeCooldown}초";
            result += $"\n\n<b>액티브</b>  <size=80%>(쿨타임 {cooldownStr})</size>\n{data.activeDescription}";
        }

        return result;
    }

    private string FormatStory(CharacterData data) => $"{data.personality} {data.story}";

    private void SaveMemo()
    {
        if (currentOpenIndex == -1 || memoInput == null) return;
        string key = MEMO_KEY_PREFIX + characters[currentOpenIndex].firstName;
        PlayerPrefs.SetString(key, memoInput.text);
        PlayerPrefs.Save();
    }

    private string LoadMemo(string firstName) =>
        PlayerPrefs.GetString(MEMO_KEY_PREFIX + firstName, "");
}