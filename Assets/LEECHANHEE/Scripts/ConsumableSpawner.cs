using System.Text;
using UnityEngine;

namespace VisualNovel
{
    /// <summary>소비(사용) 아이템 스폰 — scene3 탈출에 쓸 소모품. F로 줍는다. 팀의 Items/ 소비 오브젝트(모델)를 클론.
    /// · SCENE2(장소): 5장소에 4일에 걸쳐 총 10개(일차별 2,2,3,3). 장소·종류 고루. 도착한 장소의, 그날까지 미수집분만 스폰.
    /// · 저택(SCENE1): 종류 고루 5개를 이 오브젝트 주변에 랜덤 스폰.
    /// 주운 슬롯은 PlayerPrefs로 기록 → 리스폰 X. 위치는 시드 고정 랜덤(리로드해도 안 튐) + 지면.</summary>
    public class ConsumableSpawner : MonoBehaviour
    {
        public enum Mode { Scene2Locations, Mansion }
        [Tooltip("Scene2Locations=장소별 10개(4일), Mansion=저택 랜덤 5개.")]
        public Mode mode = Mode.Scene2Locations;

        [Tooltip("팀 소비 오브젝트 이름(Items/ 아래). 인덱스=type 0~3.")]
        public string[] templateNames = { "Adrenaline", "FirstAidKit", "Flashbang", "NoiseBomb" };
        [Tooltip("5장소 SitePoint 이름(인덱스=loc 0~4).")]
        public string[] sitePoints = { "NurseSitePoint", "EcologistSitePoint", "ShipEngineerSitePoint", "CartographerSitePoint", "FireFighterSitePoint" };
        public string spawnLocKey = "byw_spawn_loc";
        [Tooltip("아이템을 중심에서 흩뿌릴 반경(반경 리시 안 — 걸어갈 수 있는 곳에 보장).")]
        public float spreadRadius = 30f;

        // SCENE2 슬롯 10개: (day, loc, type). 일차합 2,2,3,3 / 장소합 각 2 / 종류 3,3,2,2.
        static readonly int[,] Scene2Slots =
        {
            {1,0,0},{1,1,1},{2,2,2},{2,3,3},{3,4,0},{3,0,1},{3,1,2},{4,2,3},{4,3,0},{4,4,1}
        };
        // 저택 5개 종류(고루 + 1).
        static readonly int[] MansionTypes = { 0, 1, 2, 3, 0 };

        void Start()
        {
            var gs = Object.FindObjectOfType<GameSession>();
            int day = gs != null ? gs.day : 1;
            if (mode == Mode.Scene2Locations) SpawnScene2(day);
            else SpawnMansion();
        }

        static readonly string[] TypeKor = { "아드레날린", "구급키트", "섬광탄", "소음탄" };
        static readonly string[] LocKor = { "소피아", "엘레나", "리암", "미아", "카이" };  // loc 0~4

