using System.Collections;
using UnityEngine;

namespace VisualNovel
{
    /// <summary>장소 도착/밤 리스폰 처리. 인물별 리스폰 자리를 맵에 맞춰 따로 둔다.
    ///
    /// · 낮 도착: 장소선택에서 고른 인물(PlayerPrefs "byw_spawn_loc")의 리스폰 포인트로 순간이동.
    ///   GameStartManager가 기본 스폰으로 보낸 직후(timeScale 1, 아직 화면 검을 때) 덮어써서
    ///   '그 사람 장소'에서 깨어나게 한다. 시작은 항상 대화(VN_DialogueSystem이 자동 시작).
    /// · 밤: Bootstrap이 RespawnAtNight()을 불러 에이바(Host) 앞으로 자동 리스폰.
    /// · 리스폰 자리는 각 Entry의 respawnPoint(인스펙터서 직접 배치) 우선, 없으면 respawnPointName으로 찾기,
    ///   그것도 없으면 faceNpcName NPC 앞(앞쪽 frontDistance). '앞에서만' 리스폰 — 항상 대상을 바라보게.
    ///
    /// 빈 GameObject에 붙여 SCENE2에 둔다(메뉴 Setup SCENE2 Arrival이 자동 배치). 포인트 위치는 맵에서 직접 조정.</summary>
    public class SceneArrivalWarp : MonoBehaviour
    {
        [System.Serializable]
        public struct Entry
        {
            public string characterId;       // 내 인물ID (예 C04_MIA)
            public string faceNpcName;       // 바라볼 3D NPC 이름 (예 Cartographer). 리스폰 후 이쪽을 본다.
            public Transform respawnPoint;   // 직접 배치한 리스폰 자리(최우선). 비우면 아래 이름으로 찾음.
            public string respawnPointName;  // respawnPoint 미배치 시 이름으로 찾기(예 CartographerSitePoint).
            public float radius;             // 이 장소 탐색 허용 반경(m). 0이면 defaultLeashRadius 사용.
        }

        [Tooltip("인물ID → 맵 리스폰 자리. respawnPoint 직접 배치가 최우선. 기본값은 맵의 각 SitePoint 이름.")]
        public Entry[] map = new[]
        {
            new Entry { characterId = "C01_SOFIA", faceNpcName = "Nurse",        respawnPointName = "NurseSitePoint" },
            new Entry { characterId = "C02_ELENA", faceNpcName = "Ecologist",    respawnPointName = "EcologistSitePoint" },
            new Entry { characterId = "C03_LIAM",  faceNpcName = "ShipEngineer", respawnPointName = "ShipEngineerSitePoint" },
            new Entry { characterId = "C04_MIA",   faceNpcName = "Cartographer", respawnPointName = "CartographerSitePoint" },
            new Entry { characterId = "C05_KAI",   faceNpcName = "FireFighter",  respawnPointName = "FireFighterSitePoint" },
            new Entry { characterId = "C06_AVA",   faceNpcName = "Host",         respawnPointName = "" },
        };

        [Header("밤 리스폰 (에이바 앞)")]
        [Tooltip("밤이 되면 여기로 자동 리스폰. 비우면 nightFaceNpcName NPC(Host) 앞으로.")]
        public Transform nightRespawnPoint;
        [Tooltip("밤에 바라볼 NPC(에이바). 보통 Host.")]
        public string nightFaceNpcName = "Host";

        [Header("공간 한정(반경 리시)")]
        [Tooltip("Entry.radius가 0일 때 쓸 기본 탐색 반경(m). 워프 지점 중심 이 원 안에서만 돌아다닐 수 있다. 아이템 드랍 존이기도 함.")]
        public float defaultLeashRadius = 36f;

