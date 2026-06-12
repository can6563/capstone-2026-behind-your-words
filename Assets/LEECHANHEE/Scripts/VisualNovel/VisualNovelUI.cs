using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace VisualNovel
{
    /// <summary>
    /// Builds the whole visual-novel dialogue panel from code at runtime
    /// (canvas, dim overlay, portrait, name, dialogue box, trust bar, input row,
    /// 3 suggestion buttons) and exposes hooks for the DialogueManager.
    /// No manual scene wiring is required — add the component and press Play.
    /// </summary>
    public class VisualNovelUI : MonoBehaviour
    {
        public event Action<string> OnSubmitText;   // player typed text + pressed send
        public event Action<int> OnChoiceClicked;    // a suggestion button (0..2) was clicked
        public event Action OnSkipClicked;           // 하단 Skip 버튼: 미리 작성된 인트로 대화 스킵
        public event Action OnLeaveClicked;          // 'K → 다른 장소로 이동' 버튼 클릭 → 작별 후 복귀
        public event Action OnDialogueClick;         // 대사 '패널'을 클릭했을 때만 — 진행(빈 공간 클릭으론 진행 안 됨)

        // Kept references.
        CanvasGroup rootGroup;
        CanvasGroup chromeGroup;     // 대사 UI 묶음(토글 대상). CG/토스트/토글버튼은 제외.
        bool chromeHidden;           // 대사창을 버튼으로 숨겼는지.
        Text dialogueToggleLabel;    // 토글 버튼 라벨(대사 ▾ / ▸).
        Text nameText;
        GameObject namePlate;
        Text dialogueText;
        Text advanceHint;
        RawImage bgRaw;                 // 장소 배경(맨 뒤 레이어)
        Image bgTint;                   // 밤 틴트(배경 위·스탠딩 아래)
        Image standingImg;              // 큰 VN 스탠딩(중앙, 배경 위) — 작은 프로필과 별개
        Image portrait;                 // ★ 작은 프로필(대사창 옆 고정) — 절대 불변
        RectTransform trustFill;
        Text trustValueText;
        GameObject skipButton;          // 인트로 스킵 (자유대화 땐 숨김)
        GameObject leaveButton;         // 'K → 다른 장소로 이동' (자유대화 중 K로 토글)
        RectTransform turnFill;         // 우상단 일차별 턴 게이지(목숨바)
        Text turnText;                  // "남은턴 / 총턴"
        Text dayText;                   // "Day N"
        GameObject inputRow;
        InputField inputField;
        Image inputFieldBg;             // 입력칸 배경 (비활성 시 흐리게)
        Text inputPlaceholder;          // 입력칸 안내문 (상태에 따라 바뀜)
        Button sendButton;
        readonly Button[] choiceButtons = new Button[3];
        readonly Text[] choiceLabels = new Text[3];

        // 큰 세로 선택지 리스트(N개) — 밤 처형 지목·각성 분기 등. 평소 대화창 위에 띄운다.
        GameObject choiceListPanel;
        CanvasGroup choiceListGroup;
        Text choiceListTitle;
        readonly System.Collections.Generic.List<Button> listButtons = new();
        readonly System.Collections.Generic.List<Text> listLabels = new();
        System.Action<int> onChoiceListPick;

        // 시네마 모드(밤 처형·엔딩)에서 숨길 요소 참조.
        GameObject trustBarGO, controlsHintGO, turnGaugeGO;

        // 이벤트 CG(거의 전체화면 + 검정 레터박스). 페이드인 → 유지 → 페이드아웃.
        CanvasGroup cgGroup;
        Image cgImage;
        Coroutine cgRoutine;

        // 화면 중앙 알림(미션 완료 등).
        CanvasGroup toastGroup;
        Text toastText;
        Coroutine toastRoutine;

        Font font;
        bool visible;

        public Text DialogueText => dialogueText;
        public bool IsVisible => visible;
        /// <summary>True while the player is typing in the text field (so global keys like Space are ignored).</summary>
        public bool IsInputFocused => inputField != null && inputField.isFocused;

        // ----- palette -----
        static readonly Color Dim       = new Color(0f, 0f, 0f, 0.45f);
        static readonly Color BoxBg     = new Color(0.06f, 0.07f, 0.10f, 0.92f);
        static readonly Color Accent    = new Color(0.62f, 0.78f, 0.90f, 1f);
        static readonly Color FieldBg   = new Color(0.12f, 0.13f, 0.17f, 0.95f);
        static readonly Color InputBg   = new Color(0.16f, 0.19f, 0.26f, 0.98f);   // 입력칸(구별용, 살짝 밝게)
        static readonly Color InputBgOff= new Color(0.09f, 0.10f, 0.13f, 0.95f);   // 입력칸 비활성
        static readonly Color TrackBg   = new Color(0.15f, 0.05f, 0.08f, 0.95f);
        static readonly Color TrustCol  = new Color(0.45f, 0.80f, 0.55f, 1f);
        static readonly Color LifeCol   = new Color(0.86f, 0.42f, 0.34f, 1f);  // 턴 게이지(목숨바) 채움
        static readonly Color LifeTrack = new Color(0.10f, 0.04f, 0.05f, 0.85f);

        public void Build()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");

            EnsureEventSystem();

            var canvasGO = NewUI("VN_Canvas", transform);
            var canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            canvasGO.AddComponent<GraphicRaycaster>();
            var scaler = canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            // Root holds a slight dim of the 3D scene + a CanvasGroup for fade transitions.
            var root = NewUI("VN_Root", canvasGO.transform);
            rootGroup = root.AddComponent<CanvasGroup>();
            var dim = root.AddComponent<Image>();
            dim.color = Dim;
            Stretch(root.GetComponent<RectTransform>());

            BuildBackground(root.transform);// 장소 배경(맨 뒤) + 밤 틴트. dim 위, 스탠딩 아래.
            BuildStanding(root.transform);  // 큰 VN 스탠딩(중앙) — 배경 위·상황CG 아래. 작은 프로필과 별개.
            BuildCgLayer(root.transform);   // 상황 이미지(POV) — 스탠딩 위 · 대사창 아래 (대사는 CG 위에 읽힘)

            // 대사 UI 묶음(토글 대상). 이 그룹만 숨기면 배경·CG·토스트·토글버튼은 그대로 보인다.
            var chrome = NewUI("DialogueChrome", root.transform);
            chromeGroup = chrome.AddComponent<CanvasGroup>();
            Stretch(chrome.GetComponent<RectTransform>());
            var chromeT = chrome.transform;

            // chrome = '화면 하단 대사 묶음'만(토글로 내리는 대상). 상단 게이지·선택지는 chrome 밖 → 토글해도 개입 없음.
            BuildBottomPanel(chromeT); // 하단 대사 영역을 감싸는 패널(뒤에 렌더)
            BuildPortrait(chromeT);    // ★ 작은 프로필(대사창 옆 고정 위치) — 절대 불변. 복구.
            BuildDialogueBox(chromeT);
            BuildTrustBar(chromeT);
            BuildInputRow(chromeT);
            BuildLeaveButton(chromeT);
            BuildControlsHint(chromeT);

            BuildTurnGauge(root.transform);   // 상단 우측 게이지 — 토글 영향 안 받게 chrome 밖
            BuildChoices(root.transform);     // 상단 선택지 — 토글 영향 안 받게 chrome 밖

            // 중앙 토스트(F8/F9 개발자 알림 등)는 canvas 직속 — root(rootGroup)에 두면 탐방 중 SetVisible(false)로 같이 꺼져
            // 개발자 확인이 막힌다. 그래서 root 밖에 둬 대화/탐방 어디서든 항상 뜨게 한다.
            BuildCenterToast(canvasGO.transform);
            BuildChoiceList(canvasGO.transform);   // 세로 선택지 리스트(밤 지목·각성) — canvas 직속, 평소엔 숨김

            SetVisible(false, instant: true);
        }

        // ---------------------------------------------------------------- panels

        // 이벤트 CG 레이어: 검정 배경(레터박스) + 가운데 거의 전체화면 이미지(preserveAspect). CanvasGroup으로 페이드.
        void BuildCgLayer(Transform parent)
        {
            var go = NewUI("CGLayer", parent);
            cgGroup = go.AddComponent<CanvasGroup>();
            cgGroup.alpha = 0f;
            cgGroup.blocksRaycasts = false;
            cgGroup.interactable = false;
            var backdrop = go.AddComponent<Image>();   // 여백 = 검정 (레터박스 감성)
            backdrop.color = Color.black;
            backdrop.raycastTarget = false;
            Stretch(go.GetComponent<RectTransform>());

            var imgGO = NewUI("CG", go.transform);
            cgImage = imgGO.AddComponent<Image>();
            cgImage.preserveAspect = true;             // 비율 유지 → 남는 부분은 검정 배경이 보임
            cgImage.raycastTarget = false;
            var rt = imgGO.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(36, 36);        // 살짝만 테두리(검정) 남김
            rt.offsetMax = new Vector2(-36, -36);
        }

        // 하단 대사 영역 전체를 감싸는 패널(약 70% 높이). 다른 요소들은 이 위에 렌더된다.
        void BuildBottomPanel(Transform parent)
        {
            var go = NewUI("BottomPanel", parent);
            var img = go.AddComponent<Image>();
            img.color = new Color(0.04f, 0.05f, 0.08f, 0.95f);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0, 0); rt.anchorMax = new Vector2(1, 0); rt.pivot = new Vector2(0.5f, 0);
            rt.offsetMin = new Vector2(20, 8);
            rt.offsetMax = new Vector2(-20, 312);   // 하단을 감싸는 패널(높이 ~304 = 기존의 약 70%)
            var line = NewUI("AccentLine", go.transform);
            line.AddComponent<Image>().color = Accent;
            var lrt = line.GetComponent<RectTransform>();
            lrt.anchorMin = new Vector2(0, 1); lrt.anchorMax = new Vector2(1, 1); lrt.pivot = new Vector2(0.5f, 1);
            lrt.sizeDelta = new Vector2(0, 3); lrt.anchoredPosition = Vector2.zero;
        }

        // 대사창 토글 버튼(우상단, 항상 보임). 누르면 대사 UI 묶음(chromeGroup)을 숨기거나 되살린다.
        void BuildDialogueToggle(Transform parent)
        {
            var go = NewUI("DialogueToggle", parent);
            var img = go.AddComponent<Image>(); img.color = new Color(0.12f, 0.14f, 0.20f, 0.85f);
            var btn = go.AddComponent<Button>(); btn.targetGraphic = img;
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0, 1);   // 좌상단(우상단 턴 게이지와 안 겹치게)
            rt.sizeDelta = new Vector2(120, 48); rt.anchoredPosition = new Vector2(20, -20);
            dialogueToggleLabel = MakeText(go.transform, "대사 ▾", 22, TextAnchor.MiddleCenter, FontStyle.Bold);
            dialogueToggleLabel.color = Color.white; Stretch(dialogueToggleLabel.rectTransform);
            btn.onClick.AddListener(ToggleDialogueChrome);
        }

        /// <summary>대사 UI 묶음(대사창·초상화·입력 등)을 숨기거나 되살린다(배경·CG 감상용). CG·토스트·토글버튼은 유지.</summary>
        public void ToggleDialogueChrome()
        {
            chromeHidden = !chromeHidden;
            ApplyChrome();
        }

        void ApplyChrome()
        {
            if (chromeGroup != null)
            {
                chromeGroup.alpha = chromeHidden ? 0f : 1f;
                chromeGroup.blocksRaycasts = !chromeHidden;
                chromeGroup.interactable = !chromeHidden;
            }
            if (dialogueToggleLabel != null) dialogueToggleLabel.text = chromeHidden ? "대사 ▸" : "대사 ▾";
        }

        void BuildBackground(Transform parent)
        {
            // 장소 배경: 풀스크린 RawImage(Texture 바로 사용 → Sprite 변환 불필요). 비어 있으면 투명.
            var bgGO = NewUI("Background", parent);
            bgRaw = bgGO.AddComponent<RawImage>();
            bgRaw.raycastTarget = false;
            bgRaw.color = new Color(1, 1, 1, 0f);   // 텍스처 지정 전엔 투명(뒤 dim/씬 보임)
            Stretch(bgGO.GetComponent<RectTransform>());

            // 밤 틴트(배경 위·스탠딩 아래). 기본 꺼짐.
            var tintGO = NewUI("NightTint", parent);
            bgTint = tintGO.AddComponent<Image>();
            bgTint.raycastTarget = false;
            bgTint.color = new Color(0.05f, 0.07f, 0.16f, 0f);  // 짙은 남색, 알파 0(꺼짐)
            Stretch(tintGO.GetComponent<RectTransform>());
        }

        /// <summary>대화 장소 배경을 설정. null이면 투명(배경 없음).</summary>
        public void SetBackground(Texture tex)
        {
            if (bgRaw == null) return;
            bgRaw.texture = tex;
            bgRaw.color = tex != null ? Color.white : new Color(1, 1, 1, 0f);
        }

        /// <summary>밤 틴트 on/off(낮/밤). 배경만 어둡게, 스탠딩은 그대로.</summary>
        public void SetNight(bool night)
        {
            if (bgTint == null) return;
            var c = bgTint.color; c.a = night ? 0.45f : 0f; bgTint.color = c;
        }

        // ★ 작은 프로필(대사창 옆 좌하단 고정 슬롯) — 위치 절대 불변. 원본 그대로.
        void BuildPortrait(Transform parent)
        {
            // 좌측 프로필 칼럼 맨 위: 캐릭터 이미지(그 밑에 이름·신뢰도). 배경 슬롯을 둬 비어 있어도 자리가 보인다.
            var slot = NewUI("PortraitSlot", parent);
            var slotImg = slot.AddComponent<Image>();
            slotImg.color = new Color(0.10f, 0.12f, 0.16f, 0.92f);
            var srt = slot.GetComponent<RectTransform>();
            srt.pivot = new Vector2(0, 0);
            srt.anchorMin = srt.anchorMax = new Vector2(0, 0);
            srt.sizeDelta = new Vector2(200, 196);
            srt.anchoredPosition = new Vector2(40, 96);

            var go = NewUI("Portrait", slot.transform);
            portrait = go.AddComponent<Image>();
            portrait.preserveAspect = true;
            portrait.color = new Color(1, 1, 1, 0.0f); // hidden until a sprite is set
            Stretch(go.GetComponent<RectTransform>());
        }

        // 큰 VN 스탠딩(중앙, 배경 위·상황CG 아래). 작은 프로필과 완전 별개의 레이어.
        void BuildStanding(Transform parent)
        {
            var go = NewUI("Standing", parent);
            standingImg = go.AddComponent<Image>();
            standingImg.preserveAspect = true;
            standingImg.raycastTarget = false;
            standingImg.color = new Color(1, 1, 1, 0f); // 스프라이트 지정 전엔 숨김
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);  // 하단 중앙 기준
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(900, 1080);                 // 크게(세로 거의 풀 화면). 비율은 그림 따라 유지
            rt.anchoredPosition = new Vector2(0, 0);
        }

        Coroutine standingCo;

        /// <summary>큰 중앙 스탠딩 설정. null이면 숨김. fade=true면 페이드인 등장(대화 시작 연출).
        /// 작은 프로필(SetPortrait)과 별개.</summary>
        public void SetStanding(Sprite sprite, bool fade = false)
        {
            if (!standingImg) return;
            if (standingCo != null) { StopCoroutine(standingCo); standingCo = null; }
            standingImg.sprite = sprite;
            if (sprite == null) { standingImg.color = new Color(1, 1, 1, 0f); return; }
            if (fade) { standingImg.color = new Color(1, 1, 1, 0f); standingCo = StartCoroutine(FadeStanding()); }
            else standingImg.color = Color.white;
        }

        System.Collections.IEnumerator FadeStanding()
        {
            float t = 0f; const float dur = 0.4f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                var c = standingImg.color; c.a = Mathf.Clamp01(t / dur); standingImg.color = c;
                yield return null;
            }
            standingImg.color = Color.white;
            standingCo = null;
        }

        void BuildDialogueBox(Transform parent)
        {
            var box = NewUI("DialogueBox", parent);
            var bg = box.AddComponent<Image>();
            bg.color = BoxBg;
            // 진행 클릭은 '대사 박스'에서만. 빈 공간 클릭으론 진행 안 됨.
            // + 일지/소지품 열림(rootGroup.blocksRaycasts=false)·대사창 숨김(chromeHidden)·입력칸 포커스 땐 무시.
            var boxBtn = box.AddComponent<Button>();
            boxBtn.transition = Selectable.Transition.None; boxBtn.targetGraphic = bg;
            boxBtn.onClick.AddListener(() =>
            {
                if (IsInputFocused || chromeHidden) return;
                if (rootGroup != null && (!rootGroup.blocksRaycasts || rootGroup.alpha < 0.99f)) return; // 일지 등 위에 떠 있으면 무시
                OnDialogueClick?.Invoke();
            });
            // 대사 영역: 좌측 프로필 칼럼(초상화·이름·신뢰도) 오른쪽으로, 하단을 넓게 채운다.
            var rt = box.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0, 0);
            rt.anchorMax = new Vector2(1, 0);
            rt.offsetMin = new Vector2(256, 92);
            rt.offsetMax = new Vector2(-36, 296);

            // Accent line at the top of the box.
            var line = NewUI("AccentLine", box.transform);
            var lineImg = line.AddComponent<Image>();
            lineImg.color = Accent;
            var lrt = line.GetComponent<RectTransform>();
            lrt.anchorMin = new Vector2(0, 1);
            lrt.anchorMax = new Vector2(1, 1);
            lrt.pivot = new Vector2(0.5f, 1);
            lrt.sizeDelta = new Vector2(0, 3);
            lrt.anchoredPosition = Vector2.zero;

            // 이름표: 좌측 프로필 칼럼에서 '초상화 바로 아래'(신뢰도 위)에 둔다.
            var nameGO = NewUI("NamePlate", parent);
            namePlate = nameGO;
            var nameBg = nameGO.AddComponent<Image>();
            nameBg.color = Accent;
            var nrt = nameGO.GetComponent<RectTransform>();
            nrt.pivot = new Vector2(0, 0);
            nrt.anchorMin = nrt.anchorMax = new Vector2(0, 0);
            nrt.sizeDelta = new Vector2(200, 40);
            nrt.anchoredPosition = new Vector2(40, 52);
            nameText = MakeText(nameGO.transform, "이름", 26, TextAnchor.MiddleCenter, FontStyle.Bold);
            nameText.color = new Color(0.05f, 0.06f, 0.09f);
            Stretch(nameText.rectTransform);

            // The dialogue body text (typewriter writes here).
            dialogueText = MakeText(box.transform, "", 32, TextAnchor.UpperLeft, FontStyle.Normal);
            dialogueText.color = Color.white;
            dialogueText.raycastTarget = false;   // 클릭은 박스 버튼이 받게(텍스트가 막지 않게)
            var drt = dialogueText.rectTransform;
            drt.anchorMin = new Vector2(0, 0);
            drt.anchorMax = new Vector2(1, 1);
            drt.offsetMin = new Vector2(34, 26);
            drt.offsetMax = new Vector2(-34, -34);

            // "Space / click to continue" hint, bottom-right inside the box (intro only).
            advanceHint = MakeText(box.transform, "▸ Space / 클릭으로 계속", 22, TextAnchor.LowerRight, FontStyle.Italic);
            advanceHint.color = new Color(Accent.r, Accent.g, Accent.b, 0.85f);
            var hrt = advanceHint.rectTransform;
            hrt.anchorMin = hrt.anchorMax = new Vector2(1, 0);
            hrt.pivot = new Vector2(1, 0);
            hrt.sizeDelta = new Vector2(360, 34);
            hrt.anchoredPosition = new Vector2(-18, 12);
            advanceHint.enabled = false;

            // Skip 버튼: 대화 패널 하단 좌측. 미리 작성된 인트로 대화를 건너뛴다.
            var skipGO = NewUI("SkipButton", box.transform);
            skipButton = skipGO;
            var skipImg = skipGO.AddComponent<Image>();
            skipImg.color = FieldBg;
            var skipBtn = skipGO.AddComponent<Button>();
            skipBtn.targetGraphic = skipImg;
            var skColors = skipBtn.colors;
            skColors.highlightedColor = new Color(0.20f, 0.34f, 0.46f, 1f);
            skColors.pressedColor = Accent;
            skipBtn.colors = skColors;
            var skrt = skipGO.GetComponent<RectTransform>();
            skrt.pivot = new Vector2(0, 0);
            skrt.anchorMin = skrt.anchorMax = new Vector2(0, 0);
            skrt.sizeDelta = new Vector2(150, 44);
            skrt.anchoredPosition = new Vector2(18, 12);
            var skipLabel = MakeText(skipGO.transform, "Skip ▷▷", 24, TextAnchor.MiddleCenter, FontStyle.Bold);
            skipLabel.color = new Color(0.85f, 0.90f, 0.95f);
            Stretch(skipLabel.rectTransform);
            skipBtn.onClick.AddListener(() => OnSkipClicked?.Invoke());
            skipGO.SetActive(false); // 인트로 동안만 표시
        }

        // 신뢰도 체력바: 화면 좌측, 초상화 바로 아래. (초상화 = x[40,370], y[90,630])
        void BuildTrustBar(Transform parent)
        {
            var container = NewUI("TrustBar", parent);
            trustBarGO = container;
            var rt = container.GetComponent<RectTransform>();
            rt.pivot = new Vector2(0, 0);
            rt.anchorMin = rt.anchorMax = new Vector2(0, 0);
            rt.sizeDelta = new Vector2(200, 36);     // 좌측 프로필 칼럼: 이름 바로 아래
            rt.anchoredPosition = new Vector2(40, 14);

            // Label.
            var label = MakeText(container.transform, "신뢰도", 24, TextAnchor.MiddleLeft, FontStyle.Bold);
            label.color = Accent;
            var lrt = label.rectTransform;
            lrt.anchorMin = new Vector2(0, 0);
            lrt.anchorMax = new Vector2(0, 1);
            lrt.pivot = new Vector2(0, 0.5f);
            lrt.sizeDelta = new Vector2(96, 0);
            lrt.anchoredPosition = new Vector2(2, 0);

            // Track.
            var track = NewUI("Track", container.transform);
            var trackImg = track.AddComponent<Image>();
            trackImg.color = TrackBg;
            var trt = track.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(0, 0);
            trt.anchorMax = new Vector2(1, 1);
            trt.offsetMin = new Vector2(102, 8);
            trt.offsetMax = new Vector2(0, -8);

            // Fill (width driven by anchorMax.x in SetTrust).
            var fill = NewUI("Fill", track.transform);
            var fillImg = fill.AddComponent<Image>();
            fillImg.color = TrustCol;
            trustFill = fill.GetComponent<RectTransform>();
            trustFill.anchorMin = new Vector2(0, 0);
            trustFill.anchorMax = new Vector2(0.5f, 1);
            trustFill.offsetMin = Vector2.zero;
            trustFill.offsetMax = Vector2.zero;

            // Value text over the track.
            trustValueText = MakeText(track.transform, "50", 24, TextAnchor.MiddleCenter, FontStyle.Bold);
            trustValueText.color = Color.white;
            Stretch(trustValueText.rectTransform);
        }

        // 일차별 대화 턴 게이지(목숨바): 화면 우측 상단 구석. 턴 쓸수록 줄어든다.
        void BuildTurnGauge(Transform parent)
        {
            var container = NewUI("TurnGauge", parent);
            turnGaugeGO = container;
            var rt = container.GetComponent<RectTransform>();
            rt.pivot = new Vector2(1, 1);
            rt.anchorMin = rt.anchorMax = new Vector2(1, 1);
            rt.sizeDelta = new Vector2(330, 78);
            rt.anchoredPosition = new Vector2(-28, -22);

            // Day 라벨 (윗줄).
            dayText = MakeText(container.transform, "Day 1", 28, TextAnchor.UpperRight, FontStyle.Bold);
            dayText.color = Accent;
            var drt = dayText.rectTransform;
            drt.anchorMin = new Vector2(0, 1);
            drt.anchorMax = new Vector2(1, 1);
            drt.pivot = new Vector2(0.5f, 1);
            drt.sizeDelta = new Vector2(0, 34);
            drt.anchoredPosition = Vector2.zero;

            // Track (아랫줄).
            var track = NewUI("Track", container.transform);
            var trackImg = track.AddComponent<Image>();
            trackImg.color = LifeTrack;
            var trt = track.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(0, 0);
            trt.anchorMax = new Vector2(1, 0);
            trt.pivot = new Vector2(0.5f, 0);
            trt.sizeDelta = new Vector2(0, 34);
            trt.anchoredPosition = Vector2.zero;

            // Fill (남은 턴 비율, 우→좌로 줄도록 좌측 고정 채움).
            var fill = NewUI("Fill", track.transform);
            var fillImg = fill.AddComponent<Image>();
            fillImg.color = LifeCol;
            turnFill = fill.GetComponent<RectTransform>();
            turnFill.anchorMin = new Vector2(0, 0);
            turnFill.anchorMax = new Vector2(1, 1);
            turnFill.offsetMin = Vector2.zero;
            turnFill.offsetMax = Vector2.zero;

            turnText = MakeText(track.transform, "30 / 30", 24, TextAnchor.MiddleCenter, FontStyle.Bold);
            turnText.color = Color.white;
            Stretch(turnText.rectTransform);
        }

        // 예상 답변 선택지: '대사창 바로 위' 가로 3칸(하단 대화 클러스터에 묶어 가시성↑).
        // 누르면 그 문장이 내 발언으로 전송된다. (대사창 x범위와 맞춰 정렬)
        void BuildChoices(Transform parent)
        {
            var container = NewUI("Choices", parent);
            var rt = container.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(1, 1);
            rt.pivot = new Vector2(0.5f, 1);
            rt.offsetMin = new Vector2(40, -210);   // 화면 상단 가로 띠(턴 게이지·조작안내 아래)
            rt.offsetMax = new Vector2(-40, -120);

            for (int i = 0; i < 3; i++)
            {
                int index = i;
                var btnGO = NewUI("Choice" + i, container.transform);
                var img = btnGO.AddComponent<Image>();
                img.color = FieldBg;
                var btn = btnGO.AddComponent<Button>();
                btn.targetGraphic = img;
                var colors = btn.colors;
                colors.highlightedColor = new Color(0.20f, 0.34f, 0.46f, 1f);
                colors.pressedColor = Accent;
                btn.colors = colors;

                // 가로 3등분 (좌→우), 칸 사이 8px 간격.
                var brt = btnGO.GetComponent<RectTransform>();
                brt.anchorMin = new Vector2(i / 3f, 0);
                brt.anchorMax = new Vector2((i + 1) / 3f, 1);
                brt.offsetMin = new Vector2(i == 0 ? 0 : 8, 0);
                brt.offsetMax = new Vector2(i == 2 ? 0 : -8, 0);
                brt.anchoredPosition = Vector2.zero;

                var label = MakeText(btnGO.transform, "", 23, TextAnchor.MiddleCenter, FontStyle.Normal);
                label.color = new Color(0.85f, 0.90f, 0.95f);
                var lrt = label.rectTransform;
                lrt.anchorMin = Vector2.zero;
                lrt.anchorMax = Vector2.one;
                lrt.offsetMin = new Vector2(14, 6);
                lrt.offsetMax = new Vector2(-14, -6);

                btn.onClick.AddListener(() => OnChoiceClicked?.Invoke(index));
                choiceButtons[i] = btn;
                choiceLabels[i] = label;
            }
        }

        // 큰 세로 선택지 리스트(밤 처형 지목·각성 분기). 화면 중앙에 제목 + N개 버튼. 평소엔 숨김.
        void BuildChoiceList(Transform parent)
        {
            var panel = NewUI("ChoiceList", parent);
            choiceListPanel = panel;
            choiceListGroup = panel.AddComponent<CanvasGroup>();
            var dim = panel.AddComponent<Image>(); dim.color = new Color(0f, 0f, 0f, 0.5f);
            Stretch(panel.GetComponent<RectTransform>());

            var box = NewUI("Box", panel.transform);
            var vlg = box.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 12; vlg.childAlignment = TextAnchor.MiddleCenter;
            vlg.childControlWidth = true; vlg.childControlHeight = true;
            vlg.childForceExpandWidth = false; vlg.childForceExpandHeight = false;
            var fit = box.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var brt = box.GetComponent<RectTransform>();
            brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0.5f); brt.pivot = new Vector2(0.5f, 0.5f);
            brt.anchoredPosition = new Vector2(0, 40);

            choiceListTitle = MakeText(box.transform, "지목하라", 36, TextAnchor.MiddleCenter, FontStyle.Bold);
            choiceListTitle.color = Accent;
            var tle = choiceListTitle.gameObject.AddComponent<LayoutElement>(); tle.preferredHeight = 56; tle.preferredWidth = 560;

            for (int i = 0; i < 6; i++)
            {
                int idx = i;
                var bgo = NewUI("Pick" + i, box.transform);
                var img = bgo.AddComponent<Image>(); img.color = FieldBg;
                var btn = bgo.AddComponent<Button>(); btn.targetGraphic = img;
                var colors = btn.colors;
                colors.highlightedColor = new Color(0.45f, 0.10f, 0.12f, 1f);   // 처형 느낌의 붉은 강조
                colors.pressedColor = new Color(0.7f, 0.15f, 0.15f, 1f);
                btn.colors = colors;
                var le = bgo.AddComponent<LayoutElement>(); le.preferredWidth = 560; le.preferredHeight = 60;
                var label = MakeText(bgo.transform, "", 28, TextAnchor.MiddleCenter, FontStyle.Bold);
                label.color = new Color(0.92f, 0.94f, 0.97f); Stretch(label.rectTransform);
                btn.onClick.AddListener(() => onChoiceListPick?.Invoke(idx));
                listButtons.Add(btn); listLabels.Add(label);
            }
            choiceListGroup.alpha = 0f; choiceListGroup.blocksRaycasts = false; choiceListGroup.interactable = false;
        }

        /// <summary>세로 선택지 리스트 표시(밤 지목 등). title=상단 문구, options=버튼 텍스트들, onPick=선택 인덱스 콜백.</summary>
        public void ShowChoiceList(string title, string[] options, System.Action<int> onPick)
        {
            if (choiceListPanel == null) return;
            onChoiceListPick = onPick;
            if (choiceListTitle != null) choiceListTitle.text = title ?? "";
            for (int i = 0; i < listButtons.Count; i++)
            {
                bool has = options != null && i < options.Length && !string.IsNullOrWhiteSpace(options[i]);
                listButtons[i].gameObject.SetActive(has);
                if (has) listLabels[i].text = options[i];
            }
            choiceListGroup.alpha = 1f; choiceListGroup.blocksRaycasts = true; choiceListGroup.interactable = true;
        }

        public void HideChoiceList()
        {
            if (choiceListGroup == null) return;
            choiceListGroup.alpha = 0f; choiceListGroup.blocksRaycasts = false; choiceListGroup.interactable = false;
            onChoiceListPick = null;
        }

        /// <summary>시네마 모드(밤 처형·엔딩) — 입력칸·신뢰도·턴게이지·조작안내 숨기고 프로필/대사창/가운데idle만 남긴다.</summary>
        public void SetCinematicMode(bool on)
        {
            SetInputRowVisible(!on);
            SetLeaveVisible(false); SetSkipVisible(false);
            if (on) ClearSuggestions();
            if (trustBarGO) trustBarGO.SetActive(!on);
            if (controlsHintGO) controlsHintGO.SetActive(!on);
            if (turnGaugeGO) turnGaugeGO.SetActive(!on);
        }

        /// <summary>대사 한 줄 즉시 세팅(시네마용). narration=true면 이름표 숨김 + 지문 스타일. 클릭 진행은 OnDialogueClick으로.</summary>
        public void SetLine(string speaker, string text, bool narration)
        {
            SetNamePlateVisible(!narration);
            if (nameText) nameText.text = speaker ?? "";
            SetNarrationStyle(narration);
            if (dialogueText) dialogueText.text = text ?? "";
        }

        void BuildInputRow(Transform parent)
        {
            var row = NewUI("InputRow", parent);
            inputRow = row;
            var rt = row.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0, 0);
            rt.anchorMax = new Vector2(1, 0);
            rt.offsetMin = new Vector2(256, 14);    // 우측 대사 칼럼 정렬, 대사 박스 아래
            rt.offsetMax = new Vector2(-36, 84);

            // 입력 영역을 명확히 구별하는 배경 패널 + 좌측 강조 바 + 라벨.
            var rowBg = row.AddComponent<Image>();
            rowBg.color = new Color(0.03f, 0.04f, 0.06f, 0.85f);
            var leftBar = NewUI("AccentBar", row.transform);
            var barImg = leftBar.AddComponent<Image>();
            barImg.color = Accent;
            var barRt = leftBar.GetComponent<RectTransform>();
            barRt.anchorMin = new Vector2(0, 0);
            barRt.anchorMax = new Vector2(0, 1);
            barRt.pivot = new Vector2(0, 0.5f);
            barRt.sizeDelta = new Vector2(6, 0);
            barRt.anchoredPosition = Vector2.zero;
            var caption = MakeText(row.transform, "✎ 내 답변", 20, TextAnchor.UpperLeft, FontStyle.Bold);
            caption.color = Accent;
            var caprt = caption.rectTransform;
            caprt.anchorMin = new Vector2(0, 1);
            caprt.anchorMax = new Vector2(0, 1);
            caprt.pivot = new Vector2(0, 1);
            caprt.sizeDelta = new Vector2(200, 22);
            caprt.anchoredPosition = new Vector2(16, 0);

            // Input field background.
            var fieldGO = NewUI("InputField", row.transform);
            inputFieldBg = fieldGO.AddComponent<Image>();
            inputFieldBg.color = InputBg;
            var frt = fieldGO.GetComponent<RectTransform>();
            frt.anchorMin = new Vector2(0, 0);
            frt.anchorMax = new Vector2(1, 1);
            frt.offsetMin = new Vector2(16, 8);
            frt.offsetMax = new Vector2(-180, -26);

            inputField = fieldGO.AddComponent<InputField>();
            inputField.targetGraphic = inputFieldBg;
            inputField.lineType = InputField.LineType.SingleLine;

            inputPlaceholder = MakeText(fieldGO.transform, "여기에 답을 입력하고 Enter…", 26, TextAnchor.MiddleLeft, FontStyle.Italic);
            inputPlaceholder.color = new Color(1, 1, 1, 0.45f);
            PadStretch(inputPlaceholder.rectTransform, 18, 6);
            var placeholder = inputPlaceholder;

            var textComp = MakeText(fieldGO.transform, "", 26, TextAnchor.MiddleLeft, FontStyle.Normal);
            textComp.color = Color.white;
            textComp.supportRichText = false;
            PadStretch(textComp.rectTransform, 18, 6);

            inputField.textComponent = textComp;
            inputField.placeholder = placeholder;

            // Send button.
            var sendGO = NewUI("Send", row.transform);
            var sendImg = sendGO.AddComponent<Image>();
            sendImg.color = Accent;
            sendButton = sendGO.AddComponent<Button>();
            sendButton.targetGraphic = sendImg;
            var srt = sendGO.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(1, 0);
            srt.anchorMax = new Vector2(1, 1);
            srt.pivot = new Vector2(1, 0.5f);
            srt.sizeDelta = new Vector2(160, 0);
            srt.anchoredPosition = Vector2.zero;
            var sendLabel = MakeText(sendGO.transform, "전송", 28, TextAnchor.MiddleCenter, FontStyle.Bold);
            sendLabel.color = new Color(0.05f, 0.06f, 0.09f);
            Stretch(sendLabel.rectTransform);

            sendButton.onClick.AddListener(SubmitFromField);
            inputField.onSubmit.AddListener(_ => SubmitFromField());
        }

        void SubmitFromField()
        {
            string text = inputField.text?.Trim();
            if (string.IsNullOrEmpty(text)) return;
            inputField.text = "";
            OnSubmitText?.Invoke(text);
        }

        // 'K → 다른 장소로 이동' 버튼: 화면 상단 중앙. 평소 숨김, 자유 대화 중 K로 토글해 띄운다.
        void BuildLeaveButton(Transform parent)
        {
            var go = NewUI("LeaveButton", parent);
            leaveButton = go;
            var img = go.AddComponent<Image>();
            img.color = new Color(0.20f, 0.12f, 0.28f, 0.98f);
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.highlightedColor = new Color(0.34f, 0.22f, 0.44f, 1f);
            colors.pressedColor = Accent;
            btn.colors = colors;
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1);
            rt.pivot = new Vector2(0.5f, 1);
            rt.sizeDelta = new Vector2(420, 60);
            rt.anchoredPosition = new Vector2(0, -64);
            var label = MakeText(go.transform, "다른 장소로 이동 ▶", 26, TextAnchor.MiddleCenter, FontStyle.Bold);
            label.color = Color.white;
            Stretch(label.rectTransform);
            btn.onClick.AddListener(() => OnLeaveClicked?.Invoke());
            go.SetActive(false);
        }

        // 화면 중앙 알림(미션 완료 등): 페이드인 → 잠깐 유지 → 페이드아웃.
        void BuildCenterToast(Transform parent)
        {
            var go = NewUI("CenterToast", parent);
            toastGroup = go.AddComponent<CanvasGroup>();
            toastGroup.alpha = 0f; toastGroup.blocksRaycasts = false; toastGroup.interactable = false;
            var bg = go.AddComponent<Image>(); bg.color = new Color(0.05f, 0.07f, 0.10f, 0.94f);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0, 130);
            // 내용(여러 줄 = F9 로스터)에 맞춰 박스가 자동으로 커지도록. 단일 줄(미션 완료)도 그대로 예쁘게 들어맞는다.
            var vlg = go.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(56, 56, 30, 34);
            vlg.childAlignment = TextAnchor.MiddleCenter;
            vlg.childControlWidth = true; vlg.childControlHeight = true;
            vlg.childForceExpandWidth = false; vlg.childForceExpandHeight = false;
            var fit = go.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            // 하단 강조선 — 레이아웃 영향 없이 박스 바닥에 고정.
            var accent = NewUI("Edge", go.transform);
            accent.AddComponent<Image>().color = Accent;
            accent.AddComponent<LayoutElement>().ignoreLayout = true;
            var art = accent.GetComponent<RectTransform>();
            art.anchorMin = new Vector2(0, 0); art.anchorMax = new Vector2(1, 0); art.pivot = new Vector2(0.5f, 0);
            art.sizeDelta = new Vector2(0, 4); art.anchoredPosition = Vector2.zero;
            toastText = MakeText(go.transform, "", 34, TextAnchor.MiddleCenter, FontStyle.Bold);
            toastText.color = new Color(0.55f, 0.92f, 0.62f, 1f);
            toastText.horizontalOverflow = HorizontalWrapMode.Overflow;
            toastText.verticalOverflow = VerticalWrapMode.Overflow;
            toastText.lineSpacing = 1.15f;
        }

        /// <summary>화면 중앙에 알림을 잠깐 띄운다(미션 완료 등). hold = 유지 시간(초).</summary>
        public void ShowCenterToast(string msg, float hold = 1.9f)
        {
            if (toastText == null) return;
            toastPinned = false;
            toastText.text = msg;
            if (toastRoutine != null) StopCoroutine(toastRoutine);
            toastRoutine = StartCoroutine(ToastRoutine(hold));
        }

        bool toastPinned;
        public bool IsCenterToastPinned => toastPinned;

        /// <summary>고정 토스트 토글(F9 디버그용) — 켜져 있으면 끄고, 꺼져 있으면 끌 때까지 중앙에 고정 표시.</summary>
        public void ToggleCenterToast(string msg)
        {
            if (toastText == null) return;
            if (toastPinned) { HideCenterToast(); return; }
            toastPinned = true;
            toastText.text = msg;
            if (toastRoutine != null) StopCoroutine(toastRoutine);
            toastRoutine = StartCoroutine(ToastFade(1f, 0.2f));
        }

        /// <summary>고정 토스트 끄기(페이드아웃).</summary>
        public void HideCenterToast()
        {
            if (toastText == null) return;
            toastPinned = false;
            if (toastRoutine != null) StopCoroutine(toastRoutine);
            toastRoutine = StartCoroutine(ToastFade(0f, 0.3f));
        }

        System.Collections.IEnumerator ToastRoutine(float hold)
        {
            yield return ToastFade(1f, 0.25f);
            yield return new WaitForSecondsRealtime(Mathf.Max(0.1f, hold));
            yield return ToastFade(0f, 0.4f);
            toastRoutine = null;
        }

        System.Collections.IEnumerator ToastFade(float target, float dur)
        {
            float start = toastGroup.alpha; float t = 0f;
            while (t < dur) { t += Time.unscaledDeltaTime; toastGroup.alpha = Mathf.Lerp(start, target, t / dur); yield return null; }
            toastGroup.alpha = target;
        }

        // 조작 안내(상시): 좌상단. 우상단 턴 게이지와 대칭으로 HUD를 이룬다(설명이 흩어지지 않게).
        void BuildControlsHint(Transform parent)
        {
            var t = MakeText(parent, "Enter 전송  ·  J 일지  ·  I 소지품  ·  K 이동  ·  U 탐색(대화끝→3D)  ·  H 대사창  ·  N 밤  ·  L 추천",
                             20, TextAnchor.UpperLeft, FontStyle.Normal);
            controlsHintGO = t.gameObject;
            t.color = new Color(0.62f, 0.68f, 0.74f, 0.9f);
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0, 1);
            rt.sizeDelta = new Vector2(900, 30);
            rt.anchoredPosition = new Vector2(28, -22);
        }

        // ---------------------------------------------------------------- public API

        public void SetName(string n) { if (nameText) nameText.text = n; }

        /// <summary>Show/hide the whole typing row. Hidden during the scripted intro
        /// (so it's clearly a "press Space to advance" situation and Space isn't eaten
        /// by the focused text field).</summary>
        public void SetInputRowVisible(bool on)
        {
            if (inputRow) inputRow.SetActive(on);
            if (!on) ClearFocus(); // never leave the EventSystem selecting a hidden field
        }

        /// <summary>Show the "▸ Space / click to continue" hint (intro lines only).</summary>
        public void SetAdvanceHint(bool on) { if (advanceHint) advanceHint.enabled = on; }

        /// <summary>Force keyboard focus onto the text field so the player can type at once.</summary>
        public void FocusInput()
        {
            if (!inputField || !inputField.gameObject.activeInHierarchy || !inputField.interactable) return;
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(inputField.gameObject);
            inputField.ActivateInputField();
        }

        /// <summary>Release focus and clear any stale EventSystem selection pointing at our
        /// field — a selected-but-deactivated object is a classic cause of UI soft-locks.</summary>
        public void ClearFocus()
        {
            if (inputField) inputField.DeactivateInputField();
            if (EventSystem.current != null && inputField != null &&
                EventSystem.current.currentSelectedGameObject == inputField.gameObject)
                EventSystem.current.SetSelectedGameObject(null);
        }

        /// <summary>Hide the name plate for narration lines (지문), show it for spoken lines.</summary>
        public void SetNamePlateVisible(bool on) { if (namePlate) namePlate.SetActive(on); }

        /// <summary>Switch the dialogue text styling: narration (지문) = muted italic,
        /// spoken dialogue (대사) = normal white. Standard ADV visual-novel convention.</summary>
        public void SetNarrationStyle(bool narration)
        {
            if (!dialogueText) return;
            dialogueText.fontStyle = narration ? FontStyle.Italic : FontStyle.Normal;
            dialogueText.color = narration ? new Color(0.78f, 0.82f, 0.88f, 1f) : Color.white;
        }

        public void SetPortrait(Sprite sprite)
        {
            if (!portrait) return;
            portrait.sprite = sprite;
            portrait.color = sprite != null ? Color.white : new Color(1, 1, 1, 0f);
        }

        /// <summary>이벤트 CG를 페이드인 → holdSeconds 유지 → 페이드아웃. 노드가 이미지를 가질 때 호출.
        /// fill=true면 풀샷(비율 무시, 화면 꽉 채움 — 가장자리 잘릴 수 있음), false면 비율유지+레터박스.</summary>
        public void ShowImage(Sprite sprite, float holdSeconds, float fade = 0.5f, bool fill = false)
        {
            if (cgGroup == null) return;
            if (sprite == null) { HideImage(); return; }
            if (cgRoutine != null) StopCoroutine(cgRoutine);
            cgImage.sprite = sprite;
            cgImage.enabled = true;
            LayoutCg(sprite, fill);
            cgRoutine = StartCoroutine(CgBeat(holdSeconds, Mathf.Max(0.01f, fade)));   // hold<0 = 클릭까지 유지
        }

        /// <summary>CG 배치. fill=true면 화면 꽉(비율 무시). fill=false면 비율유지로 화면에 맞춰 키우고
        /// '상단 정렬' — 남는 아래/옆 여백은 검정 backdrop이 채운다(배경 안 비침).</summary>
        void LayoutCg(Sprite sp, bool fill)
        {
            if (cgImage == null) return;
            var rt = cgImage.rectTransform;
            if (fill)
            {
                cgImage.preserveAspect = false;
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = Vector2.zero;
                return;
            }
            cgImage.preserveAspect = true;
            float cw = 1920f, ch = 1080f;
            float sw = sp != null ? sp.rect.width : cw, sh = sp != null ? sp.rect.height : ch;
            if (sw <= 0f || sh <= 0f) { sw = cw; sh = ch; }
            float scale = Mathf.Min(cw / sw, ch / sh);      // 비율유지로 화면 안에 최대로
            rt.anchorMin = new Vector2(0.5f, 1f); rt.anchorMax = new Vector2(0.5f, 1f); rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(sw * scale, sh * scale);
            rt.anchoredPosition = Vector2.zero;             // 상단에 딱 붙임
        }

        /// <summary>CG를 즉시 숨긴다(신 전환·자유대화 진입·종료 시).</summary>
        public void HideImage()
        {
            if (cgRoutine != null) { StopCoroutine(cgRoutine); cgRoutine = null; }
            if (cgGroup != null) cgGroup.alpha = 0f;
        }

        System.Collections.IEnumerator CgBeat(float hold, float fade)
        {
            yield return FadeCg(1f, fade);
            if (hold < 0f) { cgRoutine = null; yield break; }   // 음수 = 유지(수동 HideImage까지). 클릭 진행용.
            if (hold > 0f) yield return new WaitForSecondsRealtime(hold);
            yield return FadeCg(0f, fade);
            cgRoutine = null;
        }

        System.Collections.IEnumerator FadeCg(float target, float dur)
        {
            float start = cgGroup.alpha;
            float t = 0f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                cgGroup.alpha = Mathf.Lerp(start, target, t / dur);
                yield return null;
            }
            cgGroup.alpha = target;
        }

        public void SetTrust(int value)
        {
            value = Mathf.Clamp(value, 0, 100);
            if (trustFill) trustFill.anchorMax = new Vector2(value / 100f, 1f);
            if (trustValueText) trustValueText.text = value.ToString();
        }

        /// <summary>인트로 스킵 버튼 표시/숨김 (자유 대화 중엔 숨김).</summary>
        public void SetSkipVisible(bool on) { if (skipButton) skipButton.SetActive(on); }

        /// <summary>'다른 장소로 이동' 버튼 표시/숨김 (K로 토글).</summary>
        public void SetLeaveVisible(bool on) { if (leaveButton) leaveButton.SetActive(on); }

        /// <summary>우상단 일차별 턴 게이지(목숨바) 갱신. used = 이번 일차에 쓴 턴.</summary>
        public void SetTurnGauge(int day, int used, int total)
        {
            int remaining = Mathf.Max(0, total - used);
            if (dayText) dayText.text = $"Day {day}";
            if (turnText) turnText.text = $"{remaining} / {total}";
            if (turnFill) turnFill.anchorMax = new Vector2(total > 0 ? (float)remaining / total : 0f, 1f);
        }

        /// <summary>Show the three suggested replies. Empty/short arrays hide the extra buttons.</summary>
        public void SetSuggestions(string[] suggestions)
        {
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                bool has = suggestions != null && i < suggestions.Length && !string.IsNullOrWhiteSpace(suggestions[i]);
                choiceButtons[i].gameObject.SetActive(has);
                if (has) choiceLabels[i].text = suggestions[i];
            }
        }

        public void ClearSuggestions() => SetSuggestions(null);

        /// <summary>Disable input while the AI is thinking. 입력칸은 숨기지 않고 '흐리게'만 — 항상 위치가 보이게.</summary>
        public void SetInteractable(bool on)
        {
            if (inputField) inputField.interactable = on;
            if (sendButton) sendButton.interactable = on;
            foreach (var b in choiceButtons) if (b) b.interactable = on;
            if (inputFieldBg) inputFieldBg.color = on ? InputBg : InputBgOff;
            if (inputPlaceholder) inputPlaceholder.text = on ? "여기에 답을 입력하고 Enter…" : "…상대가 말하는 중";
        }

        /// <summary>대사창(VN 패널 전체)을 잠시 숨기거나 되살린다 — 일지/소지품이 열리면 겹쳐 보이지 않게.
        /// visible 플래그는 건드리지 않으므로 키 입력/상태는 유지된다.</summary>
        public void SetContentVisible(bool on)
        {
            if (chromeGroup == null) return;
            // 일지/소지품이 열리면 '대사창 묶음(chrome)'만 숨긴다. 배경·스탠딩(root)은 뒤에 그대로 둬서
            // '대화 장소를 떠난' 느낌이 안 나게(몰입 유지). 대사 박스가 일지 위로 비치는 문제도 막힌다.
            bool show = on && visible;
            chromeGroup.alpha = show ? 1f : 0f;
            chromeGroup.blocksRaycasts = show;
            if (!show) ClearFocus();
        }

        public void SetVisible(bool show, bool instant = false)
        {
            visible = show;
            if (show) { chromeHidden = false; ApplyChrome(); }  // 대화 진입 땐 대사창을 항상 다시 보이게
            if (!show) ClearFocus(); // drop focus so it can't soft-lock the next panel
            if (!rootGroup) return;
            rootGroup.blocksRaycasts = show;
            rootGroup.interactable = show;
            if (instant) { rootGroup.alpha = show ? 1f : 0f; return; }
            StopAllCoroutines();
            StartCoroutine(Fade(show ? 1f : 0f));
        }

        System.Collections.IEnumerator Fade(float target)
        {
            float start = rootGroup.alpha;
            float t = 0f;
            const float dur = 0.25f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                rootGroup.alpha = Mathf.Lerp(start, target, t / dur);
                yield return null;
            }
            rootGroup.alpha = target;
        }

        // ---------------------------------------------------------------- helpers

        void EnsureEventSystem()
        {
            var existing = FindFirstObjectByType<EventSystem>();
            if (existing != null)
            {
                // A module with no actions assigned produces zero pointer/click events,
                // which silently makes the whole UI unclickable. Repair it.
                var mod = existing.GetComponent<InputSystemUIInputModule>();
                if (mod != null && mod.actionsAsset == null) mod.AssignDefaultActions();
                return;
            }
            var es = new GameObject("EventSystem", typeof(EventSystem));
            var module = es.AddComponent<InputSystemUIInputModule>();
            // CRITICAL: without actions the module emits no pointer/click/navigation events,
            // so clicking (and thus focusing the input field) does nothing. Assign the
            // built-in default UI actions so the UI is interactive.
            module.AssignDefaultActions();
        }

        static GameObject NewUI(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        static void PadStretch(RectTransform rt, float x, float y)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(x, y);
            rt.offsetMax = new Vector2(-x, -y);
        }

        Text MakeText(Transform parent, string content, int size, TextAnchor anchor, FontStyle style)
        {
            var go = NewUI("Text", parent);
            var t = go.AddComponent<Text>();
            t.font = font;
            t.text = content;
            t.fontSize = size;
            t.fontStyle = style;
            t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }
    }
}
