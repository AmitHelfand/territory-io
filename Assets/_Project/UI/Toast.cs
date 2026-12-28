using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TerritoryIO.V2
{
    /// <summary>ToastView of the PRD's Unity prompts: a small cream plaque sliding in from the top, gone after 2 seconds (style guide).</summary>
    public class Toast : MonoBehaviour
    {
        private static Toast instance;
        private RectTransform plaque;
        private Text text;
        private readonly Queue<string> queue = new Queue<string>();
        private bool showing;

        public const float NormalDrop = 170f;
        /// <summary>How far from the top messages stop. A screen can lower it so they don't cover something important there.</summary>
        public static float Drop = NormalDrop;

        public static void Show(string message)
        {
            if (instance == null)
            {
                var canvas = Ui.Canvas("Toast", 900);
                DontDestroyOnLoad(canvas.gameObject);
                instance = canvas.gameObject.AddComponent<Toast>();
                var safe = Ui.SafeArea(canvas.transform);
                instance.plaque = Ui.Box(safe, "Toast", Ui.Top, new Vector2(0, 200), new Vector2(900, 130), Theme.Cream);
                Ui.Float(instance.plaque);
                instance.text = Ui.Ink(instance.plaque, "", 42, Ui.Center, Vector2.zero, new Vector2(840, 120));
                instance.plaque.gameObject.SetActive(false);
            }
            instance.queue.Enqueue(message);
            if (!instance.showing) instance.StartCoroutine(instance.Run());
            Svc.Analytics?.Log("toast", "text", message);
        }

        private IEnumerator Run()
        {
            showing = true;
            while (queue.Count > 0)
            {
                text.text = queue.Dequeue();
                plaque.gameObject.SetActive(true);
                plaque.anchoredPosition = new Vector2(0, 200);
                yield return Tween.Move(plaque, new Vector2(0, -Drop), 0.2f);
                yield return new WaitForSecondsRealtime(2f);
                yield return Tween.Move(plaque, new Vector2(0, 200), 0.15f);
                plaque.gameObject.SetActive(false);
            }
            showing = false;
        }
    }

    /// <summary>Warm, plucky sounds made in code (style guide: soft pops and chimes; coin, gem, claim and kill).</summary>
    public static class Sfx
    {
        public enum Kind { Tap, Coin, Gem, Claim, Kill, Capture, Death, Warning, Leave, Danger, Lost, Appear, Power, Boom, Party }
        public static bool Enabled = true;
        // a few sources, because a new pitch would also change the sounds a source is still playing
        private static readonly AudioSource[] sources = new AudioSource[6];
        private static int next;
        private static readonly Dictionary<Kind, AudioClip> clips = new Dictionary<Kind, AudioClip>();

        public static void Play(Kind k, float volume = 0.6f, float pitch = 1f)
        {
            if (!Enabled || volume <= 0f) return;
            if (sources[0] == null)
            {
                var go = new GameObject("V2 Sfx");
                Object.DontDestroyOnLoad(go);
                for (int i = 0; i < sources.Length; i++)
                {
                    sources[i] = go.AddComponent<AudioSource>();
                    sources[i].playOnAwake = false;
                }
            }
            next = (next + 1) % sources.Length;
            var source = sources[next];
            if (!clips.TryGetValue(k, out var clip)) clips[k] = clip = Make(k);
            source.pitch = pitch;
            source.PlayOneShot(clip, Mathf.Clamp01(volume));
        }

        private static AudioClip Make(Kind k)
        {
            const int rate = 44100;
            float len; float[] notes;
            switch (k)
            {
                case Kind.Tap: len = 0.06f; notes = new[] { 660f }; break;
                case Kind.Coin: len = 0.22f; notes = new[] { 988f, 1319f }; break;
                case Kind.Gem: len = 0.3f; notes = new[] { 1175f, 1568f, 2093f }; break;
                case Kind.Claim: len = 0.4f; notes = new[] { 523f, 659f, 784f, 1047f }; break;
                case Kind.Kill: len = 0.25f; notes = new[] { 330f, 220f }; break;
                case Kind.Capture: len = 0.18f; notes = new[] { 523f, 784f }; break;
                case Kind.Leave: len = 0.09f; notes = new[] { 587f, 784f }; break;
                case Kind.Danger: len = 0.2f; notes = new[] { 294f, 247f }; break;
                case Kind.Lost: len = 0.28f; notes = new[] { 494f, 392f, 311f }; break;
                case Kind.Appear: len = 0.3f; notes = new[] { 784f, 1175f, 1568f }; break;
                case Kind.Power: len = 0.36f; notes = new[] { 523f, 784f, 1047f, 1568f }; break;
                case Kind.Party: len = 0.9f; notes = new[] { 523f, 659f, 784f, 1047f, 784f, 1047f, 1319f, 1568f }; break;
                case Kind.Boom: return MakeBoom();
                case Kind.Death: len = 0.5f; notes = new[] { 392f, 330f, 262f, 196f }; break;
                default: len = 0.15f; notes = new[] { 880f, 880f }; break;
            }
            int n = (int)(rate * len);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / rate;
                int seg = Mathf.Min(notes.Length - 1, (int)(t / len * notes.Length));
                float f = notes[seg];
                float local = t - seg * len / notes.Length;
                float env = Mathf.Exp(-local * 18f) * Mathf.Clamp01(local * 400f);
                data[i] = (Mathf.Sin(2 * Mathf.PI * f * t) * 0.7f + Mathf.Sin(4 * Mathf.PI * f * t) * 0.2f) * env * 0.8f;
            }
            var clip = AudioClip.Create("sfx_" + k, n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>The bomb: a soft burst of air over a falling "boing", more toy than war.</summary>
        private static AudioClip MakeBoom()
        {
            const int rate = 44100, n = rate / 2;
            var data = new float[n];
            var rng = new System.Random(7);
            float phase = 0f, air = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / rate;
                phase += 2f * Mathf.PI * (90f + 330f * Mathf.Exp(-t * 9f)) / rate;
                air += ((float)rng.NextDouble() * 2f - 1f - air) * 0.12f; // low-passed noise
                float start = Mathf.Clamp01(t * 500f);
                data[i] = Mathf.Clamp((Mathf.Sin(phase) * 0.75f * Mathf.Exp(-t * 7f) + air * 1.6f * Mathf.Exp(-t * 12f)) * start, -0.95f, 0.95f);
            }
            var clip = AudioClip.Create("sfx_Boom", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }

    /// <summary>
    /// Base for pop-ups and full screens opened over the lobby (PRD: popups are UI prefabs, not scenes).
    /// Opens with a quick scale-in with overshoot (~0.25 s) and closes faster.
    /// </summary>
    public abstract class Screen2 : MonoBehaviour
    {
        protected Canvas canvas;
        protected RectTransform safe;
        protected RectTransform card;
        public System.Action Closed;

        protected void MakeCanvas(int order)
        {
            canvas = Ui.Canvas(GetType().Name, order);
            canvas.transform.SetParent(transform, false);
            safe = Ui.SafeArea(canvas.transform);
            gameObject.AddComponent<BackKey>().Screen = this;
        }

        protected void Open()
        {
            if (card != null) StartCoroutine(Tween.PopIn(card, 0.25f));
        }

        /// <summary>On its way out (the closing animation is running).</summary>
        public bool Closing { get; private set; }

        public virtual void Close()
        {
            if (Closing) return;
            Closing = true;
            if (card == null) { Finish(); return; }
            StartCoroutine(CloseRoutine());
        }

        private IEnumerator CloseRoutine()
        {
            yield return Tween.Scale(card, 0.7f, 0.12f);
            Finish();
        }

        private void Finish()
        {
            Closed?.Invoke();
            Svc.Nav?.Closed(this);
            Destroy(gameObject);
        }

        public static T Create<T>() where T : Screen2
        {
            var s = new GameObject(typeof(T).Name).AddComponent<T>();
            Svc.Nav?.Opened(s);
            return s;
        }
    }

    /// <summary>The phone's back key (Escape on PC) closes the top screen or pop-up, like its back button.</summary>
    public class BackKey : MonoBehaviour
    {
        public Screen2 Screen;
        private static readonly List<BackKey> open = new List<BackKey>();
        private static int handledFrame = -1;
        private bool closing;

        private void OnEnable() => open.Add(this);
        private void OnDisable() => open.Remove(this);

        private void Update()
        {
            if (closing || open.Count == 0 || open[open.Count - 1] != this || handledFrame == Time.frameCount) return;
            if (!Pressed()) return;
            handledFrame = Time.frameCount;
            closing = true;
            Screen.Close();
        }

        private static bool Pressed()
        {
#if ENABLE_INPUT_SYSTEM
            var k = UnityEngine.InputSystem.Keyboard.current;
            return k != null && k.escapeKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.Escape);
#else
            return false;
#endif
        }
    }
}
