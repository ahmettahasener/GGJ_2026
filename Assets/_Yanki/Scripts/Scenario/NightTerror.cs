using System.Collections;
using UnityEngine;
using Yanki.Core;
using Yanki.Player;
using Yanki.Scenario.Scares;
using Yanki.Tasks;
using Yanki.World;

namespace Yanki.Scenario
{
    /// <summary>
    /// Falling asleep alone in the tower with the Echo. It is not a quiet death in the dark: a
    /// sound wakes the player, and when the eyes open it is either right there over the bed, or
    /// somewhere down the corridor, already coming. Inside the tower it always catches them.
    /// </summary>
    public static class NightTerror
    {
        private static int nights;

        static NightTerror() => SessionBoot.ResetStatics += () => nights = 0;

        /// <summary>Runs from black (asleep) to the end of the run. Never returns normally.</summary>
        public static IEnumerator WakeToIt()
        {
            PlayerMotor player = Game.Player;
            ScareDirector scares = ScareDirector.Instance;
            EchoStalker monster = EchoStalker.Instance;
            if (Game.Fader != null) Game.Fader.SetBlack();
            if (Game.Flow != null) Game.Flow.SetPhase(GamePhase.Chase);
            // Whatever was left on the list from the day no longer matters.
            if (Game.Tasks != null) Game.Tasks.CancelAll();
            if (player != null) player.AddLock(typeof(NightTerror), PlayerLock.All);

            // Asleep: only the wind, a long moment of it.
            yield return new WaitForSeconds(3f);
            // Something on the stairs, slow and heavy. Then the noise that wakes the player.
            if (scares != null && player != null)
            {
                scares.SoundAt(ScareSound.HeavyStep, player.transform.position + player.transform.right * 4f, 0.7f, 25f);
                yield return new WaitForSeconds(1.6f);
                scares.SoundAt(ScareSound.CreatureScream, player.transform.position - player.transform.forward * 3f + Vector3.up * 1.5f, 1f, 40f);
                if (scares.Audio != null)
                {
                    scares.Audio.Stinger(StingerKind.Big, 1f);
                    scares.Audio.Heart = 1f;
                }
                scares.Cam.Shake(0.35f, 0.4f);
                scares.Cam.Dread = 0.8f;
            }

            // Alternate between the two (first night alone: it is over the bed).
            bool inFront = nights++ % 2 == 0 || monster == null || player == null;
            if (inFront && monster != null && player != null)
            {
                // Eyes open on it, standing at the foot of the bed, face down at the player.
                Vector3 fwd = player.transform.forward;
                fwd.y = 0f;
                fwd.Normalize();
                Vector3 at = player.transform.position + fwd * 1.5f;
                at.y = player.transform.position.y - 0.95f;
                // In clear view, not half inside the wall the bed stands against.
                Vector3 eyes = Camera.main != null ? Camera.main.transform.position : player.transform.position + Vector3.up * 0.7f;
                if (StoryDay.FindStandingSpot(eyes, at.y, fwd, 1.6f, 0.9f, out Vector3 clear))
                {
                    at = clear;
                    fwd = player.transform.position - at;
                    fwd.y = 0f;
                    fwd = -fwd.normalized;
                }
                monster.transform.SetPositionAndRotation(at, Quaternion.LookRotation(-fwd));
                monster.gameObject.SetActive(true);
                if (Game.Fader != null) yield return Game.Fader.FadeIn(0.35f);
                if (Game.Dialogue != null) Game.Dialogue.ThinkNow("sleep.woke.front");
                yield return new WaitForSeconds(0.9f);
                yield return monster.Catch();
                if (Game.Flow != null) Game.Flow.EndGame(EndingType.Death, "deaths.sleep.woke");
                while (true) yield return null;
            }

            // Eyes open on an empty room. Then down the corridor: it is there, and it runs.
            if (Game.Fader != null) yield return Game.Fader.FadeIn(0.5f);
            if (player != null) player.RemoveLock(typeof(NightTerror));
            if (Game.Dialogue != null) yield return Game.Dialogue.Think("sleep.woke.hunt");
            ActiveTask flee = Game.Tasks != null
                ? Game.Tasks.StartTask(new TaskDefinition { id = "flee", title = "Kaç!", completion = TaskCompletion.Manual, targetId = "none", requiredCount = 1, timeCostMinutes = 0f })
                : null;
            if (monster != null && player != null)
            {
                Vector3 from = EchoStalker.UnseenPointNear(player.transform.position, 6f, 11f, -player.transform.forward);
                monster.BeginHunt(from);
                for (float t = 0f; t < 120f && !monster.HasReached; t += Time.deltaTime) yield return null;
            }
            if (flee != null && Game.Tasks != null) Game.Tasks.CancelTask("flee");
            if (monster != null) yield return monster.Catch();
            if (Game.Flow != null) Game.Flow.EndGame(EndingType.Death, "deaths.sleep.hunted");
            while (true) yield return null;
        }
    }
}
