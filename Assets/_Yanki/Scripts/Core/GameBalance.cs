using UnityEngine;

namespace Yanki.Core
{
    [CreateAssetMenu(menuName = "Yanki/Game Balance", fileName = "GameBalance")]
    public class GameBalance : ScriptableObject
    {
        [Header("Run")]
        [SerializeField] private int totalDays = 10;
        [Tooltip("Expelled + deaths caused by the player at or above this value leads to the bad ending.")]
        [SerializeField] private int badEndingThreshold = 3;

        [Header("Flow")]
        [Tooltip("Seconds with no active task and no running scenario before 'go to bed' is forced.")]
        [SerializeField] private float idleWatchdogSeconds = 3f;
        [SerializeField] private float sleepFadeSeconds = 2.5f;
        [SerializeField] private float wakeFadeSeconds = 2f;

        public int TotalDays => totalDays;
        public int BadEndingThreshold => badEndingThreshold;
        public float IdleWatchdogSeconds => idleWatchdogSeconds;
        public float SleepFadeSeconds => sleepFadeSeconds;
        public float WakeFadeSeconds => wakeFadeSeconds;
    }
}
