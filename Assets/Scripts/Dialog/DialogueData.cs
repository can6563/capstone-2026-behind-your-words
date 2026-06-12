using UnityEngine;

[CreateAssetMenu(fileName = "New Dialogue", menuName = "BTW/Dialogue Data")]
public class DialogueData : ScriptableObject
{
    [Header("표시 모드")]
    public bool useMinimalUI = false;   // ✅ 체크하면 하단 대화창만 표시 (배경/캐릭터 숨김)

    [Header("배경 이미지")]
    public Sprite backgroundImage;

    [Header("기본 캐릭터 이미지 (라인에 따로 지정 안 하면 이걸 사용)")]
    public Sprite defaultLeftSprite;
    public Sprite defaultRightSprite;

    [Header("대화 종료 후 전환할 게임 단계 (선택)")]
    public bool changePhaseAfter = false;
    public GamePhase nextPhase;

    [Header("대화 라인")]
    public DialogueLine[] lines;
}

[System.Serializable]
public class DialogueLine
{
    public string speakerName;
    [TextArea(2, 5)]
    public string dialogueText;
    public bool isLeftSpeaker;

    [Header("이 라인 전용 스프라이트 (비워두면 기본 이미지 유지)")]
    public Sprite leftSpriteOverride;
    public Sprite rightSpriteOverride;
}