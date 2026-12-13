using System.Text;
using TMPro;
using UnityEngine;
using Yanki.Core;
using Yanki.Tasks;

namespace Yanki.UI
{
    /// <summary>Top-left objective list. Rebuilt whenever a task starts, progresses or ends.</summary>
    public class TaskHud : MonoBehaviour
    {
        [SerializeField] private TMP_Text list;
        [SerializeField] private string header = "GÖREVLER";
        [Tooltip("Seconds without progress before a task shows its hint line.")]
        [SerializeField] private float hintDelay = 180f;

        private TaskManager tasks;

        private void Start()
        {
            tasks = Game.Tasks;
            if (tasks == null)
            {
                Debug.LogWarning("[TaskHud] No TaskManager in scene.", this);
                return;
            }

            tasks.TaskStarted += HandleChange;
            tasks.TaskProgressed += HandleChange;
            tasks.TaskCompleted += HandleChange;
            tasks.TaskCancelled += HandleChange;
            Rebuild();
        }

        private void OnDestroy()
        {
            if (tasks == null) return;
            tasks.TaskStarted -= HandleChange;
            tasks.TaskProgressed -= HandleChange;
            tasks.TaskCompleted -= HandleChange;
            tasks.TaskCancelled -= HandleChange;
        }

        private void HandleChange(ActiveTask _) => Rebuild();

        private int overdueCount;

        private void Update()
        {
            if (tasks == null) return;
            int overdue = 0;
            foreach (ActiveTask task in tasks.Active)
                if (IsOverdue(task)) overdue++;
            if (overdue != overdueCount) { overdueCount = overdue; Rebuild(); }
        }

        private bool IsOverdue(ActiveTask task) =>
            !string.IsNullOrEmpty(task.Definition.hint) && Time.time - task.LastProgressTime >= hintDelay;

        private void Rebuild()
        {
            if (list == null) return;
            if (tasks == null || tasks.ActiveCount == 0)
            {
                list.text = string.Empty;
                return;
            }

            var builder = new StringBuilder();
            builder.Append("<size=70%><alpha=#99>").Append(header).Append("</size><alpha=#FF>\n");
            foreach (ActiveTask task in tasks.Active)
            {
                builder.Append("- ").Append(task.HudText).Append('\n');
                if (IsOverdue(task))
                    builder.Append("<size=72%><color=#C9D3DB><i>   ").Append(task.Definition.hint).Append("</i></color></size>\n");
            }
            list.text = builder.ToString();
        }
    }
}