        [Header("공통")]
        [Tooltip("PlayerPrefs 키 — 낮에 만날 인물ID(장소선택 OnCharacterChosen이 기록).")]
        public string spawnLocKey = "byw_spawn_loc";
        [Tooltip("플레이어 태그.")]
        public string playerTag = "Player";
        [Tooltip("전용 리스폰 포인트가 없어 NPC 기준으로 떨어뜨릴 때 NPC 앞쪽 거리(m).")]
        public float frontDistance = 2.4f;
        [Tooltip("리스폰 포인트가 있을 때 그 인물 NPC를 플레이어 바로 앞 이 거리(m)에 세운다.")]
        public float npcFrontDistance = 2.2f;
        [Tooltip("공중에서 떨어뜨릴 높이(m) — 벽/바닥 끼임 방지.")]
        public float dropHeight = 0.6f;
        [Tooltip("도착(낮) 후 byw_spawn_loc를 지워 다음 로드에서 또 워프 안 하게.")]
        public bool clearAfter = true;

        // ── 낮 도착(씬 로드 직후 1회) ──
        IEnumerator Start()
        {
            string id = PlayerPrefs.GetString(spawnLocKey, "");
            if (string.IsNullOrEmpty(id)) yield break;   // 직접 진입(워프 대상 없음) → 가만.

            // GameStartManager가 기본 스폰으로 텔레포트하고 timeScale=1 만든 뒤에 덮어쓰기.
            float t = 0f;
            while (Time.timeScale == 0f && t < 5f) { t += Time.unscaledDeltaTime; yield return null; }
            yield return null; yield return null;

            RespawnForCharacter(id);
            if (clearAfter) PlayerPrefs.DeleteKey(spawnLocKey);

            // 진단: 한 프레임 뒤 실제 플레이어 위치 + 카메라 위치 — 누가 안 따라가는지 확인용.
            yield return null;
            var pl = GameObject.FindGameObjectWithTag(playerTag) ?? GameObject.Find("Player");
            var fpc = Object.FindObjectOfType<FirstPersonCamera>();
            string camInfo = fpc != null ? $"카메라 {fpc.transform.position} (target={(fpc.target != null ? fpc.target.name : "NULL")})" : "카메라없음";
            if (pl != null) Debug.Log($"[Arrival] 1프레임 후 — 플레이어 {pl.transform.position} / {camInfo} / blocked={InputBlocker.IsBlocked}");
        }

        /// <summary>낮: 그 인물 장소 리스폰 포인트로 + 공간 한정. 그 인물이 살아있으면 NPC를 앞에 세우고,
        /// 죽었으면(사라짐) NPC를 숨겨 '인기척 없는 빈 장소'로 만든다.</summary>
        public void RespawnForCharacter(string id)
        {
            Entry e; if (!TryGetEntry(id, out e)) { Debug.LogWarning($"[Arrival] 매핑 없음: {id}"); return; }
            float r = e.radius > 0f ? e.radius : defaultLeashRadius;

            var session = Object.FindObjectOfType<GameSession>();
            bool dead = session != null && !session.IsAlive(id);   // 사망 여부
            var npc = FindNpc(e.faceNpcName);
            if (dead && npc != null) { npc.SetActive(false); Debug.Log($"[Arrival] {id} 사망 → NPC 숨김(빈 장소)"); }

            // 죽었으면 npc=null로 넘겨 NPC를 세우지 않는다(플레이어만 빈 장소에 도착).
            DoWarp(ResolvePoint(e.respawnPoint, e.respawnPointName), dead ? null : npc, $"낮:{id}", r, dead ? null : id);
        }

        /// <summary>밤: 에이바(Host) 앞으로 자동 리스폰. Bootstrap이 밤 진입 때 호출.</summary>
        public void RespawnAtNight()
        {
            DoWarp(ResolvePoint(nightRespawnPoint, ""), FindNpc(nightFaceNpcName), "밤:에이바앞", defaultLeashRadius, null);
        }

