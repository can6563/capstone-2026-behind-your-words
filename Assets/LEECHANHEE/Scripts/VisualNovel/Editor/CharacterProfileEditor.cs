using UnityEditor;
using UnityEngine;
using VisualNovel.Data;

namespace VisualNovel.EditorTools
{
    /// <summary>
    /// Tidy, sectioned inspector for <see cref="CharacterProfile"/> so writers can read and
    /// freely edit a character without touching raw JSON.
    /// </summary>
    [CustomEditor(typeof(CharacterProfile))]
    public class CharacterProfileEditor : Editor
    {
        bool sIdentity = true, sPersona = true, sPlace, sTrauma, sEmotion, sLines = true;
        bool sJournal = true, sDayGoals = true, sPublic = true, sDayReact = true, sSprites;

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var p = (CharacterProfile)target;

            EditorGUILayout.HelpBox(
                $"{p.displayName} ({p.characterId})\n" +
                "각 섹션을 펼쳐 자유롭게 수정하세요. 여기 값이 그대로 AI 시스템 프롬프트로 들어갑니다.",
                MessageType.Info);

            // ---- 페르소나 버전 (A/B) : 최상단에서 선택 ----
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("◆ 이 인물을 A / B 페르소나 중 무엇으로 둘지", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("activeVariant"),
                new GUIContent("페르소나 버전 (A/B)"));
            EditorGUILayout.HelpBox(
                "일지의 ②(A가 기억)/③(B가 기억) 중 어느 쪽으로 말할지 결정한다. " +
                "실제 플레이에선 GameSession이 자동 배정(정답=B)하지만, 단독 테스트·미리보기는 이 값을 따른다.",
                MessageType.None);
            EditorGUILayout.Space(4);

