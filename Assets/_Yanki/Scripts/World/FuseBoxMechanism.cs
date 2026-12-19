using System.Collections;
using UnityEngine;
using Yanki.Core;
using Yanki.Player;
using Yanki.Tasks;

namespace Yanki.World
{
    /// <summary>
    /// Fuse box: open the lid; for a fault, pull the blown fuse and push in a new one; then throw
    /// the main switch up. Checking the room only needs the lid opened and a look inside.
    /// </summary>
    public class FuseBoxMechanism : Mechanism
    {
        [SerializeField] private Transform lid;
        [SerializeField] private Transform mainSwitch;
        [SerializeField] private Renderer blownFuse;
        [SerializeField] private Material goodFuse;
        [SerializeField] private AudioClip switchClip;
        [SerializeField] private AudioClip lidClip;

        private Quaternion lidClosed, switchUp;
        private Material blownMaterial;

        private bool Repair => Game.Tasks != null && Game.Tasks.IsActive("fix_fuses");

        private void Awake()
        {
            if (lid != null) lidClosed = lid.localRotation;
            if (mainSwitch != null) switchUp = mainSwitch.localRotation;
            if (blownFuse != null) blownMaterial = blownFuse.sharedMaterial;
        }

        public override bool CanInteract
        {
            get
            {
                // A new task on the box starts the sequence again (the lid was shut since).
                if (!busy && step > 0 && Game.Tasks != null && Game.Tasks.HasTaskForTarget(targetId) && stepDoneFor != Game.Tasks.FindByTarget(targetId))
                {
                    // The lid is left as it is: if it is still open there is no "open the lid" step.
                    bool lidOpen = lid != null && Quaternion.Angle(lid.localRotation, lidClosed) > 5f;
                    step = lidOpen ? 1 : 0;
                    if (blownFuse != null && blownMaterial != null) blownFuse.sharedMaterial = blownMaterial;
                    if (lidOpen && Repair && mainSwitch != null) mainSwitch.localRotation = switchUp * Quaternion.Euler(70f, 0f, 0f);
                }
                return base.CanInteract;
            }
        }

        private ActiveTask stepDoneFor;

        public override string Prompt
        {
            get
            {
                if (step == 0) return "Kapağı aç";
                if (!Repair) return "Sigortalara bak";
                return step == 1 ? "Yanık sigortayı değiştir" : "Ana şalteri kaldır";
            }
        }

        protected override IEnumerator DoStep(int index)
        {
            stepDoneFor = Game.Tasks != null ? Game.Tasks.FindByTarget(targetId) : null;
            if (index == 0)
            {
                Play(lidClip, 0.8f, 0.9f);
                yield return Rotate(lid, lidClosed * Quaternion.Euler(0f, -110f, 0f), 0.6f);
                step = 1;
                if (Repair && mainSwitch != null) mainSwitch.localRotation = switchUp * Quaternion.Euler(70f, 0f, 0f);
                yield break;
            }
            if (!Repair)
            {
                yield return new WaitForSeconds(0.4f);
                Report();
                yield break;
            }
            if (index == 1)
            {
                Play(switchClip, 0.6f, 0.7f);
                yield return new WaitForSeconds(0.5f);
                if (blownFuse != null && goodFuse != null) blownFuse.sharedMaterial = goodFuse;
                Play(switchClip, 0.6f, 1.1f);
                step = 2;
                yield break;
            }
            // Throw the main switch: a heavy clack, the lights come back.
            yield return Rotate(mainSwitch, switchUp, 0.25f);
            Play(switchClip, 1f, 0.8f);
            step = 3;
            Report();
        }

#if UNITY_EDITOR
        public void Configure(string id, AudioSource source, Transform lidHinge, Transform switchLever, Renderer fuse, Material good,
                              AudioClip click, AudioClip lidSound)
        {
            targetId = id;
            audioSource = source;
            lid = lidHinge;
            mainSwitch = switchLever;
            blownFuse = fuse;
            goodFuse = good;
            switchClip = click;
            lidClip = lidSound;
        }
#endif
    }
}
