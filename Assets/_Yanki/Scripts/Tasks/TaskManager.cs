using System;
using System.Collections.Generic;
using UnityEngine;
using Yanki.Core;

namespace Yanki.Tasks
{
    /// <summary>
    /// Holds the player's current objectives. Completing a task advances the clock by its time cost.
    /// Unknown ids never throw: a manual placeholder task is created and a warning is logged.
    /// </summary>
    public class TaskManager : MonoBehaviour
    {
        [SerializeField] private TaskLibrary library;

        private readonly List<ActiveTask> active = new List<ActiveTask>();

        public IReadOnlyList<ActiveTask> Active => active;
        public int ActiveCount => active.Count;

        public event Action<ActiveTask> TaskStarted;
        public event Action<ActiveTask> TaskProgressed;
        public event Action<ActiveTask> TaskCompleted;
        public event Action<ActiveTask> TaskCancelled;

        private void Awake()
        {
            Game.Register(this);
        }

        public ActiveTask StartTask(string id)
        {
            if (library == null || !library.TryGet(id, out TaskDefinition definition))
            {
                Debug.LogWarning($"[Tasks] Task '{id}' is not in the library; using a manual placeholder.", this);
                definition = new TaskDefinition { id = id, title = id, completion = TaskCompletion.Manual, timeCostMinutes = 0f };
            }

            return StartTask(definition);
        }

        public ActiveTask StartTask(TaskDefinition definition)
        {
            ActiveTask existing = Find(definition.id);
            if (existing != null) return existing;

            var task = new ActiveTask(definition);
            active.Add(task);
            TaskStarted?.Invoke(task);
            return task;
        }

        public bool IsActive(string taskId) => Find(taskId) != null;

        /// <summary>True while any active task sends the player outside.</summary>
        public bool HasOutdoorTask => active.Exists(t => t.Definition.outdoors);

        /// <summary>True if any active task is waiting on this target (used to show prompts only when relevant).</summary>
        public bool HasTaskForTarget(string targetId)
        {
            return active.Exists(t => t.Definition.targetId == targetId && t.Definition.completion != TaskCompletion.Manual);
        }

        public ActiveTask FindByTarget(string targetId) => active.Find(t => t.Definition.targetId == targetId);

        public void Report(TaskCompletion completion, string targetId, int amount = 1)
        {
            // Copy: completing a task mutates the list.
            foreach (ActiveTask task in active.ToArray())
            {
                if (task.Definition.completion != completion || task.Definition.targetId != targetId) continue;

                task.Progress = Mathf.Min(task.Progress + amount, task.Definition.requiredCount);
                task.LastProgressTime = Time.time;
                TaskProgressed?.Invoke(task);
                if (task.Progress >= task.Definition.requiredCount) Complete(task);
            }
        }

        public void CompleteTask(string taskId)
        {
            ActiveTask task = Find(taskId);
            if (task != null) Complete(task);
        }

        public void CancelTask(string taskId)
        {
            ActiveTask task = Find(taskId);
            if (task == null) return;
            task.IsCancelled = true;
            active.Remove(task);
            TaskCancelled?.Invoke(task);
        }

        public void CancelAll()
        {
            foreach (ActiveTask task in active.ToArray()) CancelTask(task.Definition.id);
        }

        private void Complete(ActiveTask task)
        {
            if (task.IsFinished) return;
            task.IsCompleted = true;
            active.Remove(task);

            if (Game.Clock != null && task.Definition.timeCostMinutes > 0f)
            {
                Game.Clock.AdvanceTime(task.Definition.timeCostMinutes);
            }

            TaskCompleted?.Invoke(task);
        }

        private ActiveTask Find(string taskId) => active.Find(t => t.Definition.id == taskId);
    }
}
