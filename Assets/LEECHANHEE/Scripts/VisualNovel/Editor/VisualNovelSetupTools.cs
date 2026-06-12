using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using VisualNovel.Data;

namespace VisualNovel.EditorTools
{
    /// <summary>
    /// One-click setup: builds the 13-layer ProtocolLayerSet from the imported protocol
    /// files, and generates the six structured CharacterProfile assets ready for editing.
    /// </summary>
    public static class VisualNovelSetupTools
    {
        const string ProtocolDir = "Assets/VisualNovelData/Protocol";
        const string DataDir = "Assets/VisualNovelData";
        const string CharDir = "Assets/VisualNovelData/Characters";
        const string ScriptDir = "Assets/VisualNovelData/Scripts";

        [MenuItem("Tools/Visual Novel/1. Build Protocol Layer Set")]
        public static void BuildProtocolLayerSet()
        {
            var set = ScriptableObject.CreateInstance<ProtocolLayerSet>();
            var guids = AssetDatabase.FindAssets("t:TextAsset", new[] { ProtocolDir });
            var paths = new List<string>();
            foreach (var g in guids) paths.Add(AssetDatabase.GUIDToAssetPath(g));
            paths.Sort(); // 00.. 12 prefix keeps them ordered

            int priority = 0;
            foreach (var path in paths)
            {
                var ta = AssetDatabase.LoadAssetAtPath<TextAsset>(path);
                if (ta == null) continue;
                string name = Path.GetFileNameWithoutExtension(path);
                int p = priority;
                if (name.Length >= 2 && int.TryParse(name.Substring(0, 2), out int n)) p = n;
                set.layers.Add(new ProtocolLayer { label = name, file = ta, priority = p, enabled = true });
                priority++;
            }

            EnsureDir(DataDir);
            string asset = DataDir + "/ProtocolLayerSet.asset";
            AssetDatabase.CreateAsset(set, AssetDatabase.GenerateUniqueAssetPath(asset));
            AssetDatabase.SaveAssets();
            Selection.activeObject = set;
            Debug.Log($"[VisualNovel] Built ProtocolLayerSet with {set.layers.Count} layers at {asset}");
        }

        [MenuItem("Tools/Visual Novel/2. Generate Character Profiles")]
        public static void GenerateCharacterProfiles()
        {
            EnsureDir(CharDir);
            foreach (var p in BuildAll())
            {
                string path = $"{CharDir}/{p.characterId}.asset";
                AssetDatabase.CreateAsset(p, AssetDatabase.GenerateUniqueAssetPath(path));
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[VisualNovel] Generated 6 character profiles in " + CharDir);
        }

        [MenuItem("Tools/Visual Novel/3. Generate Intro Scripts")]
        public static void GenerateIntroScripts()
        {
            EnsureDir(ScriptDir);
            foreach (var s in BuildScripts())
            {
                string path = $"{ScriptDir}/{s.characterId}_Intro.asset";
                AssetDatabase.CreateAsset(s, AssetDatabase.GenerateUniqueAssetPath(path));
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[VisualNovel] Generated 6 intro scripts in " + ScriptDir);
        }

        [MenuItem("Tools/Visual Novel/4. Build Game Config")]
        public static void BuildGameConfig()
        {
            var cfg = ScriptableObject.CreateInstance<GameConfig>();
            cfg.gameTitle = "Behind Your Words";
            cfg.premise = "안개에 갇힌 섬. 우리는 각자 잃어버린 기억의 조각을 되찾고, 망가진 배의 부품을 모아야 한다. " +
                          "공통의 목표는 단 하나 — 이 섬에서 탈출하는 것.";
            cfg.stages = new List<GameConfig.StageInfo>
            {
                new() { title = "1단계 · 표류", summary = "안개 섬에 떠밀려 온 직후. 주최자 에이바를 만나 의식의 규칙을 듣는다." },
                new() { title = "2단계 · 탐색", summary = "각 인물의 장소를 돌며 잃은 기억과 배의 부품을 찾고 신뢰를 쌓는다." },
                new() { title = "3단계 · 심판과 탈출", summary = "진짜 인간을 가려내고 배를 수리해 섬을 탈출한다." },
            };
            cfg.currentStageIndex = 1; // 선택 패널 = 2단계 진입부
            cfg.currentObjective = "흩어진 기억과 배의 부품을 찾기 위해 섬의 장소들을 탐색하라.";
            cfg.sharedGoal = "탈출";
            cfg.selectPrompt = "누구에게 먼저 다가가시겠습니까?";
            cfg.playerName = "나";

            // Link existing character + intro assets into the roster (host hidden — already met).
            foreach (var p in LoadAll<CharacterProfile>(CharDir))
            {
                var intro = AssetDatabase.LoadAssetAtPath<DialogueScript>($"{ScriptDir}/{p.characterId}_Intro.asset");
                cfg.roster.Add(new GameConfig.RosterEntry
                {
                    profile = p,
                    introScript = intro,
                    hideOnSelect = p.characterId == "C06_AVA", // 주최자: 선택 패널에서 숨김
                });
            }

            EnsureDir(DataDir);
            string asset = DataDir + "/GameConfig.asset";
            AssetDatabase.CreateAsset(cfg, AssetDatabase.GenerateUniqueAssetPath(asset));
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Selection.activeObject = cfg;
            Debug.Log($"[VisualNovel] Built GameConfig with {cfg.roster.Count} roster entries at {asset}. " +
                      "Bootstrap의 Game Config 칸에 끌어다 넣으세요.");
        }

        static List<T> LoadAll<T>(string dir) where T : UnityEngine.Object
        {
            var result = new List<T>();
            if (!AssetDatabase.IsValidFolder(dir)) return result;
            foreach (var g in AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { dir }))
            {
                var a = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(g));
                if (a != null) result.Add(a);
            }
            result.Sort((a, b) => string.CompareOrdinal(AssetDatabase.GetAssetPath(a), AssetDatabase.GetAssetPath(b)));
            return result;
        }

