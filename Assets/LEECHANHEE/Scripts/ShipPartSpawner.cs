using System.Text;
using UnityEngine;

namespace VisualNovel
{
    /// <summary>핵심 '배 부품' 스폰 — 선착장(C03_LIAM) 제외 4장소에, 매일 1개씩 랜덤 장소에 생성.
    /// 한 장소엔 1개만(무중복). 게임 시작 시 (장소→부품, 장소→생성일) 랜덤 배정을 한 번 정해 PlayerPrefs에 고정.
    /// 도착한 장소에 배정된 부품이 있고 생성일 ≤ 현재일이며 아직 안 주웠으면 스폰(팀 모델 클론).
    /// 줍기는 ConsumableSlotItem 재사용(TryAddItem→ItemManager hasEnginePart 등 + 수집기록=리스폰X). 핵심템이라 NPC 근방.</summary>
    public class ShipPartSpawner : MonoBehaviour
    {
        [Tooltip("배 부품 4종의 팀 모델 이름(Items/ 아래). 인덱스=part 0~3.")]
        public string[] partTemplates = { "Engine", "FuelTank", "CommEquipment", "RouteMap" };
        public string spawnLocKey = "byw_spawn_loc";
        [Tooltip("핵심템이라 NPC 바로 근방(같은 땅) — 흩뿌릴 반경(작게).")]
        public float spreadRadius = 4f;

        // 선착장(C03_LIAM) 제외 4장소.
        static readonly string[] NonDockChars = { "C01_SOFIA", "C02_ELENA", "C04_MIA", "C05_KAI" };
        static readonly string[] NonDockSites = { "NurseSitePoint", "EcologistSitePoint", "CartographerSitePoint", "FireFighterSitePoint" };

        void Start()
        {
            EnsureAssignment();
            var gs = Object.FindObjectOfType<GameSession>();
            int day = gs != null ? gs.day : 1;
            int idx = System.Array.IndexOf(NonDockChars, PlayerPrefs.GetString(spawnLocKey, ""));
            if (idx < 0) return;   // 선착장/비핵심 장소 → 배 부품 없음

            int part = PlayerPrefs.GetInt(AKey(idx) + "_part", -1);
            int sday = PlayerPrefs.GetInt(AKey(idx) + "_day", 99);
            if (part < 0 || sday > day) return;          // 아직 생성일 안 됨
            string collectedKey = "byw_shippart_" + part;
            if (PlayerPrefs.GetInt(collectedKey, 0) == 1) return;   // 이미 주움
            SpawnPart(idx, part, collectedKey);
        }

        static readonly string[] PartKor = { "엔진부품", "연료탱크", "통신장비", "항로지도" };
        static readonly string[] LocKor = { "소피아(병원)", "엘레나(숲)", "미아(산)", "카이(벙커)" };

        /// <summary>F8 개발자용: 그날 어느 장소에 어떤 배 부품이 뜨는지 한 줄. 없으면 "".</summary>
        public static string ShipForDay(int day)
        {
            EnsureAssignment();
            for (int i = 0; i < 4; i++)
            {
                if (PlayerPrefs.GetInt(AKey(i) + "_day", -1) != day) continue;
                int part = PlayerPrefs.GetInt(AKey(i) + "_part", -1);
                if (part < 0) return "";
                bool got = PlayerPrefs.GetInt("byw_shippart_" + part, 0) == 1;
                return $"{PartKor[part]}@{LocKor[i]}{(got ? "✓" : "")}";
            }
            return "—";
        }

