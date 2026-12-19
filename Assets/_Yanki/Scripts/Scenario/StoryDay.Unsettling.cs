using System.Collections;
using System.Linq;
using UnityEngine;
using Yanki.Core;
using Yanki.Dialogue;
using Yanki.World;
using ScareSound = Yanki.Scenario.Scares.ScareSound;
using StingerKind = Yanki.Scenario.Scares.StingerKind;

namespace Yanki.Scenario
{
    /// <summary>
    /// Small scares with no creature in them: only the people in the tower, somewhere they should
    /// not be. Somebody silently right behind the player while they work; somebody bursting out of
    /// the guest room into the corridor and stopping dead in front of them; somebody standing on
    /// the other side of a door as it opens. A short jolt of the view, a modest sting, a line that
    /// makes it worse. Each happens once a run, armed on its own day, and waits for its moment.
    /// </summary>
    public abstract partial class StoryDay
    {
        protected enum QuietScare
        {
            BehindWhileWorking,
            OutOfTheGuestRoom,
            BehindTheDoor
        }

        private static readonly bool[] quietScareDone = new bool[3];

        private static void ResetQuietScares()
        {
            for (int i = 0; i < quietScareDone.Length; i++) quietScareDone[i] = false;
        }

        /// <summary>Starts waiting (in the background) for the moment of one of the quiet scares.</summary>
        protected void ArmQuietScare(QuietScare kind, float giveUp = 420f)
        {
            if (quietScareDone[(int)kind] || Director == null) return;
            switch (kind)
            {
                case QuietScare.BehindWhileWorking: Director.StartCoroutine(BehindWhileWorking(giveUp)); break;
                case QuietScare.OutOfTheGuestRoom: Director.StartCoroutine(OutOfTheGuestRoom(giveUp)); break;
                default: Director.StartCoroutine(BehindTheDoor(giveUp)); break;
            }
        }

        /// <summary>A calm moment: daytime, nobody talking, nothing scripted going on.</summary>
        private static bool QuietMoment()
        {
            if (Game.Flow != null && Game.Flow.Phase != GamePhase.Day) return false;
            if (Game.Dialogue != null && Game.Dialogue.IsBusy) return false;
            return Game.Player != null;
        }

        /// <summary>A resident free for it: in the tower, not in a scene, and not in view right now.</summary>
        private string PickUnseenResident()
        {
            if (Cast == null) return null;
            foreach (string id in Residents.OrderBy(_ => Random.value))
            {
                GameObject body = Cast.Body(id);
                if (body == null) continue;
                var brain = body.GetComponent<ResidentBrain>();
                if (brain != null && (brain.Scripted || brain.IsFollowing)) continue;
                if (body.activeInHierarchy && Scares != null && Scares.IsSeen(body.transform.position + Vector3.up * 1.5f)) continue;
                return id;
            }
            return null;
        }

        /// <summary>The jolt: a short shake, a modest sting, the heart for a moment.</summary>
        private void QuietJolt(Vector3 at)
        {
            if (Scares == null) return;
            Scares.Cam.Shake(0.3f, 0.35f);
            if (Scares.Audio != null)
            {
                Scares.Audio.Stinger(StingerKind.Soft, 0.85f);
                Scares.Audio.Heart = 0.55f;
            }
            Scares.Cam.Dread = 0.3f;
        }

        private IEnumerator SettleAfterJolt(string id)
        {
            yield return Wait(1.5f);
            if (Scares != null)
            {
                Scares.Cam.Dread = 0f;
                if (Scares.Audio != null) Scares.Audio.Heart = 0f;
            }
            GameObject body = Cast != null ? Cast.Body(id) : null;
            var brain = body != null ? body.GetComponent<ResidentBrain>() : null;
            if (brain != null) brain.Scripted = false;
            // Back to the guest room once nobody watches.
            float hold = 0f;
            for (float t = 0f; t < 20f && hold < 0.5f && body != null; t += Time.deltaTime)
            {
                hold = Scares != null && Scares.IsSeen(body.transform.position + Vector3.up * 1.5f, false) ? 0f : hold + Time.deltaTime;
                yield return null;
            }
            if (Cast != null) Cast.ShowInGuestRoom(id);
        }

        // ------------------------------------------------------------------ 1: right behind

        private static readonly string[] BehindLines =
        {
            "Yardım edeyim mi?",
            "Ne kadar dikkatli çalışıyorsun. İzliyordum.",
            "Thomas da hep böyle sırtı dönük çalışırdı.",
            "Seni korkutmak istemedim. Ses çıkarmamaya çalıştım."
        };

