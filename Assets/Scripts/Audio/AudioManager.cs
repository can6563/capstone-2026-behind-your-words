using System.Collections;
using UnityEngine;

/// <summary>
/// 게임 전체 BGM / SFX 허브. DontDestroyOnLoad 싱글톤.
/// 
/// [Inspector 연결 목록]
/// BGM (AudioSource bgmSource로 재생, 루프):
///   mainBgm          → 게임 기본bgm.mp3         (SCENE1·SCENE2 공통)
///   nightBgm         → 밤 bgm.mp3               (SCENE2 밤)
///   scene3Bgm        → Scene3 기본BGM.mp3        (SCENE3 기본)
///   scene3HighBgm    → (SCENE3 하이라이트 BGM)    (도킹 직전 긴장)
///   monsterAppearBgm → 괴물등장scene3 (1).mp3    (스웜 진입)
///
/// 캐릭터 대화 BGM (dialogueBgmSource로 재생, 루프):
///   charBgm[0] = 소피아  → 간호사 소피아bgm.mp3
///   charBgm[1] = 엘레나  → 엘레나 연구자BGM.mp3
///   charBgm[2] = 리암    → Liam엔지니어.mp3
///   charBgm[3] = 미아    → 미아 지도 제작자.mp3
///   charBgm[4] = 카이    → 카이.mp3
///   charBgm[5] = 에이바  → 에이바 주최자.mp3
/// (characterId 순서: C01~C06 순서대로 0~5)
///
/// SFX (sfxSource로 PlayOneShot):
///   sfxItemPickup    → 아이템 획득 효과음.m4a
///   sfxGulp          → 꿀꺽 효과음.m4a           (아드레날린·구급상자)
///   sfxDialogueNext  → 대화용 결정, 대화 넘어가기 효과음.m4a
///   sfxAttack        → 공격 효과음.m4a            (몬스터 공격 히트)
///   sfxFlashbang     → 섬광탄 효과음.mp3
///   sfxFlare         → 조명탄 효과음.mp3
///   sfxSafeOpen      → scene3금고 열 때 효과음.m4a
///   sfxSafeFail      → scene3금고 실패 효과음.m4a (괴물 등장음 포함)
///   sfxSafeSpin      → 금고 돌리는 효과음 (1).mp3
/// </summary>
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    // ─────────────────────────────────────────
    //  AudioSource
    // ─────────────────────────────────────────
    [Header("AudioSource (자동생성 or Inspector 연결)")]
    public AudioSource bgmSource;
    public AudioSource dialogueBgmSource;
    public AudioSource sfxSource;

    // ─────────────────────────────────────────
    //  BGM
    // ─────────────────────────────────────────
    [Header("BGM")]
    public AudioClip mainBgm;
    public AudioClip nightBgm;
    public AudioClip scene3Bgm;
    public AudioClip scene3HighBgm;
    public AudioClip monsterAppearBgm;

    [Header("캐릭터 대화 BGM (C01~C06 순서, 0~5)")]
    public AudioClip[] charBgm = new AudioClip[6];

    // ─────────────────────────────────────────
    //  SFX
    // ─────────────────────────────────────────
    [Header("SFX")]
    public AudioClip sfxItemPickup;
    public AudioClip sfxGulp;
    public AudioClip sfxDialogueNext;
    public AudioClip sfxAttack;
    public AudioClip sfxFlashbang;
    public AudioClip sfxFlare;
    public AudioClip sfxSafeOpen;
    public AudioClip sfxSafeFail;
    public AudioClip sfxSafeSpin;

    [Header("볼륨")]
    [Range(0f, 1f)] public float bgmVolume = 0.6f;
    [Range(0f, 1f)] public float dialogueBgmVolume = 0.4f;
    [Range(0f, 1f)] public float sfxVolume = 1f;
    public float bgmFadeDuration = 1.5f;

    Coroutine fadeCoroutine;

    // ── 단일 BGM 정책: 한 번에 딱 하나만. 모든 BGM이 bgmSource 하나를 공유(크로스페이드) → 절대 안 겹침. ──
    AudioClip baseTheme;       // 현재 '상황 테마'(씬/낮밤/추격). 인물 대화 BGM 끝나면 여기로 복귀.
    bool dialogueOverride;     // 인물 대화 BGM이 상황 테마를 임시로 덮고 있나.

    // ─────────────────────────────────────────
    //  초기화
    // ─────────────────────────────────────────
    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        if (bgmSource == null)
        {
            bgmSource = gameObject.AddComponent<AudioSource>();
            bgmSource.loop = true;
            bgmSource.playOnAwake = false;
            bgmSource.spatialBlend = 0f;
        }
        if (dialogueBgmSource == null)
        {
            dialogueBgmSource = gameObject.AddComponent<AudioSource>();
            dialogueBgmSource.loop = true;
            dialogueBgmSource.playOnAwake = false;
            dialogueBgmSource.spatialBlend = 0f;
        }
        if (sfxSource == null)
        {
            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.loop = false;
            sfxSource.playOnAwake = false;
            sfxSource.spatialBlend = 0f;
        }

        bgmSource.volume = bgmVolume;
        dialogueBgmSource.volume = dialogueBgmVolume;
        sfxSource.volume = sfxVolume;
    }

    // ─────────────────────────────────────────
    //  BGM 재생
    // ─────────────────────────────────────────

    /// <summary>BGM 교체 (페이드 아웃 후 페이드 인)</summary>
    public void PlayBGM(AudioClip clip)
    {
        if (bgmSource.clip == clip && bgmSource.isPlaying) return;
        if (fadeCoroutine != null) StopCoroutine(fadeCoroutine);
        fadeCoroutine = StartCoroutine(FadeBGM(clip));
    }

    public void StopBGM() => StartCoroutine(FadeOutBGM());

    IEnumerator FadeBGM(AudioClip next)
    {
        // 페이드 아웃
        float start = bgmSource.volume;
        for (float t = 0; t < bgmFadeDuration * 0.5f; t += Time.unscaledDeltaTime)
        {
            bgmSource.volume = Mathf.Lerp(start, 0f, t / (bgmFadeDuration * 0.5f));
            yield return null;
        }
        bgmSource.Stop();
        if (next == null) yield break;

        bgmSource.clip = next;
        bgmSource.Play();

        // 페이드 인
        for (float t = 0; t < bgmFadeDuration * 0.5f; t += Time.unscaledDeltaTime)
        {
            bgmSource.volume = Mathf.Lerp(0f, bgmVolume, t / (bgmFadeDuration * 0.5f));
            yield return null;
        }
        bgmSource.volume = bgmVolume;
    }

    IEnumerator FadeOutBGM()
    {
        float start = bgmSource.volume;
        for (float t = 0; t < bgmFadeDuration; t += Time.unscaledDeltaTime)
        {
            bgmSource.volume = Mathf.Lerp(start, 0f, t / bgmFadeDuration);
            yield return null;
        }
        bgmSource.Stop();
        bgmSource.volume = bgmVolume;
    }

    // ─────────────────────────────────────────
    //  캐릭터 대화 BGM
    // ─────────────────────────────────────────

    /// <summary>characterId (C01_SOFIA 등) → 해당 인물 대화 BGM으로 '교체'(겹치지 않게 같은 소스 크로스페이드).
    /// 상황 테마(baseTheme)는 기억해뒀다가 대화 끝나면(StopCharBGM) 복귀.</summary>
    public void PlayCharBGM(string characterId)
    {
        int index = CharIdToIndex(characterId);
        AudioClip clip = (index >= 0 && index < charBgm.Length) ? charBgm[index] : null;
        if (clip == null) { StopCharBGM(); return; }   // 그 인물 BGM 없으면 상황 테마 유지

        dialogueOverride = true;
        PlayBGM(clip);                                 // 같은 bgmSource → 상황 테마 페이드아웃 후 인물 BGM. 겹침 0.
    }

    /// <summary>인물 대화 BGM 끝 → 상황 테마(baseTheme)로 복귀.</summary>
    public void StopCharBGM()
    {
        if (!dialogueOverride) return;
        dialogueOverride = false;
        PlayBGM(baseTheme);                            // null이면 FadeBGM이 알아서 페이드아웃(무음)
    }

    static int CharIdToIndex(string id)
    {
        if (string.IsNullOrEmpty(id)) return -1;
        // C01_SOFIA=0, C02_ELENA=1, C03_LIAM=2, C04_MIA=3, C05_KAI=4, C06_AVA=5
        if (id.StartsWith("C01")) return 0;
        if (id.StartsWith("C02")) return 1;
        if (id.StartsWith("C03")) return 2;
        if (id.StartsWith("C04")) return 3;
        if (id.StartsWith("C05")) return 4;
        if (id.StartsWith("C06")) return 5;
        return -1;
    }

    // ─────────────────────────────────────────
    //  씬별 BGM 진입점 (외부에서 호출)
    // ─────────────────────────────────────────
    public void OnEnterScene1Or2()  => SetBaseTheme(mainBgm);
    public void OnEnterNight()      => SetBaseTheme(nightBgm);
    public void OnEnterScene3()     => SetBaseTheme(scene3Bgm);
    public void OnScene3Highlight() => SetBaseTheme(scene3HighBgm);
    public void OnMonsterAppear()   => SetBaseTheme(monsterAppearBgm);

    /// <summary>상황 테마(씬/낮밤/추격) 설정 = 한 번에 하나. 대화 BGM 오버라이드는 해제하고 이 테마로.
    /// (상황이 바뀌면 인물 BGM보다 상황 테마 우선 → 스택/겹침 원천 차단.)</summary>
    void SetBaseTheme(AudioClip clip)
    {
        baseTheme = clip;
        dialogueOverride = false;   // 상황 전환 = 대화 오버라이드 종료(스턱 방지)
        PlayBGM(clip);              // 같은 소스 크로스페이드 — 같은 곡이면 PlayBGM이 알아서 무시
    }

    // ─────────────────────────────────────────
    //  SFX 재생 (외부에서 호출)
    // ─────────────────────────────────────────
    public void PlayItemPickup()    => Play(sfxItemPickup);
    public void PlayGulp()          => Play(sfxGulp);
    public void PlayDialogueNext()  => Play(sfxDialogueNext);
    public void PlayAttackHit()     => Play(sfxAttack);
    public void PlayFlashbang()     => Play(sfxFlashbang);
    public void PlayFlare()         => Play(sfxFlare);
    public void PlaySafeOpen()      => Play(sfxSafeOpen);
    public void PlaySafeFail()      => Play(sfxSafeFail);
    public void PlaySafeSpin()      => Play(sfxSafeSpin);

    void Play(AudioClip clip)
    {
        if (clip == null || sfxSource == null) return;
        sfxSource.PlayOneShot(clip, sfxVolume);
    }
}
