using System;
using UnityEngine;
using UnityEngine.Events;
using Yanki.Core;
using Yanki.Player;

namespace Yanki.Tasks
{
    /// <summary>
    /// Something in the world a task can point at (generator, fuse box, radio, bed, notes...).
    /// Interacting reports to the TaskManager; by default the prompt only shows while a task needs it.
    /// </summary>
    public class TaskTarget : MonoBehaviour, IInteractable
    {
        [SerializeField] private string targetId;
        [SerializeField] private string prompt = "İncele";
        [SerializeField] private bool onlyWhenTaskActive = true;
        [Tooltip("Optional inner-voice key (operator_thoughts.json) said when this is used for a task.")]
        [SerializeField] private string remarkKey;
        [SerializeField] private UnityEvent onInteracted;

        /// <summary>Raised for every interaction, with the target id (scenario scripts listen to this).</summary>
        public static event Action<string> Interacted;

        public string TargetId => targetId;

        private static readonly System.Collections.Generic.List<TaskTarget> all = new System.Collections.Generic.List<TaskTarget>();

        /// <summary>Every enabled target (the task pointer searches these).</summary>
        public static System.Collections.Generic.IReadOnlyList<TaskTarget> All => all;

        private bool hasMechanism;

        private void Awake()
        {
            foreach (MonoBehaviour behaviour in GetComponents<MonoBehaviour>())
                if (behaviour is IInteractable && !(behaviour is TaskTarget)) hasMechanism = true;
        }

        private void OnEnable() { if (!all.Contains(this)) all.Add(this); }

        private void OnDisable() => all.Remove(this);

        public string Prompt => prompt;

        // A hand-done chore on the same object (World.Mechanism) takes the interaction; this stays
        // as the task pointer's target.
        public bool CanInteract => !hasMechanism && !usedOnce && (!onlyWhenTaskActive || (Game.Tasks != null && Game.Tasks.HasTaskForTarget(targetId)));

        public void Interact()
        {
            bool wanted = Game.Tasks != null && Game.Tasks.HasTaskForTarget(targetId);
            if (Game.Tasks != null) Game.Tasks.Report(TaskCompletion.Interact, targetId);
            onInteracted?.Invoke();
            Interacted?.Invoke(targetId);

            if (wanted && !string.IsNullOrEmpty(remarkKey) && Game.Dialogue != null)
            {
                Game.Dialogue.ThinkNow(remarkKey);
            }

            // One-off clues: used once, then they stop asking for attention.
            if (wanted && onlyWhenTaskActive && !string.IsNullOrEmpty(remarkKey)) usedOnce = true;
        }

        private bool usedOnce;

        /// <summary>Lets other interactables (doors, binoculars) raise the same event.</summary>
        public static void RaiseInteracted(string id) => Interacted?.Invoke(id);

#if UNITY_EDITOR
        public void Configure(string id, string promptText, bool onlyWhenActive, string remark = null)
        {
            targetId = id;
            prompt = promptText;
            onlyWhenTaskActive = onlyWhenActive;
            remarkKey = remark;
        }
#endif
    }
}
