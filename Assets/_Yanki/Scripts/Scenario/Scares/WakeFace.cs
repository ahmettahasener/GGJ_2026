using System.Collections;
using UnityEngine;
using Yanki.Core;
using Yanki.World;

namespace Yanki.Scenario.Scares
{
    /// <summary>
    /// Sleeping with the radio-room door left open: some mornings the eyes open on one of the guests
    /// bent over the bed, face a hand's width from the player's, staring. A sting, black, and when
    /// the light comes back they are where they always are. At most twice in a run; a single open
    /// night may bring it, two in a row always do (if it has not happened twice already).
    /// </summary>
    public static class WakeFace
    {
        private const int MaxTimes = 2;
        private const string OpenNightFlag = "wakeface.openNight:";
        private const string CountFlag = "wakeface.count:";

        /// <summary>True on the morning right after it happened (the wake-up thought changes).</summary>
        public static bool JustHappened { get; private set; }

        /// <summary>Called as the player lies down: remembers whether the radio-room door was left open.</summary>
        public static void NoteNight(WorldState world)
        {
            Door door = Door.Find("radio");
            if (world != null && door != null && door.OpenAmount > 0.2f) world.SetFlag(OpenNightFlag + world.day);
        }

        private static int Count(WorldState world)
        {
            int n = 0;
            for (int i = 1; i <= MaxTimes; i++) if (world.HasFlag(CountFlag + i)) n = i;
            return n;
        }

        /// <summary>Should this morning (world.day is already the new day) open on a face?</summary>
        public static bool Due(WorldState world)
        {
            JustHappened = false;
            if (world == null || world.day < 3 || Count(world) >= MaxTimes) return false;
            int night = world.day - 1;
            if (!world.HasFlag(OpenNightFlag + night)) return false;
            if (world.HasFlag(OpenNightFlag + (night - 1))) return true;
            return Dialogue.DialogueText.StableHash("wakeface" + night) % 2u == 0u;
        }

        /// <summary>
        /// Instead of the plain fade-in: the face is there as the light comes up. Leaves the screen
        /// black at the end; the caller fades in as usual.
        /// </summary>
        public static IEnumerator Play(WorldState world)
        {
            ResidentBrain who = Pick(world);
            Camera cam = Camera.main;
            if (who == null || cam == null)
            {
                yield break;
            }

            Transform body = who.transform;
            Vector3 oldPos = body.position;
            Quaternion oldRot = body.rotation;
            bool wasSitting = who.IsSitting;
            var agent = who.GetComponent<UnityEngine.AI.NavMeshAgent>();
            bool agentWas = agent != null && agent.enabled;
            who.Scripted = true;
            // Out of the chair first (the seated pose and its seat fitting would put the head
            // anywhere but over the bed), and given the time to come up to standing in the dark.
            who.ForceStand();
            if (agent != null) agent.enabled = false;
            Animator animator = who.GetComponent<Animator>();
            for (float t = 0f; t < 0.8f; t += Time.deltaTime)
            {
                Pose(who, cam.transform);
                yield return null;
            }
            Pose(who, cam.transform);
            yield return null;

            // Only if the face really is there, a hand's width in front of the eyes: what the
            // player is told in the morning must be what they saw.
            Transform headBone = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            Vector3 want = cam.transform.position + cam.transform.forward * 0.5f;
            if (headBone == null || Vector3.Distance(headBone.position, want) > 0.35f
                || Vector3.Dot(cam.transform.forward, headBone.position - cam.transform.position) < 0.2f)
            {
                Debug.LogWarning("[Yanki] WakeFace: the face did not land in front of the camera; skipped.");
                body.SetPositionAndRotation(oldPos, oldRot);
                if (agent != null && agentWas)
                {
                    agent.enabled = true;
                    agent.Warp(oldPos);
                }
                who.Scripted = false;
                if (wasSitting) who.BackInSeat();
                yield break;
            }
            world.SetFlag(CountFlag + (Count(world) + 1));
            JustHappened = true;
            var look = who.GetComponent<LookAtPlayer>();
            bool stareWas = look != null && look.FixedStare;
            if (look != null) look.FixedStare = true;

            // The eyes open slowly onto it; it does not move. Then it is too close for too long.
            ScareAudio audio = ScareDirector.Instance != null ? ScareDirector.Instance.Audio : null;
            if (audio != null) audio.PlayAt(ScareSound.Breath, cam.transform.position + cam.transform.forward * 0.4f, 0.7f, 6f);
            if (Game.Fader != null) yield return Game.Fader.FadeIn(1.6f);
            yield return new WaitForSeconds(1.1f);
            if (audio != null) audio.Stinger(1f);
            yield return new WaitForSeconds(0.55f);
            if (Game.Fader != null) Game.Fader.SetBlack();

            // Back where they were (asleep in their chair, as if they never moved).
            if (look != null) look.FixedStare = stareWas;
            body.SetPositionAndRotation(oldPos, oldRot);
            if (agent != null && agentWas)
            {
                agent.enabled = true;
                agent.Warp(oldPos);
            }
            who.Scripted = false;
            if (wasSitting) who.BackInSeat();
            yield return new WaitForSeconds(1.4f);
        }

        /// <summary>A guest in the tower, not busy with a scene; the same night always picks the same one.</summary>
        private static ResidentBrain Pick(WorldState world)
        {
            var all = Object.FindObjectsByType<ResidentBrain>(FindObjectsSortMode.None);
            var free = new System.Collections.Generic.List<ResidentBrain>();
            foreach (ResidentBrain b in all)
                if (b != null && b.isActiveAndEnabled && !b.Scripted && b.GetComponent<Animator>() != null) free.Add(b);
            if (free.Count == 0) return null;
            free.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            return free[(int)(Dialogue.DialogueText.StableHash("wakeface.who" + world.day) % (uint)free.Count)];
        }

        /// <summary>
        /// Bent over the bed from its side: the body tipped forward from the hips' line so the face
        /// hangs just in front of the camera, looking down into it. The legs are out of view.
        /// </summary>
        private static void Pose(ResidentBrain who, Transform cam)
        {
            Transform body = who.transform;
            Animator animator = who.GetComponent<Animator>();
            Transform head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;

            Vector3 face = cam.position + cam.forward * 0.5f - cam.up * 0.03f;
            Transform bed = Yanki.Player.BedCamera.Bed;
            // Standing beside the bed on its open side, facing across it.
            Vector3 across = bed != null ? bed.right : -Vector3.ProjectOnPlane(cam.up, Vector3.up).normalized;
            across.y = 0f;
            if (across.sqrMagnitude < 0.01f) across = Vector3.forward;
            across.Normalize();

            Quaternion rot = Quaternion.LookRotation(across) * Quaternion.Euler(64f, 0f, 0f);
            float headHeight = 1.62f;
            if (head != null)
            {
                Vector3 local = Quaternion.Inverse(body.rotation) * (head.position - body.position);
                headHeight = Mathf.Clamp(local.y, 1.3f, 1.8f);
            }
            // The face is a little in front of the head bone.
            Vector3 headAt = face - (rot * Vector3.forward) * 0.09f;
            body.SetPositionAndRotation(headAt - rot * (Vector3.up * headHeight), rot);
        }
    }
}
