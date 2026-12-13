using System.Collections.Generic;
using UnityEngine;

namespace Yanki.Tasks
{
    [CreateAssetMenu(menuName = "Yanki/Task Library", fileName = "TaskLibrary")]
    public class TaskLibrary : ScriptableObject
    {
        [SerializeField] private List<TaskDefinition> tasks = new List<TaskDefinition>();

        public IReadOnlyList<TaskDefinition> Tasks => tasks;

        public bool TryGet(string id, out TaskDefinition definition)
        {
            definition = tasks.Find(t => t.id == id);
            return definition != null;
        }

#if UNITY_EDITOR
        /// <summary>Editor helper used by setup tools: add or replace a definition by id.</summary>
        public void Upsert(TaskDefinition definition)
        {
            int index = tasks.FindIndex(t => t.id == definition.id);
            if (index >= 0) tasks[index] = definition;
            else tasks.Add(definition);
        }
#endif
    }
}
