using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using VisualNovel.Data;

namespace VisualNovel
{
    /// <summary>
    /// 플레이어 일지(인물 정보 패널). 코드로 런타임 생성한다(다른 UI와 동일 방식).
    /// '오늘 일차까지 해금된(surfaceDay ≤ day)' 항목만 보여주고, blinded 항목은 ■■■로 가린다.
    /// 표시 내용은 이미 작성된 CharacterProfile.journal 데이터에서 그대로 읽으므로 '칸 채우기'는 필요 없다.
    /// </summary>
    public class JournalUI : MonoBehaviour
    {
        Canvas canvas;
        CanvasGroup group;
        GameObject content;     // 항목 리스트 컨테이너(VerticalLayoutGroup)
        Text titleText;
        Font font;
        bool open;

        public bool IsOpen => open;
        /// <summary>메모 입력칸에 타이핑 중인지 — 전역 단축키(J 등)가 글자 입력을 가로채지 않게.</summary>
        public bool IsInputFocused => memoInput != null && memoInput.isFocused;
        /// <summary>일지가 열리고 닫힐 때(true/false) 발생. 대사창을 숨기고/되살리는 데 쓴다.</summary>
        public event System.Action<bool> OnOpenChanged;

        // 프로필 / 백로그 / 추억(메모) 세 가지 보기 — 각각 별도 탭.
        enum View { Profile, Fragments, Backlog, Memory }
        View view = View.Profile;
        Button tabProfileBtn, tabFragmentsBtn, tabBacklogBtn, tabMemoryBtn;
        GameObject memoInputRow;   // 메모 탭에서만 보이는 '추억 적기' 입력 줄
        InputField memoInput;
        GameObject profileHeader;  // 프로필 탭 전용: 좌상단 이미지 + 인적사항(이력서형)
        Image profileImage;
        Text bioText;
        RectTransform scrollRT;    // 탭에 따라 상단 여백(프로필 헤더 자리)을 조절

        // 대화 모델 선택(추억 탭에서). GeminiClient.model을 바꾼다.
        GeminiClient modelClient;
        string[] modelIds;

        // 백로그 탭: 접어둔 Day 묶음(클릭으로 토글). 비어있으면 전부 펼침.
        readonly HashSet<int> collapsedDays = new();

        // 현재 표시 중인 데이터(탭 전환 시 다시 그리기 위해 보관).
        CharacterProfile curP;
        int curDay;
        CharacterProfile.PersonaVariantKind curVariant;
        string curMission;
        bool curMissionDone;
        IReadOnlyList<string> curInventory;
        ConversationMemory curMemo;
        string curName;

        static readonly Color Backdrop = new Color(0.02f, 0.03f, 0.05f, 0.96f);
        static readonly Color PanelBg  = new Color(0.08f, 0.10f, 0.14f, 0.98f);
        static readonly Color Accent   = new Color(0.62f, 0.78f, 0.90f, 1f);
        static readonly Color Body     = new Color(0.88f, 0.91f, 0.95f, 1f);
        static readonly Color Muted    = new Color(0.55f, 0.60f, 0.67f, 1f);
        static readonly Color Blinded  = new Color(0.70f, 0.62f, 0.40f, 1f);

        public void Build()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");

            var canvasGO = NewUI("Journal_Canvas", transform);
            canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 130;   // 대화(100)·선택(90) 위
            canvasGO.AddComponent<GraphicRaycaster>();
            var scaler = canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            var root = NewUI("Journal_Root", canvasGO.transform);
            group = root.AddComponent<CanvasGroup>();
            var dim = root.AddComponent<Image>();
            dim.color = new Color(0, 0, 0, 0.10f);   // 아주 옅게 — 대사창과 나란히 비교 가능
            dim.raycastTarget = false;               // 빈 곳 클릭은 뒤(대사창)로 통과
            Stretch(root.GetComponent<RectTransform>());

