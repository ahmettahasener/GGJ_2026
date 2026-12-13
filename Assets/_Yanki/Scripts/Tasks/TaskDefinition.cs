using System;
using UnityEngine;

namespace Yanki.Tasks
{
    public enum TaskCompletion
    {
        Interact,   // Interact with a TaskTarget whose id == targetId
        EnterZone,  // Walk into TaskZones whose id == targetId (requiredCount distinct zones)
        Collect,    // Pick up requiredCount items reporting targetId
        Manual      // Completed by script (dialogue end, event...)
    }

    [Serializable]
    public class TaskDefinition
    {
        public string id;
        [Tooltip("Shown on the HUD (Turkish).")]
        public string title;
        public TaskCompletion completion = TaskCompletion.Interact;
        public string targetId;
        [Min(1)] public int requiredCount = 1;
        [Tooltip("In-game minutes that pass when this task is completed.")]
        [Min(0)] public float timeCostMinutes = 15f;
        [Tooltip("Ask 'who do you take with you?' before this chore.")]
        public bool asksCompanion;
        [Tooltip("The task takes the player outside: the entrance door unlocks while it is active.")]
        public bool outdoors;
        [Tooltip("Shown under the title when the player has been stuck on this task for a while (Turkish).")]
        [TextArea] public string hint;
    }
}
