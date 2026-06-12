using System;
using System.Collections.Generic;
using UnityEngine;

namespace VisualNovel.Data
{
    /// <summary>
    /// A single character's data, in tidy structured fields so it can be edited in the
    /// Unity inspector without touching raw JSON. Drawn by a custom editor (foldout sections).
    /// Mirrors layers 03 (identity/persona), 04 (location/clue), 05/08 (trauma),
    /// 09 (emotion palette) and 11 (dummy pools).
    /// </summary>
    [CreateAssetMenu(fileName = "Character_", menuName = "Visual Novel/Character Profile")]
    public class CharacterProfile : ScriptableObject
    {
        [Serializable]
        public class Identity
        {
            public string koreanName = "";
            public string ageGender = "";
            public string occupation = "";
            [TextArea(2, 4)] public string physical = "";
            [TextArea(2, 4)] public string features = "";
            public string birth = "";
        }

        [Serializable]
        public class Persona
        {
            [TextArea(2, 3)] public string core = "";
            [TextArea(2, 4)] public string dynamicSpeech = "";
            [TextArea(2, 4)] public string gap = "";
            [TextArea(2, 4)] public string complex = "";
            public List<string> keywords = new();
        }

        [Serializable]
        public class Trauma
        {
            public string title = "";
            [TextArea(3, 8)] public string fragmentedTruth = "";
            public string triggerObject = "";
            [Tooltip("Trust at which the severed memory unlocks (subtle influence).")]
            public int unlockTier = 50;
            [Tooltip("Trust at which the full truth can be confessed.")]
            public int confessionTier = 85;
        }

        /// <summary>감정 하나 → 그 감정일 때 보이는 반응/키워드.</summary>
        [Serializable]
        public class EmotionReaction
        {
            [Tooltip("팔레트의 감정 하나. 예: 불안, 호기심, 외로움")]
            public string emotion = "";
            [Tooltip("그 감정일 때 드러내는 반응·키워드·행동. 예: 손가락을 만지작거리며 말이 빨라진다")]
            [TextArea(1, 3)] public string reaction = "";
        }

        [Serializable]
        public class Emotion
        {
            [Tooltip("이 인물이 주로 띠는 감정 키워드. 모델이 emotionPrimary/Secondary를 여기서 고른다.")]
            public List<string> palette = new();
            [Tooltip("각 감정 상황에서 어떤 키워드·행동으로 반응할지.")]
            public List<EmotionReaction> reactions = new();
            [Tooltip("트라우마(단서·아픈 화제)를 건드렸을 때 특히 어떻게 반응하는지.")]
            [TextArea(2, 4)] public string traumaReaction = "";
            [Tooltip("신뢰도 0~30(적대) 구간의 태도/반응")]
            [TextArea(1, 3)] public string reactionHostile = "";
            [Tooltip("신뢰도 31~70(중립) 구간의 태도/반응")]
            [TextArea(1, 3)] public string reactionNeutral = "";
            [Tooltip("신뢰도 71~84(의존) 구간의 태도/반응")]
            [TextArea(1, 3)] public string reactionReliant = "";
            [Tooltip("신뢰도 85~100(고백) 구간의 태도/반응")]
            [TextArea(1, 3)] public string reactionConfession = "";

            /// <summary>신뢰도 구간에 맞는 반응 텍스트.</summary>
            public string ReactionForTrust(int trust)
            {
                if (trust <= 30) return reactionHostile;
                if (trust <= 70) return reactionNeutral;
                if (trust <= 84) return reactionReliant;
                return reactionConfession;
            }
        }

        [Serializable]
        public class SituationLine
        {
            [Tooltip("e.g. idle_normal, trust_reliant, distrust_boundary, crisis_defense ...")]
            public string situation = "";
            [TextArea(1, 4)] public string line = "";
        }

