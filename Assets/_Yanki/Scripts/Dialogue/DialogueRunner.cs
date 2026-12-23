using System.Collections;
using System.Collections.Generic;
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
    /// Plays dialogue lines with a typewriter effect and a murmured voice, and runs choice menus.
    /// Face/Radio lines wait for input (E, Space, Enter, left click); thoughts and barks auto-advance.
    ///
    /// Only one thing types into the subtitle box at a time. A conversation (blocking) owns it; a
    /// thought that arrives meanwhile waits its turn instead of overwriting the line on screen, and
    /// when it is shown the line before it slides up out of the way. Ambient barks are the only
    /// thing that may be dropped (they are chatter), and gossip stops when the player comes close.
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

        public DialogueDatabase Database => database;

        /// <summary>True while a blocking conversation or choice is on screen.</summary>
        public bool IsBusy { get; private set; }

        /// <summary>Anything in the subtitle box right now (or about to be): other text on screen keeps clear.</summary>
        public bool TextOnScreen => IsBusy || serving != null || (view != null && view.IsShowing);

        /// <summary>The answer list is up (centre of the screen).</summary>
        public bool Choosing { get; private set; }

        /// <summary>Frame on which the last conversation closed (so the same key press does not also interact).</summary>
        public int LastClosedFrame { get; private set; } = -1;

        /// <summary>A face-to-face line starts (speaker id): residents turn to the player when they speak.</summary>
        public static event System.Action<string> FaceLineStarted;

        /// <summary>A line that was actually put on screen (speaker, formatted text, mode). The journal listens.</summary>
        public static event System.Action<string, string, DialogueMode> LineShown;

        /// <summary>Where a speaker stands (set by the cast): barks are voiced from the speaker's body.</summary>
        public static System.Func<string, Transform> SpeakerLocator;

        // ------------------------------------------------------------------ the queue

        private class Ticket
        {
            public int order;
            public int priority;   // 2 thought, 1 bark
            public float since;
        }

        private readonly List<Ticket> waiting = new List<Ticket>();
        private Ticket serving;
        private int nextOrder;
        private int blockingWaiting;
        private string lastShownSpeaker;
        private DialogueMode lastShownMode;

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

            yield return PlayLines(speakerId, database.GetDisplayName(speakerId), lines, mode, otherName, null);
        }

        /// <summary>Plays given lines as a speaker (used for lines built at runtime, e.g. registry answers).</summary>
        public IEnumerator SayLines(string speakerId, string[] lines, DialogueMode mode = DialogueMode.Face, string otherName = null)
        {
            if (database == null || lines == null || lines.Length == 0) yield break;
            yield return PlayLines(speakerId, database.GetDisplayName(speakerId), lines, mode, otherName, null);
        }

        /// <summary>
        /// Lines in the subtitle box that move on by themselves (a key press only hurries them):
        /// someone talking through the shut door, while the player just stands and listens.
        /// </summary>
        public IEnumerator SayLinesTimed(string speakerId, string[] lines)
        {
            if (database == null || lines == null || lines.Length == 0) yield break;
            yield return PlayLines(speakerId, database.GetDisplayName(speakerId), lines, DialogueMode.Face, null, null, true);
        }

        public IEnumerator SayTimed(string speakerId, string key, DialogueTier tier = DialogueTier.Trust, bool isEcho = false, string otherName = null)
        {
            if (database == null) yield break;
            string[] lines = database.GetLines(speakerId, key, tier, isEcho);
            if (lines.Length == 0) yield break;
            yield return PlayLines(speakerId, database.GetDisplayName(speakerId), lines, DialogueMode.Face, otherName, null, true);
        }

        /// <summary>
        /// Residents talking among themselves, overheard: voiced from the speaker, and it stops the
        /// moment <paramref name="stopWhen"/> says so (the player walked up to them).
        /// </summary>
        public IEnumerator Gossip(string speakerId, string[] lines, string otherName, System.Func<bool> stopWhen)
        {
            if (database == null || lines == null || lines.Length == 0) yield break;
            if (Yanki.Core.Game.Flow != null && Yanki.Core.Game.Flow.Phase == Yanki.Core.GamePhase.Ending) yield break;
            yield return PlayLines(speakerId, database.GetDisplayName(speakerId), lines, DialogueMode.Bark, otherName, stopWhen);
        }

        /// <summary>Inner voice subtitle (operator_thoughts.json).</summary>
        public IEnumerator Think(string key) => Say(OperatorId, key, DialogueMode.Thought);

        /// <summary>Inner voice without waiting for it (clues, locked doors). Queued behind a conversation.</summary>
        public void ThinkNow(string key)
        {
            if (database == null) return;
            // The same remark twice in a row (pressing a locked door again) is not queued twice.
            if (IsBusy && key == lastQueuedThought) return;
            lastQueuedThought = key;
            StartCoroutine(Think(key));
        }

        private string lastQueuedThought;

        /// <summary>Fire-and-forget ambient line. Dropped while a conversation is on screen.</summary>
        public void Bark(string speakerId, string key, DialogueTier tier = DialogueTier.Trust, bool isEcho = false, string otherName = null)
        {
            if (IsBusy || database == null) return;
            // The story is over (the ending is on screen): nobody chats over it.
            if (Yanki.Core.Game.Flow != null && Yanki.Core.Game.Flow.Phase == Yanki.Core.GamePhase.Ending) return;
            // One remark at a time from each of them: the same voice again within seconds is a loop, not a person.
            if (lastBarkAt.TryGetValue(speakerId, out float last) && Time.time - last < BarkGap) return;
            string[] lines = database.GetLines(speakerId, key, tier, isEcho);
            if (lines.Length == 0) return;
            lastBarkAt[speakerId] = Time.time;
            StartCoroutine(PlayLines(speakerId, database.GetDisplayName(speakerId), lines, DialogueMode.Bark, otherName, null));
        }

        private const float BarkGap = 20f;
        private readonly System.Collections.Generic.Dictionary<string, float> lastBarkAt = new System.Collections.Generic.Dictionary<string, float>();

        public IEnumerator Choose(ChoiceResult result, string prompt, params string[] options)
        {
            if (options == null || options.Length == 0) yield break;
            blockingWaiting++;
            while (IsBusy || serving != null) yield return null;
            blockingWaiting--;

            IsBusy = true;
            Game.Player?.AddLock(this, PlayerLock.All);

            int picked = -1;
            // A click only counts once the button that closed the last line has been let go, and
            // not in the first moments: the release of that click must not pick an answer.
            float shownAt = Time.unscaledTime;
            bool released = Mouse.current == null || !Mouse.current.leftButton.isPressed;
            Choosing = true;
            view.ShowChoices(prompt, options, index =>
            {
                if (released && Time.unscaledTime - shownAt > 0.35f) picked = index;
            });

            while (picked < 0)
            {
                if (!released && (Mouse.current == null || !Mouse.current.leftButton.isPressed)) released = true;
                int key = AutoChooser != null ? Mathf.Clamp(AutoChooser(prompt, options), 0, options.Length - 1)
                    : AutoChoice >= 0 ? Mathf.Min(AutoChoice, options.Length - 1) : ReadNumberKey(options.Length);
                if (key >= 0) picked = key;
                yield return null;
            }

            view.HideChoices();
            Choosing = false;
            Game.Player?.RemoveLock(this);
            Close();
            EndBox(waiting.Count == 0 && blockingWaiting == 0);
            result.Index = picked;
        }

        private IEnumerator PlayLines(string speakerId, string displayName, string[] lines, DialogueMode mode, string otherName,
                                      System.Func<bool> stopWhen, bool timed = false)
        {
            bool blocking = mode == DialogueMode.Face || mode == DialogueMode.Radio;
            Ticket ticket = null;

            if (blocking)
            {
                // Wait for the conversation before (and for the thought on screen to finish its line).
                blockingWaiting++;
                while (IsBusy || serving != null) yield return null;
                blockingWaiting--;
                IsBusy = true;
                Game.Player?.AddLock(this, PlayerLock.Move);
            }
            else
            {
                ticket = new Ticket { order = nextOrder++, priority = mode == DialogueMode.Thought ? 2 : 1, since = Time.time };
                waiting.Add(ticket);
                // Chatter that cannot be heard within a few seconds is not worth saying late.
                float patience = mode == DialogueMode.Bark ? 5f : 90f;
                while (!MyTurn(ticket))
                {
                    if (Time.time - ticket.since > patience || (stopWhen != null && stopWhen()))
                    {
                        waiting.Remove(ticket);
                        yield break;
                    }
                    yield return null;
                }
                waiting.Remove(ticket);
                serving = ticket;
            }

            float pitch = database.GetVoicePitch(speakerId);
            BeginBox(speakerId, displayName, mode);
            Transform from = mode == DialogueMode.Bark && SpeakerLocator != null ? SpeakerLocator(speakerId) : null;

            for (int i = 0; i < lines.Length; i++)
            {
                if (!blocking)
                {
                    // A conversation wants the box: a bark gives up, a thought steps aside and
                    // comes back afterwards with the rest of what it had to say.
                    if (ShouldYield(ticket, stopWhen))
                    {
                        if (ticket.priority == 1 || (stopWhen != null && stopWhen())) break;
                        EndBox(false);
                        serving = null;
                        ticket.since = Time.time;
                        waiting.Add(ticket);
                        while (!MyTurn(ticket)) yield return null;
                        waiting.Remove(ticket);
                        serving = ticket;
                        BeginBox(speakerId, displayName, mode);
                    }
                }

                if (mode == DialogueMode.Radio) voice?.SetRadioStatic(true);
                if (mode == DialogueMode.Face) FaceLineStarted?.Invoke(speakerId);
                string raw = lines[i];
                string shown = DialogueText.Format(raw, otherName);
                // A line that was only a dropped stage note: nothing to show.
                if (DialogueText.IsEmpty(shown)) continue;
                LineShown?.Invoke(speakerId, shown, mode);
                yield return TypeLine(shown, mode, speakerId, pitch, blocking, LaughIn(raw), from,
                    blocking ? null : (System.Func<bool>)(() => stopWhen != null && stopWhen()));

                if (blocking && timed)
                {
                    yield return null;
                    float hold = autoHoldBase + 0.6f + raw.Length * autoHoldPerChar;
                    for (float t = 0f; t < hold && !AdvancePressed(); t += Time.deltaTime) yield return null;
                }
                else if (blocking)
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
                        if (stopWhen != null && stopWhen()) break;
                        // Someone wants to speak to the player: the rest of this waits (thought) or goes (bark).
                        if (blockingWaiting > 0 && t > 0.5f) break;
                        if (ticket.priority == 1 && waiting.Exists(w => w.priority > 1) && t > 0.6f) break;
                        yield return null;
                    }
                    if (stopWhen != null && stopWhen()) break;
                }
            }

            if (mode == DialogueMode.Radio) voice?.SetRadioStatic(false);

            if (blocking)
            {
                EndBox(waiting.Count == 0 && blockingWaiting == 0);
                Game.Player?.RemoveLock(this);
                Close();
            }
            else
            {
                if (serving == ticket)
                {
                    EndBox(waiting.Count == 0 && blockingWaiting == 0);
                    serving = null;
                }
            }
        }

        private bool MyTurn(Ticket ticket)
        {
            if (IsBusy || blockingWaiting > 0 || serving != null) return false;
            foreach (Ticket other in waiting)
            {
                if (other == ticket) continue;
                if (other.priority > ticket.priority || (other.priority == ticket.priority && other.order < ticket.order)) return false;
            }
            return true;
        }

        private bool ShouldYield(Ticket ticket, System.Func<bool> stopWhen)
        {
            if (stopWhen != null && stopWhen()) return true;
            if (IsBusy || blockingWaiting > 0) return true;
            return ticket.priority == 1 && waiting.Exists(w => w.priority > 1);
        }

        /// <summary>Opens (or re-dresses) the box for a speaker; a different speaker pushes the last line up.</summary>
        private void BeginBox(string speakerId, string displayName, DialogueMode mode)
        {
            // What is on screen from someone else moves up before the box is re-dressed.
            bool sameVoice = speakerId == lastShownSpeaker && mode == lastShownMode;
            if (!sameVoice && lastShownSpeaker != null) view.PushHistory();
            view.Show(mode, displayName);
            lastShownSpeaker = speakerId;
            lastShownMode = mode;
        }

        private void EndBox(bool hide)
        {
            voice?.EndLine();
            if (hide)
            {
                view.Hide();
                lastShownSpeaker = null;
            }
            else StartCoroutine(HideIfIdle());
        }

        /// <summary>Kept up for whoever was queued; if nobody takes the box after all, it goes.</summary>
        private IEnumerator HideIfIdle()
        {
            for (float t = 0f; t < 0.6f; t += Time.unscaledDeltaTime)
            {
                if (IsBusy || serving != null) yield break;
                yield return null;
            }
            if (IsBusy || serving != null) yield break;
            view.Hide();
            lastShownSpeaker = null;
        }

        private IEnumerator TypeLine(string text, DialogueMode mode, string speakerId, float pitch, bool skippable, int laugh,
                                     Transform from, System.Func<bool> stop)
        {
            var body = view.Body;
            body.text = text;
            body.maxVisibleCharacters = 0;
            body.ForceMeshUpdate();

            int total = body.textInfo.characterCount;
            int shown = 0;
            float budget = 0f;
            voice?.BeginLine(mode, speakerId, pitch, from);

            float duck = mode == DialogueMode.Face || mode == DialogueMode.Radio ? 0.35f : 0.6f;
            bool skipped = false;
            while (shown < total)
            {
                Yanki.Core.AudioMix.Duck(duck, 0.6f);
                if (skippable && AdvancePressed())
                {
                    skipped = true;
                    break;
                }
                if (stop != null && stop()) break;

                budget += Time.deltaTime * charsPerSecond;
                while (budget >= 1f && shown < total)
                {
                    budget -= 1f;
                    char c = body.textInfo.characterInfo[shown].character;
                    shown++;

                    // Stage directions (italic) are read, not spoken.
                    if (!IsStageNote(body.textInfo.characterInfo[shown - 1], mode)) voice?.Character(c);
                    if (c == '.' || c == '?' || c == '!' || c == '…') budget -= sentencePause * charsPerSecond;
                    else if (c == ',' || c == ';') budget -= commaPause * charsPerSecond;
                }

                body.maxVisibleCharacters = shown;
                yield return null;
            }

            // Skipped ahead: the voice still says (quickly) what was left, so no line goes silent.
            if (skipped && voice != null)
            {
                int spoken = 0;
                for (int i = shown; i < total && spoken < 22; i++)
                {
                    TMP_CharacterInfo info = body.textInfo.characterInfo[i];
                    if (IsStageNote(info, mode)) continue;
                    if (i % 2 == 0 || char.IsPunctuation(info.character))
                    {
                        voice.Character(info.character);
                        spoken++;
                    }
                }
            }

            body.maxVisibleCharacters = total;
            voice?.EndLine();
            if (laugh != 0) voice?.Laugh(mode, laugh == 2);
        }

        /// <summary>
        /// A stage direction ("[Güler.]") is read, not spoken. They are italic and grey; thoughts are
        /// italic throughout, so in a thought only the grey ones count. (Testing italics alone
        /// left every one of the operator's own lines silent.)
        /// </summary>
        private static bool IsStageNote(TMP_CharacterInfo info, DialogueMode mode)
        {
            if ((info.style & FontStyles.Italic) == 0) return false;
            if (mode != DialogueMode.Thought) return true;
            Color32 c = info.color;
            return c.r == 0x8f && c.g == 0x89 && c.b == 0x7d;
        }

        /// <summary>
        /// Drops whatever is on screen (used when a cutscene is skipped). The caller must also stop
        /// the coroutine that was running Say/Choose.
        /// </summary>
        public void Interrupt()
        {
            waiting.Clear();
            serving = null;
            blockingWaiting = 0;
            voice?.EndLine();
            voice?.SetRadioStatic(false);
            if (view != null)
            {
                view.SetContinue(false);
                view.HideChoices();
                view.Hide();
                view.ClearHistory();
            }
            lastShownSpeaker = null;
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

        /// <summary>Test hook (the autopilot): picks an option for a prompt; wins over AutoChoice.</summary>
        public static System.Func<string, string[], int> AutoChooser { get; set; }

        // Domain reload is off in this project, so statics outlive a play session: a test hook left
        // on would otherwise skip every line of the next real game.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetTestHooks()
        {
            AutoAdvance = false;
            AutoChoice = -1;
            AutoChooser = null;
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

            Key[] keys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9 };
            for (int i = 0; i < optionCount && i < keys.Length; i++)
            {
                if (keyboard[keys[i]].wasPressedThisFrame) return i;
            }

            return -1;
        }
    }
}
