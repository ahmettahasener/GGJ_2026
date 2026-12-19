using System.Collections;
using UnityEngine;
using TMPro;
using UnityEngine.InputSystem;
using Yanki.Core;
using Yanki.Player;

namespace Yanki.Dialogue
{
    /// <summary>Holder for the result of a Choose() coroutine.</summary>
    public class ChoiceResult
    {
        public int Index { get; internal set; } = -1;
    }

    /// <summary>
    /// Plays dialogue lines with a typewriter effect and blips, and runs choice menus.
    /// Face/Radio lines wait for input (E, Space, Enter, left click); thoughts and barks auto-advance.
    /// One blocking conversation at a time: callers queue by waiting for IsBusy to clear.
    /// </summary>
    public class DialogueRunner : MonoBehaviour
    {
        public const string OperatorId = "operator";

        [SerializeField] private DialogueDatabase database;
        [SerializeField] private DialogueView view;
        [SerializeField] private BlipVoice voice;
        [SerializeField] private float charsPerSecond = 38f;
        [SerializeField] private float sentencePause = 0.22f;
        [SerializeField] private float commaPause = 0.1f;
        [SerializeField] private float autoHoldBase = 1.6f;
        [SerializeField] private float autoHoldPerChar = 0.035f;

        private int barkToken;

        public DialogueDatabase Database => database;

        /// <summary>True while a blocking conversation or choice is on screen.</summary>
        public bool IsBusy { get; private set; }

        /// <summary>Frame on which the last conversation closed (so the same key press does not also interact).</summary>
        public int LastClosedFrame { get; private set; } = -1;

        /// <summary>A face-to-face line starts (speaker id): residents turn to the player when they speak.</summary>
        public static event System.Action<string> FaceLineStarted;

        private void Awake()
        {
            Game.Register(this);
            if (database == null) Debug.LogError("[Dialogue] No DialogueDatabase assigned.", this);
        }

        /// <summary>Plays every line of a key (or one random line for bark.* keys).</summary>
        public IEnumerator Say(string speakerId, string key, DialogueMode mode = DialogueMode.Face,
            DialogueTier tier = DialogueTier.Trust, bool isEcho = false, string otherName = null)
        {
            if (database == null) yield break;

            string[] lines = database.GetLines(speakerId, key, tier, isEcho);
            if (lines.Length == 0) yield break;

            yield return PlayLines(speakerId, database.GetDisplayName(speakerId), lines, mode, otherName);
        }

        /// <summary>Plays given lines as a speaker (used for lines built at runtime, e.g. registry answers).</summary>
        public IEnumerator SayLines(string speakerId, string[] lines, DialogueMode mode = DialogueMode.Face, string otherName = null)
        {
            if (database == null || lines == null || lines.Length == 0) yield break;
            yield return PlayLines(speakerId, database.GetDisplayName(speakerId), lines, mode, otherName);
        }

        /// <summary>Inner voice subtitle (operator_thoughts.json).</summary>
        public IEnumerator Think(string key) => Say(OperatorId, key, DialogueMode.Thought);

        /// <summary>Inner voice without waiting for it (clues, locked doors). Skipped during conversations.</summary>
        public void ThinkNow(string key)
        {
            if (IsBusy || database == null) return;
            StartCoroutine(Think(key));
        }

        /// <summary>Fire-and-forget ambient line. Skipped while a conversation is on screen.</summary>
        public void Bark(string speakerId, string key, DialogueTier tier = DialogueTier.Trust, bool isEcho = false, string otherName = null)
        {
            if (IsBusy || database == null) return;
            string[] lines = database.GetLines(speakerId, key, tier, isEcho);
            if (lines.Length == 0) return;
            StartCoroutine(PlayLines(speakerId, database.GetDisplayName(speakerId), lines, DialogueMode.Bark, otherName));
        }

        public IEnumerator Choose(ChoiceResult result, string prompt, params string[] options)
        {
            if (options == null || options.Length == 0) yield break;
            while (IsBusy) yield return null;

            IsBusy = true;
            Game.Player?.AddLock(this, PlayerLock.All);

            int picked = -1;
            view.ShowChoices(prompt, options, index => picked = index);

            while (picked < 0)
            {
                picked = AutoChoice >= 0 ? Mathf.Min(AutoChoice, options.Length - 1) : ReadNumberKey(options.Length);
                yield return null;
            }

            view.HideChoices();
            Game.Player?.RemoveLock(this);
            Close();
            result.Index = picked;
        }

