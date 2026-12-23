using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Yanki.Core;
using Yanki.Dialogue;
using Yanki.World;

namespace Yanki.Scenario
{
    /// <summary>
    /// Guards that keep the story honest about where people are. Nobody is offered as company
    /// while they are missing, lying dead or busy in another scene; nobody answers "I'll come"
    /// from the other end of the tower; nobody is moved or hidden while the player can see them.
    /// </summary>
    public abstract partial class StoryDay
    {
        private const string MissingPrefix = "missing:";

        /// <summary>Someone is unaccounted for (a search is on): not to be offered for anything else.</summary>
        protected void MarkMissing(string id)
        {
            World.SetFlag(MissingPrefix + id);
            World.SetFlag("event:missing:" + id + ":" + World.day);
        }

        protected void ClearMissing(string id)
        {
            World.ClearFlag(MissingPrefix + id);
            World.ClearFlag(NoticedMissingPrefix + id);
            World.ClearFlag(AbortMissingPrefix + id);
        }

        /// <summary>The player has seen that someone is gone (a search is now on).</summary>
        protected void NoticeMissing(string id) => World.SetFlag(NoticedMissingPrefix + id);

        /// <summary>The story needs everyone back before the player ever noticed: give the hiding place up.</summary>
        protected bool MissingCalledOff(string id) => World.HasFlag(AbortMissingPrefix + id);

        protected bool IsMissing(string id) => World.HasFlag(MissingPrefix + id);

        protected bool AnyoneMissing => World.flags.Any(f => f.StartsWith(MissingPrefix) && Residents.Contains(f.Substring(MissingPrefix.Length)));

        /// <summary>
        /// A resident who can be asked to do something right now: in the tower, in the scene,
        /// not missing, not taken up by another scene, not a body.
        /// </summary>
        protected bool Available(string id)
        {
            NpcRecord record = World.Get(id);
            if (record == null || record.status != NpcStatus.InTower || IsMissing(id)) return false;
            GameObject body = Cast != null ? Cast.Body(id) : null;
            if (body == null) return false;
            if (!body.activeInHierarchy) return true; // placed in the guest room when needed
            var brain = body.GetComponent<ResidentBrain>();
            if (brain != null && (!brain.enabled || brain.Scripted || brain.IsFollowing)) return false;
            var corpse = body.GetComponent<CorpsePose>();
            return corpse == null || !corpse.IsApplied;
        }

        protected List<string> AvailableResidents => Residents.Where(Available).ToList();

        /// <summary>
        /// Before something new is asked of the residents while one of them is still missing:
        /// the search comes first. Waits (the inner voice says why) until it is over or a while
        /// has passed.
        /// </summary>
        protected IEnumerator FinishSearchFirst(float giveUp = 150f)
        {
            if (!AnyoneMissing) yield break;
            string who = World.flags.Where(f => f.StartsWith(MissingPrefix)).Select(f => f.Substring(MissingPrefix.Length)).FirstOrDefault();
            if (!World.HasFlag(NoticedMissingPrefix + who))
            {
                // The player never found out they were gone: no search to finish. They are quietly
                // back with the others (the hiding place is given up), and the day goes on.
                World.SetFlag(AbortMissingPrefix + who);
                for (float t = 0f; t < 20f && AnyoneMissing; t += Time.deltaTime) yield return null;
                yield break;
            }
            yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, "Önce " + NameAcc(who) + " bulmalıyım. Gerisi bekleyebilir.");
            for (float t = 0f; t < giveUp && AnyoneMissing; t += Time.deltaTime) yield return null;
            if (!AnyoneMissing) yield break;
            // Not found in time: they turn up on their own, and only then does the day go on.
            World.SetFlag(AbortMissingPrefix + who);
            for (float t = 0f; t < 30f && AnyoneMissing; t += Time.deltaTime) yield return null;
        }

        private const string NoticedMissingPrefix = "noticed:missing:";
        private const string AbortMissingPrefix = "missing.abort:";