        // ── 실제 워프: point 있으면 그 자리, 없으면 npc 앞. 항상 대상을 바라보게. + 공간 한정(리시) 갱신 ──
        // characterId: 그 NPC가 대표하는 인물(조준+클릭 대화용 NpcInteractable에 박음). 밤/사망이면 null.
        void DoWarp(Transform point, GameObject npc, string tag, float leashRadius, string characterId)
        {
            // 카메라가 실제로 따라가는 '진짜' 플레이어를 옮긴다. 태그로 찾으면 씬 안의 다른 'Player' 중복을
            // 집을 수 있어(카메라 target과 달라짐) 워프해도 카메라가 안 따라온다 — 그게 '에이바 앞 고정'의 원인.
            var fpc = Object.FindObjectOfType<FirstPersonCamera>();
            GameObject player = (fpc != null && fpc.target != null) ? fpc.target.gameObject : null;
            if (player == null) player = GameObject.FindGameObjectWithTag(playerTag);
            if (player == null) player = GameObject.Find("Player");
            if (player == null) { Debug.LogWarning($"[Arrival] 플레이어 못 찾음 ({tag})"); return; }
            var host = FindNpc("Host");
            if (host != null) Debug.Log($"[Arrival] 참고: 에이바(Host) 위치 {host.transform.position} / 옮길 플레이어 '{player.name}' 현재 {player.transform.position}");

            Vector3 pos; GameObject faceTarget = npc;
            if (point != null)
            {
                pos = point.position + Vector3.up * dropHeight;     // 플레이어 = 리스폰 포인트
                // NPC를 플레이어 바로 앞(근방)에 세운다 — 안 그러면 NPC가 집(-316 등)에 있어 안 보임.
                if (npc != null)
                {
                    Vector3 f = point.forward; f.y = 0f;
                    Vector3 dir = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;  // 플레이어가 바라볼 방향
                    PlaceNpc(npc, point.position + dir * npcFrontDistance, -dir, characterId); // 플레이어를 마주 보게 + 조준클릭 대화
                }
            }
            else if (npc != null)
            {
                Vector3 fwd = npc.transform.forward; fwd.y = 0f;
                if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward; fwd.Normalize();
                pos = npc.transform.position + fwd * frontDistance + Vector3.up * dropHeight;
            }
            else { Debug.LogWarning($"[Arrival] 리스폰 자리·NPC 둘 다 없음 ({tag})"); return; }

            var rb = player.GetComponent<Rigidbody>();
            if (rb != null) { rb.velocity = Vector3.zero; rb.angularVelocity = Vector3.zero; rb.position = pos; }
            player.transform.position = pos;
            Physics.SyncTransforms();   // 물리 트랜스폼 즉시 동기화 — 다음 FixedUpdate에 도로 밀리지 않게.

            // FirstPersonCamera는 InputBlocker.IsBlocked면 LateUpdate에서 early-return → 플레이어를 안 따라간다.
            // 도착하면 보통 대화(=블록)부터라 카메라가 시작 위치에 멈춰 '에이바 앞'처럼 보임. 카메라를 직접 스냅.
            SnapCameraTo(pos);

            // '앞에서만' — 대상(NPC)을 바라보게. NPC 없으면 포인트 방향.
            Vector3 look;
            if (faceTarget != null) { look = faceTarget.transform.position - pos; }
            else if (point != null) { look = point.forward; }
            else look = player.transform.forward;
            look.y = 0f;
            if (look.sqrMagnitude > 0.01f) player.transform.rotation = Quaternion.LookRotation(look);

            // 공간 한정: 이 장소 중심(리스폰 포인트, 없으면 도착 지점)에서 leashRadius 안으로 가둔다.
            Vector3 center = point != null ? point.position : pos;
            Leash().Set(player.transform, center, leashRadius);

            Debug.Log($"[Arrival] {tag} 리스폰 {pos} (반경 {leashRadius}m 한정)");
        }

