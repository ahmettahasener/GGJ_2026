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
        [Header("Moving parts")]
        [SerializeField] private Transform fuelCap;
        [SerializeField] private Transform fuelCan;
        [Tooltip("Where the spout ends up while pouring (just above the filler); its rotation is the can held upright.")]
        [SerializeField] private Transform canOverTank;
        [Tooltip("The can's spout tip in the can's own space (its pivot is the middle of the base).")]
        [SerializeField] private Vector3 spoutLocal = new Vector3(-0.13f, 0.46f, 0.04f);
        [SerializeField] private Transform pourStream;
        [SerializeField] private Transform valveLever;
        [SerializeField] private Transform chokeKnob;

        private Vector3 capRest, canRestPos, chokeRest;
        private Quaternion capRestRot, canRestRot, valveRest;

        private int pulls;
        private int pullsNeeded = 3;
        private Vector3 handleRest;
        private static AudioClip pullClip, coughClip, runClip;

        private void Awake()
        {
            if (cordHandle != null) handleRest = cordHandle.localPosition;
            if (fuelCap != null) { capRest = fuelCap.localPosition; capRestRot = fuelCap.localRotation; }
            if (fuelCan != null) { canRestPos = fuelCan.position; canRestRot = fuelCan.rotation; }
            if (valveLever != null) valveRest = valveLever.localRotation;
            if (chokeKnob != null) chokeRest = chokeKnob.localPosition;
            if (pourStream != null) pourStream.gameObject.SetActive(false);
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
                    // Valve shut again, choke open, cap on.
                    if (valveLever != null) valveLever.localRotation = valveRest;
                    if (chokeKnob != null) chokeKnob.localPosition = chokeRest;
                    if (fuelCap != null) fuelCap.SetLocalPositionAndRotation(capRest, capRestRot);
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
                // The tank cap: two turns off, lifted and laid aside on the tank.
                Play(SynthClips.Click(), 0.8f, 0.6f);
                if (fuelCap != null)
                {
                    yield return Spin(fuelCap, -340f, 0.7f);
                    Play(SynthClips.Click(), 0.6f, 0.75f);
                    yield return Move(fuelCap, capRest + fuelCap.parent.InverseTransformVector(Vector3.up * 0.05f), 0.2f);
                    yield return Move(fuelCap, capRest + fuelCap.parent.InverseTransformVector(Vector3.up * 0.02f + Vector3.back * 0.1f), 0.25f);
                }
                else yield return new WaitForSeconds(0.4f);
                Think("generator.fuel.low");
                step = 1;
                yield break;
            }
            if (index == 1)
            {
                yield return Pour();
                // Cap back on.
                if (fuelCap != null)
                {
                    yield return Move(fuelCap, capRest, 0.25f);
                    yield return Spin(fuelCap, 340f, 0.5f);
                    fuelCap.localRotation = capRestRot;
                }
                Play(SynthClips.Click(), 0.8f, 0.6f);
                step = 2;
                yield break;
            }
            if (index == 2)
            {
                // Fuel valve: a quarter turn, the lever in line with the pipe.
                Play(SynthClips.Click(), 0.9f, 0.8f);
                if (valveLever != null) yield return Rotate(valveLever, valveRest * Quaternion.Euler(0f, 0f, 90f), 0.3f);
                Play(SynthClips.Water(), 0.25f, 1.6f);
                step = 3;
                yield break;
            }
            if (index == 3)
            {
                // Choke closed: the knob pulled out.
                Play(SynthClips.Click(), 0.9f, 1.2f);
                if (chokeKnob != null) yield return Move(chokeKnob, chokeRest + chokeKnob.parent.InverseTransformVector(Vector3.right * 0.035f), 0.2f);
                step = 4;
                pullsNeeded = Random.value < 0.5f ? 3 : 4;
                yield break;
            }
            if (index == 5)
            {
                Play(SynthClips.Click(), 0.9f, 1.1f);
                if (chokeKnob != null) StartCoroutine(Move(chokeKnob, chokeRest, 0.2f));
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

        /// <summary>
        /// The can comes up off the floor, over the open tank, tips: a stream runs into the filler
        /// while it glugs; then upright and back down where it stood.
        /// </summary>
        private IEnumerator Pour()
        {
            if (fuelCan == null || canOverTank == null)
            {
                Play(SynthClips.Water(), 0.9f, 0.45f);
                yield return new WaitForSeconds(1.4f);
                Play(SynthClips.Water(), 0.8f, 0.4f);
                yield return new WaitForSeconds(1.6f);
                yield break;
            }
            // Tipped about its thin side towards the spout, the spout tip over the filler; held upright
            // first a little higher, beside it, so the body never passes through the tank.
            Quaternion upright = canOverTank.rotation;
            Quaternion tipped = upright * Quaternion.Euler(0f, 0f, spoutLocal.x < 0f ? 75f : -75f);
            Vector3 tippedPos = canOverTank.position - tipped * spoutLocal;
            Vector3 uprightPos = tippedPos + Vector3.up * 0.15f;
            Vector3 lifted = canRestPos + Vector3.up * 0.45f;
            yield return MoveWorld(fuelCan, canRestPos, canRestRot, lifted, canRestRot, 0.45f);
            yield return MoveWorld(fuelCan, lifted, canRestRot, uprightPos, upright, 0.6f);
            yield return MoveWorld(fuelCan, uprightPos, upright, tippedPos, tipped, 0.5f);
            if (pourStream != null)
            {
                pourStream.gameObject.SetActive(true);
                Vector3 full = pourStream.localScale;
                for (float t = 0f; t < 0.15f; t += Time.deltaTime)
                {
                    pourStream.localScale = new Vector3(full.x, full.y * (t / 0.15f), full.z);
                    yield return null;
                }
                pourStream.localScale = full;
                for (int g = 0; g < 3; g++)
                {
                    Play(SynthClips.Water(), 0.95f, Random.Range(0.4f, 0.5f));
                    for (float t = 0f; t < 0.95f; t += Time.deltaTime)
                    {
                        // The stream wavers as the can glugs.
                        float wobble = 1f + Mathf.Sin(Time.time * 23f) * 0.12f;
                        pourStream.localScale = new Vector3(full.x * wobble, full.y, full.z * wobble);
                        yield return null;
                    }
                }
                pourStream.localScale = full;
                pourStream.gameObject.SetActive(false);
            }
            else yield return new WaitForSeconds(2.8f);
            yield return MoveWorld(fuelCan, tippedPos, tipped, uprightPos, upright, 0.4f);
            yield return MoveWorld(fuelCan, uprightPos, upright, lifted, canRestRot, 0.55f);
            yield return MoveWorld(fuelCan, lifted, canRestRot, canRestPos, canRestRot, 0.4f);
            Play(SynthClips.Click(), 0.5f, 0.45f);
        }

        /// <summary>Turns a part about its own axis (local up) by any number of degrees.</summary>
        private static IEnumerator Spin(Transform t, float degrees, float seconds)
        {
            float done = 0f;
            for (float k = 0f; k < 1f; k += Time.deltaTime / seconds)
            {
                float target = degrees * k;
                t.Rotate(0f, target - done, 0f, Space.Self);
                done = target;
                yield return null;
            }
            t.Rotate(0f, degrees - done, 0f, Space.Self);
        }

        private static IEnumerator MoveWorld(Transform t, Vector3 fromPos, Quaternion fromRot, Vector3 toPos, Quaternion toRot, float seconds)
        {
            for (float k = 0f; k < 1f; k += Time.deltaTime / seconds)
            {
                float e = k * k * (3f - 2f * k);
                t.SetPositionAndRotation(Vector3.Lerp(fromPos, toPos, e), Quaternion.Slerp(fromRot, toRot, e));
                yield return null;
            }
            t.SetPositionAndRotation(toPos, toRot);
        }

#if UNITY_EDITOR
        public void ConfigureParts(Transform cap, Transform can, Transform canPose, Vector3 spout, Transform stream, Transform valve, Transform choke)
        {
            spoutLocal = spout;
            fuelCap = cap;
            fuelCan = can;
            canOverTank = canPose;
            pourStream = stream;
            valveLever = valve;
            chokeKnob = choke;
        }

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
