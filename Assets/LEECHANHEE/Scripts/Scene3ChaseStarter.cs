using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using VisualNovel;

/// <summary>SCENE3(추격) 진입 셋업 — 팀원 추격 로직을 우리 흐름에서 발동시키는 트리거.
///   ① 플레이어에 ItemBackup 보장 → SCENE2에서 모은 배부품(탈출 조건) 복원.
///   ② 잠시 후 GameStateManager를 Escaping 페이즈로 → 팀원 HostTransformer가 관리인→괴물 변신 + 추격 시작.
/// 팀원의 추격/엔딩 로직(HostTransformer·EscapingMonsterAI·DockingTrigger)은 그대로 존중하고 켜기만 한다.</summary>
public class Scene3ChaseStarter : MonoBehaviour
{
    [Tooltip("진입 후 추격(Escaping) 시작까지 지연(초, 실시간). 플레이어 스폰 안정화 대기.")]
    public float startDelay = 1.2f;

    [Tooltip("켜면 이미 씬에 있는 괴물(NPC/HM)을 추격자로 쓰고, HostTransformer 중복 스폰을 억제 + 어색한 인간 Host를 숨긴다.\n관리인→괴물 변신 연출은 SCENE2 클라이맥스에서 이미 끝났으므로 기본 ON. 끄면 HostTransformer가 변신 스폰을 수행.")]
    public bool useExistingMonster = true;

    void Start()
    {
        // ① 플레이어(ItemManager)에 ItemBackup 보장 — SCENE3엔 VisualNovelBootstrap이 없으므로 여기서 챙긴다.
        var im = Object.FindObjectOfType<ItemManager>();
        if (im != null && im.GetComponent<ItemBackup>() == null)
            im.gameObject.AddComponent<ItemBackup>();

        // 추격씬엔 NPC 대화 불필요 — F로 뜨던 NPCInteraction 즉시 차단.
        foreach (var npc in Object.FindObjectsOfType<NPCInteraction>()) npc.enabled = false;

        // SCENE1/2 탐색 기믹 제거: 5지역 다 방문 시 '연회장으로 돌아가시겠습니까?' 띄우는 RegionManager — 추격엔 무의미.
        // RegionTrigger는 Instance null 체크하므로 컴포넌트만 없애도 안전(SavePoint·지역이름표시는 별개라 유지됨).
        var rm = Object.FindObjectOfType<RegionManager>();
        if (rm != null) Destroy(rm);

        StartCoroutine(BeginChase());
    }

    IEnumerator BeginChase()
    {
        // timeScale=0 구간(GameStartManager 초기화)에도 흐르도록 실시간 대기.
        float t = 0f;
        while (t < startDelay) { t += Time.unscaledDeltaTime; yield return null; }

        // 팀원 HUD UI 켜기 — 원래 Investigating 페이즈에서 BriefingOrchestrator가 켜는데, 우리는 바로 Escaping으로
        // 가므로 그게 안 돈다. 그들 설계(HP·아이템·스킬·미니맵 UI)를 그대로 직접 활성화한다.
        var briefing = Object.FindObjectOfType<BriefingOrchestrator>();
        if (briefing != null && briefing.uisToEnable != null)
            foreach (var ui in briefing.uisToEnable) if (ui != null) ui.SetActive(true);

        // 플레이어 조작·스킬 보장(시전 안 되던 문제 대비).
        var playerGo = GameObject.FindGameObjectWithTag("Player");
        if (playerGo != null)
        {
            var skill = playerGo.GetComponent<CharacterSkillSystem>(); if (skill != null) skill.enabled = true;
            var move = playerGo.GetComponent<PlayerMovement>(); if (move != null) move.enabled = true;
            var im2 = playerGo.GetComponent<ItemManager>();
            if (im2 != null) { im2.enabled = true; im2.GrantAllEscapeParts(); im2.DevGiveConsumables(1); }   // 스타트=배부품 전부 + 소비템 1개씩
            _spawnPos = playerGo.transform.position;   // 세이브포인트 없을 때 기본 재시작 위치
        }
        if (InputBlocker.IsBlocked) InputBlocker.Unblock();   // 혹시 막혀있으면 해제

        // 중복 괴물 방지: 변신은 SCENE2 클라이맥스에서 이미 연출됨 → SCENE3은 깨어난 괴물(NPC/HM)이 추격.
        // HostTransformer를 제거(OnDestroy가 OnPhaseChanged 구독 해제)해 2번째 스폰을 막고, 인간 Host는 숨긴다.
        if (useExistingMonster)
        {
            var ht = Object.FindObjectOfType<HostTransformer>();
            if (ht != null)
            {
                if (ht.humanHostObject != null) ht.humanHostObject.SetActive(false);   // 어색하게 서있는 인간 Host 제거
                Destroy(ht);
                yield return null;   // OnDestroy 구독해제 반영(다음 SetPhase가 변신 안 일으키게)
            }
        }

        // 추격씬 정리: 괴물(EscapingMonsterAI)만 남기고 'NPC' 그룹의 서있는 인물들은 숨긴다(잡동사니·혼란 제거).
        var npcGroup = GameObject.Find("NPC");
        if (npcGroup != null)
            foreach (Transform child in npcGroup.transform)
                if (child.GetComponent<EscapingMonsterAI>() == null)   // 괴물(HM)만 유지
                    child.gameObject.SetActive(false);

        // 괴물(NPC/HM)을 플레이어 바로 뒤로 재배치 + NavMesh 스냅 — 멀리/허공에 떠 안 쫓아오던 문제 해결.
        var monsterGo = GameObject.Find("NPC/HM");
        var pl = GameObject.FindGameObjectWithTag("Player");
        if (monsterGo != null && pl != null)
        {
            Vector3 behind = pl.transform.position - pl.transform.forward * 14f + Vector3.up * 1f;
            Vector3 target;
            if (NavMesh.SamplePosition(behind, out var nhit, 40f, NavMesh.AllAreas)) target = nhit.position;
            else if (NavMesh.SamplePosition(pl.transform.position, out var phit, 40f, NavMesh.AllAreas)) target = phit.position;
            else target = behind;

            monsterGo.transform.position = target;   // JerkyChase는 transform 기준
            var magent = monsterGo.GetComponent<NavMeshAgent>();
            if (magent != null && magent.enabled) magent.Warp(target);
        }

        // ② 팀원 추격/엔딩 로직 발동: Escaping 페이즈(BoatTrigger·엔딩 분기가 이 페이즈를 본다).
        if (GameStateManager.Instance != null)
            GameStateManager.Instance.SetPhase(GamePhase.Escaping);
        else
            Debug.LogWarning("[Scene3ChaseStarter] GameStateManager 없음 — Escaping 전환 실패.");

        if (AudioManager.Instance != null) AudioManager.Instance.OnEnterScene3();   // SCENE3 기본 BGM

        // 사망 감시 시작(괴물에게 잡히면 세이브포인트 재시작).
        _ph = Object.FindObjectOfType<PlayerHealth>();
        _watchDeath = true;
    }

