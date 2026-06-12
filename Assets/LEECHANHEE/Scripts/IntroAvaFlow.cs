using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace VisualNovel
{
    /// <summary>SCENE1 인트로 흐름(독립 — 남의 코드 안 건드림, 자기 UI 런타임 생성).
    /// 에이바와 예시 대화 → "지금 만나러 가시겠습니까?" 패널+버튼.
    ///  · [만나러 가겠다] 또는 Enter → SCENE2 로드
    ///  · U → "만나러 가고 싶거든, 언제든 말씀해주세요" 후 닫고 탐방 복귀(다시 F로 호출 가능)
    /// 사용: 빈 GameObject에 이 컴포넌트만 붙이고 scene2Name·대사만 채우면 됨.</summary>
    public class IntroAvaFlow : MonoBehaviour
    {
        [Header("진입")]
        [Tooltip("Play 시 인트로 자동 시작. 끄면 talkKey로 시작.")]
        public bool autoStartOnPlay = true;
        [Tooltip("에이바 옆에서 다시 말 걸 때 키(거절 후 재호출).")]
        public KeyCode talkKey = KeyCode.F;
        public KeyCode advanceKey = KeyCode.Space;   // 대사 진행
        public KeyCode acceptKey = KeyCode.Return;   // 만나러 가겠다(키보드)
        public KeyCode declineKey = KeyCode.U;       // 대화 끝내기

        [Header("에이바 인트로 대사 (예시 — 자유 수정)")]
        public string speakerName = "에이바";
        [TextArea(2, 4)] public string[] introLines = new[]
        {
            "…깨어나셨군요. 이 안개 섬에 오신 걸 환영합니다, 탐정님.",
            "이곳엔 다섯 사람이 있습니다. 그중 단 하나만이… 진짜 사람이에요.",
            "나머지는 그를 흉내 내는 무언가. 당신은 '대화'로 진짜를 가려내야 합니다.",
            "낮엔 사람들과 이야기하고, 밤엔 한 명을 지목하세요. 나흘 뒤 안개가 걷힙니다.",
            "조작은 간단해요. WASD로 걷고, 마우스로 둘러보고, F로 말을 걸고, 대화는 U로 끝냅니다.",
        };

        [Header("선택")]
        public string choicePrompt = "지금 만나러 가시겠습니까?";
        public string goButtonText = "만나러 가겠다";
        [TextArea(1, 3)] public string declineLine = "만나러 가고 싶거든, 언제든 말씀해주세요.";

        [Header("전환")]
        [Tooltip("[만나러 가겠다] 시 로드할 씬(SCENE2). Build Settings에 등록 필요.")]
        public string scene2Name = "SCENE2";

        // ---- 내부 ----
        Canvas canvas; CanvasGroup group; Text bodyText, nameText, hintText;
        GameObject choicePanel; Text choicePromptText; Font font;
        int line; bool running, atChoice, playedOnce;

        void Start()
        {
            Debug.Log($"[IntroAva] Start (autoStart={autoStartOnPlay}, lines={(introLines != null ? introLines.Length : 0)})");
            Build();
            if (autoStartOnPlay) BeginIntro();
        }

        // FPS 카메라가 매 프레임 커서를 잠그므로, 인트로 중엔 LateUpdate로 도로 풀어 커서를 보이게 한다.
        void LateUpdate()
        {
            if (running) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        }

        void Update()
        {
            if (!running)
            {
                if (Input.GetKeyDown(talkKey)) BeginIntro();   // 거절 후 다시 말 걸기
                return;
            }
            if (!atChoice)
            {
                if (Input.GetKeyDown(advanceKey) || Input.GetMouseButtonDown(0)) Advance();
            }
            else
            {
                if (Input.GetKeyDown(declineKey)) Decline();
                else if (Input.GetKeyDown(acceptKey)) Go();
            }
        }

        public void BeginIntro()
        {
            running = true; atChoice = false;
            group.alpha = 1f; group.blocksRaycasts = true;
            choicePanel.SetActive(false);
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;   // 버튼 클릭 가능하게
            if (playedOnce) { line = introLines.Length; ShowChoice(); }      // 두 번째부턴 바로 선택
            else { line = -1; Advance(); }
        }

        void Advance()
        {
            line++;
            if (line < introLines.Length)
            {
                nameText.text = speakerName;
                bodyText.text = introLines[line];
                hintText.text = "▸ Space / 클릭으로 계속";
            }
            else ShowChoice();
        }

        void ShowChoice()
        {
            playedOnce = true; atChoice = true;
            nameText.text = speakerName;
            bodyText.text = choicePrompt;
            hintText.text = "[만나러 가겠다] / Enter · U = 나중에";
            choicePromptText.text = choicePrompt;
            choicePanel.SetActive(true);
        }

        void Go()
        {
            if (string.IsNullOrWhiteSpace(scene2Name) || !Application.CanStreamedLevelBeLoaded(scene2Name))
            {
                bodyText.text = $"(SCENE2 '{scene2Name}' 미연결 — Build Settings에 추가 필요)";
                hintText.text = ""; choicePanel.SetActive(false); return;
            }
            SceneManager.LoadScene(scene2Name);
        }

        void Decline()
        {
            atChoice = false;
            bodyText.text = declineLine;
            hintText.text = "";
            choicePanel.SetActive(false);
            StartCoroutine(CloseAfter(1.8f));
        }

        IEnumerator CloseAfter(float s)
        {
            yield return new WaitForSeconds(s);
            running = false;
            group.alpha = 0f; group.blocksRaycasts = false;
            // 탐방 복귀: FPS 조작 위해 커서 다시 잠금(저쪽 카메라가 다시 잡으면 무시됨)
            Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
        }

        // ---- UI 런타임 생성 ----
        void Build()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            EnsureEventSystem();

            var go = NewUI("IntroAva_Canvas", transform);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 200;
            go.AddComponent<GraphicRaycaster>();
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            var root = NewUI("Root", go.transform);
            group = root.AddComponent<CanvasGroup>();
            Stretch(root.GetComponent<RectTransform>());

            // 하단 대사 박스
            var box = NewUI("Box", root.transform);
            box.AddComponent<Image>().color = new Color(0.04f, 0.05f, 0.08f, 0.93f);
            var brt = box.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0.1f, 0); brt.anchorMax = new Vector2(0.9f, 0); brt.pivot = new Vector2(0.5f, 0);
            brt.sizeDelta = new Vector2(0, 300); brt.anchoredPosition = new Vector2(0, 60);

            nameText = MakeText(box.transform, "", 30, TextAnchor.UpperLeft, FontStyle.Bold);
            nameText.color = new Color(0.7f, 0.85f, 1f);
            var nrt = nameText.rectTransform; nrt.anchorMin = new Vector2(0, 1); nrt.anchorMax = new Vector2(1, 1); nrt.pivot = new Vector2(0.5f, 1);
            nrt.sizeDelta = new Vector2(-60, 44); nrt.anchoredPosition = new Vector2(0, -16);

            bodyText = MakeText(box.transform, "", 30, TextAnchor.UpperLeft, FontStyle.Normal);
            bodyText.color = Color.white;
            var drt = bodyText.rectTransform; drt.anchorMin = Vector2.zero; drt.anchorMax = Vector2.one;
            drt.offsetMin = new Vector2(30, 56); drt.offsetMax = new Vector2(-30, -64);

            hintText = MakeText(box.transform, "", 22, TextAnchor.LowerRight, FontStyle.Italic);
            hintText.color = new Color(0.7f, 0.8f, 0.9f, 0.85f);
            var hrt = hintText.rectTransform; hrt.anchorMin = new Vector2(0, 0); hrt.anchorMax = new Vector2(1, 0); hrt.pivot = new Vector2(0.5f, 0);
            hrt.sizeDelta = new Vector2(-30, 34); hrt.anchoredPosition = new Vector2(0, 12);

            // 선택 패널(대사 위, 버튼)
            choicePanel = NewUI("ChoicePanel", root.transform);
            choicePanel.AddComponent<Image>().color = new Color(0.08f, 0.10f, 0.14f, 0.97f);
            var crt = choicePanel.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0.5f, 0); crt.anchorMax = new Vector2(0.5f, 0); crt.pivot = new Vector2(0.5f, 0);
            crt.sizeDelta = new Vector2(540, 160); crt.anchoredPosition = new Vector2(0, 384);

            choicePromptText = MakeText(choicePanel.transform, "", 26, TextAnchor.UpperCenter, FontStyle.Bold);
            choicePromptText.color = Color.white;
            var pprt = choicePromptText.rectTransform; pprt.anchorMin = new Vector2(0, 1); pprt.anchorMax = new Vector2(1, 1); pprt.pivot = new Vector2(0.5f, 1);
            pprt.sizeDelta = new Vector2(-20, 42); pprt.anchoredPosition = new Vector2(0, -14);

            var btnGO = NewUI("GoButton", choicePanel.transform);
            var btnImg = btnGO.AddComponent<Image>(); btnImg.color = new Color(0.22f, 0.32f, 0.45f);
            var btn = btnGO.AddComponent<Button>(); btn.targetGraphic = btnImg;
            var col = btn.colors; col.highlightedColor = new Color(0.34f, 0.48f, 0.64f); btn.colors = col;
            btn.onClick.AddListener(Go);
            var bgrt = btnGO.GetComponent<RectTransform>(); bgrt.anchorMin = new Vector2(0.5f, 0); bgrt.anchorMax = new Vector2(0.5f, 0); bgrt.pivot = new Vector2(0.5f, 0);
            bgrt.sizeDelta = new Vector2(320, 64); bgrt.anchoredPosition = new Vector2(0, 22);
            var btxt = MakeText(btnGO.transform, goButtonText, 26, TextAnchor.MiddleCenter, FontStyle.Bold);
            btxt.color = Color.white; Stretch(btxt.rectTransform);

            group.alpha = 0f; group.blocksRaycasts = false;
            choicePanel.SetActive(false);
        }

        static void EnsureEventSystem()
        {
            if (FindObjectOfType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem));
            es.AddComponent<StandaloneInputModule>();   // Active Input = Both 환경에서 동작
        }

        static GameObject NewUI(string n, Transform p)
        {
            var g = new GameObject(n, typeof(RectTransform));
            g.transform.SetParent(p, false);
            return g;
        }
        static void Stretch(RectTransform rt) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero; }
        Text MakeText(Transform p, string s, int sz, TextAnchor a, FontStyle st)
        {
            var g = NewUI("T", p); var t = g.AddComponent<Text>();
            t.font = font; t.text = s; t.fontSize = sz; t.alignment = a; t.fontStyle = st;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; t.raycastTarget = false;
            return t;
        }
    }
}
