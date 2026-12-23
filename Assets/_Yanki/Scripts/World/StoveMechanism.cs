using System.Collections;
using UnityEngine;
using Yanki.Atmosphere;
using Yanki.Core;
using Yanki.Player;
using Yanki.Tasks;

namespace Yanki.World
{
    /// <summary>
    /// Wood stove: open the door, lay the logs, strike a match. The fire catches slowly, the light
    /// grows and flickers on the walls, and it crackles while it burns.
    /// </summary>
    public class StoveMechanism : Mechanism
    {
        [SerializeField] private Transform stoveDoor;
        [SerializeField] private GameObject logs;
        [SerializeField] private Light fireLight;
        [SerializeField] private Renderer glow;
        [SerializeField] private AudioSource crackleSource;
        [SerializeField] private float litIntensity = 2.6f;
        [SerializeField] private ParticleSystem flames;
        [SerializeField] private ParticleSystem embers;
        [SerializeField] private ParticleSystem smoke;
        [SerializeField] private Light insideLight;
        [SerializeField] private float insideIntensity = 0.7f;

        private Quaternion doorClosed;
        private bool lit = true;
        private bool open;
        private static AudioClip crackleClip, matchClip;

        private void Awake()
        {
            if (stoveDoor != null) doorClosed = stoveDoor.localRotation;
            if (crackleClip == null)
            {
                crackleClip = SynthClips.Crackle();
                matchClip = SynthClips.Match();
            }
            if (crackleSource != null)
            {
                crackleSource.clip = crackleClip;
                crackleSource.loop = true;
            }
            SetLit(true, true);
        }

        private void Update()
        {
            // A stove task means the fire has gone out.
            if (lit && step == 0 && !busy && Game.Tasks != null && Game.Tasks.HasTaskForTarget(targetId)) SetLit(false, true);
        }

        private static readonly Quaternion Swing = Quaternion.Euler(0f, 105f, 0f);

        private bool ChoreDue => Game.Tasks != null && Game.Tasks.HasTaskForTarget(targetId);

        /// <summary>The door in the player's hand: the chore's next step while there is one, else just open and shut.</summary>
        public bool HandFree => !busy;
        public string HandPrompt => ChoreDue ? Prompt : open ? "Soba kapağını kapat" : "Soba kapağını aç";

        public void UseByHand()
        {
            if (busy) return;
            if (ChoreDue) Interact();
            else StartCoroutine(ByHand());
        }

        private IEnumerator ByHand()
        {
            busy = true;
            yield return MoveDoor(!open);
            busy = false;
        }

        private IEnumerator MoveDoor(bool opening)
        {
            Play(SynthClips.Click(), 0.7f, opening ? 0.55f : 0.5f);
            open = opening;
            yield return Rotate(stoveDoor, opening ? doorClosed * Swing : doorClosed, 0.6f);
        }

        public override string Prompt => step == 0 && !open ? "Soba kapağını aç" : step <= 1 ? "Odunları yerleştir" : "Kibriti çak";

        protected override IEnumerator DoStep(int index)
        {
            if (index == 0)
            {
                if (!open)
                {
                    yield return MoveDoor(true);
                    step = 1;
                    yield break;
                }
                index = 1; // already standing open (the player had a look): straight on to the logs
            }
            if (index == 1)
            {
                if (logs != null) logs.SetActive(true);
                Play(SynthClips.Chop(), 0.35f, 1.6f);
                yield return new WaitForSeconds(0.3f);
                step = 2;
                yield break;
            }

            Play(matchClip, 0.9f);
            yield return new WaitForSeconds(0.6f);
            // Catches slowly: a small flame, then the logs.
            lit = true;
            if (crackleSource != null) { crackleSource.SetVolume(0f); crackleSource.Play(); }
            for (float k = 0f; k < 1f; k += Time.deltaTime / 4f)
            {
                SetFire(k);
                yield return null;
            }
            SetFire(1f);
            yield return MoveDoor(false);
            step = 0;
            Report();
        }

        private void SetLit(bool on, bool instant)
        {
            lit = on;
            if (logs != null) logs.SetActive(on);
            SetFire(on ? 1f : 0f);
            if (crackleSource != null)
            {
                if (on && !crackleSource.isPlaying && Application.isPlaying) crackleSource.Play();
                if (!on) crackleSource.Stop();
            }
        }

        private void SetFire(float amount)
        {
            if (fireLight != null)
            {
                fireLight.enabled = amount > 0.01f;
                fireLight.intensity = litIntensity * amount;
                var flicker = fireLight.GetComponent<LightFlicker>();
                if (flicker != null) flicker.enabled = amount > 0.5f;
            }
            if (insideLight != null)
            {
                insideLight.enabled = amount > 0.01f;
                insideLight.intensity = insideIntensity * amount;
            }
            if (glow != null) glow.enabled = amount > 0.05f;
            if (crackleSource != null) crackleSource.SetVolume(0.55f * amount);
            // Flames on the logs while it burns; once out, only coals, a few sparks and thin smoke.
            SetRate(flames, 45f * amount);
            SetRate(embers, Mathf.Lerp(1.2f, 7f, amount));
            SetRate(smoke, amount < 0.05f ? 4f : 0f);
        }

        private static void SetRate(ParticleSystem system, float rate)
        {
            if (system == null || !Application.isPlaying) return;
            var emission = system.emission;
            emission.rateOverTime = rate;
            if (rate > 0.01f && !system.isPlaying) system.Play();
            else if (rate <= 0.01f && system.isPlaying) system.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

#if UNITY_EDITOR
        public void Configure(string id, AudioSource source, AudioSource crackle, Transform door, GameObject logsInside, Light fire, Renderer glowQuad)
        {
            targetId = id;
            audioSource = source;
            crackleSource = crackle;
            stoveDoor = door;
            logs = logsInside;
            fireLight = fire;
            glow = glowQuad;
        }

        public void ConfigureEffects(ParticleSystem flameParticles, ParticleSystem emberParticles, ParticleSystem smokeParticles, Light inside)
        {
            flames = flameParticles;
            embers = emberParticles;
            smoke = smokeParticles;
            insideLight = inside;
            insideIntensity = inside.intensity;
        }
#endif
    }
}
