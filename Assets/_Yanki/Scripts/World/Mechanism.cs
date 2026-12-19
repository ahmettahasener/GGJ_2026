using System.Collections;
using UnityEngine;
using Yanki.Core;
using Yanki.Player;
using Yanki.Tasks;

namespace Yanki.World
{
    /// <summary>
    /// A chore done by hand, step by step (open the lid, flip the switch...). Each press of the
    /// interact key does one step with its own motion and sound; only the last step reports the
    /// task target, so the task is finished by doing it, not by looking at it. A step may take a
    /// moment (Busy) during which the prompt is hidden.
    /// </summary>
    public abstract class Mechanism : MonoBehaviour, IInteractable
    {
        [SerializeField] protected string targetId;
        [SerializeField] protected AudioSource audioSource;

        protected int step;
        protected bool busy;

        public abstract string Prompt { get; }

        public virtual bool CanInteract => !busy && Game.Tasks != null && Game.Tasks.HasTaskForTarget(targetId);

        public void Interact()
        {
            if (!CanInteract) return;
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            busy = true;
            yield return DoStep(step);
            busy = false;
        }

        protected abstract IEnumerator DoStep(int index);

        /// <summary>Reports the target: the task moves on (or completes).</summary>
        protected void Report()
        {
            if (Game.Tasks != null) Game.Tasks.Report(TaskCompletion.Interact, targetId);
            TaskTarget.RaiseInteracted(targetId);
        }

        protected void Play(AudioClip clip, float volume = 1f, float pitch = 1f)
        {
            if (audioSource == null || clip == null) return;
            audioSource.pitch = pitch;
            audioSource.PlayOneShot(clip, volume);
        }

        protected static IEnumerator Rotate(Transform t, Quaternion to, float seconds)
        {
            if (t == null) yield break;
            Quaternion from = t.localRotation;
            for (float k = 0f; k < 1f; k += Time.deltaTime / seconds)
            {
                t.localRotation = Quaternion.Slerp(from, to, k * k * (3f - 2f * k));
                yield return null;
            }
            t.localRotation = to;
        }

        protected static IEnumerator Move(Transform t, Vector3 to, float seconds)
        {
            if (t == null) yield break;
            Vector3 from = t.localPosition;
            for (float k = 0f; k < 1f; k += Time.deltaTime / seconds)
            {
                t.localPosition = Vector3.Lerp(from, to, k * k * (3f - 2f * k));
                yield return null;
            }
            t.localPosition = to;
        }

        protected void Think(string key)
        {
            if (Game.Dialogue != null && !Game.Dialogue.IsBusy) Game.Dialogue.ThinkNow(key);
        }
    }
}
