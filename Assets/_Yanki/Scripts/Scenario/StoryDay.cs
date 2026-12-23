using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Yanki.Core;
using Yanki.Dialogue;
using Yanki.Tasks;
using Yanki.World;
using ScareSound = Yanki.Scenario.Scares.ScareSound;
using StingerKind = Yanki.Scenario.Scares.StingerKind;

namespace Yanki.Scenario
{
    /// <summary>Small out-parameter for coroutines.</summary>
    public class Ref<T>
    {
        public T Value;
    }

    /// <summary>
    /// Building blocks shared by days 2-10: radio calls, visits at the door with the registry check,
    /// interrogation, companions, expulsion, chores and chases. Every block ends on its own, so a
    /// day always reaches its end (and with it "go to bed"), whatever the player chose before.
    /// </summary>
    public abstract partial class StoryDay : DayScript
    {
        protected const string EntranceId = "entrance";

        private static AudioClip knockClip;

        protected GuestCast Cast => GuestCast.Instance;

        protected string Name(string id)
        {
            DialogueDatabase db = Game.Dialogue != null ? Game.Dialogue.Database : null;
            return db != null ? db.GetDisplayName(id) : id;
        }

        /// <summary>The name with the Turkish accusative ending ("Park'ı", "Szabo'yu", "Halvorsen'i").</summary>
        protected string NameAcc(string id)
        {
            string name = Name(id);
            if (string.IsNullOrEmpty(name)) return name;
            string lower = name.ToLowerInvariant();
            char lastVowel = 'e';
            for (int i = lower.Length - 1; i >= 0; i--)
                if ("aeıioöuü".IndexOf(lower[i]) >= 0) { lastVowel = lower[i]; break; }
            string ending = lastVowel == 'a' || lastVowel == 'ı' ? "ı" : lastVowel == 'o' || lastVowel == 'u' ? "u" : lastVowel == 'ö' || lastVowel == 'ü' ? "ü" : "i";
            bool endsInVowel = "aeıioöuü".IndexOf(lower[lower.Length - 1]) >= 0;
            return name + "'" + (endsInVowel ? "y" : "") + ending;
        }

        /// <summary>The name with the Turkish dative suffix ("Benny Szabo'ya", "Hank Beaulieu'ya").</summary>
        protected string NameDat(string id)
        {
            string name = Name(id);
            if (string.IsNullOrEmpty(name)) return name;
            string lower = name.ToLowerInvariant();
            char lastVowel = 'e';
            for (int i = lower.Length - 1; i >= 0; i--)
                if ("aeıioöuü".IndexOf(lower[i]) >= 0) { lastVowel = lower[i]; break; }
            string ending = "aıou".IndexOf(lastVowel) >= 0 ? "a" : "e";
            bool endsInVowel = "aeıioöuü".IndexOf(lower[lower.Length - 1]) >= 0;
            return name + "'" + (endsInVowel ? "y" : "") + ending;
        }

        protected DialogueTier Tier(string id)
        {
            NpcRecord record = World.Get(id);
            return record == null ? DialogueTier.Trust : (DialogueTier)Mathf.Clamp(record.suspicion, 0, 2);
        }

        protected bool IsEcho(string id)
        {
            NpcRecord record = World.Get(id);
            return record != null && record.IsResident ? record.isEcho : World.IsEchoId(id);
        }

        protected List<string> Residents => World.Residents.Where(r => r.status == NpcStatus.InTower).Select(r => r.id).ToList();

        protected void PlaceResidents()
        {
            if (Cast == null) return;
            // Nobody from yesterday is left lying or standing about: only the living residents.
            Cast.HideAllExcept(Residents);
            foreach (string flag in World.flags.Where(f => f.StartsWith("missing:")).ToList()) World.ClearFlag(flag);
            ResetSceneGate();
            RevealDiaryPages();
            RestoreBlood();
            Director.StartCoroutine(BodyGoneIfDue());
            Director.StartCoroutine(CluesIfDue());
            // Two of them standing together talk out loud (about the operator, or among themselves).
            ResidentBrain.ChatWriter = WriteChat;
            ResidentBrain.HeldByStory = HeldByStory;
            ResidentBrain.MutterWriter = WriteMutter;
            // From the third day the residents talk about it among themselves, and wonder what to call it.
            StartLegendGossip();
            Director.StartCoroutine(DoorwayJump(World.day));
            if (Director != null && World.day >= 3 && World.day <= 6) Director.StartCoroutine(NameTheThing());
            if (Director != null && World != null) Director.StartCoroutine(ResidentsSeekPlayer(World.day));
            // From day two, quiet stretches do not stay quiet.
            if (Director != null && World != null && World.day >= 2) Director.StartCoroutine(Unease(World.day));
            foreach (string id in Residents)
            {
                Cast.ShowInGuestRoom(id);
                Cast.SetBreath(id, !IsEcho(id));
                // Whoever came with an axe still has it (also in a run resumed from a save).
                Cast.SetProps(id, true);
            }
            AssignUnravel();
        }

