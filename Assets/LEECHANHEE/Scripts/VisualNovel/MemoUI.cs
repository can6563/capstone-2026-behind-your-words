using UnityEngine;
using UnityEngine.UI;

namespace VisualNovel
{
    /// <summary>전역 메모장 — 인물 무관 자유 기록(케릭터 특징 등). M 키로 여닫는다.
    /// 내용은 GameSession.playerNotepad에 저장되고(DontDestroyOnLoad로 씬 넘어가도 유지),
    /// 입력이 끝날 때/닫을 때 디스크에도 저장(SetNotepad) → 앱 재시작에도 남는다. 코드로 런타임 생성.</summary>
    public class MemoUI : MonoBehaviour
    {
        Canvas canvas;
        CanvasGroup group;
        InputField input;
        Font font;
        bool open;
        GameSession session;

        public bool IsOpen => open;
        public bool IsInputFocused => input != null && input.isFocused;

        static readonly Color PanelBg = new Color(0.10f, 0.10f, 0.13f, 0.99f);
        static readonly Color Accent  = new Color(0.95f, 0.85f, 0.45f, 1f);   // 메모 = 노란 강조
        static readonly Color Body    = new Color(0.92f, 0.93f, 0.96f, 1f);

        public void Toggle(GameSession s) { if (open) Close(); else Open(s); }

        public void Open(GameSession s)
        {
            if (canvas == null) Build();
            session = s;
            if (input != null) input.text = s != null ? s.playerNotepad : "";
            SetOpen(true);
            if (input != null) input.ActivateInputField();
        }

        public void Close()
        {
            if (session != null && input != null) session.SetNotepad(input.text);   // 저장(디스크)
            SetOpen(false);
        }

        void Build()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");

            var canvasGO = NewUI("Memo_Canvas", transform);
            canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 132;   // 인벤(131) 위
            canvasGO.AddComponent<GraphicRaycaster>();
            var scaler = canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            var root = NewUI("Memo_Root", canvasGO.transform);
            group = root.AddComponent<CanvasGroup>();
            var dim = root.AddComponent<Image>();
            dim.color = new Color(0.02f, 0.03f, 0.05f, 0.55f);
            Stretch(root.GetComponent<RectTransform>());

            var panel = NewUI("Panel", root.transform);
            panel.AddComponent<Image>().color = PanelBg;
            var prt = panel.GetComponent<RectTransform>();
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f);
            prt.pivot = new Vector2(0.5f, 0.5f);
            prt.sizeDelta = new Vector2(980, 720);
            panel.AddComponent<VnDraggableWindow>().target = prt;

            var title = MakeText(panel.transform, "MEMO · 메모장", 38, TextAnchor.UpperCenter, FontStyle.Bold);
            title.color = Accent;
            var trt = title.rectTransform;
            trt.anchorMin = new Vector2(0, 1); trt.anchorMax = new Vector2(1, 1); trt.pivot = new Vector2(0.5f, 1);
            trt.sizeDelta = new Vector2(-60, 56); trt.anchoredPosition = new Vector2(0, -20);

            // 멀티라인 입력칸.
            var fieldGO = NewUI("Field", panel.transform);
            var fieldBg = fieldGO.AddComponent<Image>();
            fieldBg.color = new Color(0.05f, 0.06f, 0.08f, 1f);
            var frt = fieldGO.GetComponent<RectTransform>();
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one;
            frt.offsetMin = new Vector2(40, 84); frt.offsetMax = new Vector2(-40, -86);

            input = fieldGO.AddComponent<InputField>();
            input.targetGraphic = fieldBg;
            input.lineType = InputField.LineType.MultiLineNewline;

            var tc = MakeText(fieldGO.transform, "", 26, TextAnchor.UpperLeft, FontStyle.Normal);
            tc.color = Body; tc.supportRichText = false;
            PadStretch(tc.rectTransform, 16, 12);
            var ph = MakeText(fieldGO.transform, "여기에 인물 특징·의심·단서 등을 자유롭게 적는다. (M으로 닫기 / 자동 저장)", 24, TextAnchor.UpperLeft, FontStyle.Italic);
            ph.color = new Color(0.5f, 0.52f, 0.58f, 1f);
            PadStretch(ph.rectTransform, 16, 12);

            input.textComponent = tc;
            input.placeholder = ph;
            input.onEndEdit.AddListener(t => { if (session != null) session.SetNotepad(t); });   // 입력 끝날 때 저장

            // 닫기 버튼.
            var closeGO = NewUI("Close", panel.transform);
            var cImg = closeGO.AddComponent<Image>(); cImg.color = new Color(0.22f, 0.20f, 0.14f, 1f);
            var cBtn = closeGO.AddComponent<Button>(); cBtn.targetGraphic = cImg;
            var ccol = cBtn.colors; ccol.highlightedColor = Accent; cBtn.colors = ccol;
            var cRt = closeGO.GetComponent<RectTransform>();
            cRt.anchorMin = cRt.anchorMax = new Vector2(1, 1); cRt.pivot = new Vector2(1, 1);
            cRt.sizeDelta = new Vector2(150, 50); cRt.anchoredPosition = new Vector2(-20, -16);
            var cl = MakeText(closeGO.transform, "닫기 (M)", 22, TextAnchor.MiddleCenter, FontStyle.Bold);
            cl.color = Color.white; Stretch(cl.rectTransform);
            cBtn.onClick.AddListener(Close);

            SetOpen(false, true);
        }

        void SetOpen(bool show, bool instant = false)
        {
            open = show;
            if (group == null) return;
            group.alpha = show ? 1f : 0f;
            group.blocksRaycasts = show;
            group.interactable = show;
        }

        // ---- helpers ----
        static GameObject NewUI(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }
        static void Stretch(RectTransform rt) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero; }
        static void PadStretch(RectTransform rt, float x, float y) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = new Vector2(x, y); rt.offsetMax = new Vector2(-x, -y); }
        Text MakeText(Transform parent, string content, int size, TextAnchor anchor, FontStyle style)
        {
            var go = NewUI("Text", parent);
            var t = go.AddComponent<Text>();
            t.font = font; t.text = content; t.fontSize = size; t.fontStyle = style; t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }
    }
}
