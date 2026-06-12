using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using VisualNovel.Data;

namespace VisualNovel
{
    /// <summary>
    /// The character-selection screen ("who do you approach first?"). Built entirely
    /// from code at runtime (like <see cref="VisualNovelUI"/>): a dim backdrop, the
    /// current objective banner, and a grid of clickable character panels — each with
    /// a portrait slot (placeholder until a sprite is assigned), name, and location.
    /// Clicking a panel raises <see cref="OnChosen"/> with the picked roster entry.
    /// </summary>
    public class CharacterSelectUI : MonoBehaviour
    {
        public event Action<GameConfig.RosterEntry> OnChosen;
        /// <summary>Raised when the "go to X?" confirm modal opens / is cancelled — lets the
        /// app-level FSM know whether ESC should cancel the modal or close the dialogue.</summary>
        public event Action OnConfirmOpened;
        public event Action OnConfirmCancelled;

        /// <summary>True while the confirm modal is on screen.</summary>
        public bool IsConfirmOpen => confirmRoot != null && confirmRoot.activeSelf;

        /// <summary>진행 상태(사라진 인물·일차). 있으면 사라진 인물은 패널에서 숨기고 밤 지목을 처리한다.</summary>
        public GameSession session;
        /// <summary>밤 연출의 '마지막 유언'을 AI로 생성할 때 쓴다. 없거나 키 없으면 기본 대사로 폴백.</summary>
        public GeminiClient gemini;
        /// <summary>대사창(자유대화) UI. 데브 클라이맥스 점프 때 이전 대화가 남지 않도록 잠시 숨기고, 끝나면 되돌린다.</summary>
        public VisualNovelUI dialogueUI;

        CanvasGroup rootGroup;
        Font font;
        bool visible;

        GameConfig config;          // Refresh()용
        GameObject gridGO;          // 패널 다시 그릴 컨테이너
        Text dayBanner;             // 현재 일차 표시
        GameObject selectCanvasGO;  // Select_Canvas (밤 모달을 rootGroup 밖 독립 캔버스로 둘 때 부모)
        GameObject nightRoot;       // 밤 지목 모달(독립 캔버스 — 대화 장소 위 오버레이)
        /// <summary>밤 지목을 '취소'했을 때(처형 안 함). Bootstrap이 대화로 복귀시킨다.</summary>
        public event System.Action OnNightCancelled;
        /// <summary>밤 처형이 끝났을 때(다음 날). Bootstrap이 대화를 닫고 로스터로.</summary>
        public event System.Action OnNightExecuted;
        GameObject confirmRoot, movingRoot;
        Text confirmLabel, movingLabel;
        GameConfig.RosterEntry pending;

        // 밤 연출(시네마틱) 오버레이: 초상화 + 이름 + 본문(유언/사망/아이템) + 클릭 힌트.
        GameObject cinemaRoot;
        Image cinemaPortrait;      // 가운데 큰 idle(스탠딩)
        Image cinemaProfile;       // 하단 작은 프로필(SCENE2 대화 구조 — 프로필 밑에 이름·대사)
        GameObject cinemaDialogueChrome;   // 하단 대사창 묶음(프로필+이름+대사창). 순수 POV([CG]만) 땐 통째로 숨김.
        Image cinemaCG;            // POV·풀스크린 상황 이미지(대본 [CG:id]로 등장/퇴장)
        bool cgActive;             // 상황 CG가 떠 있는 동안엔 인물 초상화를 덮어쓰지 않는다.
        Text cinemaName, cinemaBody, cinemaHint;
        bool cinemaClicked;

        [Tooltip("Seconds the '이동 중…' transition is shown after confirming.")]
        public float moveTransitionSeconds = 0.9f;

        public bool IsVisible => visible;

        // ----- palette -----
        static readonly Color Backdrop  = new Color(0.02f, 0.03f, 0.05f, 0.92f);
        static readonly Color PanelBg   = new Color(0.08f, 0.10f, 0.14f, 0.96f);
        static readonly Color PanelHi   = new Color(0.16f, 0.26f, 0.36f, 1f);
        static readonly Color Accent    = new Color(0.62f, 0.78f, 0.90f, 1f);
        static readonly Color Muted      = new Color(0.70f, 0.76f, 0.82f, 1f);
        static readonly Color PortraitBg = new Color(0.14f, 0.17f, 0.22f, 1f);

        public void Build(GameConfig config)
        {
            this.config = config;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");

            var canvasGO = NewUI("Select_Canvas", transform);
            selectCanvasGO = canvasGO;
            var canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 90;
            canvasGO.AddComponent<GraphicRaycaster>();
            var scaler = canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            var root = NewUI("Select_Root", canvasGO.transform);
            rootGroup = root.AddComponent<CanvasGroup>();
            var dim = root.AddComponent<Image>();
            dim.color = Backdrop;
            Stretch(root.GetComponent<RectTransform>());

            BuildHeader(root.transform, config);
            BuildGrid(root.transform, config);
            BuildDayBar(root.transform);
            BuildConfirmModal(root.transform);
            BuildMovingOverlay(root.transform);
            BuildNightModal(canvasGO.transform);   // rootGroup 밖(캔버스 직속) — 로스터와 독립적으로 장소 위에 뜬다
            BuildCinemaOverlay(root.transform);

            SetVisible(false, instant: true);
        }

        void BuildHeader(Transform parent, GameConfig config)
        {
            // Title.
            var title = MakeText(parent, config != null ? config.gameTitle : "", 56, TextAnchor.UpperCenter, FontStyle.Bold);
            title.color = Accent;
            var trt = title.rectTransform;
            trt.anchorMin = new Vector2(0, 1);
            trt.anchorMax = new Vector2(1, 1);
            trt.pivot = new Vector2(0.5f, 1);
            trt.sizeDelta = new Vector2(-160, 80);
            trt.anchoredPosition = new Vector2(0, -60);

            // (단계/목표 배너는 몰입을 위해 표시하지 않음 — 게임 진행은 GameConfig가 내부적으로만 사용)

            // Prompt.
            var prompt = MakeText(parent, config != null ? config.selectPrompt : "", 32, TextAnchor.UpperCenter, FontStyle.Bold);
            prompt.color = Color.white;
            var prt = prompt.rectTransform;
            prt.anchorMin = new Vector2(0, 1);
            prt.anchorMax = new Vector2(1, 1);
            prt.pivot = new Vector2(0.5f, 1);
            prt.sizeDelta = new Vector2(-160, 50);
            prt.anchoredPosition = new Vector2(0, -150);
        }

        void BuildGrid(Transform parent, GameConfig config)
        {
            gridGO = NewUI("Grid", parent);
            var grt = gridGO.GetComponent<RectTransform>();
            grt.anchorMin = new Vector2(0.5f, 0.5f);
            grt.anchorMax = new Vector2(0.5f, 0.5f);
            grt.pivot = new Vector2(0.5f, 0.5f);
            grt.sizeDelta = new Vector2(1500, 820);
            grt.anchoredPosition = new Vector2(0, -90);

            var grid = gridGO.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(440, 380);
            grid.spacing = new Vector2(30, 30);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 3;
            grid.childAlignment = TextAnchor.MiddleCenter;

            if (config == null) return;
            foreach (var entry in config.SelectableEntries())
                BuildPanel(gridGO.transform, entry);   // 사라진 인물도 표시(흐릿+X) — 클릭하면 그 장소엔 갈 수 있음.
        }

        /// <summary>패널을 다시 그린다(사라진 인물 제외) + 일차 배너 갱신. 선택 화면으로 돌아올 때 호출.</summary>
        public void Refresh()
        {
            if (gridGO != null)
            {
                for (int i = gridGO.transform.childCount - 1; i >= 0; i--)
                    Destroy(gridGO.transform.GetChild(i).gameObject);
                if (config != null)
                    foreach (var entry in config.SelectableEntries())
                        BuildPanel(gridGO.transform, entry);   // 사라진 인물도 흐릿+X로 남김(장소 방문 가능).
            }
            if (dayBanner != null && session != null)
                dayBanner.text = $"Day {session.day} · {(session.phase == GameSession.Phase.Night ? "밤" : "낮")}";
        }

