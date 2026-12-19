using System.Collections;
using UnityEngine;
using Yanki.Core;
using Yanki.Player;
using Yanki.Tasks;

namespace Yanki.World
{
    /// <summary>
    /// Chopping block: pull the axe out, set a round on the block, split it. The halves fall to
    /// either side and are picked up one by one (each counts toward the wood task).
    /// </summary>
    public class ChoppingBlock : Mechanism
    {
        [SerializeField] private Transform axe;
        [SerializeField] private Transform round;
        [SerializeField] private Transform halfA;
        [SerializeField] private Transform halfB;
        [SerializeField] private string woodTargetId = "woodpile";

        private Vector3 axeRest, roundRest, halfARest, halfBRest;
        private Quaternion axeRestRot, halfARestRot, halfBRestRot;
        private bool holdingAxe;
        private static AudioClip chopClip, pullClip;

        private void Awake()
        {
            if (axe != null) { axeRest = axe.localPosition; axeRestRot = axe.localRotation; }
            if (round != null) { roundRest = round.localPosition; round.gameObject.SetActive(false); }
            if (halfA != null) { halfARest = halfA.localPosition; halfARestRot = halfA.localRotation; halfA.gameObject.SetActive(false); }
            if (halfB != null) { halfBRest = halfB.localPosition; halfBRestRot = halfB.localRotation; halfB.gameObject.SetActive(false); }
            if (chopClip == null)
            {
                chopClip = SynthClips.Chop();
                pullClip = SynthClips.Click();
            }
        }

        // The block is in use while wood is wanted.
        public override bool CanInteract => !busy && Game.Tasks != null && Game.Tasks.HasTaskForTarget(woodTargetId) && !HalvesWaiting;

        private bool HalvesWaiting => (halfA != null && halfA.gameObject.activeSelf) || (halfB != null && halfB.gameObject.activeSelf);

        public override string Prompt => !holdingAxe ? "Baltayı kütükten çek" : round != null && round.gameObject.activeSelf ? "Odunu yar" : "Kütüğe odun koy";

        protected override IEnumerator DoStep(int index)
        {
            if (!holdingAxe)
            {
                Play(pullClip, 0.9f, 0.6f);
                yield return Move(axe, axeRest + Vector3.up * 0.25f, 0.25f);
                holdingAxe = true;
                // The axe leans against the block, ready.
                axe.localRotation = axeRestRot * Quaternion.Euler(0f, 0f, 60f);
                axe.localPosition = axeRest + new Vector3(0.35f, -0.25f, 0f);
                yield break;
            }

            if (round == null || !round.gameObject.activeSelf)
            {
                round.localPosition = roundRest;
                round.gameObject.SetActive(true);
                Play(pullClip, 0.6f, 0.5f);
                yield return new WaitForSeconds(0.2f);
                yield break;
            }

            // Swing: the axe rises above the round and comes down.
            Vector3 above = roundRest + Vector3.up * 0.9f;
            axe.localRotation = axeRestRot;
            yield return Move(axe, above, 0.3f);
            yield return Move(axe, roundRest + Vector3.up * 0.15f, 0.09f);
            Play(chopClip, 1f, Random.Range(0.9f, 1.1f));
            round.gameObject.SetActive(false);
            yield return SplitApart();
            axe.localPosition = axeRest + new Vector3(0.35f, -0.25f, 0f);
            axe.localRotation = axeRestRot * Quaternion.Euler(0f, 0f, 60f);
        }

        private IEnumerator SplitApart()
        {
            halfA.localPosition = roundRest;
            halfB.localPosition = roundRest;
            halfA.localRotation = halfARestRot;
            halfB.localRotation = halfBRestRot;
            halfA.gameObject.SetActive(true);
            halfB.gameObject.SetActive(true);
            for (float k = 0f; k < 1f; k += Time.deltaTime / 0.35f)
            {
                float arc = Mathf.Sin(k * Mathf.PI) * 0.15f;
                halfA.localPosition = Vector3.Lerp(roundRest, halfARest, k) + Vector3.up * arc;
                halfB.localPosition = Vector3.Lerp(roundRest, halfBRest, k) + Vector3.up * arc;
                halfA.localRotation = Quaternion.Slerp(halfARestRot, halfARestRot * Quaternion.Euler(0f, 0f, 80f), k);
                halfB.localRotation = Quaternion.Slerp(halfBRestRot, halfBRestRot * Quaternion.Euler(0f, 0f, -80f), k);
                yield return null;
            }
        }

        /// <summary>Called by a split half when it is picked up.</summary>
        public void Collected(Transform half)
        {
            half.gameObject.SetActive(false);
            if (Game.Tasks != null) Game.Tasks.Report(TaskCompletion.Interact, woodTargetId);
            TaskTarget.RaiseInteracted(woodTargetId);
            Play(pullClip, 0.5f, 0.45f);
            // Done for now: the axe goes back into the block.
            if (!HalvesWaiting && (Game.Tasks == null || !Game.Tasks.HasTaskForTarget(woodTargetId)))
            {
                holdingAxe = false;
                axe.localPosition = axeRest;
                axe.localRotation = axeRestRot;
            }
        }

#if UNITY_EDITOR
        public void Configure(AudioSource source, Transform axeTransform, Transform roundTransform, Transform a, Transform b)
        {
            targetId = "chop";
            audioSource = source;
            axe = axeTransform;
            round = roundTransform;
            halfA = a;
            halfB = b;
        }
#endif
    }
}