        private IEnumerator PlayLines(string speakerId, string displayName, string[] lines, DialogueMode mode, string otherName)
        {
            bool blocking = mode == DialogueMode.Face || mode == DialogueMode.Radio;
            int token = 0;

            if (blocking)
            {
                while (IsBusy) yield return null;
                IsBusy = true;
                Game.Player?.AddLock(this, PlayerLock.Move);
                if (mode == DialogueMode.Face) FaceLineStarted?.Invoke(speakerId);
            }
            else
            {
                // Newer bark/thought replaces an older one.
                token = ++barkToken;
                if (IsBusy) yield break;
            }

            if (mode == DialogueMode.Radio) voice?.SetRadioStatic(true);
            float pitch = database.GetVoicePitch(speakerId);
            view.Show(mode, displayName);

            foreach (string raw in lines)
            {
                if (!blocking && (token != barkToken || IsBusy)) yield break;

                yield return TypeLine(DialogueText.Format(raw, otherName), mode, pitch, blocking, LaughIn(raw));

                if (blocking)
                {
                    view.SetContinue(true);
                    yield return null; // do not reuse the press that skipped the typewriter
                    while (!AdvancePressed()) yield return null;
                    view.SetContinue(false);
                }
                else
                {
                    float hold = autoHoldBase + raw.Length * autoHoldPerChar;
                    for (float t = 0f; t < hold; t += Time.deltaTime)
                    {
                        if (token != barkToken || IsBusy) yield break;
                        yield return null;
                    }
                }
            }

            if (mode == DialogueMode.Radio) voice?.SetRadioStatic(false);

            if (blocking)
            {
                view.Hide();
                Game.Player?.RemoveLock(this);
                Close();
            }
            else if (token == barkToken && !IsBusy)
            {
                view.Hide();
            }
        }

        private IEnumerator TypeLine(string text, DialogueMode mode, float pitch, bool skippable, int laugh = 0)
        {
            var body = view.Body;
            body.text = text;
            body.maxVisibleCharacters = 0;
            body.ForceMeshUpdate();

            int total = body.textInfo.characterCount;
            int shown = 0;
            float budget = 0f;
            voice?.BeginLine(mode, pitch);

            float duck = mode == DialogueMode.Face || mode == DialogueMode.Radio ? 0.35f : 0.6f;
            while (shown < total)
            {
                Yanki.Core.AudioMix.Duck(duck, 0.6f);
                if (skippable && AdvancePressed()) break;

                budget += Time.deltaTime * charsPerSecond;
                while (budget >= 1f && shown < total)
                {
                    budget -= 1f;
                    char c = body.textInfo.characterInfo[shown].character;
                    shown++;

                    // Stage directions (italic) are read, not spoken.
                    if ((body.textInfo.characterInfo[shown - 1].style & FontStyles.Italic) == 0) voice?.Character(c);
                    if (c == '.' || c == '?' || c == '!' || c == '…') budget -= sentencePause * charsPerSecond;
                    else if (c == ',' || c == ';') budget -= commaPause * charsPerSecond;
                }

                body.maxVisibleCharacters = shown;
                yield return null;
            }

            body.maxVisibleCharacters = total;
            voice?.EndLine();
            if (laugh != 0) voice?.Laugh(mode, laugh == 2);
        }

        /// <summary>
        /// Drops whatever is on screen (used when a cutscene is skipped). The caller must also stop
        /// the coroutine that was running Say/Choose.
        /// </summary>
        public void Interrupt()
        {
            barkToken++;
            voice?.EndLine();
            voice?.SetRadioStatic(false);
            if (view != null)
            {
                view.SetContinue(false);
                view.HideChoices();
                view.Hide();
            }
            Game.Player?.RemoveLock(this);
            if (IsBusy) Close();
        }

        private void Close()
        {
            IsBusy = false;
            LastClosedFrame = Time.frameCount;
        }

        /// <summary>0 = no laugh in the line's stage directions, 1 = a laugh, 2 = a woman laughing.</summary>
        private static int LaughIn(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return 0;
            int open = raw.IndexOf('[');
            while (open >= 0)
            {
                int close = raw.IndexOf(']', open);
                if (close < 0) break;
                string direction = raw.Substring(open, close - open).ToLowerInvariant();
                bool laughs = (direction.Contains("gül") && !direction.Contains("gülüms") && !direction.Contains("gülümse"))
                              || direction.Contains("kahkaha") || direction.Contains("kıkır");
                if (laughs) return direction.Contains("kadın") ? 2 : 1;
                open = raw.IndexOf('[', close);
            }
            return 0;
        }

        /// <summary>Test hook (automated play-throughs): advance every line by itself.</summary>
        public static bool AutoAdvance { get; set; }

        /// <summary>Test hook: when 0 or more, choices pick this option (clamped) by themselves.</summary>
        public static int AutoChoice { get; set; } = -1;

        // Domain reload is off in this project, so statics outlive a play session: a test hook left
        // on would otherwise skip every line of the next real game.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetTestHooks()
        {
            AutoAdvance = false;
            AutoChoice = -1;
        }

        private static bool AdvancePressed()
        {
            if (AutoAdvance) return true;
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            return (keyboard != null && (keyboard.eKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame))
                   || (mouse != null && mouse.leftButton.wasPressedThisFrame);
        }

        private static int ReadNumberKey(int optionCount)
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return -1;

            Key[] keys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7 };
            for (int i = 0; i < optionCount && i < keys.Length; i++)
            {
                if (keyboard[keys[i]].wasPressedThisFrame) return i;
            }

            return -1;
        }
    }
}