            // 가운데 책 패널 — 드래그로 위치 이동(빈 영역 잡고 끌기, 스크롤/버튼은 각자 처리).
            var book = NewUI("Book", root.transform);
            var bookImg = book.AddComponent<Image>();
            bookImg.color = PanelBg;
            var brt = book.GetComponent<RectTransform>();
            brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0.5f);
            brt.pivot = new Vector2(0.5f, 0.5f);
            brt.sizeDelta = new Vector2(1560, 860);   // 가로 넓힘(글자 잘림 방지)
            book.AddComponent<VnDraggableWindow>().target = brt;   // 창 드래그 이동

            // 상단 강조선.
            var line = NewUI("AccentLine", book.transform);
            line.AddComponent<Image>().color = Accent;
            var lrt = line.GetComponent<RectTransform>();
            lrt.anchorMin = new Vector2(0, 1); lrt.anchorMax = new Vector2(1, 1); lrt.pivot = new Vector2(0.5f, 1);
            lrt.sizeDelta = new Vector2(0, 4); lrt.anchoredPosition = Vector2.zero;

            titleText = MakeText(book.transform, "일지", 40, TextAnchor.UpperLeft, FontStyle.Bold);
            titleText.color = Accent;
            var trt = titleText.rectTransform;
            trt.anchorMin = new Vector2(0, 1); trt.anchorMax = new Vector2(1, 1); trt.pivot = new Vector2(0.5f, 1);
            trt.sizeDelta = new Vector2(-80, 64); trt.anchoredPosition = new Vector2(0, -28);

            // 스크롤 영역(항목이 많아도 겹치지 않게: 스크롤 + 자동 높이).
            var scrollGO = NewUI("Scroll", book.transform);
            scrollRT = scrollGO.GetComponent<RectTransform>();
            scrollRT.anchorMin = new Vector2(0, 0); scrollRT.anchorMax = new Vector2(1, 1);
            scrollRT.offsetMin = new Vector2(40, 96); scrollRT.offsetMax = new Vector2(-40, -110);
            var scroll = scrollGO.AddComponent<ScrollRect>();
            scroll.horizontal = false; scroll.vertical = true;
            scroll.scrollSensitivity = 30f;
            scroll.movementType = ScrollRect.MovementType.Clamped;

            var viewport = NewUI("Viewport", scrollGO.transform);
            var vpRT = viewport.GetComponent<RectTransform>();
            vpRT.anchorMin = Vector2.zero; vpRT.anchorMax = Vector2.one;
            vpRT.offsetMin = Vector2.zero; vpRT.offsetMax = Vector2.zero;
            viewport.AddComponent<RectMask2D>();
            var vpImg = viewport.AddComponent<Image>(); vpImg.color = new Color(0, 0, 0, 0.004f); // 마스크/레이캐스트용
            scroll.viewport = vpRT;

