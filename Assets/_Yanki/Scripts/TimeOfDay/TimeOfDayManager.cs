using System;
using UnityEngine;
using Yanki.Core;

namespace Yanki.TimeOfDay
{
    /// <summary>
    /// In-game clock. Time only moves when tasks are completed (AdvanceTime), and it slides
    /// smoothly to the new hour so sun and sky visibly move. Frozen during bed time.
    /// </summary>
    public class TimeOfDayManager : MonoBehaviour
    {
        [SerializeField, Range(0f, 24f)] private float dayStartHour = 7.5f;
        [Tooltip("Latest hour the clock can reach before bed (values above 24 wrap past midnight).")]
        [SerializeField] private float latestHour = 26f;
        [Tooltip("Real seconds it takes to slide one in-game hour.")]
        [SerializeField] private float secondsPerHourTransition = 3f;

        private float targetHour;

        /// <summary>Continuous hour; may exceed 24 after midnight. Use Hour24 for display.</summary>
        public float Hour { get; private set; }
        public float Hour24 => Mathf.Repeat(Hour, 24f);
        public bool IsFrozen { get; private set; }

        public event Action<float> HourChanged;

        private void Awake()
        {
            Game.Register(this);
            Hour = targetHour = dayStartHour;
        }

        private void Update()
        {
            if (Mathf.Approximately(Hour, targetHour)) return;

            float step = Time.deltaTime / Mathf.Max(0.01f, secondsPerHourTransition);
            Hour = Mathf.MoveTowards(Hour, targetHour, step);
            HourChanged?.Invoke(Hour);
        }

        public void AdvanceTime(float minutes)
        {
            if (IsFrozen) return;
            targetHour = Mathf.Min(targetHour + minutes / 60f, latestHour);
        }

        public void SetHour(float hour, bool instant = true)
        {
            targetHour = hour;
            if (!instant) return;
            Hour = hour;
            HourChanged?.Invoke(Hour);
        }

        public void SetFrozen(bool frozen) => IsFrozen = frozen;

        public void ResetForNewDay()
        {
            IsFrozen = false;
            SetHour(dayStartHour);
        }

        public string FormatClock()
        {
            float h = Hour24;
            int hours = Mathf.FloorToInt(h);
            int minutes = Mathf.FloorToInt((h - hours) * 60f);
            return $"{hours:00}:{minutes:00}";
        }
    }
}