        /// <summary>
        /// Once, during a binocular task with someone staying in the tower: a clank from the antenna
        /// mast behind the player. While they are still at the lens, a resident is put between them
        /// and the mast, back in the dark of the hut. Turning round, they find it there; it steps
        /// out of the shadow. "What are you doing up here?" "Wanted to see what's on the roof."
        /// </summary>
        protected IEnumerator BehindYou(System.Func<bool> stillOn, System.Func<bool> ready = null)
        {
            if (behindYouDone || Cast == null || Scares == null || Game.Player == null) yield break;
            string id = Residents.FirstOrDefault(r => !IsEcho(r)) ?? Residents.FirstOrDefault();
            if (id == null) yield break;
            GameObject body = Cast.Body(id);
            if (body == null) yield break;

            // A few seconds of looking through the lens first.
            for (float looked = 0f; looked < 2.5f; )
            {
                // Over once the deer is found and the lens is down; while it is up, it can still come.
                if (stillOn != null && !stillOn() && !BinocularView.Active) yield break;
                // Only once whatever is out in the lens has had the player's eye.
                if (BinocularView.Active && (ready == null || ready())) looked += Time.deltaTime;
                yield return null;
            }
            behindYouDone = true;
            Camera cam = Camera.main;
            Vector3 mast = new Vector3(17f, 11f, 12f);
            Vector3 eye = cam.transform.position;
            Vector3 toMast = mast - eye;
            toMast.y = 0f;
            toMast.Normalize();
            // Behind the player relative to where they look; if the mast is in front, use straight behind.
            Vector3 look = cam.transform.forward;
            look.y = 0f;
            look.Normalize();
            Vector3 dir = Vector3.Dot(toMast, look) < -0.2f ? toMast : -look;
            float feetY = Game.Player.transform.position.y - 0.875f;
            Vector3 spot = Vector3.zero;
            bool found = false;
            // Close: an arm's length or two behind, where the player will turn to.
            for (float d = 1.5f; d >= 0.9f && !found; d -= 0.15f)
            {
                Vector3 p = new Vector3(eye.x, feetY, eye.z) + dir * d;
                if (Physics.Linecast(eye, p + Vector3.up * 1.6f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (!Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out RaycastHit floor, 2f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (Mathf.Abs(floor.point.y - feetY) > 0.4f) continue;
                spot = floor.point;
                found = true;
            }
            if (!found) found = FindStandingSpot(eye, feetY, dir, 1.8f, 0.9f, out spot);
            if (!found) yield break;

            var brain = body.GetComponent<ResidentBrain>();
            if (brain != null) brain.Scripted = true;
            var anchor = new GameObject("BehindYouSpot").transform;
            anchor.SetPositionAndRotation(spot, Quaternion.LookRotation(-dir));
            if (brain != null) brain.Warp(anchor, false);
            else body.transform.SetPositionAndRotation(spot, anchor.rotation);
            body.SetActive(true);
            Object.Destroy(anchor.gameObject);
            // Nothing gives them away but a board giving under a weight, behind, while the lens is up.
            Scares.SoundAt(ScareSound.FloorCreak, spot, 0.45f, 8f);

            Vector3 head = spot + Vector3.up * 1.6f;
            float waited = 0f;
            while (waited < 60f && !(!BinocularView.Active && Scares.IsSeen(head, false)))
            {
                waited += Time.deltaTime;
                yield return null;
            }
            if (waited >= 60f)
            {
                if (brain != null) brain.Scripted = false;
                Cast.ShowInGuestRoom(id);
                yield break;
            }

            // Turned round: right there. All at once, short and sharp.
            Scares.Cam.Dread = 0.7f;
            Scares.Cam.Shake(1f, 0.5f);
            Scares.Cam.Pulse(0.7f, 2.5f, 150f);
            if (Scares.Audio != null)
            {
                Scares.Audio.Stinger(StingerKind.Jolt, 1f);
                Scares.Audio.Heart = 0.9f;
            }
            // A resident: no camera lock, the player is free to look.
            yield return Wait(0.9f);
            Cast.SetTalking(id, true);
            yield return Lines(id, DialogueMode.Face, "Ne yapıyorsun sen burada?");
            Cast.SetTalking(id, false);
            yield return Lines(DialogueRunner.OperatorId, DialogueMode.Face, "...Geyiğe bakıyordum. Şerif bir geyik gördüğünü söyledi.");
            Cast.SetTalking(id, true);
            yield return Lines(id, DialogueMode.Face, "Geyik. Bu fırtınada.", "[Dürbüne bakıyor, sonra sana.] Ben buraya çıkarken hiçbir şey görmedim. Sen bakarken de bir şey yoktu orada.");
            Cast.SetTalking(id, false);
            yield return Wait(1f);
            Scares.Cam.Dread = 0f;
            if (Scares.Audio != null) Scares.Audio.Heart = 0f;
            yield return Lines(id, DialogueMode.Face, "[Bir süre daha sana bakıyor. Sonra dönüp basamaklardan aşağı iniyor.]");
            // Back to the guest room as soon as nobody watches.
            float hold = 0f;
            for (float t = 0f; t < 20f && hold < 0.5f; t += Time.deltaTime)
            {
                hold = Scares.IsSeen(body.transform.position + Vector3.up * 1.5f, false) ? 0f : hold + Time.deltaTime;
                yield return null;
            }
            if (brain != null) brain.Scripted = false;
            Cast.ShowInGuestRoom(id);
        }

        /// <summary>
        /// Morning jumpscare: a resident stands in the corridor right outside the shut radio-room
        /// door, facing it, perfectly still. The player opens the door onto them.
        /// </summary>
        protected IEnumerator NpcBehindRadioDoor(float giveUp = 150f)
        {
            Door door = Door.Find("radio");
            string id = Residents.FirstOrDefault(r => !IsEcho(r)) ?? Residents.FirstOrDefault();
            if (door == null || id == null || Cast == null || Scares == null) yield break;
            GameObject body = Cast.Body(id);
            if (body == null) yield break;
            door.SetOpenImmediate(false);
            var brain = body.GetComponent<ResidentBrain>();
            if (brain != null) brain.Scripted = true;
            var anchor = new GameObject("BehindDoorSpot").transform;
            anchor.SetPositionAndRotation(new Vector3(6.55f, 2.2f, 5.15f), Quaternion.LookRotation(Vector3.forward));
            if (brain != null) brain.Warp(anchor, false);
            else body.transform.SetPositionAndRotation(anchor.position, anchor.rotation);
            body.SetActive(true);
            Object.Destroy(anchor.gameObject);

            float waited = 0f;
            while (waited < giveUp && door.OpenAmount < 0.2f)
            {
                waited += Time.deltaTime;
                yield return null;
            }
            if (door.OpenAmount >= 0.2f)
            {
                Director.StartCoroutine(Scares.Hit(1f));
                Scares.Cam.Shake(1f, 1.4f);
                Scares.Cam.Dread = 0.45f;
                yield return Wait(1.1f);
                Cast.SetTalking(id, true);
                yield return Lines(id, DialogueMode.Face, "[Kapının tam önünde duruyor. Kıpırdamıyor.]", "Günaydın. Uyandığını duydum.");
                Cast.SetTalking(id, false);
                Scares.Cam.Dread = 0f;
            }
            if (brain != null) brain.Scripted = false;
            float hold = 0f;
            for (float t = 0f; t < 15f && hold < 0.5f; t += Time.deltaTime)
            {
                hold = Scares.IsSeen(body.transform.position + Vector3.up * 1.5f, false) ? 0f : hold + Time.deltaTime;
                yield return null;
            }
            Cast.ShowInGuestRoom(id);
        }

        private static bool behindYouDone;

        // A loaded checkpoint or a debug run starts a new session: once-per-run scares come back.
        static StoryDay() => SessionBoot.ResetStatics += ResetOnceScares;

        /// <summary>One-time scares are armed again for a new run (day one calls this).</summary>
        public static void ResetOnceScares()
        {
            behindYouDone = false;
            ResetQuietScares();
        }

        /// <summary>The ".direct" version of a line set (said to the player, not about them) when the speaker has one.</summary>
        protected string DirectKey(string id, string key)
        {
            var db = Game.Dialogue != null ? Game.Dialogue.Database : null;
            // Not every speaker has a direct version: look first, so a missing one is not logged.
            if (db == null || !db.TryGetSpeaker(id, out DialogueSpeaker speaker) || !speaker.TryGetEntry(key + ".direct", out _)) return key;
            return db.GetLines(id, key + ".direct", Tier(id), IsEcho(id)).Length > 0 ? key + ".direct" : key;
        }

        protected IEnumerator NpcSay(string id, string key, string other = null)
        {
            if (Cast != null) Cast.SetTalking(id, true);
            yield return Say(id, key, Tier(id), IsEcho(id), other);
            if (Cast != null) Cast.SetTalking(id, false);
        }

        protected IEnumerator Lines(string speakerId, DialogueMode mode, params string[] lines)
        {
            if (Game.Dialogue == null) yield break;
            yield return Game.Dialogue.SayLines(speakerId, lines, mode);
        }

        /// <summary>A line set said through the shut entrance (as someone else may be speaking it).</summary>
        protected IEnumerator SayThroughDoor(string id, string key, bool isEcho)
        {
            if (Game.Dialogue == null) yield break;
            yield return Game.Dialogue.SayTimed(id, key, Tier(id), isEcho);
        }

        /// <summary>Knocks at the entrance every few seconds until <paramref name="stop"/> says so.</summary>
        protected IEnumerator KnockWhileWaiting(System.Func<bool> stop, float every, float giveUp = 120f)
        {
            for (float t = 0f, next = every; t < giveUp && !stop(); t += Time.deltaTime)
            {
                if (t >= next)
                {
                    next += every;
                    PlayKnock();
                }
                yield return null;
            }
        }

        /// <summary>Someone talking through the shut entrance: the lines go on by themselves.</summary>
        protected IEnumerator NpcSayThroughDoor(string id, string key, string other = null)
        {
            if (Game.Dialogue == null) yield break;
            if (Cast != null) Cast.SetTalking(id, true);
            yield return Game.Dialogue.SayTimed(id, key, Tier(id), IsEcho(id), other);
            if (Cast != null) Cast.SetTalking(id, false);
        }

        protected IEnumerator LinesThroughDoor(string id, params string[] lines)
        {
            if (Game.Dialogue == null) yield break;
            if (Cast != null) Cast.SetTalking(id, true);
            yield return Game.Dialogue.SayLinesTimed(id, lines);
            if (Cast != null) Cast.SetTalking(id, false);
        }

        /// <summary>Starts a task that is not in the library (titles built at runtime) and waits for it.</summary>
        /// <summary>Waits for a task with a time limit; result is true if it was done in time.</summary>
        protected IEnumerator DoTaskWithin(string taskId, float seconds, Ref<bool> inTime)
        {
            inTime.Value = false;
            if (Game.Tasks == null) yield break;
            ActiveTask task = Game.Tasks.StartTask(taskId);
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                if (task == null || task.IsCompleted)
                {
                    inTime.Value = true;
                    yield break;
                }
                yield return null;
            }
            Game.Tasks.CancelTask(taskId);
        }

        // ------------------------------------------------------------------ the entrance

        protected void PlayKnock()
        {
            Door door = Door.Find(EntranceId);
            // Whoever stands at the door raises a hand to it; the raps come once the hand is there.
            GuestActing knocker = door != null ? KnockerAt(door) : null;
            if (knocker != null)
            {
                // The raps are the hand's: each one sounds when the knuckles meet the glass.
                if (!knocker.IsKnocking) knocker.Knock(door);
                return;
            }
            if (door != null && door.PlayKnock()) return;
            Vector3 at = door != null ? door.transform.position : (Game.Player != null ? Game.Player.transform.position : Vector3.zero);
            if (knockClip == null) knockClip = MakeKnock();
            AudioSource.PlayClipAtPoint(knockClip, at, 1f);
        }

        private static IEnumerator KnockAfter(Door door, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (door != null) door.PlayKnock();
        }

        /// <summary>Someone standing right outside the door, facing it (the one who would knock).</summary>
        private GuestActing KnockerAt(Door door)
        {
            if (Cast == null) return null;
            GuestActing best = null;
            float bestDistance = 2.2f;
            foreach (GuestActing acting in Object.FindObjectsByType<GuestActing>(FindObjectsSortMode.None))
            {
                if (acting == null || !acting.gameObject.activeInHierarchy) continue;
                Vector3 p = acting.transform.position;
                float side = door.SideOf(p);
                if (side > -0.1f || side < -2.4f) continue;
                Vector3 onDoor = door.OutsidePoint(p, 0f);
                float d = Vector3.Distance(new Vector3(p.x, 0f, p.z), new Vector3(onDoor.x, 0f, onDoor.z));
                Vector3 toDoor = onDoor - p;
                toDoor.y = 0f;
                if (toDoor.sqrMagnitude > 0.01f && Vector3.Dot(acting.transform.forward, toDoor.normalized) < 0.2f) continue;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = acting;
                }
            }
            return best;
        }

        /// <summary>
        /// Knock, knock: waits until the player comes to the entrance and looks through the glass.
        /// The door itself stays shut; it opens only if the player decides to let them in.
        /// </summary>
        protected IEnumerator AnswerDoor(string thought = null)
        {
            Door door = Door.Find(EntranceId);
            if (door != null) door.SetOpenImmediate(false);
            Door.SetVisitorWaiting(true);
            // The knock first, then the thought about it.
            PlayKnock();
            yield return Wait(1.1f);
            if (thought != null) yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, thought);
            else yield return Think("door.knocking");

            ActiveTask task = Game.Tasks != null ? Game.Tasks.StartTask("answer_door") : null;
            float knockAgain = 14f;
            while (task != null && !task.IsFinished)
            {
                knockAgain -= Time.deltaTime;
                if (knockAgain <= 0f)
                {
                    knockAgain = 14f;
                    PlayKnock();
                }
                yield return null;
            }
        }

