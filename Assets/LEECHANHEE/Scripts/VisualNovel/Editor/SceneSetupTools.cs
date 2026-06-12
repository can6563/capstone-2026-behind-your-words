using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace VisualNovel.EditorTools
{
    /// <summary>SCENE1/2/3을 Build Settings에 등록(LoadScene으로 막 전환되게). 메뉴로 1회 실행.</summary>
    public static class SceneSetupTools
    {
        [MenuItem("Tools/Visual Novel/Setup Build Scenes")]
        public static void SetupBuildScenes()
        {
            string[] want =
            {
                "Assets/Scenes/SCENE1.unity",
                "Assets/Scenes/SCENE2.unity",
                "Assets/Scenes/SCENE3.unity",
            };
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            foreach (var p in want)
            {
                if (!File.Exists(p)) { Debug.LogWarning($"[VN] 씬 없음: {p}"); continue; }
                if (!list.Exists(s => s.path == p))
                    list.Add(new EditorBuildSettingsScene(p, true));
            }
            EditorBuildSettings.scenes = list.ToArray();
            var names = new List<string>();
            foreach (var s in list) names.Add(Path.GetFileNameWithoutExtension(s.path) + (s.enabled ? "" : "(off)"));
            Debug.Log($"[VN] Build Settings 씬 {list.Count}개 → " + string.Join(" / ", names));
        }

        [MenuItem("Tools/Visual Novel/Wire SCENE1 (IntroAvaFlow)")]
        public static void WireScene1()
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(
                "Assets/Scenes/SCENE1.unity", UnityEditor.SceneManagement.OpenSceneMode.Single);
            if (GameObject.Find("IntroAvaFlow") == null)
            {
                var go = new GameObject("IntroAvaFlow");
                go.AddComponent<VisualNovel.IntroAvaFlow>();   // scene2Name 기본 "SCENE2"
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
                Debug.Log("[VN] SCENE1에 IntroAvaFlow 추가 + 저장 완료. Play → 인트로 → '만나러 가겠다' → SCENE2.");
            }
            else Debug.Log("[VN] SCENE1에 이미 IntroAvaFlow 있음.");
        }

        [MenuItem("Tools/Visual Novel/Strip Start (SCENE1 2 3)")]
        public static void StripStart()
        {
            string[] scenes = { "Assets/Scenes/SCENE1.unity", "Assets/Scenes/SCENE2.unity", "Assets/Scenes/SCENE3.unity" };
            foreach (var path in scenes)
            {
                if (!File.Exists(path)) continue;
                var sc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(
                    path, UnityEditor.SceneManagement.OpenSceneMode.Single);
                int changed = 0;
                // GameStartManager 비활성 → 타이틀/Enter대기/timeScale=0/영상 안 돎 (게임 바로 시작)
                var gm = Object.FindObjectOfType<GameStartManager>();
                if (gm != null && gm.enabled) { gm.enabled = false; changed++; }
                // 타이틀 캔버스 끔
                var startcanvas = GameObject.Find("UI Manager/startcanvas");
                if (startcanvas != null && startcanvas.activeSelf) { startcanvas.SetActive(false); changed++; }
                if (changed > 0)
                {
                    UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(sc);
                    UnityEditor.SceneManagement.EditorSceneManager.SaveScene(sc);
                }
                Debug.Log($"[VN] {Path.GetFileNameWithoutExtension(path)}: 스타트 제거 {changed}개");
            }
        }

        [MenuItem("Tools/Visual Novel/Wire Gameplay Scenes (no ceremony)")]
        public static void WireGameplayScenes()
        {
            string[] scenes = { "Assets/Scenes/SCENE1.unity", "Assets/Scenes/SCENE2.unity", "Assets/Scenes/SCENE3.unity" };
            foreach (var path in scenes)
            {
                if (!File.Exists(path)) continue;
                var sc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(
                    path, UnityEditor.SceneManagement.OpenSceneMode.Single);
                var gm = Object.FindObjectOfType<GameStartManager>();
                if (gm != null)
                {
                    gm.enabled = true;                  // 다시 켜서 '초기화'는 돌게(회색 해결)
                    gm.playCeremony = false;            // 단, 의식(타이틀+Enter+영상)은 스킵
                    gm.loadSceneAfterCeremony = "";
                }
                // startcanvas 다시 켬 — ScreenFader가 여기 딸려있으면 Instance가 살아 NullRef/페이즈전환 깨짐 방지.
                // (playCeremony=false라 타이틀 fade는 안 돌아 title은 여전히 안 보임 = alpha 0)
                var uiMgr = GameObject.Find("UI Manager");
                if (uiMgr != null)
                {
                    var startCanvas = uiMgr.transform.Find("startcanvas");
                    if (startCanvas != null) startCanvas.gameObject.SetActive(true);
                }
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(sc);
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(sc);
                Debug.Log($"[VN] {Path.GetFileNameWithoutExtension(path)}: GameStartManager 켬 + playCeremony=false + startcanvas 복구");
            }
        }

        [MenuItem("Tools/Visual Novel/Setup SCENE1 Ava Dialogue")]
        public static void SetupScene1Dialogue()
        {
            var sc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(
                "Assets/Scenes/SCENE1.unity", UnityEditor.SceneManagement.OpenSceneMode.Single);

            // 임시 스텁 IntroAvaFlow 제거(싹 밀기)
            var old = GameObject.Find("IntroAvaFlow");
            if (old != null) Object.DestroyImmediate(old);

            // 내 풀 대화 시스템 추가/갱신(있으면 설정만 다시)
            var go = GameObject.Find("VN_DialogueSystem");
            if (go == null) go = new GameObject("VN_DialogueSystem");
            var bs = go.GetComponent<VisualNovel.VisualNovelBootstrap>();
            if (bs == null) bs = go.AddComponent<VisualNovel.VisualNovelBootstrap>();
            bs.gameConfig = AssetDatabase.LoadAssetAtPath<VisualNovel.Data.GameConfig>(
                "Assets/LEECHANHEE/VisualNovelData/GameConfig.asset");
            bs.startCharacterId = "C06_AVA";     // 에이바와 바로 대화(선택화면 스킵)
            bs.selectLoadsExploreScene = true;   // 허브: U=장소선택, 선택→SCENE2 워프
            bs.resolveKeyFromEnvOrFile = true;   // 루트 gemini.key 읽기
            if (go.GetComponent<VisualNovel.Vn3DDialogueGuard>() == null)
                go.AddComponent<VisualNovel.Vn3DDialogueGuard>();   // 대화 중 3D 멈춤 + 커서 풀기

            // 저택 소비 아이템 스폰기(랜덤 5개, 종류 고루) — 플레이어 시작점 근처.
            var msp = GameObject.Find("VN_ConsumableSpawner");
            if (msp == null) msp = new GameObject("VN_ConsumableSpawner");
            var mspC = msp.GetComponent<VisualNovel.ConsumableSpawner>();
            if (mspC == null) mspC = msp.AddComponent<VisualNovel.ConsumableSpawner>();
            mspC.mode = VisualNovel.ConsumableSpawner.Mode.Mansion;
            var intro = GameObject.Find("intropoint");
            if (intro != null) msp.transform.position = intro.transform.position;

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(sc);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(sc);
            Debug.Log("[VN] SCENE1: VN_DialogueSystem(에이바) + 저택 소비 스폰기 추가");
        }

        [MenuItem("Tools/Visual Novel/Setup SCENE2 Arrival")]
        public static void SetupScene2Arrival()
        {
            var sc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(
                "Assets/Scenes/SCENE2.unity", UnityEditor.SceneManagement.OpenSceneMode.Single);

            // 도착/밤 리스폰 워프 — v2 기본값(인물별 SitePoint 매핑)이 박히게 컴포넌트를 새로 갈아끼운다.
            // (직접 배치한 respawnPoint가 있다면 메뉴 재실행 전에 백업/주의 — 재생성 시 초기화됨.)
            var go = GameObject.Find("VN_ArrivalWarp");
            if (go == null) go = new GameObject("VN_ArrivalWarp");
            var oldWarp = go.GetComponent<VisualNovel.SceneArrivalWarp>();
            if (oldWarp != null) Object.DestroyImmediate(oldWarp);
            go.AddComponent<VisualNovel.SceneArrivalWarp>();   // 새 인스턴스 → Entry[] 기본 매핑 채워짐

            // 내 대화 시스템 — 도착 즉시 그 인물(byw_talk_target)과 자동 대화. 추가/갱신.
            var vn = GameObject.Find("VN_DialogueSystem");
            if (vn == null) vn = new GameObject("VN_DialogueSystem");
            var bs = vn.GetComponent<VisualNovel.VisualNovelBootstrap>();
            if (bs == null) bs = vn.AddComponent<VisualNovel.VisualNovelBootstrap>();
            bs.gameConfig = AssetDatabase.LoadAssetAtPath<VisualNovel.Data.GameConfig>(
                "Assets/LEECHANHEE/VisualNovelData/GameConfig.asset");
            bs.startCharacterId = "";                       // SCENE2는 고정 인물 없음
            bs.startCharacterPrefKey = "byw_talk_target";   // 장소선택에서 고른 사람과 자동 대화
            bs.selectLoadsExploreScene = true;              // 닫으면 3D 탐방, 이동패널은 워프 로드
            bs.resolveKeyFromEnvOrFile = true;
            if (vn.GetComponent<VisualNovel.Vn3DDialogueGuard>() == null)
                vn.AddComponent<VisualNovel.Vn3DDialogueGuard>();

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(sc);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(sc);
            Debug.Log("[VN] SCENE2: VN_ArrivalWarp + VN_DialogueSystem(도착 즉시 자동 대화) 추가.");
        }

        [MenuItem("Tools/Visual Novel/Setup Example Items (SCENE2)")]
        public static void SetupExampleItems()
        {
            var sc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(
                "Assets/Scenes/SCENE2.unity", UnityEditor.SceneManagement.OpenSceneMode.Single);

            var old = GameObject.Find("VN_Items");
            if (old != null) Object.DestroyImmediate(old);
            var parent = new GameObject("VN_Items");

            // 소비 아이템 스폰기(SCENE2: 5장소 4일 2/2/3/3=10개, 리시 안 랜덤).
            var spGO = GameObject.Find("VN_ConsumableSpawner");
            if (spGO == null) spGO = new GameObject("VN_ConsumableSpawner");
            var sp = spGO.GetComponent<VisualNovel.ConsumableSpawner>();
            if (sp == null) sp = spGO.AddComponent<VisualNovel.ConsumableSpawner>();
            sp.mode = VisualNovel.ConsumableSpawner.Mode.Scene2Locations;

            // 핵심 배 부품 스폰기(선착장 제외 4장소, 매일 1개 랜덤·장소당 1개·무중복. 팀 모델).
            var shGO = GameObject.Find("VN_ShipPartSpawner");
            if (shGO == null) shGO = new GameObject("VN_ShipPartSpawner");
            var shC = shGO.GetComponent<VisualNovel.ShipPartSpawner>();
            if (shC == null) shC = shGO.AddComponent<VisualNovel.ShipPartSpawner>();
            shC.spreadRadius = 18f;   // 장소 안 랜덤(미니맵 점으로 찾기)

            // (트라우마 단서 배치는 유저 요청으로 비활성화 — 게임 진행에 핵심 아님.)

            // Player에 조준점 상호작용기 부착.
            var player = Object.FindObjectOfType<PlayerMovement>() != null
                ? Object.FindObjectOfType<PlayerMovement>().gameObject : GameObject.Find("Player");
            if (player != null && player.GetComponent<VisualNovel.CrosshairInteractor>() == null)
                player.AddComponent<VisualNovel.CrosshairInteractor>();

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(sc);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(sc);
            Debug.Log("[VN] SCENE2: 예시 아이템(배부품2+단서5) 배치 + Player에 CrosshairInteractor. 위치는 각 SitePoint 근처 — 에디터서 미세조정 가능.");
        }

        static Transform FindSitePoint(string name)
        {
            var go = GameObject.Find("NPCmovePoint/" + name);
            return go != null ? go.transform : null;
        }

        static GameObject MakeItemCube(Transform parent, string pointName, string name, Vector3 offset, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.localScale = Vector3.one * 0.6f;
            var p = FindSitePoint(pointName);
            float baseY = p != null ? p.position.y : 0f;   // SitePoint = 그 장소의 걷는 높이
            var basePos = (p != null ? p.position : Vector3.zero) + new Vector3(offset.x, 0f, offset.z);
            // SitePoint 높이 ±3m 이내의 '가까운 지면'만 채택(멀리 있는 지붕/절벽에 안 얹히게). 없으면 SitePoint 높이.
            float groundY = baseY + 0.5f;
            if (Physics.Raycast(basePos + Vector3.up * 4f, Vector3.down, out var hit, 8f)
                && Mathf.Abs(hit.point.y - baseY) <= 3f)
                groundY = hit.point.y + 0.5f;
            go.transform.position = new Vector3(basePos.x, groundY, basePos.z);
            var rend = go.GetComponent<Renderer>();
            if (rend != null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                var mat = new Material(sh);
                mat.color = color;
                mat.EnableKeyword("_EMISSION");                                  // 발광 → 어두운 맵에서도 눈에 띔
                mat.SetColor("_EmissionColor", color * 2.2f);
                rend.sharedMaterial = mat;
            }
            go.AddComponent<VisualNovel.ItemSpin>();                            // 천천히 회전 + 둥둥
            return go;
        }

        static void MakeShipPartItem(Transform parent, string pointName, string characterId, string name, Vector3 offset)
        {
            var go = MakeItemCube(parent, pointName, name, offset, new Color(0.4f, 0.7f, 1f));   // 파랑=배부품
            var sp = go.AddComponent<VisualNovel.ShipPartItem>();
            sp.characterId = characterId;
        }

        static void MakeClue(Transform parent, string pointName, string characterId, string name, Vector3 offset)
        {
            var go = MakeItemCube(parent, pointName, name, offset, new Color(1f, 0.8f, 0.3f));    // 금색=단서
            var tc = go.AddComponent<VisualNovel.TraumaClueItem>();
            tc.characterId = characterId;
        }

        [MenuItem("Tools/Visual Novel/Setup StartScene")]
        public static void SetupStartScene()
        {
            const string path = "Assets/Scenes/StartScene.unity";
            if (!File.Exists(path)) { Debug.LogWarning("[VN] StartScene.unity 없음 — 먼저 Whole Contents 복사 필요"); return; }
            var sc = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(
                path, UnityEditor.SceneManagement.OpenSceneMode.Single);

            var gm = Object.FindObjectOfType<GameStartManager>();
            if (gm != null)
            {
                gm.enabled = true;
                gm.playCeremony = true;                // 의식(타이틀+Enter+인트로영상) 재생
                gm.loadSceneAfterCeremony = "SCENE1";  // 영상 끝나면 SCENE1 로드
            }
            else Debug.LogWarning("[VN] StartScene: GameStartManager 못 찾음");

            // StartScene엔 내 대화 불필요(혹시 있으면 제거)
            var vn = GameObject.Find("VN_DialogueSystem");
            if (vn != null) Object.DestroyImmediate(vn);

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(sc);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(sc);

            // Build Settings 맨 앞(0번 = 빌드 시작 씬)에 등록
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            list.RemoveAll(s => s.path == path);
            list.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
            Debug.Log("[VN] StartScene: playCeremony=true → SCENE1, Build Settings 0번 등록");
        }
    }
}
