using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace VisualNovel
{
    /// <summary>소지품(인벤토리) 화면 — 코드로 런타임 생성. I 키 / 닫기 버튼 / ESC 로 여닫는다.
    /// 두 칸으로 나눈다: ① 배 부품(탈출 아이템 4종) ② 기타 소품(인물별 단서 + 소비품).
    /// 데이터는 GameSession에서: 배부품/소비품=itemSnapshot, 단서=ClueItems(pastClueObject+획득여부).
    /// 설명은 최소화(획득 전엔 이름 대신 잠금 표시만).</summary>
    public class InventoryUI : MonoBehaviour
    {
        Canvas canvas;
        CanvasGroup group;
        GameObject shipGrid, otherGrid;
        Text footer;
        Font font;
        bool open;

        public bool IsOpen => open;
        GameSession session;

        // (name, got, count) — count<0이면 표시 안 함(부품/단서), >=0이면 소비품 개수.
        readonly List<(string name, bool got, int count)> ships = new();
        readonly List<(string name, bool got, int count)> others = new();
        string summary = "";

        // 아이템 '객관적' 설명(인물·서사 빼고 사물 자체만). 이름으로 찾고, 없으면 기본.
        static readonly Dictionary<string, string> Desc = new Dictionary<string, string>
        {
            // 탈출(배) 부품 4종(팀 모델)
            { "엔진 부품", "배의 동력을 만드는 핵심 기계 부품." },
            { "연료 탱크", "배를 움직일 연료를 담는 용기." },
            { "통신 장비", "외부와 교신하는 무선 송수신 장치." },
            { "항로 지도", "바닷길과 좌표를 표시한 항해용 지도." },
            // (구) 인물별 shipPart 5종 — 호환용
            { "비상 전력 모듈", "비상시 배에 전력을 공급하는 모듈." },
            { "선체 보강 폴리머", "선체의 균열을 메우는 보강용 수지." },
            { "방향타", "배의 진행 방향을 조종하는 키." },
            { "항법 나침반", "항로와 방위를 잡는 항해용 나침반." },
            { "무전 송신기", "외부로 신호를 보내는 무선 송신 장치." },
            // 단서(사물 객관 설명)
            { "수혈팩", "혈액을 담아 수혈에 쓰는 의료용 팩." },
            { "핀셋", "작은 물체를 집는 정밀한 금속 집게." },
            { "지포 라이터", "기름을 쓰는 금속제 휴대용 라이터." },
            { "지포라이터", "기름을 쓰는 금속제 휴대용 라이터." },
            { "양피지 지도", "동물 가죽에 그린 오래된 지도." },
            { "단체 사진", "여러 사람이 함께 찍힌 빛바랜 사진." },
            // 소비품
            { "Adrenaline", "일시적으로 이동 속도를 올리는 주사제." },
            { "FirstAidKit", "체력을 회복하는 응급 처치 키트." },
            { "Flashbang", "강한 빛으로 대상을 잠시 멀게 하는 섬광탄." },
            { "NoiseBomb", "큰 소리로 주의를 끄는 소음탄." },
        };

        string DescFor(string name)
        {
            if (!string.IsNullOrEmpty(name) && Desc.TryGetValue(name.Trim(), out var d)) return d;
            return "탐색 중 찾은 물건.";
        }

        static readonly Color PanelBg  = new Color(0.10f, 0.10f, 0.12f, 0.99f);
        static readonly Color SlotGot   = new Color(0.20f, 0.30f, 0.26f, 1f);   // 획득 = 청록빛
        static readonly Color SlotLock  = new Color(0.13f, 0.13f, 0.15f, 1f);
        static readonly Color Accent   = new Color(0.45f, 0.92f, 0.70f, 1f);    // 청록 강조
        static readonly Color Body     = new Color(0.90f, 0.93f, 0.96f, 1f);
        static readonly Color Muted    = new Color(0.50f, 0.55f, 0.62f, 1f);

        public void Build()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");

            var canvasGO = NewUI("Inventory_Canvas", transform);
            canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 131;
            canvasGO.AddComponent<GraphicRaycaster>();
            var scaler = canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            var root = NewUI("Inventory_Root", canvasGO.transform);
            group = root.AddComponent<CanvasGroup>();
            var dim = root.AddComponent<Image>();
            dim.color = new Color(0.02f, 0.03f, 0.05f, 0.55f);
            Stretch(root.GetComponent<RectTransform>());

            var panel = NewUI("Panel", root.transform);
            panel.AddComponent<Image>().color = PanelBg;
            var prt = panel.GetComponent<RectTransform>();
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f);
            prt.pivot = new Vector2(0.5f, 0.5f);
            prt.sizeDelta = new Vector2(1280, 760);
            panel.AddComponent<VnDraggableWindow>().target = prt;

            var title = MakeText(panel.transform, "INVENTORY · 소지품", 40, TextAnchor.UpperCenter, FontStyle.Bold);
            title.color = Accent;
            var trt = title.rectTransform;
            trt.anchorMin = new Vector2(0, 1); trt.anchorMax = new Vector2(1, 1); trt.pivot = new Vector2(0.5f, 1);
            trt.sizeDelta = new Vector2(-60, 58); trt.anchoredPosition = new Vector2(0, -22);

            // 두 칸: 왼쪽 '배 부품', 오른쪽 '기타 소품'.
            shipGrid  = MakeColumn(panel.transform, "배 부품", new Vector2(0.0f, 0.0f), new Vector2(0.5f, 1f), 2);
            otherGrid = MakeColumn(panel.transform, "기타 소품", new Vector2(0.5f, 0.0f), new Vector2(1.0f, 1f), 3);

            footer = MakeText(panel.transform, "", 22, TextAnchor.MiddleCenter, FontStyle.Italic);
            footer.color = Muted;
            var frt = footer.rectTransform;
            frt.anchorMin = new Vector2(0, 0); frt.anchorMax = new Vector2(1, 0); frt.pivot = new Vector2(0.5f, 0);
            frt.sizeDelta = new Vector2(-60, 40); frt.anchoredPosition = new Vector2(0, 18);

            var closeGO = NewUI("Close", panel.transform);
            var cImg = closeGO.AddComponent<Image>(); cImg.color = new Color(0.18f, 0.22f, 0.21f, 1f);
            var cBtn = closeGO.AddComponent<Button>(); cBtn.targetGraphic = cImg;
            var ccol = cBtn.colors; ccol.highlightedColor = Accent; cBtn.colors = ccol;
            var cRt = closeGO.GetComponent<RectTransform>();
            cRt.anchorMin = cRt.anchorMax = new Vector2(1, 1); cRt.pivot = new Vector2(1, 1);
            cRt.sizeDelta = new Vector2(160, 52); cRt.anchoredPosition = new Vector2(-20, -18);
            var cl = MakeText(closeGO.transform, "닫기 (I)", 22, TextAnchor.MiddleCenter, FontStyle.Bold);
            cl.color = Color.white; Stretch(cl.rectTransform);
            cBtn.onClick.AddListener(Close);

            SetOpen(false, true);
        }

        // 한 칸(라벨 + 그리드)을 만들고 그리드 오브젝트를 돌려준다.
        GameObject MakeColumn(Transform parent, string label, Vector2 anchorMin, Vector2 anchorMax, int cols)
        {
            var col = NewUI("Col_" + label, parent);
            var crt = col.GetComponent<RectTransform>();
            crt.anchorMin = anchorMin; crt.anchorMax = anchorMax; crt.offsetMin = new Vector2(40, 90); crt.offsetMax = new Vector2(-40, -100);

            var lab = MakeText(col.transform, label, 28, TextAnchor.UpperLeft, FontStyle.Bold);
            lab.color = Accent;
            var lrt = lab.rectTransform; lrt.anchorMin = new Vector2(0, 1); lrt.anchorMax = new Vector2(1, 1); lrt.pivot = new Vector2(0, 1);
            lrt.sizeDelta = new Vector2(0, 40); lrt.anchoredPosition = new Vector2(0, 0);

            var gridGO = NewUI("Grid", col.transform);
            var grt = gridGO.GetComponent<RectTransform>();
            grt.anchorMin = Vector2.zero; grt.anchorMax = Vector2.one; grt.offsetMin = Vector2.zero; grt.offsetMax = new Vector2(0, -52);
            var gl = gridGO.AddComponent<GridLayoutGroup>();
            gl.cellSize = new Vector2(cols == 2 ? 250 : 168, cols == 2 ? 150 : 90);   // 기타칸(3열)은 작게 → 많이 들어감
            gl.spacing = new Vector2(12, 12);
            gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            gl.constraintCount = cols;
            gl.childAlignment = TextAnchor.UpperLeft;
            return gridGO;
        }

        public void Toggle(GameSession s) { if (open) Close(); else Open(s); }

        public void Open(GameSession s)
        {
            if (canvas == null) Build();
            session = s;
            Refresh();
            Populate();
            SetOpen(true);
        }

        public void Close() => SetOpen(false);

        // 배 부품(4) + 기타 소품(단서 + 소비품)을 읽는다.
        void Refresh()
        {
            ships.Clear(); others.Clear();
            if (session == null) return;

            // 배 부품 4개(팀, 선착장 제외 4장소서 줍는 Engine/Fuel/Comm/Route) — ItemManager bool(스냅샷 4비트).
            ParseSnapshot(session.itemSnapshot, out var esc, out var counts);
            string[] partNames = { "엔진 부품", "연료 탱크", "통신 장비", "항로 지도" };
            for (int i = 0; i < 4; i++) ships.Add((partNames[i], esc[i], -1));

            // (트라우마 단서는 유저 요청으로 비활성화 — 인벤서 제외.)
            foreach (var kv in counts) others.Add((kv.Key, true, kv.Value));          // 소비품
        }

        void Populate()
        {
            int total = ships.Count > 0 ? ships.Count : 4;
            int sg = FillGrid(shipGrid, ships, total);
            int og = FillGrid(otherGrid, others, 15);   // 넉넉한 저장칸(모든 아이템 합보다 많게)
            summary = $"배 부품 {sg}/{total} · 기타 소품 {og}개 — 장소를 둘러보며 F로 줍는다. (아이템에 마우스를 올리면 설명)";
            footer.text = summary;
        }

        // 그리드를 채운다(최소 minSlots칸은 빈칸으로라도). 획득한 개수 반환.
        int FillGrid(GameObject grid, List<(string name, bool got, int count)> list, int minSlots)
        {
            for (int i = grid.transform.childCount - 1; i >= 0; i--)
                Destroy(grid.transform.GetChild(i).gameObject);

            int gotCount = 0;
            int slots = Mathf.Max(minSlots, list.Count);
            for (int i = 0; i < slots; i++)
            {
                bool defined = i < list.Count;
                (string name, bool got, int count) it = defined ? list[i] : ("", false, -1);
                bool got = defined && it.got;
                if (got) gotCount++;

                string label;
                if (!defined) label = "—";
                else if (!got) label = "?";                                   // 획득 전 = 물음표만(설명 최소)
                else if (it.count >= 0) label = $"{it.name}\n×{it.count}";     // 소비품 개수
                else label = it.name;                                          // 부품/단서 이름

                var slotGO = NewUI("Slot" + i, grid.transform);
                slotGO.AddComponent<Image>().color = got ? SlotGot : SlotLock;
                var t = MakeText(slotGO.transform, label, got ? 22 : 26, TextAnchor.MiddleCenter, got ? FontStyle.Bold : FontStyle.Normal);
                t.color = got ? Body : Muted;
                PadStretch(t.rectTransform, 6, 6);

                // 획득한 아이템에 마우스 올리면 하단에 '객관적' 설명. 미획득은 안내만.
                if (got)
                {
                    string nm = it.name, desc = DescFor(it.name);
                    AddHover(slotGO, () => footer.text = $"[{nm}] {desc}", () => footer.text = summary);
                }
                else if (defined)
                    AddHover(slotGO, () => footer.text = "아직 획득하지 못한 물건이다. 그 장소를 둘러보면 얻을 수 있다.", () => footer.text = summary);
            }
            return gotCount;
        }

        void ParseSnapshot(string snap, out bool[] esc, out Dictionary<string, int> counts)
        {
            esc = new bool[4];
            counts = new Dictionary<string, int>();
            if (string.IsNullOrEmpty(snap)) return;
            var parts = snap.Split('|');
            if (parts[0].Length >= 4)
                for (int i = 0; i < 4; i++) esc[i] = parts[0][i] == '1';
            if (parts.Length > 1 && !string.IsNullOrEmpty(parts[1]))
                foreach (var e in parts[1].Split(','))
                {
                    if (string.IsNullOrEmpty(e)) continue;
                    var kv = e.Split('=');
                    if (kv.Length == 2 && int.TryParse(kv[1], out var c) && c > 0) counts[kv[0]] = c;
                }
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
        static void AddHover(GameObject go, System.Action onEnter, System.Action onExit)
        {
            var trig = go.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => onEnter());
            trig.triggers.Add(enter);
            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(_ => onExit());
            trig.triggers.Add(exit);
        }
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
