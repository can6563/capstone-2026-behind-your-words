using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using UnityEngine.SceneManagement;

namespace VisualNovel
{
    /// <summary>엔딩 분기 허브(확장형 10슬롯). 게임 상태로 엔딩 index를 정하고, 그 슬롯의 연출(자막) + 선택적 영상 재생 후 StartScene 복귀.
    /// 판정 결과 = PlayerPrefs "byw_lastJudgeCorrect"(1=괴물 정답 지목). 탈출/사망/동반자 여부와 조합.
    /// 슬롯의 narration/clip은 인스펙터에서 자유롭게 채운다(영상 없으면 자막 연출만). 팀원 추격/탈출 로직을 존중하고 그 끝에 붙는다.</summary>
    public class EndingManager : MonoBehaviour
    {
        public static EndingManager Instance { get; private set; }

        [Serializable]
        public class EndingDef
        {
            public string title = "";
            [TextArea(2, 6)] public string narration = "";   // 줄바꿈으로 여러 지문
            public VideoClip clip;                            // 있으면 자막 뒤 영상 재생(없으면 자막만)
        }

        [Tooltip("엔딩 10슬롯. index 매핑은 ResolveIndex 참고(정답×탈출/사망×동반자). 자유롭게 채움.")]
        public EndingDef[] endings = new EndingDef[10];

        [Tooltip("탈출 엔딩(0·1·4·5)에서 슬롯 clip이 비어 있으면 이 영상을 재생(임시영상 등). 'Setup SCENE3 Endings' 메뉴가 자동 배정.")]
        public VideoClip escapeVideo;

        [Tooltip("엔딩 후 돌아갈 씬.")]
        public string returnScene = "StartScene";
        [Tooltip("자막 한 줄 자동 진행 시간(초). 클릭으로 넘기기도 가능.")]
        public float lineSeconds = 3.5f;
        [Tooltip("엔딩 대사 POV(situationImages) 조회용 GameConfig. SCENE3 EndingManager에 연결('Wire SCENE3 EndingConfig' 툴).")]
        public Data.GameConfig gameConfig;