        /// <summary>
        /// Someone inside leaves by the entrance: they walk up to the shut door, open it with their
        /// own hand, step out onto the porch, and the door swings shut behind them the moment they
        /// are through. Ends with them outside on the porch.
        /// </summary>
        protected IEnumerator LeaveThroughEntrance(string id)
        {
            Door door = Door.Find(EntranceId);
            GameObject body = Cast != null ? Cast.Body(id) : null;
            ResidentBrain brain = body != null ? body.GetComponent<ResidentBrain>() : null;
            Vector3 porch = Cast != null ? Cast.SpotPosition("door") : Vector3.zero;
            if (door == null || brain == null)
            {
                if (door != null) door.SetOpen(true);
                if (Cast != null) Cast.Show(id, "door");
                CloseEntrance();
                yield break;
            }
            brain.Scripted = true;
            brain.KeepEntranceShut = true;
            if (door.IsOpen) door.SetOpen(false);
            // Up to the door from inside, square to it.
            Vector3 handle = door.HandlePoint();
            Vector3 before = door.OutsidePoint(handle, -0.65f);
            if (UnityEngine.AI.NavMesh.SamplePosition(before, out UnityEngine.AI.NavMeshHit hit, 1.2f, UnityEngine.AI.NavMesh.AllAreas)) before = hit.position;
            yield return brain.Go(before, 1.1f, 0.12f, 40f);
            Vector3 toDoor = Flat(door.OutsidePoint(body.transform.position, 0f) - body.transform.position);
            for (float t = 0f; t < 0.3f; t += Time.deltaTime)
            {
                body.transform.rotation = Quaternion.Slerp(body.transform.rotation, Quaternion.LookRotation(toDoor), t / 0.3f);
                yield return null;
            }
            // His hand on the handle; then the door opens.
            GuestActing acting = Acting(id);
            if (acting != null) acting.TouchHandle(door, 1.1f);
            yield return Wait(0.45f);
            Door.EntranceHeldOpen = true;
            door.SetOpen(true);
            yield return Wait(0.5f);
            // Out across the porch (the "door" spot is right at the glass, where callers stand:
            // well past it); shut behind him the moment he is clear of the leaf.
            Vector3 away = door.OutsidePoint(porch, 2.2f);
            if (UnityEngine.AI.NavMesh.SamplePosition(away, out UnityEngine.AI.NavMeshHit awayHit, 1.5f, UnityEngine.AI.NavMesh.AllAreas)) away = awayHit.position;
            Director.StartCoroutine(brain.Go(away, 1.1f, 0.3f, 30f));
            for (float t = 0f; t < 20f && door.SideOf(body.transform.position) > -1.1f; t += Time.deltaTime) yield return null;
            CloseEntrance();
            for (float t = 0f; t < 8f && Vector3.Distance(Flat3(body.transform.position), Flat3(away)) > 0.6f; t += Time.deltaTime) yield return null;
        }

        private static Vector3 Flat3(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>Once a run: a reminder that the flashlight is there, with its key.</summary>
        protected IEnumerator FlashlightHint(string thought)
        {
            if (World.HasFlag("hint:flashlight") || (Flashlight.Instance != null && Flashlight.Instance.IsOn)) yield break;
            World.SetFlag("hint:flashlight");
            yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, thought + " [L ile aç/kapat]");
        }

        protected void CloseEntrance()
        {
            Door.EntranceHeldOpen = false;
            Door.SetVisitorWaiting(false);
            Door.ReleaseEntrance(this);
            Door door = Door.Find(EntranceId);
            if (door != null) door.SetOpen(false);
        }

        /// <summary>Opens the entrance for someone the player let in, waits until they are through, shuts it.</summary>
        protected IEnumerator LetIn(string id)
        {
            Door.SetVisitorWaiting(false);
            GameObject guest = Cast != null ? Cast.Body(id) : null;
            var guestBrain = guest != null ? guest.GetComponent<ResidentBrain>() : null;
            if (guestBrain != null) guestBrain.KeepEntranceShut = false;
            // They come in with what they carried: the waiting-at-the-door acting stops, the axe
            // (whoever came with one) stays in their hand. It never leaves their side after that.
            GuestActing acting = Acting(id);
            if (acting != null) acting.EndDoorWait();
            Door door = Door.Find(EntranceId);
            if (door != null) door.SetOpen(true);
            if (Cast != null) Cast.ShowInGuestRoom(id);
            GameObject body = Cast != null ? Cast.Body(id) : null;
            yield return WaitThroughEntrance(body, 25f);
            yield return Wait(0.6f);
            CloseEntrance();
        }

        /// <summary>True while the player is outside the tower (yard, porch, forest, roof excluded).</summary>
        protected bool PlayerOutside()
        {
            if (Game.Player == null) return false;
            Vector3 feet = Game.Player.transform.position;
            Door door = Door.Find(EntranceId);
            bool beyondDoor = door != null && door.SideOf(feet) < 0.3f;
            return beyondDoor && Yanki.Atmosphere.InteriorVolume.InsulationAt(feet + Vector3.up) < 0.5f;
        }

        /// <summary>Holds a door visit back until the player has come back inside.</summary>
        protected IEnumerator WaitUntilPlayerInside()
        {
            while (PlayerOutside()) yield return null;
        }

        /// <summary>
        /// Waits until someone coming in is past the entrance door (inside the tower). If they have
        /// not made it in time (stuck on the steps), they are moved just inside, but only while
        /// nobody is looking. The door is never shut on someone still outside it.
        /// </summary>
        protected IEnumerator WaitThroughEntrance(GameObject body, float giveUp)
        {
            Door door = Door.Find(EntranceId);
            if (body == null || door == null) yield break;
            Door.EntranceHeldOpen = true;
            if (!door.IsOpen) door.SetOpen(true);
            for (float t = 0f; t < giveUp; t += Time.deltaTime)
            {
                if (door.SideOf(body.transform.position) > 0.7f)
                {
                    Door.EntranceHeldOpen = false;
                    yield break;
                }
                yield return null;
            }
            Door.EntranceHeldOpen = false;
            Transform inside = Cast != null ? Cast.SpotPoint("entrance_inside") : null;
            if (inside == null) yield break;
            for (float t = 0f; t < 30f; t += Time.deltaTime)
            {
                if (Scares == null || !Scares.BodyInView(body)) break;
                yield return null;
            }
            var brain = body.GetComponent<ResidentBrain>();
            if (brain != null) brain.Warp(inside, false);
            else body.transform.position = inside.position;
            Debug.LogWarning("[Yanki] " + body.name + " did not make it through the entrance in time; moved inside unseen.");
        }

        /// <summary>Turned away: they stand a moment, then walk off into the trees and are gone.</summary>
        protected void SendAway(string id)
        {
            GameObject body = Cast != null ? Cast.Body(id) : null;
            if (body == null) return;
            // They leave carrying what they came with; only the door acting stops.
            var acting = body.GetComponent<GuestActing>();
            if (acting != null) acting.EndDoorWait();
            var brain = body.GetComponent<ResidentBrain>();
            Vector3 from = body.transform.position;
            Vector3 away = Quaternion.Euler(0f, Random.Range(-70f, 70f), 0f) * Vector3.back;
            Vector3 goal = from + away * Random.Range(28f, 40f);
            if (brain != null) brain.WalkAwayAndVanish(goal);
            else Cast.Hide(id);
        }

        // ------------------------------------------------------------------ radio calls

        /// <summary>
        /// A guest calls for help until the player answers at the radio. The player may ask up to two
        /// questions, then: invite to the tower, send them somewhere else, or cut the call.
        /// </summary>
        protected IEnumerator RadioCall(string id) => Scene(RadioCallScene(id));

        private IEnumerator RadioCallScene(string id)
        {
            if (string.IsNullOrEmpty(id)) yield break;
            World.MarkContacted(id);
            bool echo = IsEcho(id);

            // The set rings first; the thought (and the task) come once it has been heard.
            if (Scares != null) Scares.SoundAtAnchor(Yanki.Scenario.Scares.ScareSound.RadioCall, "radio_desk", 0.9f);
            yield return Wait(1.4f);
            // Said the first time; after that the ringing and the task are enough.
            if (!World.HasFlag("said:radio.incoming"))
            {
                World.SetFlag("said:radio.incoming");
                yield return Think("radio.incoming");
            }
            ActiveTask task = Game.Tasks != null ? Game.Tasks.StartTask("answer_radio") : null;
            float repeat = 4f;
            float ring = 3.5f;
            while (task != null && !task.IsFinished)
            {
                // The set calls out loud enough to be heard from the basement and the yard.
                ring -= Time.deltaTime;
                if (ring <= 0f)
                {
                    ring = 5.5f;
                    if (Scares != null) Scares.SoundAtAnchor(Yanki.Scenario.Scares.ScareSound.RadioCall, "radio_desk", 0.9f);
                }
                repeat -= Time.deltaTime;
                if (repeat <= 0f && Game.Dialogue != null && !Game.Dialogue.IsBusy)
                {
                    repeat = 16f;
                    Game.Dialogue.Bark(id, "bark.radio.repeat", DialogueTier.Trust, echo);
                }
                yield return null;
            }

            yield return Radio(id, "radio.call", DialogueTier.Trust, echo);
            yield return AwarenessOnRadio(id, echo);
            yield return HardToTrust(id, echo, true);

            // Up to two questions over the air. Everything said here, the Echo hears too.
            DialogueSpeaker speaker = Speaker(id);
            if (speaker != null && speaker.RadioQuestions.Count > 0)
            {
                var asked = new HashSet<int>();
                for (int round = 0; round < 2; round++)
                {
                    var labels = new List<string>();
                    var map = new List<int>();
                    for (int i = 0; i < speaker.RadioQuestions.Count; i++)
                    {
                        if (asked.Contains(i)) continue;
                        labels.Add(Quote(speaker.RadioQuestions[i].Question));
                        map.Add(i);
                    }
                    labels.Add(round == 0 ? "Soru sorma, karar ver" : "Yeter, karar ver");
                    var pick = new ChoiceResult();
                    yield return Choose(pick, round == 0 ? "Telsizdeki sese bir şey sorabilirsin. (" + (2 - round) + " soru hakkın var)" : "Bir soru daha sorabilirsin.", labels.ToArray());
                    if (pick.Index < 0 || pick.Index >= map.Count) break;
                    GuestQuestion q = speaker.RadioQuestions[map[pick.Index]];
                    asked.Add(map[pick.Index]);
                    World.broadcastFacts.Add(id + ":radioq" + map[pick.Index]);
                    yield return Lines(id, DialogueMode.Radio, echo ? q.Echo : q.Human);
                    if (round == 0) yield return AwarenessAfterRadioQuestion(id, echo);
                }
            }

            var choice = new ChoiceResult();
            yield return Choose(choice, "Telsizdeki ses yardım istiyor.", "Kuleye davet et", "Başka bir yer tarif et", "Telsizi kapat");
            switch (choice.Index)
            {
                case 0:
                    yield return Radio(id, "radio.invited", DialogueTier.Trust, echo);
                    World.AnswerRadio(id, RadioAnswer.Invited, false);
                    yield return AfterRadioThought(id);
                    break;
                case 1:
                    MarkTurnedAway(id, echo);
                    yield return Radio(id, "radio.directed", DialogueTier.Trust, echo);
                    // The Echo always follows the voice it heard; a real person sometimes finds the tower anyway.
                    World.AnswerRadio(id, RadioAnswer.Directed, echo || Random.value < 0.5f);
                    break;
                default:
                    MarkTurnedAway(id, echo);
                    yield return Radio(id, "radio.cut", DialogueTier.Trust, echo);
                    World.AnswerRadio(id, RadioAnswer.Cut, echo || Random.value < 0.35f);
                    break;
            }
            // Someone downstairs heard it too, and comes running.
            yield return RadioAftermath(id, choice.Index == 0);
        }