        // (장소→부품, 장소→생성일) 랜덤 배정 1회 고정.
        static void EnsureAssignment()
        {
            if (PlayerPrefs.GetInt("byw_shippart_assigned", 0) == 1) return;
            int[] partsPerm = Shuffle(new[] { 0, 1, 2, 3 });
            int[] daysPerm = Shuffle(new[] { 1, 2, 3, 4 });
            for (int i = 0; i < 4; i++)
            {
                PlayerPrefs.SetInt(AKey(i) + "_part", partsPerm[i]);
                PlayerPrefs.SetInt(AKey(i) + "_day", daysPerm[i]);
            }
            PlayerPrefs.SetInt("byw_shippart_assigned", 1);
            PlayerPrefs.Save();
            Debug.Log($"[ShipPart] 배정: " +
                $"{NonDockChars[0]}=p{partsPerm[0]}d{daysPerm[0]} / {NonDockChars[1]}=p{partsPerm[1]}d{daysPerm[1]} / " +
                $"{NonDockChars[2]}=p{partsPerm[2]}d{daysPerm[2]} / {NonDockChars[3]}=p{partsPerm[3]}d{daysPerm[3]}");
        }

        static string AKey(int locIdx) => "byw_shippart_loc" + locIdx;

        /// <summary>새 게임: 배부품 배정 + 수집기록 전부 삭제 → 다음 게임에 새로 배정·스폰되게.</summary>
        public static void ResetAssignment()
        {
            PlayerPrefs.DeleteKey("byw_shippart_assigned");
            for (int i = 0; i < 4; i++) { PlayerPrefs.DeleteKey(AKey(i) + "_part"); PlayerPrefs.DeleteKey(AKey(i) + "_day"); }
            for (int part = 0; part < 4; part++) PlayerPrefs.DeleteKey("byw_shippart_" + part);
            PlayerPrefs.Save();
        }

        static int[] Shuffle(int[] a)
        {
            for (int i = a.Length - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                int t = a[i]; a[i] = a[j]; a[j] = t;
            }
            return a;
        }

        void SpawnPart(int locIdx, int part, string collectedKey)
        {
            if (part < 0 || part >= partTemplates.Length) return;
            var template = GameObject.Find("Items/" + partTemplates[part]);
            if (template == null) { Debug.LogWarning($"[ShipPart] 템플릿 없음 Items/{partTemplates[part]}"); return; }
            var center = FindPoint(NonDockSites[locIdx]);
            if (center == null) return;

            var go = Instantiate(template);
            go.name = "ShipPart_" + part;
            go.SetActive(true);
            // 장소 안 랜덤 위치(미니맵 점으로 찾는 재미). NPC와 같은 땅(SitePoint.y) 공유.
            Random.InitState(part * 104729 + 7);
            Vector2 off = Random.insideUnitCircle * spreadRadius;
            Vector3 pos = center.position + new Vector3(off.x, 0f, off.y);
            pos.y = center.position.y + 0.5f;
            go.transform.position = pos;

            var wi = go.GetComponent<WorldItem>();
            ItemData data = wi != null ? wi.itemData : null;
            // 클론에 남은 팀 상호작용 컴포넌트(WorldItem/ConsumableItem)를 자식까지 싹 제거 — F 줍기 충돌 방지.
            foreach (var w in go.GetComponentsInChildren<WorldItem>(true)) { if (data == null) data = w.itemData; Destroy(w); }
            foreach (var c in go.GetComponentsInChildren<ConsumableItem>(true)) Destroy(c);
            var slot = go.AddComponent<ConsumableSlotItem>();
            slot.itemData = data;
            slot.collectedKey = collectedKey;
            if (go.GetComponent<ItemSpin>() == null) go.AddComponent<ItemSpin>();
            if (go.GetComponent<Collider>() == null) go.AddComponent<BoxCollider>();
            var mk = go.AddComponent<MinimapMarker>(); mk.color = new Color(0.3f, 0.6f, 1f);   // 파랑 = 핵심 부품
            Debug.Log($"[ShipPart] {NonDockChars[locIdx]} 장소에 부품 {part}({partTemplates[part]}) 스폰 {pos}");
        }

        static Transform FindPoint(string n)
        {
            if (string.IsNullOrEmpty(n)) return null;
            var go = GameObject.Find("NPCmovePoint/" + n);
            return go != null ? go.transform : null;
        }
    }
}