        /// <summary>날짜별 목표(1~3일차). 그날 목표를 달성하기 전엔 비협조·회피로 대화하다,
        /// 달성하면 마음을 연다. 해당 일차에 항목이 없으면 전체 GOAL(goalDescription)로 폴백한다.</summary>
        [Serializable]
        public class DayGoal
        {
            [Range(1, 4)] public int day = 1;
            [Tooltip("그날 이 인물이 플레이어에게 바라는 것. 예: (1일차) 무너진 관측소 사다리를 같이 옮겨주기.")]
            [TextArea(2, 3)] public string description = "";
            [Tooltip("LLM이 '오늘 목표가 완료됐다'고 판단할 기준.")]
            [TextArea(2, 3)] public string completionCriteria = "";
            [Tooltip("플레이어가 대화창에 이 말(키워드)을 입력하면 '결정적으로' 임무 통과 처리된다. " +
                     "일지에 '○○을 입력할 것'으로 안내된다. 비우면 키워드 통과 없이 LLM 판정만 사용.")]
            public string passKeyword = "";
            [Tooltip("그날 목표를 처음 달성했을 때 한 번 주는 신뢰도 보상.")]
            [Range(0, 100)] public int trustReward = 15;
        }

        /// <summary>다른 인물들이 '이 사람'에 대해 알게 되는 공개 사실. surfaceDay 일차부터 모두에게 공유된다.</summary>
        [Serializable]
        public class PublicFact
        {
            [Tooltip("이 사실이 섬 사람들에게 알려지는 일차(1~4). 1 = 처음부터 다들 앎.")]
            [Range(1, 4)] public int surfaceDay = 1;
            [Tooltip("공개 사실 한 줄. 예: 엘레나는 밤마다 등대에 혼자 올라간다 / 리암과 자주 다툰다.")]
            [TextArea(1, 3)] public string fact = "";
        }

        /// <summary>그 일차에 이 인물이 보이는 기분·태도·상태. 해당 일차에만 본인 프롬프트에 주입된다.</summary>
        [Serializable]
        public class DayReaction
        {
            [Range(1, 4)] public int day = 1;
            [Tooltip("그날 이 인물의 분위기/태도/상태 한두 줄. 예: (2일차) 어젯밤 사건 이후 예민하고 말수가 줄었다.")]
            [TextArea(2, 3)] public string reaction = "";
        }

        /// <summary>상태 이름으로 부르는 이미지 한 장. 예: state="leaving"(뒤돌아 떠남), "dead", "happy", "shock" …
        /// 연출(밤 처형 등)이나 감정 변화에 따라 SpriteFor(state)로 호출한다. 인덱스 호출은 SpriteAt(i).</summary>
        [Serializable]
        public class StateSprite
        {
            [Tooltip("상태/상황 키. 예: leaving(뒤돌아 떠남), back, dead, happy, shock, cry …")]
            public string state = "";
            public Sprite sprite;
        }

        public enum PersonaVariantKind { A, B }

        /// <summary>일지 한 줄 = 하나의 '사건'과, 그 사건을 A/B 페르소나가 각각 어떻게 기억하는지.
        /// ① sharedEvent = 공통된 사건(객관). ② content = A가 기억하길. ③ variantBContent = B가 기억하길.
        /// B가 비어 있으면 A와 동일하게 기억한 것으로 본다(대부분의 항목). A/B가 갈리는 한두 항목에만 ③을 채운다.</summary>
        [Serializable]
        public class JournalEntry
        {
            [Tooltip("항목명(선택, 짧게). 예: 부모, 출신, 그날의 사고 …")]
            public string label = "";
            [Tooltip("① 공통된 사건 — A·B 모두에게 실제로 일어난 일(객관 사실). 예: 어린 시절 한쪽 부모를 잃었다.")]
            [TextArea(1, 3)] public string sharedEvent = "";
            [Tooltip("② A 페르소나가 기억하길 — A는 이 사건을 이렇게 기억/해석한다. (대부분 이 칸만 채우면 됨)")]
            [TextArea(1, 3)] public string content = "";
            [Tooltip("③ B 페르소나가 기억하길 — B만 '다르게' 기억하는 한두 항목에만 채운다. " +
                     "비우면 A와 동일하게 기억(예: 부모 = 병으로 사망 ↔ 사고로 사망).")]
            [TextArea(1, 3)] public string variantBContent = "";
            [Tooltip("켜면 플레이어 일지에선 ■■■로 가려짐(대화로 캐물어 채움). 모델은 내용을 알고 있음.")]
            public bool blindedInJournal = false;
            [Tooltip("이 정보가 '해금'되는 일차(1~4). 현재 일차 이상이면 모델/일지에 나타난다. " +
                     "1 = 처음부터. 결정적 증거는 3~4로 미뤄라(일차가 지날수록 드러나게).")]
            [Range(1, 4)] public int surfaceDay = 1;
        }

