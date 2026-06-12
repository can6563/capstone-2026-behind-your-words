using UnityEngine;
using UnityEngine.UI;

namespace VisualNovel
{
    /// <summary>근접 반경 안에서 '가장 가까운' 상호작용 대상(아이템/NPC)을 찾아 — 그게 F로 처리될 대상이다 —
    ///  ① 아이템이면 청록 발광 테두리(상호작용 가능 색)를 켜고
    ///  ② 화면 하단에 "[F] 줍기/대화 · 이름" 프롬프트를 띄운다.
    /// 실제 줍기/대화는 저쪽 ItemManager(F + OverlapSphere → nearest IInteractable.Interact)가 한다.
    /// 플레이어에 붙인다. InputBlocker(대화/모달) 중엔 끈다.</summary>
    public class CrosshairInteractor : MonoBehaviour
    {
        [Tooltip("이 반경 안의 아이템/NPC를 인식. ItemManager F 줍기 반경(3m)과 맞춘다.")]
        public float radius = 3f;
        [Tooltip("레이어 필터(기본 전부).")]
        public LayerMask mask = ~0;
        [Tooltip("상호작용 가능할 때 아이템에 입힐 색(청록 발광 = '집을 수 있음').")]
        public Color itemHighlight = new Color(0.3f, 1f, 0.65f, 1f);

        IInteractable current;
        GameObject currentGo;
        Renderer[] curRenderers;
        MaterialPropertyBlock mpb;
        readonly Collider[] hits = new Collider[32];
        GameSession session;

        Text promptText;
        CanvasGroup promptGroup;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        void Awake() { mpb = new MaterialPropertyBlock(); BuildPrompt(); }

        void Update()
        {
            if (InputBlocker.IsBlocked) { ClearHighlight(); ShowPrompt(null); return; }

            // 반경 안에서 가장 가까운 IInteractable = F로 처리될 대상.
            IInteractable nearest = null; GameObject go = null; float best = float.MaxValue;
            int n = Physics.OverlapSphereNonAlloc(transform.position, radius, hits, mask, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                if (hits[i] == null) continue;
                var it = hits[i].GetComponentInParent<IInteractable>();
                if (it == null) continue;
                float d = (hits[i].transform.position - transform.position).sqrMagnitude;
                if (d < best) { best = d; nearest = it; go = (it as MonoBehaviour) != null ? ((MonoBehaviour)it).gameObject : null; }
            }

            if (!ReferenceEquals(nearest, current))
            {
                ClearHighlight();
                current = nearest; currentGo = go;
                // 아이템만 테두리 발광. NPC는 캐릭터가 통째로 물드는 게 어색해 프롬프트로만 안내.
                if (go != null && !(nearest is NpcInteractable)) ApplyHighlight(go);
            }

            ShowPrompt(current);
        }

        // ── 하이라이트(아이템 발광 틴트) ──
        void ApplyHighlight(GameObject go)
        {
            curRenderers = go.GetComponentsInChildren<Renderer>();
            foreach (var r in curRenderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(mpb);
                mpb.SetColor(BaseColorId, itemHighlight);
                mpb.SetColor(ColorId, itemHighlight);
                mpb.SetColor(EmissionId, itemHighlight * 2.5f);
                r.SetPropertyBlock(mpb);
            }
        }

        void ClearHighlight()
        {
            if (curRenderers != null)
                foreach (var r in curRenderers)
                    if (r != null) r.SetPropertyBlock(null);
            curRenderers = null;
        }

        // ── 화면 프롬프트 ──
        void ShowPrompt(IInteractable it)
        {
            if (promptGroup == null) return;
            if (it == null) { promptGroup.alpha = 0f; return; }
            promptGroup.alpha = 1f;
            promptText.text = BuildLabel(it, currentGo);
        }

        string BuildLabel(IInteractable it, GameObject go)
        {
            if (it is NpcInteractable npc)
            {
                string nm = NameOf(npc.characterId);
                return string.IsNullOrEmpty(nm) ? "[F] 대화" : $"[F] 대화 · {nm}";
            }
            if (go != null)
            {
                var wi = go.GetComponent<WorldItem>();
                if (wi != null && wi.itemData != null) return $"[F] 줍기 · {wi.itemData.itemName}";
                if (go.GetComponent<TraumaClueItem>() != null) return "[F] 줍기 · 단서";
            }
            return "[F] 상호작용";
        }

        string NameOf(string characterId)
        {
            if (string.IsNullOrEmpty(characterId)) return null;
            if (session == null) session = Object.FindObjectOfType<GameSession>();
            var s = session != null ? session.Get(characterId) : null;
            return s != null ? s.displayName : null;
        }

        void BuildPrompt()
        {
            var canvasGO = new GameObject("InteractPrompt_Canvas");
            canvasGO.transform.SetParent(transform, false);
            var canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 90;   // 대화/인벤보다 아래
            var scaler = canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);

            var go = new GameObject("Prompt", typeof(RectTransform));
            go.transform.SetParent(canvasGO.transform, false);
            promptGroup = go.AddComponent<CanvasGroup>();
            promptGroup.alpha = 0f;
            var bg = go.AddComponent<Image>();
            bg.color = new Color(0.05f, 0.07f, 0.09f, 0.82f);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(560, 76);
            rt.anchoredPosition = new Vector2(0, 180);

            var tGO = new GameObject("Text", typeof(RectTransform));
            tGO.transform.SetParent(go.transform, false);
            promptText = tGO.AddComponent<Text>();
            promptText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
            promptText.fontSize = 30;
            promptText.fontStyle = FontStyle.Bold;
            promptText.alignment = TextAnchor.MiddleCenter;
            promptText.color = new Color(0.4f, 1f, 0.7f);   // 상호작용 가능 = 청록
            promptText.raycastTarget = false;
            var trt = tGO.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
        }

        void OnDisable() { ClearHighlight(); if (promptGroup != null) promptGroup.alpha = 0f; }
    }
}
