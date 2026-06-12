using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using VisualNovel;

/// <summary>밤 처형 = '별도의 대화 scene'처럼 흑백 위에서 평소 VN 대화창(프로필+대사창+가운데 idle)로 전개.
///   ① 흑백 전환 → ② 전개 비트(대사/POV풀샷) → ③ '누구를 죽일 것인가' 지목 → ④ 여운 비트 → ⑤ 컬러복귀.
/// 처형/사망패널/장소X표는 기존 로직(DayNightManager.OnVoteSelected) 그대로. 이 시퀀스는 그 앞 연출만.</summary>
public class NightVoteSequence : MonoBehaviour
{
    public static NightVoteSequence Instance;

    [Serializable]
    public class Beat
    {
        public enum Who { Narration, Manager, Player }
        public Who who = Who.Narration;
        [TextArea(1, 3)] public string text;
        [Tooltip("있으면 이 비트는 POV 컷 — 대사창 치우고 풀스크린 이미지(일반 비주얼노벨 CG컷). text 있으면 위에 얹힘.")]
        public Sprite povImage;
    }

    [Header("지목 전 전개 (대사/POV 비트들)")]
    public Beat[] introBeats;
    [Header("지목 후 여운 (대사/POV 비트들)")]
    public Beat[] outroBeats;

    [Header("문구")]
    public string promptTitle = "누구를 죽일 것인가?";

    [Header("관리인/플레이어 표시 (툴이 C06_AVA·GameConfig에서 자동 채움)")]
    public string managerName = "관리인";
    public Sprite managerPortrait, managerStanding, playerPortrait;

    [Header("타이밍")]
    public float bwFade = 0.7f;
    [Tooltip("0이면 클릭으로만 진행, >0이면 그 초 뒤 자동 진행.")]
    public float autoAdvance = 0f;

    VisualNovelUI ui;

    void Awake() { Instance = this; }

    public void Begin(List<string> aliveNames, int day, Action<int> onPicked)
    {
        StartCoroutine(Run(aliveNames, onPicked));
    }

    IEnumerator Run(List<string> aliveNames, Action<int> onPicked)
    {
        ui = FindObjectOfType<VisualNovelUI>();

        // ① 흑백 전환
        if (BWTransition.Instance == null) new GameObject("[BWTransition]").AddComponent<BWTransition>();
        BWTransition.Instance.Fade(true, bwFade);
        yield return new WaitForSecondsRealtime(bwFade);

        if (ui != null)
        {
            ui.SetVisible(true, instant: true);
            ui.SetCinematicMode(true);
            ui.SetBackground(null);   // 장소 배경 없이(흑백 3D가 뒤로 비침)
            ui.SetStanding(null);
            ui.SetPortrait(null);
        }

        // ② 전개
        if (introBeats != null) foreach (var b in introBeats) yield return PlayBeat(b);

        // ③ 지목
        int pick = -1; bool done = false;
        if (ui != null)
        {
            ui.HideImage(); ui.SetContentVisible(true);
            ui.ShowChoiceList(promptTitle, aliveNames.ToArray(), i => { pick = i; done = true; });
        }
        else { pick = 0; done = true; }
        yield return new WaitUntil(() => done);
        if (ui != null) ui.HideChoiceList();

        // ④ 여운
        if (outroBeats != null) foreach (var b in outroBeats) yield return PlayBeat(b);

        // ⑤ 정리 + 컬러 복귀
        if (ui != null) { ui.HideImage(); ui.SetStanding(null); ui.SetCinematicMode(false); ui.SetVisible(false); }
        if (BWTransition.Instance != null) BWTransition.Instance.Fade(false, bwFade);

        onPicked?.Invoke(pick);   // → DayNightManager: 처형 + 사망패널 + 장소X (기존)
    }

    IEnumerator PlayBeat(Beat b)
    {
        if (b == null || ui == null) yield break;

        if (b.povImage != null)
        {
            // POV 컷: 대사창 치우고 풀스크린(일반 VN CG컷)
            ui.SetContentVisible(false);
            ui.ShowImage(b.povImage, 99999f, 0.4f, true);
            yield return WaitAdvance();
            ui.HideImage();
            ui.SetContentVisible(true);
            yield break;
        }

        bool narr = b.who == Beat.Who.Narration;
        string spk = narr ? "" : (b.who == Beat.Who.Manager ? managerName : "");
        Sprite port = narr ? null : (b.who == Beat.Who.Manager ? managerPortrait : playerPortrait);
        Sprite stand = narr ? null : (b.who == Beat.Who.Manager ? managerStanding : null);
        ui.SetPortrait(port);
        ui.SetStanding(stand, fade: false);
        ui.SetLine(spk, b.text, narr);
        yield return WaitAdvance();
    }

    IEnumerator WaitAdvance()
    {
        float t = 0f;
        yield return null;   // 같은 프레임 클릭이 다음 비트로 새지 않게 한 프레임 양보
        while (true)
        {
            t += Time.unscaledDeltaTime;
            if (autoAdvance > 0f && t >= autoAdvance) break;
            if (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return)) break;
            yield return null;
        }
    }
}
