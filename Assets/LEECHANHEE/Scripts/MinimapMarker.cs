using UnityEngine;

namespace VisualNovel
{
    /// <summary>이 오브젝트(아이템) 위에 미니맵용 '점'(납작한 disc)을 띄운다. 탑다운 미니맵 카메라가 점으로 본다.
    /// 팀 플레이어 마커(MinimapIcon)와 같은 레이어를 써서 미니맵엔 보이고 1인칭 화면엔 안 거슬리게 한다.
    /// disc는 별도 오브젝트(아이템 스케일 영향 안 받게) — 아이템 위치를 따라가고, 아이템 파괴 시 같이 사라진다.</summary>
    public class MinimapMarker : MonoBehaviour
    {
        [Tooltip("미니맵 점 색(배 부품=파랑, 소비=노랑 등).")]
        public Color color = new Color(0.3f, 0.6f, 1f);
        [Tooltip("점 크기(월드).")]
        public float worldSize = 4f;
        [Tooltip("아이템 위로 띄울 높이(미니맵 카메라가 보게).")]
        public float heightAbove = 12f;

        GameObject marker;
        Transform markerT;

        void Start()
        {
            marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            marker.name = "MinimapDot";
            var col = marker.GetComponent<Collider>();
            if (col != null) Destroy(col);
            marker.transform.localScale = new Vector3(worldSize, worldSize, 0.1f);   // 납작한 disc

            var r = marker.GetComponent<Renderer>();
            if (r != null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                var mat = new Material(sh);
                mat.color = color;
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color * 3f);
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }

            // 'Minimap' 레이어로 직접 지정 → 미니맵 카메라만 렌더, 메인(1인칭) 카메라는 이 레이어를 제외 → 3D 화면엔 안 보인다.
            // (이전엔 MinimapIcon 오브젝트를 못 찾으면 Default로 남아 3D에 보였음.)
            int mmLayer = LayerMask.NameToLayer("Minimap");
            if (mmLayer >= 0)
                marker.layer = mmLayer;
            else
            {
                var icon = GameObject.Find("MinimapIcon");   // 폴백
                if (icon != null) marker.layer = icon.layer;
            }

            markerT = marker.transform;
        }

        void LateUpdate()
        {
            if (markerT == null) return;
            markerT.position = new Vector3(transform.position.x, transform.position.y + heightAbove, transform.position.z);
            markerT.rotation = Quaternion.Euler(90f, 0f, 0f);   // 위를 향한 납작한 면
        }

        void OnDestroy() { if (marker != null) Destroy(marker); }
    }
}
