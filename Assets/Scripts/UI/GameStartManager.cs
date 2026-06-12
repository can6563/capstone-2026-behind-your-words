using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using UnityEngine.SceneManagement;

public class GameStartManager : MonoBehaviour
{
    [Header("Title Screen")]
    public CanvasGroup titleGroup;

    [Header("Video")]
    public VideoPlayer introVideo;
    public RawImage videoDisplay;

    [Header("Spawn")]
    public Transform spawnPoint;
    public GameObject player;

    [Header("UI Groups")]
    public GameObject minimapUI;
    public GameObject[] hideOnStart;

    [Header("Fade Settings")]
    public float titleFadeDuration = 1.5f;
    public float blackoutFadeDuration = 1.0f;

    [Header("Tutorial (선택 — 연결 시 인게임 진입 전 튜토리얼 게이트)")]
    [Tooltip("TutorialManager 붙은 패널. 연결하면 검은화면 걷힌 뒤 튜토리얼 열고, 닫힐 때까지 대기 후 진행.")]
    public GameObject tutorialPanel;
    [Tooltip("튜토리얼 닫힌 뒤 시작할 에이바 인트로. 연결 시 이 컴포넌트의 autoStartOnPlay는 꺼두세요(중복 시작 방지).")]
    public VisualNovel.IntroAvaFlow introAvaFlow;

    [Header("Scene Flow (멀티씬)")]
    [Tooltip("켜면 타이틀+Enter+인트로영상(의식)을 한다. 게임씬(SCENE1/2/3)은 꺼서 초기화만 → 회색·UI 문제 없이 바로 게임.")]
    public bool playCeremony = true;
    [Tooltip("의식이 끝나면 로드할 씬 이름(StartScene 전용, 예: SCENE1). 비우면 이 씬에서 바로 게임 시작.")]
    public string loadSceneAfterCeremony = "";

    private void Start()
    {
        Time.timeScale = 0f;

        // 모든 인게임 UI 숨김
        if (minimapUI != null) minimapUI.SetActive(false);
        foreach (var ui in hideOnStart) if (ui != null) ui.SetActive(false);

        if (titleGroup != null) titleGroup.alpha = 0f;
        if (videoDisplay != null) videoDisplay.gameObject.SetActive(false);

        SetPlayerControl(false);

        // 의식(StartScene) vs 초기화만(게임씬) 분기
        if (playCeremony) StartCoroutine(StartSequence());
        else StartCoroutine(InitGameplayOnly());
    }

    // =============================================
    // 전체 흐름: 검은 화면 → 타이틀 → 영상 → 검은 화면 → 스폰 → 인게임
    // =============================================
    private IEnumerator StartSequence()
    {
        // 화면을 처음엔 검게
        yield return ScreenFader.Instance.FadeIn(0.01f);

        // 검은 상태에서 타이틀 페이드 인 준비
        yield return ScreenFader.Instance.FadeOut(blackoutFadeDuration);

        // 타이틀 텍스트 페이드 인
        if (titleGroup != null)
            yield return FadeCanvasGroup(titleGroup, 0f, 1f, titleFadeDuration);

        // Enter 입력 대기
        yield return new WaitUntil(() => Input.GetKeyDown(KeyCode.Return));

        // 타이틀 페이드 아웃
        if (titleGroup != null)
            yield return FadeCanvasGroup(titleGroup, 1f, 0f, titleFadeDuration * 0.5f);

        // 영상 재생
        yield return PlayIntroVideo();

        // 영상 표시 끄기(마지막 프레임이 남지 않게)
        if (videoDisplay != null) videoDisplay.gameObject.SetActive(false);

        // 튜토리얼은 StartScene에서 안 띄운다 — 영상 끝나면 바로 SCENE1로. (튜토리얼은 SCENE1 부트스트랩이 에이바 대화 직전에 슬라이드로 띄움)
        // 검은 화면 페이드 인
        yield return ScreenFader.Instance.FadeIn(blackoutFadeDuration);

        // StartScene이면 다음 씬 로드(여기서 게임 초기화 안 함), 아니면 이 씬에서 초기화
        if (!string.IsNullOrEmpty(loadSceneAfterCeremony))
        {
            SceneManager.LoadScene(loadSceneAfterCeremony);
            yield break;
        }
        yield return InitGameplay();
    }