        [Header("Identity")]
        public string characterId = "C0X_NAME";
        public string displayName = "이름";
        [Tooltip("작은 썸네일용(일지 프로필·선택 화면·밤 연출). 배경 있어도 됨.")]
        public Sprite portrait;
        [Tooltip("대화 화면을 채우는 큰 VN 스탠딩(배경 제거 권장). 비우면 portrait 사용. " +
                 "이게 투명이어야 뒤의 장소 배경이 보인다.")]
        public Sprite standing;
        [Tooltip("상태/상황별 이미지(뒤돌아 떠남·사망·감정 등). 연출에서 SpriteFor(\"leaving\") 처럼 호출하거나 인덱스로 SpriteAt(i).")]
        public List<StateSprite> stateSprites = new();
        // 정답(인간/모방) 판정은 게임 로직 전용 GameSession.humanCharacterId + A/B 변형으로만 처리한다.
        // (과거 isMimic 필드는 제거 — 진실의 출처를 하나로 두어 프롬프트 확증편향을 원천 차단.)

        [Header("Place (Lorebook)")]
        public string locationName = "";
        [Tooltip("이 인물과 대화할 때 화면 뒤에 깔리는 장소 배경(풀스크린, 16:9). 비우면 배경 없음(투명).")]
        public Texture2D locationBackground;
        [TextArea(1, 3)] public string repairGimmick = "";
        public string pastClueObject = "";

        [Header("탐색 아이템 (외부 3D 탐색씬에서 줍는 물건 — 5명 중 2명 '장소'에만 채운다)")]
        [Tooltip("이 인물의 '장소'에서 주울 수 있는 아이템 이름. 비우면 이 장소엔 아이템 없음. 5명 중 2명만 채운다.\n" +
                 "획득은 외부 3D 탐색씬에서 이뤄지고, 이 게임은 PlayerPrefs bool(byw_item_<characterId>)로 보유 여부만 읽는다.\n" +
                 "⚠ 인물을 죽여도 그 '장소'에 가야만 얻는다(위치 기준, 죽음과 무관).")]
        public string exploreItem = "";
        [TextArea(1, 3)]
        [Tooltip("소지품 창에서 이 아이템을 눌렀을 때 나오는 설명(선택).")]
        public string exploreItemDesc = "";

        [Header("(구) 밤 드랍 — 미사용 (아이템=탐색씬 bool로 이전, 죽음 드랍 폐기). 데이터 보존용으로만 남김.")]
        public string shipPart = "";
        [Range(0, 100)] public int shipPartRepair = 20;

        [Header("Trust")]
        [Range(0, 100)] public int startTrust = 35;

        [Header("Profile data")]
        public Identity identity = new();
        public Persona persona = new();
        public Trauma trauma = new();
        public Emotion emotion = new();
        public List<SituationLine> dialogueExamples = new();

        [Header("스몰토크 (좋아하는 것 / 즐겨 하는 화제) — 대화를 트는 안전한 주제")]
        [Tooltip("이 인물이 좋아하는 것·즐겨 하는 화제. 깊은 과거가 아니라 가볍게 마음을 여는 주제다. " +
                 "프롬프트에 '워밍업용 안전 화제'로 주입되고, 플레이어 일지에도 표시된다(편의성). " +
                 "예: 좋아하는 것 — 따뜻한 차, 오래된 지도. / 즐겨 하는 화제 — 별자리, 옛날 항해 이야기.")]
        [TextArea(2, 4)] public string smallTalk = "";