            // ---- header block ----
            EditorGUILayout.PropertyField(serializedObject.FindProperty("characterId"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("displayName"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("portrait"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("startTrust"));
            if (Foldout(ref sSprites, "🖼 상태별 이미지 (stateSprites) — 연출/감정용"))
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.HelpBox("상태 이름으로 호출하는 이미지. 밤 처형 연출은 'leaving'(뒤돌아 떠남)을 찾고 없으면 portrait. " +
                    "예: leaving / dead / happy / shock …", MessageType.None);
                EditorGUILayout.PropertyField(serializedObject.FindProperty("stateSprites"), GUIContent.none, true);
                EditorGUI.indentLevel--;
            }

            Section(ref sIdentity, "① 정체성 (Identity)", "identity");
            Section(ref sPersona, "② 성격 (Persona)", "persona");

            if (Foldout(ref sPlace, "③ 장소 & 단서 (Lorebook)"))
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(serializedObject.FindProperty("locationName"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("locationBackground"), new GUIContent("장소 배경(풀스크린 16:9)"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("repairGimmick"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("pastClueObject"));
                EditorGUILayout.Space(6);
                EditorGUILayout.HelpBox("탐색 아이템 — 외부 3D 탐색씬에서 줍는 물건. 5명 중 '2명' 장소에만 채운다. " +
                    "획득은 외부 씬이 PlayerPrefs(byw_item_<id>)로 기록하고, 여기 게임은 보유 여부만 읽어 소지품 창에 표시한다. " +
                    "인물을 죽여도 그 '장소'에 가야만 얻는다(위치 기준).", MessageType.Info);
                EditorGUILayout.PropertyField(serializedObject.FindProperty("exploreItem"), new GUIContent("탐색 아이템 이름(이 장소)"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("exploreItemDesc"), new GUIContent("아이템 설명(소지품 창)"));
                EditorGUILayout.Space(4);
                EditorGUILayout.HelpBox("아래 '배 부품'은 (구) 밤 드랍용 — 현재 미사용. 데이터 보존용으로만 남겨둠.", MessageType.None);
                EditorGUILayout.PropertyField(serializedObject.FindProperty("shipPart"), new GUIContent("(구)배 부품 — 미사용"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("shipPartRepair"), new GUIContent("(구)수리도 +% — 미사용"));
                EditorGUI.indentLevel--;
            }

            Section(ref sTrauma, "④ 트라우마 (신뢰 게이트)", "trauma");
            Section(ref sEmotion, "⑤ 감정 팔레트 + 신뢰도별 반응 (layer 09)", "emotion");
            Section(ref sLines, "⑥ 말투 예시 (답변 톤 결정 — 직접 채움)", "dialogueExamples");

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("— 스몰토크 (좋아하는 것 / 즐겨 하는 화제) —", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "가볍게 마음을 여는 안전한 화제. 깊은 과거가 아니다. 프롬프트에 '워밍업용 화제'로 들어가고 플레이어 일지에도 표시된다.\n" +
                "예: 좋아하는 것 — 따뜻한 차, 오래된 지도. / 즐겨 하는 화제 — 별자리, 옛 항해 이야기.", MessageType.Info);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("smallTalk"), new GUIContent("스몰토크(좋아하는 것/화제)"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("farewellLine"), new GUIContent("사라질 때 멘트(밤 처형·페르소나, 비우면 AI)"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("playerAddress"), new GUIContent("플레이어 호칭(예: 아저씨/형씨)"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("climaxSelectedLine"), new GUIContent("[클라이맥스] 괴물로 지목됐을 때"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("climaxAttackLine"), new GUIContent("[클라이맥스] 지목 안 돼 에이바 공격"));

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("— 날짜별 목표 (1~3일차) : 달성 전엔 비협조·회피 —", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "일차마다 작은 목표를 둔다. 그날 목표를 달성하기 전엔 인물이 '슬슬 비협조적'으로 굴며(짧게 끊고 화제 돌림) " +
                "성격·관심사 힌트만 흘린다 → 플레이어가 인물을 파악하고 목표를 돕도록 유도하는 장치. 달성하면 마음을 연다.\n" +
                "해당 일차 항목이 없으면 아래 '전체 GOAL'로 폴백한다(예: 4일차).", MessageType.Info);
            Section(ref sDayGoals, "🎯 날짜별 목표 (dayGoals) — day/설명/완료기준/보상", "dayGoals");

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("— 전체 목표 (GOAL) : 날짜별 목표가 없을 때 폴백 —", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "위 날짜별 목표에 해당 일차가 없을 때만 쓰이는 기본 목표. " +
                "LLM이 완료를 판정(goalAchieved)하면 보상 신뢰가 들어가고 이후 더 개방적으로 대화한다.", MessageType.Info);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("goalDescription"), new GUIContent("전체 목표(폴백)"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("goalCompletionCriteria"), new GUIContent("완료 기준 (LLM 판정)"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("goalTrustReward"), new GUIContent("달성 보상 신뢰"));

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("— 별도 페르소나 (일지) : 사건별 A/B 기억 —", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "journal 한 줄 = 하나의 '사건'을 A/B가 어떻게 기억하는지. 각 항목에 3칸을 채운다:\n" +
                "  ① sharedEvent = 공통된 사건(객관 사실). 예: 어린 시절 한쪽 부모를 잃었다.\n" +
                "  ② content      = A 페르소나가 기억하길 (대부분 이 칸만 채움)\n" +
                "  ③ variantBContent = B 페르소나가 기억하길 (A/B가 갈리는 한두 항목에만, 비우면 A와 동일)\n" +
                "· surfaceDay = 이 항목이 떠오르는 일차(1~4)  · blinded = 플레이어 일지에선 ■■■로 가림(모델은 앎)", MessageType.Info);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("copingStyle"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("conspicuousImitation"),
                new GUIContent("고기방패(티나는 모방) — 초반 희생양용"));
            Section(ref sJournal, "📓 일지 (journal) — 사건 / A기억 / B기억", "journal");

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("— 남들이 아는 나 (publicFacts) : 다른 인물들이 갖는 정보 —", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "다른 인물들이 '이 사람'에 대해 아는 공개 사실. 이름·성별·나이·직업·장소(①정체성)는 자동으로 모두에게 공유되니, " +
                "여기엔 소문·관계·관찰된 행동 등을 적는다. surfaceDay로 일차가 지나며 점점 공개된다.\n" +
                "예: (1일차) 등대지기다 / (2일차) 밤마다 등대에 혼자 올라간다 / (3일차) 리암과 자주 다툰다.", MessageType.Info);
            Section(ref sPublic, "🧑‍🤝‍🧑 남들이 아는 나 (publicFacts) — surfaceDay/사실", "publicFacts");

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("— 일자별 반응/상태 (dayReactions) : 그날 이 인물의 기분 —", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "일차마다 이 인물의 분위기/태도/상태. 해당 일차에만 본인 프롬프트에 주입된다(세계 진행에 대한 반응). " +
                "예: (1일차) 들떠 호기심 많다 / (2일차) 어젯밤 사건 후 예민하고 말수가 준다 / (3일차) 누군가를 의심하기 시작한다.", MessageType.Info);
            Section(ref sDayReact, "📅 일자별 반응 (dayReactions) — day/상태", "dayReactions");

            serializedObject.ApplyModifiedProperties();
        }

        void Section(ref bool open, string title, string propName)
        {
            if (Foldout(ref open, title))
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(serializedObject.FindProperty(propName), GUIContent.none, true);
                EditorGUI.indentLevel--;
            }
        }

        // 표준 볼드 폴드아웃. (과거 EditorStyles.foldoutHeader는 BeginFoldoutHeaderGroup 전용이라
        // 일반 Foldout과 쓰면 IMGUI 단언/오류 소지가 있어 제거.)
        static GUIStyle _boldFoldout;
        static bool Foldout(ref bool open, string title)
        {
            if (_boldFoldout == null)
                _boldFoldout = new GUIStyle(EditorStyles.foldout) { fontStyle = FontStyle.Bold };
            EditorGUILayout.Space(4);
            open = EditorGUILayout.Foldout(open, title, true, _boldFoldout);
            return open;
        }
    }
}