        // NPC를 지정 위치/방향에 세운다(Rigidbody 정지). 집에 있던 NPC를 리스폰 장소로 끌어온다.
        // characterId 있으면 조준+좌클릭 대화용 NpcInteractable을 붙인다.
        static void PlaceNpc(GameObject npc, Vector3 pos, Vector3 faceDir, string characterId)
        {
            var rb = npc.GetComponent<Rigidbody>();
            if (rb != null) { rb.velocity = Vector3.zero; rb.angularVelocity = Vector3.zero; rb.position = pos; }
            npc.transform.position = pos;
            faceDir.y = 0f;
            if (faceDir.sqrMagnitude > 0.01f) npc.transform.rotation = Quaternion.LookRotation(faceDir);
            // 저쪽 NPCInteraction(F로 저쪽 대화/밤전환)을 꺼 내 대화 시스템과 충돌 방지.
            var ix = npc.GetComponent<NPCInteraction>();
            if (ix != null) ix.enabled = false;
            // 조준+좌클릭으로 이 인물과 대화(CrosshairInteractor→NpcInteractable→Bootstrap.TalkTo).
            if (!string.IsNullOrEmpty(characterId))
            {
                var ni = npc.GetComponent<NpcInteractable>();
                if (ni == null) ni = npc.AddComponent<NpcInteractable>();
                ni.characterId = characterId;
            }
        }

        PlayAreaLeash leash;
        PlayAreaLeash Leash()
        {
            if (leash == null)
            {
                leash = GetComponent<PlayAreaLeash>();
                if (leash == null) leash = gameObject.AddComponent<PlayAreaLeash>();
            }
            return leash;
        }

        // 카메라를 플레이어 위치로 직접 스냅. FirstPersonCamera의 자기 공식과 동일하게 둬서
        // 블록 해제(U) 후 카메라가 안 튀게 한다. (FirstPersonCamera는 전역 네임스페이스)
        static void SnapCameraTo(Vector3 playerPos)
        {
            var fpc = Object.FindObjectOfType<FirstPersonCamera>();
            if (fpc == null) { Debug.LogWarning("[Arrival] FirstPersonCamera 못 찾음 — 카메라 스냅 실패"); return; }
            var camT = fpc.transform;
            Vector3 before = camT.position;
            string targetName = fpc.target != null ? fpc.target.name : "NULL";
            Vector3 targetPos = fpc.target != null ? fpc.target.position : Vector3.zero;
            camT.position = playerPos - camT.forward * fpc.distance + Vector3.up * fpc.heightOffset;
            Debug.Log($"[Arrival] 카메라 스냅: target={targetName}@{targetPos}, 카메라 {before} → {camT.position}, blocked={InputBlocker.IsBlocked}");
        }

        bool TryGetEntry(string id, out Entry entry)
        {
            if (map != null)
                foreach (var e in map)
                    if (e.characterId == id) { entry = e; return true; }
            entry = default; return false;
        }

        // 직접 배치한 Transform 우선, 없으면 이름으로 찾기, 그것도 없으면 null(→ NPC 앞 폴백).
        Transform ResolvePoint(Transform assigned, string pointName)
        {
            if (assigned != null) return assigned;
            if (!string.IsNullOrEmpty(pointName))
            {
                var byPath = GameObject.Find("NPCmovePoint/" + pointName);
                if (byPath != null) return byPath.transform;
                var leaf = FindByLeafName(pointName);
                if (leaf != null) return leaf.transform;
            }
            return null;
        }

        static GameObject FindNpc(string npcName)
        {
            if (string.IsNullOrEmpty(npcName)) return null;
            var byPath = GameObject.Find("NPC/" + npcName);
            if (byPath != null) return byPath;
            return FindByLeafName(npcName);
        }

        static GameObject FindByLeafName(string leaf)
        {
            var all = Object.FindObjectsOfType<Transform>();
            foreach (var tr in all) if (tr.name == leaf) return tr.gameObject;
            return null;
        }
    }
}
