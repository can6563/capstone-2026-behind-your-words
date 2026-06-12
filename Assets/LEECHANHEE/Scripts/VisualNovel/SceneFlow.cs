using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

namespace VisualNovel
{
    /// <summary>씬 전환 + 인트로/엔딩 영상 재생을 한 곳에서 처리하는 허브(자동 생성 싱글톤).
    /// 어디서든 코드 한 줄로:
    ///   · SceneFlow.Go("SCENE3");                         // 페이드 후 씬 이동
    ///   · SceneFlow.PlayThenGo(clip, "SCENE3");           // 풀스크린 영상 재생 → 끝나면 씬 이동
    ///   · SceneFlow.PlayThenGo(clip, null);               // 영상만(엔딩 연출) — 이동 안 함
    /// 영상 재생은 런타임에 풀스크린 Canvas+RawImage+VideoPlayer를 만들어 띄운다(에셋 세팅 불필요).
    /// Enter/Space/Esc로 스킵 가능(테스트 편의). ScreenFader 있으면 페이드 연동.</summary>
    public class SceneFlow : MonoBehaviour
    {
        static SceneFlow _inst;
        public static SceneFlow Instance
        {
            get
            {
                if (_inst == null)
                {
                    var go = new GameObject("[SceneFlow]");
                    _inst = go.AddComponent<SceneFlow>();
                    DontDestroyOnLoad(go);
                }
                return _inst;
            }
        }

        /// <summary>페이드(있으면) 후 씬 로드. sceneName 비면 아무것도 안 함.</summary>
        public static void Go(string sceneName, float fade = 0.8f)
        {
            if (string.IsNullOrEmpty(sceneName)) return;
            Instance.StartCoroutine(Instance.GoRoutine(sceneName, fade));
        }

        /// <summary>풀스크린 영상 재생 → (끝나거나 스킵 시) 페이드 → nextScene 로드(비면 영상만).</summary>
        public static void PlayThenGo(VideoClip clip, string nextScene, float fade = 0.8f)
        {
            if (clip == null) { Go(nextScene, fade); return; }
            Instance.StartCoroutine(Instance.PlayRoutine(clip, nextScene, fade));
        }

        IEnumerator GoRoutine(string scene, float fade)
        {
            yield return Fade(true, fade);
            SceneManager.LoadScene(scene);
        }

        IEnumerator PlayRoutine(VideoClip clip, string nextScene, float fade)
        {
            // 영상 들어오며 화면 잠깐 검게
            yield return Fade(true, 0.3f);

            // 풀스크린 Canvas + RawImage + RenderTexture + VideoPlayer 동적 생성
            var canvasGO = new GameObject("[VideoCanvas]");
            DontDestroyOnLoad(canvasGO);
            var canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32760;
            canvasGO.AddComponent<CanvasScaler>();

            // 검은 배경(레터박스)
            var bg = new GameObject("BG").AddComponent<Image>();
            bg.transform.SetParent(canvasGO.transform, false);
            bg.color = Color.black;
            Stretch(bg.rectTransform);

            var raw = new GameObject("Raw").AddComponent<RawImage>();
            raw.transform.SetParent(canvasGO.transform, false);
            Stretch(raw.rectTransform);

            int w = clip.width > 0 ? (int)clip.width : 1920;
            int h = clip.height > 0 ? (int)clip.height : 1080;
            var rtex = new RenderTexture(w, h, 0);
            raw.texture = rtex;

            var vpGO = new GameObject("VP");
            DontDestroyOnLoad(vpGO);
            var vp = vpGO.AddComponent<VideoPlayer>();
            vp.playOnAwake = false;
            vp.isLooping = false;
            vp.renderMode = VideoRenderMode.RenderTexture;
            vp.targetTexture = rtex;
            vp.clip = clip;
            vp.audioOutputMode = VideoAudioOutputMode.Direct;

            bool done = false;
            vp.loopPointReached += _ => done = true;
            vp.Prepare();
            float guard = 0f;
            while (!vp.isPrepared && guard < 5f) { guard += Time.unscaledDeltaTime; yield return null; }

            // 화면 다시 밝게 → 영상 보이게
            yield return Fade(false, 0.3f);

            vp.Play();
            while (!done)
            {
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Escape))
                    break;   // 스킵
                yield return null;
            }

            yield return Fade(true, fade);

            if (rtex != null) rtex.Release();
            Destroy(canvasGO);
            Destroy(vpGO);

            if (!string.IsNullOrEmpty(nextScene))
                SceneManager.LoadScene(nextScene);
            else
                yield return Fade(false, fade);   // 영상만이면 다시 밝게
        }

        IEnumerator Fade(bool toBlack, float dur)
        {
            if (ScreenFader.Instance != null)
                yield return toBlack ? ScreenFader.Instance.FadeIn(dur) : ScreenFader.Instance.FadeOut(dur);
            else
                yield return null;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }
    }
}