        bool playing;
        bool debugMenu;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this; DontDestroyOnLoad(gameObject);
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.F11)) debugMenu = !debugMenu;
        }

        // F11 엔딩 검색: 인물 × 인간/괴물 전부 바로 재생.
        static readonly string[][] DebugChars =
        {
            new[]{"C01_SOFIA","소피아"}, new[]{"C02_ELENA","엘레나"}, new[]{"C03_LIAM","리암"},
            new[]{"C04_MIA","미아"}, new[]{"C05_KAI","카이"},
        };
        void OnGUI()
        {
            if (!debugMenu || playing) return;
            GUILayout.BeginArea(new Rect(24, 24, 380, 560), GUI.skin.box);
            GUILayout.Label("=== 엔딩 검색 (F11) — 인물 × 인간/괴물 ===");
            foreach (var c in DebugChars)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(c[1], GUILayout.Width(70));
                if (GUILayout.Button("인간", GUILayout.Width(130))) { var s = EndingScripts.Get(c[0], true);  if (!string.IsNullOrWhiteSpace(s)) { debugMenu = false; PlayDialogue(s); } }
                if (GUILayout.Button("괴물", GUILayout.Width(130))) { var s = EndingScripts.Get(c[0], false); if (!string.IsNullOrWhiteSpace(s)) { debugMenu = false; PlayDialogue(s); } }
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(8);
            GUILayout.Label("(빈 칸 = 초안 미작성)");
            GUILayout.EndArea();
        }

        // ── 외부(추격/탈출 로직)에서 부르는 진입점들 ──
        /// <summary>배로 탈출 성공. 동반자 인물×인간/괴물 대본이 있으면 대사 엔딩, 없으면 기존 자막 분기.</summary>
        public void PlayEscapeEnding(bool broughtMonster = false)
        {
            string partnerId = PlayerPrefs.GetString("byw_partner_id", "");
            bool partnerHuman = PlayerPrefs.GetInt("byw_lastJudgeCorrect", 0) == 1;   // 괴물을 옳게 지목 = 동반자가 인간
            string script = EndingScripts.Get(partnerId, partnerHuman);
            if (!string.IsNullOrWhiteSpace(script)) { PlayDialogue(script); return; }
            Play(ResolveIndex(escaped: true, broughtMonster));
        }
        /// <summary>괴물에게 잡혀 사망.</summary>
        public void PlayDeathEnding() => Play(ResolveIndex(escaped: false, broughtMonster: false));
        /// <summary>특정 슬롯 강제 재생(디버그/스크립트).</summary>
        public void PlayByIndex(int i) => Play(i);

        /// <summary>상태 → 엔딩 슬롯 index. 0~3은 기본 4분기, 4~9는 세부(동반자 등) 확장용.</summary>
        int ResolveIndex(bool escaped, bool broughtMonster)
        {
            bool correct = PlayerPrefs.GetInt("byw_lastJudgeCorrect", 0) == 1;   // 괴물을 옳게 지목했나
            if (escaped)
            {
                if (broughtMonster) return correct ? 5 : 4;   // 동반자가 괴물(특수 분기)
                return correct ? 0 : 1;                       // 0=진실의 탈출 / 1=오판한 채 탈출
            }
            return correct ? 2 : 3;                           // 2=진실, 그러나 죽음 / 3=어리석은 최후
        }

        void Play(int index)
        {
            if (playing) return;
            playing = true;
            StartCoroutine(PlayRoutine(index));
        }

        IEnumerator PlayRoutine(int index)
        {
            Time.timeScale = 1f;
            if (InputBlocker.IsBlocked) InputBlocker.Unblock();

            EndingDef def = (endings != null && index >= 0 && index < endings.Length) ? endings[index] : null;

            // 풀스크린 검은 캔버스 + 자막
            var canvasGO = new GameObject("[EndingCanvas]");
            DontDestroyOnLoad(canvasGO);
            var canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32760;
            canvasGO.AddComponent<CanvasScaler>();
            var bg = new GameObject("BG").AddComponent<Image>();
            bg.transform.SetParent(canvasGO.transform, false);
            bg.color = Color.black; Stretch(bg.rectTransform);
            var txt = new GameObject("Text").AddComponent<Text>();
            txt.transform.SetParent(canvasGO.transform, false);
            txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
            txt.fontSize = 34; txt.alignment = TextAnchor.MiddleCenter; txt.color = Color.white;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap; txt.verticalOverflow = VerticalWrapMode.Overflow;
            var trt = txt.rectTransform; trt.anchorMin = new Vector2(0.1f, 0.15f); trt.anchorMax = new Vector2(0.9f, 0.85f);
            trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;

            // 제목
            if (def != null && !string.IsNullOrWhiteSpace(def.title))
            {
                txt.text = def.title;
                yield return WaitLineOrClick(lineSeconds);
            }
            // 연출 자막(줄 단위)
            string narration = def != null ? def.narration : null;
            if (string.IsNullOrWhiteSpace(narration))
                narration = DefaultNarration(index);   // 미작성 슬롯 → 분기별 기본 연출
            foreach (var line in narration.Split('\n'))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                txt.text = line.Trim();
                yield return WaitLineOrClick(lineSeconds);
            }

            // 영상: 슬롯 clip 우선, 없고 탈출 엔딩이면 escapeVideo(임시영상) 폴백.
            VideoClip clip = (def != null && def.clip != null) ? def.clip
                           : (IsEscapeIndex(index) ? escapeVideo : null);
            if (clip != null)
            {
                txt.text = "";
                yield return PlayClip(canvasGO.transform, clip);
            }

            Destroy(canvasGO);
            if (!string.IsNullOrWhiteSpace(returnScene) && Application.CanStreamedLevelBeLoaded(returnScene))
                SceneManager.LoadScene(returnScene);
        }

        IEnumerator WaitLineOrClick(float secs)
        {
            float t = 0f;
            while (t < secs)
            {
                if (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space)) break;
                t += Time.unscaledDeltaTime; yield return null;
            }
        }

        IEnumerator PlayClip(Transform parent, VideoClip clip)
        {
            var raw = new GameObject("EndingVideo").AddComponent<RawImage>();
            raw.transform.SetParent(parent, false); Stretch(raw.rectTransform);
            int w = clip.width > 0 ? (int)clip.width : 1920, h = clip.height > 0 ? (int)clip.height : 1080;
            var rtex = new RenderTexture(w, h, 0); raw.texture = rtex;
            var vpGO = new GameObject("EndingVP"); var vp = vpGO.AddComponent<VideoPlayer>();
            vp.playOnAwake = false; vp.isLooping = false; vp.renderMode = VideoRenderMode.RenderTexture;
            vp.targetTexture = rtex; vp.clip = clip; vp.audioOutputMode = VideoAudioOutputMode.Direct;
            bool done = false; vp.loopPointReached += _ => done = true;
            vp.Prepare(); float g = 0f; while (!vp.isPrepared && g < 5f) { g += Time.unscaledDeltaTime; yield return null; }
            vp.Play();
            while (!done) { if (Input.GetKeyDown(KeyCode.Escape)) break; yield return null; }
            rtex.Release(); Destroy(vpGO);
        }

        /// <summary>슬롯 미작성 시 쓸 분기별 기본 연출(0~3 4대 분기 + 동반자/폴백). 인스펙터로 덮어쓰면 그게 우선.</summary>
        static string DefaultNarration(int index)
        {
            switch (index)
            {
                case 0: return "당신은 끝내 괴물의 정체를 꿰뚫어 보았다.\n안개를 가르며, 낡은 배가 섬을 벗어난다.\n진실을 손에 쥔 자만이, 살아 돌아왔다.";
                case 1: return "당신은 괴물을 알아보지 못했다.\n배는 섬을 떠났지만 —\n곁에 앉은 그것이, 천천히 입꼬리를 올린다.";
                case 2: return "당신은 마침내 진실에 닿았다.\n그러나 너무 늦었다.\n안개가, 당신의 마지막 숨을 삼킨다.";
                case 3: return "끝까지 아무것도 알지 못한 채,\n당신은 안개 속으로 조용히 사라졌다.";
                case 4: return "당신은 탈출했다 — 그러나 데려온 자는, 사람이 아니었다.";
                case 5: return "진실을 알고도, 당신은 그것을 배에 태웠다. 어째서?";
                default: return "당신의 이야기는, 여기서 끝난다.";
            }
        }

        /// <summary>탈출 계열 엔딩 index(영상 폴백 대상).</summary>
        static bool IsEscapeIndex(int i) => i == 0 || i == 1 || i == 4 || i == 5;

        static void Stretch(RectTransform rt)
        { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero; }

        // ─────────────────────────── 대사 엔딩(POV + 대사창) ───────────────────────────
        void PlayDialogue(string script)
        {
            if (playing) return;
            playing = true;
            StartCoroutine(PlayDialogueRoutine(script));
        }

        IEnumerator PlayDialogueRoutine(string script)
        {
            Time.timeScale = 1f;
            if (InputBlocker.IsBlocked) InputBlocker.Unblock();
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;

            var canvasGO = new GameObject("[EndingDialogue]");
            DontDestroyOnLoad(canvasGO);
            var canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 32760;
            var scaler = canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");

            var bg = NewImg(canvasGO.transform, Color.black); Stretch(bg.rectTransform);
            var pov = NewImg(canvasGO.transform, new Color(1, 1, 1, 0)); pov.preserveAspect = true; Stretch(pov.rectTransform);

            // === SCENE2 형식 대사창: 프로필 슬롯 + 이름표 + 대사 박스 ===
            var boxGO = new GameObject("BottomPanel", typeof(RectTransform)); boxGO.transform.SetParent(canvasGO.transform, false);
            var box = boxGO.AddComponent<Image>(); box.color = new Color(0.04f, 0.05f, 0.08f, 0.95f); box.raycastTarget = false;
            var brt = boxGO.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0, 0); brt.anchorMax = new Vector2(1, 0); brt.pivot = new Vector2(0.5f, 0);
            brt.offsetMin = new Vector2(20, 8); brt.offsetMax = new Vector2(-20, 312);   // SCENE2 BottomPanel 규격(높이 ~304)

            var profileImg = NewImg(boxGO.transform, new Color(1, 1, 1, 0)); profileImg.preserveAspect = true;
            var prt = profileImg.rectTransform; prt.anchorMin = new Vector2(0, 0); prt.anchorMax = new Vector2(0, 0); prt.pivot = new Vector2(0, 0);
            prt.sizeDelta = new Vector2(200, 196); prt.anchoredPosition = new Vector2(40, 96);

            var nameT = MakeText(boxGO.transform, font, "", 30, TextAnchor.MiddleLeft, FontStyle.Bold); nameT.color = new Color(0.6f, 0.85f, 1f);
            var nrt = nameT.rectTransform; nrt.anchorMin = new Vector2(0, 0); nrt.anchorMax = new Vector2(0, 0); nrt.pivot = new Vector2(0, 0);
            nrt.sizeDelta = new Vector2(220, 40); nrt.anchoredPosition = new Vector2(40, 52);

            var bodyT = MakeText(boxGO.transform, font, "", 30, TextAnchor.UpperLeft, FontStyle.Normal); bodyT.color = Color.white;
            var drt = bodyT.rectTransform; drt.anchorMin = Vector2.zero; drt.anchorMax = Vector2.one; drt.offsetMin = new Vector2(256, 92); drt.offsetMax = new Vector2(-36, -16);
            var hint = MakeText(boxGO.transform, font, "▸ 클릭", 20, TextAnchor.LowerRight, FontStyle.Italic); hint.color = new Color(0.7f, 0.8f, 0.9f, 0.7f);
            var hrt = hint.rectTransform; hrt.anchorMin = new Vector2(0, 0); hrt.anchorMax = new Vector2(1, 0); hrt.pivot = new Vector2(0.5f, 0); hrt.sizeDelta = new Vector2(-36, 28); hrt.anchoredPosition = new Vector2(0, 8);

            const string playerNm = "탐정";
            foreach (var rawLine in script.Split('\n'))
            {
                string line = rawLine.Trim();
                if (line.Length == 0) continue;
                if (line.StartsWith("[BG:"))
                {
                    int e = line.IndexOf(']'); string id = e > 4 ? line.Substring(4, e - 4).Trim() : "";
                    Sprite sp = (id.Length == 0 || id == "off" || id == "none") ? null : (gameConfig != null ? gameConfig.SituationImageById(id) : null);
                    pov.sprite = sp; pov.color = sp != null ? Color.white : new Color(1, 1, 1, 0);
                    continue;
                }
                string speaker, txt; int ci = line.IndexOf(':');
                if (line.StartsWith("[지문]")) { speaker = ""; txt = line.Substring(line.IndexOf(']') + 1).Trim(); }
                else if (ci > 0 && ci < 12) { speaker = line.Substring(0, ci).Trim(); txt = line.Substring(ci + 1).Trim(); if (speaker == "탐정" || speaker == "player" || speaker == "주인공") speaker = playerNm; }
                else { speaker = ""; txt = line; }
                txt = txt.Replace("{player}", playerNm);
                nameT.gameObject.SetActive(speaker.Length > 0); nameT.text = speaker;
                Sprite face = PortraitFor(speaker, playerNm);   // 화자 프로필(SCENE2 형식)
                profileImg.sprite = face; profileImg.color = face != null ? Color.white : new Color(1, 1, 1, 0);
                bodyT.text = txt;
                yield return WaitLineClick();
            }

            Destroy(canvasGO);
            if (!string.IsNullOrWhiteSpace(returnScene) && Application.CanStreamedLevelBeLoaded(returnScene))
                SceneManager.LoadScene(returnScene);
        }

        IEnumerator WaitLineClick()
        {
            yield return null;   // 직전 줄 넘긴 클릭 무시
            while (!(Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space)))
                yield return null;
        }

        // 화자 이름 → 프로필 초상(SCENE2 대사창 형식). 탐정=playerPortrait, 그 외=roster.
        Sprite PortraitFor(string speaker, string playerNm)
        {
            if (string.IsNullOrEmpty(speaker) || gameConfig == null) return null;
            if (speaker == playerNm) return gameConfig.playerPortrait;
            if (gameConfig.roster != null)
                foreach (var e in gameConfig.roster)
                    if (e != null && e.profile != null && e.profile.displayName == speaker) return e.profile.portrait;
            return null;
        }

        static Image NewImg(Transform parent, Color c)
        {
            var go = new GameObject("Img", typeof(RectTransform)); go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>(); img.color = c; img.raycastTarget = false; return img;
        }
        static Text MakeText(Transform parent, Font font, string s, int size, TextAnchor anchor, FontStyle style)
        {
            var go = new GameObject("T", typeof(RectTransform)); go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>(); t.font = font; t.text = s; t.fontSize = size; t.alignment = anchor; t.fontStyle = style;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; t.raycastTarget = false; return t;
        }
    }
}
