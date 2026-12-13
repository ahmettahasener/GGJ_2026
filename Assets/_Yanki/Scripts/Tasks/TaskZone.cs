using UnityEngine;
using Yanki.Core;

namespace Yanki.Tasks
{
    /// <summary>
    /// Trigger volume that reports EnterZone progress once per task run.
    /// Several zones can share one id (e.g. "room_inspect" in every room, requiredCount = 3).
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class TaskZone : MonoBehaviour
    {
        [SerializeField] private string zoneId;

        private ActiveTask countedFor;

        public string ZoneId => zoneId;

        private static readonly System.Collections.Generic.List<TaskZone> all = new System.Collections.Generic.List<TaskZone>();

        /// <summary>Every enabled zone (the task pointer searches these).</summary>
        public static System.Collections.Generic.IReadOnlyList<TaskZone> All => all;

        /// <summary>True once this zone has counted for the given task run.</summary>
        public bool HasCounted(ActiveTask task) => task != null && countedFor == task;

        private void OnEnable() { if (!all.Contains(this)) all.Add(this); }

        private void OnDisable() => all.Remove(this);

        private void Reset()
        {
            GetComponent<Collider>().isTrigger = true;
        }

        // Stay (not Enter) so a zone the player is already standing in counts as soon as a task needs it.
        private void OnTriggerStay(Collider other)
        {
            if (!other.CompareTag("Player") || Game.Tasks == null) return;

            ActiveTask task = Game.Tasks.FindByTarget(zoneId);
            if (task == null || task == countedFor) return;

            countedFor = task;
            Game.Tasks.Report(TaskCompletion.EnterZone, zoneId);
        }
    }
}