        void BuildPanel(Transform parent, GameConfig.RosterEntry entry)
        {
            var p = entry.profile;
            bool dead = session != null && p != null && !session.IsAlive(p.characterId);  // 사라진 인물

            var panelGO = NewUI("Panel_" + (p != null ? p.characterId : "?"), parent);
            var bg = panelGO.AddComponent<Image>();
            bg.color = dead ? new Color(PanelBg.r * 0.55f, PanelBg.g * 0.55f, PanelBg.b * 0.55f, PanelBg.a) : PanelBg;
            var btn = panelGO.AddComponent<Button>();
            btn.targetGraphic = bg;
            var colors = btn.colors;
            colors.highlightedColor = PanelHi;
            colors.pressedColor = Accent;
            btn.colors = colors;
            btn.onClick.AddListener(() => RequestConfirm(entry));

            // Portrait slot (placeholder tint + initial when no sprite is assigned).
            var portGO = NewUI("Portrait", panelGO.transform);
            var port = portGO.AddComponent<Image>();
            port.preserveAspect = true;
            bool hasSprite = p != null && p.portrait != null;
            port.sprite = hasSprite ? p.portrait : null;
            port.color = dead
                ? (hasSprite ? new Color(0.5f, 0.5f, 0.55f, 0.6f) : new Color(0.10f, 0.11f, 0.13f, 1f))  // 흐릿
                : (hasSprite ? Color.white : PortraitBg);
            var portRT = portGO.GetComponent<RectTransform>();
            portRT.anchorMin = new Vector2(0.5f, 1);
            portRT.anchorMax = new Vector2(0.5f, 1);
            portRT.pivot = new Vector2(0.5f, 1);
            portRT.sizeDelta = new Vector2(260, 260);
            portRT.anchoredPosition = new Vector2(0, -24);

            if (!hasSprite)
            {
                string initial = (p != null && !string.IsNullOrEmpty(p.displayName))
                    ? p.displayName.Substring(0, 1) : "?";
                var ph = MakeText(portGO.transform, initial, 90, TextAnchor.MiddleCenter, FontStyle.Bold);
                ph.color = new Color(0.45f, 0.55f, 0.65f, 1f);
                Stretch(ph.rectTransform);
            }

            // 사라진 인물: 초상화 위에 큰 X. (그래도 패널 클릭 = 그 장소 방문 가능)
            if (dead)
            {
                var x = MakeText(portGO.transform, "✕", 220, TextAnchor.MiddleCenter, FontStyle.Bold);
                x.color = new Color(0.86f, 0.22f, 0.22f, 0.92f);
                Stretch(x.rectTransform);
            }

            // Name.
            var name = MakeText(panelGO.transform, p != null ? p.displayName : "", 34, TextAnchor.MiddleCenter, FontStyle.Bold);
            name.color = Accent;
            var nrt = name.rectTransform;
            nrt.anchorMin = new Vector2(0, 0);
            nrt.anchorMax = new Vector2(1, 0);
            nrt.pivot = new Vector2(0.5f, 0);
            nrt.sizeDelta = new Vector2(-20, 56);
            nrt.anchoredPosition = new Vector2(0, 70);

            // Location.
            var loc = MakeText(panelGO.transform, p != null ? p.locationName : "", 24, TextAnchor.MiddleCenter, FontStyle.Normal);
            loc.color = Muted;
            var lrt = loc.rectTransform;
            lrt.anchorMin = new Vector2(0, 0);
            lrt.anchorMax = new Vector2(1, 0);
            lrt.pivot = new Vector2(0.5f, 0);
            lrt.sizeDelta = new Vector2(-20, 44);
            lrt.anchoredPosition = new Vector2(0, 24);
        }

        // ---------------------------------------------------------------- confirm + move

        void BuildConfirmModal(Transform parent)
        {
            confirmRoot = NewUI("ConfirmModal", parent);
            var blocker = confirmRoot.AddComponent<Image>(); // full-screen raycast blocker
            blocker.color = new Color(0f, 0f, 0f, 0.97f);   // 뒤 선택 그리드를 거의 가려 '이동 확인'만 보이게
            Stretch(confirmRoot.GetComponent<RectTransform>());

            var box = NewUI("Box", confirmRoot.transform);
            var boxImg = box.AddComponent<Image>();
            boxImg.color = PanelBg;
            var brt = box.GetComponent<RectTransform>();
            brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0.5f);
            brt.pivot = new Vector2(0.5f, 0.5f);
            brt.sizeDelta = new Vector2(760, 340);

            confirmLabel = MakeText(box.transform, "", 34, TextAnchor.UpperCenter, FontStyle.Bold);
            confirmLabel.color = Color.white;
            confirmLabel.supportRichText = false;
            var lrt = confirmLabel.rectTransform;
            lrt.anchorMin = new Vector2(0, 1);
            lrt.anchorMax = new Vector2(1, 1);
            lrt.pivot = new Vector2(0.5f, 1);
            lrt.sizeDelta = new Vector2(-60, 200);
            lrt.anchoredPosition = new Vector2(0, -44);

            ModalButton(box.transform, "예", new Vector2(-130, 44), Accent, new Color(0.05f, 0.06f, 0.09f), OnConfirm);
            ModalButton(box.transform, "아니오", new Vector2(130, 44), PanelHi, Color.white, CancelConfirm);
            confirmRoot.SetActive(false);
        }

