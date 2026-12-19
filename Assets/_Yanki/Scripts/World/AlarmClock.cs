using System.Collections;
using UnityEngine;
using Yanki.Atmosphere;
using Yanki.Core;

namespace Yanki.World
{
    /// <summary>The wind-up clock on the nightstand: rings when a new day starts, then runs down by itself.</summary>
    [RequireComponent(typeof(AudioSource))]
    public class AlarmClock : MonoBehaviour
    {
        [SerializeField] private float ringSeconds = 4.5f;
        [SerializeField] private Transform bellHammer;

        public static AlarmClock Instance { get; private set; }

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void OnEnable()
        {
            if (Game.Flow != null) Game.Flow.DayStarted += OnDayStarted;
        }

        private void Start()
        {
            // Game.Flow may register after this object enabled.
            if (Game.Flow != null)
            {
                Game.Flow.DayStarted -= OnDayStarted;
                Game.Flow.DayStarted += OnDayStarted;
            }
        }

        private void OnDisable()
        {
            if (Game.Flow != null) Game.Flow.DayStarted -= OnDayStarted;
        }

        private void OnDayStarted(int day)
        {
            if (day > 1) StartCoroutine(Ring());
        }

        public IEnumerator Ring()
        {
            AudioSource source = GetComponent<AudioSource>();
            source.clip = SynthClips.Alarm();
            source.loop = true;
            source.SetVolume(0.7f);
            source.Play();
            Vector3 rest = transform.localPosition;
            for (float t = 0f; t < ringSeconds; t += Time.deltaTime)
            {
                // Rattles on the nightstand; the spring winds down so the last second is quieter.
                transform.localPosition = rest + Random.insideUnitSphere * 0.003f;
                source.SetVolume(0.7f * Mathf.Clamp01((ringSeconds - t) / 1.2f));
                yield return null;
            }
            transform.localPosition = rest;
            source.Stop();
        }
    }
}
