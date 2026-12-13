using TMPro;
using UnityEngine;
using Yanki.Core;
using Yanki.Tasks;

namespace Yanki.UI
{
    /// <summary>
    /// Help for a stuck player: once a task has gone <see cref="delaySeconds"/> without progress,
    /// a small marker shows where its nearest unfinished target is (on screen, or an arrow at the
    /// screen edge) with the distance. Hidden again as soon as the task moves on.
    /// </summary>
    public class TaskPointer : MonoBehaviour
    {
        [SerializeField] private RectTransform marker;
        [SerializeField] private RectTransform arrow;
        [SerializeField] private TMP_Text distanceLabel;
        [SerializeField] private CanvasGroup group;
        [SerializeField] private float delaySeconds = 180f;
        [SerializeField] private float edgeMargin = 60f;

        public float DelaySeconds => delaySeconds;

        private void LateUpdate()
        {
            Vector3? target = FindTarget(out ActiveTask _);
            Camera cam = Camera.main;
            bool show = target.HasValue && cam != null;
            if (group != null) group.alpha = Mathf.MoveTowards(group.alpha, show ? 1f : 0f, Time.unscaledDeltaTime * 2f);
            if (!show) return;

            var canvasRect = (RectTransform)marker.parent;
            Vector3 viewport = cam.WorldToViewportPoint(target.Value);
            bool behind = viewport.z < 0f;
            if (behind) viewport = new Vector3(1f - viewport.x, 1f - viewport.y, 0f);
            bool onScreen = !behind && viewport.x > 0f && viewport.x < 1f && viewport.y > 0f && viewport.y < 1f;

            Vector2 size = canvasRect.rect.size;
            Vector2 pos = new Vector2((viewport.x - 0.5f) * size.x, (viewport.y - 0.5f) * size.y);
            if (!onScreen)
            {
                // Push to the screen edge along the direction from the centre.
                Vector2 half = size * 0.5f - Vector2.one * edgeMargin;
                Vector2 dir = pos.sqrMagnitude < 1f ? Vector2.down : pos.normalized;
                float scale = Mathf.Min(Mathf.Abs(half.x / (dir.x + 1e-4f)), Mathf.Abs(half.y / (dir.y + 1e-4f)));
                pos = dir * scale;
                if (arrow != null)
                {
                    arrow.gameObject.SetActive(true);
                    arrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
                }
            }
            else if (arrow != null) arrow.gameObject.SetActive(false);

            marker.anchoredPosition = pos;
            if (distanceLabel != null)
            {
                float metres = Vector3.Distance(cam.transform.position, target.Value);
                float dy = target.Value.y - cam.transform.position.y;
                string floor = dy < -2.2f ? "  ▼" : dy > 2.2f ? "  ▲" : "";
                distanceLabel.text = Mathf.RoundToInt(metres) + " m" + floor;
            }
        }

        /// <summary>The nearest unfinished target of the longest-stuck overdue task, if any.</summary>
        public Vector3? FindTarget(out ActiveTask task)
        {
            task = null;
            if (Game.Tasks == null || Game.Player == null) return null;
            float oldest = float.MaxValue;
            foreach (ActiveTask t in Game.Tasks.Active)
            {
                if (t.Definition.completion == TaskCompletion.Manual) continue;
                if (Time.time - t.LastProgressTime < delaySeconds) continue;
                if (t.LastProgressTime < oldest) { oldest = t.LastProgressTime; task = t; }
            }
            if (task == null) return null;

            string id = task.Definition.targetId;
            Vector3 from = Game.Player.transform.position;
            Vector3? best = null;
            float bestDistance = float.MaxValue;
            void Consider(Vector3 p)
            {
                float d = (p - from).sqrMagnitude;
                if (d < bestDistance) { bestDistance = d; best = p; }
            }

            foreach (TaskBeacon beacon in TaskBeacon.All)
                if (beacon.TargetId == id) Consider(beacon.transform.position);
            if (best == null)
            {
                foreach (TaskTarget target in TaskTarget.All)
                    if (target.TargetId == id && target.CanInteract) Consider(Centre(target.gameObject));
                foreach (TaskZone zone in TaskZone.All)
                    if (zone.ZoneId == id && !zone.HasCounted(task)) Consider(Centre(zone.gameObject));
            }
            return best;
        }

        private static Vector3 Centre(GameObject go)
        {
            var c = go.GetComponent<Collider>();
            return c != null ? c.bounds.center : go.transform.position;
        }

#if UNITY_EDITOR
        public void Configure(RectTransform markerRect, RectTransform arrowRect, TMP_Text label, CanvasGroup canvasGroup)
        {
            marker = markerRect;
            arrow = arrowRect;
            distanceLabel = label;
            group = canvasGroup;
        }
#endif
    }
}