    PlayerHealth _ph;
    bool _watchDeath;
    bool _respawning;
    Vector3 _spawnPos;

    void Update()
    {
        // [개발자 F11] 소비템 1~4에 5개씩 + 파트너=미아(스킬 Q). 인게임 로직 그대로, 수량·파트너만 채움.
        if (Input.GetKeyDown(KeyCode.F11))
        {
            var im = Object.FindObjectOfType<ItemManager>(); if (im != null) im.DevGiveConsumables(5);
            var css = Object.FindObjectOfType<CharacterSkillSystem>(); if (css != null) css.SetPartner(2);   // 2=미아
            Debug.Log("[DEV F11] 소비템 5개씩(1~4) + 파트너=미아(Q).");
        }

        if (!_watchDeath || _respawning) return;
        if (_ph == null) { _ph = Object.FindObjectOfType<PlayerHealth>(); return; }
        if (_ph.IsDead) { _respawning = true; StartCoroutine(RespawnRoutine()); }
    }

    /// <summary>죽으면 마지막 세이브포인트(없으면 시작점)에서 부활 — 추격 재시작.</summary>
    IEnumerator RespawnRoutine()
    {
        if (ChaseDialogue.Instance != null) ChaseDialogue.Instance.Play("death");   // 사망 대사
        if (ScreenFader.Instance != null) yield return ScreenFader.Instance.FadeIn(0.7f);

        var pl = GameObject.FindGameObjectWithTag("Player");
        if (pl != null)
        {
            Vector3 pos = SavePoint.HasCheckpoint ? SavePoint.CheckpointPos : _spawnPos;
            if (SavePoint.HasCheckpoint && SavePoint.CheckpointRadius > 0f)   // 선착장 = 기준점 반경 안 랜덤 부활
            {
                Vector2 r = Random.insideUnitCircle * SavePoint.CheckpointRadius;
                pos += new Vector3(r.x, 0f, r.y);
            }
            if (NavMesh.SamplePosition(pos, out var rhit, 25f, NavMesh.AllAreas)) pos = rhit.position + Vector3.up * 0.3f;   // 벽/허공 부활 방지
            var rb = pl.GetComponent<Rigidbody>();
            if (rb != null) { rb.velocity = Vector3.zero; rb.angularVelocity = Vector3.zero; rb.position = pos; }
            pl.transform.position = pos;

            var ph = pl.GetComponent<PlayerHealth>(); if (ph != null) ph.Revive();                 // HP 만탱 + 사망해제(HP바 UI 갱신)
            var mv = pl.GetComponent<PlayerMovement>(); if (mv != null) mv.enabled = true;          // Die가 끈 조작 복구
            var im = pl.GetComponent<ItemManager>(); if (im != null) { im.enabled = true; im.UpdateUI(); }   // 아이템 UI 초기화(아이템은 죽은 시점 그대로 유지)
            if (InputBlocker.IsBlocked) InputBlocker.Unblock();
        }

        if (ScreenFader.Instance != null) yield return ScreenFader.Instance.FadeOut(0.7f);
        _respawning = false;   // 다시 죽을 수 있게
    }
}
