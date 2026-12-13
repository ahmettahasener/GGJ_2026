namespace Yanki.Tasks
{
    public class ActiveTask
    {
        public ActiveTask(TaskDefinition definition)
        {
            Definition = definition;
        }

        public TaskDefinition Definition { get; }

        /// <summary>Time.time of the start or the last progress: the hint clock.</summary>
        public float LastProgressTime { get; internal set; } = UnityEngine.Time.time;
        public int Progress { get; internal set; }
        public bool IsCompleted { get; internal set; }
        public bool IsCancelled { get; internal set; }

        public bool IsFinished => IsCompleted || IsCancelled;

        public string HudText
        {
            get
            {
                if (Definition.requiredCount <= 1) return Definition.title;
                return $"{Definition.title} ({Progress}/{Definition.requiredCount})";
            }
        }
    }
}
