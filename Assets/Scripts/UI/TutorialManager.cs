using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class TutorialManager : MonoBehaviour
{
    [Header("UI ���")]
    public GameObject tutorialPanel;
    public Image imageDisplay;
    public TMP_Text descriptionText;
    public Button leftArrowButton;
    public Button rightArrowButton;
    public Button closeButton;

    [Header("�����̵� ������")]
    public TutorialSlide[] slides; // �����̵� �迭

    [Header("���� �� �ڵ����� ����")]
    public bool openOnStart = false;

    // 튜토리얼이 닫힐 때 알림(게이트용 — GameStartManager가 이걸 기다렸다 다음 진행).
    public event System.Action OnTutorialClosed;

    private int currentIndex = 0;

    void Start()
    {
        leftArrowButton.onClick.AddListener(OnLeftArrow);
        rightArrowButton.onClick.AddListener(OnRightArrow);
        closeButton.onClick.AddListener(CloseTutorial);
        //���ǹ�
        if (openOnStart) OpenTutorial();
    }

    void Update()
    {
        if (tutorialPanel != null && tutorialPanel.activeSelf)
        {
            // FPS 카메라가 매 프레임 커서를 잠그므로, 튜토리얼 중엔 도로 풀어 클릭 가능하게(+화면 안 돌게).
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            // 이전: Q / ←
            if (Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.LeftArrow)) OnLeftArrow();
            // 다음: E / → (마지막 슬라이드에서 또 누르면 닫기 → 대화로)
            else if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.RightArrow))
            {
                if (slides != null && currentIndex < slides.Length - 1) OnRightArrow();
                else CloseTutorial();
            }
            // 언제든 건너뛰기/닫기: Esc
            else if (Input.GetKeyDown(KeyCode.Escape)) CloseTutorial();
        }
    }

    public void OpenTutorial()
    {
        currentIndex = 0;
        tutorialPanel.SetActive(true);
        InputBlocker.Block();   // FPS 카메라·이동·아이템 멈춤 → 마우스로 화면 안 돌고, 클릭이 UI로 감
        Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        EnsureProceedButton();
        UpdateDisplay();
    }

    public void CloseTutorial()
    {
        tutorialPanel.SetActive(false);
        InputBlocker.Unblock();   // 조작 복귀
        Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
        Time.timeScale = 1f;
        OnTutorialClosed?.Invoke();   // 닫힘 알림(게이트 진행 → 에이바 대화)
    }

    // 마지막 슬라이드에서만 뜨는 "에이바와의 대화를 진행하시겠습니까?" 버튼(런타임 생성, 한글=Legacy 폰트).
    GameObject proceedButton;
    void EnsureProceedButton()
    {
        if (proceedButton != null || tutorialPanel == null) return;
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");

        proceedButton = new GameObject("ProceedButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        proceedButton.transform.SetParent(tutorialPanel.transform, false);
        var rt = (RectTransform)proceedButton.transform;
        rt.anchorMin = new Vector2(0.5f, 0f); rt.anchorMax = new Vector2(0.5f, 0f); rt.pivot = new Vector2(0.5f, 0f);
        rt.sizeDelta = new Vector2(820, 100); rt.anchoredPosition = new Vector2(0, 70);
        var img = proceedButton.GetComponent<Image>(); img.color = new Color(0.20f, 0.32f, 0.48f, 0.98f);
        var btn = proceedButton.GetComponent<Button>(); btn.targetGraphic = img;
        var col = btn.colors; col.highlightedColor = new Color(0.30f, 0.45f, 0.64f); col.pressedColor = new Color(0.15f, 0.24f, 0.36f); btn.colors = col;
        btn.onClick.AddListener(CloseTutorial);

        var lblGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer));
        lblGo.transform.SetParent(proceedButton.transform, false);
        var lbl = lblGo.AddComponent<Text>();
        lbl.font = font; lbl.text = "에이바와의 대화를 진행하시겠습니까?   (클릭 / E)";
        lbl.fontSize = 30; lbl.fontStyle = FontStyle.Bold; lbl.alignment = TextAnchor.MiddleCenter;
        lbl.color = Color.white; lbl.raycastTarget = false;
        var lrt = lbl.rectTransform; lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one; lrt.offsetMin = Vector2.zero; lrt.offsetMax = Vector2.zero;

        proceedButton.SetActive(false);
    }

    void OnLeftArrow()
    {
        if (currentIndex > 0)
        {
            currentIndex--;
            UpdateDisplay();
        }
    }

    void OnRightArrow()
    {
        if (currentIndex < slides.Length - 1)
        {
            currentIndex++;
            UpdateDisplay();
        }
    }

    void UpdateDisplay()
    {
        // ���� �����̵� ������ ��������
        TutorialSlide current = slides[currentIndex];

        // �ؽ�Ʈ & �̹��� ������Ʈ
        descriptionText.text = current.description;
        imageDisplay.sprite = current.image;
        if (imageDisplay != null) imageDisplay.enabled = (current.image != null);   // 이미지 없으면 흰 박스 안 보이게

        // ȭ��ǥ ǥ�� ��Ģ
        leftArrowButton.gameObject.SetActive(currentIndex > 0);
        rightArrowButton.gameObject.SetActive(currentIndex < slides.Length - 1);

        // 마지막 슬라이드에서만 "대화 진행" 버튼 표시
        bool last = slides != null && currentIndex == slides.Length - 1;
        if (proceedButton != null) proceedButton.SetActive(last);
    }
}