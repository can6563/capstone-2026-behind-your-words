using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class CharacterSkillSystem : MonoBehaviour
{
    [System.Serializable]
    public class CharacterSkill
    {
        public string characterName;
        public KeyCode skillKey;
        public float maxCooldown;
        [HideInInspector] public float currentCooldown = 0f;
        [HideInInspector] public bool isDead = false;

        [Header("UI 연결")]
        public Image portraitImage;    // 캐릭터 초상화
        public Image cooldownOverlay;  // Filled Radial360 이미지
        public TMP_Text cooldownText;  // 쿨다운 숫자 텍스트
        public GameObject skillUI;     // 스킬 슬롯 전체 오브젝트 (항상 보임)
    }

    [Header("Characters (Lucas / Sofia / Mia / Liam / Elena 순)")]
    public CharacterSkill[] characters = new CharacterSkill[]
    {
        new CharacterSkill { characterName = "Lucas", skillKey = KeyCode.Alpha1, maxCooldown = 60f  },
        new CharacterSkill { characterName = "Sofia",  skillKey = KeyCode.Alpha2, maxCooldown = 180f },
        new CharacterSkill { characterName = "Mia",    skillKey = KeyCode.Alpha3, maxCooldown = 180f },
        new CharacterSkill { characterName = "Liam",   skillKey = KeyCode.Alpha4, maxCooldown = 60f  },
        new CharacterSkill { characterName = "Elena",  skillKey = KeyCode.Alpha5, maxCooldown = 60f  },
    };

    [Header("Elena Skill Settings")]
    public GameObject elenaArrowUI;

    private PlayerMovement player;
    private Warehouse[] warehouses;
    private MonsterController[] monsters;

    private void Start()
    {
        player = GetComponent<PlayerMovement>() ?? FindObjectOfType<PlayerMovement>();
        warehouses = FindObjectsOfType<Warehouse>();
        monsters = FindObjectsOfType<MonsterController>();

        // 쿨다운 오버레이/텍스트만 숨김. skillUI 자체는 항상 보임
        foreach (var c in characters)
            SetCooldownOverlayVisible(c, false);

        // 단일 파트너 스킬 모드: 마지막날 '인간'으로 고른 파트너 1명만 Q키로, 쿨 10초. 나머지는 키 없음 + 슬롯 숨김.
        ApplyPartner(Mathf.Clamp(PlayerPrefs.GetInt("byw_partner_skill", 0), 0, characters.Length - 1));
    }

    /// <summary>파트너(마지막날 인간으로 고른 인물) 스킬만 Q·쿨10초로 설정. 나머지 잠금. 런타임 변경 가능(F11 등).</summary>
    public void SetPartner(int index) => ApplyPartner(index);

    /// <summary>파트너 1명만 Q·쿨10초 + 그 슬롯 UI만 표시. 나머지 4명은 키 없음 + 슬롯 숨김(화면엔 단 한 칸).</summary>
    void ApplyPartner(int index)
    {
        if (characters == null || characters.Length == 0) return;
        index = Mathf.Clamp(index, 0, characters.Length - 1);
        PlayerPrefs.SetInt("byw_partner_skill", index);
        // (UI는 팀원 원본 구조를 그대로 둔다 — 슬롯 숨김 안 함. 키 로직만 파트너 1명 Q로.)
        for (int i = 0; i < characters.Length; i++)
        {
            bool isPartner = (i == index);
            if (isPartner) { characters[i].skillKey = KeyCode.Q; characters[i].maxCooldown = 10f; }
            else characters[i].skillKey = KeyCode.None;
        }
    }

    private void Update()
    {
        if (InputBlocker.IsBlocked) return;

        for (int i = 0; i < characters.Length; i++)
        {
            CharacterSkill c = characters[i];
            if (c.isDead) continue;

            if (c.currentCooldown > 0f)
            {
                c.currentCooldown -= Time.deltaTime;
                if (c.cooldownOverlay != null)
                    c.cooldownOverlay.fillAmount = c.currentCooldown / c.maxCooldown;
                if (c.cooldownText != null)
                    c.cooldownText.text = Mathf.CeilToInt(c.currentCooldown).ToString();

                if (c.currentCooldown <= 0f)
                {
                    c.currentCooldown = 0f;
                    // 쿨다운 끝 → 오버레이/텍스트만 숨김, skillUI는 그대로 보임
                    SetCooldownOverlayVisible(c, false);
                }
            }

            if (Input.GetKeyDown(c.skillKey))
                TryUseSkill(i);
        }
    }

    private void TryUseSkill(int index)
    {
        CharacterSkill c = characters[index];
        if (c.isDead) { Debug.Log($"{c.characterName} 사망."); return; }
        if (c.currentCooldown > 0f) { Debug.Log($"{c.characterName} 쿨다운 중 ({Mathf.CeilToInt(c.currentCooldown)}초)"); return; }

        c.currentCooldown = c.maxCooldown;
        SetCooldownOverlayVisible(c, true);
        if (c.cooldownOverlay != null) c.cooldownOverlay.fillAmount = 1f;
        if (c.cooldownText != null) c.cooldownText.text = Mathf.CeilToInt(c.maxCooldown).ToString();

        ExecuteSkill(index);
    }

    private void SetCooldownOverlayVisible(CharacterSkill c, bool visible)
    {
        if (c.cooldownOverlay != null) c.cooldownOverlay.gameObject.SetActive(visible);
        if (c.cooldownText != null) c.cooldownText.gameObject.SetActive(visible);
    }

    private void ExecuteSkill(int index)
    {
        switch (index)
        {
            case 0: StartCoroutine(LucasSkill()); break;
            case 1: SofiaSkill(); break;
            case 2: StartCoroutine(MiaSkill()); break;
            case 3: LiamSkill(); break;
            case 4: StartCoroutine(ElenaSkill()); break;
        }
    }

    private IEnumerator LucasSkill()
    {
        foreach (var w in warehouses) w.speedMultiplier = 1.2f;
        yield return new WaitForSeconds(30f);
        foreach (var w in warehouses) w.speedMultiplier = 1f;
    }

    private void SofiaSkill()
    {
        if (player != null) player.ClearAllStatusEffects();
    }

    private IEnumerator MiaSkill()
    {
        Camera mainCam = Camera.main;
        float originalFOV = mainCam.fieldOfView;
        mainCam.fieldOfView = 80f;
        Color[] originalColors = new Color[monsters.Length];
        for (int i = 0; i < monsters.Length; i++)
        {
            Renderer r = monsters[i].GetComponentInChildren<Renderer>();
            if (r != null) { originalColors[i] = r.material.color; r.material.color = Color.red; }
        }
        yield return new WaitForSeconds(15f);
        mainCam.fieldOfView = originalFOV;
        for (int i = 0; i < monsters.Length; i++)
        {
            Renderer r = monsters[i].GetComponentInChildren<Renderer>();
            if (r != null) r.material.color = originalColors[i];
        }
    }

    private void LiamSkill()
    {
        if (player != null) player.ApplyAdrenaline(1.5f, 5f);
    }

    private IEnumerator ElenaSkill()
    {
        Warehouse nearest = null;
        float minDist = float.MaxValue;
        foreach (var w in warehouses)
        {
            if (w.isCompleted) continue;
            float dist = Vector3.Distance(transform.position, w.transform.position);
            if (dist < minDist) { minDist = dist; nearest = w; }
        }
        if (nearest == null) yield break;

        if (elenaArrowUI != null) elenaArrowUI.SetActive(true);
        float elapsed = 0f;
        while (elapsed < 10f)
        {
            // 화살표 UI가 nearest 방향 가리키도록 회전
            if (elenaArrowUI != null)
            {
                Vector3 dir = nearest.transform.position - transform.position;
                dir.y = 0f;
                float angle = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                elenaArrowUI.transform.rotation = Quaternion.Euler(0f, 0f, -angle);
            }
            elapsed += Time.deltaTime;
            yield return null;
        }
        if (elenaArrowUI != null) elenaArrowUI.SetActive(false);
    }

    public void KillCharacter(string charName)
    {
        foreach (var c in characters)
        {
            if (c.characterName != charName || c.isDead) continue;
            c.isDead = true;
            c.currentCooldown = 0f;

            // 초상화 회색 처리
            if (c.portraitImage != null)
                c.portraitImage.color = new Color(0.4f, 0.4f, 0.4f, 1f);

            SetCooldownOverlayVisible(c, false);
            Debug.Log($"[{charName}] 사망 처리");
            break;
        }
    }
}