    // 의식 없이 바로 게임 초기화(게임씬 SCENE1/2/3 진입용): 검은 화면에서 시작 → 초기화
    private IEnumerator InitGameplayOnly()
    {
        if (ScreenFader.Instance != null) yield return ScreenFader.Instance.FadeIn(0.01f);
        yield return InitGameplay();
    }

    // 게임 초기화만: 스폰·미니맵·timeScale·화면 등장·조작 ON. (의식과 분리)
    private IEnumerator InitGameplay()
    {
        // 영상 표시 끔
        if (videoDisplay != null) videoDisplay.gameObject.SetActive(false);

        // 검은 화면 상태에서 플레이어 이동
        TeleportPlayerToSpawn();

        // 미니맵 켜기
        if (minimapUI != null) minimapUI.SetActive(true);

        Time.timeScale = 1f;

        // 기본 BGM (SCENE1·SCENE2 공통)
        if (AudioManager.Instance != null) AudioManager.Instance.OnEnterScene1Or2();

        // 페이드 아웃 (인게임 화면 등장)
        if (ScreenFader.Instance != null) yield return ScreenFader.Instance.FadeOut(blackoutFadeDuration);

        // 튜토리얼 게이트(선택) — 게임씬에서 바로 시작(playCeremony=false)할 때만 의미. StartScene은 StartSequence에서 이미 띄움.
        yield return RunTutorialGate();

        // 플레이어 조작 활성화
        SetPlayerControl(true);

        // 튜토리얼 끝 → 에이바 인트로 시작(연결 시). introAvaFlow.autoStartOnPlay는 꺼둘 것(중복 방지).
        if (introAvaFlow != null) introAvaFlow.BeginIntro();

        Debug.Log("[GameStart] 인게임 진입 완료");
    }

    // 튜토리얼 게이트: tutorialPanel(TutorialManager) 연결 시 열고, 닫힐 때까지 대기. 미연결이면 즉시 통과.
    private IEnumerator RunTutorialGate()
    {
        if (tutorialPanel == null) yield break;
        var tm = tutorialPanel.GetComponent<TutorialManager>();
        if (tm == null) yield break;
        bool done = false;
        System.Action handler = null;
        handler = () => { done = true; tm.OnTutorialClosed -= handler; };
        tm.OnTutorialClosed += handler;
        tm.OpenTutorial();
        yield return new WaitUntil(() => done);
    }

    // =============================================
    // 영상 재생 (Prepare → Play → 종료 이벤트 대기)
    // =============================================
    private IEnumerator PlayIntroVideo()
    {
        if (introVideo == null) yield break;

        videoDisplay.gameObject.SetActive(true);

        bool finished = false;
        introVideo.loopPointReached += (_) => finished = true;

        introVideo.Prepare();
        yield return new WaitUntil(() => introVideo.isPrepared);

        introVideo.Play();
        yield return new WaitUntil(() => finished);
    }

    // =============================================
    // 플레이어를 스폰 포인트로 이동
    // =============================================
    private void TeleportPlayerToSpawn()
    {
        if (player == null || spawnPoint == null) return;

        // Rigidbody가 있으면 velocity 초기화하고 이동
        Rigidbody rb = player.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.position = spawnPoint.position;
        }

        player.transform.position = spawnPoint.position;
        player.transform.rotation = spawnPoint.rotation;
    }

    private void SetPlayerControl(bool enabled)
    {
        if (player == null) return;
        var movement = player.GetComponent<PlayerMovement>();
        if (movement != null) movement.enabled = enabled;
        var itemManager = player.GetComponent<ItemManager>();
        if (itemManager != null) itemManager.enabled = enabled;
        var skillSystem = player.GetComponent<CharacterSkillSystem>();
        if (skillSystem != null) skillSystem.enabled = enabled;
    }

    private IEnumerator FadeCanvasGroup(CanvasGroup group, float from, float to, float duration)
    {
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            group.alpha = Mathf.Lerp(from, to, t / duration);
            yield return null;
        }
        group.alpha = to;
    }
}
