using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace VisualNovel.EditorTools
{
    /// <summary>SCENE3(추격) 점검·셋업용 — 브리지가 씬을 직접 못 여니 메뉴로 연다.</summary>
    public static class Scene3Inspector
    {
        const string ScenePath = "Assets/Scenes/SCENE3.unity";

        /// <summary>던지는 아이템 완성 — 섬광탄/소음폭탄 프리팹 생성 + ItemData 연결 + Player에 ThrowController 배선.
        /// 키 3=섬광탄 4=소음폭탄으로 던지면 IThrowableTarget 가진 괴물(에이바·스웜)이 기절/유인된다.</summary>
        [MenuItem("Tools/Visual Novel/Setup SCENE3 Throwables")]
        public static void SetupThrowables()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Prefabs")) AssetDatabase.CreateFolder("Assets", "Prefabs");
            if (!AssetDatabase.IsValidFolder("Assets/Prefabs/Throwables")) AssetDatabase.CreateFolder("Assets/Prefabs", "Throwables");

            var flash = CreateThrowable("Flashbang", ItemType.Flashbang, 4f);
            var noise = CreateThrowable("NoiseBomb", ItemType.NoiseBomb, 3f);

            int linked = 0;
            if (AssignThrowable("Assets/UI parts/Data/Items/Flashbang_Data.asset", flash)) linked++;
            if (AssignThrowable("Assets/UI parts/Data/Items/NoiseBonb_Data.asset", noise)) linked++;

            int wired = 0;
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                // 던지는 위치 = ThrowPoint(자식) 우선. 루트에 잘못 추가된 중복이 있으면 제거.
                var all = player.GetComponentsInChildren<ThrowController>(true);
                ThrowController tc = null;
                foreach (var t in all) if (t.gameObject != player) { tc = t; break; }   // 자식(ThrowPoint) 것
                if (tc == null && all.Length > 0) tc = all[0];
                if (tc == null) tc = player.AddComponent<ThrowController>();
                var rootDup = player.GetComponent<ThrowController>();
                if (rootDup != null && rootDup != tc) Object.DestroyImmediate(rootDup);   // 루트 중복 정리

                var im = player.GetComponent<ItemManager>();
                if (im != null) { im.throwController = tc; EditorUtility.SetDirty(im); wired++; }
                EditorUtility.SetDirty(player);
            }

            AssetDatabase.SaveAssets();
            var sc = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(sc); EditorSceneManager.SaveScene(sc);
            Debug.Log($"[Throwables] 프리팹2개 생성, ItemData연결 {linked}/2, ThrowController배선 {wired} (Player {(player != null ? "찾음" : "없음")}).");
        }

        /// <summary>소비템 슬롯에 키 번호 배지(1~4)를 덧붙인다 — 프레임 그림이 5~8로 돼있어서 위에 올바른 번호를 얹는다.
        /// 매핑: Adranaline=1, Medical kit=2, FlashBang=3, Noisebomb=4 (ItemManager 키와 일치).</summary>
        [MenuItem("Tools/Visual Novel/Setup SCENE3 Item Numbers")]
        public static void SetupItemNumbers()
        {
            var map = new (string path, string num)[]
            {
                ("Canvas/SkillItemUI/UseItemUI/Adranaline", "1"),
                ("Canvas/SkillItemUI/UseItemUI/Medical kit", "2"),
                ("Canvas/SkillItemUI/UseItemUI/FlashBang", "3"),
                ("Canvas/SkillItemUI/UseItemUI/Noisebomb", "4"),
            };
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
            int n = 0;
            foreach (var (path, num) in map)
            {
                var slot = FindIncludingInactive(path);
                if (slot == null) { Debug.LogWarning($"[ItemNum] {path} 없음"); continue; }
                var old = slot.transform.Find("KeyNum");
                if (old != null) Object.DestroyImmediate(old.gameObject);

                var badge = new GameObject("KeyNum", typeof(RectTransform));
                badge.transform.SetParent(slot.transform, false);
                var bimg = badge.AddComponent<Image>();
                bimg.color = new Color(0.06f, 0.06f, 0.09f, 0.92f);
                var brt = badge.GetComponent<RectTransform>();
                brt.sizeDelta = new Vector2(17, 17);
                brt.anchorMin = brt.anchorMax = new Vector2(0f, 1f);   // 슬롯 좌상단
                brt.pivot = new Vector2(0.5f, 0.5f);
                brt.anchoredPosition = new Vector2(-1f, 1f);

                var tgo = new GameObject("T", typeof(RectTransform));
                tgo.transform.SetParent(badge.transform, false);
                var t = tgo.AddComponent<UnityEngine.UI.Text>();
                t.font = font; t.text = num; t.fontSize = 12; t.fontStyle = FontStyle.Bold;
                t.alignment = TextAnchor.MiddleCenter; t.color = new Color(1f, 0.95f, 0.4f);
                var trt = t.rectTransform;
                trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
                EditorUtility.SetDirty(slot); n++;
            }
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Debug.Log($"[ItemNum] 슬롯 {n}개에 번호 배지(1~4) 부착.");
        }

        /// <summary>소비템 프레임을 5~8(초록) → 1~4(파랑) 스프라이트로 교체 + 임시 번호배지 제거 + 위치 위로/컴팩트.
        /// '아이템 창.png'은 멀티 스프라이트(_0=1234파랑, _1=5678초록). UseItemUI가 _1 쓰던 걸 _0로 바꾼다.</summary>
        [MenuItem("Tools/Visual Novel/Setup SCENE3 Item Frame 1-4")]
        public static void SetItemFrame14()
        {
            const string texPath = "Assets/UI parts/Image/MainSceneUI/아이템 창.png";
            Sprite blue = null, green = null;
            foreach (var a in AssetDatabase.LoadAllAssetsAtPath(texPath))
            {
                if (!(a is Sprite s)) continue;
                if (s.name.EndsWith("_0")) blue = s;
                else if (s.name.EndsWith("_1")) green = s;
            }
            var ui = FindIncludingInactive("Canvas/SkillItemUI/UseItemUI");
            if (ui == null) { Debug.LogWarning("[ItemFrame] UseItemUI 없음"); return; }
            var img = ui.GetComponent<UnityEngine.UI.Image>();
            if (blue != null && img != null) { img.sprite = blue; EditorUtility.SetDirty(img); }
            else Debug.LogWarning($"[ItemFrame] 1~4 스프라이트(_0) 못 찾음 (blue={(blue!=null)}, green={(green!=null)})");

            // 임시 번호 배지 제거(이제 프레임에 1~4 박혀있음).
            foreach (Transform slot in ui.transform)
            {
                var kn = slot.Find("KeyNum");
                if (kn != null) Object.DestroyImmediate(kn.gameObject);
            }

            // 위치: 최상단 좌측(파트너 옆), 살짝 컴팩트하게.
            var rt = ui.GetComponent<RectTransform>();
            rt.localScale = new Vector3(1.45f, 1.45f, 1.45f);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(295f, -4f);
            EditorUtility.SetDirty(ui);

            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Debug.Log($"[ItemFrame] 프레임 1~4(_0)로 교체 {(blue!=null?"OK":"실패")}, 배지 제거, 좌상단 배치.");
        }

        static GameObject CreateThrowable(string name, ItemType type, float duration)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.localScale = Vector3.one * 0.4f;
            var rb = go.AddComponent<Rigidbody>(); rb.mass = 0.6f; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var te = go.AddComponent<ThrowableExplosive>();
            var so = new SerializedObject(te);
            so.FindProperty("explosiveType").enumValueIndex = (int)type;   // ItemType 0부터 순차라 index=값
            so.FindProperty("effectRadius").floatValue = 10f;
            so.FindProperty("effectDuration").floatValue = duration;
            so.FindProperty("destroyDelay").floatValue = 8f;
            so.ApplyModifiedProperties();

            string path = "Assets/Prefabs/Throwables/" + name + ".prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        static bool AssignThrowable(string itemDataPath, GameObject prefab)
        {
            var data = AssetDatabase.LoadAssetAtPath<ItemData>(itemDataPath);
            if (data == null) { Debug.LogWarning($"[Throwables] ItemData 없음: {itemDataPath}"); return false; }
            data.throwablePrefab = prefab;
            EditorUtility.SetDirty(data);
            return true;
        }

        /// <summary>열려있는 SCENE3의 EndingManager.escapeVideo에 임시영상(VideoClip)을 자동 배정+저장.
        /// 탈출 엔딩이 자막 뒤 임시영상을 재생하게 한다(팀원 기대 동작).</summary>
        [MenuItem("Tools/Visual Novel/Setup SCENE3 Endings")]
        public static void SetupScene3Endings()
        {
            var em = Object.FindObjectOfType<EndingManager>();
            if (em == null) { Debug.LogWarning("[Setup SCENE3 Endings] EndingManager 없음 — SCENE3를 먼저 여세요."); return; }

            UnityEngine.Video.VideoClip clip = null;
            foreach (var guid in AssetDatabase.FindAssets("t:VideoClip"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.Contains("임시영상")) { clip = AssetDatabase.LoadAssetAtPath<UnityEngine.Video.VideoClip>(path); break; }
                if (clip == null && path.Contains("AI Video")) clip = AssetDatabase.LoadAssetAtPath<UnityEngine.Video.VideoClip>(path);
            }
            if (clip == null) { Debug.LogWarning("[Setup SCENE3 Endings] 임시영상 VideoClip 못 찾음."); return; }

            em.escapeVideo = clip;
            EditorUtility.SetDirty(em);
            EditorSceneManager.MarkSceneDirty(em.gameObject.scene);
            EditorSceneManager.SaveScene(em.gameObject.scene);
            Debug.Log($"[Setup SCENE3 Endings] escapeVideo = {clip.name} 배정+저장 완료.");
        }

        [MenuItem("Tools/Visual Novel/Open SCENE3 (inspect)")]
        public static void OpenScene3()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        [MenuItem("Tools/Visual Novel/Open SCENE2 (test)")]
        public static void OpenScene2()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene("Assets/Scenes/SCENE2.unity", OpenSceneMode.Single);
        }

        /// <summary>SCENE3 런타임 깨짐 일괄 수정: ①NavMeshSurface 재베이크(데이터 null → 몬스터 공중부양 해결)
        /// ②MinimapCamera 연결(mainCamera·minimapIcon null → 미니맵 멈춤 해결) ③메인 카메라 MainCamera 태그(Camera.main).</summary>
        [MenuItem("Tools/Visual Novel/Fix SCENE3 Runtime")]
        public static void FixScene3Runtime()
        {
            int baked = 0;
            foreach (var surf in Object.FindObjectsOfType<Unity.AI.Navigation.NavMeshSurface>())
            {
                surf.BuildNavMesh();
                EditorUtility.SetDirty(surf);
                baked++;
            }

            var mainCamGo = GameObject.Find("Player Camera");
            var iconGo = GameObject.Find("MinimapIcon");
            var mm = Object.FindObjectOfType<MinimapCamera>();
            if (mm != null)
            {
                if (mainCamGo != null) mm.mainCamera = mainCamGo.transform;
                if (iconGo != null) mm.minimapIcon = iconGo.transform;
                EditorUtility.SetDirty(mm);
            }
            if (mainCamGo != null && !mainCamGo.CompareTag("MainCamera")) mainCamGo.tag = "MainCamera";

            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Fix SCENE3 Runtime] NavMesh 재베이크 {baked}개 · 미니맵 연결(mainCam={mainCamGo!=null}, icon={iconGo!=null}) · 카메라 태그 완료.");
        }

        /// <summary>벙커 LockBox 보상에 Adrenaline ItemData 배정(미니게임 성공 시 아드레날린 + 배부품 전부 지급은 코드가 처리).</summary>
        [MenuItem("Tools/Visual Novel/Setup SCENE3 Bunker (Adrenaline reward)")]
        public static void SetupScene3Bunker()
        {
            var lockbox = Object.FindObjectOfType<LockBox>();
            if (lockbox == null) { Debug.LogWarning("[Bunker] LockBox 없음 — SCENE3를 먼저 여세요."); return; }

            ItemData adrenaline = null;
            foreach (var guid in AssetDatabase.FindAssets("t:ItemData"))
            {
                var data = AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(guid));
                if (data != null && data.itemType == ItemType.Adrenaline) { adrenaline = data; break; }
            }
            if (adrenaline == null) { Debug.LogWarning("[Bunker] Adrenaline ItemData 못 찾음."); return; }

            lockbox.rewardItemData = adrenaline;
            EditorUtility.SetDirty(lockbox);
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Bunker] rewardItemData = {adrenaline.itemName} 배정+저장 완료.");
        }

        /// <summary>HP바를 PlayerHealth에 연결: Image Type=Filled + HealthBarUI 부착·와이어(target=Player, fill=this).
        /// 이게 없으면 피격해도 체력바가 안 줄어든다(HP 3 기준 1/3씩).</summary>
        [MenuItem("Tools/Visual Novel/Setup SCENE3 HP Bar")]
        public static void SetupScene3HpBar()
        {
            var barGo = GameObject.Find("Canvas/HPBarUI/HPBarUI");
            if (barGo == null) { Debug.LogWarning("[HPBar] Canvas/HPBarUI/HPBarUI 없음 — SCENE3를 여세요."); return; }

            // 프레임("HP바")은 안 줄게 Simple로 복구.
            var frame = barGo.GetComponent<Image>();
            if (frame != null) frame.type = Image.Type.Simple;

            // 진짜 빨강 HP = Slider/Fill Area/Fill 이미지. 가로 Filled로 만들어 fillAmount가 빨강을 줄인다.
            var fillGo = GameObject.Find("Canvas/HPBarUI/HPBarUI/Slider/Fill Area/Fill");
            var fillImg = fillGo != null ? fillGo.GetComponent<Image>() : null;
            if (fillImg != null) { fillImg.type = Image.Type.Filled; fillImg.fillMethod = Image.FillMethod.Horizontal; fillImg.fillOrigin = 0; }

            var hb = barGo.GetComponent<HealthBarUI>() ?? barGo.AddComponent<HealthBarUI>();
            var ph = Object.FindObjectOfType<PlayerHealth>();

            var so = new SerializedObject(hb);
            var tp = so.FindProperty("targetPlayerHealth");
            var fi = so.FindProperty("fillImage");
            if (tp != null) tp.objectReferenceValue = ph;
            if (fi != null) fi.objectReferenceValue = fillImg;   // 빨강 Fill에 연결
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(hb);

            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[HPBar] 빨강 Fill 연결 완료 (target={ph!=null}, fill={fillImg!=null}).");
        }

        /// <summary>스웜(잡몹) 프리팹에 추격 AI를 넣는다 — 현재 메시만 있어 스폰돼도 안 쫓아옴.
        /// NavMeshAgent + SwarmMonsterAI 부착 → 선착장 진입 시 스폰된 잡몹들이 플레이어를 추격.</summary>
        [MenuItem("Tools/Visual Novel/Setup SCENE3 Swarm")]
        public static void SetupScene3Swarm()
        {
            string path = null;
            foreach (var guid in AssetDatabase.FindAssets("Base mesh MonsterMutant7 skin1 t:Prefab"))
            { path = AssetDatabase.GUIDToAssetPath(guid); break; }
            if (string.IsNullOrEmpty(path)) { Debug.LogWarning("[Swarm] 스웜 프리팹 못 찾음."); return; }

            var go = PrefabUtility.LoadPrefabContents(path);
            bool changed = false;
            var agent = go.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (agent == null) { agent = go.AddComponent<UnityEngine.AI.NavMeshAgent>(); changed = true; }
            agent.speed = 6.5f; agent.stoppingDistance = 1.5f; agent.radius = 0.4f; agent.height = 2f;
            if (go.GetComponent<SwarmMonsterAI>() == null) { go.AddComponent<SwarmMonsterAI>(); changed = true; }
            // 접촉 피격 부위(작은 트리거) — 닿으면 1뎀.
            var sc = go.GetComponent<SphereCollider>();
            if (sc == null) { sc = go.AddComponent<SphereCollider>(); changed = true; }
            sc.isTrigger = true; sc.radius = 1.2f;
            if (go.GetComponent<ContactDamage>() == null) { go.AddComponent<ContactDamage>(); changed = true; }

            PrefabUtility.SaveAsPrefabAsset(go, path);
            PrefabUtility.UnloadPrefabContents(go);
            Debug.Log($"[Swarm] {System.IO.Path.GetFileName(path)} 에 NavMeshAgent+SwarmMonsterAI+ContactDamage 추가(변경={changed}).");
        }

        /// <summary>① SCENE2를 연 상태에서 — 거기 만든 미니맵 패널을 프리팹으로 추출.</summary>
        [MenuItem("Tools/Visual Novel/Export SCENE2 Minimap Prefab")]
        public static void ExportScene2Minimap()
        {
            var mp = GameObject.Find("UI Manager/MinimapPanel");
            if (mp == null) { Debug.LogWarning("[Minimap] UI Manager/MinimapPanel 없음 — SCENE2를 여세요."); return; }
            const string path = "Assets/LEECHANHEE/MinimapPanel_SCENE2.prefab";
            PrefabUtility.SaveAsPrefabAsset(mp, path);
            Debug.Log($"[Minimap] SCENE2 미니맵 프리팹 추출: {path}");
        }

        /// <summary>② SCENE3를 연 상태에서 — 기존 미니맵 지우고 SCENE2 프리팹으로 교체 + iconHeight=15.</summary>
        [MenuItem("Tools/Visual Novel/Apply SCENE2 Minimap to SCENE3")]
        public static void ApplyScene2Minimap()
        {
            var canvas = GameObject.Find("Canvas");
            if (canvas == null) { Debug.LogWarning("[Minimap] Canvas 없음 — SCENE3를 여세요."); return; }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/LEECHANHEE/MinimapPanel_SCENE2.prefab");
            if (prefab == null) { Debug.LogWarning("[Minimap] 프리팹 없음 — 먼저 Export SCENE2 Minimap Prefab 실행."); return; }

            var old = GameObject.Find("Canvas/MinimapPanel");
            if (old != null) Object.DestroyImmediate(old);

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, canvas.transform);
            inst.name = "MinimapPanel";

            var mc = Object.FindObjectOfType<MinimapCamera>();
            if (mc != null) mc.iconHeight = 15f;   // SCENE2와 동일(아이콘 지형 위로)

            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Minimap] SCENE2 미니맵 적용 + iconHeight=15 완료.");
        }

        /// <summary>ChaseDialogue 프로필 이미지 연결(케릭터_프로필 PNG → Sprite) + DockPathGuide(2차 투명벽·미니맵 마커) 부착.</summary>
        [MenuItem("Tools/Visual Novel/Setup SCENE3 Chase Portraits + PathGuide")]
        public static void SetupScene3ChaseExtras()
        {
            var cd = Object.FindObjectOfType<ChaseDialogue>();
            if (cd == null) { Debug.LogWarning("[Chase] ChaseDialogue 없음 — SCENE3를 여세요."); return; }

            const string dir = "Assets/LEECHANHEE/케릭터_프로필/";
            string[] partnerFiles =
            {
                "카이_소방관_프로필.png", "소피아_간호사_프로필.png", "미아_지도제작자_프로필.png",
                "리암_선박엔지니어_프로필.png", "엘레나_생태연구원_프로필.png",
            };
            cd.partnerPortraits = new Sprite[5];
            int ok = 0;
            for (int i = 0; i < 5; i++) { cd.partnerPortraits[i] = LoadSprite(dir + partnerFiles[i]); if (cd.partnerPortraits[i] != null) ok++; }
            // 에이바 프로필 = SCENE2 각성과 '같은 소스'(C06_AVA의 awakened 상태 스프라이트). 그래야 무조건 일치.
            var avaProf = AssetDatabase.LoadAssetAtPath<VisualNovel.Data.CharacterProfile>(
                "Assets/LEECHANHEE/VisualNovelData/Characters/C06_AVA.asset");
            Sprite avaSprite = avaProf != null ? avaProf.SpriteFor("awakened") : null;
            if (avaSprite == null) avaSprite = LoadSprite(dir + "에이바각성_관리인_프로필.png");   // 폴백
            cd.avaPortrait = avaSprite;
            EditorUtility.SetDirty(cd);

            var guide = cd.GetComponent<DockPathGuide>();
            if (guide == null) guide = cd.gameObject.AddComponent<DockPathGuide>();
            EditorUtility.SetDirty(guide);

            // 깔끔 HUD 부착 — 상단에 파트너 1칸 + 아이템 번호/개수/선택강조. 기존 5칸창·아이템 비주얼은 ChaseHUD가 런타임에 숨김.
            var hud = cd.GetComponent<ChaseHUD>();
            if (hud == null) hud = cd.gameObject.AddComponent<ChaseHUD>();
            EditorUtility.SetDirty(hud);

            // 배 부품(탈출부품) 칸 제거 — 소비템 4칸만 쓴다(부품은 자동지급이라 표시 불필요).
            var esc = FindIncludingInactive("Canvas/SkillItemUI/EscapeIItemUI");
            if (esc != null && esc.activeSelf) { esc.SetActive(false); EditorUtility.SetDirty(esc); }
            // 선택 아이템 표시(ItemUI) + 소비템 4칸(UseItemUI)은 활성 유지.
            var useUI = FindIncludingInactive("Canvas/SkillItemUI/UseItemUI");
            if (useUI != null && !useUI.activeSelf) { useUI.SetActive(true); EditorUtility.SetDirty(useUI); }

            var sc = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(sc); EditorSceneManager.SaveScene(sc);
            Debug.Log($"[Chase] 프로필 {ok}/5 + 에이바 {(cd.avaPortrait != null ? "OK" : "X")}, DockPathGuide + ChaseHUD 부착, 배부품칸 숨김.");
        }

        /// <summary>에이바(C06_AVA)의 awakened 상태 스프라이트를 새 'v2' 이미지로 연결. SCENE2 각성·SCENE3 추격 둘 다 이 한 곳을 읽으므로 동시에 적용된다.</summary>
        [MenuItem("Tools/Visual Novel/Setup Ava Awakened Profile v2")]
        public static void SetAvaAwakenedV2()
        {
            const string imgPath = "Assets/LEECHANHEE/케릭터_프로필/에이바_주최자각성_프로필v2.png";
            var sprite = LoadSprite(imgPath);
            if (sprite == null) { Debug.LogWarning($"[AvaV2] 이미지 못 읽음: {imgPath}"); return; }

            var prof = AssetDatabase.LoadAssetAtPath<VisualNovel.Data.CharacterProfile>(
                "Assets/LEECHANHEE/VisualNovelData/Characters/C06_AVA.asset");
            if (prof == null) { Debug.LogWarning("[AvaV2] C06_AVA 에셋 없음"); return; }

            if (prof.stateSprites == null) prof.stateSprites = new System.Collections.Generic.List<VisualNovel.Data.CharacterProfile.StateSprite>();
            var st = prof.stateSprites.Find(s => s != null && string.Equals(s.state, "awakened", System.StringComparison.OrdinalIgnoreCase));
            if (st == null) { st = new VisualNovel.Data.CharacterProfile.StateSprite { state = "awakened" }; prof.stateSprites.Add(st); }
            st.sprite = sprite;

            // 각성 idle = state "awakened_idle"에만(시네마에서 호출). 기본 standing은 관리인 평소 모습으로(평소 대화 안 깨지게).
            var idle = LoadSprite("Assets/LEECHANHEE/케릭터_인게임/케릭터_기본_투명/에이바각성_관리인_기본.png");
            if (idle != null)
            {
                var si = prof.stateSprites.Find(s => s != null && string.Equals(s.state, "awakened_idle", System.StringComparison.OrdinalIgnoreCase));
                if (si == null) { si = new VisualNovel.Data.CharacterProfile.StateSprite { state = "awakened_idle" }; prof.stateSprites.Add(si); }
                si.sprite = idle;
            }
            // 기본 standing = 관리인 평소(주최자_기본 투명). 아까 각성으로 덮은 거 바로잡음.
            var normalStand = LoadSprite("Assets/LEECHANHEE/케릭터_인게임/케릭터_기본_투명/주최자_기본.png");
            if (normalStand != null) prof.standing = normalStand;

            EditorUtility.SetDirty(prof);
            AssetDatabase.SaveAssets();
            Debug.Log($"[AvaV2] C06_AVA awakened=프로필v2, standing(idle)={(idle != null ? "OK" : "X")} 연결 (SCENE2·SCENE3 공통).");
        }

        /// <summary>밤 처형 새 연출(흑백+상황이미지+'누굴 죽일것인가' 선택지) 부착 — DayNightManager 오브젝트에 NightVoteSequence + BWTransition.</summary>
        [MenuItem("Tools/Visual Novel/Setup Night Vote (BW)")]
        public static void SetupNightVote()
        {
            var dn = Object.FindObjectOfType<DayNightManager>();
            if (dn == null) { Debug.LogWarning("[NightVote] DayNightManager 없음 — SCENE1/2를 여세요."); return; }
            var host = dn.gameObject;
            var seq = host.GetComponent<NightVoteSequence>();
            if (seq == null) seq = host.AddComponent<NightVoteSequence>();
            if (Object.FindObjectOfType<BWTransition>() == null) host.AddComponent<BWTransition>();

            // 관리인(C06_AVA) 평소 프로필·스탠딩 + 플레이어 프로필(GameConfig) 자동 연결.
            var ava = AssetDatabase.LoadAssetAtPath<VisualNovel.Data.CharacterProfile>("Assets/LEECHANHEE/VisualNovelData/Characters/C06_AVA.asset");
            if (ava != null) { seq.managerPortrait = ava.portrait; seq.managerStanding = ava.standing; if (!string.IsNullOrEmpty(ava.displayName)) seq.managerName = ava.displayName; }
            var cfg = AssetDatabase.LoadAssetAtPath<VisualNovel.Data.GameConfig>("Assets/LEECHANHEE/VisualNovelData/GameConfig.asset");
            if (cfg != null) seq.playerPortrait = cfg.playerPortrait;

            // 비어있을 때만 기본 대사 비트 시드(유저가 편집·POV 이미지 추가). 이미 채워져 있으면 안 건드림.
            if (seq.introBeats == null || seq.introBeats.Length == 0)
                seq.introBeats = new[]
                {
                    new NightVoteSequence.Beat { who = NightVoteSequence.Beat.Who.Narration, text = "밤이 깊었다." },
                    new NightVoteSequence.Beat { who = NightVoteSequence.Beat.Who.Manager, text = "오늘 밤도... 한 명을 보내야 합니다." },
                };
            if (seq.outroBeats == null || seq.outroBeats.Length == 0)
                seq.outroBeats = new[]
                {
                    new NightVoteSequence.Beat { who = NightVoteSequence.Beat.Who.Narration, text = "...돌이킬 수 없다." },
                };
            EditorUtility.SetDirty(seq);

            EditorUtility.SetDirty(host);
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Debug.Log($"[NightVote] NightVoteSequence + BWTransition 부착. 관리인={(ava!=null?"OK":"X")}, 플레이어프로필={(cfg!=null?"OK":"X")}. (대사 비트·POV는 인스펙터 introBeats/outroBeats에 채우기)");
        }

        /// <summary>각 인물 CharacterProfile.standing에 투명 스탠딩(케릭터_기본_투명) 연결 — 밤 처형·시네마에서 가운데 idle로 쓰임.</summary>
        [MenuItem("Tools/Visual Novel/Setup Character Standings (idle)")]
        public static void SetupCharacterStandings()
        {
            const string cdir = "Assets/LEECHANHEE/VisualNovelData/Characters/";
            const string sdir = "Assets/LEECHANHEE/케릭터_인게임/케릭터_기본_투명/";
            var map = new (string profile, string standing)[]
            {
                ("C01_SOFIA", "간호사_기본"),
                ("C05_KAI", "소방관_기본"),
                ("C04_MIA", "지도제작자_기본"),
                ("C03_LIAM", "선박엔지니어_기본"),
                ("C02_ELENA", "생태연구원_기본"),
                ("C06_AVA", "주최자_기본"),
            };
            int ok = 0;
            foreach (var (pf, st) in map)
            {
                var prof = AssetDatabase.LoadAssetAtPath<VisualNovel.Data.CharacterProfile>(cdir + pf + ".asset");
                var sprite = LoadSprite(sdir + st + ".png");
                if (prof == null) { Debug.LogWarning($"[Standing] 프로필 없음: {pf}"); continue; }
                if (sprite == null) { Debug.LogWarning($"[Standing] 스탠딩 없음: {st}"); continue; }
                prof.standing = sprite; EditorUtility.SetDirty(prof); ok++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Standing] 인물 스탠딩 연결 {ok}/{map.Length} (가운데 idle 용).");
        }

        /// <summary>SCENE3 추격 튜닝 — ①에이바/쫄병 속도 5(유저 6) ②선착장 트리거를 저택~선착장 중간부터 1.5배 넓게 ③스폰포인트 고루 분산.</summary>
        [MenuItem("Tools/Visual Novel/Tune SCENE3 Chase (speed-dock-spawn)")]
        public static void TuneScene3Chase()
        {
            // ── 1) 에이바(NPC/HM) ~5 u/s. 실제 이동은 JerkyChase(홉)가 지배(chaseSpeed 무력) → hop으로 환산. ──
            var hm = GameObject.Find("NPC/HM");
            if (hm != null)
            {
                var jc = hm.GetComponent<JerkyChase>();
                if (jc != null) { jc.hopDistance = 2.5f; jc.hopInterval = 0.5f; EditorUtility.SetDirty(jc); }   // 2.5/0.5 = 5 u/s
                var esc = hm.GetComponent<EscapingMonsterAI>();
                if (esc != null) { esc.chaseSpeed = 5f; esc.swarmSpeed = 5f; EditorUtility.SetDirty(esc); }     // JerkyChase 제거 시 폴백용
            }
            else Debug.LogWarning("[ChaseTune] NPC/HM 없음");

            // ── 2) 쫄병 SwarmMonsterAI.chaseSpeed = 5 (프리팹 + 씬 인스턴스) ──
            int swarm = 0;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/UI parts/MonsterMutant 7/Prefab/Base mesh MonsterMutant7 skin1.prefab");
            if (prefab != null)
            {
                var s = prefab.GetComponent<SwarmMonsterAI>();
                if (s != null) { s.chaseSpeed = 5f; EditorUtility.SetDirty(s); PrefabUtility.SavePrefabAsset(prefab); swarm++; }
            }
            foreach (var s in Object.FindObjectsOfType<SwarmMonsterAI>(true)) { s.chaseSpeed = 5f; EditorUtility.SetDirty(s); swarm++; }

            // ── 3·4) 선착장 박스 트리거 + 스폰포인트 ──
            var climax = GameObject.Find("climax");
            var basement = GameObject.Find("Capsule");   // 지하실 금고 = 추격 시작점(저택)
            if (climax != null)
            {
                var box = climax.GetComponent<BoxCollider>();
                Vector3 dockC = box != null ? climax.transform.TransformPoint(box.center) : climax.transform.position;  // 박스 월드중심 ≈ 선착장

                // 3) 트리거를 저택~선착장 '중간'부터 선착장 너머까지 덮게 + 폭 1.5배 → 페이즈2가 절반거리에서 시작.
                if (box != null)
                {
                    Vector3 mansion = basement != null ? basement.transform.position : new Vector3(269.33f, dockC.y, 251.36f);
                    Vector3 mid = (mansion + dockC) * 0.5f;
                    Vector3 dir = (dockC - mid); Vector3 farPt = dockC + dir.normalized * 50f;   // 선착장 너머 여유
                    Vector3 newCenterW = (mid + farPt) * 0.5f;
                    float sizeX = Mathf.Max(Mathf.Abs(farPt.x - mid.x), box.size.x);
                    float sizeZ = Mathf.Max(Mathf.Abs(farPt.z - mid.z), box.size.z * 1.5f);   // 짧은 축은 1.5배 보장
                    box.center = climax.transform.InverseTransformPoint(newCenterW);
                    box.size = new Vector3(sizeX, box.size.y, sizeZ);
                    EditorUtility.SetDirty(climax);
                    Debug.Log($"[ChaseTune] 선착장 트리거: 중간({mid.x:F0},{mid.z:F0})부터, size=({sizeX:F0},{box.size.y:F0},{sizeZ:F0})");
                }

                // 4) 스폰포인트(climax 자식) — 선착장 둘레 넓은 링으로 고루 분산.
                var pts = new System.Collections.Generic.List<Transform>();
                foreach (Transform c in climax.transform) if (c.name.ToLower().Contains("spawn")) pts.Add(c);
                for (int i = 0; i < pts.Count; i++)
                {
                    float ang = (360f / Mathf.Max(1, pts.Count)) * i;
                    float rad = 24f + (i % 3) * 11f;   // 24/35/46 변주 → 고르게 + 넓게
                    Vector3 p = dockC + new Vector3(Mathf.Cos(ang * Mathf.Deg2Rad) * rad, 0f, Mathf.Sin(ang * Mathf.Deg2Rad) * rad);
                    p.y = pts[i].position.y;   // 기존 높이 유지
                    if (UnityEngine.AI.NavMesh.SamplePosition(p, out var hit, 30f, UnityEngine.AI.NavMesh.AllAreas)) p = hit.position;
                    pts[i].position = p;
                    EditorUtility.SetDirty(pts[i]);
                }
                Debug.Log($"[ChaseTune] 스폰포인트 {pts.Count}개 분산(선착장 둘레 반경 24~46).");
            }
            else Debug.LogWarning("[ChaseTune] climax 없음");

            UnityEditor.SceneManagement.EditorSceneManager.MarkAllScenesDirty();
            AssetDatabase.SaveAssets();
            Debug.Log($"[ChaseTune] 완료 — 에이바 5u/s, 쫄병 {swarm}개 속도5, 선착장 트리거 중간거리+1.5배, 스폰 분산. (씬 저장 필요)");
        }

        /// <summary>TutorialManager.slides가 비어있으면 기본 조작설명 슬라이드 시드(이미지는 유저가 인스펙터에서 넣기). 이미 있으면 안 건드림.</summary>
        [MenuItem("Tools/Visual Novel/Setup SCENE1 Tutorial Slides")]
        public static void SetupTutorialSlides()
        {
            var tm = Object.FindObjectOfType<TutorialManager>();
            if (tm == null) { Debug.LogWarning("[Tutorial] TutorialManager 없음 — SCENE1을 여세요."); return; }
            if (tm.slides != null && tm.slides.Length > 0)
            {
                Debug.Log($"[Tutorial] 슬라이드 이미 {tm.slides.Length}개 — 안 건드림.");
                return;
            }
            string[] texts =
            {
                "WASD로 이동하고, 마우스로 주위를 둘러보세요.",
                "F로 인물에게 말을 걸 수 있습니다. 대화로 '진짜 사람'을 가려내세요.",
                "낮엔 사람들과 대화하고, 밤(N)엔 한 명을 지목해 사라지게 합니다.",
                "나흘 뒤 안개가 걷히면 마지막 판정. 진짜를 찾아 함께 탈출하세요.",
            };
            tm.slides = new TutorialSlide[texts.Length];
            for (int i = 0; i < texts.Length; i++) tm.slides[i] = new TutorialSlide { description = texts[i] };
            EditorUtility.SetDirty(tm);
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Tutorial] 기본 슬라이드 {texts.Length}개 시드(이미지는 인스펙터에서 각 슬라이드 image에 넣기).");
        }

        /// <summary>StartScene 타이틀: 인트로 영상(Intro.mp4)을 VideoPlayer에 연결 + 타이틀 배경을 '영상 시작 이미지'로(타이포는 유지).</summary>
        [MenuItem("Tools/Visual Novel/Setup StartScene Title+Video")]
        public static void SetupStartTitle()
        {
            // 1) 영상 클립 연결 + RenderTexture 파이프라인(VideoPlayer→RT→RawImage)
            var videoGo = FindIncludingInactive("UI Manager/startcanvas/video");
            var clip = AssetDatabase.LoadAssetAtPath<UnityEngine.Video.VideoClip>("Assets/Video/Intro.mp4");
            // RenderTexture 에셋(없으면 생성)
            const string rtPath = "Assets/Video/IntroRT.renderTexture";
            var introRT = AssetDatabase.LoadAssetAtPath<RenderTexture>(rtPath);
            if (introRT == null)
            {
                introRT = new RenderTexture(1920, 1080, 0, RenderTextureFormat.ARGB32) { name = "IntroRT" };
                AssetDatabase.CreateAsset(introRT, rtPath);
                AssetDatabase.SaveAssets();
            }
            if (videoGo != null && clip != null)
            {
                var vp = videoGo.GetComponent<UnityEngine.Video.VideoPlayer>();
                if (vp != null)
                {
                    vp.clip = clip; vp.source = UnityEngine.Video.VideoSource.VideoClip;
                    vp.renderMode = UnityEngine.Video.VideoRenderMode.RenderTexture;
                    vp.targetTexture = introRT;
                    EditorUtility.SetDirty(vp);
                }
            }
            else Debug.LogWarning($"[Title] video={videoGo != null}, Intro.mp4={clip != null}");
            // RawImage가 같은 RT를 표시
            var rawGo = FindIncludingInactive("UI Manager/startcanvas/RawImage");
            if (rawGo != null)
            {
                var raw = rawGo.GetComponent<UnityEngine.UI.RawImage>();
                if (raw != null) { raw.texture = introRT; EditorUtility.SetDirty(raw); }
            }
            else Debug.LogWarning("[Title] RawImage 없음 — 영상 표시 대상 못 찾음.");

            // 2) 타이틀 배경 이미지(타이포 뒤). 영상 시작 이미지 풀스크린.
            var startcanvas = FindIncludingInactive("UI Manager/startcanvas");
            var bgSprite = LoadSprite("Assets/Video/영상 시작 이미지.png");
            if (startcanvas != null && bgSprite != null)
            {
                var bgTr = startcanvas.transform.Find("TitleBackground");
                GameObject bg = bgTr != null ? bgTr.gameObject : null;
                if (bg == null)
                {
                    bg = new GameObject("TitleBackground", typeof(RectTransform));
                    bg.transform.SetParent(startcanvas.transform, false);
                    bg.transform.SetAsFirstSibling();   // 타이포·영상 뒤
                }
                var img = bg.GetComponent<UnityEngine.UI.Image>() ?? bg.AddComponent<UnityEngine.UI.Image>();
                img.sprite = bgSprite; img.preserveAspect = false; img.raycastTarget = false;
                var rt = bg.GetComponent<RectTransform>();
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
                EditorUtility.SetDirty(bg);
            }
            else Debug.LogWarning($"[Title] startcanvas={startcanvas != null}, 영상시작이미지={bgSprite != null}");

            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Title] 영상 클립(Intro.mp4) 연결 + 타이틀 배경(영상 시작 이미지) 적용 완료.");
        }

        static void SeedTutorialSlidesIfEmpty(TutorialManager tm)
        {
            if (tm == null || (tm.slides != null && tm.slides.Length > 0)) return;
            string[] texts =
            {
                "WASD로 이동하고, 마우스로 주위를 둘러보세요.",
                "F로 인물에게 말을 걸 수 있습니다. 대화로 '진짜 사람'을 가려내세요.",
                "낮엔 사람들과 대화하고, 밤(N)엔 한 명을 지목해 사라지게 합니다.",
                "나흘 뒤 안개가 걷히면 마지막 판정. 진짜를 찾아 함께 탈출하세요.",
            };
            tm.slides = new TutorialSlide[texts.Length];
            for (int i = 0; i < texts.Length; i++) tm.slides[i] = new TutorialSlide { description = texts[i] };
            EditorUtility.SetDirty(tm);
        }

        /// <summary>해당 GO 하위의 Graphic raycastTarget 끔(버튼 등 Selectable은 제외). 반환=끈 개수.</summary>
        static int DisableRaycastTargets(GameObject go)
        {
            if (go == null) return 0;
            int c = 0;
            foreach (var g in go.GetComponentsInChildren<UnityEngine.UI.Graphic>(true))
            {
                if (!g.raycastTarget) continue;
                if (g.GetComponent<UnityEngine.UI.Selectable>() != null) continue;  // 버튼 등 상호작용 요소 보존
                g.raycastTarget = false; EditorUtility.SetDirty(g); c++;
            }
            return c;
        }

        /// <summary>상황이미지(POV) 자동 등록: Assets/Asset/상황이미지/ 의 PNG들을 파일명=id로
        /// GameConfig.situationImages에 등록(있으면 갱신). 대본 [CG:id]·ShowImage로 호출됨.
        /// 권장 파일명: 첫만남.png / 처형_{이름}.png / 처형확인_{이름}.png (이름=인물 displayName 또는 characterId).</summary>
        [MenuItem("Tools/Visual Novel/Register Situation Images (POV)")]
        public static void RegisterSituationImages()
        {
            const string dir = "Assets/케릭터_상황이미지";
            if (!AssetDatabase.IsValidFolder(dir))
            {
                Debug.LogWarning($"[POV] 폴더 없음: {dir} — 여기에 상황이미지 넣어줘.");
                return;
            }
            var gc = AssetDatabase.LoadAssetAtPath<VisualNovel.Data.GameConfig>("Assets/LEECHANHEE/VisualNovelData/GameConfig.asset");
            if (gc == null) { Debug.LogWarning("[POV] GameConfig.asset 못 찾음."); return; }

            var files = System.IO.Directory.GetFiles(dir, "*.png", System.IO.SearchOption.AllDirectories);
            int n = 0;
            foreach (var f in files)
            {
                string ap = f.Replace('\\', '/');
                int idx = ap.IndexOf("Assets/");
                if (idx >= 0) ap = ap.Substring(idx);
                var sp = LoadSprite(ap);
                if (sp == null) { Debug.LogWarning($"[POV] 스프라이트 실패: {ap}"); continue; }
                string id = System.IO.Path.GetFileNameWithoutExtension(ap);
                var ex = gc.situationImages.Find(s => s != null && s.id == id);
                if (ex != null) ex.image = sp;
                else gc.situationImages.Add(new VisualNovel.Data.GameConfig.SituationImage { id = id, image = sp });
                n++;
            }
            EditorUtility.SetDirty(gc);
            AssetDatabase.SaveAssets();
            Debug.Log($"[POV] 상황이미지 {n}개 등록(GameConfig.situationImages). id=파일명. 총 {gc.situationImages.Count}개.");
        }

        /// <summary>StartScene에 EndingManager(영속 싱글톤) 추가 + gameConfig 연결 → 어디서든 F11 엔딩 검색 가능.</summary>
        [MenuItem("Tools/Visual Novel/Setup EndingManager (StartScene, F11)")]
        public static void SetupEndingManagerStart()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/StartScene.unity", OpenSceneMode.Single);
            var em = Object.FindObjectOfType<VisualNovel.EndingManager>();
            if (em == null)
            {
                var go = new GameObject("EndingManager");
                em = go.AddComponent<VisualNovel.EndingManager>();
            }
            var gc = AssetDatabase.LoadAssetAtPath<VisualNovel.Data.GameConfig>("Assets/LEECHANHEE/VisualNovelData/GameConfig.asset");
            if (gc != null) em.gameConfig = gc;
            EditorUtility.SetDirty(em);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Ending] StartScene EndingManager 준비(F11 어디서든). gameConfig={gc != null}.");
        }

        /// <summary>SCENE3의 EndingManager.gameConfig를 GameConfig 에셋에 연결(엔딩 대사 POV 조회용).</summary>
        [MenuItem("Tools/Visual Novel/Wire SCENE3 EndingConfig")]
        public static void WireScene3EndingConfig()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/SCENE3.unity", OpenSceneMode.Single);
            var em = Object.FindObjectOfType<VisualNovel.EndingManager>();
            var gc = AssetDatabase.LoadAssetAtPath<VisualNovel.Data.GameConfig>("Assets/LEECHANHEE/VisualNovelData/GameConfig.asset");
            if (em != null && gc != null)
            {
                em.gameConfig = gc; EditorUtility.SetDirty(em);
                EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
                Debug.Log("[Ending] SCENE3 EndingManager.gameConfig 연결 완료.");
            }
            else Debug.LogWarning($"[Ending] EndingManager={em != null}, GameConfig={gc != null} — SCENE3에 EndingManager 있는지 확인.");
            EditorSceneManager.OpenScene("Assets/Scenes/StartScene.unity", OpenSceneMode.Single);
        }

        /// <summary>각 용의자 인트로(첫만남)의 '인물 첫 등장 줄' 노드에 첫만남 POV(eventImage)를 붙인다.
        /// 그 줄이 나올 때 비율유지·상단정렬로 POV가 뜨고, 클릭해 다음 줄 가면 내려간다.
        /// 줄 번호(유저 지정): 소피아4·엘레나4·리암4·미아7·카이5 → 노드인덱스 3·3·3·6·4.</summary>
        [MenuItem("Tools/Visual Novel/Wire First-Meet POVs")]
        public static void WireFirstMeetPovs()
        {
            var gc = AssetDatabase.LoadAssetAtPath<VisualNovel.Data.GameConfig>("Assets/LEECHANHEE/VisualNovelData/GameConfig.asset");
            if (gc == null) { Debug.LogWarning("[POV] GameConfig 없음."); return; }
            var map = new[]
            {
                ("C01_SOFIA_Intro", 3, "간호사_첫만남"),
                ("C02_ELENA_Intro", 3, "생태연구원_첫만남"),
                ("C03_LIAM_Intro",  3, "선박엔지니어_첫만남"),
                ("C04_MIA_Intro",   4, "지도제작자_첫만남"),   // 한 턴 앞(쾅 나레이션=부딪혀 옴)
                ("C05_KAI_Intro",   4, "소방관_첫만남"),
            };
            int ok = 0;
            foreach (var m in map)
            {
                var ds = AssetDatabase.LoadAssetAtPath<VisualNovel.Data.DialogueScript>($"Assets/LEECHANHEE/VisualNovelData/Scripts/{m.Item1}.asset");
                var sp = gc.SituationImageById(m.Item3);
                if (ds == null || ds.nodes == null || m.Item2 >= ds.nodes.Count || sp == null)
                {
                    Debug.LogWarning($"[POV] {m.Item1} idx{m.Item2} '{m.Item3}' 실패 (ds={ds != null}, nodeOK={ds != null && ds.nodes != null && m.Item2 < ds.nodes.Count}, sp={sp != null})");
                    continue;
                }
                foreach (var nd in ds.nodes) if (nd != null) nd.eventImage = null;   // 이전 위치 초기화(이동 대비)
                ds.nodes[m.Item2].eventImage = sp;
                EditorUtility.SetDirty(ds);
                string t = ds.nodes[m.Item2].text ?? "";
                Debug.Log($"[POV] {m.Item1} 노드{m.Item2} \"{(t.Length > 16 ? t.Substring(0, 16) : t)}\" ← {m.Item3}");
                ok++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[POV] 첫만남 POV 연결 {ok}/5 완료.");
        }

        /// <summary>모든 게임 씬(SCENE1/2/3)의 환경광(ambient)을 Flat 채움광으로 올려 실내가 칠흑이 안 되게.
        /// 값이 너무 밝/어두우면 col 수정. (URP: Lighting>Environment>Ambient = Flat + Color)</summary>
        [MenuItem("Tools/Visual Novel/Brighten Scenes (ambient fill)")]
        public static void BrightenScenes()
        {
            var col = new Color(0.32f, 0.34f, 0.40f);   // 차분한 회청 채움광 — 실내 가시성 보장(무드는 유지)
            string[] scenes = { "Assets/Scenes/SCENE1.unity", "Assets/Scenes/SCENE2.unity", "Assets/Scenes/SCENE3.unity" };
            foreach (var s in scenes)
            {
                var scene = EditorSceneManager.OpenScene(s, OpenSceneMode.Single);
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = col;
                RenderSettings.ambientIntensity = 1f;
                EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
                Debug.Log($"[Bright] {s} → ambient Flat {col}");
            }
            EditorSceneManager.OpenScene("Assets/Scenes/StartScene.unity", OpenSceneMode.Single);
        }

        /// <summary>SCENE1을 에이바 허브로: 용의자 NPC 6명 숨기고(보이면 안 됨, K로만 장소이동),
        /// Host=에이바에 NpcInteractable(C06_AVA) 부여 → F로 대화 시 BeginAvaTalk(2번째+ 매크로).</summary>
        [MenuItem("Tools/Visual Novel/Setup SCENE1 (Ava-only hub)")]
        public static void SetupScene1AvaOnly()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/SCENE1.unity", OpenSceneMode.Single);
            string[] suspects = { "ShipEngineer", "Cartographer", "Nurse", "FireFighter", "HM", "Ecologist" };
            int hidden = 0;
            foreach (var nm in suspects)
            {
                var go = FindIncludingInactive("NPC/" + nm);
                if (go != null) { go.SetActive(false); EditorUtility.SetDirty(go); hidden++; }
            }
            var host = FindIncludingInactive("NPC/Host");
            bool hostOk = false;
            if (host != null)
            {
                host.SetActive(true);
                var ni = host.GetComponent<VisualNovel.NpcInteractable>();
                if (ni == null) ni = host.AddComponent<VisualNovel.NpcInteractable>();
                ni.characterId = "C06_AVA";
                EditorUtility.SetDirty(host);
                hostOk = true;
            }
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Debug.Log($"[AvaOnly] 용의자 {hidden}명 숨김. Host=에이바(F대화)={hostOk}.");
            EditorSceneManager.OpenScene("Assets/Scenes/StartScene.unity", OpenSceneMode.Single);
        }

        /// <summary>튜토리얼 클릭을 가로채는 보이지 않는 raycast 차단막 해제(팀원 송승원 제보):
        /// startcanvas/title의 텍스트들 + finalvoterPanel. 버튼은 안 건드림. 클릭이 튜토리얼로 통과되게.</summary>
        [MenuItem("Tools/Visual Novel/Fix Tutorial Raycast Blockers")]
        public static void FixTutorialRaycastBlockers()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/StartScene.unity", OpenSceneMode.Single);
            int n = 0;
            var title = FindIncludingInactive("UI Manager/startcanvas/title");
            // 실제 이름은 finalvotePanel(팀원 메모는 finalvoterPanel 오타) — 둘 다 시도
            var voter = FindIncludingInactive("UI Manager/finalvotePanel");
            if (voter == null) voter = FindIncludingInactive("UI Manager/finalvoterPanel");
            n += DisableRaycastTargets(title);
            n += DisableRaycastTargets(voter);
            var tm = Object.FindObjectOfType<TutorialManager>();
            if (tm != null)
            {
                // ★핵심: 튜토리얼 패널 안의 비-버튼 그래픽(ImageDisplay·텍스트)의 raycast 끔 — 버튼 덮어 클릭 먹는 거 방지
                if (tm.tutorialPanel != null) n += DisableRaycastTargets(tm.tutorialPanel);
                // 팀원이 placeholder로 둔 유니티 로고 제거(슬라이드 이미지 없을 땐 안 보이게)
                if (tm.imageDisplay != null) { tm.imageDisplay.sprite = null; tm.imageDisplay.enabled = false; EditorUtility.SetDirty(tm.imageDisplay); }
                // ★한글 폰트: 기본 LiberationSans는 한글 글리프 없어 □로 나옴 → Pretendard 한글 SDF로 교체
                var krFont = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/Font/Pretendard-Regular SDF.asset");
                if (tm.descriptionText != null && krFont != null) { tm.descriptionText.font = krFont; EditorUtility.SetDirty(tm.descriptionText); }
                Debug.Log($"[TutRaycast] 한글폰트 적용={krFont != null}");
                // 패널은 OpenTutorial 전까지 꺼둠(타이틀 위에 미리 안 뜨게)
                if (tm.tutorialPanel != null) { tm.tutorialPanel.SetActive(false); EditorUtility.SetDirty(tm.tutorialPanel); }
            }
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Debug.Log($"[TutRaycast] raycastTarget 끔 {n}개 (title={title != null}, finalvotePanel={voter != null}). 버튼 보존 + 튜토리얼 패널 시작 시 끔.");
        }

        /// <summary>SCENE1 튜토리얼 슬라이드를 유저가 넣은 PPT 6장으로 교체(Assets/Asset/튜토리얼/튜토리얼 패널/).
        /// 이미지에 글이 박혀있으니 description은 비우고, ImageDisplay는 비율유지+켬, 패널 배경은 어둡게.</summary>
        [MenuItem("Tools/Visual Novel/Setup SCENE1 Tutorial Slides (PPT images)")]
        public static void SetupScene1TutorialImages()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/SCENE1.unity", OpenSceneMode.Single);
            var tm = Object.FindObjectOfType<TutorialManager>();
            if (tm == null) { Debug.LogWarning("[PPTImg] TutorialManager 없음."); return; }
            const string dir = "Assets/Asset/튜토리얼/튜토리얼 패널/";
            string[] files = { "1번째 조작법.png", "2번째 필수 아이템.png", "3번째 투척 아이템.png", "4번째 아이템 줍는법.png", "5번째 대화하는 법.png", "6번째 메모창.png" };
            var list = new System.Collections.Generic.List<TutorialSlide>();
            foreach (var f in files)
            {
                var sp = LoadSprite(dir + f);
                if (sp != null) list.Add(new TutorialSlide { description = "", image = sp });
                else Debug.LogWarning("[PPTImg] 스프라이트 못 만듦: " + dir + f);
            }
            if (list.Count == 0) { Debug.LogWarning("[PPTImg] 이미지 0장 — 경로 확인."); return; }
            tm.slides = list.ToArray();
            EditorUtility.SetDirty(tm);
            // ImageDisplay: 전체화면(크게) + 비율 유지 + 켬. 닫기/넘기기는 키보드(QE/방향키/Esc)+버튼이라 X가 가려도 무관.
            if (tm.imageDisplay != null)
            {
                tm.imageDisplay.enabled = true;
                tm.imageDisplay.preserveAspect = true;
                tm.imageDisplay.raycastTarget = false;
                var rt = tm.imageDisplay.rectTransform;
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
                EditorUtility.SetDirty(tm.imageDisplay);
            }
            // 이미지에 글 있으니 설명 텍스트 비움
            if (tm.descriptionText != null) { tm.descriptionText.text = ""; EditorUtility.SetDirty(tm.descriptionText); }
            // 패널 배경 어둡게(게임화면 안 비치게, PPT 프레임 느낌)
            if (tm.tutorialPanel != null)
            {
                var img = tm.tutorialPanel.GetComponent<UnityEngine.UI.Image>();
                if (img != null) { img.color = new Color(0.05f, 0.06f, 0.09f, 1f); EditorUtility.SetDirty(img); }
            }
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Debug.Log($"[PPTImg] SCENE1 튜토리얼 슬라이드 {list.Count}장 연결(전체 6장 중). 설명 비움, 배경 어둡게.");
            EditorSceneManager.OpenScene("Assets/Scenes/StartScene.unity", OpenSceneMode.Single);
        }

        /// <summary>SCENE1의 더미 F-대화 제거: 팀원 NPCInteraction(F→팀원 DialogueManager 더미 대화)을 모두 비활성.
        /// 진짜 대화는 내 VN 시스템, 진짜 밤은 CharacterSelectUI라 NPCInteraction은 죽은 레거시 → 끔.</summary>
        [MenuItem("Tools/Visual Novel/Remove SCENE1 Dummy Dialogue (F)")]
        public static void RemoveScene1DummyDialogue()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/SCENE1.unity", OpenSceneMode.Single);
            int n = 0;
            foreach (var npc in Resources.FindObjectsOfTypeAll<NPCInteraction>())
            {
                if (npc == null || !npc.gameObject.scene.IsValid()) continue;   // 프리팹 에셋 제외, 씬 인스턴스만
                Object.DestroyImmediate(npc, true);                            // 컴포넌트 자체 삭제
                n++;
            }
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Debug.Log($"[DummyDlg] SCENE1 NPCInteraction {n}개 삭제(더미 F-대화 제거).");
            EditorSceneManager.OpenScene("Assets/Scenes/StartScene.unity", OpenSceneMode.Single);
        }

        /// <summary>SCENE1의 팀원 PPT 튜토리얼(TutorialManager: 이미지+화살표)이 작동하게 수정.
        /// 한글폰트 + 비-버튼 raycast 끔(버튼 안 막히게) + 글상자 넓힘 + 패널 시작 시 끔.
        /// ★슬라이드 이미지는 안 건드림(팀원 콘텐츠 — 유니티 로고는 placeholder니 팀원이 실제 그림으로 교체).</summary>
        [MenuItem("Tools/Visual Novel/Fix SCENE1 Tutorial (PPT)")]
        public static void FixScene1TutorialPPT()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/SCENE1.unity", OpenSceneMode.Single);
            var tm = Object.FindObjectOfType<TutorialManager>();
            if (tm == null) { Debug.LogWarning("[PPT] SCENE1 TutorialManager 없음."); return; }
            SeedTutorialSlidesIfEmpty(tm);   // 팀원 슬라이드 있으면 skip

            int n = 0;
            n += DisableRaycastTargets(FindIncludingInactive("UI Manager/finalvotePanel"));
            // 패널 내부 비-버튼(ImageDisplay·텍스트) raycast 끔 → X·화살표 버튼 클릭이 안 막히게(버튼=Selectable은 보존)
            if (tm.tutorialPanel != null) n += DisableRaycastTargets(tm.tutorialPanel);

            // 한글 폰트 + 글상자 넓힘(가운데, 읽히게). 슬라이드 이미지는 그대로.
            var krFont = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/Font/Pretendard-Regular SDF.asset");
            if (tm.descriptionText != null)
            {
                if (krFont != null) tm.descriptionText.font = krFont;
                tm.descriptionText.fontSize = 44;
                tm.descriptionText.alignment = TMPro.TextAlignmentOptions.Center;
                var rt = tm.descriptionText.rectTransform;
                rt.sizeDelta = new Vector2(1400, 140);
                rt.anchoredPosition = new Vector2(0, 420);   // 상단(이미지 위), X버튼(우상단)과 안 겹침
                EditorUtility.SetDirty(tm.descriptionText);
            }

            // ★패널을 최상단으로(HUD·대화UI=sortingOrder 100 위) + 클릭되게: override canvas 250 + GraphicRaycaster.
            //   안 그러면 UI Manager 안에서 뒤 형제 HUD들이 위에 그려져 튜토리얼을 덮어 안 보임.
            if (tm.tutorialPanel != null)
            {
                var cv = tm.tutorialPanel.GetComponent<Canvas>();
                if (cv == null) cv = tm.tutorialPanel.AddComponent<Canvas>();
                cv.renderMode = RenderMode.ScreenSpaceOverlay;
                cv.overrideSorting = true; cv.sortingOrder = 250;
                if (tm.tutorialPanel.GetComponent<UnityEngine.UI.GraphicRaycaster>() == null)
                    tm.tutorialPanel.AddComponent<UnityEngine.UI.GraphicRaycaster>();
                EditorUtility.SetDirty(tm.tutorialPanel);
            }

            if (tm.tutorialPanel != null) { tm.tutorialPanel.SetActive(false); EditorUtility.SetDirty(tm.tutorialPanel); }
            EditorUtility.SetDirty(tm);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Debug.Log($"[PPT] SCENE1 튜토리얼 수정: 한글폰트={krFont != null}, raycast끔={n}, slides={tm.slides.Length}, 최상단캔버스(250). 슬라이드 이미지는 팀원 것 유지.");

            // SCENE1 닫고 StartScene 열어둠(유저는 처음부터 Play)
            EditorSceneManager.OpenScene("Assets/Scenes/StartScene.unity", OpenSceneMode.Single);
        }

        /// <summary>튜토리얼 게이트를 StartScene(영상 직후·SCENE1 로드 전)에 결정적으로 물린다.
        /// StartScene GameStartManager.tutorialPanel=UI Manager로 연결, SCENE1쪽은 null로 비워 이중 방지.</summary>
        [MenuItem("Tools/Visual Novel/Wire Tutorial Gate (StartScene)")]
        public static void WireTutorialGate()
        {
            // 1) StartScene — 영상 다음 튜토리얼 띄움
            var s1 = EditorSceneManager.OpenScene("Assets/Scenes/StartScene.unity", OpenSceneMode.Single);
            var gsmS = Object.FindObjectOfType<GameStartManager>();
            var tmS = Object.FindObjectOfType<TutorialManager>();
            if (gsmS == null || tmS == null) { Debug.LogWarning($"[TutGate] StartScene gsm={gsmS != null}, tm={tmS != null}"); return; }
            gsmS.tutorialPanel = tmS.gameObject;
            EditorUtility.SetDirty(gsmS);
            SeedTutorialSlidesIfEmpty(tmS);
            // 튜토리얼 패널을 다른 캔버스(영상/타이틀) 위로 + 클릭되게: Canvas override + GraphicRaycaster
            var panel = tmS.tutorialPanel;
            if (panel != null)
            {
                var cv = panel.GetComponent<Canvas>();
                if (cv == null) cv = panel.AddComponent<Canvas>();
                cv.overrideSorting = true; cv.sortingOrder = 500;
                if (panel.GetComponent<UnityEngine.UI.GraphicRaycaster>() == null) panel.AddComponent<UnityEngine.UI.GraphicRaycaster>();
                EditorUtility.SetDirty(panel);
            }
            EditorSceneManager.MarkSceneDirty(s1); EditorSceneManager.SaveScene(s1);
            Debug.Log($"[TutGate] StartScene 연결: tutorialPanel={tmS.gameObject.name}, slides={tmS.slides.Length}.");

            // 2) SCENE1 — InitGameplay 게이트가 또 띄우지 않게 비움(이중 방지)
            var s2 = EditorSceneManager.OpenScene("Assets/Scenes/SCENE1.unity", OpenSceneMode.Single);
            var gsm1 = Object.FindObjectOfType<GameStartManager>();
            if (gsm1 != null) { gsm1.tutorialPanel = null; gsm1.introAvaFlow = null; EditorUtility.SetDirty(gsm1); }
            EditorSceneManager.MarkSceneDirty(s2); EditorSceneManager.SaveScene(s2);
            Debug.Log($"[TutGate] SCENE1 게이트 비움(이중 방지). gsm={gsm1 != null}.");

            // 3) StartScene 다시 열어둠(유저는 항상 처음부터 Play)
            EditorSceneManager.OpenScene("Assets/Scenes/StartScene.unity", OpenSceneMode.Single);
        }

        [MenuItem("Tools/Visual Novel/Open SCENE1 (inspect)")]
        public static void OpenScene1()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene("Assets/Scenes/SCENE1.unity");
        }

        /// <summary>AudioManager 오브젝트 생성(DontDestroyOnLoad) + BGM/SFX 클립 19개 자동 연결. StartScene에서 실행 권장.</summary>
        [MenuItem("Tools/Visual Novel/Setup AudioManager (clips)")]
        public static void SetupAudioManager()
        {
            var existing = Object.FindObjectOfType<AudioManager>();
            var am = existing != null ? existing : new GameObject("AudioManager").AddComponent<AudioManager>();
            const string d = "Assets/Audio/BGM/";

            am.mainBgm = Clip(d + "게임 기본bgm.mp3");
            am.nightBgm = Clip(d + "밤 bgm.mp3");
            am.scene3Bgm = Clip(d + "Scene3 기본BGM.mp3");
            am.monsterAppearBgm = Clip(d + "괴물등장scene3 (1).mp3");
            if (am.charBgm == null || am.charBgm.Length < 6) am.charBgm = new AudioClip[6];
            am.charBgm[0] = Clip(d + "간호사 소피아bgm.mp3");   // C01 소피아
            am.charBgm[1] = Clip(d + "엘레나 연구자BGM.mp3");   // C02 엘레나
            am.charBgm[2] = Clip(d + "Liam엔지니어.mp3");       // C03 리암
            am.charBgm[3] = Clip(d + "미아 지도 제작자.mp3");    // C04 미아
            am.charBgm[4] = Clip(d + "카이.mp3");               // C05 카이
            am.charBgm[5] = Clip(d + "에이바 주최자.mp3");       // C06 에이바
            am.sfxItemPickup = Clip(d + "아이템 획득 효과음.wav");
            am.sfxGulp = Clip(d + "꿀꺽 효과음.wav");
            am.sfxDialogueNext = Clip(d + "대화용 결정, 대화 넘어가기 효과음.wav");
            am.sfxAttack = Clip(d + "공격 효과음.wav");
            am.sfxFlashbang = Clip(d + "섬광탄 효과음.mp3");
            am.sfxFlare = Clip(d + "조명탄 효과음.mp3");
            am.sfxSafeOpen = Clip(d + "scene3금고 열 떄 효과음.wav");
            am.sfxSafeFail = Clip(d + "scene3금고 실패 효과음.wav");
            am.sfxSafeSpin = Clip(d + "금고 돌리는 효과음 (1).mp3");
            EditorUtility.SetDirty(am);

            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Audio] AudioManager 셋업 완료 ({(existing != null ? "기존" : "새로 생성")}). StartScene에 있어야 DontDestroyOnLoad로 전 씬 유지됨.");
        }
        static AudioClip Clip(string p)
        {
            var c = AssetDatabase.LoadAssetAtPath<AudioClip>(p);
            if (c == null) Debug.LogWarning($"[Audio] 클립 못 찾음: {p}");
            return c;
        }

        static Sprite LoadSprite(string path)
        {
            var sp = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sp != null) return sp;
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null && importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.SaveAndReimport();
                sp = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            }
            if (sp == null) Debug.LogWarning($"[Chase] 프로필 못 읽음: {path}");
            return sp;
        }

        /// <summary>SCENE3 조명을 '저녁' 고정 — 낮밤 토글 끄고 Directional 한 개를 적당히 어둑하게, ambient 보정, 지하실 전구 ON.
        /// 너무 어두워 지하실 플레이 불가 문제 해결.</summary>
        [MenuItem("Tools/Visual Novel/Setup SCENE3 Lighting (Dusk)")]
        public static void SetupScene3Lighting()
        {
            // ① 낮밤 시스템 비활성(연속 변화·간섭 차단).
            foreach (var dn in Object.FindObjectsOfType<DayNightManager>()) dn.enabled = false;
            foreach (var dc in Object.FindObjectsOfType<DayAndNightCircle>()) dc.enabled = false;

            // ② Directional Light(태양)을 초저녁 고정. 없으면 만든다.
            Light sun = null;
            foreach (var l in Object.FindObjectsOfType<Light>())
                if (l.type == LightType.Directional) { sun = l; break; }
            if (sun == null)
            {
                var go = new GameObject("Directional Light (Dusk)");
                sun = go.AddComponent<Light>(); sun.type = LightType.Directional;
            }
            sun.gameObject.SetActive(true);
            sun.enabled = true;
            sun.intensity = 0.5f;                                   // 저녁 — 낮 아님, 적당히 어둑(밝다는 피드백 반영 ↓)
            sun.color = new Color(0.95f, 0.72f, 0.55f);            // 노을빛(살짝 더 짙게)
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(12f, -35f, 0f); // 해가 더 낮게(저녁 각도)
            EditorUtility.SetDirty(sun);

            // ③ 전역 ambient를 저녁 수준으로(완전 검정은 방지). Flat 모드 + 짙은 청회색.
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.20f, 0.22f, 0.28f);
            RenderSettings.ambientIntensity = 1.0f;
            RenderSettings.fog = false;

            // ④ 지하실 전구 켜기(미션 플레이 가능하게).
            int bulbs = 0;
            foreach (var l in Object.FindObjectsOfType<Light>(true))
                if (l.transform.root.name.Contains("Sites") || l.name.ToLower().Contains("bulb"))
                { l.gameObject.SetActive(true); l.enabled = true; l.intensity = Mathf.Max(l.intensity, 1.2f); bulbs++; }

            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Lighting] 초저녁 고정 — Directional 0.75/노을빛, ambient 보정, 지하실 전구 {bulbs}개 ON, 낮밤매니저 OFF.");
        }

        /// <summary>SCENE3 HUD 재배치: 파트너스킬=좌상단(1칸), 소비아이템=그 아래, HP바=하단(유저 지정), 미니맵=우상단 유지.
        /// 안 쓰는 탈출부품 슬롯 숨김. 위치는 추정 — 화면 보고 미세조정 가능.</summary>
        [MenuItem("Tools/Visual Novel/Setup SCENE3 HUD Layout")]
        public static void MoveHudTop()
        {
            // 좌상단: 파트너 스킬 1칸
            MoveAnchor("Canvas/CharacterUI", new Vector2(0f, 1f), new Vector2(40, -40));
            // 좌상단 그 아래: 소비 아이템(1~4)
            MoveAnchor("Canvas/SkillItemUI", new Vector2(0f, 1f), new Vector2(40, -150));
            // 좌상단 더 아래: 선택 아이템 표시
            MoveAnchor("Canvas/ItemUI", new Vector2(0f, 1f), new Vector2(40, -260));
            // HP 바: 하단 중앙(유저 지정 — '위치상 아래가 맞다'). 대사창은 잠깐만 떠서 가림.
            MoveAnchor("Canvas/HPBarUI", new Vector2(0.5f, 0f), new Vector2(0, 28));
            // 추격엔 탈출부품 슬롯 불필요 — 숨김(소비템만 쓴다).
            var esc = FindIncludingInactive("Canvas/SkillItemUI/EscapeIItemUI");
            if (esc != null) { esc.SetActive(false); EditorUtility.SetDirty(esc); }
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Debug.Log("[HUD] 파트너=좌상단 / 소비템 그아래 / HP=하단중앙 / 탈출부품 숨김 (위치 추정—미세조정 가능).");
        }
        static void MoveAnchor(string path, Vector2 anchor, Vector2 pos)
        {
            var go = FindIncludingInactive(path); if (go == null) { Debug.LogWarning($"[HUD] {path} 없음"); return; }
            var rt = go.GetComponent<RectTransform>(); if (rt == null) return;
            rt.anchorMin = anchor; rt.anchorMax = anchor; rt.pivot = anchor;
            rt.anchoredPosition = pos; EditorUtility.SetDirty(go);
        }

        /// <summary>비활성·다중씬까지 포함해 'A/B/C' 경로로 찾는다(런타임에 켜지는 HUD 패널은 에디터에서 비활성이라 일반 Find로 안 잡힘).
        /// 모든 열린 씬의 루트를 뒤지고, 그래도 없으면 로드된 RectTransform 전체에서 이름으로 폴백 검색.</summary>
        static GameObject FindIncludingInactive(string path)
        {
            var parts = path.Split('/');
            int count = UnityEngine.SceneManagement.SceneManager.sceneCount;
            for (int s = 0; s < count; s++)
            {
                var scene = UnityEngine.SceneManagement.SceneManager.GetSceneAt(s);
                if (!scene.isLoaded) continue;
                foreach (var root in scene.GetRootGameObjects())
                {
                    if (root.name != parts[0]) continue;
                    var t = Descend(root.transform, parts);
                    if (t != null) return t.gameObject;
                }
            }
            // 폴백: 로드된 모든 RectTransform에서 마지막 이름 == leaf 이고 부모 == 직전 이름인 것.
            string leaf = parts[parts.Length - 1];
            string parent = parts.Length >= 2 ? parts[parts.Length - 2] : null;
            foreach (var rt in Resources.FindObjectsOfTypeAll<RectTransform>())
            {
                if (rt.name != leaf) continue;
                if (!rt.gameObject.scene.IsValid()) continue;   // 프리팹/에셋 제외
                if (parent == null || (rt.parent != null && rt.parent.name == parent))
                    return rt.gameObject;
            }
            return null;
        }

        static Transform Descend(Transform cur, string[] parts)
        {
            for (int i = 1; i < parts.Length; i++)
            {
                Transform next = null;
                foreach (Transform ch in cur) if (ch.name == parts[i]) { next = ch; break; }
                if (next == null) return null;
                cur = next;
            }
            return cur;
        }

        /// <summary>스킬 쿨다운 오버레이를 Radial360 시계방향 Filled로 — Q 스킬 쿨타임이 시계처럼 돌게.</summary>
        [MenuItem("Tools/Visual Novel/Setup SCENE3 Skill Cooldown")]
        public static void SetupScene3SkillCooldown()
        {
            var css = Object.FindObjectOfType<CharacterSkillSystem>();
            if (css == null) { Debug.LogWarning("[Skill] CharacterSkillSystem 없음 — SCENE3를 여세요."); return; }
            int n = 0;
            foreach (var c in css.characters)
            {
                if (c == null || c.cooldownOverlay == null) continue;
                c.cooldownOverlay.type = Image.Type.Filled;
                c.cooldownOverlay.fillMethod = Image.FillMethod.Radial360;
                c.cooldownOverlay.fillClockwise = true;
                c.cooldownOverlay.fillOrigin = (int)Image.Origin360.Top;
                EditorUtility.SetDirty(c.cooldownOverlay);
                n++;
            }
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Skill] 쿨다운 오버레이 {n}개 → Radial360 시계방향 설정.");
        }

        /// <summary>미니맵 패널을 화면 우상단으로 옮기고 초록 테두리(Outline)를 준다.</summary>
        [MenuItem("Tools/Visual Novel/Setup SCENE3 Minimap")]
        public static void SetupScene3Minimap()
        {
            var mp = GameObject.Find("Canvas/MinimapPanel");
            if (mp == null) { Debug.LogWarning("[Minimap] Canvas/MinimapPanel 없음 — SCENE3를 여세요."); return; }
            var rt = mp.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = new Vector2(1f, 1f);
                rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(1f, 1f);
                rt.anchoredPosition = new Vector2(-25f, -25f);   // 우상단에서 25px 안쪽
            }
            var outline = mp.GetComponent<Outline>();
            if (outline == null) outline = mp.AddComponent<Outline>();
            outline.effectColor = new Color(0.2f, 1f, 0.4f, 1f);   // 초록
            outline.effectDistance = new Vector2(4f, 4f);

            EditorUtility.SetDirty(mp);
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Minimap] 우상단 이동 + 초록 테두리 적용 완료.");
        }
    }
}