        [Header("사라질 때 멘트 (밤 처형) — 페르소나 1~2줄")]
        [Tooltip("밤에 지목돼 사라질 때 남기는 마지막 대사(페르소나에 맞게 1~2줄, 줄바꿈으로 여러 줄). " +
                 "비우면 AI가 그 자리에서 성격대로 생성한다.")]
        [TextArea(1, 3)] public string farewellLine = "";

        [Tooltip("이 인물이 플레이어(USER)를 평소 부르는 호칭. 예: 미아=아저씨, 리암=형씨. 비우면 일반적으로 부른다.")]
        public string playerAddress = "";

        [Tooltip("플레이어가 '다른 장소로 이동'할 때 이 인물이 하는 고정 작별 한마디(빠름·AI 호출 안 함). 비우면 AI 생성/기본.")]
        [TextArea(1, 2)] public string leaveLine = "";

        [Header("마지막날 클라이맥스 대사 (Day4 컷신) — 예시값, 다듬어 쓸 것")]
        [Tooltip("최후의 날, 플레이어가 이 인물을 '괴물'로 지목했을 때 USER에게 다가오며 하는 한두 줄.")]
        [TextArea(1, 2)] public string climaxSelectedLine = "";
        [Tooltip("최후의 날, 이 인물이 지목받지 '못'했을 때 당황해 에이바를 공격하며 외치는 한두 줄.")]
        [TextArea(1, 2)] public string climaxAttackLine = "";
        [Tooltip("4일차 밤 '괴물'로 지목당했을 때의 고정 반응 대본. PlayScript 형식(이름:/[지문]). 비우면 코드 내장 기본 대본 사용.")]
        [TextArea(3, 10)] public string climaxReactionScript = "";
        [Tooltip("4일차 밤, 이 인물이 '괴물'로 지목당하지 '않았을' 때(인간 취급) 보이는 '이게 무슨 소리?' 톤의 한 줄. 비우면 코드 내장 기본.")]
        [TextArea(1, 2)] public string climaxInnocentLine = "";

        [Header("전체 목표 (GOAL) — 날짜별 목표가 없을 때의 폴백")]
        [Tooltip("이 인물이 플레이어에게 바라는/이루고 싶은 것(폴백). 예: 흩어진 측량 도구를 모아 지도를 완성하기. " +
                 "아래 '날짜별 목표'에 해당 일차 항목이 있으면 그쪽이 우선한다.")]
        [TextArea(2, 3)] public string goalDescription = "";
        [Tooltip("LLM이 '완료됐다'고 판단할 기준(폴백).")]
        [TextArea(2, 3)] public string goalCompletionCriteria = "";
        [Tooltip("목표를 처음 달성했을 때 한 번 주는 신뢰도 보상(폴백).")]
        [Range(0, 100)] public int goalTrustReward = 25;

        [Header("날짜별 목표 (1~3일차) — 그날 목표 달성 전엔 비협조·회피")]
        [Tooltip("일차마다 다른 작은 목표. 그날 목표를 달성하기 전엔 슬슬 대화를 피하고(짧게 끊고 화제 돌림) " +
                 "성격/관심사 힌트만 흘린다 → 달성하면 마음을 연다. 해당 일차 항목이 없으면 전체 GOAL로 폴백.")]
        public List<DayGoal> dayGoals = new();

        [Header("남들이 아는 나 (publicFacts) — 일자별로 풀리는 공개 정보")]
        [Tooltip("다른 인물들이 '이 사람'에 대해 아는 공개 사실. 이름/성별/나이/직업/장소는 ①정체성에서 자동으로 공유되니, " +
                 "여기엔 그 외에 소문·관계·관찰된 행동 등 '일차가 지나며 알려지는' 정보를 적는다. surfaceDay로 점점 공개.")]
        public List<PublicFact> publicFacts = new();

