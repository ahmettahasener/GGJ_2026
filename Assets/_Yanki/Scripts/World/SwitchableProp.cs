using System.Collections;
using UnityEngine;
using Yanki.Player;

namespace Yanki.World
{
    /// <summary>
    /// Household things that switch on and off with the interact key: a tap (water stream and its
    /// sound), a fridge (door swings, inner light, hum), a microwave (light, hum, a ding when it
    /// stops by itself), a cooktop ring (glow). Pure set dressing that answers when touched.
    /// </summary>
    public class SwitchableProp : MonoBehaviour, IInteractable
    {
        public enum Hum { None, Water, Fridge, Microwave, Burner }

        [SerializeField] private string promptOn = "Aç";
        [SerializeField] private string promptOff = "Kapat";
        [SerializeField] private GameObject[] showWhenOn;
        [SerializeField] private Light[] lights;
        [SerializeField] private Transform hinge;
        [SerializeField] private Vector3 openEuler = new Vector3(0f, -100f, 0f);
        [SerializeField] private AudioSource source;
        [SerializeField] private Hum hum;
        [SerializeField] private float autoOffSeconds;
        [Tooltip("Optional: slides out by slideOffset (parent space) while on: a drawer.")]
        [SerializeField] private Transform slider;
        [SerializeField] private Vector3 slideOffset;

        private bool on;
        private Quaternion closed;
        private Vector3 slideHome;
        private float openAmount;
        private Coroutine timer;

        public string Prompt => on ? promptOff : promptOn;
        public bool CanInteract => true;
        public bool IsOn => on;
        public bool Slides => slider != null;

        private void Awake()
        {
            if (hinge != null) closed = hinge.localRotation;
            if (slider != null) slideHome = slider.localPosition;
            Apply();
        }

        public void Interact() => Set(!on);

        public void Set(bool value)
        {
            on = value;
            Apply();
            if (source != null)
            {
                SynthClips.ClickInto(source, on ? 1f : 0.8f);
                AudioClip loop = HumClip(hum);
                if (on && loop != null)
                {
                    source.clip = loop;
                    source.loop = true;
                    source.Play();
                }
                else if (!on) source.Stop();
            }
            if (timer != null) StopCoroutine(timer);
            timer = on && autoOffSeconds > 0f ? StartCoroutine(AutoOff()) : null;
        }

        private IEnumerator AutoOff()
        {
            yield return new WaitForSeconds(autoOffSeconds);
            Set(false);
            if (source != null) source.PlayOneShot(SynthClips.Ding(), 0.7f);
        }

        private void Apply()
        {
            if (showWhenOn != null)
                foreach (GameObject go in showWhenOn)
                    if (go != null) go.SetActive(on);
            if (lights != null)
                foreach (Light light in lights)
                    if (light != null) light.enabled = on;
        }

        private void Update()
        {
            if (hinge == null && slider == null) return;
            float next = Mathf.MoveTowards(openAmount, on ? 1f : 0f, Time.deltaTime / 0.5f);
            openAmount = next;
            float k = openAmount * openAmount * (3f - 2f * openAmount);
            if (hinge != null) hinge.localRotation = closed * Quaternion.Euler(openEuler * k);
            if (slider != null) slider.localPosition = slideHome + slideOffset * k;
        }

        private static AudioClip HumClip(Hum kind)
        {
            switch (kind)
            {
                case Hum.Water: return SynthClips.Water();
                case Hum.Fridge: return SynthClips.Hum(50f, 0.18f);
                case Hum.Microwave: return SynthClips.Hum(120f, 0.3f);
                case Hum.Burner: return SynthClips.Hum(30f, 0.08f);
                default: return null;
            }
        }

#if UNITY_EDITOR
        public void Configure(string onPrompt, string offPrompt, GameObject[] shown, Light[] lamps, Transform door, Vector3 open,
                              AudioSource audio, Hum sound, float autoOff = 0f)
        {
            promptOn = onPrompt;
            promptOff = offPrompt;
            showWhenOn = shown;
            lights = lamps;
            hinge = door;
            openEuler = open;
            source = audio;
            hum = sound;
            autoOffSeconds = autoOff;
        }

        /// <summary>Makes it a drawer: <paramref name="moving"/> slides out by <paramref name="offset"/> when opened.</summary>
        public void ConfigureSlide(Transform moving, Vector3 offset)
        {
            slider = moving;
            slideOffset = offset;
        }
#endif
    }
}
