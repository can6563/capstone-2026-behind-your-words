using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using VisualNovel.Data;

namespace VisualNovel.EditorTools
{
    /// <summary>
    /// One window to author the whole story at a glance, without touching raw JSON:
    ///  • Game setup (purpose / 3 stages / current objective / shared goal / roster)
    ///  • Each character's persona (the exact fields that become the AI system prompt)
    ///  • Each character's intro lines (NPC / Player / Narration), then free-chat directive
    ///  • A live "system prompt preview" to diagnose 작붕 (out-of-character) issues.
    /// The host (주최자, Ava) is just another character here, so it's editable too.
    /// </summary>
    public class StoryStudioWindow : EditorWindow
    {
        const string ScriptDir = "Assets/VisualNovelData/Scripts";

        [MenuItem("Tools/Visual Novel/Story Studio")]
        public static void Open()
        {
            var w = GetWindow<StoryStudioWindow>("Story Studio");
            w.minSize = new Vector2(860, 580);
            w.Refresh();
        }

        GameConfig config;
        ProtocolLayerSet layers;
        readonly List<CharacterProfile> characters = new();
        int selected = -1; // -1 = Game setup, >=0 = characters[index]

        Vector2 sideScroll, mainScroll;
        SerializedObject configSO, profileSO, scriptSO;
        CharacterProfile curProfile;
        DialogueScript curScript;

        bool sIdentity = true, sPersona = true, sPlace, sTrauma, sEmotion, sExamples;
        bool sIntro = true, sPreview;
        string previewCache = "";

        void OnEnable() => Refresh();

        public void Refresh()
        {
            if (config == null) config = FindFirst<GameConfig>();
            if (layers == null) layers = FindFirst<ProtocolLayerSet>();
            CollectCharacters();
            configSO = config != null ? new SerializedObject(config) : null;
            BindCurrent();
        }

        void CollectCharacters()
        {
            characters.Clear();
            if (config != null && config.roster != null && config.roster.Count > 0)
            {
                foreach (var e in config.roster)
                    if (e != null && e.profile != null && !characters.Contains(e.profile))
                        characters.Add(e.profile);
            }
            else
            {
                foreach (var g in AssetDatabase.FindAssets("t:CharacterProfile"))
                {
                    var p = AssetDatabase.LoadAssetAtPath<CharacterProfile>(AssetDatabase.GUIDToAssetPath(g));
                    if (p != null) characters.Add(p);
                }
                characters.Sort((a, b) => string.CompareOrdinal(a.characterId, b.characterId));
            }
            if (selected >= characters.Count) selected = characters.Count - 1;
        }

        void BindCurrent()
        {
            curProfile = (selected >= 0 && selected < characters.Count) ? characters[selected] : null;
            curScript = curProfile != null ? FindIntroFor(curProfile) : null;
            profileSO = curProfile != null ? new SerializedObject(curProfile) : null;
            scriptSO = curScript != null ? new SerializedObject(curScript) : null;
            previewCache = "";
        }

        DialogueScript FindIntroFor(CharacterProfile p)
        {
            if (config != null && config.roster != null)
                foreach (var e in config.roster)
                    if (e != null && e.profile == p && e.introScript != null) return e.introScript;
            return AssetDatabase.LoadAssetAtPath<DialogueScript>($"{ScriptDir}/{p.characterId}_Intro.asset");
        }

        // ---------------------------------------------------------------- GUI

        void OnGUI()
        {
            DrawToolbar();
            EditorGUILayout.BeginHorizontal();
            DrawSidebar();
            DrawMain();
            EditorGUILayout.EndHorizontal();
        }

