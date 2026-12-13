using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Yanki.Core;
using Yanki.World;

namespace Yanki.UI
{
    /// <summary>
    /// Black screen with the ending (or death) text from Story/endings.json, line by line,
    /// then "press R to start again". Listens to GameFlowManager.GameEnded; the caption is the
    /// endings key ("goodEnding.credits", "deaths.chase.caught"...).
    /// </summary>
    public class EndingScreen : MonoBehaviour
    {
        private const string EndingsSpeaker = "endings";

        [SerializeField] private CanvasGroup group;
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text body;
        [SerializeField] private TMP_Text hint;
        [SerializeField] private float secondsPerLine = 3.6f;

        private bool canRestart;

        private void Start()
        {
            if (group != null)
            {
                group.alpha = 0f;
                group.blocksRaycasts = false;
            }
            if (Game.Flow != null) Game.Flow.GameEnded += HandleEnded;
        }

        private void OnDestroy()
        {
            if (Game.Flow != null) Game.Flow.GameEnded -= HandleEnded;
        }

        private void HandleEnded(EndingType ending, string caption)
        {
            StopAllCoroutines();
            StartCoroutine(Show(ending, caption));
        }

        private IEnumerator Show(EndingType ending, string caption)
        {
            if (Game.Dialogue != null) Game.Dialogue.Interrupt();
            if (Game.Fader != null) yield return Game.Fader.FadeOut(ending == EndingType.Death ? 0.35f : 2f);

            string key = caption;
            if (string.IsNullOrEmpty(key) || !key.Contains("."))
            {
                key = ending == EndingType.Good ? "goodEnding.credits"
                    : ending == EndingType.Bad ? "badEnding.credits" : "deaths.chase.caught";
            }

            string[] lines = Game.Dialogue != null && Game.Dialogue.Database != null
                ? Game.Dialogue.Database.GetLines(EndingsSpeaker, key)
                : new string[0];

            if (title != null)
            {
                title.text = ending == EndingType.Good ? "YANKI" : ending == EndingType.Bad ? "YANKI" : "ÖLDÜN";
            }
            if (body != null) body.text = string.Empty;
            if (hint != null) hint.alpha = 0f;
            if (group != null)
            {
                group.blocksRaycasts = true;
                for (float t = 0f; t < 1.5f; t += Time.unscaledDeltaTime)
                {
                    group.alpha = t / 1.5f;
                    yield return null;
                }
                group.alpha = 1f;
            }

            foreach (string line in lines)
            {
                if (body != null) body.text += (body.text.Length > 0 ? "\n\n" : string.Empty) + line;
                yield return new WaitForSecondsRealtime(secondsPerLine);
            }

            if (hint != null)
            {
                hint.text = "Yeniden başlamak için  <b>R</b>";
                for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime)
                {
                    hint.alpha = t;
                    yield return null;
                }
                hint.alpha = 1f;
            }

            canRestart = true;
        }

        private void Update()
        {
            if (!canRestart || Keyboard.current == null || !Keyboard.current.rKey.wasPressedThisFrame) return;
            canRestart = false;
            Door.ResetLocks();
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

#if UNITY_EDITOR
        public void Configure(CanvasGroup canvasGroup, TMP_Text titleText, TMP_Text bodyText, TMP_Text hintText)
        {
            group = canvasGroup;
            title = titleText;
            body = bodyText;
            hint = hintText;
        }
#endif
    }
}
