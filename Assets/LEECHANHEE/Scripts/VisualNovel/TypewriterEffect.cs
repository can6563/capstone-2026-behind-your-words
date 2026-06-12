using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace VisualNovel
{
    /// <summary>Reveals text one character at a time on a legacy UI Text.</summary>
    public class TypewriterEffect : MonoBehaviour
    {
        [Tooltip("Seconds between characters.")]
        public float charInterval = 0.03f;

        /// <summary>Raised for each character revealed (used to drive blip SFX). Optional.</summary>
        public Action<char> OnCharacter;

        Text target;
        Coroutine running;
        string full = "";
        Action pending;   // onComplete for the line currently typing — fired exactly once.

        public bool IsTyping { get; private set; }

        public void Init(Text textComponent) => target = textComponent;

        public void Play(string text, Action onComplete = null)
        {
            full = text ?? "";
            // A new line supersedes any in-flight one; drop its pending callback so it can't
            // fire for the wrong line. The new line's callback takes over.
            if (running != null) StopCoroutine(running);
            pending = onComplete;
            running = StartCoroutine(Run());
        }

        /// <summary>Jump straight to the full text (e.g. the player clicks while typing).
        /// Still fires onComplete — skipping a line must run the same completion logic as
        /// letting it finish (otherwise callers that re-enable input on complete get stranded).</summary>
        public void Complete()
        {
            if (running != null) { StopCoroutine(running); running = null; }
            if (target != null) target.text = full;
            IsTyping = false;
            FirePending();
        }

        IEnumerator Run()
        {
            IsTyping = true;
            target.text = "";
            var wait = new WaitForSeconds(charInterval);
            for (int i = 0; i < full.Length; i++)
            {
                target.text = full.Substring(0, i + 1);
                OnCharacter?.Invoke(full[i]);
                yield return wait;
            }
            IsTyping = false;
            running = null;
            FirePending();
        }

        // Invoke the pending callback once, clearing it first so re-entrant Play/Complete
        // calls from inside the callback can't double-fire it.
        void FirePending()
        {
            var cb = pending;
            pending = null;
            cb?.Invoke();
        }
    }
}
