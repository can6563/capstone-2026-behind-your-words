using UnityEngine;
using UnityEngine.Video;

namespace VisualNovel
{
    /// <summary>오브젝트에 붙여 "영상 재생 → 다음 씬" 또는 "그냥 다음 씬"을 노드 하나로 거는 드롭인 컴포넌트.
    /// 인트로(StartScene), 엔딩 아웃트로, 씬↔씬 컷 전부 재사용. SceneFlow를 호출만 한다.
    /// 쓰는 법(인스펙터):
    ///   · videoClip 넣고 nextSceneName="SCENE3", playOnStart 체크 → 씬 진입 시 영상→이동.
    ///   · videoClip 비우고 nextSceneName만 → 페이드 후 바로 이동.
    ///   · triggerOnPlayerEnter 체크(+Collider isTrigger) → 플레이어가 닿으면 발동.
    ///   · 코드/버튼에서 Fire() 호출로도 발동.</summary>
    public class VideoGate : MonoBehaviour
    {
        [Header("영상(없으면 영상 없이 바로 이동)")]
        public VideoClip videoClip;

        [Header("다음 씬 이름(비우면 영상만 재생/연출만)")]
        public string nextSceneName = "";

        [Header("발동 방식")]
        [Tooltip("씬 진입(Start) 시 자동 발동 — 인트로/아웃트로용.")]
        public bool playOnStart = false;
        [Tooltip("플레이어가 트리거 콜라이더에 들어오면 발동.")]
        public bool triggerOnPlayerEnter = false;
        [Tooltip("발동 전 대기(초).")]
        public float delay = 0f;

        [Header("페이드 시간")]
        public float fade = 0.8f;

        bool fired;

        void Start()
        {
            if (playOnStart) FireDelayed();
        }

        void OnTriggerEnter(Collider other)
        {
            if (triggerOnPlayerEnter && other.CompareTag("Player")) FireDelayed();
        }

        void FireDelayed()
        {
            if (delay > 0f) Invoke(nameof(Fire), delay);
            else Fire();
        }

        /// <summary>실제 발동 — 영상 있으면 재생 후 이동, 없으면 바로 이동. 중복 방지.</summary>
        public void Fire()
        {
            if (fired) return;
            fired = true;
            if (videoClip != null) SceneFlow.PlayThenGo(videoClip, nextSceneName, fade);
            else SceneFlow.Go(nextSceneName, fade);
        }
    }
}