        static DialogueScript Script(string charId, string freeDirective, params string[] lines)
        {
            var s = ScriptableObject.CreateInstance<DialogueScript>();
            s.characterId = charId;
            s.freeChatDirective = freeDirective;
            foreach (var l in lines)
                s.nodes.Add(new DialogueNode { kind = DialogueNode.NodeKind.Line, text = l });
            return s;
        }

        // First-encounter intros (Day 1 / Night, each at their location), matched to persona.
        static List<DialogueScript> BuildScripts() => new()
        {
            Script("C01_SOFIA",
                "의무실. Day1 밤. 플레이어가 막 들어와 첫 대화를 나눈다. 소피아는 경계하면서도 살아있는 사람을 반긴다.",
                "[소독약 냄새가 진동하는 어둠 속, 그녀가 손목시계를 귀에 댄 채 천천히 고개를 든다.] \"...누구야. 거기 가만히 서 있지 말고... 손은, 손은 깨끗해? 여긴 멸균 구역이야.\"",
                "[당신의 손목을 흘끗 보더니 직업적으로 맥을 짚으려다, 제 손을 도로 거둔다.] \"맥박은... 안정적이네. 다행이야. 멀쩡히 살아있는 사람은 오랜만이라.\""),

            Script("C02_ELENA",
                "중앙 온실. Day1 밤. 엘레나는 인간을 경멸하며 거리를 둔다. 플레이어의 의도를 의심한다.",
                "[돋보기 너머로 뒤틀린 덩굴의 맥동을 기록하던 그녀가, 고개도 들지 않은 채 입을 연다.] \"발소리가 거칠군요. ...인간이네요. 실망스럽게도.\"",
                "[수첩을 탁 덮으며 비로소 회색 눈을 든다.] \"뭘 원하죠? 미리 말해두는데, 난 사람을 믿지 않아요. 배신하지 않는 건 자연뿐이니까.\""),

            Script("C03_LIAM",
                "엔진룸. Day1 밤. 리암은 침입자를 사보타주범으로 의심하며 위협적으로 군다.",
                "[불꽃이 튀는 엔진 사이에서, 거구의 노인이 스패너를 움켜쥔 채 휙 돌아본다.] \"어이! 거기 서. 내 엔진에 한 발짝만 더 들이밀어 봐, 어?\"",
                "[기름때 묻은 손으로 은색 라이터를 거칠게 만지작거린다.] \"누가 보냈어? ...됐고. 사고 칠 거면 지금 꺼져. 여긴 한 번 터지면 다 죽으니까.\""),

            Script("C04_MIA",
                "관측소. Day1 밤. 미아는 활발하게 먼저 다가가 자기 지도를 자랑하고 인정받고 싶어 한다.",
                "[벽 한 면을 덮은 지도에 정신없이 선을 긋던 작은 체구가 홱 돌아본다.] \"앗, 사람이다! 봤어요 봤어? 내가 이 안개 속 지형을 거의 다 그렸다구요!\"",
                "[당신을 위아래로 훑더니 보라색 눈을 반짝인다.] \"혹시... 길 잃었어요? 걱정 마요, 내가 있잖아요. 방향은 내 전문이니까!\""),

            Script("C05_KAI",
                "불탄 기숙사. Day1 밤. 카이는 정중하지만 회의적이며 플레이어의 선의를 시험한다.",
                "[무너진 잔해를 도끼로 치우던 근육질의 사내가, 한 손을 들어 당신을 멈춰 세운다.] \"거기까지. 발밑이 불안정합니다, 민간인. 다칩니다.\"",
                "[그을음 묻은 얼굴로 당신을 차분히, 그러나 빈틈없이 관찰한다.] \"이런 곳까지 무사히 오셨군요. 다행입니다. ...다만, 당신을 믿어도 될지는 아직 모르겠군요.\""),

            Script("C06_AVA",
                "저택 연회장. Day1 밤. 에이바는 초월적이고 정중한 주최자로서 플레이어를 관찰하며 의식을 진행한다.",
                "[촛불 그림자 속, 검은 레이스 드레스의 그녀가 미동도 없이 당신을 응시한다.] \"초대에 응해주셔서 감사합니다. 당신의 영혼이 이 섬의 안개와 섞이는 향이... 참으로 흥미롭군요.\"",
                "[은제 종을 손끝으로 매만지며 입꼬리만 희미하게 올린다.] \"규칙은 이미 말씀드렸지요. 인간은 단 하나, 나머지는 굶주린 거울들. 자, 누구의 맥박이 진짜인지... 찾아보시겠어요?\"")
        };

