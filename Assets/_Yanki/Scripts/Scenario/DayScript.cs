using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Yanki.Core;
using Yanki.Dialogue;
using Yanki.Tasks;

namespace Yanki.Scenario
{
    /// <summary>
    /// Base class for one day of the story. Write the day as a coroutine using the helpers;
    /// yield nested IEnumerators freely, the director steps them.
    /// </summary>
    public abstract class DayScript
    {
        protected DayScenarioDirector Director { get; private set; }

        public abstract int Day { get; }

        protected WorldState World => Game.World;

        /// <summary>The scare stage (may be missing in test scenes: every use is null-safe).</summary>
        protected global::Yanki.Scenario.Scares.ScareDirector Scares => global::Yanki.Scenario.Scares.ScareDirector.Instance;

        /// <summary>True when the player is out in the yard or forest (outside the tower's footprint).</summary>
        protected static bool PlayerOutdoors(float minDistanceFromTower = 0f)
        {
            if (Game.Player == null) return false;
            Vector3 p = Game.Player.transform.position;
            bool inside = p.x > -8.4f && p.x < 8.4f && p.z > -6.4f && p.z < 11.9f;
            return !inside && p.y < 2.0f && new Vector2(p.x, p.z).magnitude >= minDistanceFromTower;
        }

        internal void Bind(DayScenarioDirector director) => Director = director;

        public abstract IEnumerator Run();

        /// <summary>Starts a task from the library and waits until it is completed or cancelled.</summary>
        /// <summary>Lets a running side event finish before the day hands out its next task.</summary>
        protected virtual IEnumerator BeforeTask() { yield break; }

        protected IEnumerator DoTask(string taskId)
        {
            if (Game.Tasks == null) yield break;
            yield return BeforeTask();
            ActiveTask task = Game.Tasks.StartTask(taskId);
            while (task != null && !task.IsFinished) yield return null;
        }

        /// <summary>Starts several tasks at once and waits until all of them are done, in any order.</summary>
        protected IEnumerator DoTasks(params string[] taskIds)
        {
            if (Game.Tasks == null) yield break;
            yield return BeforeTask();
            var tasks = new List<ActiveTask>();
            foreach (string id in taskIds)
            {
                ActiveTask task = Game.Tasks.StartTask(id);
                if (task != null) tasks.Add(task);
            }

            while (tasks.Exists(t => !t.IsFinished)) yield return null;
        }

        protected IEnumerator DoTemp(string id, string title, TaskCompletion completion, string targetId,
                                     int count = 1, float minutes = 5f, bool outdoors = false)
        {
            if (Game.Tasks == null) yield break;
            ActiveTask task = Game.Tasks.StartTask(new TaskDefinition
            {
                id = id, title = title, completion = completion, targetId = targetId,
                requiredCount = count, timeCostMinutes = minutes, outdoors = outdoors
            });
            while (task != null && !task.IsFinished) yield return null;
        }

        /// <summary>Runs a coroutine, then a callback (for scenes started alongside a task).</summary>
        protected static IEnumerator RunThen(IEnumerator routine, System.Action done)
        {
            yield return routine;
            done?.Invoke();
        }

        protected IEnumerator Wait(float seconds)
        {
            yield return new WaitForSeconds(seconds);
        }

        // ---- Dialogue helpers ----

        protected IEnumerator Say(string speakerId, string key, DialogueTier tier = DialogueTier.Trust, bool isEcho = false, string otherName = null)
        {
            if (Game.Dialogue == null) yield break;
            yield return Game.Dialogue.Say(speakerId, key, DialogueMode.Face, tier, isEcho, otherName);
        }

        protected IEnumerator Radio(string speakerId, string key, DialogueTier tier = DialogueTier.Trust, bool isEcho = false)
        {
            if (Game.Dialogue == null) yield break;
            yield return Game.Dialogue.Say(speakerId, key, DialogueMode.Radio, tier, isEcho);
            // Someone was on the radio today (the technician's window waits for this).
            if (World != null) World.SetFlag("radiocontact:" + World.day);
        }

        protected IEnumerator Think(string key)
        {
            if (Game.Dialogue == null) yield break;
            yield return Game.Dialogue.Think(key);
        }

        protected IEnumerator Choose(ChoiceResult result, string prompt, params string[] options)
        {
            if (Game.Dialogue == null)
            {
                // No UI: take the first option so the day can continue.
                result.Index = 0;
                yield break;
            }

            yield return Game.Dialogue.Choose(result, prompt, options);
        }

        /// <summary>Waits until the player interacts with a TaskTarget with this id (without needing a task).</summary>
        protected IEnumerator WaitForInteraction(string targetId)
        {
            bool done = false;
            void Handler(string id)
            {
                if (id == targetId) done = true;
            }

            TaskTarget.Interacted += Handler;
            try
            {
                while (!done) yield return null;
            }
            finally
            {
                TaskTarget.Interacted -= Handler;
            }
        }
    }
}
