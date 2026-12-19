using UnityEngine;
using UnityEngine.SceneManagement;

namespace Yanki.Core
{
    /// <summary>
    /// Carries a prepared world (a loaded checkpoint, or a debug scenario) across the scene reload
    /// that starts it, and clears what static state the previous run left behind.
    /// </summary>
    public static class SessionBoot
    {
        /// <summary>The world the next GameFlowManager starts with, instead of a fresh run.</summary>
        public static WorldState PendingWorld { get; private set; }

        /// <summary>A debug sequence the first day should run instead of its normal script.</summary>
        public static string PendingSequence { get; private set; }

        /// <summary>Called on every run start, so nothing from a previous run leaks in.</summary>
        public static event System.Action ResetStatics;

        public static void Restart(WorldState world, string sequence)
        {
            PendingWorld = world;
            PendingSequence = sequence;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        public static void NewGame() => Restart(null, null);

        public static WorldState TakeWorld()
        {
            WorldState world = PendingWorld;
            PendingWorld = null;
            ResetStatics?.Invoke();
            return world;
        }

        public static string TakeSequence()
        {
            string sequence = PendingSequence;
            PendingSequence = null;
            return sequence;
        }
    }
}
