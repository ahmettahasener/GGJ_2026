using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using Yanki.Core;
using Yanki.Player;
using Yanki.World;
using StingerKind = Yanki.Scenario.Scares.StingerKind;

namespace Yanki.Scenario
{
    /// <summary>
    /// Someone running straight at the player. Three metres out the view is pulled onto their
    /// face and a string screech goes off; they stop dead one metre in front of the camera,
    /// never short of it and never through it.
    /// </summary>
    public abstract partial class StoryDay
    {
        protected const float RushStopDistance = 1f;
        protected const float RushLockDistance = 3f;

        /// <param name="jolt">The stinger and the shake at three metres (off for a quieter approach).</param>
        protected IEnumerator RushAtPlayer(string id, float speed = 4.8f, bool jolt = true, float giveUp = 8f)
        {
            if (Cast == null || Game.Player == null || Camera.main == null) yield break;
            GameObject body = Cast.Body(id);
            if (body == null) yield break;
            var brain = body.GetComponent<ResidentBrain>();
            var agent = body.GetComponent<NavMeshAgent>();
            var animator = body.GetComponent<Animator>();
            Transform head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            if (brain != null)
            {
                brain.Scripted = true;
                brain.ForceStand();
            }
            if (agent != null && !agent.enabled && NavMesh.SamplePosition(body.transform.position, out NavMeshHit onMesh, 1.5f, NavMesh.AllAreas))
            {
                agent.enabled = true;
                agent.Warp(onMesh.position);
            }

            bool locked = false;
            Vector3 stop = body.transform.position;
            for (float t = 0f; t < giveUp; t += Time.deltaTime)
            {
                Transform cam = Camera.main.transform;
                Vector3 eye = cam.position;
                Vector3 feetY = new Vector3(eye.x, body.transform.position.y, eye.z);
                Vector3 fromPlayer = body.transform.position - feetY;
                fromPlayer.y = 0f;
                float distance = fromPlayer.magnitude;
                Vector3 dir = distance > 0.01f ? fromPlayer / distance : -Flat(cam.forward);
                stop = feetY + dir * RushStopDistance;

                if (!locked && distance < RushLockDistance)
                {
                    locked = true;
                    // A resident jumping out: the view stays the player's (no camera lock).
                    if (jolt)
                    {
                        if (Scares.Audio != null)
                        {
                            Scares.Audio.Stinger(StingerKind.Jolt, 1f);
                            Scares.Audio.Heart = 0.85f;
                        }
                        Scares.Cam.Shake(0.7f, 0.45f);
                        Scares.Cam.Dread = 0.5f;
                    }
                }

                if (distance <= RushStopDistance + 0.04f) break;

                // Never closer than the stop point: the last step lands exactly on it.
                float step = speed * Time.deltaTime;
                if (distance - step <= RushStopDistance || agent == null || !agent.enabled || !agent.isOnNavMesh)
                {
                    Vector3 next = Vector3.MoveTowards(body.transform.position, stop, step);
                    if (agent != null && agent.enabled && agent.isOnNavMesh) agent.Warp(next);
                    else body.transform.position = next;
                    SetRunAnim(animator, speed);
                }
                else
                {
                    agent.isStopped = false;
                    agent.speed = speed;
                    agent.acceleration = 30f;
                    agent.angularSpeed = 720f;
                    agent.stoppingDistance = 0f;
                    agent.autoBraking = false;
                    agent.SetDestination(stop);
                }
                yield return null;
            }

            if (agent != null && agent.enabled && agent.isOnNavMesh)
            {
                agent.isStopped = true;
                agent.ResetPath();
                agent.autoBraking = true;
                agent.acceleration = 6f;
                agent.angularSpeed = 240f;
                agent.speed = 1.15f;
                agent.stoppingDistance = 0.12f;
            }
            SetRunAnim(animator, 0f);
            Vector3 face = Camera.main.transform.position - body.transform.position;
            face.y = 0f;
            if (face.sqrMagnitude > 0.01f) body.transform.rotation = Quaternion.LookRotation(face);
        }

