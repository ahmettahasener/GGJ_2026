using System.Collections;
using TMPro;
using UnityEngine;
using Yanki.Core;

namespace Yanki.UI
{
    /// <summary>Full-screen black fade with an optional centered caption ("3. GÜN").</summary>
    public class ScreenFader : MonoBehaviour
    {
        [SerializeField] private CanvasGroup fadeGroup;
        [SerializeField] private TMP_Text caption;
        [SerializeField] private CanvasGroup captionGroup;

        private Coroutine captionRoutine;

        private void Awake()
        {
            Game.Register(this);
            if (captionGroup != null) captionGroup.alpha = 0f;
        }

        public void SetBlack()
        {
            if (fadeGroup != null) fadeGroup.alpha = 1f;
        }

        public IEnumerator FadeOut(float seconds) => FadeTo(1f, seconds);

        public IEnumerator FadeIn(float seconds) => FadeTo(0f, seconds);

        public void ShowCaption(string text, float holdSeconds)
        {
            if (caption == null || captionGroup == null) return;
            if (captionRoutine != null) StopCoroutine(captionRoutine);
            captionRoutine = StartCoroutine(CaptionRoutine(text, holdSeconds));
        }

        private IEnumerator FadeTo(float target, float seconds)
        {
            if (fadeGroup == null) yield break;

            float start = fadeGroup.alpha;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                fadeGroup.alpha = Mathf.Lerp(start, target, t / seconds);
                yield return null;
            }

            fadeGroup.alpha = target;
        }

        private IEnumerator CaptionRoutine(string text, float holdSeconds)
        {
            caption.text = text;
            yield return Fade(captionGroup, 1f, 0.8f);
            yield return new WaitForSecondsRealtime(holdSeconds);
            yield return Fade(captionGroup, 0f, 1.2f);
            captionRoutine = null;
        }

        private static IEnumerator Fade(CanvasGroup group, float target, float seconds)
        {
            float start = group.alpha;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                group.alpha = Mathf.Lerp(start, target, t / seconds);
                yield return null;
            }

            group.alpha = target;
        }
    }
}