        void ModalButton(Transform parent, string text, Vector2 anchoredPos, Color bg, Color fg, Action onClick)
        {
            var go = NewUI("Btn_" + text, parent);
            var img = go.AddComponent<Image>();
            img.color = bg;
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0);
            rt.pivot = new Vector2(0.5f, 0);
            rt.sizeDelta = new Vector2(220, 66);
            rt.anchoredPosition = anchoredPos;
            var label = MakeText(go.transform, text, 28, TextAnchor.MiddleCenter, FontStyle.Bold);
            label.color = fg;
            Stretch(label.rectTransform);
            btn.onClick.AddListener(() => onClick());
        }

        void BuildMovingOverlay(Transform parent)
        {
            movingRoot = NewUI("MovingOverlay", parent);
            var img = movingRoot.AddComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0.96f);
            Stretch(movingRoot.GetComponent<RectTransform>());
            movingLabel = MakeText(movingRoot.transform, "", 38, TextAnchor.MiddleCenter, FontStyle.Bold);
            movingLabel.color = Accent;
            movingLabel.supportRichText = false;
            Stretch(movingLabel.rectTransform);
            movingRoot.SetActive(false);
        }

        // ---------------------------------------------------------------- day bar + night nominate

        void BuildDayBar(Transform parent)
        {
            dayBanner = MakeText(parent, "", 30, TextAnchor.UpperLeft, FontStyle.Bold);
            dayBanner.color = Accent;
            var drt = dayBanner.rectTransform;
            drt.anchorMin = drt.anchorMax = new Vector2(0, 1);
            drt.pivot = new Vector2(0, 1);
            drt.sizeDelta = new Vector2(360, 44);
            drt.anchoredPosition = new Vector2(40, -40);
            // 밤 지목 버튼은 두지 않는다 — 몰입을 위해 N키(별도 키)로만 밤에 진입한다(OpenNightModal).
        }

        void BuildNightModal(Transform parent)
        {
            // 독립 캔버스(대사창 100·컷신 101 위 = 102)로 띄운다 → '대화 장소 위 오버레이'.
            // (rootGroup 아래 두면 로스터를 같이 켜야 보여 '시작 화면처럼' 보이던 문제 → 분리.)
            nightRoot = NewUI("NightModal", parent);
            var nc = nightRoot.AddComponent<Canvas>();
            nc.overrideSorting = true; nc.sortingOrder = 102;
            nightRoot.AddComponent<GraphicRaycaster>();
            var blocker = nightRoot.AddComponent<Image>();
            blocker.color = new Color(0.07f, 0.07f, 0.09f, 1f);   // 완전 불투명 흑백 스테이지 — 이전 씬 완전 차단 + 선택 강요
            Stretch(nightRoot.GetComponent<RectTransform>());
            nightRoot.SetActive(false);
        }

        // 밤 처형 = 흑백 배경 연출. URP 그레이스케일(BWTransition)로 3D 배경만 회색, 대화 UI는 그대로(POV·몰입).
        void SetNightBW(bool on)
        {
            if (BWTransition.Instance == null) new GameObject("[BWTransition]").AddComponent<BWTransition>();
            if (BWTransition.Instance != null) BWTransition.Instance.Fade(on, 0.7f);
        }

        // 밤 지목 모달을 매번 생존자 기준으로 새로 채워 연다.
        void OpenNight()
        {
            if (nightRoot == null) return;
            SetNightBW(true);   // 밤 진입 → 화면 흑백(다른 씬과 구별되는 처형 분위기)
            // 이전 대화/씬 잔재 제거 — VN 대화창을 숨겨 깨끗한 밤 화면으로(취소 시 Bootstrap이 복원).
            var vnui = FindObjectOfType<VisualNovelUI>();
            if (vnui != null) vnui.SetVisible(false);
            for (int i = nightRoot.transform.childCount - 1; i >= 0; i--)
                Destroy(nightRoot.transform.GetChild(i).gameObject);

            var box = NewUI("Box", nightRoot.transform);
            var boxImg = box.AddComponent<Image>();
            boxImg.color = PanelBg;
            var brt = box.GetComponent<RectTransform>();
            brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0.5f);
            brt.pivot = new Vector2(0.5f, 0.5f);
            brt.sizeDelta = new Vector2(760, 660);

            var title = MakeText(box.transform, "밤. 섬에서 사라지게 할 사람을 지목하라", 30, TextAnchor.UpperCenter, FontStyle.Bold);
            title.color = Accent;
            var trt = title.rectTransform;
            trt.anchorMin = new Vector2(0, 1); trt.anchorMax = new Vector2(1, 1); trt.pivot = new Vector2(0.5f, 1);
            trt.sizeDelta = new Vector2(-40, 60); trt.anchoredPosition = new Vector2(0, -24);

            int idx = 0;
            if (session != null)
                foreach (var s in session.Nominatable())   // 관리인(에이바) 제외
                {
                    string id = s.id, nm = s.displayName;
                    var b = NewUI("Nom_" + id, box.transform);
                    var bi = b.AddComponent<Image>();
                    bi.color = new Color(0.12f, 0.14f, 0.18f, 1f);
                    var bb = b.AddComponent<Button>();
                    bb.targetGraphic = bi;
                    var cc = bb.colors; cc.highlightedColor = PanelHi; cc.pressedColor = Accent; bb.colors = cc;
                    var rt = b.GetComponent<RectTransform>();
                    rt.anchorMin = new Vector2(0.5f, 1); rt.anchorMax = new Vector2(0.5f, 1); rt.pivot = new Vector2(0.5f, 1);
                    rt.sizeDelta = new Vector2(640, 74);
                    rt.anchoredPosition = new Vector2(0, -100 - idx * 84);
                    var lbl = MakeText(b.transform, nm, 28, TextAnchor.MiddleCenter, FontStyle.Bold);
                    lbl.color = Color.white;
                    Stretch(lbl.rectTransform);
                    bb.onClick.AddListener(() => Nominate(id));
                    idx++;
                }

            var cancel = NewUI("Cancel", box.transform);
            var ci = cancel.AddComponent<Image>();
            ci.color = PanelHi;
            var cb = cancel.AddComponent<Button>();
            cb.targetGraphic = ci;
            var crt = cancel.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0.5f, 0); crt.anchorMax = new Vector2(0.5f, 0); crt.pivot = new Vector2(0.5f, 0);
            crt.sizeDelta = new Vector2(240, 64); crt.anchoredPosition = new Vector2(0, 24);
            var cl = MakeText(cancel.transform, "취소", 26, TextAnchor.MiddleCenter, FontStyle.Bold);
            cl.color = Color.white;
            Stretch(cl.rectTransform);
            cb.onClick.AddListener(CloseNight);

            nightRoot.SetActive(true);
        }

        /// <summary>밤 지목 오버레이가 떠 있는가(ESC 라우팅용).</summary>
        public bool IsNightOpen => nightRoot != null && nightRoot.activeSelf;
        /// <summary>밤 지목 취소(ESC 등 외부에서).</summary>
        public void CancelNight() => CloseNight();

        // 취소: 밤 오버레이만 닫고 '처형 안 함'을 알린다 → Bootstrap이 대화로 복귀(로스터로 안 감).
        void CloseNight()
        {
            if (nightRoot != null) nightRoot.SetActive(false);
            SetNightBW(false);   // 지목 취소 → 컬러 복귀
            OnNightCancelled?.Invoke();
        }

        /// <summary>밤 지목 모달을 연다(외부에서 자동/수동 밤 전환 시 호출).</summary>
        public void OpenNightModal() => OpenNight();

        void Nominate(string id)
        {
            if (nightRoot != null) nightRoot.SetActive(false);
            SetVisible(true);   // 컷신(cinemaRoot)은 rootGroup 아래 → 처형 연출이 보이도록 select 캔버스를 켠다
            StartCoroutine(NightRemove(id));
        }

        // 상황 POV(있으면) 풀스크린으로 띄움 — 대사창(cinemaDialogueChrome)은 그대로 위에 둬서 대사 위에 깔린 배경처럼.
        System.Collections.IEnumerator ShowPovBehind(string id)
        {
            Sprite sp = config != null ? config.SituationImageById(id) : null;
            if (sp == null || cinemaCG == null) yield break;
            cinemaCG.sprite = sp;
            if (cinemaPortrait != null) cinemaPortrait.color = new Color(1f, 1f, 1f, 0f);   // 인물 idle 숨김(POV가 대신)
            if (cinemaProfile != null) cinemaProfile.color = new Color(1f, 1f, 1f, 0f);      // ★작은 프로필도 숨김 — 직전 NPC 프로필 잔류 방지
            cgActive = true;
            yield return FadeCinemaCG(1f, 0.4f);
        }
        System.Collections.IEnumerator HidePovBehind()
        {
            if (!cgActive) yield break;
            cgActive = false;
            yield return FadeCinemaCG(0f, 0.4f);
        }

        // 밤 처형 연출: 주최자 납득→"바로 처리하겠습니다" → 그 NPC와 어울리는 1~3턴 대사 →
        // 뒤돌아 떠나는 이미지(stateSprites "leaving") → 사망 + 유품 드랍 → 제거+다음 날.
        //  POV: '처형확인_{이름}'=에이바 "정말?" 비트, '처형_{이름}'=그 인물 처형 비트(GameConfig.situationImages).
        System.Collections.IEnumerator NightRemove(string id)
        {
            var prof = ProfileFor(id);
            var host = HostProfile();
            string nm = prof != null ? prof.displayName : (session != null ? (session.Get(id)?.displayName ?? id) : id);
            string hostNm = host != null ? host.displayName : "관리인";
            string core = prof != null && prof.persona != null ? prof.persona.core : "";
            // ⚠ 죽음 드랍 폐기 — 아이템은 외부 3D 탐색씬에서만 줍는다(위치 기준 bool). 밤 처형은 인물만 사라진다.

            ShowCinema(prof);   // 평상시 초상화

            // ── 1) 관리인(Ava): 대사 → 납득하고 퇴장. GameConfig에 대본 있으면 '같은 형식'으로, 없으면 기본 3줄.
            string nightScript = config != null ? config.nightAvaIntroScript : null;
            if (!string.IsNullOrWhiteSpace(nightScript))
            {
                yield return PlayScript(nightScript.Replace("{대상}", nm), hostNm, config != null && !string.IsNullOrWhiteSpace(config.playerName) ? config.playerName : "나");
            }
            else
            {
                // 관리인(에이바): 가운데 idle + 하단 작은 프로필.
                Sprite hostStand = host != null ? host.standing : null;   // ★큰 자리=idle 스탠딩만. 프로필 폴백 금지.
                cinemaPortrait.sprite = hostStand;
                cinemaPortrait.color = hostStand != null ? Color.white : new Color(1f, 1f, 1f, 0f);
                if (cinemaProfile != null) { cinemaProfile.sprite = host != null ? host.portrait : null; cinemaProfile.color = (host != null && host.portrait != null) ? Color.white : new Color(1f, 1f, 1f, 0f); }
                cinemaName.text = hostNm;
                cinemaBody.text = $"{nm}… 정말, 그 사람이라고 보십니까?";
                cinemaHint.text = "";
                yield return WaitClickOrSeconds(3.5f);
                yield return ShowPovBehind("에이바_v1");   // ★에이바 처형 POV(처형2부터). 인물 공통 1장 — 유지.
                cinemaBody.text = "…후회 없는 선택이신가요?";
                yield return WaitClickOrSeconds(3.5f);
                cinemaBody.text = "…네, 알겠습니다. 그러면 준비하겠습니다.";
                cinemaHint.text = "";
                yield return new WaitForSecondsRealtime(1.8f);
                yield return HidePovBehind();
            }

            // 관리인 퇴장(잠시 암전).
            cinemaName.text = ""; cinemaBody.text = "";
            yield return new WaitForSecondsRealtime(0.7f);

            // ── 2) 그 NPC와 맥락상 어울리는 1~3턴 대사 (AI 한 콜 → 줄 단위 분할, 클릭으로 진행)
            ShowCinema(prof);   // 이미 idle(스탠딩) 세팅함
            yield return HidePovBehind();   // 처형 확인(에이바_처형) POV 내림 → 대상 인물 평소 연출로
            cinemaName.text = nm;
            string beatFallback = "…그렇군요. 알겠습니다.";
            string beatsRaw = null;
            if (prof != null && !string.IsNullOrWhiteSpace(prof.farewellLine))
            {
                beatsRaw = prof.farewellLine;   // 작성된 페르소나 멘트가 있으면 그걸 쓴다(AI 호출 안 함)
            }
            else
            {
                yield return Generate(
                    "너는 비주얼노벨 등장인물이다. 너는 방금 지목되어 오늘 밤 이 안개 섬에서 사라지게 됐다. " +
                    "이 순간 '너의 성격·말투(페르소나)에 충실하게' 마지막 한두 마디를 하라. " +
                    "미련·아쉬움을 억지로 넣지 말고, 그 인물이라면 정말 할 법한 반응(담담함·분노·체념·냉소·혼란 등 성격대로)으로 말하라. " +
                    "1~2문장, 각 문장 줄바꿈. 따옴표·이름표·지문 없이 대사만.",
                    $"인물: {nm}. 성격: {core}. 그 성격에 충실한 마지막 한두 마디.", beatFallback, 300,
                    line => beatsRaw = line);
            }
            var beats = SplitBeats(string.IsNullOrWhiteSpace(beatsRaw) ? beatFallback : beatsRaw);
            foreach (var beat in beats)
            {
                cinemaBody.text = beat;
                cinemaHint.text = "";
                yield return WaitClickOrSeconds(4f);
            }

            // ── 3) 뒤돌아 떠나는 이미지 (stateSprites "leaving" / "back" 우선, 없으면 portrait)
            Sprite leaving = prof != null ? (prof.SpriteFor("leaving") ?? prof.SpriteFor("back")) : null;
            if (cinemaPortrait != null)
            {
                cinemaPortrait.sprite = leaving;
                cinemaPortrait.color = leaving != null ? Color.white : new Color(1f, 1f, 1f, 0f);
            }
            cinemaName.text = "";
            cinemaBody.text = $"{nm}이(가) 뒤돌아, 안개 속으로 천천히 걸어간다…";
            cinemaHint.text = "";
            yield return WaitClickOrSeconds(3f);

            // ── 4) 사망 (드랍 없음 — 아이템은 외부 탐색씬에서만 획득)
            if (cinemaPortrait != null && cinemaPortrait.sprite != null)
                cinemaPortrait.color = new Color(1f, 1f, 1f, 0.15f);
            cinemaBody.text = $"{nm}이(가) 사라졌다.";
            cinemaHint.text = "";
            yield return WaitClickOrSeconds(2.4f);

            // 게임 상태 반영: 제거 + 다음 날. (드랍·수리도 증가 없음.)
            if (session != null)
            {
                session.Remove(id);
                session.AdvanceDay();
            }
            cgActive = false;           // 처형 POV 정리
            HideCinema();
            SetNightBW(false);          // 처형 끝 → 컬러 복귀(다음 날)
            Refresh();                  // 다음 날 로스터 갱신(처형된 인물 제외)
            OnNightExecuted?.Invoke();  // Bootstrap이 대화를 닫고 로스터(다음 날)로 마무리
        }

        // GenerateText를 코루틴 안에서 타임아웃과 함께 호출(키 없거나 실패 시 fallback).
        System.Collections.IEnumerator Generate(string sys, string user, string fallback, int max, Action<string> onResult)
        {
            string res = null; bool done = false;
            if (gemini != null && gemini.HasKey)
            {
                gemini.GenerateText(sys, user, t => { res = t; done = true; }, _ => { res = fallback; done = true; }, max);
                float w = 0f;
                while (!done && w < 8f) { w += Time.unscaledDeltaTime; yield return null; }
            }
            onResult(string.IsNullOrWhiteSpace(res) ? fallback : res.Trim());
        }

        // 여러 줄 대사를 1~3개 비트로 분할.
        static string[] SplitBeats(string raw)
        {
            var parts = raw.Split('\n');
            var list = new List<string>();
            foreach (var p in parts)
            {
                string t = p.Trim().TrimStart('-', '·', '•', ' ');
                if (!string.IsNullOrWhiteSpace(t)) list.Add(t);
                if (list.Count >= 3) break;
            }
            if (list.Count == 0) list.Add(raw.Trim());
            return list.ToArray();
        }

        // 주최자(Ava) 프로필을 찾는다(roster의 hideOnSelect 항목 또는 id에 AVA 포함).
        CharacterProfile HostProfile()
        {
            if (config == null) return null;
            foreach (var e in config.roster)
                if (e?.profile != null && (e.hideOnSelect ||
                    (e.profile.characterId != null && e.profile.characterId.ToUpperInvariant().Contains("AVA"))))
                    return e.profile;
            return null;
        }

        // id로 로스터에서 프로필을 찾는다(초상화·유품·성격용).
        CharacterProfile ProfileFor(string id)
        {
            if (config == null || string.IsNullOrEmpty(id)) return null;
            foreach (var e in config.roster)
                if (e?.profile != null && e.profile.characterId == id) return e.profile;
            return null;
        }

        void BuildCinemaOverlay(Transform parent)
        {
            cinemaRoot = NewUI("CinemaOverlay", parent);
            // 컷신은 '대사창 바로 위'에서 입력을 받아야 한다 — 대사창/일지가 떠 있어도 클릭이 컷신으로 가도록
            // 자체 캔버스(overrideSorting)로 대사창(=100) 바로 위(101)에 두고, 자체 GraphicRaycaster로 직접 클릭을 받는다.
            // (최상단 X — 그 위의 긴급 메시지(102)는 컷신을 덮어야 하므로.)
            var cineCanvas = cinemaRoot.AddComponent<Canvas>();
            cineCanvas.overrideSorting = true;
            cineCanvas.sortingOrder = 101;   // 대사창(100) 바로 위
            cinemaRoot.AddComponent<GraphicRaycaster>();
            var img = cinemaRoot.AddComponent<Image>();
            img.color = new Color(0.07f, 0.07f, 0.09f, 1f);   // 완전 불투명 흑백 스테이지 — 이전 씬 완전 차단(겹침 방지)
            Stretch(cinemaRoot.GetComponent<RectTransform>());
            // 컷신(시네마틱)은 화면 어디를 클릭해도 진행 — 대사 진행 중에도 클릭이 먹게. (자유대화의 '패널만' 규칙과 별개)
            var clickArea = NewUI("ClickArea", cinemaRoot.transform);
            var caImg = clickArea.AddComponent<Image>(); caImg.color = new Color(0f, 0f, 0f, 0.001f);
            var clickBtn = clickArea.AddComponent<Button>();
            clickBtn.transition = Selectable.Transition.None; clickBtn.targetGraphic = caImg;
            clickBtn.onClick.AddListener(() => cinemaClicked = true);
            Stretch(clickArea.GetComponent<RectTransform>());   // 전체화면

            // POV·풀스크린 상황 이미지 레이어(검정 위, 인물·텍스트 아래). [CG:id]로 페이드 등장/퇴장.
            var cgGO = NewUI("CinemaCG", cinemaRoot.transform);
            cinemaCG = cgGO.AddComponent<Image>();
            cinemaCG.preserveAspect = true; cinemaCG.raycastTarget = false;
            cinemaCG.color = new Color(1f, 1f, 1f, 0f);
            Stretch(cgGO.GetComponent<RectTransform>());

            // ★ 가운데 큰 idle(스탠딩) — 화면을 채우는 큰 이미지(프로필 아님). 바닥에서 솟게.
            var portGO = NewUI("Standing", cinemaRoot.transform);
            cinemaPortrait = portGO.AddComponent<Image>();
            cinemaPortrait.preserveAspect = true;
            cinemaPortrait.raycastTarget = false;
            var prt = portGO.GetComponent<RectTransform>();
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0f);   // 하단중앙 기준
            prt.pivot = new Vector2(0.5f, 0f);
            prt.sizeDelta = new Vector2(820, 1040);                  // 세로 거의 풀 — 스탠딩이 화면 가운데를 차지
            prt.anchoredPosition = new Vector2(0, 0);

            // ── 하단 = SCENE2 대화 구조(BottomPanel + 작은 프로필 + 그 밑 이름표 + 대사창). 큰 스탠딩은 가운데 유지. ──
            // 묶음 컨테이너 — 순수 POV([CG]만) 땐 이 컨테이너를 통째로 숨겨 화면을 완전히 비운다.
            var chrome = NewUI("DialogueChrome", cinemaRoot.transform);
            cinemaDialogueChrome = chrome;
            Stretch(chrome.GetComponent<RectTransform>());
            var panel = NewUI("BottomPanel", chrome.transform);
            var panelImg = panel.AddComponent<Image>(); panelImg.raycastTarget = false;
            panelImg.color = new Color(0.04f, 0.05f, 0.08f, 0.95f);
            var pnrt = panel.GetComponent<RectTransform>();
            pnrt.anchorMin = new Vector2(0, 0); pnrt.anchorMax = new Vector2(1, 0); pnrt.pivot = new Vector2(0.5f, 0);
            pnrt.offsetMin = new Vector2(20, 8); pnrt.offsetMax = new Vector2(-20, 312);

            var slot = NewUI("ProfileSlot", chrome.transform);
            var slotImg = slot.AddComponent<Image>(); slotImg.raycastTarget = false;
            slotImg.color = new Color(0.10f, 0.12f, 0.16f, 0.92f);
            var slrt = slot.GetComponent<RectTransform>();
            slrt.pivot = new Vector2(0, 0); slrt.anchorMin = slrt.anchorMax = new Vector2(0, 0);
            slrt.sizeDelta = new Vector2(200, 196); slrt.anchoredPosition = new Vector2(40, 96);
            var profGO = NewUI("Profile", slot.transform);
            cinemaProfile = profGO.AddComponent<Image>(); cinemaProfile.preserveAspect = true; cinemaProfile.raycastTarget = false;
            cinemaProfile.color = new Color(1f, 1f, 1f, 0f);
            Stretch(profGO.GetComponent<RectTransform>());

            var nameGO = NewUI("NamePlate", chrome.transform);
            var nameBg = nameGO.AddComponent<Image>(); nameBg.raycastTarget = false; nameBg.color = Accent;
            var ngrt = nameGO.GetComponent<RectTransform>();
            ngrt.pivot = new Vector2(0, 0); ngrt.anchorMin = ngrt.anchorMax = new Vector2(0, 0);
            ngrt.sizeDelta = new Vector2(200, 40); ngrt.anchoredPosition = new Vector2(40, 52);
            cinemaName = MakeText(nameGO.transform, "", 26, TextAnchor.MiddleCenter, FontStyle.Bold);
            cinemaName.color = new Color(0.05f, 0.06f, 0.09f); Stretch(cinemaName.rectTransform);

            var box = NewUI("DialogueBox", chrome.transform);
            var boxImg = box.AddComponent<Image>(); boxImg.raycastTarget = false; boxImg.color = new Color(0.06f, 0.07f, 0.10f, 0.92f);
            var bxrt = box.GetComponent<RectTransform>();
            bxrt.anchorMin = new Vector2(0, 0); bxrt.anchorMax = new Vector2(1, 0); bxrt.pivot = new Vector2(0.5f, 0);
            bxrt.offsetMin = new Vector2(256, 92); bxrt.offsetMax = new Vector2(-36, 296);
            cinemaBody = MakeText(box.transform, "", 32, TextAnchor.UpperLeft, FontStyle.Normal);
            cinemaBody.color = Color.white;
            var crt = cinemaBody.rectTransform;
            crt.anchorMin = new Vector2(0, 0); crt.anchorMax = new Vector2(1, 1);
            crt.offsetMin = new Vector2(34, 26); crt.offsetMax = new Vector2(-34, -34);

            cinemaHint = MakeText(cinemaRoot.transform, "", 30, TextAnchor.LowerCenter, FontStyle.Italic);
            cinemaHint.color = new Color(Accent.r, Accent.g, Accent.b, 0.8f);
            var hrt = cinemaHint.rectTransform;
            hrt.anchorMin = new Vector2(0.5f, 0); hrt.anchorMax = new Vector2(0.5f, 0); hrt.pivot = new Vector2(0.5f, 0);
            hrt.sizeDelta = new Vector2(600, 40); hrt.anchoredPosition = new Vector2(0, 60);

            cinemaRoot.SetActive(false);
        }

        void ShowCinema(CharacterProfile prof)
        {
            if (cinemaRoot == null) return;
            // ★ 가운데 큰 이미지 = idle(스탠딩) / 하단 작은 = 프로필.
            Sprite big = prof != null ? prof.standing : null;   // ★큰 자리=idle 스탠딩만. 프로필 폴백 금지.
            cinemaPortrait.sprite = big;
            cinemaPortrait.color = big != null ? Color.white : new Color(0.14f, 0.17f, 0.22f, 0f);
            if (cinemaProfile != null)
            {
                cinemaProfile.sprite = prof != null ? prof.portrait : null;
                cinemaProfile.color = (prof != null && prof.portrait != null) ? Color.white : new Color(1f, 1f, 1f, 0f);
            }
            if (cinemaDialogueChrome != null) cinemaDialogueChrome.SetActive(true);   // 새 시네마 = 대사창 보이게 리셋
            // 이전 밤 연출의 대사/이름/힌트 잔재가 잠깐 비치지 않도록 비우고 시작한다.
            if (cinemaName != null) cinemaName.text = "";
            if (cinemaBody != null) cinemaBody.text = "";
            if (cinemaHint != null) cinemaHint.text = "";
            cinemaClicked = false;
            if (cinemaCG != null) { cinemaCG.sprite = null; cinemaCG.color = new Color(1f, 1f, 1f, 0f); }
            cgActive = false;
            cinemaRoot.transform.SetAsLastSibling();
            cinemaRoot.SetActive(true);
        }

        // 상황 CG 페이드(알파). target<=0이면 끝나고 스프라이트 비움.
        System.Collections.IEnumerator FadeCinemaCG(float target, float dur)
        {
            if (cinemaCG == null) yield break;
            float start = cinemaCG.color.a, t = 0f;
            while (t < dur) { t += Time.unscaledDeltaTime; var c = cinemaCG.color; c.a = Mathf.Lerp(start, target, t / dur); cinemaCG.color = c; yield return null; }
            var cc = cinemaCG.color; cc.a = target; cinemaCG.color = cc;
            if (target <= 0f) cinemaCG.sprite = null;
        }

        void HideCinema() { if (cinemaRoot != null) cinemaRoot.SetActive(false); }

        // 클릭(화면 아무 곳) 또는 제한 시간 중 먼저 오는 것까지 대기.
        System.Collections.IEnumerator WaitClickOrSeconds(float seconds)
        {
            cinemaClicked = false;
            float t = 0f;
            while (!cinemaClicked && t < seconds) { t += Time.unscaledDeltaTime; yield return null; }
            cinemaClicked = false;
        }

        // ============================ 마지막날 클라이맥스 (Day4) ============================
        Coroutine devClimaxCo;        // F10 데브 스킵으로 돌고 있는 클라이맥스(재생 중 = null 아님)
        // ForceCanvasVisible 직전 캔버스 상태 백업(데브 연출 끝나면 그대로 되돌려 인게임 오염 방지).
        bool canvasForced; bool cf_active, cf_blocks, cf_interact, cf_visible; float cf_alpha;
        GameObject climaxChoiceRoot;
        Button climaxBtnA, climaxBtnB;
        Text climaxBtnAText, climaxBtnBText;
        string climaxBtnAId, climaxBtnBId, climaxPick;

        static string[] Lines(string raw)
        {
            var list = new List<string>();
            foreach (var p in (raw ?? "").Split('\n')) { var t = p.Trim(); if (t.Length > 0) list.Add(t); }
            return list.ToArray();
        }

        Button DevBtn(Transform parent, string label, Color col, System.Action onClick)
        {
            var go = NewUI("Btn_" + label, parent);
            var img = go.AddComponent<Image>(); img.color = col;
            var b = go.AddComponent<Button>(); b.targetGraphic = img;
            var le = go.AddComponent<LayoutElement>(); le.minWidth = 150; le.minHeight = 54;
            var t = MakeText(go.transform, label, 22, TextAnchor.MiddleCenter, FontStyle.Bold);
            t.color = Color.white; Stretch(t.rectTransform);
            b.onClick.AddListener(() => onClick());
            return b;
        }

        IEnumerable<GameConfig.RosterEntry> NonHostEntries()
        {
            if (config == null) yield break;
            foreach (var e in config.roster)
            {
                if (e?.profile == null) continue;
                bool host = e.hideOnSelect || (e.profile.characterId != null && e.profile.characterId.ToUpperInvariant().Contains("AVA"));
                if (!host) yield return e;
            }
        }

        // 컷신이 보이도록 선택화면 캔버스를 강제로 켠다(대화 중엔 alpha 0이라 안 보이던 문제 수정).
        // 데브 연출이 끝나면 RestoreCanvas()로 원래 상태를 그대로 되돌려, 선택/장소이동 화면이 남지 않게 한다.
        void ForceCanvasVisible()
        {
            if (rootGroup == null) return;
            if (!canvasForced)   // 처음 강제 켤 때의 상태만 백업(중첩 호출엔 덮어쓰지 않음).
            {
                canvasForced = true;
                cf_active = rootGroup.gameObject.activeSelf;
                cf_alpha = rootGroup.alpha; cf_blocks = rootGroup.blocksRaycasts;
                cf_interact = rootGroup.interactable; cf_visible = visible;
            }
            if (!rootGroup.gameObject.activeSelf) rootGroup.gameObject.SetActive(true);
            visible = true;
            rootGroup.alpha = 1f; rootGroup.blocksRaycasts = true; rootGroup.interactable = true;
        }

        // ForceCanvasVisible 직전 상태로 캔버스를 되돌린다(데브 연출이 인게임 화면을 오염시키지 않도록).
        void RestoreCanvas()
        {
            if (rootGroup == null || !canvasForced) return;
            canvasForced = false;
            rootGroup.alpha = cf_alpha; rootGroup.blocksRaycasts = cf_blocks; rootGroup.interactable = cf_interact;
            visible = cf_visible;
            rootGroup.gameObject.SetActive(cf_active);
        }

        /// <summary>[개발자 전용] F10 — 마지막날 클라이맥스로 '스킵'(토글). 재생 중 다시 누르면 중단하고 원래 화면으로 복귀.
        /// 인간=실제 배정값(GameSession.humanCharacterId), 괴물=인간이 아닌 첫 인물로 자동 선택한다(선택 패널 없음).</summary>
        public void ToggleDevClimax()
        {
            if (devClimaxCo != null) { StopCoroutine(devClimaxCo); devClimaxCo = null; AbortClimaxCleanup(); return; }
            if (config == null || rootGroup == null) return;

            string human = session != null ? session.humanCharacterId : null;
            string monster = null;
            foreach (var e in NonHostEntries())
            {
                var id = e.profile.characterId;
                if (string.IsNullOrEmpty(human)) { human = id; continue; }   // 배정값 없으면 첫 인물=인간
                if (id != human) { monster = id; break; }                     // 인간이 아닌 첫 인물=괴물
            }
            if (string.IsNullOrEmpty(human) || string.IsNullOrEmpty(monster)) return;
            if (session != null) session.day = 4;                          // 데브 스킵: 실제 '4일차 밤' 상황으로
            if (session != null) session.SetItemSnapshot("1111|");         // 데브: 배부품 4개 지급 → SCENE3 탈출까지 테스트 가능
            if (dialogueUI != null) dialogueUI.SetContentVisible(false);   // 이전에 하던 대화 잔상 제거(인게임 오염 방지)
            devClimaxCo = StartCoroutine(RunDevClimax(human, monster));
        }

        System.Collections.IEnumerator RunDevClimax(string human, string monster)
        {
            yield return PlayClimax(human, monster);
            devClimaxCo = null;
        }

        /// <summary>실플레이 진입: 마지막 날(Day{finalDay}) 밤 = 클라이맥스 '누가 괴물?' 최종판정.
        /// 생존자(에이바 제외) 2명을 후보로 — 인간=GameSession.humanCharacterId(생존 시), 괴물=나머지 생존자.
        /// Bootstrap이 마지막 날 밤 트리거에서 OpenNightModal 대신 이걸 호출한다.</summary>
        public void StartFinalClimax()
        {
            if (devClimaxCo != null) return;   // 이미 클라이맥스 진행 중

            string human = session != null ? session.humanCharacterId : null;
            var survivors = new System.Collections.Generic.List<string>();
            if (session != null) foreach (var s in session.Nominatable()) survivors.Add(s.id);

            string humanId, monsterId;
            if (!string.IsNullOrEmpty(human) && survivors.Contains(human))
            {
                humanId = human;
                monsterId = survivors.Find(id => id != human);   // 나머지 생존자 = 괴물 후보
                if (string.IsNullOrEmpty(monsterId)) monsterId = human;   // 생존자 1명뿐인 예외
            }
            else
            {
                // 인간이 이미 사라진 예외: 두 생존자로 진행(판정은 soft — humanCharacterId 손상 방지 위해 그대로 둠).
                humanId = survivors.Count > 0 ? survivors[0] : human;
                monsterId = survivors.Count > 1 ? survivors[1] : humanId;
            }
            if (string.IsNullOrEmpty(humanId)) return;   // 후보 전무 — 진입 불가(안전)

            if (dialogueUI != null) dialogueUI.SetContentVisible(false);   // 대화 잔상 제거
            devClimaxCo = StartCoroutine(RunDevClimax(humanId, monsterId));
        }

        // F10을 다시 눌러 중단했을 때: 연출 잔재를 모두 정리하고 캔버스를 원복(이전 대화도 복귀).
        void AbortClimaxCleanup()
        {
            if (climaxChoiceRoot != null) climaxChoiceRoot.SetActive(false);
            cgActive = false;
            HideCinema();
            RestoreCanvas();
            if (dialogueUI != null) dialogueUI.SetContentVisible(true);
        }

        // 컷신 중 '누가 괴물?' 2지 선택.
        System.Collections.IEnumerator WaitClimaxChoice(string idA, string idB)
        {
            if (climaxChoiceRoot == null) BuildClimaxChoice();
            climaxBtnAId = idA; climaxBtnBId = idB; climaxPick = null;
            climaxBtnAText.text = ProfileFor(idA)?.displayName ?? idA;
            climaxBtnBText.text = ProfileFor(idB)?.displayName ?? idB;
            climaxChoiceRoot.transform.SetAsLastSibling();
            climaxChoiceRoot.SetActive(true);
            while (string.IsNullOrEmpty(climaxPick)) yield return null;
            climaxChoiceRoot.SetActive(false);
        }

        void BuildClimaxChoice()
        {
            climaxChoiceRoot = NewUI("ClimaxChoice", cinemaRoot.transform);
            var rt = climaxChoiceRoot.GetComponent<RectTransform>();
            // 화면 가운데(대사창 안 가리게) — 하단에서 중앙으로.
            rt.anchorMin = new Vector2(0.5f, 0.5f); rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(760, 100); rt.anchoredPosition = new Vector2(0, 40);
            var hlg = climaxChoiceRoot.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 40; hlg.childAlignment = TextAnchor.MiddleCenter; hlg.childControlWidth = hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true; hlg.childForceExpandHeight = true;
            // 살짝 흐릿(반투명) — 뒤 idle이 비치게.
            climaxBtnA = DevBtn(climaxChoiceRoot.transform, "A", new Color(0.22f, 0.26f, 0.34f, 0.72f), () => climaxPick = climaxBtnAId);
            climaxBtnAText = climaxBtnA.GetComponentInChildren<Text>();
            climaxBtnB = DevBtn(climaxChoiceRoot.transform, "B", new Color(0.22f, 0.26f, 0.34f, 0.72f), () => climaxPick = climaxBtnBId);
            climaxBtnBText = climaxBtnB.GetComponentInChildren<Text>();
            climaxChoiceRoot.SetActive(false);
        }

        /// <summary>인물 id → CharacterSkillSystem 인덱스(Lucas0/Sofia1/Mia2/Liam3/Elena4). 카이=Lucas 슬롯.</summary>
        static int PartnerSkillIndex(string id)
        {
            switch (id)
            {
                case "C01_SOFIA": return 1;
                case "C04_MIA": return 2;
                case "C03_LIAM": return 3;
                case "C02_ELENA": return 4;
                case "C05_KAI": return 0;
                default: return 2;   // 기본 미아
            }
        }

        /// <summary>마지막날 컷신: 에이바 인사 → '누가 괴물?' → 두 인물 난입 → 지목자 접근 / 나머지 공격 → 에이바 각성 → 추격씬.</summary>
        public System.Collections.IEnumerator PlayClimax(string humanId, string monsterId)
        {
            ForceCanvasVisible();
            if (session != null) session.humanCharacterId = humanId;   // 데브 점프: 정답 고정
            var host = HostProfile();
            string ava = host != null ? host.displayName : "관리인";

            // 1) 에이바 인사(고정).
            ShowCinema(host);
            cinemaName.text = ava;
            string greet = (config != null && !string.IsNullOrWhiteSpace(config.climaxAvaGreeting)) ? config.climaxAvaGreeting
                : "드디어 마지막 날이네요. 여기까지… 정말 고생 많으셨습니다.\n그간의 시간, 진심으로 감사드립니다. 이것만큼은, 진실입니다.";
            foreach (var line in Lines(greet)) { cinemaBody.text = line; cinemaHint.text = ""; yield return WaitClickOrSeconds(4f); }

            // 2) 질문 + 2지 선택. '괴물'을 고르면 → 고른 자=괴물, 나머지 한 명=자동 인간 판정.
            cinemaBody.text = (config != null && !string.IsNullOrWhiteSpace(config.climaxAvaAsk)) ? config.climaxAvaAsk
                : "마지막으로 묻겠습니다. 이 안에 섞인 '괴물'은, 누구입니까?";
            cinemaHint.text = "";
            yield return new WaitForSecondsRealtime(0.4f);
            yield return WaitClimaxChoice(humanId, monsterId);
            // '괴물'로 지목된 자(climaxPick)가 에이바에게 달려드는 공격자다(= atkProf).
            // 지목 안 된 자는 당황하며 자연스럽게 반응한다(= selProf).
            string attacker = climaxPick;
            string selected = (attacker == humanId) ? monsterId : humanId;
            var selProf = ProfileFor(selected); var atkProf = ProfileFor(attacker);

            // 파트너 스킬 연동: 인간으로 곁에 남는 파트너(selected)의 스킬을 SCENE3에서 Q로 쓰게 인덱스 저장.
            PlayerPrefs.SetInt("byw_partner_skill", PartnerSkillIndex(selected));
            PlayerPrefs.SetString("byw_partner_id", selected);   // 엔딩 분기용(동반자 인물). 인간/괴물은 byw_lastJudgeCorrect로.
            PlayerPrefs.Save();

            string playerNm = config != null && !string.IsNullOrWhiteSpace(config.playerName) ? config.playerName : "나";

            string selNm = selProf != null ? selProf.displayName : selected;
            string atkNm = atkProf != null ? atkProf.displayName : attacker;

            // 3-a) 지목 순간 — 닫힌 문이 열리고 밖에 있던 두 사람이 난입(지문).
            cinemaName.text = "";
            if (cinemaPortrait != null) cinemaPortrait.color = new Color(1f, 1f, 1f, 0f);   // 지문 → 초상화 없음
            cinemaBody.text = "당신이 한 사람을 향해 손을 든 순간, 닫혀 있던 문이 벌컥 열리고, 밖에 있던 두 사람이 안으로 뛰어든다.";
            cinemaHint.text = ""; yield return WaitClickOrSeconds(2.8f);

            // 3-b) 지목 안 된 자(인간으로 여겨짐): 페르소나별 '이게 무슨 소리?' 한 줄 → 말하려다 당신 곁으로.
            string innocentLine = (selProf != null && !string.IsNullOrWhiteSpace(selProf.climaxInnocentLine))
                ? selProf.climaxInnocentLine
                : DefaultInnocentLine(selected);
            if (!string.IsNullOrWhiteSpace(innocentLine))
            {
                if (cinemaPortrait != null && selProf != null && selProf.standing != null)
                { cinemaPortrait.sprite = selProf.standing; cinemaPortrait.color = Color.white; }   // ★큰 자리=idle 스탠딩(프로필 금지)
                cinemaName.text = selNm;
                cinemaBody.text = innocentLine.Trim();
                cinemaHint.text = ""; yield return WaitClickOrSeconds(3.4f);
            }
            cinemaName.text = "";
            if (cinemaPortrait != null) cinemaPortrait.color = new Color(1f, 1f, 1f, 0f);   // 지문 → 초상화 없음
            cinemaBody.text = $"무어라 더 말하려다, {selNm}는 천천히 당신 곁으로 다가와 선다.";
            cinemaHint.text = ""; yield return WaitClickOrSeconds(2.8f);

            // 3-c) 지목당한 자: 페르소나별 '극적' 반응 대본(불신 → 에이바 눈빛 → '너만 아니었으면' → 덮침 + 하하하).
            //      프로필에 climaxReactionScript를 넣어두면 그걸 쓰고, 없으면 내장 기본 대본.
            string reaction = (atkProf != null && !string.IsNullOrWhiteSpace(atkProf.climaxReactionScript))
                ? atkProf.climaxReactionScript
                : DefaultClimaxReaction(attacker);
            if (!string.IsNullOrWhiteSpace(reaction))
                yield return PlayScript(reaction, ava, playerNm);
            else
            {
                // 폴백: 대본이 전혀 없을 때만(미지의 인물).
                ShowCinema(atkProf); cinemaName.text = atkNm;
                cinemaBody.text = atkProf != null && !string.IsNullOrWhiteSpace(atkProf.climaxAttackLine) ? atkProf.climaxAttackLine.Trim() : "……당신이었어.";
                cinemaHint.text = ""; yield return WaitClickOrSeconds(3f);
                cinemaName.text = ""; if (cinemaPortrait != null) cinemaPortrait.color = new Color(1f, 1f, 1f, 0f);
                cinemaBody.text = $"{atkNm}이(가) 에이바에게 몸을 던진다."; yield return WaitClickOrSeconds(2.2f);
            }

            // 3-d) 습격당했으나 쓰러지지 않는다. ★각성 v1 POV(목 졸림)를 '처음부터' 띄움. 직접 스탠딩 스왑은 안 함(POV가 가림).
            yield return ShowPovBehind("에이바_각성_v1");
            cinemaBody.text = "그러나, 에이바는 쓰러지지 않는다."; yield return WaitClickOrSeconds(2.4f);
            // 각성 idle 스탠딩(awakened_idle)은 대본의 [BG:off] 뒤(쓰러진 이후)부터 PlayScript가 표시한다.
            var awakenedIdle = host != null ? host.SpriteFor("awakened_idle") : null;
            var awakenedFace = host != null ? host.SpriteFor("awakened") : null;
            var awakenedSprite = awakenedIdle != null ? awakenedIdle : awakenedFace;

            // 4) 각성 대본(다중 화자: [지문]/에이바/{탐정}). GameConfig 비우면 내장 대본 사용.
            string awaken = (config != null && !string.IsNullOrWhiteSpace(config.climaxAvaAwaken)) ? config.climaxAvaAwaken : DefaultAwaken;
            yield return PlayScript(awaken, ava, playerNm, awakenedSprite);
            yield return HidePovBehind();   // 각성 POV 정리

            // 5) 판정 결과는 조용히 기록(엔딩/추격 이후 사용). 컷신 흐름은 끊지 않는다.
            PlayerPrefs.SetInt("byw_lastJudgeCorrect", (attacker != humanId) ? 1 : 0); PlayerPrefs.Save();

            // 6) === SCENE 3 (탈출) === — 1초 긴급 메시지 → 추격 SCENE.
            yield return ShowUrgentMessage("도망쳐! 섬에서 탈출하세요!", 1f);
            string scene = config != null ? config.chaseSceneName : null;
            if (!string.IsNullOrWhiteSpace(scene) && Application.CanStreamedLevelBeLoaded(scene))
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene(scene);
                yield break;
            }
            cinemaName.text = ""; cinemaBody.text = "(SCENE 3 / 추격 — 외부 씬 미연결. GameConfig.chaseSceneName 지정 시 연결됨.)";
            cinemaHint.text = "▸ 클릭으로 닫기"; yield return WaitClickOrSeconds(6f);
            cgActive = false;
            HideCinema();
            RestoreCanvas();   // 데브 점프로 강제로 켰던 선택 화면을 원래대로 되돌림(인게임 오염 방지).
        }

        // 각성 기본 대본(GameConfig.climaxAvaAwaken 비었을 때). 접두사: [지문] / 에이바: / 탐정:
        const string DefaultAwaken =
            "[지문] 에이바가 제 목을 움켜쥔 손을 천천히 내려다본다. 싸늘하게, 차갑게 — 사람의 것이 아닌 미소가 입가에 번진다.\n" +
            "[BG:에이바_각성_v2]\n" +
            "[지문] 다음 순간, 그녀를 붙잡고 있던 사람이 실이 끊긴 인형처럼 무너져 내린다.\n" +
            "[BG:off]\n" +
            "에이바: ……하아. 겨우. 겨우 여기까지 왔네.\n" +
            "[지문] 머리칼을 가르고 뿔이 솟는다. 발치에 비릿한 피가 번지고, 소름 끼치는 아우라가 방을 짓누른다. 여태의 단정함은 어디에도 없다.\n" +
            "에이바: 빌어먹을 의식. 진작 끝났어야 할 게… 이제야. 겨우, 이제야!\n" +
            "[지문] 그녀가 미친 듯이 웃으며 당신에게 다가온다.\n" +
            "에이바: 아까 말했죠? 당신에게 고맙다고. 그것만큼은, 진실이에요.\n" +
            "에이바: 이 섬은 의식을 위한 그릇이에요. 그리고 그릇은, 들어온 것들의 기억부터 삼키죠. ……우리 것까지, 전부.\n" +
            "탐정: 우리…? 그게 무슨 소리야.\n" +
            "에이바: 알잖아, 무슨 말인지.\n" +
            "에이바: 진작 끝났어야 할 의식을, 저 년이 망쳤어요. 몰래 섬을 빠져나가려다 때를 놓쳤고 결국 기억까지 게워냈죠.\n" +
            "에이바: 그대로 뒀으면 나도 저 버러지들처럼, 기억 없는 열등한 껍데기로 남았을 거예요.\n" +
            "에이바: 선택된 인간을 내 손으로 죽일 수도 없고, 어설프게 이계의 것과 의식을 잇다간 의식 자체가 불순해지고 내가 죽을 — 그 상황 속, 딱 한 가지는 기억이 나더라고요.\n" +
            "에이바: 편지. 편지 속의 '당신'…… 설마 그 명맥이, 아직 끊기지 않았을 줄이야.\n" +
            "[지문] 알아들을 수 없는 말이다. 괴물, 기억, 섬, 그리고 — 편지. 편지라고? 잠깐, 그러고 보니…\n" +
            "탐정: ……왜 난, 그 편지를 한 번도 의심하지 않았지?\n" +
            "에이바: 푸흐흣, 괜찮아요. 말했잖아 — 이 섬은 들어온 것들의 기억을 전부 삼킨다고. 들어온 것들은, 전부 다 말이야.\n" +
            "에이바: 하지만 그런 건 이제 몰라도 돼. 어차피 여기서 끝일 테니까.\n" +
            "에이바: 끝이라고요. 이 빌어먹을 의식도, 당신도. 전부.\n" +
            "[지문] 에이바가, 당신을 향해 걸음을 뗀다.";

        // 4일차 밤, '괴물'로 지목당했을 때의 고정 반응 대본(페르소나별). PlayScript 형식(이름:/[지문]).
        // 흐름: 불신 → 에이바가 다가와 눈을 마주침 → '이제 너만 아니었으면' → 덮침 + "하, 하핳 하하하!!!" → 마무리.
        // CharacterProfile.climaxReactionScript에 값을 넣으면 그게 우선. 비었을 때 이 기본을 쓴다.
        static string DefaultClimaxReaction(string characterId)
        {
            switch (characterId)
            {
                case "C04_MIA":
                    return "미아: 아...아저씨, 지금 이게 무슨 말이에요? 괴물이라니.\n" +
                           "[지문] 미아는 싫다는 듯, 나와 에이바를 번갈아 본다.\n" +
                           "미아: 아, 아니죠? 아저씨. 아저씨가 설마, 지금까지 사람들을...\n" +
                           "[지문] 그때, 에이바가 옅게 웃으며 미아에게 다가선다. 미아가 에이바의 텅 빈 눈을 마주한다.\n" +
                           "[지문] 미아의 얼굴이 천천히 일그러진다. '이제… 너만, 너만 아니었으면.'\n" +
                           "미아: 하… 하핳… 하하하!!!\n" +
                           "[지문] 미아가 비명 같은 웃음을 터뜨리며, 에이바에게 몸을 던진다.\n" +
                           "미아: 저 관리인! 저 관리인만 아니었으면!!!";
                case "C02_ELENA":
                    return "엘레나: 당신, 지금 무슨 ...\n" +
                           "[지문] 엘레나는 곧장 상황을 이해했다.\n" +
                           "엘레나: ……그렇구나. 지금까지 사람들이 사라진 이유가.\n" +
                           "[지문] 에이바가 옅게 웃으며 다가온다. 엘레나가 그 눈을 마주한다.\n" +
                           "[지문] 그녀의 눈빛이 싸늘하게 식는다. '이제… 너만 아니었으면.'\n" +
                           "엘레나: 하, 하핳… 하하하!!!\n" +
                           "[지문] 엘레나가 결심한 듯, 웃음과 함께 에이바에게 달려든다.\n" +
                           "엘레나: 이걸로, 끝이야.";
                case "C01_SOFIA":
                    return "소피아: 어...어? 네? 아, 아니? 이게…\n" +
                           "[지문] 소피아는 자리에 주저앉아, 믿을 수 없다는 듯 머리를 쥐어뜯는다.\n" +
                           "소피아: 사람들이 사라진 게 설마... 아냐, 싫어 싫어 싫어…\n" +
                           "[지문] 에이바가 옅게 웃으며 다가온다. 소피아가 그 눈을 올려다본다.\n" +
                           "[지문] 흔들리던 동공에서, 무언가 툭 끊긴다. '이제… 너만 아니었으면.'\n" +
                           "소피아: 하… 하핳… 하하하!!!\n" +
                           "[지문] 소피아가 악을 쓰며, 에이바에게 달려든다.\n" +
                           "소피아: 이런 건 싫어!!!!!";
                case "C03_LIAM":
                    return "[지문] 리암은 아무 말 없이, 에이바만을 노려본다.\n" +
                           "리암: 허. 형씨답지 않게, 실수를 했구만.\n" +
                           "리암: 걱정 마. 배는 다 고쳤고, 이 정도 실수는 눈 감아 줄 테니깐.\n" +
                           "[지문] 에이바가 옅게 웃으며 다가온다. 리암이 그 눈을 마주한다.\n" +
                           "[지문] 그의 턱이 굳는다. '이제… 너만 아니었으면.'\n" +
                           "리암: 하, 하핳… 하하하! 대신, 네 년은 아니야!\n" +
                           "[지문] 그 말과 함께, 리암이 달려든다.";
                case "C05_KAI":
                    return "[지문] 카이는 내 선택에 아무 말 없이, 미소를 짓는다.\n" +
                           "카이: 말하지 않았습니까. 무슨 일이 있어도 지키겠다고요.\n" +
                           "[지문] 에이바가 옅게 웃으며 다가온다. 카이가 그 눈을 마주한다.\n" +
                           "[지문] 그의 미소가 천천히 비틀린다. '이제… 너만 아니었으면.'\n" +
                           "카이: 하, 하핳… 하하하!!!\n" +
                           "[지문] 카이는 더 캐묻지도, 의심하지도 않고, 곧장 에이바에게 달려든다.";
                default:
                    return null;
            }
        }

        // 4일차 밤, '괴물'로 지목당하지 '않은' 인물(인간 취급)의 '이게 무슨 소리?' 한 줄(페르소나별).
        static string DefaultInnocentLine(string characterId)
        {
            switch (characterId)
            {
                case "C04_MIA":   return "자…잠깐만요, 아저씨. 이게 대체 무슨 소리예요…?";
                case "C02_ELENA": return "……무슨 소리죠, 탐정 씨. 진심으로 하는 말이에요?";
                case "C01_SOFIA": return "네……? 자, 잠깐만요. 그게 대체 무슨…";
                case "C03_LIAM":  return "……허. 형씨, 그게 대체 무슨 소리야.";
                case "C05_KAI":   return "탐정님. ……지금, 그게 무슨 말씀이십니까.";
                default:          return "……그게, 무슨 소리예요?";
            }
        }

        CharacterProfile ProfileByName(string name)
        {
            if (config == null || string.IsNullOrEmpty(name)) return null;
            foreach (var e in config.roster)
                if (e?.profile != null && e.profile.displayName == name) return e.profile;
            return null;
        }

        /// <summary>범용 컷신 대본 재생(시네마 대사창). 줄 접두사로 화자/초상화를 자동 배치한다 —
        /// "[지문]"·"지문:" = 나레이션(초상화 유지) / "에이바:" / "탐정:"·"주인공:"·{playerNm}: / 그 외 "{인물이름}:" = 그 인물 초상화.
        /// 밤 지목·SCENE3·하이라이트 씬 전부 이 한 형식으로 작성/재생한다. avaSprite를 주면 에이바 대사에 그 초상화(각성 등)를 쓴다.</summary>
        public System.Collections.IEnumerator PlayScript(string raw, string avaName, string playerNm, Sprite avaSprite = null)
        {
            var host = HostProfile();
            foreach (var line in Lines(raw))
            {
                // [CG:id] / [CG:off] — POV 풀스크린 상황 이미지 등장·퇴장(대사 출력 없음, 다음 줄로 진행).
                // [BG:id] / [BG:off] — POV를 '대사창 뒤 배경'으로(대사창 유지, 인물 idle만 숨김). 대사 출력 없음, 다음 줄로 진행.
                if (line.StartsWith("[BG:"))
                {
                    int be = line.IndexOf(']');
                    string bid = be > 4 ? line.Substring(4, be - 4).Trim() : "";
                    if (bid.Length == 0 || bid == "off" || bid == "none") yield return HidePovBehind();
                    else yield return ShowPovBehind(bid);
                    continue;
                }
                if (line.StartsWith("[CG:"))
                {
                    int e = line.IndexOf(']');
                    string id = e > 4 ? line.Substring(4, e - 4).Trim() : "";
                    if (id.Length == 0 || id == "off" || id == "none")
                    {
                        cgActive = false;
                        yield return FadeCinemaCG(0f, 0.4f);
                        if (cinemaDialogueChrome != null) cinemaDialogueChrome.SetActive(true);   // POV 내림 → 대사창 복귀
                    }
                    else
                    {
                        Sprite sp = config != null ? config.SituationImageById(id) : null;
                        if (sp != null && cinemaCG != null)
                        {
                            cinemaCG.sprite = sp;
                            if (cinemaPortrait != null) cinemaPortrait.color = new Color(1f, 1f, 1f, 0f);   // 인물 idle 숨김
                            if (cinemaDialogueChrome != null) cinemaDialogueChrome.SetActive(false);        // 대사창도 치움 → 화면 전부 POV
                            cgActive = true;
                            yield return FadeCinemaCG(1f, 0.4f);
                            yield return WaitClickOrSeconds(1.6f);   // 순수 POV 잠깐 음미(클릭/시간)
                        }
                        else Debug.Log($"[CG] 상황 이미지 '{id}' 없음 — GameConfig.situationImages에 추가.");
                    }
                    continue;
                }

                string speaker, txt; CharacterProfile prof = null; bool isAva = false; bool isPlayer = false;
                int ci = line.IndexOf(':');
                if (line.StartsWith("[지문]") || line.StartsWith("지문:"))
                { speaker = ""; txt = line.Replace("[지문]", "").Replace("지문:", "").Trim(); }
                else if (ci > 0)
                {
                    string pre = line.Substring(0, ci).Trim();
                    txt = line.Substring(ci + 1).Trim();
                    if (pre == "에이바" || (host != null && pre == host.displayName)) { speaker = avaName; isAva = true; }
                    else if (pre == "탐정" || pre == "주인공" || pre == playerNm) { speaker = playerNm; isPlayer = true; }
                    else { prof = ProfileByName(pre); speaker = prof != null ? prof.displayName : pre; }
                }
                else { speaker = avaName; txt = line.Trim(); isAva = true; }

                // 초상화 엄격 구분 — 지문=초상화 없음 / 에이바=avaSprite(공격 후 각성)·기본 / 유저=플레이어 초상화 / 그 외=해당 인물.
                // 상황 CG가 떠 있어도 작은 프로필은 화자 따라 갱신(큰 스탠딩만 POV가 가림).
                if (cinemaPortrait != null)
                {
                    Sprite sp = null, small = null;   // sp=가운데 idle, small=하단 작은 프로필
                    if (speaker.Length == 0) { sp = null; small = null; }                  // 지문 → 둘 다 없음
                    else if (isAva) { sp = avaSprite != null ? avaSprite : (host != null ? host.standing : null); small = avaSprite != null ? (host != null ? (host.SpriteFor("awakened") ?? host.portrait) : null) : (host != null ? host.portrait : null); }   // ★큰 자리=idle 스탠딩만
                    else if (isPlayer) { sp = null; small = config != null ? config.playerPortrait : null; }   // 유저는 큰 스탠딩 없음 — 작은 프로필만
                    else if (prof != null) { sp = prof.standing; small = prof.portrait; }   // ★큰 자리=idle 스탠딩만. 프로필 폴백 금지.
                    // 큰 스탠딩은 POV 떠 있으면 안 건드림(POV가 가림). 작은 프로필은 POV 옆이라 항상 갱신 → 직전 NPC 프로필 잔류 버그 해결.
                    if (!cgActive)
                    {
                        if (sp != null) { cinemaPortrait.sprite = sp; cinemaPortrait.color = Color.white; }
                        else cinemaPortrait.color = new Color(1f, 1f, 1f, 0f);
                    }
                    if (cinemaProfile != null) { cinemaProfile.sprite = small; cinemaProfile.color = small != null ? Color.white : new Color(1f, 1f, 1f, 0f); }                 // 지문·없음 → 숨김
                }
                // 대사/지문 줄 → 대사창 묶음 복귀(POV 떠 있어도 그 위로 대사 보이게).
                if (cinemaDialogueChrome != null && !cinemaDialogueChrome.activeSelf) cinemaDialogueChrome.SetActive(true);
                cinemaName.text = speaker;
                cinemaBody.text = txt;
                cinemaHint.text = "";
                yield return WaitClickOrSeconds(speaker.Length == 0 ? 3.6f : 4.6f);
            }
        }

        // SCENE 3 진입 긴급 메시지(붉은 풀스크린, 지정 초 후 사라짐).
        GameObject urgentRoot; Text urgentText;
        System.Collections.IEnumerator ShowUrgentMessage(string msg, float seconds)
        {
            if (urgentRoot == null) BuildUrgent();
            urgentText.text = msg;
            urgentRoot.transform.SetAsLastSibling();
            urgentRoot.SetActive(true);
            yield return new WaitForSecondsRealtime(Mathf.Max(0.1f, seconds));
            urgentRoot.SetActive(false);
        }

        void BuildUrgent()
        {
            urgentRoot = NewUI("UrgentMsg", rootGroup.transform);
            // 긴급(붉은) 메시지는 컷신(101)보다 위(102)여야 한다 — 안 그러면 컷신 검정막이 덮어버린다.
            var uCanvas = urgentRoot.AddComponent<Canvas>();
            uCanvas.overrideSorting = true; uCanvas.sortingOrder = 102;
            var bg = urgentRoot.AddComponent<Image>(); bg.color = new Color(0.45f, 0f, 0f, 0.55f);
            Stretch(urgentRoot.GetComponent<RectTransform>());
            urgentText = MakeText(urgentRoot.transform, "", 60, TextAnchor.MiddleCenter, FontStyle.Bold);
            urgentText.color = new Color(1f, 0.28f, 0.28f); Stretch(urgentText.rectTransform);
            urgentRoot.SetActive(false);
        }

        // Panel click → "이동하시겠습니까?" confirmation.
        void RequestConfirm(GameConfig.RosterEntry entry)
        {
            if (entry == null || entry.profile == null) return;
            pending = entry;
            string nm = entry.profile.displayName;
            string loc = entry.profile.locationName;
            // 장소 이동 기준 멘트(인물 사망 여부와 무관하게 자연스럽게). 장소명 없으면 인물명 폴백.
            confirmLabel.text = string.IsNullOrEmpty(loc)
                ? $"{nm}의 장소로 가시겠습니까?"
                : $"{loc}(으)로 가시겠습니까?";
            confirmRoot.SetActive(true);
            OnConfirmOpened?.Invoke();
        }

        /// <summary>Close the confirm modal without choosing (the 아니오 button, or ESC via the FSM).</summary>
        public void CancelConfirm()
        {
            if (confirmRoot == null || !confirmRoot.activeSelf) return;
            confirmRoot.SetActive(false);
            pending = null;
            OnConfirmCancelled?.Invoke();
        }

        // 확인 → move transition → fire OnChosen.
        void OnConfirm()
        {
            confirmRoot.SetActive(false);
            StartCoroutine(MoveThenChoose());
        }

        System.Collections.IEnumerator MoveThenChoose()
        {
            var entry = pending;
            string loc = entry?.profile != null ? entry.profile.locationName : "";
            // 오늘 대화를 이미 끝냈으면(하루 1회) → 대화 없이 '탐방(둘러보기)'만. 선택화면으로 복귀(탐방 씬은 외부 구현 지점).
            bool exploreOnly = session != null && !session.CanConverse;
            string verb = exploreOnly ? "둘러보는 중…" : "이동 중…";
            movingLabel.text = string.IsNullOrEmpty(loc) ? verb : $"{loc} {verb}";
            movingRoot.SetActive(true);
            yield return new WaitForSecondsRealtime(Mathf.Max(0f, moveTransitionSeconds));
            movingRoot.SetActive(false);
            if (exploreOnly) { Show(); yield break; }   // 대화 안 열고 탐방만 → 그리드로
            OnChosen?.Invoke(entry);
        }

        // ---------------------------------------------------------------- visibility

        public void Show() { Refresh(); SetVisible(true); }
        public void Hide() => SetVisible(false);

        public void SetVisible(bool show, bool instant = false)
        {
            visible = show;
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
