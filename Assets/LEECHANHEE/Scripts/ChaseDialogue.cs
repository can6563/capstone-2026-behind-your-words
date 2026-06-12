using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>추격씬 비차단 대사창 — 비트(투명벽/지하실/선착장/배) + 사망에서 파트너·에이바 대사를 순서대로 띄운다.
/// 클릭으로 안 넘기고 한 줄당 lineSeconds(약 2초) 보여주고 자동으로 사라진다(3D 몰입 유지).
/// ★대사 패널은 SCENE2(VisualNovelUI) 규격을 그대로 복제한다 — 하단 풀폭 패널 + 좌측 프로필칸 + 이름표 + 본문 박스.</summary>
public class ChaseDialogue : MonoBehaviour
{
    public static ChaseDialogue Instance;
    public float lineSeconds = 2.0f;

    [Header("프로필 (인덱스: 0카이 1소피아 2미아 3리암 4엘레나) — 에디터에서 연결")]
    public Sprite[] partnerPortraits = new Sprite[5];   // 파트너 5명 프로필
    public Sprite avaPortrait;                          // 에이바(각성 관리인) 프로필

    static readonly string[] PartnerName = { "카이", "소피아", "미아", "리암", "엘레나" };

    // 비트별 파트너 대사 [0=카이 1=소피아 2=미아 3=리암 4=엘레나]
    static readonly string[] Wall = { "젠장, 일단 돌아서라도", "뭠,므무머뭐뭐... 막 막혔?", "뭐뭐야 아저씨? 여기 막혔는데", "제길, 뭐야 막혔잖아", "어어?? 지나갈 수가 없다고" };
    static readonly string[] Basement = { "얼른 움직이시죠.", "빨리! 빨리 가요 우리", "아저씨! 빨리 선착장으로!", "형씨 꿈틀대지마!", "얼른 움직여요! 돌아가기로 했잖아" };
    static readonly string[] Dock = { "조금만 더 힘내시죠. 배에 타면 모든 게 끝입니다", "다리에 힘이... 빨리 가요 배로!", "아저씨! 배! 빨리 배!", "하핫, 괴물새끼 배에만 타면 무조건 따돌려주지", "얼른 배로 가요. 어서요!" };
    static readonly string[] BoatOk = { "얼른요!", "얼른 손 잡아요 빨리!", "아저씨, 얼른 내 손을", "꿈틀대지마! 얼른 잡아!", "지금이에요. 빨리 손 잡아요" };
    static readonly string[] Death = { "지켜주지 못해서 죄송합니다....", "무서워요.. 얼른 일어나 제발", "아저씨... 아저씨 나 추워", "하아... 씨발.. 끝이라니", "끄으.... 미안해여" };
    // 잘못된 길로 새면(2차 투명벽) — 같은 톤으로 옳은 길 유도
    static readonly string[] Wrong = { "거긴 길 아니야! 이쪽으로, 빨리 쫓아온다고!!", "아, 아니 거기 아냐! 이쪽! 빨리!!", "아저씨 거기 아니야! 이쪽! 쫓아온다고!!", "어딜 가! 길 그쪽 아니야, 빨리!!", "그쪽 아니에요! 이쪽! 빨리, 와요!!" };

    // ── SCENE2(VisualNovelUI) 팔레트 그대로 ──
    static readonly Color BoxBg    = new Color(0.06f, 0.07f, 0.10f, 0.92f);
    static readonly Color PanelBg  = new Color(0.04f, 0.05f, 0.08f, 0.95f);
    static readonly Color SlotBg   = new Color(0.10f, 0.12f, 0.16f, 0.92f);
    static readonly Color Accent   = new Color(0.62f, 0.78f, 0.90f, 1f);   // 파트너(파랑)
    static readonly Color AvaAccent= new Color(0.90f, 0.40f, 0.40f, 1f);   // 에이바(빨강)
    static readonly Color NameInk  = new Color(0.05f, 0.06f, 0.09f);

    Canvas canvas; CanvasGroup cg;
    Image nameBg; Text nameText; Image portrait; Text lineT;
    Image boxAccent; Image panelAccent;
    Font font;
    Coroutine playing;

    void Awake() { Instance = this; Build(); }

    int P => Mathf.Clamp(PlayerPrefs.GetInt("byw_partner_skill", 2), 0, 4);

    /// <summary>비트 재생: wall / basement / dock / boat_ok / boat_fail / death</summary>
    public void Play(string beat)
    {
        var seq = new List<(string, string)>();
        switch (beat)
        {
            case "wall":      seq.Add((PartnerName[P], Wall[P]));  seq.Add(("에이바", "말했잖아. 너흰 모두 끝이라고")); break;
            case "basement":  seq.Add(("에이바", "어딜 가려고!!")); seq.Add((PartnerName[P], Basement[P])); break;
            case "dock":      seq.Add(("에이바", "설마 행복한 상상이라도 했나? 너흰 끝이다!")); seq.Add((PartnerName[P], Dock[P])); break;
            case "boat_ok":   seq.Add((PartnerName[P], BoatOk[P])); break;
            case "boat_fail": seq.Add((PartnerName[P], "끄으.... 왜 출발을")); seq.Add(("에이바", "말했잖아 못 살아간다고....")); break;
            case "death":     seq.Add((PartnerName[P], Death[P])); break;
            case "wrong":     seq.Add((PartnerName[P], Wrong[P])); break;
            default: return;
        }
        if (playing != null) StopCoroutine(playing);
        playing = StartCoroutine(PlaySeq(seq));
    }

