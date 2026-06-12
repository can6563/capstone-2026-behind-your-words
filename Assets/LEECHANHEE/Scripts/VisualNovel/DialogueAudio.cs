using UnityEngine;
using UnityEngine.InputSystem;

namespace VisualNovel
{
    /// <summary>
    /// Self-contained dialogue SFX. Synthesizes a short "blip" AudioClip at runtime
    /// (no audio assets required) and plays it as the typewriter reveals characters,
    /// plus a higher blip when the player sends a line. A key (default M) mutes/unmutes.
    /// Later you can swap the procedural blip for a real clip via <see cref="customBlip"/>.
    /// </summary>
    public class DialogueAudio : MonoBehaviour
    {
        [Tooltip("Start muted?")]
        public bool muted = false;
        [Range(0f, 1f)] public float volume = 0.25f;
        [Tooltip("Play a blip every Nth revealed character (1 = every char).")]
        public int playEveryNthChar = 2;
        [Tooltip("Optional real clip; if set, used instead of the synthesized blip.")]
        public AudioClip customBlip;
        [Tooltip("Key that toggles sound on/off.")]
        public Key muteKey = Key.M;

        AudioSource source;
        AudioClip blip;
        int charCounter;

        public bool Muted => muted;

        public void Init()
        {
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f; // 2D
            blip = customBlip != null ? customBlip : MakeBlip(0.05f, 440f);
        }

        // A short square-wave blip with a fast exponential decay — reads as a soft "tick".
        static AudioClip MakeBlip(float seconds, float freq)
        {
            const int rate = 44100;
            int count = Mathf.CeilToInt(rate * seconds);
            var data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)rate;
                float env = Mathf.Exp(-t * 55f);                       // quick fade-out
                float wave = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * freq * t));
                data[i] = wave * env * 0.5f;
            }
            var clip = AudioClip.Create("vn_blip", count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Hook for <see cref="TypewriterEffect.OnCharacter"/>.</summary>
        public void OnCharacter(char c)
        {
            if (muted || source == null || blip == null) return;
            if (char.IsWhiteSpace(c)) return;                          // no tick on spaces
            int n = Mathf.Max(1, playEveryNthChar);
            if (charCounter++ % n != 0) return;
            source.pitch = Random.Range(0.95f, 1.08f);                 // subtle variation
            source.PlayOneShot(blip, volume);
        }

        /// <summary>A brighter blip when the player submits a line.</summary>
        public void PlaySubmit()
        {
            if (muted || source == null || blip == null) return;
            source.pitch = 1.35f;
            source.PlayOneShot(blip, volume);
        }

        public void ToggleMute()
        {
            muted = !muted;
            Debug.Log($"[VisualNovel] Sound {(muted ? "OFF (muted)" : "ON")}");
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb[muteKey].wasPressedThisFrame) ToggleMute();
        }
    }
}
