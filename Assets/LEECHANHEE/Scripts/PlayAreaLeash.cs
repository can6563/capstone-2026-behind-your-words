using UnityEngine;

namespace VisualNovel
{
    /// <summary>현재 장소 '공간 한정' — 플레이어를 center 중심 radius(m) 안으로 가둔다(보이지 않는 원형 경계).
    /// 투명 벽 박스를 일일이 안 깔아도 됨. SceneArrivalWarp가 워프할 때마다 Set(player, center, radius)로 갱신.
    /// 수평(XZ)만 제한 — 높이는 자유. 경계에 닿으면 그 가장자리를 따라 미끄러진다. USER 친화적.
    /// 같은 오브젝트(VN_ArrivalWarp)에 SceneArrivalWarp가 자동으로 붙인다. 씬뷰에서 파란 원 = 허용 범위.</summary>
    public class PlayAreaLeash : MonoBehaviour
    {
        public Transform player;
        public Vector3 center;
        public float radius = 18f;
        public bool active = false;

        public void Set(Transform p, Vector3 c, float r)
        {
            player = p; center = c; radius = Mathf.Max(1f, r); active = true;
        }

        public void Clear() { active = false; }

        void LateUpdate()
        {
            if (!active || player == null) return;
            Vector3 p = player.position;
            float dx = p.x - center.x, dz = p.z - center.z;
            float d2 = dx * dx + dz * dz;
            if (d2 <= radius * radius) return;            // 안에 있으면 그대로.

            float d = Mathf.Sqrt(d2);
            float nx = dx / d, nz = dz / d;               // 중심→플레이어 수평 방향(단위)
            Vector3 clamped = new Vector3(center.x + nx * radius, p.y, center.z + nz * radius);

            var rb = player.GetComponent<Rigidbody>();
            if (rb != null)
            {
                // 경계 바깥으로 향하는 속도 성분 제거 → 떨림 없이 가장자리에서 멈추고 옆으로 미끄러짐.
                Vector3 v = rb.velocity;
                float outward = v.x * nx + v.z * nz;
                if (outward > 0f) { v.x -= outward * nx; v.z -= outward * nz; rb.velocity = v; }
                rb.position = clamped;
            }
            player.position = clamped;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.6f);
            Vector3 c = active ? center : transform.position;
            Vector3 prev = c + new Vector3(radius, 0, 0);
            for (int i = 1; i <= 48; i++)
            {
                float a = i / 48f * Mathf.PI * 2f;
                Vector3 next = c + new Vector3(Mathf.Cos(a) * radius, 0, Mathf.Sin(a) * radius);
                Gizmos.DrawLine(prev, next); prev = next;
            }
        }
    }
}