            // 실제 항목 컨테이너(세로 레이아웃 + 내용에 맞춰 높이 자동).
            content = NewUI("Content", viewport.transform);
            var crt = content.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0, 1); crt.anchorMax = new Vector2(1, 1); crt.pivot = new Vector2(0.5f, 1);
            crt.offsetMin = Vector2.zero; crt.offsetMax = Vector2.zero;
            var vlg = content.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 20;   // 행 간격(제목·항목 겹침 방지)
            vlg.padding = new RectOffset(8, 16, 4, 8);
            vlg.childControlWidth = true; vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = false;
            vlg.childAlignment = TextAnchor.UpperLeft;
            var fitter = content.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = crt;

            // 닫기 버튼.
            var closeGO = NewUI("Close", book.transform);
            var cImg = closeGO.AddComponent<Image>();
            cImg.color = new Color(0.16f, 0.19f, 0.26f, 1f);
            var cBtn = closeGO.AddComponent<Button>();
            cBtn.targetGraphic = cImg;
            var ccol = cBtn.colors; ccol.highlightedColor = Accent; cBtn.colors = ccol;
            var cRt = closeGO.GetComponent<RectTransform>();
            cRt.anchorMin = cRt.anchorMax = new Vector2(1, 1); cRt.pivot = new Vector2(1, 1);
            cRt.sizeDelta = new Vector2(150, 56); cRt.anchoredPosition = new Vector2(-20, -20);
            var cl = MakeText(closeGO.transform, "닫기 (J)", 24, TextAnchor.MiddleCenter, FontStyle.Bold);
            cl.color = Color.white; Stretch(cl.rectTransform);
            cBtn.onClick.AddListener(Close);

            // 탭: 일지 / 대화 메모 (닫기 버튼 왼쪽).
            tabProfileBtn   = MakeTab(book.transform, "프로필", -640, () => SwitchView(View.Profile));
            tabFragmentsBtn = MakeTab(book.transform, "기억",   -490, () => SwitchView(View.Fragments));
            tabBacklogBtn   = MakeTab(book.transform, "백로그", -340, () => SwitchView(View.Backlog));
            tabMemoryBtn    = MakeTab(book.transform, "추억",   -190, () => SwitchView(View.Memory));
            UpdateTabVisual();

            // 프로필 헤더(프로필 탭 전용): 좌상단 이미지 슬롯 + 오른쪽 인적사항(이력서형).
            profileHeader = NewUI("ProfileHeader", book.transform);
            var phRT = profileHeader.GetComponent<RectTransform>();
            phRT.anchorMin = new Vector2(0, 1); phRT.anchorMax = new Vector2(1, 1); phRT.pivot = new Vector2(0.5f, 1);
            phRT.sizeDelta = new Vector2(-80, 250); phRT.anchoredPosition = new Vector2(0, -100);
            var imgSlot = NewUI("ProfileImageSlot", profileHeader.transform);
            var slotBg = imgSlot.AddComponent<Image>(); slotBg.color = new Color(0.12f, 0.14f, 0.18f, 1f);
            var isRT = imgSlot.GetComponent<RectTransform>();
            isRT.anchorMin = new Vector2(0, 1); isRT.anchorMax = new Vector2(0, 1); isRT.pivot = new Vector2(0, 1);
            isRT.sizeDelta = new Vector2(200, 240); isRT.anchoredPosition = new Vector2(8, 0);
            var pimg = NewUI("Img", imgSlot.transform);
            profileImage = pimg.AddComponent<Image>(); profileImage.preserveAspect = true; profileImage.raycastTarget = false;
            Stretch(profileImage.rectTransform);
            bioText = MakeText(profileHeader.transform, "", 24, TextAnchor.UpperLeft, FontStyle.Normal);
            bioText.color = Body; bioText.supportRichText = false;
            var bRT = bioText.rectTransform;
            bRT.anchorMin = new Vector2(0, 1); bRT.anchorMax = new Vector2(1, 1); bRT.pivot = new Vector2(0, 1);
            bRT.offsetMin = new Vector2(224, -250); bRT.offsetMax = new Vector2(-8, 0);

            // 메모 탭 전용: 하단 '추억 적기' 입력 줄(평소 숨김).
            memoInputRow = NewUI("MemoInput", book.transform);
            var mirImg = memoInputRow.AddComponent<Image>(); mirImg.color = new Color(0.05f, 0.06f, 0.09f, 0.95f);
            var mirRT = memoInputRow.GetComponent<RectTransform>();
            mirRT.anchorMin = new Vector2(0, 0); mirRT.anchorMax = new Vector2(1, 0); mirRT.pivot = new Vector2(0.5f, 0);
            mirRT.offsetMin = new Vector2(40, 20); mirRT.offsetMax = new Vector2(-40, 84);

            var fieldGO = NewUI("Field", memoInputRow.transform);
            var fieldBg = fieldGO.AddComponent<Image>(); fieldBg.color = new Color(0.16f, 0.19f, 0.26f, 0.98f);
            var frt = fieldGO.GetComponent<RectTransform>();
            frt.anchorMin = new Vector2(0, 0); frt.anchorMax = new Vector2(1, 1);
            frt.offsetMin = new Vector2(8, 8); frt.offsetMax = new Vector2(-150, -8);
            memoInput = fieldGO.AddComponent<InputField>();
            memoInput.targetGraphic = fieldBg; memoInput.lineType = InputField.LineType.SingleLine;
            var ph = MakeText(fieldGO.transform, "이 인물과의 추억을 적어두기… (내가 먼저 꺼내진 않지만, 네가 언급하면 기억함)", 20, TextAnchor.MiddleLeft, FontStyle.Italic);
            ph.color = new Color(1, 1, 1, 0.45f); PadStretch(ph.rectTransform, 12, 4);
            var tc = MakeText(fieldGO.transform, "", 22, TextAnchor.MiddleLeft, FontStyle.Normal);
            tc.color = Color.white; tc.supportRichText = false; PadStretch(tc.rectTransform, 12, 4);
            memoInput.textComponent = tc; memoInput.placeholder = ph;

            var addGO = NewUI("Add", memoInputRow.transform);
            var addImg = addGO.AddComponent<Image>(); addImg.color = Accent;
            var addBtn = addGO.AddComponent<Button>(); addBtn.targetGraphic = addImg;
            var art = addGO.GetComponent<RectTransform>();
            art.anchorMin = new Vector2(1, 0); art.anchorMax = new Vector2(1, 1); art.pivot = new Vector2(1, 0.5f);
            art.sizeDelta = new Vector2(130, 0); art.anchoredPosition = new Vector2(-4, 0);
            var al = MakeText(addGO.transform, "기록", 24, TextAnchor.MiddleCenter, FontStyle.Bold);
            al.color = new Color(0.05f, 0.06f, 0.09f); Stretch(al.rectTransform);
            addBtn.onClick.AddListener(AddMemo);
            memoInput.onSubmit.AddListener(_ => AddMemo());
            memoInputRow.SetActive(false);

            SetOpen(false, true);
        }

        void AddMemo()
        {
            if (memoInput == null || curMemo == null) return;
            string t = memoInput.text?.Trim();
            if (string.IsNullOrEmpty(t)) return;
            curMemo.playerMemos.Add(t);
            memoInput.text = "";
            Populate();   // 새 추억 반영
        }

        static readonly Color TabOff = new Color(0.16f, 0.19f, 0.26f, 1f);
        Button MakeTab(Transform parent, string label, float xRight, System.Action onClick)
        {
            var go = NewUI("Tab_" + label, parent);
            var img = go.AddComponent<Image>(); img.color = TabOff;
            var btn = go.AddComponent<Button>(); btn.targetGraphic = img;
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(1, 1);
            rt.sizeDelta = new Vector2(140, 56); rt.anchoredPosition = new Vector2(xRight, -20);
            var t = MakeText(go.transform, label, 22, TextAnchor.MiddleCenter, FontStyle.Bold);
            t.color = Color.white; Stretch(t.rectTransform);
            btn.onClick.AddListener(() => onClick());
            return btn;
        }

        void SwitchView(View v) { view = v; UpdateTabVisual(); Populate(); }

        void UpdateTabVisual()
        {
            if (tabProfileBtn)   ((Image)tabProfileBtn.targetGraphic).color   = view == View.Profile   ? Accent : TabOff;
            if (tabFragmentsBtn) ((Image)tabFragmentsBtn.targetGraphic).color = view == View.Fragments ? Accent : TabOff;
            if (tabBacklogBtn)   ((Image)tabBacklogBtn.targetGraphic).color   = view == View.Backlog   ? Accent : TabOff;
            if (tabMemoryBtn)    ((Image)tabMemoryBtn.targetGraphic).color    = view == View.Memory    ? Accent : TabOff;
        }

        public void Toggle(CharacterProfile p, int day, CharacterProfile.PersonaVariantKind variant,
                           string mission = null, bool missionDone = false, IReadOnlyList<string> inventory = null,
                           ConversationMemory memo = null, string charName = null)
        {
            if (open) Close();
            else Open(p, day, variant, mission, missionDone, inventory, memo, charName);
        }

        public void Open(CharacterProfile p, int day, CharacterProfile.PersonaVariantKind variant,
                         string mission = null, bool missionDone = false, IReadOnlyList<string> inventory = null,
                         ConversationMemory memo = null, string charName = null)
        {
            if (canvas == null) Build();
            curP = p; curDay = day; curVariant = variant; curMission = mission;
            curMissionDone = missionDone; curInventory = inventory; curMemo = memo;
            curName = string.IsNullOrEmpty(charName) ? (p != null ? p.displayName : "") : charName;
            view = View.Profile;        // 열 때는 항상 프로필 탭부터
            UpdateTabVisual();
            Populate();
            SetOpen(true);
        }

        public void Close() => SetOpen(false);

        /// <summary>대화 모델 선택 옵션 주입(부트스트랩이 1회 호출). 저장된 선택을 시작값으로 적용.</summary>
        public void SetModelOptions(GeminiClient client, string[] ids)
        {
            modelClient = client; modelIds = ids;
            if (client != null && ids != null && ids.Length > 0)
            {
                string saved = PlayerPrefs.GetString("dialogueModel", client.model);
                if (System.Array.IndexOf(ids, saved) >= 0) client.model = saved;
            }
        }

        // 추억 탭의 '대화 모델' 버튼: 클릭하면 목록을 순환 전환하고 즉시 client.model에 적용.
        void AddModelRow()
        {
            if (modelClient == null || modelIds == null || modelIds.Length == 0) return;
            AddRow("■ 대화 모델 (이 칸에서 선택)", Accent, 26);
            var go = NewUI("ModelBtn", content.transform);
            var img = go.AddComponent<Image>(); img.color = new Color(0.12f, 0.14f, 0.18f, 0.96f);
            var btn = go.AddComponent<Button>(); btn.targetGraphic = img;
            var col = btn.colors; col.highlightedColor = Accent; btn.colors = col;
            var le = go.AddComponent<LayoutElement>(); le.minHeight = 54;
            var t = MakeText(go.transform, $"🤖 {Pretty(modelClient.model)}   ▸ 눌러서 변경", 24, TextAnchor.MiddleLeft, FontStyle.Bold);
            t.color = Body; PadStretch(t.rectTransform, 14, 6);
            btn.onClick.AddListener(CycleModel);
        }

        void CycleModel()
        {
            if (modelClient == null || modelIds == null || modelIds.Length == 0) return;
            int i = System.Array.IndexOf(modelIds, modelClient.model);
            i = (i + 1) % modelIds.Length;
            modelClient.model = modelIds[i];
            PlayerPrefs.SetString("dialogueModel", modelIds[i]); PlayerPrefs.Save();
            Populate();   // 추억 탭 갱신(현재 모델 표시 반영)
        }

        static string Pretty(string id)
        {
            if (string.IsNullOrEmpty(id)) return id;
            return id.Replace("gemini-", "").Replace("-preview", " (preview)").Replace("-", " ");
        }

        // 현재 탭에 맞춰 다시 그린다.
        void Populate()
        {
            bool profile = view == View.Profile;
            if (profileHeader != null) profileHeader.SetActive(profile);   // 프로필 헤더는 프로필 탭에서만
            if (memoInputRow != null) memoInputRow.SetActive(view == View.Memory);  // 추억 입력칸은 추억 탭에서만
            if (scrollRT != null) { var om = scrollRT.offsetMax; om.y = profile ? -370f : -110f; scrollRT.offsetMax = om; }
            for (int i = content.transform.childCount - 1; i >= 0; i--)
                Destroy(content.transform.GetChild(i).gameObject);
            if (view == View.Fragments) { PopulateFragments(); return; }
            if (view == View.Backlog) { PopulateBacklog(); return; }
            if (view == View.Memory) { PopulateMemory(); return; }
            PopulateProfile();
        }

        // 일지 = 인물 프로필(이력서형 dossier): 좌상단 이미지 + 인적사항 / 성격 / 기억의 파편(블러 해금) / 임무(입력 통과).
        void PopulateProfile()
        {
            var p = curP; int day = curDay;
            if (p == null)
            {
                titleText.text = "프로필";
                if (profileImage) profileImage.color = new Color(1, 1, 1, 0);
                if (bioText) bioText.text = "";
                return;
            }
            titleText.text = $"{p.displayName} — 프로필  (Day {day})";

            // 좌상단 프로필 이미지.
            bool hasImg = p.portrait != null;
            if (profileImage) { profileImage.sprite = hasImg ? p.portrait : null; profileImage.color = hasImg ? Color.white : new Color(1, 1, 1, 0); }

            // 인적사항(이력서형) — 이미지 오른쪽.
            if (bioText)
            {
                var id = p.identity;
                var sb = new System.Text.StringBuilder();
                sb.AppendLine($"이름     {(string.IsNullOrWhiteSpace(id.koreanName) ? p.displayName : id.koreanName)}");
                if (!string.IsNullOrWhiteSpace(id.ageGender)) sb.AppendLine($"나이·성별  {id.ageGender}");
                if (!string.IsNullOrWhiteSpace(id.occupation)) sb.AppendLine($"직업     {id.occupation}");
                if (!string.IsNullOrWhiteSpace(p.locationName)) sb.AppendLine($"장소     {p.locationName}");
                if (!string.IsNullOrWhiteSpace(id.physical)) sb.AppendLine($"외형     {id.physical.Trim()}");
                if (!string.IsNullOrWhiteSpace(id.features)) sb.AppendLine($"특징     {id.features.Trim()}");
                bioText.text = sb.ToString().TrimEnd();
            }

            // ── 받은 임무(목표) — '「장소」에서 [키워드]'만 표시. 그 외 설명은 넣지 않는다(나머지는 작성자가 채움). ──
            AddRow("■ 받은 임무 (목표)", Accent, 28);
            var g = p.EffectiveDayGoal(day);
            if (g != null && (!string.IsNullOrWhiteSpace(g.passKeyword) || !string.IsNullOrWhiteSpace(g.description)))
            {
                if (!string.IsNullOrWhiteSpace(g.passKeyword))
                {
                    string loc = string.IsNullOrWhiteSpace(p.locationName) ? "" : p.locationName.Trim();
                    string kw = g.passKeyword.Trim();
                    AddRow(string.IsNullOrWhiteSpace(loc)
                            ? $"· <color=#ff5555><b>{kw}</b></color>"
                            : $"· 「{loc}」에서  <color=#ff5555><b>{kw}</b></color>", Body, 26);
                }
                else
                    AddRow($"· {g.description.Trim()}", Body, 24);
                AddRow(curMissionDone ? "· ✓ 통과" : "· ✗ 미통과",
                       curMissionDone ? new Color(0.5f, 0.85f, 0.55f, 1f) : new Color(0.92f, 0.72f, 0.5f, 1f), 24);
            }
            else AddRow("· 오늘은 받은 임무가 없다.", Muted, 24);

            // ── 관심사 ── (성향/말투/키워드/대처 같은 'AI용 설정·지침' 문구는 노출하지 않는다)
            AddRow("■ 관심사", Accent, 28);
            if (!string.IsNullOrWhiteSpace(p.smallTalk)) AddRow(p.smallTalk.Trim(), Body, 24);
            else AddRow("(아직 잘 모르겠다)", Muted, 24);

            // (각 인물의 '기억'은 별도 '기억' 탭으로 분리됨 → PopulateFragments. 핵심 기억=추리 자원이라 독립.)

            // 소지품 + 조작.
            string items = (curInventory != null && curInventory.Count > 0) ? string.Join(", ", curInventory) : "아직 없음";
            AddRow($"🎒 가진 물건: {items}", Muted, 22);
            AddRow("⌨ Enter 전송 · Space/클릭 진행 · L 추천 · J 프로필 · I 소지품 · K 이동 · N 밤 · ESC 닫기", Muted, 20);
        }

        // '기억' 탭: 이 인물의 '진짜 인간(B) 기억'을 일차별 블러로 보여준다(배정 변형 아님 → 모방이면 발언과 어긋남=단서).
        // 일차별 블러(▒)/가림(■■■) 유지. '언제·어떻게 풀린다'는 조건 문구는 넣지 않는다.
        void PopulateFragments()
        {
            var p = curP; int day = curDay;
            titleText.text = p != null ? $"{p.displayName} — 기억의 파편  (Day {day})" : "기억";
            if (p == null || p.journal == null) { AddRow("아직 떠오른 기억이 없다.", Muted, 24); return; }

            AddRow("■ 핵심 기억의 파편 — 일차가 지날수록 또렷해진다", Accent, 26);
            bool anyMem = false;
            foreach (var e in p.journal)
            {
                if (e == null) continue;
                anyMem = true;
                string head = !string.IsNullOrWhiteSpace(e.label) ? e.label.Trim()
                            : (!string.IsNullOrWhiteSpace(e.sharedEvent) ? e.sharedEvent.Trim() : "기억");
                if (e.surfaceDay > day)        // 아직 풀리지 않은 핵심 기억 → 블러만(조건 문구 없음)
                {
                    AddRow($"• {head}\n   {new string('▒', 16)}", Muted, 24);
                }
                else if (e.blindedInJournal)   // 가려진 기억 → ■■■ (조건 문구 없음)
                {
                    string ev = e.sharedEvent?.Trim();
                    AddRow($"• {head}\n   {(string.IsNullOrWhiteSpace(ev) ? "" : ev + "\n   ")}■■■■■■", Blinded, 24);
                }
                else                            // 풀린 기억 → '인간(B) 진짜 정보' 표시(배정 변형 아님).
                {
                    string memory = p.ResolveJournal(e, CharacterProfile.PersonaVariantKind.B);
                    string ev = e.sharedEvent?.Trim();
                    string body = !string.IsNullOrWhiteSpace(memory) ? memory : (!string.IsNullOrWhiteSpace(ev) ? ev : "(내용 없음)");
                    AddRow($"• {head}\n   {body}", Body, 24);
                }
            }
            if (!anyMem) AddRow("아직 떠오른 기억이 없다.", Muted, 24);
        }

        // 대화 메모: 이 인물과 지금까지 나눈 대화(요약 + 최근 원문). 대화를 새로 시작/재시작하면 비워진다.
        // 백로그 탭: 전체 대화 원문(트림 안 함). 스크롤=드래그로 다 본다.
        void PopulateBacklog()
        {
            string nm = string.IsNullOrEmpty(curName) ? "대화" : curName;
            titleText.text = $"{nm} — 대화 백로그 (Day별)";
            var mem = curMemo;
            if (mem == null || mem.backlog == null || mem.backlog.Count == 0)
            { AddRow("아직 이 인물과 나눈 대화가 없다.", Muted, 24); return; }

            int prevDay = int.MinValue;
            bool show = true;
            for (int k = 0; k < mem.backlog.Count; k++)
            {
                var m = mem.backlog[k];
                if (m == null || string.IsNullOrWhiteSpace(m.text)) continue;
                int day = (mem.backlogDays != null && k < mem.backlogDays.Count) ? mem.backlogDays[k] : 1;
                if (day != prevDay)
                {
                    prevDay = day;
                    show = !collapsedDays.Contains(day);
                    AddDayHeader(day, show);   // Day 묶음 헤더(접이식)
                }
                if (!show) continue;   // 접힌 Day는 내용 생략
                string txt = m.text.Trim();
                if (txt.StartsWith("[장면:")) { AddRow($"   ({txt.TrimStart('[').TrimEnd(']')})", Muted, 22); continue; }   // 지문
                if (txt.StartsWith("[전개]")) { AddRow($"   ▶ {txt.Substring(4).Trim()}", new Color(0.70f, 0.80f, 0.95f, 1f), 22); continue; }  // 상황 전개 선언
                if (txt.StartsWith("[")) continue;   // 기타 숨김 기록 제외
                bool isPlayer = m.role == ChatMessage.Role.Player;
                AddRow($"   {(isPlayer ? "나" : nm)}: {txt}", isPlayer ? Body : new Color(0.78f, 0.86f, 0.95f, 1f), 24);
            }
        }

        // Day 묶음 헤더 — 클릭하면 그 날 대화를 접고/펼친다('칸 속에 칸').
        void AddDayHeader(int day, bool expanded)
        {
            var go = NewUI("DayHeader", content.transform);
            var img = go.AddComponent<Image>(); img.color = new Color(0.14f, 0.17f, 0.24f, 0.98f);
            var btn = go.AddComponent<Button>(); btn.targetGraphic = img;
            var col = btn.colors; col.highlightedColor = Accent; btn.colors = col;
            var le = go.AddComponent<LayoutElement>(); le.minHeight = 48;
            var t = MakeText(go.transform, $"{(expanded ? "▼" : "▸")}  Day {day}", 24, TextAnchor.MiddleLeft, FontStyle.Bold);
            t.color = Accent; PadStretch(t.rectTransform, 12, 4);
            int d = day;
            btn.onClick.AddListener(() => { if (!collapsedDays.Remove(d)) collapsedDays.Add(d); Populate(); });
        }

        // 추억 탭: 하루별 자동 압축 기억 + 내가 직접 적어둔 추억(아래 입력칸으로 추가).
        void PopulateMemory()
        {
            string nm = string.IsNullOrEmpty(curName) ? "대화" : curName;
            titleText.text = $"{nm} — 추억 / 기억";

            AddModelRow();   // 대화 모델 선택(여기서 고름)

            var mem = curMemo;
            bool hasDigests = mem != null && mem.dailyDigests.Count > 0;
            bool hasMemos = mem != null && mem.playerMemos.Count > 0;

            AddRow("■ 하루별 기억 (자동 압축)", Accent, 26);
            if (hasDigests)
                foreach (var d in mem.dailyDigests) { if (!string.IsNullOrWhiteSpace(d)) AddRow(d.Trim(), Muted, 24); }
            else
                AddRow("아직 압축된 하루 기억이 없다. (날이 넘어가면 그날 대화가 2~3줄로 정리된다)", Muted, 24);

            AddRow("■ 내가 적어둔 추억  (대화로 언급하면 인물이 기억함)", Accent, 26);
            if (hasMemos)
                foreach (var m in mem.playerMemos) { if (!string.IsNullOrWhiteSpace(m)) AddRow($"✎ {m.Trim()}", Body, 24); }
            else
                AddRow("아직 적어둔 추억이 없다. 아래 칸에 적어두면, 대화로 언급했을 때 인물이 기억한다.", Muted, 24);
        }

        void AddRow(string text, Color color, int size)
        {
            // 줄바꿈 높이를 레이아웃이 정확히 계산하도록(겹침 방지): 별도 minHeight 캡을 두지 않고
            // Text 자신의 preferredHeight + VerticalLayoutGroup(childControlHeight) + ContentSizeFitter에 맡긴다.
            var t = MakeText(content.transform, text, size, TextAnchor.UpperLeft, FontStyle.Normal);
            t.color = color;
        }

        void SetOpen(bool show, bool instant = false)
        {
            open = show;
            if (group != null)
            {
                group.alpha = show ? 1f : 0f;
                group.blocksRaycasts = show;
                group.interactable = show;
            }
            OnOpenChanged?.Invoke(show);   // 대사창 숨김/복원 트리거
        }

        // ---- helpers ----
        static GameObject NewUI(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }
        static void PadStretch(RectTransform rt, float x, float y)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(x, y); rt.offsetMax = new Vector2(-x, -y);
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
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.lineSpacing = 1.15f;   // 여러 줄 항목 줄간격(겹침/답답함 방지)
            t.raycastTarget = false;
            return t;
        }
    }
}
