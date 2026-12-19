using System.Collections;
using UnityEngine;
using Yanki.Core;
using Yanki.Player;
using Yanki.Tasks;

namespace Yanki.World
{
    /// <summary>
    /// Generator, a proper job: open the tank and see it is nearly dry, top it up from the can,
    /// open the fuel valve, close the choke, pull the cord (the first pulls cough and die; it
    /// catches on the third or fourth), then it runs rough and hunting until the choke is opened
    /// again, and settles into a low steady hum.
    /// </summary>
    public class GeneratorMechanism : Mechanism
    {
        [SerializeField] private Transform cordHandle;
        [SerializeField] private AudioSource engineSource;

        private int pulls;
        private int pullsNeeded = 3;
        private Vector3 handleRest;
        private static AudioClip pullClip, coughClip, runClip;

        private void Awake()
        {
            if (cordHandle != null) handleRest = cordHandle.localPosition;
            if (pullClip == null)
            {
                pullClip = SynthClips.CordPull();
                coughClip = SynthClips.EngineCough();
                runClip = SynthClips.EngineRun();
            }
        }

        public override bool CanInteract
        {
            get
            {
                if (!busy && step >= Done && Game.Tasks != null && Game.Tasks.HasTaskForTarget(targetId))
                {
                    // Broken again (a new task): stopped, valve shut.
                    step = 0;
                    pulls = 0;
                    if (engineSource != null) engineSource.Stop();
                }
                return base.CanInteract;
            }
        }

        private const int Done = 6;

        public override string Prompt =>
            step == 0 ? "Yakıt deposunu aç" :
            step == 1 ? "Bidondan mazot doldur" :
            step == 2 ? "Yakıt vanasını aç" :
            step == 3 ? "Jikleyi kapat" :
            step == 4 ? "Marş ipini çek" : "Jikleyi aç";

        /// <summary>
        /// The generator dying (heard through the building): the hum stumbles, coughs twice and
        /// stops. Used before the "fix the generator" task so the thought follows the sound.
        /// </summary>
        public IEnumerator Fail()
        {
            if (engineSource != null && runClip != null && !engineSource.isPlaying)
            {
                engineSource.clip = runClip;
                engineSource.loop = true;
                engineSource.Play();
                yield return new WaitForSeconds(0.6f);
            }
            for (float t = 0f; t < 1.6f && engineSource != null; t += Time.deltaTime)
            {
                engineSource.pitch = 1f - t * 0.25f + (Mathf.PerlinNoise(t * 9f, 0.5f) - 0.5f) * 0.4f;
                yield return null;
            }
            Play(coughClip, 1f, 0.8f);
            yield return new WaitForSeconds(0.5f);
            Play(coughClip, 0.8f, 0.7f);
            if (engineSource != null)
            {
                engineSource.Stop();
                engineSource.pitch = 1f;
            }
            step = Done;
            pulls = 0;
        }

        private void Update()
        {
            // Running rough on full choke: the engine hunts up and down until the choke is opened.
            if (step == 5 && engineSource != null && engineSource.isPlaying)
                engineSource.pitch = 0.9f + Mathf.PerlinNoise(Time.time * 1.7f, 0.3f) * 0.35f;
        }

        protected override IEnumerator DoStep(int index)
        {
            if (index == 0)
            {
                Play(SynthClips.Click(), 0.7f, 0.6f);
                yield return new WaitForSeconds(0.4f);
                Think("generator.fuel.low");
                step = 1;
                yield break;
            }
            if (index == 1)
            {
                // Glugging from the can, a few seconds of it.
                Play(SynthClips.Water(), 0.8f, 0.45f);
                yield return new WaitForSeconds(1.4f);
                Play(SynthClips.Water(), 0.7f, 0.4f);
                yield return new WaitForSeconds(1.6f);
                Play(SynthClips.Click(), 0.6f, 0.6f);
                step = 2;
                yield break;
            }
            if (index == 2)
            {
                Play(SynthClips.Click(), 0.7f, 0.8f);
                step = 3;
                yield break;
            }
            if (index == 3)
            {
                Play(SynthClips.Click(), 0.7f, 1.2f);
                step = 4;
                pullsNeeded = Random.value < 0.5f ? 3 : 4;
                yield break;
            }
            if (index == 5)
            {
                Play(SynthClips.Click(), 0.7f, 1.1f);
                for (float t = 0f; t < 1.2f && engineSource != null; t += Time.deltaTime)
                {
                    engineSource.pitch = Mathf.Lerp(engineSource.pitch, 1f, t / 1.2f);
                    yield return null;
                }
                if (engineSource != null) engineSource.pitch = 1f;
                step = Done;
                Report();
                yield break;
            }

            // Pull: the handle comes out fast and snaps back.
            Vector3 outward = handleRest + Vector3.right * 0.45f;
            Play(pullClip, 0.9f, Random.Range(0.9f, 1.1f));
            yield return Move(cordHandle, outward, 0.18f);
            yield return Move(cordHandle, handleRest, 0.3f);
            pulls++;
            if (pulls < pullsNeeded)
            {
                Play(coughClip, 0.9f, Random.Range(0.85f, 1.05f));
                yield return new WaitForSeconds(0.6f);
                if (pulls == pullsNeeded - 1) Think("generator.almost");
                yield break;
            }

            Play(coughClip, 1f, 1.1f);
            yield return new WaitForSeconds(0.35f);
            if (engineSource != null)
            {
                engineSource.clip = runClip;
                engineSource.loop = true;
                engineSource.Play();
            }
            step = 5;
            yield return new WaitForSeconds(1.2f);
            Think("generator.rough");
        }

#if UNITY_EDITOR
        public void Configure(string id, AudioSource source, AudioSource engine, Transform handle)
        {
            targetId = id;
            audioSource = source;
            engineSource = engine;
            cordHandle = handle;
        }
#endif
    }
}
