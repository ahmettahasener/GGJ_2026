using UnityEngine;
using Yanki.Core;
using Yanki.Player;
using Yanki.Tasks;

namespace Yanki.World
{
    /// <summary>
    /// An object the player can pick up and turn over in front of the camera (notes, photos,
    /// personal effects). The object itself moves; the InspectionViewer brings it back after.
    /// Optionally reports a task target (reading the operator's notes completes "read_notes").
    /// </summary>
    public class InspectableItem : MonoBehaviour, IInteractable
    {
        [SerializeField] private string title = "Eşya";
        [SerializeField, TextArea(2, 6)] private string description;
        [Tooltip("Full text of a note or the caption of a photo, shown beside the object while inspecting.")]
        [SerializeField, TextArea(4, 16)] private string transcript;
        [Tooltip("Rotation (relative to the camera) the item first faces the player with.")]
        [SerializeField] private Vector3 presentEuler = new Vector3(-60f, 180f, 0f);
        [SerializeField] private float viewDistance = 0.45f;
        [SerializeField] private string taskTargetId;
        [Tooltip("Inner-voice key (operator_thoughts.json) said the first time this is inspected.")]
        [SerializeField] private string remarkKey;

        private bool seen;

        public string Title => title;
        public string Description => description;
        public string Transcript => transcript;
        public Quaternion PresentRotation => Quaternion.Euler(presentEuler);
        public float ViewDistance => viewDistance;

        public string Prompt => "İncele";

        public bool CanInteract => InspectionViewer.Instance != null && !InspectionViewer.Instance.IsInspecting;

        public void Interact()
        {
            if (InspectionViewer.Instance == null) return;
            InspectionViewer.Instance.Inspect(this);
        }

        /// <summary>Called by the viewer when the player puts the item down.</summary>
        public void OnInspected()
        {
            if (!string.IsNullOrEmpty(taskTargetId))
            {
                if (Game.Tasks != null) Game.Tasks.Report(TaskCompletion.Interact, taskTargetId);
                TaskTarget.RaiseInteracted(taskTargetId);
            }
            if (!seen && !string.IsNullOrEmpty(remarkKey) && Game.Dialogue != null) Game.Dialogue.ThinkNow(remarkKey);
            seen = true;
        }

#if UNITY_EDITOR
        public void Configure(string itemTitle, string itemDescription, string itemTranscript, Vector3 present,
                              float distance, string targetId = null, string remark = null)
        {
            title = itemTitle;
            description = itemDescription;
            transcript = itemTranscript;
            presentEuler = present;
            viewDistance = distance;
            taskTargetId = targetId;
            remarkKey = remark;
        }
#endif
    }
}