        void DrawToolbar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            EditorGUI.BeginChangeCheck();
            config = (GameConfig)EditorGUILayout.ObjectField(config, typeof(GameConfig), false, GUILayout.Width(220));
            layers = (ProtocolLayerSet)EditorGUILayout.ObjectField(layers, typeof(ProtocolLayerSet), false, GUILayout.Width(220));
            if (EditorGUI.EndChangeCheck()) Refresh();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("새로고침", EditorStyles.toolbarButton, GUILayout.Width(70))) Refresh();
            EditorGUILayout.EndHorizontal();
        }

        void DrawSidebar()
        {
            EditorGUILayout.BeginVertical(GUILayout.Width(220));
            sideScroll = EditorGUILayout.BeginScrollView(sideScroll);

            if (SideButton("⚙  게임 설정", selected == -1)) { selected = -1; BindCurrent(); }
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("인물", EditorStyles.boldLabel);
            for (int i = 0; i < characters.Count; i++)
            {
                var p = characters[i];
                string label = (p != null ? p.displayName : "?");
                if (p != null && p.characterId == "C06_AVA") label += "  (주최자)";
                if (SideButton(label, selected == i)) { selected = i; BindCurrent(); }
            }

            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }

        static bool SideButton(string label, bool active)
        {
            var style = new GUIStyle(EditorStyles.miniButton) { alignment = TextAnchor.MiddleLeft };
            var bg = GUI.backgroundColor;
            if (active) GUI.backgroundColor = new Color(0.45f, 0.65f, 0.9f);
            bool clicked = GUILayout.Button(label, style, GUILayout.Height(26));
            GUI.backgroundColor = bg;
            return clicked;
        }

        void DrawMain()
        {
            EditorGUILayout.BeginVertical();
            mainScroll = EditorGUILayout.BeginScrollView(mainScroll);
            if (selected == -1) DrawGameSetup();
            else DrawCharacter();
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }

        void DrawGameSetup()
        {
            if (configSO == null)
            {
                EditorGUILayout.HelpBox("GameConfig 자산이 없습니다. 상단에 끌어다 넣거나 " +
                    "Tools ▸ Visual Novel ▸ 4. Build Game Config 로 생성하세요.", MessageType.Warning);
                return;
            }
            configSO.Update();
            EditorGUILayout.LabelField("게임 설정 (플레이어에게 보이는 목적 + AI 세계관 주입)", EditorStyles.boldLabel);
            foreach (var n in new[] { "gameTitle", "premise", "stages", "currentStageIndex",
                                      "currentObjective", "sharedGoal", "selectPrompt", "playerName", "roster" })
                EditorGUILayout.PropertyField(configSO.FindProperty(n), true);
            configSO.ApplyModifiedProperties();
        }

        void DrawCharacter()
        {
            if (profileSO == null) { EditorGUILayout.HelpBox("인물이 없습니다.", MessageType.Info); return; }
            profileSO.Update();

            EditorGUILayout.HelpBox(
                $"{curProfile.displayName} ({curProfile.characterId})\n여기 값이 그대로 AI 시스템 프롬프트로 들어갑니다.",
                MessageType.Info);

            foreach (var n in new[] { "characterId", "displayName", "portrait", "startTrust" })
                EditorGUILayout.PropertyField(profileSO.FindProperty(n));

            Section(ref sIdentity, "① 정체성", "identity");
            Section(ref sPersona, "② 성격 (말투·작붕 핵심)", "persona");
            if (Foldout(ref sPlace, "③ 장소 & 단서"))
            {
                EditorGUI.indentLevel++;
                foreach (var n in new[] { "locationName", "repairGimmick", "pastClueObject" })
                    EditorGUILayout.PropertyField(profileSO.FindProperty(n));
                EditorGUI.indentLevel--;
            }
            Section(ref sTrauma, "④ 트라우마 (신뢰 게이트)", "trauma");
            Section(ref sEmotion, "⑤ 감정 팔레트 + 신뢰도별 반응", "emotion");
            Section(ref sExamples, "⑥ 말투 예시 (답변 톤 결정)", "dialogueExamples");

            profileSO.ApplyModifiedProperties();

            EditorGUILayout.Space(10);
            DrawIntroEditor();

            EditorGUILayout.Space(10);
            DrawPreview();
        }

        // ---- intro lines editor (NPC / Player / Narration) ----
        void DrawIntroEditor()
        {
            if (!Foldout(ref sIntro, "✎ 인트로 대사 (선택 직후 → 자유대화 전)")) return;

            if (curScript == null)
            {
                EditorGUILayout.HelpBox("이 인물의 인트로 스크립트가 없습니다.", MessageType.Warning);
                if (GUILayout.Button("인트로 스크립트 생성"))
                    CreateIntroScript();
                return;
            }

            scriptSO.Update();
            EditorGUILayout.HelpBox(
                "아래 대사 = '1번째 만남(첫인상)'. 2~4번째 만남(재회) 대사는 맨 아래 '만남 2~4번째' 묶음에서 같은 형식으로 작성한다.\n" +
                "비워 두면 그 만남엔 인트로 없이 바로 대화로 이어진다(나중에 채우면 자동 재생).", MessageType.Info);
            EditorGUILayout.LabelField("— 1번째 만남 (첫인상) —", EditorStyles.boldLabel);
            var nodes = scriptSO.FindProperty("nodes");

            // Structural edits are deferred until after the loop so the IMGUI layout
            // groups stay balanced (never mutate the array between Begin/End).
            int moveFrom = -1, moveTo = -1, deleteAt = -1;
            for (int i = 0; i < nodes.arraySize; i++)
            {
                var node = nodes.GetArrayElementAtIndex(i);
                var kind = node.FindPropertyRelative("kind");

                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField($"#{i + 1}", GUILayout.Width(32));
                EditorGUILayout.PropertyField(kind, GUIContent.none, GUILayout.Width(90));
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(i == 0))
                    if (GUILayout.Button("▲", GUILayout.Width(28))) { moveFrom = i; moveTo = i - 1; }
                using (new EditorGUI.DisabledScope(i == nodes.arraySize - 1))
                    if (GUILayout.Button("▼", GUILayout.Width(28))) { moveFrom = i; moveTo = i + 1; }
                if (GUILayout.Button("✕", GUILayout.Width(28))) deleteAt = i;
                EditorGUILayout.EndHorizontal();

                if (kind.enumValueIndex == (int)DialogueNode.NodeKind.Line)
                {
                    EditorGUILayout.PropertyField(node.FindPropertyRelative("speaker"), new GUIContent("화자"));
                    EditorGUILayout.PropertyField(node.FindPropertyRelative("text"), new GUIContent("대사 / 지문"));
                    EditorGUILayout.PropertyField(node.FindPropertyRelative("trustDelta"), new GUIContent("신뢰 변화"));
                    EditorGUILayout.PropertyField(node.FindPropertyRelative("choices"), new GUIContent("선택지(선택)"), true);
                }
                else
                {
                    EditorGUILayout.PropertyField(node.FindPropertyRelative("directive"), new GUIContent("AI 장면 지시"));
                }
                EditorGUILayout.EndVertical();
            }

            if (deleteAt >= 0) nodes.DeleteArrayElementAtIndex(deleteAt);
            else if (moveFrom >= 0) nodes.MoveArrayElement(moveFrom, moveTo);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("+ 대사(인물)")) AddNode(nodes, DialogueNode.NodeKind.Line, DialogueNode.Speaker.Npc);
            if (GUILayout.Button("+ 플레이어")) AddNode(nodes, DialogueNode.NodeKind.Line, DialogueNode.Speaker.Player);
            if (GUILayout.Button("+ 나레이션")) AddNode(nodes, DialogueNode.NodeKind.Line, DialogueNode.Speaker.Narration);
            if (GUILayout.Button("+ AI 전환")) AddNode(nodes, DialogueNode.NodeKind.AI, DialogueNode.Speaker.Npc);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.PropertyField(scriptSO.FindProperty("introSituation"),
                new GUIContent("상황 인지 메모(첫 만남)"));
            EditorGUILayout.PropertyField(scriptSO.FindProperty("freeChatDirective"),
                new GUIContent("자유대화 전환 지시"));
            EditorGUILayout.PropertyField(scriptSO.FindProperty("openingSuggestions"),
                new GUIContent("첫 대답 선택지"), true);

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("— 만남 2~4번째 (재회 인트로) —", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "각 항목의 meeting(2/3/4)으로 '몇 번째 만남'인지 지정. nodes에 대사를 같은 형식으로 넣는다. " +
                "대사가 비면 그 만남엔 인트로 없이 바로 대화. (5명 전부 여기서 일괄 작성 가능)", MessageType.None);
            EditorGUILayout.PropertyField(scriptSO.FindProperty("laterMeetings"),
                new GUIContent("만남 2~4 인트로"), true);

            scriptSO.ApplyModifiedProperties();
        }

        static void AddNode(SerializedProperty nodes, DialogueNode.NodeKind kind, DialogueNode.Speaker speaker)
        {
            nodes.arraySize++;
            var n = nodes.GetArrayElementAtIndex(nodes.arraySize - 1);
            n.FindPropertyRelative("kind").enumValueIndex = (int)kind;
            n.FindPropertyRelative("speaker").enumValueIndex = (int)speaker;
            n.FindPropertyRelative("text").stringValue = "";
            n.FindPropertyRelative("directive").stringValue = "";
            n.FindPropertyRelative("trustDelta").intValue = 0;
            n.FindPropertyRelative("requireTrustMin").intValue = 0;
            n.FindPropertyRelative("requireTrustMax").intValue = 100;
        }

        void CreateIntroScript()
        {
            EnsureDir(ScriptDir);
            var s = ScriptableObject.CreateInstance<DialogueScript>();
            s.characterId = curProfile.characterId;
            string path = AssetDatabase.GenerateUniqueAssetPath($"{ScriptDir}/{curProfile.characterId}_Intro.asset");
            AssetDatabase.CreateAsset(s, path);
            AssetDatabase.SaveAssets();

            // Link it into the roster if a GameConfig is present.
            if (config != null && config.roster != null)
            {
                foreach (var e in config.roster)
                    if (e != null && e.profile == curProfile) { e.introScript = s; break; }
                EditorUtility.SetDirty(config);
                AssetDatabase.SaveAssets();
            }
            BindCurrent();
        }

        // ---- system-prompt preview (diagnose 작붕) ----
        void DrawPreview()
        {
            if (!Foldout(ref sPreview, "🔍 시스템 프롬프트 미리보기 (작붕 점검)")) return;
            EditorGUILayout.HelpBox("이 인물에게 매 턴 전송되는 고정 프롬프트입니다. 말투/설정이 약하면 위 ②성격을 보강하세요.",
                MessageType.None);
            if (GUILayout.Button("프롬프트 생성/새로고침"))
                previewCache = PromptBuilder.BuildStable(layers, curProfile);
            if (!string.IsNullOrEmpty(previewCache))
            {
                var style = new GUIStyle(EditorStyles.textArea) { wordWrap = true, richText = false };
                EditorGUILayout.SelectableLabel(previewCache, style, GUILayout.MinHeight(260));
            }
        }

        // ---------------------------------------------------------------- helpers

        void Section(ref bool open, string title, string propName)
        {
            if (Foldout(ref open, title))
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(profileSO.FindProperty(propName), GUIContent.none, true);
                EditorGUI.indentLevel--;
            }
        }

        static bool Foldout(ref bool open, string title)
        {
            EditorGUILayout.Space(4);
            open = EditorGUILayout.Foldout(open, title, true, EditorStyles.foldoutHeader);
            return open;
        }

        static T FindFirst<T>() where T : Object
        {
            var g = AssetDatabase.FindAssets("t:" + typeof(T).Name);
            return g.Length > 0 ? AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(g[0])) : null;
        }

        static void EnsureDir(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            string leaf = Path.GetFileName(path);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureDir(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