        /// <summary>F8: 그날 소비 아이템 분포(장소-종류) 한 줄.</summary>
        public static string ConsumesForDay(int day)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < Scene2Slots.GetLength(0); i++)
            {
                if (Scene2Slots[i, 0] != day) continue;
                bool got = PlayerPrefs.GetInt("byw_consume_s2_" + i, 0) == 1;
                sb.Append($"{LocKor[Scene2Slots[i, 1]]}-{TypeKor[Scene2Slots[i, 2]]}{(got ? "✓" : "")} ");
            }
            return sb.ToString().TrimEnd();
        }

        /// <summary>새 게임: 소비 아이템 수집기록 전부 삭제 → 다시 스폰되게.</summary>
        public static void ResetCollected()
        {
            for (int i = 0; i < Scene2Slots.GetLength(0); i++) PlayerPrefs.DeleteKey("byw_consume_s2_" + i);
            for (int i = 0; i < MansionTypes.Length; i++) PlayerPrefs.DeleteKey("byw_consume_man_" + i);
            PlayerPrefs.Save();
        }

        public static string MansionReport()
        {
            var sb = new StringBuilder("저택소비: ");
            for (int i = 0; i < MansionTypes.Length; i++)
            {
                bool got = PlayerPrefs.GetInt("byw_consume_man_" + i, 0) == 1;
                sb.Append($"{TypeKor[MansionTypes[i]]}{(got ? "✓" : "")} ");
            }
            return sb.ToString().TrimEnd();
        }

        void SpawnScene2(int day)
        {
            int loc = LocIndex(PlayerPrefs.GetString(spawnLocKey, ""));
            if (loc < 0) return;
            var center = FindPoint(loc < sitePoints.Length ? sitePoints[loc] : null);
            if (center == null) return;
            for (int i = 0; i < Scene2Slots.GetLength(0); i++)
            {
                int sDay = Scene2Slots[i, 0], sLoc = Scene2Slots[i, 1], sType = Scene2Slots[i, 2];
                if (sLoc != loc || sDay > day) continue;
                string key = "byw_consume_s2_" + i;
                if (PlayerPrefs.GetInt(key, 0) == 1) continue;   // 이미 주움
                SpawnOne(sType, center.position, i, key);
            }
        }

        void SpawnMansion()
        {
            for (int i = 0; i < MansionTypes.Length; i++)
            {
                string key = "byw_consume_man_" + i;
                if (PlayerPrefs.GetInt(key, 0) == 1) continue;
                SpawnOne(MansionTypes[i], transform.position, 1000 + i, key);
            }
        }

        void SpawnOne(int type, Vector3 center, int seed, string key)
        {
            var template = FindTemplate(type);
            if (template == null) { Debug.LogWarning($"[Consumable] 템플릿 없음 type={type}"); return; }

            var go = Instantiate(template);
            go.name = "Consumable_" + type + "_" + seed;
            go.SetActive(true);

            // 시드 고정 랜덤 오프셋(리로드해도 같은 자리) + 지면.
            Random.InitState(seed * 7919 + 13);
            Vector2 off = Random.insideUnitCircle * spreadRadius;
            Vector3 pos = center + new Vector3(off.x, 0f, off.y);
            if (Physics.Raycast(pos + Vector3.up * 6f, Vector3.down, out var hit, 12f) && Mathf.Abs(hit.point.y - center.y) <= 4f)
                pos.y = hit.point.y + 0.5f;
            else pos.y = center.y + 0.5f;
            go.transform.position = pos;

            // 팀 상호작용 컴포넌트(ConsumableItem/WorldItem) 자식까지 싹 떼고 내 슬롯 아이템만 — F 줍기 충돌 방지.
            var ci = go.GetComponent<ConsumableItem>();
            ItemData data = ci != null ? ci.itemData : null;
            foreach (var c in go.GetComponentsInChildren<ConsumableItem>(true)) { if (data == null) data = c.itemData; Destroy(c); }
            foreach (var w in go.GetComponentsInChildren<WorldItem>(true)) Destroy(w);
            var slot = go.AddComponent<ConsumableSlotItem>();
            slot.itemData = data;
            slot.collectedKey = key;
            if (go.GetComponent<ItemSpin>() == null) go.AddComponent<ItemSpin>();
            // 콜라이더 없으면(레이캐스트/줍기용) 박스 추가.
            if (go.GetComponent<Collider>() == null) go.AddComponent<BoxCollider>();
            // 소비품은 서브 오브젝트 → 미니맵 표시 안 함(핵심 배 부품만 미니맵에). 찾는 재미 ↑.
        }

        GameObject FindTemplate(int type)
        {
            if (type < 0 || type >= templateNames.Length) return null;
            return GameObject.Find("Items/" + templateNames[type]);
        }
        static Transform FindPoint(string n)
        {
            if (string.IsNullOrEmpty(n)) return null;
            var go = GameObject.Find("NPCmovePoint/" + n);
            return go != null ? go.transform : null;
        }
        static int LocIndex(string id)
        {
            switch (id)
            {
                case "C01_SOFIA": return 0;
                case "C02_ELENA": return 1;
                case "C03_LIAM": return 2;
                case "C04_MIA": return 3;
                case "C05_KAI": return 4;
                default: return -1;
            }
        }
    }
}
