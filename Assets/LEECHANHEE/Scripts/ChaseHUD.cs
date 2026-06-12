using UnityEngine;

/// <summary>추격씬 HUD — 좌상단에 '파트너 1명 카드(얼굴+Q스킬 쿨)'만 그린다.
/// 아이템은 팀원 원본 인벤토리 칸(UseItemUI, 아이콘 있음)을 상단에 띄워 쓴다(이 HUD는 안 그림).
/// 기존 5칸 스킬창(characterUI)만 숨김(파트너 카드가 대신). 미니맵=우상단, HP=하단은 안 건드림.</summary>
public class ChaseHUD : MonoBehaviour
{
    static readonly string[] PartnerName = { "카이", "소피아", "미아", "리암", "엘레나" };

    CharacterSkillSystem skill;
    ItemManager items;
    ChaseDialogue cd;
    int P;
    Texture partnerTex;

    GUIStyle nameStyle, qStyle;

    void Start()
    {
        skill = FindObjectOfType<CharacterSkillSystem>();
        items = FindObjectOfType<ItemManager>();
        cd = ChaseDialogue.Instance ?? FindObjectOfType<ChaseDialogue>();
        P = Mathf.Clamp(PlayerPrefs.GetInt("byw_partner_skill", 2), 0, 4);
        if (cd != null && cd.partnerPortraits != null && P < cd.partnerPortraits.Length && cd.partnerPortraits[P] != null)
            partnerTex = cd.partnerPortraits[P].texture;
    }

    // 숨길 것 = 기존 5칸 스킬창만(파트너 카드가 대신). 아이템 칸(SkillItemUI/UseItemUI)은 그대로 보여준다.
    static readonly string[] HidePaths = { "Canvas/CharacterUI/characterUI" };
    readonly GameObject[] toHide = new GameObject[1];

    void Update()
    {
        for (int i = 0; i < HidePaths.Length; i++)
        {
            if (toHide[i] == null) toHide[i] = GameObject.Find(HidePaths[i]);   // 활성일 때만 잡힘
            if (toHide[i] != null && toHide[i].activeSelf) toHide[i].SetActive(false);
        }
    }

    void EnsureStyles()
    {
        if (nameStyle != null) return;
        nameStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold };
        nameStyle.normal.textColor = new Color(0.62f, 0.85f, 1f);
        qStyle = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold };
        qStyle.normal.textColor = Color.white;
    }

    void OnGUI()
    {
        EnsureStyles();

        // ── 좌상단: 파트너 카드 (아이템은 팀원 UseItemUI가 상단에서 따로 보여줌) ──
        float x = 24f, y = 24f, w = 248f, h = 96f;
        GUI.color = new Color(0f, 0f, 0f, 0.55f);
        GUI.Box(new Rect(x, y, w, h), GUIContent.none);
        GUI.color = Color.white;

        if (partnerTex != null) GUI.DrawTexture(new Rect(x + 8, y + 8, 80, 80), partnerTex, ScaleMode.ScaleToFit);
        else { GUI.color = new Color(0.15f, 0.2f, 0.3f); GUI.Box(new Rect(x + 8, y + 8, 80, 80), GUIContent.none); GUI.color = Color.white; }

        GUI.Label(new Rect(x + 98, y + 12, w - 102, 28), PartnerName[P], nameStyle);

        float cur = 0f, max = 10f;
        if (skill != null && skill.characters != null && P < skill.characters.Length && skill.characters[P] != null)
        { cur = skill.characters[P].currentCooldown; max = Mathf.Max(1f, skill.characters[P].maxCooldown); }
        bool ready = cur <= 0.05f;
        qStyle.normal.textColor = ready ? new Color(0.5f, 1f, 0.6f) : new Color(0.9f, 0.9f, 0.9f);
        GUI.Label(new Rect(x + 98, y + 46, w - 102, 26), ready ? "Q  스킬 준비됨" : $"Q  {Mathf.CeilToInt(cur)}s", qStyle);
        // 쿨다운 바
        float barY = y + 76f, barW = w - 110f;
        GUI.color = new Color(1f, 1f, 1f, 0.18f); GUI.Box(new Rect(x + 98, barY, barW, 8), GUIContent.none);
        GUI.color = ready ? new Color(0.45f, 0.85f, 0.55f) : new Color(0.86f, 0.45f, 0.4f);
        GUI.Box(new Rect(x + 98, barY, barW * (ready ? 1f : 1f - cur / max), 8), GUIContent.none);
        GUI.color = Color.white;
        // 아이템은 팀원 인벤토리 칸(UseItemUI)을 상단에 띄워서 보여준다 — 여기선 안 그림.
    }
}
