using System.Collections.Generic;
using UnityEngine;

namespace Yanki.Tasks
{
    /// <summary>
    /// Marks where the task pointer should lead for a target id that has no TaskTarget or TaskZone
    /// of its own: the entrance door for "entrance", the lookout binoculars for "deer".
    /// </summary>
    public class TaskBeacon : MonoBehaviour
    {
        [SerializeField] private string targetId;

        private static readonly List<TaskBeacon> all = new List<TaskBeacon>();

        public static IReadOnlyList<TaskBeacon> All => all;

        public string TargetId => targetId;

        private void OnEnable() { if (!all.Contains(this)) all.Add(this); }

        private void OnDisable() => all.Remove(this);

#if UNITY_EDITOR
        public void Configure(string id) => targetId = id;
#endif
    }
}