        // ------------------------------------------------------------------ out of a doorway

        /// <summary>
        /// Once on some days: walking down the corridor towards the entrance or another room, a
        /// door ahead flies open and one of the residents comes straight out at the player. Runs
        /// in the background from PlaceResidents; quietly gives up if the moment never comes.
        /// </summary>
        private IEnumerator DoorwayJump(int day)
        {
            if (day < 3 || World.HasFlag("event:doorJump:" + day) || Random.value > 0.45f) yield break;
            yield return new WaitForSeconds(Random.Range(60f, 200f));
            var doors = new[] { Door.Find("guest"), Door.Find("hall") };
            while (World != null && World.day == day)
            {
                yield return new WaitForSeconds(0.25f);
                PlayerMotor player = Game.Player;
                if (player == null || Scares == null || Cast == null || (Game.Dialogue != null && Game.Dialogue.IsBusy)) continue;
                Vector3 p = player.transform.position;
                // In the corridor, walking.
                if (p.x < 5.3f || p.x > 7.9f || p.z < -5.8f || p.z > 5.8f || player.PlanarSpeed < 0.6f) continue;
                Vector3 heading = player.transform.forward;
                Door door = null;
                foreach (Door d in doors)
                {
                    if (d == null || d.IsOpen || Mathf.Abs(d.FramePosition.y - p.y) > 2f) continue;
                    float ahead = (d.FramePosition.z - p.z) * Mathf.Sign(heading.z);
                    if (Mathf.Abs(heading.z) > 0.6f && ahead > 3f && ahead < 6f) door = d;
                }
                if (door == null) continue;
                string id = PickUnseenResident();
                if (id == null) continue;
                // Just behind the shut door, in the room.
                Vector3 behind = new Vector3(door.FramePosition.x - 0.9f, p.y - 0.95f, door.FramePosition.z + 0.45f);
                if (NavMesh.SamplePosition(behind, out NavMeshHit hit, 1f, NavMesh.AllAreas)) behind = hit.position;
                var moved = new Ref<bool>();
                yield return MoveWhenUnseen(id, behind, Quaternion.LookRotation(Vector3.right), 1f, moved);
                if (!moved.Value) continue;
                World.SetFlag("event:doorJump:" + day);
                // Wait for the player to come level with it.
                for (float t = 0f; t < 12f && Vector3.Distance(Game.Player.transform.position, door.FramePosition) > 2.4f; t += Time.deltaTime) yield return null;
                if (Vector3.Distance(Game.Player.transform.position, door.FramePosition) > 2.4f || (Game.Dialogue != null && Game.Dialogue.IsBusy))
                {
                    yield return HideWhenUnseen(id, 20f);
                    if (Residents.Contains(id)) Cast.ShowInGuestRoom(id);
                    yield break;
                }
                door.SetOpen(true);
                yield return RushAtPlayer(id, 3.6f, true, 4f);
                bool echo = IsEcho(id);
                if (Game.Dialogue != null && !Game.Dialogue.IsBusy)
                {
                    if (Cast != null) Cast.SetTalking(id, true);
                    yield return Lines(id, Dialogue.DialogueMode.Face, echo
                        ? "Adımlarını duydum. Hep duyarım. [Gözünü kırpmıyor.]"
                        : "Tanrım! Sen miydin? [Elini göğsüne bastırıyor.] Ödüm koptu. Ses duydum sandım, ondan.");
                    if (Cast != null) Cast.SetTalking(id, false);
                }
                GameObject body = Cast.Body(id);
                var brain = body != null ? body.GetComponent<ResidentBrain>() : null;
                if (brain != null)
                {
                    brain.Scripted = false;
                    if (brain.isActiveAndEnabled) brain.WalkHome();
                }
                yield break;
            }
        }

        private static void SetRunAnim(Animator animator, float speed)
        {
            if (animator != null && animator.runtimeAnimatorController != null && animator.isActiveAndEnabled)
                animator.SetFloat("Speed", speed);
        }
    }
}