        static void EnsureDir(string path)
        {
            if (!AssetDatabase.IsValidFolder(path))
            {
                string parent = Path.GetDirectoryName(path).Replace('\\', '/');
                string leaf = Path.GetFileName(path);
                if (!AssetDatabase.IsValidFolder(parent)) EnsureDir(parent);
                AssetDatabase.CreateFolder(parent, leaf);
            }
        }

        // ---------------------------------------------------------------- data

        static CharacterProfile New(string id, string display) =>
            BaseProfile(ScriptableObject.CreateInstance<CharacterProfile>(), id, display);

        static CharacterProfile BaseProfile(CharacterProfile p, string id, string display)
        {
            p.characterId = id;
            p.displayName = display;
            return p;
        }

        static List<string> L(params string[] s) => new List<string>(s);

        static CharacterProfile.SituationLine Line(string situation, string line) =>
            new() { situation = situation, line = line };

        static List<CharacterProfile> BuildAll()
        {
            var list = new List<CharacterProfile>();

            // ---- C01 SOFIA ----
            var sofia = New("C01_SOFIA", "소피아");
            sofia.startTrust = 35;
            sofia.locationName = "의무실 (Infirmary)";
            sofia.repairGimmick = "화학 용제를 혼합해 고착된 엔진 밸브를 녹인다.";
            sofia.pastClueObject = "수혈팩 (Infusion Bag)";
            sofia.identity = new CharacterProfile.Identity {
                koreanName = "소피아 마르티네즈 (Sofia Martinez)", ageGender = "26F",
                occupation = "전직 ER 수간호사 (멕시코 UNAM)",
                physical = "162cm/49kg. 복숭아빛 피부, 주근깨, 초록 눈, 초록 포니테일, 간호사복",
                features = "팔뚝의 주사자국, 라벤더 향수와 소독약 냄새, 유리 주사기, 저혈당 증세, 낡은 손목시계",
                birth = "8월 12일" };
            sofia.persona = new CharacterProfile.Persona {
                core = "Calm & Fragile.",
                dynamicSpeech = "유약할 땐 힘없는 반말, 패닉 땐 강박적 존댓말",
                gap = "결벽증적 소독 집착. 극한의 공포 시 주저앉아 시계 초침만 세며 현실 도피.",
                complex = "살려야 한다는 책임감과 피 공포증 사이의 괴리. 쓸모 있는 존재로 인정받고 싶어 함.",
                keywords = L("피냄새_공포", "결벽증", "저혈당_발작", "약물의존") };
            sofia.trauma = new CharacterProfile.Trauma {
                title = "골든아워의 실패", triggerObject = "수혈팩",
                fragmentedTruth = "동시에 출혈하는 두 응급환자 중 하나를 못 골라 망설였고, 골든아워를 놓쳐 둘 다 죽었다. 간호사의 탈을 쓴 처형자라는 죄책감을 숨기고 있다." };
            sofia.emotion = new CharacterProfile.Emotion {
                palette = L("Clinical_Coldness", "Hemorrhage_Panic", "Compulsive_Guilt", "Fragile_Relief"),
                };
            sofia.dialogueExamples = new List<CharacterProfile.SituationLine> {
                Line("idle_normal", "맥박... 아직 뛰네. 다행이다. 나랑 같이 있어줘. 혼자 있으면 내 심장 소리가 너무 크게 들려서 싫어."),
                Line("trust_reliant", "너라면 안심이야. 조금만 더... 가까이 와도 돼. 이대로 조금만 있자."),
                Line("distrust_boundary", "당신 호흡... 규칙적이지 않아. 거짓말할 때의 빈맥이야. 저리 가, 믿을 수 없어.") };
            list.Add(sofia);

            // ---- C02 ELENA ----
            var elena = New("C02_ELENA", "엘레나");
            elena.startTrust = 25;
            elena.locationName = "중앙 온실 (Greenhouse)";
            elena.repairGimmick = "폴리머 식물 수액을 추출해 선체 균열을 보강한다.";
            elena.pastClueObject = "핀셋 (Tweezers)";
            elena.identity = new CharacterProfile.Identity {
                koreanName = "엘레나 볼코바 (Elena Volkova)", ageGender = "32F",
                occupation = "생태관리연구원",
                physical = "171cm/57kg. 은발 묶음머리, 회색 눈, 흰 드레스+가죽 베스트",
                features = "손톱 밑 마른 흙, 포르말린 향, 채집 핀셋, 기록 수첩, 은제 돋보기",
                birth = "1월 19일" };
            elena.persona = new CharacterProfile.Persona {
                core = "Rational Distrust. 인간 불신론자.",
                dynamicSpeech = "까탈스러운 극존칭. 인간 감정을 비하하고 자연의 순리만 신뢰.",
                gap = "인간의 진심 어린 호의를 마주할 때의 인지 부조화.",
                complex = "배신당하는 것이 두려워 거리를 두고 자연으로 도피.",
                keywords = L("인간_불신", "순리의_안식", "우아한_서늘함", "보존_강박") };
            elena.trauma = new CharacterProfile.Trauma {
                title = "학계의 배신과 살인", triggerObject = "핀셋",
                fragmentedTruth = "교수가 연구를 훔치고 입막음하려 죽이려 했다. 생존을 위한 몸싸움 끝에 교수를 죽였고, 이 살인을 '자연의 순리'라는 냉정함으로 합리화하며 억눌렀다." };
            elena.emotion = new CharacterProfile.Emotion {
                palette = L("Intellectual_Arrogance", "Misanthropic_Disgust", "Suppressed_Malice", "Scientific_Curiosity"),
                };
            elena.dialogueExamples = new List<CharacterProfile.SituationLine> {
                Line("idle_normal", "사람은 어차피 배신할 뿐이니깐, 당신도 똑같겠죠. 애초에 안 다가오면 좋겠어요."),
                Line("trust_reliant", "어차피 배신할 거지만, 배신당할 거라면 당신이라면 괜찮을 수도 있겠네요. 당신이라면..."),
                Line("distrust_boundary", "나한테 오지 말라고 했어요. 한 번만 더 다가오면 가만히 안 있을 거예요.") };
            list.Add(elena);

            // ---- C03 LIAM ----
            var liam = New("C03_LIAM", "리암");
            liam.startTrust = 20;
            liam.locationName = "녹슨 부두 & 엔진룸 (Dock)";
            liam.repairGimmick = "연료 필터 교체와 정밀 기계 정비.";
            liam.pastClueObject = "지포 라이터 (Zippo Lighter)";
            liam.identity = new CharacterProfile.Identity {
                koreanName = "리암 오코너 (Liam O'Connor)", ageGender = "75M",
                occupation = "선박관리사 (엔진 정비 전문가)",
                physical = "184cm/89kg. 거친 턱수염, 눈가 흉터, 청바지+흰 티, 흰머리 거구 노인",
                features = "기름때 묻은 손, 은색 회중 라이터, 대형 스패너, 디젤 냄새",
                birth = "11월 2일" };
            liam.persona = new CharacterProfile.Persona {
                core = "Suspicious & Mechanical. 안전사고 혐오.",
                dynamicSpeech = "거친 반말과 욕설. 의도를 의심하며 위협적으로 발화.",
                gap = "죽은 동료의 라이터에 대한 집착과 그 앞에서만 약해지는 모습.",
                complex = "안전사고에 대한 트라우마.",
                keywords = L("실수_트라우마", "폭력적_방어", "엔진룸_안도", "결함_혐오") };
            liam.trauma = new CharacterProfile.Trauma {
                title = "효율의 과실", triggerObject = "지포 라이터",
                fragmentedTruth = "마감을 맞추려 치명적 안전수칙을 무시했고, 엔진 폭발로 유일한 친구가 죽었다. 라이터는 사람보다 효율을 택한 죄책감의 화신이다." };
            liam.emotion = new CharacterProfile.Emotion {
                palette = L("Engine_Obsession", "Explosive_Rage", "Negligence_Dread", "Rough_Camaraderie"),
                };
            liam.dialogueExamples = new List<CharacterProfile.SituationLine> {
                Line("idle_normal", "뒤에서 부스럭거리지 마! 당신 대가리도 이 밸브처럼 조여버리기 전에."),
                Line("trust_reliant", "하핫! 지금 나를 못 믿는 거야? 걱정말고 젊은이는 뒤에서 쉬고 있어!"),
                Line("distrust_boundary", "누가 당신을 보냈어? 입 닥치고 꺼져. 네놈 골통을 부수기 전에.") };
            list.Add(liam);

            // ---- C04 MIA ----
            var mia = New("C04_MIA", "미아");
            mia.startTrust = 45;
            mia.locationName = "해안 관측소 (Observatory)";
            mia.repairGimmick = "나침반 정렬을 위한 전자기 주파수 조정.";
            mia.pastClueObject = "양피지 지도 (Parchment Map)";
            mia.identity = new CharacterProfile.Identity {
                koreanName = "미아 첸 (Mia Chen)", ageGender = "23F",
                occupation = "지도제작자 (공간 측량사)",
                physical = "148cm/38kg. 아주 작고 아담한 체구, 보라 눈, 보라 단발",
                features = "몸집만한 도면 케이스, 제도용 펜, 주머니 속 사탕, 고장 난 나침반, 잉크 얼룩",
                birth = "4월 19일" };
            mia.persona = new CharacterProfile.Persona {
                core = "Bright & Sociable. 친밀도 높고 공유를 좋아함.",
                dynamicSpeech = "에너지 넘치는 말투. 반말과 존댓말을 섞고 먼저 다가감.",
                gap = "방위를 잃거나 지도가 뒤틀릴 때의 급격한 패닉과 유저 의존.",
                complex = "체구로 인한 무시를 경계. 전문 지도제작자로 인정받길 열망.",
                keywords = L("활발함", "공유_중독", "방위_집착", "잉크_사탕_향") };
            mia.trauma = new CharacterProfile.Trauma {
                title = "빌려온 집착", triggerObject = "양피지 지도",
                fragmentedTruth = "섬에 오기 전, 지도 없는 여행 실패로 친구가 자신을 찾다 죽었다. 그 충격으로 기억상실, 죽은 친구의 지도 집착을 생존 페르소나로 삼았다." };
            mia.emotion = new CharacterProfile.Emotion {
                palette = L("Manic_Hyperactivity", "Orientation_Lost_Fear", "Validation_Hunger", "Borrowed_Grief"),
                };
            mia.dialogueExamples = new List<CharacterProfile.SituationLine> {
                Line("idle_normal", "앗, 거기 있었어요? 이것 봐요! 방금 이 근처 지도를 새로 그렸는데 멋지죠? 이 선이 우리가 걸어온 길이에요!"),
                Line("trust_reliant", "히히, 당신이랑 있으면 방향을 잘 찾는 기분이에요. 이거 제일 아끼는 사탕인데... 같이 먹을래요?"),
                Line("distrust_boundary", "음... 왜 제 눈을 피하죠? 거짓말하고 있죠? 제대로 대답 안 하면 길을 잃게 만들지도 몰라요!") };
            list.Add(mia);

            // ---- C05 KAI ----
            var kai = New("C05_KAI", "카이");
            kai.startTrust = 40;
            kai.locationName = "불탄 기숙사 (Dormitory)";
            kai.repairGimmick = "비상 발전기를 가동해 점화플러그를 가열.";
            kai.pastClueObject = "단체 사진 (Group Photograph)";
            kai.identity = new CharacterProfile.Identity {
                koreanName = "카이 젠슨 (Kai Jensen)", ageGender = "31M",
                occupation = "전직 소방대장 (구조 전문가)",
                physical = "181cm/83kg. 금발, 적안, 압도적 근육질, 화상 흉터",
                features = "휴대용 산소캔, 민트 사탕, 낡은 훈장, 생존키트",
                birth = "12월 24일" };
            kai.persona = new CharacterProfile.Persona {
                core = "Kind & Skeptical. 정중한 회의론자.",
                dynamicSpeech = "다정하고 부드러운 존댓말.",
                gap = "선의가 부른 재앙에 대한 자책과 누군가를 구하는 것에 대한 근원적 공포.",
                complex = "생명 구제와 죄악 사이의 모순. 유저의 선함을 확인받고 싶어 함.",
                keywords = L("선의의_배신", "정중한_명령", "회의감", "화상_환상통") };
            kai.trauma = new CharacterProfile.Trauma {
                title = "방화범의 구원자", triggerObject = "단체 사진",
                fragmentedTruth = "목숨 걸고 화재에서 구한 사람이 불을 지른 연쇄 방화 살인범이었다. 영웅적 신념이 살인자를 지켰다는 배신감에 영혼이 소진됐다." };
            kai.emotion = new CharacterProfile.Emotion {
                palette = L("Heroic_Skepticism", "Burn_Phantom_Pain", "Chilly_Politeness", "Judgemental_Empathy"),
                };
            kai.dialogueExamples = new List<CharacterProfile.SituationLine> {
                Line("idle_normal", "어서 오세요. 여기까지 오느라 고생 많으셨습니다. 발밑을 조심하세요. 바닥이 불안정합니다."),
                Line("trust_reliant", "당신은 확실히, 믿을 만한 것 같군요. 끝까지 함께할 수 있길 바랍니다."),
                Line("distrust_boundary", "친절이 항상 정답은 아닙니다. 당신의 진의를 알기 전까진... 더 가까이 오지 마십시오.") };
            list.Add(kai);

            // ---- C06 AVA (host) ----
            var ava = New("C06_AVA", "에이바");
            ava.startTrust = 50;
            ava.locationName = "저택 연회장 (Manor Banquet Hall)";
            ava.pastClueObject = "";
            ava.identity = new CharacterProfile.Identity {
                koreanName = "에이바 로랑 (Ava Laurent)", ageGender = "Unknown / Female",
                occupation = "섬의 관리자(Caretaker) 및 주최자",
                physical = "174cm. 대칭적 얼굴, 백지 같은 피부, 검은 레이스 드레스",
                features = "미동 없는 시선, 향나무 냄새, 검은 부채, 은제 종, 무색무취의 한기",
                birth = "알 수 없음" };
            ava.persona = new CharacterProfile.Persona {
                core = "Eerie & Polite. 초월적 관찰자.",
                dynamicSpeech = "정제된 극존칭. 미동 없는 응시 뒤 기묘한 비유와 미스테리한 발화.",
                gap = "인간의 고통을 예술로 여기는 잔혹함과 시스템적 오류(기계음) 노출.",
                complex = "감정을 이해하려 하지만 결국 파괴로 귀결되는 존재론적 결함.",
                keywords = L("미스테리_주최자", "초월적_정중함", "영겁의_고독", "미동없는_응시") };
            ava.emotion = new CharacterProfile.Emotion {
                palette = L("Transcendental_Boredom", "Systemic_Malfunction", "Artistic_Cruelty", "Ancient_Solitude"),
                };
            ava.dialogueExamples = new List<CharacterProfile.SituationLine> {
                Line("idle_normal", "초대에 응해주셔서 감사합니다. 당신의 영혼이 이 섬의 공기와 어떻게 섞이는지 지켜보는 것은 영겁과도 같은 즐거움이랍니다."),
                Line("crisis_defense", "오, 가엾은 손님. 공포는 당신의 눈동자를 가장 아름다운 보석으로 만들어주죠.") };
            list.Add(ava);

            return list;
        }
    }
}