        /// <summary>
        /// The chosen companion comes over to the player before saying anything: on foot through
        /// the tower, and only if that takes too long, moved closer where nobody sees it.
        /// </summary>
        protected IEnumerator BringToPlayer(string id, float near = 2.6f, float giveUp = 25f)
        {
            if (Cast == null || Game.Player == null) yield break;
            GameObject body = Cast.Body(id);
            if (body == null) yield break;
            if (!body.activeSelf) Cast.ShowInGuestRoom(id);
            var brain = body.GetComponent<ResidentBrain>();
            if (brain == null) yield break;
            System.Func<float> distance = () => Vector3.Distance(body.transform.position, Game.Player.transform.position - Vector3.up * 0.95f);
            if (distance() <= near) yield break;
            brain.Scripted = true;
            float t = 0f;
            while (t < giveUp && distance() > near)
            {
                Vector3 goal = Game.Player.transform.position;
                yield return brain.Go(goal, 1.6f, near * 0.7f, 3f);
                t += 3f;
            }
            if (distance() > near)
            {
                // Still far (stuck behind a door, another floor): closer, unseen.
                Vector3 behind = Game.Player.transform.position - Camera.main.transform.forward * 2.2f;
                if (UnityEngine.AI.NavMesh.SamplePosition(behind, out UnityEngine.AI.NavMeshHit hit, 2f, UnityEngine.AI.NavMesh.AllAreas))
                    yield return MoveWhenUnseen(id, hit.position, Quaternion.LookRotation(Flat(Game.Player.transform.position - hit.position)), 20f);
            }
            Vector3 to = Game.Player.transform.position - body.transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f) body.transform.rotation = Quaternion.LookRotation(to);
            brain.Scripted = false;
        }

        /// <summary>
        /// Moves (or hides) a person the moment neither they nor the place they go can be seen:
        /// nobody blinks out of an armchair in front of the player. Result: false if it gave up.
        /// </summary>
        protected IEnumerator MoveWhenUnseen(string id, Vector3 position, Quaternion rotation, float giveUp, Ref<bool> moved = null, bool seated = false)
        {
            if (moved != null) moved.Value = false;
            if (Cast == null) yield break;
            GameObject body = Cast.Body(id);
            if (body == null) yield break;
            float clear = 0f;
            for (float t = 0f; t < giveUp; t += Time.deltaTime)
            {
                bool seen = Scares != null && (Scares.BodyInView(body) || Scares.InView(position + Vector3.up * 1.5f) || Scares.InView(position + Vector3.up * 0.3f));
                clear = seen ? 0f : clear + Time.deltaTime;
                if (clear > 0.25f) break;
                yield return null;
            }
            if (clear <= 0.25f) yield break;
            var brain = body.GetComponent<ResidentBrain>();
            var anchor = new GameObject("UnseenSpot").transform;
            anchor.SetPositionAndRotation(position, rotation);
            if (brain != null)
            {
                brain.Scripted = true;
                brain.Warp(anchor, seated);
            }
            else body.transform.SetPositionAndRotation(position, rotation);
            body.SetActive(true);
            Object.Destroy(anchor.gameObject);
            if (moved != null) moved.Value = true;
        }

        /// <summary>Hides a person once nobody can see them (or after giving up waiting, still unseen only).</summary>
        protected IEnumerator HideWhenUnseen(string id, float giveUp = 60f)
        {
            if (Cast == null) yield break;
            GameObject body = Cast.Body(id);
            if (body == null || !body.activeSelf) yield break;
            float clear = 0f;
            for (float t = 0f; t < giveUp && clear < 0.25f; t += Time.deltaTime)
            {
                clear = Scares != null && Scares.BodyInView(body) ? 0f : clear + Time.deltaTime;
                yield return null;
            }
            if (clear >= 0.25f) Cast.Hide(id);
        }
    }
}