    IEnumerator PlaySeq(List<(string, string)> seq)
    {
        foreach (var (spk, ln) in seq)
        {
            bool ava = spk == "에이바";
            Color ac = ava ? AvaAccent : Accent;
            nameText.text = spk;
            nameBg.color = ac;                                  // 이름표 박스색으로 화자 구분(SCENE2 규격 유지)
            if (boxAccent != null) boxAccent.color = ac;
            if (panelAccent != null) panelAccent.color = ac;
            lineT.text = ln;
            lineT.fontStyle = ava ? FontStyle.Italic : FontStyle.Normal;
            lineT.color = ava ? new Color(0.86f, 0.80f, 0.82f) : Color.white;
            SetPortrait(ava);
            yield return Fade(0f, 1f, 0.3f);
            yield return new WaitForSeconds(lineSeconds);
            yield return Fade(1f, 0f, 0.35f);
        }
        playing = null;
    }

    IEnumerator Fade(float a, float b, float d)
    {
        float t = 0f;
        while (t < d) { t += Time.unscaledDeltaTime; cg.alpha = Mathf.Lerp(a, b, t / d); yield return null; }
        cg.alpha = b;
    }

    void SetPortrait(bool ava)
    {
        if (portrait == null) return;
        Sprite sp = ava ? avaPortrait : (partnerPortraits != null && P < partnerPortraits.Length ? partnerPortraits[P] : null);
        portrait.sprite = sp;
        portrait.color = sp != null ? Color.white : new Color(1, 1, 1, 0f);   // 없으면 슬롯 배경만 보임(SCENE2 동일)
    }

    // ───────────────────────── SCENE2 규격 그대로 빌드 ─────────────────────────
    void Build()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");

        var canvasGO = NewUI("[ChaseDialogue]", transform);
        canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        var scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        var root = NewUI("Group", canvasGO.transform);
        cg = root.AddComponent<CanvasGroup>();
        cg.alpha = 0f; cg.blocksRaycasts = false; cg.interactable = false;
        Stretch(root.GetComponent<RectTransform>());
        var p = root.transform;

        // ① 하단 풀폭 패널 (SCENE2 BottomPanel)
        var panel = NewUI("BottomPanel", p);
        panel.AddComponent<Image>().color = PanelBg;
        var prt = panel.GetComponent<RectTransform>();
        prt.anchorMin = new Vector2(0, 0); prt.anchorMax = new Vector2(1, 0); prt.pivot = new Vector2(0.5f, 0);
        prt.offsetMin = new Vector2(20, 8); prt.offsetMax = new Vector2(-20, 312);
        panelAccent = MakeLine(panel.transform);

        // ② 좌측 프로필 슬롯 (SCENE2 PortraitSlot) — 비어 있어도 자리가 보인다.
        var slot = NewUI("PortraitSlot", p);
        slot.AddComponent<Image>().color = SlotBg;
        var srt = slot.GetComponent<RectTransform>();
        srt.pivot = new Vector2(0, 0); srt.anchorMin = srt.anchorMax = new Vector2(0, 0);
        srt.sizeDelta = new Vector2(200, 196); srt.anchoredPosition = new Vector2(40, 96);
        var poGO = NewUI("Portrait", slot.transform);
        portrait = poGO.AddComponent<Image>(); portrait.preserveAspect = true;
        portrait.color = new Color(1, 1, 1, 0f); Stretch(poGO.GetComponent<RectTransform>());

        // ③ 이름표 (SCENE2 NamePlate) — 프로필 바로 아래
        var nameGO = NewUI("NamePlate", p);
        nameBg = nameGO.AddComponent<Image>(); nameBg.color = Accent;
        var nrt = nameGO.GetComponent<RectTransform>();
        nrt.pivot = new Vector2(0, 0); nrt.anchorMin = nrt.anchorMax = new Vector2(0, 0);
        nrt.sizeDelta = new Vector2(200, 40); nrt.anchoredPosition = new Vector2(40, 52);
        nameText = MakeText(nameGO.transform, "이름", 26, TextAnchor.MiddleCenter, FontStyle.Bold);
        nameText.color = NameInk; Stretch(nameText.rectTransform);

        // ④ 본문 박스 (SCENE2 DialogueBox)
        var box = NewUI("DialogueBox", p);
        box.AddComponent<Image>().color = BoxBg;
        var brt = box.GetComponent<RectTransform>();
        brt.anchorMin = new Vector2(0, 0); brt.anchorMax = new Vector2(1, 0);
        brt.offsetMin = new Vector2(256, 92); brt.offsetMax = new Vector2(-36, 296);
        boxAccent = MakeLine(box.transform);
        lineT = MakeText(box.transform, "", 32, TextAnchor.UpperLeft, FontStyle.Normal);
        lineT.color = Color.white;
        var drt = lineT.rectTransform;
        drt.anchorMin = new Vector2(0, 0); drt.anchorMax = new Vector2(1, 1);
        drt.offsetMin = new Vector2(34, 26); drt.offsetMax = new Vector2(-34, -34);
    }

    Image MakeLine(Transform parent)
    {
        var line = NewUI("AccentLine", parent);
        var img = line.AddComponent<Image>(); img.color = Accent;
        var lrt = line.GetComponent<RectTransform>();
        lrt.anchorMin = new Vector2(0, 1); lrt.anchorMax = new Vector2(1, 1); lrt.pivot = new Vector2(0.5f, 1);
        lrt.sizeDelta = new Vector2(0, 3); lrt.anchoredPosition = Vector2.zero;
        return img;
    }

    static GameObject NewUI(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
    }

    Text MakeText(Transform parent, string content, int size, TextAnchor anchor, FontStyle style)
    {
        var go = NewUI("Text", parent);
        var t = go.AddComponent<Text>();
        t.font = font; t.text = content; t.fontSize = size; t.fontStyle = style; t.alignment = anchor;
        t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }
}
