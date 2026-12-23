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
            BehindTheDoor,
            RoundTheCorner
        }

        private static readonly bool[] quietScareDone = new bool[4];
        private static readonly System.Collections.Generic.List<string> quietScareUsed = new System.Collections.Generic.List<string>();

        private static void ResetQuietScares()
        {
            for (int i = 0; i < quietScareDone.Length; i++) quietScareDone[i] = false;
            quietScareUsed.Clear();
            chatUsed.Clear();
            mutterUsed.Clear();
            unsettleUsed.Clear();
            ResetUnease();
            lastMissingSpot = null;
        }

        /// <summary>Starts waiting (in the background) for the moment of one of the quiet scares.</summary>
        protected void ArmQuietScare(QuietScare kind, float giveUp = 420f)
        {
            if (quietScareDone[(int)kind] || Director == null) return;
            switch (kind)
            {
                case QuietScare.BehindWhileWorking: Director.StartCoroutine(BehindWhileWorking(giveUp)); break;
                case QuietScare.OutOfTheGuestRoom: Director.StartCoroutine(OutOfTheGuestRoom(giveUp)); break;
                case QuietScare.RoundTheCorner: Director.StartCoroutine(RoundTheCorner(giveUp)); break;
                default: Director.StartCoroutine(BehindTheDoor(giveUp)); break;
            }
        }

        /// <summary>
        /// Somewhere a body can stand near the player and be seen: on the NavMesh, on the player's
        /// floor, with nothing between the player's eyes and it. Tries the preferred direction first,
        /// then swings round both ways, from far to near.
        /// </summary>
        internal static bool FindStandingSpot(Vector3 eye, float feetY, Vector3 preferred, float maxDistance, float minDistance, out Vector3 spot)
        {
            preferred.y = 0f;
            preferred = preferred.sqrMagnitude > 0.001f ? preferred.normalized : Vector3.forward;
            float[] swings = { 0f, 30f, -30f, 60f, -60f, 90f, -90f, 135f, -135f, 180f };
            Vector3 feetEye = new Vector3(eye.x, feetY, eye.z);
            foreach (float swing in swings)
            {
                Vector3 dir = Quaternion.Euler(0f, swing, 0f) * preferred;
                for (float d = maxDistance; d >= minDistance - 0.001f; d -= 0.2f)
                {
                    if (!UnityEngine.AI.NavMesh.SamplePosition(feetEye + dir * d, out UnityEngine.AI.NavMeshHit hit, 0.35f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                    if (Mathf.Abs(hit.position.y - feetY) > 0.4f) continue;
                    // Head and waist both in clear view: never half through a wall.
                    if (Physics.Linecast(eye, hit.position + Vector3.up * 1.5f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (Physics.Linecast(eye, hit.position + Vector3.up * 0.8f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    spot = hit.position;
                    return true;
                }
            }
            spot = Vector3.zero;
            return false;
        }

        // ------------------------------------------------------------------ one thing at a time

        // Main beats (a visitor at the door, a radio call, the big man) and asides (the stove
        // going out, a knock from below, someone missing) never run at once: an aside waits for
        // the scene to end, and a scene waits (a while) for a running aside to finish.
        private static int sceneDepth;
        private static int asidesRunning;

        /// <summary>True while a main scene (door visit, radio call...) is running.</summary>
        protected static bool InScene => sceneDepth > 0;

        /// <summary>A new day: nothing left marked as running from a coroutine that was stopped.</summary>
        protected static void ResetSceneGate()
        {
            sceneDepth = 0;
            asidesRunning = 0;
        }

        /// <summary>Runs a main scene: waits for a running aside to finish first, holds asides back during it.</summary>
        protected IEnumerator Scene(IEnumerator body)
        {
            // A short aside finishes first; one waiting on the player (go and check the basement)
            // is called off: its task goes, and it says nothing more once the scene has begun.
            for (float t = 0f; asidesRunning > 0 && t < 6f; t += Time.deltaTime) yield return null;
            sceneDepth++;
            if (asidesRunning > 0 && Game.Tasks != null)
                foreach (var task in Game.Tasks.Active.ToArray())
                    if (task.Definition.id.StartsWith("unease_")) Game.Tasks.CancelTask(task.Definition.id);
            try
            {
                yield return body;
            }
            finally
            {
                sceneDepth = Mathf.Max(0, sceneDepth - 1);
            }
        }

        /// <summary>
        /// Before a task of the day: a small event under way finishes first (up to a while: one
        /// waiting on the player gives way), and someone gone missing is looked for first.
        /// </summary>
        protected override IEnumerator BeforeTask()
        {
            for (float t = 0f; asidesRunning > 0 && t < 25f; t += Time.deltaTime) yield return null;
            if (AnyoneMissing && !InScene) yield return FinishSearchFirst();
        }

        /// <summary>Runs an aside (a small unsettling event); scenes wait for it.</summary>
        protected IEnumerator Aside(IEnumerator body)
        {
            asidesRunning++;
            try
            {
                yield return body;
            }
            finally
            {
                asidesRunning = Mathf.Max(0, asidesRunning - 1);
            }
        }

        /// <summary>
        /// Whether the story still needs a resident where a scene left them. Visitors and the dead
        /// are not the guest room's business; during a scene, an aside, the evening, or while
        /// they are the one gone missing, they stay put.
        /// </summary>
        private bool HeldByStory(ResidentBrain brain)
        {
            if (brain == null || World == null || !brain.enabled) return true;
            if (sceneDepth > 0 || asidesRunning > 0) return true;
            if (Game.Flow != null && Game.Flow.Phase != GamePhase.Day) return true;
            if (IsMissing(brain.Id)) return true;
            return !Residents.Contains(brain.Id);
        }

        /// <summary>For things in the world that happen on their own (the radio): only at a calm moment, with nothing to do.</summary>
        public static bool CalmForSmallScare => QuietMoment() && (Game.Tasks == null || Game.Tasks.Active.Count == 0);

        /// <summary>A calm moment: daytime, nobody talking, nothing scripted going on.</summary>
        private static bool QuietMoment()
        {
            if (sceneDepth > 0 || asidesRunning > 0) return false;
            if (Game.Flow != null && Game.Flow.Phase != GamePhase.Day) return false;
            if (Game.Dialogue != null && Game.Dialogue.IsBusy) return false;
            // Someone at the door is a conversation, even between the lines.
            if (Door.VisitorWaiting || Door.EntranceHeldOpen) return false;
            return Game.Player != null;
        }

        /// <summary>
        /// The resident best suited to it: free (in the tower, not in a scene, not following), not
        /// in view right now, and not one that already did one of these. Among those, the one who
        /// could most plausibly have got there unseen (nearest the player), and from day 6 the
        /// Echo first: these moments are where it gives itself away.
        /// </summary>
        private string PickUnseenResident()
        {
            if (Cast == null) return null;
            Vector3 p = Game.Player != null ? Game.Player.transform.position : Vector3.zero;
            string best = null;
            float bestScore = float.MaxValue;
            foreach (string id in Residents)
            {
                GameObject body = Cast.Body(id);
                if (body == null) continue;
                var brain = body.GetComponent<ResidentBrain>();
                if (brain != null && (brain.Scripted || brain.IsFollowing || brain.InChat)) continue;
                if (Scares != null && Scares.BodyInView(body)) continue;
                if (World.HasFlag("missing:" + id)) continue;
                float score = Vector3.Distance(body.transform.position, p) + Random.Range(0f, 3f);
                if (quietScareUsed.Contains(id)) score += 30f;
                if (World.day >= 6 && IsEcho(id)) score -= 8f;
                if (score < bestScore) { bestScore = score; best = id; }
            }
            if (best != null) quietScareUsed.Add(best);
            return best;
        }

        /// <summary>The human line or the Echo's (which is just slightly wrong).</summary>
        private string QuietLine(string id, string[] human, string[] echo)
        {
            string[] pool = IsEcho(id) && World.day >= 5 ? echo : human;
            return pool[(int)(DialogueText.StableHash(id + World.day) % (uint)pool.Length)];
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

        private static readonly string[] BehindEchoLines =
        {
            "Elin titriyor. Dün de titriyordu. Saydım.",
            "Arkanı dönmeden önce nefesini tuttun. Duydum.",
            "Ben hep buradaydım. Sen beni görmedin, o kadar."
        };

        private static readonly string[] CornerLines =
        {
            "Tanrım! Kalbim ağzıma geldi. Seni duymadım.",
            "Ah... sensin. Kimseyi beklemiyordum burada.",
            "Pardon, pardon. Tuvaleti arıyordum. Karanlıkta her kapı aynı."
        };

        private static readonly string[] CornerEchoLines =
        {
            "Seni bekliyordum. Buradan geçeceğini biliyordum.",
            "Ürktün. Gözlerin büyüdü. Güzel.",
            "Ne zamandır burada durduğumu sorma."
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
                yield return Lines(id, DialogueMode.Face, QuietLine(id, BehindLines, BehindEchoLines));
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

        // ------------------------------------------------------------------ 4: round the corner

        /// <summary>
        /// The player walks through the tower. Somewhere a couple of metres ahead, just out of
        /// sight (round a corner, past a door frame), someone is already standing, still, facing the
        /// way the player comes. They step into view of it all at once. If the player turns off
        /// before getting there, it quietly never happened.
        /// </summary>
        private IEnumerator RoundTheCorner(float giveUp)
        {
            Vector3 last = Game.Player != null ? Game.Player.transform.position : Vector3.zero;
            float walking = 0f;
            for (float t = 0f; t < giveUp; t += Time.deltaTime)
            {
                yield return null;
                if (quietScareDone[3] || Game.Player == null) yield break;
                Vector3 now = Game.Player.transform.position;
                Vector3 move = (now - last) / Mathf.Max(Time.deltaTime, 0.0001f);
                last = now;
                move.y = 0f;
                bool indoors = Atmosphere.InteriorVolume.InsulationAt(now + Vector3.up) > 0.5f;
                walking = indoors && QuietMoment() && move.magnitude > 0.8f ? walking + Time.deltaTime : 0f;
                if (walking < 1.2f) continue;
                Camera cam = Camera.main;
                if (cam == null) continue;
                Vector3 eye = cam.transform.position;
                float feetY = now.y - 0.95f;
                // Ahead along the walk: a spot on the NavMesh that cannot be seen yet but will be
                // (blocked now, clear from a metre or so further on).
                Vector3 dir = move.normalized;
                bool found = false;
                Vector3 spot = Vector3.zero;
                foreach (float swing in new[] { 0f, 25f, -25f, 45f, -45f })
                {
                    Vector3 d = Quaternion.Euler(0f, swing, 0f) * dir;
                    for (float r = 2.2f; r <= 3.4f && !found; r += 0.3f)
                    {
                        Vector3 p = new Vector3(now.x, feetY, now.z) + d * r;
                        if (!UnityEngine.AI.NavMesh.SamplePosition(p, out UnityEngine.AI.NavMeshHit hit, 0.3f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                        if (Mathf.Abs(hit.position.y - feetY) > 0.3f) continue;
                        Vector3 head = hit.position + Vector3.up * 1.6f;
                        if (!Physics.Linecast(eye, head, ~0, QueryTriggerInteraction.Ignore)) continue;
                        // ...but in plain view a step or two further on (a corner, not a shut door).
                        Vector3 later = eye + dir * 1.3f;
                        if (Physics.Linecast(eye, later, ~0, QueryTriggerInteraction.Ignore)) continue;
                        if (Physics.Linecast(later, head, ~0, QueryTriggerInteraction.Ignore)) continue;
                        if (Physics.Linecast(later, hit.position + Vector3.up * 0.8f, ~0, QueryTriggerInteraction.Ignore)) continue;
                        // Reachable on foot from where the player is (not through a wall into another room).
                        var path = new UnityEngine.AI.NavMeshPath();
                        if (!UnityEngine.AI.NavMesh.CalculatePath(new Vector3(now.x, feetY, now.z), hit.position, UnityEngine.AI.NavMesh.AllAreas, path)
                            || path.status != UnityEngine.AI.NavMeshPathStatus.PathComplete || PathLength(path) > r + 1.6f) continue;
                        spot = hit.position;
                        found = true;
                    }
                    if (found) break;
                }
                if (!found) continue;
                string id = PickUnseenResident();
                if (id == null) continue;

                GameObject body = Cast.Body(id);
                var brain = body.GetComponent<ResidentBrain>();
                if (brain != null) brain.Scripted = true;
                var anchor = new GameObject("QuietCornerSpot").transform;
                Vector3 face = now - spot;
                face.y = 0f;
                anchor.SetPositionAndRotation(spot, Quaternion.LookRotation(face.sqrMagnitude > 0.01f ? face : -dir));
                if (brain != null) brain.Warp(anchor, false);
                else body.transform.SetPositionAndRotation(spot, anchor.rotation);
                body.SetActive(true);
                Object.Destroy(anchor.gameObject);
                var look = body.GetComponent<LookAtPlayer>();
                if (look != null) look.FixedStare = true;

                // Until it comes into view close by (or the player goes another way).
                Vector3 headAt = spot + Vector3.up * 1.6f;
                bool met = false;
                for (float w = 0f; w < 30f; w += Time.deltaTime)
                {
                    if (Game.Player == null) break;
                    float d = Vector3.Distance(Game.Player.transform.position, spot);
                    if (d > 6f) break;
                    if (d < 2.6f && Scares != null && Scares.IsSeen(headAt)) { met = true; break; }
                    yield return null;
                }
                if (look != null) look.FixedStare = false;
                if (!met)
                {
                    if (brain != null) brain.Scripted = false;
                    if (Scares == null || !Scares.BodyInView(body)) Cast.ShowInGuestRoom(id);
                    walking = 0f;
                    continue;
                }
                quietScareDone[3] = true;
                QuietJolt(headAt);
                yield return Wait(0.7f);
                Cast.SetTalking(id, true);
                yield return Lines(id, DialogueMode.Face, QuietLine(id, CornerLines, CornerEchoLines));
                Cast.SetTalking(id, false);
                yield return SettleAfterJolt(id);
                yield break;
            }
        }

        private static float PathLength(UnityEngine.AI.NavMeshPath path)
        {
            float length = 0f;
            for (int i = 1; i < path.corners.Length; i++) length += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            return length;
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