        /// <summary>
        /// Now and then (not after every call) a thought about this caller in particular: something
        /// they said, or did not say. Each one at most once a run.
        /// </summary>
        private IEnumerator AfterRadioThought(string id)
        {
            if (Random.value < 0.4f) yield break;
            DialogueSpeaker speaker = Speaker(id);
            if (speaker == null || !speaker.TryGetEntry("thought.radio.after", out DialogueEntry entry)) yield break;
            string[] pool = entry.Resolve(DialogueTier.Trust, false);
            var fresh = new List<int>();
            for (int i = 0; i < pool.Length; i++) if (!World.HasFlag("said:radio.after:" + id + ":" + i)) fresh.Add(i);
            if (fresh.Count == 0) yield break;
            int pick = fresh[Random.Range(0, fresh.Count)];
            World.SetFlag("said:radio.after:" + id + ":" + pick);
            yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, pool[pick]);
        }

        /// <summary>
        /// Everyone due at the door today knocks, one after another. From day 2 there is always at
        /// least one: strangers who never called walk up on their own (who, and when, differs each
        /// run). Result: how many were let in.
        /// </summary>
        protected IEnumerator DoorVisitsDue(Ref<int> admittedCount = null)
        {
            if (admittedCount != null) admittedCount.Value = 0;
            if (!World.HasFlag("walkups:" + World.day))
            {
                World.SetFlag("walkups:" + World.day);
                World.PlanWalkUps(new System.Random(Random.Range(1, int.MaxValue)));
            }
            List<PendingVisit> due = World.VisitsDue();
            for (int i = 0; i < due.Count; i++)
            {
                PendingVisit visit = due[i];
                World.ResolveVisit(visit.id);
                NpcRecord record = World.Get(visit.id);
                if (record != null && (record.IsResident || record.status == NpcStatus.Dead)) continue;

                // Never one straight after another: the last one has to be gone up the path (or
                // inside) and the yard quiet for a while before the next one walks up.
                if (i > 0) yield return Wait(Random.Range(22f, 32f));
                var admitted = new Ref<bool>();
                yield return DoorVisit(visit.id, visit.invited, admitted, visit.impostor, visit.returning,
                    i > 0 ? "[Kapı yine çalıyor. Dışarıda biri daha var.]" : null);
                if (admitted.Value && admittedCount != null) admittedCount.Value++;
            }
        }

        // ------------------------------------------------------------------ visits

        /// <summary>
        /// Someone at the door. The player looks at them through the glass, may ask ONE question
        /// (the guest's five, or the breath on the glass), hears them out, then opens the door or
        /// leaves it shut. Result: true if they were admitted.
        /// </summary>
        protected IEnumerator DoorVisit(string id, bool invited, Ref<bool> admitted, bool forceEcho = false, bool returning = false,
                                        string knockThought = null)
            => Scene(DoorVisitScene(id, invited, admitted, forceEcho, returning, knockThought));

        private IEnumerator DoorVisitScene(string id, bool invited, Ref<bool> admitted, bool forceEcho, bool returning,
                                           string knockThought)
        {
            admitted.Value = false;
            if (string.IsNullOrEmpty(id)) yield break;
            // Whether they spoke on the radio before coming: decides which door questions make sense.
            bool calledFirst = World.WasBroadcast(id, "radio.call");
            World.MarkContacted(id);
            bool echo = forceEcho || IsEcho(id);

            // They walk up the path out of the snow (never appear on the porch), then knock.
            yield return WalkUpToDoor(id);
            if (Cast != null)
            {
                Cast.SetBreath(id, !echo);
                Cast.SetProps(id, true);
            }
            GuestActing acting = Acting(id);
            if (acting != null) acting.BeginDoorWait(DoorIdleOf(id, echo));
            yield return AnswerDoor(knockThought);
            if (Cast != null) Cast.SetTalking(id, true);

            if (World.HasFlag("roofKnock:" + id))
            {
                // Back from the roof the way nobody could come back.
                World.ClearFlag("roofKnock:" + id);
                yield return RoofQuestions(id);
            }

            if (returning)
            {
                // Turned away before, here anyway. The real person, or the voice the Echo learned?
                yield return Lines(id, DialogueMode.Face, echo
                    ? "Tarif ettiğin yer... kapalıydı. Ben de sesini takip ettim. Senin sesini."
                    : "Tarif ettiğin yere gittim. Kimse yoktu, kapı kilitliydi. Başka gidecek yerim yok.");
                yield return Think("door.returning");
            }
            else if (invited) yield return Say(id, "bark.door.knock", DialogueTier.Trust, echo);
            else yield return Say(id, "door.uninvited", DialogueTier.Trust, echo);
            // What they make of being kept at the glass: puzzled early on, wary later, knowing at the end.
            if (!returning) yield return AwarenessAtDoor(id, echo);
            if (!returning) yield return HardToTrust(id, echo, false);

            yield return AskThroughGlass(id, echo, calledFirst);
            if (Random.value < 0.55f) yield return GuestAsksPlayer(id);

            // The tower holds four: a fifth only comes in if someone goes out.
            var swapOut = new Ref<string>();
            var full = new Ref<bool>();
            yield return FullTowerChoice(id, swapOut, full);
            var decision = new ChoiceResult();
            if (!string.IsNullOrEmpty(swapOut.Value)) decision.Index = 0;
            else if (full.Value) decision.Index = 1;
            else yield return Choose(decision, Name(id) + " camın ardında bekliyor.", "Kapıyı aç, içeri al", "Kapıyı açma");
            if (decision.Index == 0)
            {
                yield return Say(id, "door.accepted", DialogueTier.Trust, echo);
                if (forceEcho) World.echoId = id;
                World.AddResident(id, echo);
                Yanki.UI.Journal.Add(id, "event", "Kuleye aldım.");
                admitted.Value = true;
                if (Cast != null) Cast.SetTalking(id, false);
                yield return LetIn(id);
                // Their likeness for the notebook, while they are standing here (kept if they die).
                Yanki.UI.PortraitSketch.Ensure(id);
                // Came in with an axe and kept it: something to ask about tonight.
                GuestActing carried = Acting(id);
                if (carried != null && carried.HasAxe) World.AddSighting(id, "axe");
                if (!World.HasFlag("rules.shown"))
                {
                    World.SetFlag("rules.shown");
                    yield return Wait(1.5f);
                    yield return Yanki.UI.RulesCard.Show("MİSAFİR GELİRSE", HouseRules,
                        "Kapının iç yüzüne raptiyelenmiş bir kâğıt. Thomas'ın el yazısı.   [E] devam");
                }
                if (!World.HasFlag(Yanki.UI.Journal.UnlockedFlag))
                {
                    // From the first guest on, the operator keeps notes on who is in the tower.
                    World.SetFlag(Yanki.UI.Journal.UnlockedFlag);
                    Director.StartCoroutine(Yanki.UI.KeyPrompt.WaitFor(UnityEngine.InputSystem.Key.J, "[J]  Defter: kimler var, ne biliyorum"));
                }
                Director.StartCoroutine(BarkWhenNear(id, "arrival", 4f, 120f));
                // The one sent out for them: outside the glass, after a cut.
                if (!string.IsNullOrEmpty(swapOut.Value)) yield return ReplacedAtDoor(swapOut.Value);
            }
            else
            {
                yield return Say(id, "door.rejected", DialogueTier.Trust, echo);
                World.Reject(id, echo);
                MarkTurnedAway(id, echo);
                if (echo) ReassignEcho(id);
                else
                {
                    World.deathsCausedCount++;
                    World.SetFlag("rejected:" + id);
                }
                if (Cast != null) Cast.SetTalking(id, false);
                CloseEntrance();
                SendAway(id);
            }
        }