        [Header("일자별 반응/상태 (dayReactions) — 그날 이 인물의 기분·태도")]
        [Tooltip("일차마다 이 인물이 보이는 분위기/상태. 해당 일차에만 본인 프롬프트에 주입된다. " +
                 "세계 진행(GameConfig 타임라인)에 대한 이 인물의 반응을 적으면 좋다.")]
        public List<DayReaction> dayReactions = new();

        /// <summary>해당 일차의 반응/상태(없으면 null).</summary>
        public DayReaction DayReactionFor(int day)
        {
            if (dayReactions != null)
                foreach (var r in dayReactions)
                    if (r != null && r.day == day && !string.IsNullOrWhiteSpace(r.reaction)) return r;
            return null;
        }

        [Header("별도 페르소나 (일지) — 인물 프로필 + 기억")]
        [Tooltip("지금 이 인물이 어느 버전인지. 게임 시작 시 4명=A, 1명(정답/인간)=B. (나중에 GameSession이 런타임 배정)")]
        public PersonaVariantKind activeVariant = PersonaVariantKind.A;
        [Tooltip("기억상실·트라우마를 다루는 방식(공유). 페르소나는 A/B 거의 동일하다.")]
        [TextArea(2, 4)] public string copingStyle = "";
        [Tooltip("켜면 이 인물은 '기억 손상이 더 심한' 느낌으로 연기 → 디테일이 미묘하게 어긋나 일찍 의심받는 '고기방패'가 된다. " +
                 "리암·카이처럼 인간 후보가 아니고(가중 0%) 초반 희생양이 될 인물에 켠다. 모델엔 'A/B 정답'이 아니라 '기억 손상'으로만 전달된다.")]
        public bool conspicuousImitation = false;
        [Tooltip("인물 정보 + 일지에 나열할 기억 항목들(공유). A/B가 다른 한두 개만 각 항목의 variantBContent를 채운다.")]
        public List<JournalEntry> journal = new();

        /// <summary>상태 이름으로 이미지를 찾는다. 없으면 기본 portrait로 폴백.</summary>
        public Sprite SpriteFor(string state)
        {
            if (!string.IsNullOrEmpty(state) && stateSprites != null)
                foreach (var s in stateSprites)
                    if (s != null && s.sprite != null && string.Equals(s.state, state, StringComparison.OrdinalIgnoreCase))
                        return s.sprite;
            return portrait;
        }

        /// <summary>인덱스로 상태 이미지를 호출. 범위를 벗어나면 portrait.</summary>
        public Sprite SpriteAt(int index)
        {
            if (stateSprites != null && index >= 0 && index < stateSprites.Count && stateSprites[index] != null)
                return stateSprites[index].sprite != null ? stateSprites[index].sprite : portrait;
            return portrait;
        }

        /// <summary>해당 항목에서 '지금 버전'(에셋 activeVariant)이 기억하는 내용.</summary>
        public string ResolveJournal(JournalEntry e) => ResolveJournal(e, activeVariant);

        /// <summary>지정한 버전이 기억하는 내용. B이고 ③(variantBContent)이 채워져 있으면 그걸, 아니면 ②(content=A).
        /// 런타임 A/B 배정은 GameSession이 넘겨주는 variant로 결정된다(에셋은 안 건드림).</summary>
        public string ResolveJournal(JournalEntry e, PersonaVariantKind variant) =>
            (variant == PersonaVariantKind.B && !string.IsNullOrWhiteSpace(e.variantBContent))
                ? e.variantBContent : e.content;

        /// <summary>해당 일차의 목표. 날짜별 목표에 있으면 그것, 없으면 전체 GOAL을 임시 DayGoal로 감싸 폴백.</summary>
        public DayGoal EffectiveDayGoal(int day)
        {
            if (dayGoals != null)
                foreach (var g in dayGoals)
                    if (g != null && g.day == day && !string.IsNullOrWhiteSpace(g.description))
                        return g;
            if (!string.IsNullOrWhiteSpace(goalDescription))
                return new DayGoal { day = day, description = goalDescription,
                                     completionCriteria = goalCompletionCriteria, trustReward = goalTrustReward };
            return null;
        }
    }
}