        /// <summary>
        /// The player stands still at something inside the tower for a while (a task, a shelf, the
        /// radio). When they turn round, a resident is standing right behind them, close, silent.
        /// </summary>
        private IEnumerator BehindWhileWorking(float giveUp)
        {
            float still = 0f;
            Vector3 last = Game.Player != null ? Game.Player.transform.position : Vector3.zero;
            for (float t = 0f; t < giveUp; t += Time.deltaTime)
            {
                yield return null;
                if (quietScareDone[0] || Game.Player == null) yield break;
                Vector3 now = Game.Player.transform.position;
                bool indoors = Atmosphere.InteriorVolume.InsulationAt(now + Vector3.up) > 0.5f;
                still = indoors && QuietMoment() && (now - last).sqrMagnitude < 0.0004f ? still + Time.deltaTime : 0f;
                last = now;
                if (still < 3f) continue;

                string id = PickUnseenResident();
                if (id == null) continue;
                Camera cam = Camera.main;
                if (cam == null) continue;
                Vector3 back = -cam.transform.forward;
                back.y = 0f;
                back.Normalize();
                Vector3 eye = cam.transform.position;
                float feetY = now.y - 0.95f;
                Vector3 spot = Vector3.zero;
                bool found = false;
                for (float d = 1.25f; d >= 0.8f && !found; d -= 0.15f)
                {
                    Vector3 p = new Vector3(eye.x, feetY, eye.z) + back * d;
                    if (Physics.Linecast(eye, p + Vector3.up * 1.5f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (!UnityEngine.AI.NavMesh.SamplePosition(p, out UnityEngine.AI.NavMeshHit hit, 0.35f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                    if (Mathf.Abs(hit.position.y - feetY) > 0.4f) continue;
                    spot = hit.position;
                    found = true;
                }
                if (!found) continue;

                quietScareDone[0] = true;
                GameObject body = Cast.Body(id);
                var brain = body.GetComponent<ResidentBrain>();
                if (brain != null) brain.Scripted = true;
                var anchor = new GameObject("QuietBehindSpot").transform;
                anchor.SetPositionAndRotation(spot, Quaternion.LookRotation(-back));
                if (brain != null) brain.Warp(anchor, false);
                else body.transform.SetPositionAndRotation(spot, anchor.rotation);
                body.SetActive(true);
                Object.Destroy(anchor.gameObject);
                // Breathing, very close, just before they look.
                if (Scares != null) Scares.SoundAt(ScareSound.Breath, spot + Vector3.up * 1.6f, 0.35f, 6f);

                Vector3 face = spot + Vector3.up * 1.6f;
                for (float w = 0f; w < 25f && Scares != null && !Scares.IsSeen(face, false); w += Time.deltaTime) yield return null;
                QuietJolt(face);
                yield return Wait(0.5f);
                Cast.SetTalking(id, true);
                yield return Lines(id, DialogueMode.Face, BehindLines[Random.Range(0, BehindLines.Length)]);
                Cast.SetTalking(id, false);
                yield return SettleAfterJolt(id);
                yield break;
            }
        }

        // ------------------------------------------------------------------ 2: out of the guest room

        /// <summary>
        /// The player comes down the corridor towards the shut guest-room door. It bangs open and a
        /// resident runs out, straight at them, and stops dead an arm's length away.
        /// </summary>
        private IEnumerator OutOfTheGuestRoom(float giveUp)
        {
            Door door = Door.Find("guest");
            if (door == null) yield break;
            for (float t = 0f; t < giveUp; t += Time.deltaTime)
            {
                yield return null;
                if (quietScareDone[1] || Game.Player == null) yield break;
                if (!QuietMoment() || door.IsOpen) continue;
                Vector3 p = Game.Player.transform.position;
                float side = door.SideOf(p);
                float dist = Vector3.Distance(new Vector3(p.x, 0f, p.z), new Vector3(door.FramePosition.x, 0f, door.FramePosition.z));
                if (side > -0.2f || dist < 2.2f || dist > 5.5f || Mathf.Abs(p.y - door.FramePosition.y) > 1.8f) continue;
                if (Scares != null && !Scares.IsSeen(door.FramePosition + Vector3.up * 1.2f, false)) continue;
                string id = PickUnseenResident();
                if (id == null) continue;

                quietScareDone[1] = true;
                GameObject body = Cast.Body(id);
                var brain = body.GetComponent<ResidentBrain>();
                if (brain != null) brain.Scripted = true;
                // Just inside the door, out of sight; then the door flies open.
                Vector3 inside = door.OutsidePoint(door.FramePosition, -0.8f);
                if (UnityEngine.AI.NavMesh.SamplePosition(inside, out UnityEngine.AI.NavMeshHit hit, 1f, UnityEngine.AI.NavMesh.AllAreas)) inside = hit.position;
                var anchor = new GameObject("QuietGuestSpot").transform;
                Vector3 toPlayer = p - inside;
                toPlayer.y = 0f;
                anchor.SetPositionAndRotation(inside, Quaternion.LookRotation(toPlayer.sqrMagnitude > 0.01f ? toPlayer : Vector3.right));
                if (brain != null) brain.Warp(anchor, false);
                else body.transform.SetPositionAndRotation(inside, anchor.rotation);
                body.SetActive(true);
                Object.Destroy(anchor.gameObject);
                door.SetOpen(true);
                if (Scares != null) Scares.SoundAt(ScareSound.DoorCreak, door.FramePosition + Vector3.up, 0.9f, 20f);
                if (Scares != null) Scares.SoundAt(ScareSound.Footsteps, inside + Vector3.up, 0.9f, 15f);

                // Running, straight at the player, to stop an arm's length away.
                Vector3 me = Game.Player.transform.position;
                Vector3 stop = me + (inside - me).normalized * 1.0f;
                stop.y = me.y - 0.95f;
                if (brain != null) yield return brain.Go(stop, 3.6f, 0.1f, 3f);
                else body.transform.position = stop;
                Vector3 look = Game.Player.transform.position - body.transform.position;
                look.y = 0f;
                if (look.sqrMagnitude > 0.01f) body.transform.rotation = Quaternion.LookRotation(look);
                QuietJolt(body.transform.position + Vector3.up * 1.6f);
                yield return Wait(0.6f);
                Cast.SetTalking(id, true);
                yield return Lines(id, DialogueMode.Face, "[Nefes nefese. Gözleri senin arkanda bir yerde.]",
                    "Sen miydin? Az önce koridordan biri geçti. Pencereden baktı. Sen değil miydin?");
                Cast.SetTalking(id, false);
                yield return SettleAfterJolt(id);
                yield break;
            }
        }

        // ------------------------------------------------------------------ 3: behind a door

        private static readonly string[] DoorIds = { "hall", "smallroom", "fuse", "storage", "guest", "generator" };

        /// <summary>
        /// The player reaches for a shut door. When it swings open someone is standing right behind
        /// it, face to the gap, as if they had been waiting there for the player.
        /// </summary>
        private IEnumerator BehindTheDoor(float giveUp)
        {
            for (float t = 0f; t < giveUp; t += Time.deltaTime)
            {
                yield return null;
                if (quietScareDone[2] || Game.Player == null) yield break;
                if (!QuietMoment()) continue;
                Vector3 p = Game.Player.transform.position;
                Door door = null;
                foreach (string doorId in DoorIds)
                {
                    Door d = Door.Find(doorId);
                    if (d == null || d.IsOpen || d.OpenAmount > 0.01f) continue;
                    if (Mathf.Abs(p.y - d.FramePosition.y) > 1.8f) continue;
                    float side = d.SideOf(p);
                    if (Mathf.Abs(side) < 0.5f || Mathf.Abs(side) > 2.2f) continue;
                    if (Vector3.Distance(new Vector3(p.x, 0f, p.z), new Vector3(d.FramePosition.x, 0f, d.FramePosition.z)) > 2.4f) continue;
                    if (Scares != null && !Scares.IsSeen(d.FramePosition + Vector3.up * 1.2f, false)) continue;
                    door = d;
                    break;
                }
                if (door == null) continue;
                string id = PickUnseenResident();
                if (id == null) continue;

                // On the far side, straight across the door from the player.
                float mySide = door.SideOf(p);
                Vector3 behind = door.OutsidePoint(p, mySide > 0f ? 0.7f : -0.7f);
                if (!UnityEngine.AI.NavMesh.SamplePosition(behind, out UnityEngine.AI.NavMeshHit hit, 0.4f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                if (Mathf.Sign(door.SideOf(hit.position)) == Mathf.Sign(mySide)) continue;

                GameObject body = Cast.Body(id);
                var brain = body.GetComponent<ResidentBrain>();
                if (brain != null) brain.Scripted = true;
                var anchor = new GameObject("QuietDoorSpot").transform;
                Vector3 face = p - hit.position;
                face.y = 0f;
                anchor.SetPositionAndRotation(hit.position, Quaternion.LookRotation(face.sqrMagnitude > 0.01f ? face : Vector3.forward));
                if (brain != null) brain.Warp(anchor, false);
                else body.transform.SetPositionAndRotation(hit.position, anchor.rotation);
                body.SetActive(true);
                Object.Destroy(anchor.gameObject);

                // Until the player opens it (or walks off, and then it quietly never happened).
                bool opened = false;
                for (float w = 0f; w < 30f; w += Time.deltaTime)
                {
                    if (door.OpenAmount > 0.25f) { opened = true; break; }
                    if (Vector3.Distance(Game.Player.transform.position, door.FramePosition) > 5f) break;
                    yield return null;
                }
                if (!opened)
                {
                    if (brain != null) brain.Scripted = false;
                    Cast.ShowInGuestRoom(id);
                    continue;
                }
                quietScareDone[2] = true;
                QuietJolt(body.transform.position + Vector3.up * 1.6f);
                yield return Wait(0.8f);
                Cast.SetTalking(id, true);
                yield return Lines(id, DialogueMode.Face, "[Kapının tam ardında duruyor. Elini kapı koluna uzatmış gibi.]",
                    "Ben de tam açacaktım. Ne tesadüf.");
                Cast.SetTalking(id, false);
                yield return SettleAfterJolt(id);
                yield break;
            }
        }
    }
}