        /// <summary>
        /// One question, no more. Most answers sound the same from the Echo (it repeats what it
        /// heard on the radio); one question per guest asks for something small and concrete that
        /// only the real person can know. The breath on the glass is always there as a sixth option,
        /// but the storm makes it hard to read.
        /// </summary>
        protected IEnumerator AskThroughGlass(string id, bool echo, bool calledFirst = false)
        {
            DialogueSpeaker speaker = Speaker(id);
            // Only what the player could know: radio questions for someone who called first,
            // the door-only ones for someone who walked up unannounced. One telling question each.
            var questions = new List<GuestQuestion>();
            if (speaker != null)
            {
                foreach (GuestQuestion q in speaker.DoorQuestions)
                {
                    if (q.When == "radio" && !calledFirst) continue;
                    if (q.When == "door" && calledFirst) continue;
                    questions.Add(q);
                }
                if (questions.Count(q => q.Telling) > 1)
                {
                    GuestQuestion keep = questions.FirstOrDefault(q => q.Telling && q.When == (calledFirst ? "radio" : "door"))
                                         ?? questions.First(q => q.Telling);
                    questions.RemoveAll(q => q.Telling && q != keep);
                }
                while (questions.Count > 5)
                {
                    int drop = questions.FindLastIndex(q => !q.Telling && q.When == null);
                    questions.RemoveAt(drop >= 0 ? drop : questions.Count - 1);
                }
            }
            var labels = new List<string>();
            foreach (GuestQuestion q in questions) labels.Add(Quote(q.Question));
            labels.Add("Cama yaklaşmasını, nefes vermesini iste");
            labels.Add("Hiçbir şey sorma");

            var pick = new ChoiceResult();
            yield return Choose(pick, "Tek bir soru sorabilirsin. Dikkatli seç.", labels.ToArray());
            int count = questions.Count;
            GuestActing acting = Acting(id);
            if (pick.Index >= 0 && pick.Index < count)
            {
                GuestQuestion q = questions[pick.Index];
                // They do what the answer says (lift the hands, look back at the trees...) as they say it.
                string act = echo ? q.EchoAct : q.Act;
                if (acting != null && !string.IsNullOrEmpty(act)) acting.Perform(act);
                yield return Lines(id, DialogueMode.Face, echo ? q.Echo : q.Human);
                if (acting != null) acting.EndPerform();
                yield return AwarenessAfterQuestion(id, echo);
            }
            else if (pick.Index == count)
            {
                if (acting != null) acting.Perform("lean_in");
                yield return Lines(id, DialogueMode.Face, "[Cama yaklaşır. Yüzü camdan bir karış uzakta.]");
                bool windy = Game.Weather != null && Random.value < 0.35f;
                string seen = echo
                    ? (windy ? "[Rüzgâr camı dövüyor. Buğu var mı, yok mu... emin olamıyorsun.]" : "[Cam temiz kalıyor. Hiç buğulanmıyor. Ya da rüzgâr hemen alıyor.]")
                    : (windy ? "[Rüzgâr camı dövüyor. Buğu var mı, yok mu... emin olamıyorsun.]" : "[Camda küçük, beyaz bir buğu. Hemen siliniyor.]");
                yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, seen);
                if (acting != null) acting.EndPerform();
            }
        }

        /// <summary>
        /// The door-acting component of a visitor (knocking, waiting, answering with the hands).
        /// Anyone with an animated body gets one when first needed, whether or not they carry props.
        /// </summary>
        protected GuestActing Acting(string id)
        {
            GameObject body = Cast != null ? Cast.Body(id) : null;
            if (body == null) return null;
            GuestActing acting = body.GetComponent<GuestActing>();
            if (acting == null && body.GetComponent<Animator>() != null) acting = body.AddComponent<GuestActing>();
            return acting;
        }

        private string DoorIdleOf(string id, bool echo)
        {
            DialogueSpeaker speaker = Speaker(id);
            // The Echo never fidgets: it stands still and looks at the glass.
            if (echo) return "stare";
            return speaker != null ? speaker.DoorIdle : null;
        }

        /// <summary>
        /// The visitor comes up the path from far down the slope, out of the snow, and stops on the
        /// porch. Where they start is never in view (fog and distance hide them until they are
        /// figures walking up). If they get stuck on the way, they are put on the porch only while
        /// nobody is looking.
        /// </summary>
        protected IEnumerator WalkUpToDoor(string id, string spotName = "door", Vector3? from = null)
        {
            if (Cast == null) yield break;
            // Nobody comes to the door while the player is out there with them: the knock is
            // answered from inside, through the glass.
            if (spotName == "door") yield return WaitUntilPlayerInside();
            GameObject body = Cast.Body(id);
            Transform spot = Cast.SpotPoint(spotName);
            if (body == null || spot == null)
            {
                Cast.Show(id, spotName);
                yield break;
            }
            // Whoever comes to the door can knock on it (the acting is what raises the hand).
            Acting(id);
            var brain = body.GetComponent<ResidentBrain>();
            Vector3 door = spot.position;
            bool alreadyClose = body.activeSelf && Vector3.Distance(body.transform.position, door) < 30f;
            if (brain != null) brain.KeepEntranceShut = true;
            if (brain == null || alreadyClose)
            {
                Cast.Show(id, spotName);
                for (float t = 0f; t < 25f && brain != null && Vector3.Distance(body.transform.position, door) > 0.6f; t += Time.deltaTime) yield return null;
                yield break;
            }

            Vector3 start = from ?? ApproachPoint(door);
            Cast.Show(id, spotName);
            brain.Scripted = true;
            brain.KeepEntranceShut = true;
            var agent = body.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (agent != null)
            {
                agent.enabled = true;
                agent.Warp(start);
            }
            body.transform.SetPositionAndRotation(start, Quaternion.LookRotation(Flat(door - start)));
            yield return brain.Go(door, 1.3f, 0.25f, 90f);

            // Stuck somewhere: finish the walk only while unseen.
            for (float t = 0f; t < 20f && Vector3.Distance(body.transform.position, door) > 1.2f; t += Time.deltaTime)
            {
                if (Scares == null || !Scares.IsSeen(body.transform.position + Vector3.up * 1.5f)) break;
                yield return null;
            }
            brain.Warp(spot, false);
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.forward;
        }

        /// <summary>A point down the slope, out of sight, from which the walk up to the door is believable.</summary>
        protected Vector3 ApproachPoint(Vector3 door)
        {
            Vector3 best = door + Vector3.back * 40f;
            float bestScore = float.NegativeInfinity;
            Vector3 player = Game.Player != null ? Game.Player.transform.position : door;
            for (int i = 0; i < 24; i++)
            {
                // Mostly from the road side (south), sometimes from the trees on either flank.
                float angle = Random.Range(-75f, 75f) + (i % 4 == 3 ? 180f : 0f);
                float radius = Random.Range(34f, 48f);
                Vector3 p = door + Quaternion.Euler(0f, angle, 0f) * Vector3.back * radius;
                if (!UnityEngine.AI.NavMesh.SamplePosition(p, out UnityEngine.AI.NavMeshHit hit, 6f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                var path = new UnityEngine.AI.NavMeshPath();
                if (!UnityEngine.AI.NavMesh.CalculatePath(hit.position, door, UnityEngine.AI.NavMesh.AllAreas, path)
                    || path.status != UnityEngine.AI.NavMeshPathStatus.PathComplete) continue;
                bool seen = Scares != null && Scares.IsSeen(hit.position + Vector3.up * 1.5f);
                float score = Vector3.Distance(hit.position, player) - (seen ? 100f : 0f) - Mathf.Abs(angle) * 0.05f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = hit.position;
                }
            }
            return best;
        }

        /// <summary>The guest asks the player something; three answers, and the answer is remembered.</summary>
        protected IEnumerator GuestAsksPlayer(string id)
        {
            DialogueSpeaker speaker = Speaker(id);
            if (speaker == null || speaker.Asks.Count == 0) yield break;
            var fresh = new List<int>();
            // Questions about the nights here wait until they have spent one in the tower.
            NpcRecord asker = World.Get(id);
            bool firstDay = asker == null || asker.arrivalDay >= World.day;
            for (int i = 0; i < speaker.Asks.Count; i++)
            {
                if (World.HasFlag("asked:" + id + ":" + i)) continue;
                string q = (speaker.Asks[i].Question ?? "").ToLowerInvariant();
                if (firstDay && (q.Contains("gece") || q.Contains("dün"))) continue;
                fresh.Add(i);
            }
            if (fresh.Count == 0) yield break;
            int index = fresh[Random.Range(0, fresh.Count)];
            World.SetFlag("asked:" + id + ":" + index);
            GuestAsk ask = speaker.Asks[index];

            yield return Lines(id, DialogueMode.Face, ask.Question);
            var labels = new List<string>();
            foreach (string a in ask.Answers) if (!string.IsNullOrEmpty(a)) labels.Add(Quote(a));
            if (labels.Count == 0) yield break;
            var pick = new ChoiceResult();
            yield return Choose(pick, Name(id) + " cevap bekliyor.", labels.ToArray());
            int chosen = Mathf.Clamp(pick.Index, 0, labels.Count - 1);
            if (!string.IsNullOrEmpty(ask.Replies[chosen])) yield return Lines(id, DialogueMode.Face, ask.Replies[chosen]);
            NpcRecord record = World.Get(id);
            if (record != null) record.suspicion = Mathf.Clamp(record.suspicion + ask.Suspicion[chosen], 0, 2);
        }

        protected DialogueSpeaker Speaker(string id)
        {
            DialogueDatabase db = Game.Dialogue != null ? Game.Dialogue.Database : null;
            return db != null && db.TryGetSpeaker(id, out DialogueSpeaker speaker) ? speaker : null;
        }

        private static string Quote(string text) => string.IsNullOrEmpty(text) || text.StartsWith("\"") || text.StartsWith("[") ? text : "\"" + text + "\"";

        private IEnumerator BarkWhenNear(string id, string key, float distance, float timeout)
        {
            for (float t = 0f; t < timeout; t += Time.deltaTime)
            {
                GameObject body = Cast != null ? Cast.Body(id) : null;
                if (body == null || !body.activeInHierarchy) yield break;
                // Hidden somewhere (gone missing), or behind a wall: not a word through it.
                if (IsMissing(id) || (Scares != null && !Scares.BodyInView(body))) { yield return null; continue; }
                if (Game.Player != null && Vector3.Distance(Game.Player.transform.position, body.transform.position) < distance)
                {
                    if (Game.Dialogue != null) Game.Dialogue.Bark(id, key, Tier(id), IsEcho(id));
                    yield break;
                }
                yield return null;
            }
        }

        /// <summary>The Echo was turned away: it comes back later as someone who has not called yet.</summary>
        protected void ReassignEcho(string oldId)
        {
            string next = World.NextVisitor();
            if (!string.IsNullOrEmpty(next)) World.echoId = next;
            World.SetFlag("echoReturning");
        }

        // ------------------------------------------------------------------ residents

        /// <summary>Talk to each resident in the guest room: a task per person, then questions.</summary>
        protected IEnumerator InterrogationRound()
        {
            foreach (string id in Residents)
            {
                NpcRecord record = World.Get(id);
                bool fresh = record != null && World.day - record.arrivalDay <= 1;
                bool seenDoingSomething = World.SightingsOf(id).Any();
                if (!fresh && !seenDoingSomething) continue;
                yield return DoTemp("talk_" + id, "Misafirhanede " + Name(id) + " ile konuş", TaskCompletion.Interact, "npc_" + id, 1, 10f);
                yield return Interrogate(id);
            }
        }

        /// <summary>
        /// End of every day with someone staying: one by one, before bed, each resident is
        /// questioned (a task to go to them, then the questions), and only then the decision:
        /// send one of them out into the night, or nobody. Then bed.
        /// </summary>
        protected IEnumerator EveningRound(bool forcedExpel = false)
        {
            // Dr. Ashdown gets through every run, before the night.
            yield return ClaireContactIfDue();
            // One at a time against the wall, then all of them in a row and the decision.
            yield return EveningLineup(forcedExpel);
        }

        /// <summary>
        /// All day long, now and then, one of the residents comes to find the player: walks up,
        /// stands too close, and asks something (or says something odd). Runs in the background
        /// from PlaceResidents until the day changes; never interrupts other dialogue.
        /// </summary>
        private IEnumerator ResidentsSeekPlayer(int day)
        {
            yield return new WaitForSeconds(Random.Range(70f, 110f));
            while (World != null && World.day == day)
            {
                List<string> residents = Residents;
                bool free = Game.Dialogue != null && !Game.Dialogue.IsBusy && !InScene && !BinocularView.Active
                            && Game.Player != null && !Game.Player.IsLookLocked;
                if (residents.Count > 0 && free && Cast != null)
                {
                    string id = residents[Random.Range(0, residents.Count)];
                    GameObject body = Cast.Body(id);
                    var brain = body != null ? body.GetComponent<ResidentBrain>() : null;
                    Vector3 player = Game.Player.transform.position;
                    bool indoors = Yanki.Atmosphere.InteriorVolume.InsulationAt(player) > 0.3f;
                    Door radio = Door.Find("radio");
                    bool shutIn = radio != null && radio.OpenAmount < 0.1f && radio.SideOf(player) > 0.3f
                                  && Mathf.Abs(player.y - 0.95f - radio.FramePosition.y) < 1.2f;
                    if (brain != null && !brain.Scripted && shutIn && Random.value < 0.55f)
                    {
                        // The operator is shut in the radio room: they come and knock instead.
                        yield return KnockAtRadioDoor(id, brain, radio);
                    }
                    else if (brain != null && !brain.Scripted && indoors && Mathf.Abs(body.transform.position.y - (player.y - 0.875f)) < 1.5f)
                    {
                        brain.Scripted = true;
                        yield return brain.Go(player, 1.1f, 1.1f, 25f, () => Game.Dialogue.IsBusy);
                        if (!Game.Dialogue.IsBusy && Vector3.Distance(body.transform.position, Game.Player.transform.position) < 2.5f)
                        {
                            Vector3 to = Game.Player.transform.position - body.transform.position;
                            to.y = 0f;
                            if (to.sqrMagnitude > 0.01f) body.transform.rotation = Quaternion.LookRotation(to);
                            NpcRecord record = World.Get(id);
                            if (Random.value < 0.6f && Speaker(id) != null && Speaker(id).Asks.Count > 0) yield return GuestAsksPlayer(id);
                            else if (Game.Dialogue != null) Game.Dialogue.Bark(id, IsEcho(id) && Random.value < 0.5f ? "bark.echo.slip" : "bark.idle", Tier(id), IsEcho(id));
                        }
                        brain.Scripted = false;
                        if (brain.isActiveAndEnabled) brain.WalkHome();
                    }
                }
                yield return new WaitForSeconds(Random.Range(90f, 150f));
            }
        }

        /// <summary>"Who do you take with you?" Result: companion id or null (alone, or they refused).</summary>
        protected IEnumerator CompanionChoice(Ref<string> companion)
        {
            companion.Value = null;
            // Someone missing is looked for first; nobody missing, busy or dead is offered.
            yield return FinishSearchFirst();
            List<string> residents = AvailableResidents;
            if (residents.Count == 0) yield break;

            var options = residents.Select(Name).ToList();
            options.Add("Yalnız git");
            var choice = new ChoiceResult();
            yield return Choose(choice, "Kimi yanına alıyorsun?", options.ToArray());
            if (choice.Index < 0 || choice.Index >= residents.Count) yield break;

            string id = residents[choice.Index];
            if (!Available(id)) yield break;
            // They come over first; the answer is said face to face, not across the tower.
            yield return BringToPlayer(id);
            NpcRecord record = World.Get(id);
            if (record != null && record.suspicion >= 2 && !record.isEcho)
            {
                yield return NpcSay(id, "companion.refuse");
                StopFollowing(id);
                yield break;
            }

            yield return NpcSay(id, "companion.accept");
            companion.Value = id;
            World.SetFlag("event:companion:" + id + ":" + World.day);
        }

        /// <summary>Optionally (or forcibly) send one resident out of the tower.</summary>
        protected IEnumerator ExpelChoice(bool forced, Ref<string> deferBanish = null)
        {
            List<string> residents = Residents;
            if (residents.Count == 0) yield break;

            var options = residents.Select(Name).ToList();
            if (!forced) options.Add("Kimseyi gönderme");
            var choice = new ChoiceResult();
            yield return Choose(choice, forced ? "Biri bu gece kuleden gitmek zorunda." : "Bu gece birini kuleden gönderecek misin?", options.ToArray());
            if (choice.Index < 0 || choice.Index >= residents.Count) yield break;

            string id = residents[choice.Index];
            yield return NpcSay(id, "expel.plea");
            if (!forced)
            {
                var confirm = new ChoiceResult();
                yield return Choose(confirm, Name(id) + " kuleden gidecek.", "Gönder", "Vazgeç");
                if (confirm.Index != 0) yield break;
            }

            yield return NpcSay(id, "expel.reaction");
            bool echo = IsEcho(id);
            World.Expel(id);
            if (echo) ReassignEcho(id);
            // Whoever demanded it got their way; whoever was ignored remembers.
            if (deferBanish != null)
            {
                deferBanish.Value = id;
                yield break;
            }
            // A cut to the entrance: they are outside it, begging, and then they are gone for good.
            string other = Residents.FirstOrDefault(r => r != id);
            yield return BanishedAtDoor(id, other);
        }

        // Thomas's list: the rules DeathPolicy enforces, put the way someone who survived them would.
        private static readonly string[] HouseRules =
        {
            "Yalnız kalma. Bu kulede kimsesiz geçen günler sayılı. Şerif bile bunu bilir.",
            "İçeri aldığın biri o olabilir. İlk iki gün sessizdir. Üçüncü günden sonra yerleşir.",
            "Yerleşmiş olanı yanına alıp oduna, bodruma, jeneratöre inme. Seni orada alır.",
            "Kulede onunla baş başa kalacaksan gözünü kapama.",
            "Her akşam herkesle tek tek konuş. Bir kişiyi kapı dışarı edebilirsin. Ama gönderdiğin her masum senin hesabına yazılır."
        };

        // ------------------------------------------------------------------ suspicion

        private static readonly List<string> SightingKeys = new List<string> { "window", "bag", "radio", "basement", "axe", "bite", "watching", "whisper" };

        private static readonly Dictionary<string, string> SightingQuestions = new Dictionary<string, string>
        {
            { "window", "\"Gece pencerenin önünde kiminle konuşuyordun?\"" },
            { "bag", "\"O çantada ne var?\"" },
            { "radio", "\"Telsizin frekansını neden değiştirdin?\"" },
            { "basement", "\"Bodrumda ne işin vardı?\"" },
            { "axe", "\"O baltayı neden yanından ayırmıyorsun?\"" },
            { "bite", "\"Kolundaki o yara ne?\"" },
            { "watching", "\"Bugün neden durmadan beni izliyordun?\"" },
            { "whisper", "\"Ben yaklaşınca fısıldaşmayı kestiniz. Ne konuşuyordunuz?\"" }
        };

        /// <summary>
        /// The player confronts a resident with what they saw. A human gives the true (often
        /// innocent) reason; the Echo deflects. The answer alone rarely settles it.
        /// </summary>
        private IEnumerator SightingAnswer(string id, string behaviour)
        {
            bool echo = IsEcho(id);
            string line;
            switch (behaviour)
            {
                case "window": line = echo ? "Pencere mi? Uyuyordum ben. Sen de mi rüya gördün?" : "[Gözlerini kaçırır.] Babamla... yani, dışarıdan bir ses babam gibi. Cevap vermedim. Bu sefer vermedim."; break;
                case "bag": line = echo ? "Kişisel eşyalar. Herkesin vardır, değil mi?" : "İnsülin. Soğukta durmalı. Kapının dibi bu kulenin en soğuk yeri."; break;
                case "radio": line = echo ? "Frekans mı? Dokunmadım. Belki sen dokundun." : "Kayıt alıyorum. Sinyal her gece aynı saatte geliyor. Bunu bilmen lazım."; break;
                case "basement": line = echo ? "Jeneratörü kontrol ediyordum. Birinin etmesi lazım." : "O jeneratörü yetmişlerde ben taşıdım buraya. Sesini tanırım. Bir terslik vardı."; break;
                case "axe": line = echo ? "Balta mı? Sen de bir tane al bence." : "Altmış iki yılında kapıyı birine açtım. Bir daha baltasız uyumam."; break;
                case "watching": line = echo ? "İzlemek mi? Sana bakıyordum, evet. Yüzünü ezberliyorum. Ne olur ne olmaz." : "Çünkü korkuyorum. Burada kapıyı sen açıyorsun. Kimi içeri alacağına sen karar veriyorsun. Seni izlemeyip neyi izleyeyim?"; break;
                case "whisper": line = echo ? "Fısıltı mı? Ben kimseyle konuşmadım. Belki duvarlardır. Bu kulede duvarlar çok konuşuyor." : "[Yutkunur.] Senden şüpheleniyorduk. Bu kadar sakin olman tuhaf geliyor. Kusura bakma. Ama sen de bize aynı gözle bakıyorsun."; break;
                default: line = echo ? "Kedi tırmaladı. Eskiden." : "Otostopçu ısırdı. Kızımın adını biliyordu. Bunu sadece telsizde söylemiştim."; break;
            }
            if (Cast != null) Cast.SetTalking(id, true);
            yield return Lines(id, DialogueMode.Face, line);
            if (Cast != null) Cast.SetTalking(id, false);
            NpcRecord record = World.Get(id);
            if (record != null && record.suspicion < 2) record.suspicion++;
        }

        /// <summary>
        /// One of the residents, standing in the yard and staring up at the guest-room windows, while
        /// the same person sits inside. Then it knocks, begging to be let in.
        /// </summary>
        protected IEnumerator DoubleInYard(string id)
        {
            var clone = new Ref<GameObject>();
            var seenInYard = new Ref<bool>();
            yield return DoubleWalksToDoor(id, clone, seenInYard);
            if (clone.Value != null) Object.Destroy(clone.Value);
        }

        /// <summary>
        /// A copy of a resident (the real one is inside) comes out of the trees, crosses the yard,
        /// climbs the porch steps and stops outside the entrance glass, facing in. Seen in the yard
        /// it is only something odd; it is not a scare until it is face to face through the glass.
        /// </summary>
        protected IEnumerator DoubleWalksToDoor(string id, Ref<GameObject> clone, Ref<bool> seenInYard)
        {
            clone.Value = null;
            seenInYard.Value = false;
            if (Cast == null || Scares == null || !Scares.TryAnchor("yard_double", out Transform spot)) yield break;
            GameObject body = Cast.Body(id);
            Transform door = Cast.SpotPoint("door");
            if (body == null || door == null) yield break;
            GameObject twin = Object.Instantiate(body, spot.position, Quaternion.LookRotation(Flat(door.position - spot.position)));
            twin.name = "Double_" + id;
            foreach (Collider c in twin.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            foreach (MonoBehaviour b in twin.GetComponentsInChildren<MonoBehaviour>()) b.enabled = false;
            twin.SetActive(true);
            clone.Value = twin;
            var animator = twin.GetComponent<Animator>();
            var agent = twin.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (agent != null)
            {
                agent.enabled = true;
                if (UnityEngine.AI.NavMesh.SamplePosition(spot.position, out UnityEngine.AI.NavMeshHit onMesh, 3f, UnityEngine.AI.NavMesh.AllAreas)) agent.Warp(onMesh.position);
            }

            // Stands in the snow looking up at the windows for a while: the player may notice it,
            // or not. A whisper from the yard says where to look.
            var seen = new Ref<bool>();
            yield return Scares.WaitUntilSeen(spot.position + Vector3.up * 1.6f, ScareSound.Whisper, "day6.double.hint", seen, 30f, false);
            seenInYard.Value = seen.Value;
            if (seen.Value) yield return Wait(1.6f);

            // Walks to the porch and up the steps to the door, at an ordinary pace.
            if (agent != null && agent.enabled && agent.isOnNavMesh)
            {
                agent.isStopped = false;
                agent.speed = 1.05f;
                agent.stoppingDistance = 0.1f;
                agent.SetDestination(door.position);
                for (float t = 0f; t < 45f; t += Time.deltaTime)
                {
                    if (animator != null && animator.runtimeAnimatorController != null) animator.SetFloat("Speed", agent.velocity.magnitude);
                    if (!agent.pathPending && agent.remainingDistance < 0.2f) break;
                    yield return null;
                }
                agent.ResetPath();
            }
            if (animator != null && animator.runtimeAnimatorController != null) animator.SetFloat("Speed", 0f);
            // Not seen getting there: it is simply there, facing the glass.
            if (agent != null && agent.enabled) agent.Warp(door.position);
            twin.transform.SetPositionAndRotation(door.position, door.rotation);
        }

        /// <summary>
        /// Waits until the player is indoors by the entrance and sees the face through the glass:
        /// then the scare. Result: false if it gave up (the player never came to the door).
        /// </summary>
        protected IEnumerator FaceThroughTheGlass(GameObject twin, Ref<bool> faced, float giveUp = 120f)
        {
            faced.Value = false;
            Door entrance = Door.Find(EntranceId);
            if (twin == null || entrance == null || Scares == null || Game.Player == null) yield break;
            var animator = twin.GetComponent<Animator>();
            Transform head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            System.Func<Vector3> face = () => head != null ? head.position : twin.transform.position + Vector3.up * 1.6f;
            float lookedFor = 0f;
            for (float t = 0f; t < giveUp; t += Time.deltaTime)
            {
                Vector3 player = Game.Player.transform.position;
                bool inside = entrance.SideOf(player) > 0.2f && Vector3.Distance(player, entrance.FramePosition) < 6f;
                bool looking = inside && Scares.InView(face(), false, 0.15f);
                lookedFor = looking ? lookedFor + Time.deltaTime : 0f;
                if (lookedFor > 0.2f)
                {
                    faced.Value = true;
                    break;
                }
                yield return null;
            }
            if (!faced.Value) yield break;
            if (Scares.Audio != null)
            {
                Scares.Audio.Stinger(StingerKind.Big, 1f);
                Scares.Audio.Heart = 0.95f;
            }
            Scares.Cam.Pulse(0.75f, 4f, 150f);
            Scares.Cam.Shake(0.4f, 0.35f);
            Scares.Cam.Dread = 0.6f;
            entrance.PlayKnock(1f);
            yield return Wait(1.2f);
        }

        /// <summary>Waking up: a resident stands in the doorway of the radio room, watching. Then gone.</summary>
        protected IEnumerator WatcherAtTheDoor(string id)
        {
            if (Cast == null || string.IsNullOrEmpty(id)) yield break;
            Cast.Show(id, "night_watch");
            Vector3 head = Cast.SpotPosition("night_watch") + Vector3.up * 1.6f;
            var seen = new Ref<bool>();
            if (Scares != null) yield return Scares.WaitUntilSeen(head, ScareSound.Footsteps, null, seen, 25f, false);
            if (seen.Value && Scares != null) Director.StartCoroutine(Scares.Hit(0.5f));
            yield return Wait(2.2f);
            if (Game.Fader != null) yield return Game.Fader.FadeOut(0.25f);
            Cast.ShowInGuestRoom(id);
            if (Game.Fader != null) yield return Game.Fader.FadeIn(0.5f);
            World.AddSighting(id, "watching");
            yield return Think("night.watcher");
        }

        /// <summary>A voice the player turned away calls again, asking why. Real, or the Echo wearing it.</summary>
        protected IEnumerator RejectedCallsBack()
        {
            string id = World.flags.Where(f => f.StartsWith("rejected:")).Select(f => f.Substring(9)).FirstOrDefault();
            if (string.IsNullOrEmpty(id)) yield break;
            World.ClearFlag("rejected:" + id);
            yield return Think("radio.incoming");
            yield return DoTemp("answer_radio_" + id, "Telsize cevap ver", TaskCompletion.Interact, "radio", 1, 5f);
            yield return Lines(id, DialogueMode.Radio,
                "...Neden açmadın?",
                "Kapının önündeydim. Işığını gördüm. Sen de beni gördün.",
                "[Parazit. Sonra aynı ses, çok yakından:] Şimdi içeride kim var, operatör?");
            yield return Think("radio.rejected.back");
        }

        /// <summary>Residents talk about each other when the player is not in the room; walking by, they are overheard.</summary>
        protected IEnumerator Overheard(string speaker, string key, string other)
        {
            if (Cast == null || string.IsNullOrEmpty(speaker) || Game.Dialogue == null) yield break;
            string[] lines = Game.Dialogue.Database.GetLines(speaker, key, Tier(speaker), IsEcho(speaker));
            yield return OverheardLines(speaker, lines, other);
        }

        /// <summary>
        /// Talk behind the player's back: it starts only while the player is within earshot but not
        /// with them (a room away, down the corridor), is heard from where they sit, and stops the
        /// moment the player walks up or someone starts talking to the player.
        /// </summary>
        protected IEnumerator OverheardLines(string speaker, string[] lines, string other, float giveUp = 90f)
        {
            if (Cast == null || Game.Dialogue == null || lines == null || lines.Length == 0) yield break;
            GameObject body = Cast.Body(speaker);
            if (body == null) yield break;
            System.Func<float> distance = () => Game.Player != null && body != null
                ? Vector3.Distance(Game.Player.transform.position, body.transform.position) : 999f;
            bool started = false;
            for (float t = 0f; t < giveUp; t += Time.deltaTime)
            {
                if (!body.activeInHierarchy) yield break;
                float d = distance();
                if (d > 4.2f && d < 13f && !Game.Dialogue.IsBusy)
                {
                    started = true;
                    break;
                }
                yield return null;
            }
            if (!started) yield break;
            yield return Game.Dialogue.Gossip(speaker, lines, Name(other),
                () => body == null || !body.activeInHierarchy || distance() < 3.2f || Game.Dialogue.IsBusy);
            // Caught at it: they fall silent and look at the player.
            if (body != null && body.activeInHierarchy && distance() < 3.2f) World.AddSighting(speaker, "whisper");
        }

        // ------------------------------------------------------------------ chores and danger

        /// <summary>A chore, possibly with a companion. Rule 2: the hunt kills a player alone with the Echo.</summary>
        /// <summary>The companion walks along with the player (NavMesh inside, on foot outside).</summary>
        protected void FollowPlayer(string companion)
        {
            if (string.IsNullOrEmpty(companion) || Cast == null || Game.Player == null) return;
            GameObject body = Cast.Body(companion);
            if (body == null) return;
            if (!body.activeSelf) Cast.ShowInGuestRoom(companion);
            var brain = body.GetComponent<ResidentBrain>();
            if (brain != null) brain.Follow(Game.Player.transform);
        }

        /// <summary>Back to the guest room, on foot.</summary>
        protected void StopFollowing(string companion)
        {
            if (string.IsNullOrEmpty(companion) || Cast == null) return;
            GameObject body = Cast.Body(companion);
            var brain = body != null ? body.GetComponent<ResidentBrain>() : null;
            if (brain != null) brain.StopFollowing();
            if (body != null && body.activeSelf) Cast.ShowInGuestRoom(companion);
        }

        protected IEnumerator Chore(string taskId, string companion)
        {
            FollowPlayer(companion);

            if (string.IsNullOrEmpty(companion))
            {
                // Alone: the lights die and something comes up behind (Thomas's first rule).
                yield return AloneChore(taskId);
                while (Game.Tasks != null && Game.Tasks.IsActive(taskId)) yield return null;
                yield break;
            }

            if (DeathPolicy.DiesOnChore(World, companion))
            {
                ActiveTask task = Game.Tasks != null ? Game.Tasks.StartTask(taskId) : null;
                float t = 0f;
                while (task != null && !task.IsFinished && t < 25f && (task.Progress == 0 || t < 3f))
                {
                    t += Time.deltaTime;
                    yield return null;
                }
                if (Game.Dialogue != null) Game.Dialogue.Bark(companion, "bark.echo.slip", Tier(companion), true);
                yield return Wait(2.5f);
                yield return EchoTakes();
                yield return Die("deaths.chore.taken");
            }

            if (!string.IsNullOrEmpty(companion) && Game.Dialogue != null) Game.Dialogue.Bark(companion, "bark.companion", Tier(companion), IsEcho(companion));
            yield return DoTask(taskId);
            StopFollowing(companion);
        }

        /// <summary>Firewood with the shadow between the trees (seen alone or with company).</summary>
        protected IEnumerator WoodRun(string companion)
        {
            FollowPlayer(companion);

            ActiveTask task = Game.Tasks != null ? Game.Tasks.StartTask("collect_wood") : null;
            bool shadowShown = false;
            float clock = 0f;
            while (task != null && !task.IsFinished)
            {
                clock += Time.deltaTime;
                if (!shadowShown && task.Progress >= 1)
                {
                    shadowShown = true;
                    if (DeathPolicy.DiesOnChore(World, companion))
                    {
                        if (Game.Dialogue != null) Game.Dialogue.Bark(companion, "bark.echo.slip", Tier(companion), true);
                        yield return Wait(3f);
                        yield return EchoTakes();
                        yield return Die("deaths.chore.taken");
                    }

                    // The shadow between the trees: a branch snaps off to the side, it runs when seen.
                    var runnerSeen = new Ref<bool>();
                    if (Scares != null) yield return Scares.RustleAndRunner(20f, runnerSeen);
                    if (runnerSeen.Value)
                    {
                        if (string.IsNullOrEmpty(companion)) yield return Think("wood.shadow.alone");
                        else yield return NpcSay(companion, "wood.shadow");
                    }
                }
                yield return null;
            }

            StopFollowing(companion);
        }

        /// <summary>
        /// "Run to the tower!" Escapable: reach the tower in time or die. Not escapable: the Echo
        /// catches the player after a few seconds whatever they do.
        /// </summary>
        protected IEnumerator Chase(bool escapable, float seconds, Ref<bool> survived) => Chase(escapable, seconds, survived, null);

        /// <summary>
        /// The Echo hunts the player over the NavMesh from <paramref name="from"/> (or from somewhere
        /// out of sight behind them). Escapable: getting inside in time ends it. Otherwise it runs
        /// until it has them, however long that takes.
        /// </summary>
        protected IEnumerator Chase(bool escapable, float seconds, Ref<bool> survived, Vector3? from)
        {
            survived.Value = false;
            if (Game.Flow != null) Game.Flow.SetPhase(GamePhase.Chase);
            if (Game.Weather != null && !escapable) Game.Weather.SetOverride(0.8f, 2f);
            else if (Game.Weather != null) Game.Weather.SetOverride(1f, 2f);
            EchoStalker monster = EchoStalker.Instance;
            if (monster != null)
            {
                if (from.HasValue) monster.BeginHunt(from.Value);
                else monster.BeginChase(seconds);
            }

            if (escapable)
            {
                Door.UnlockEntrance(this);
                var inTime = new Ref<bool>();
                yield return DoTaskWithin("run_to_tower", seconds, inTime);
                Door.ReleaseEntrance(this);
                if (inTime.Value)
                {
                    if (monster != null) monster.Vanish();
                    CloseEntrance();
                    survived.Value = true;
                    if (Game.Weather != null) Game.Weather.ClearOverride(6f);
                    if (Game.Flow != null) Game.Flow.SetPhase(GamePhase.Day);
                    yield break;
                }
            }
            else
            {
                ActiveTask flee = Game.Tasks != null
                    ? Game.Tasks.StartTask(new TaskDefinition { id = "flee", title = "Kaç!", completion = TaskCompletion.Manual, targetId = "none", requiredCount = 1, timeCostMinutes = 0f })
                    : null;
                for (float t = 0f; t < 120f && monster != null && !monster.HasReached; t += Time.deltaTime) yield return null;
                if (flee != null && Game.Tasks != null) Game.Tasks.CancelTask("flee");
            }

            yield return EchoTakes();
            yield return Die("deaths.chase.caught");
        }

        /// <summary>The Echo reaches the player: the camera-locked attack, then the caller ends the run.</summary>
        protected IEnumerator EchoTakes()
        {
            if (EchoStalker.Instance != null) yield return EchoStalker.Instance.Catch();
        }

        /// <summary>Ends the run. Never returns (the director is stopped), so nothing after it runs.</summary>
        protected IEnumerator Die(string creditsKey) => End(EndingType.Death, creditsKey);

        protected IEnumerator End(EndingType ending, string creditsKey)
        {
            if (Game.Flow != null) Game.Flow.EndGame(ending, creditsKey);
            while (true) yield return null;
        }

        // ------------------------------------------------------------------ audio

        private static AudioClip MakeKnock()
        {
            const int rate = 44100;
            var data = new float[(int)(rate * 1.4f)];
            float[] hits = { 0f, 0.28f, 0.52f };
            var random = new System.Random(7);
            foreach (float start in hits)
            {
                int s0 = (int)(start * rate);
                for (int i = 0; i < rate * 0.25f && s0 + i < data.Length; i++)
                {
                    float t = i / (float)rate;
                    float env = Mathf.Exp(-t * 38f);
                    float body = Mathf.Sin(2f * Mathf.PI * 95f * t) * 0.9f + Mathf.Sin(2f * Mathf.PI * 190f * t) * 0.35f;
                    float click = ((float)random.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 260f) * 0.6f;
                    data[s0 + i] += (body * env + click) * 0.8f;
                }
            }

            AudioClip clip = AudioClip.Create("Knock", data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }

    internal static class CoroutineTimeout
    {
        /// <summary>Runs a coroutine but gives up after the given seconds.</summary>
        public static IEnumerator AsTimeout(this IEnumerator routine, float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                if (!routine.MoveNext()) yield break;
                yield return routine.Current;
            }
            if (Game.Tasks != null) Game.Tasks.CancelTask("flee");
        }
    }
}
