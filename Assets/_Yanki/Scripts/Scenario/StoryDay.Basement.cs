using System.Collections;
using UnityEngine;
using Yanki.Core;
using Yanki.Dialogue;
using Yanki.Tasks;
using Yanki.World;
using ScareSound = Yanki.Scenario.Scares.ScareSound;
using StingerKind = Yanki.Scenario.Scares.StingerKind;

namespace Yanki.Scenario
{
    /// <summary>
    /// Two of the quiet stretches' events, each with something at the end of it. A knock from the
    /// basement: one of the residents is down there, shut in the fuse room or the storeroom, and
    /// the door gives the moment the player comes up to it. Someone missing from the guest room:
    /// found somewhere they have no reason to be (each time somewhere else), and once found and
    /// heard out they go back up on their own.
    /// </summary>
    public abstract partial class StoryDay
    {
        private static string lastMissingSpot;

        // ------------------------------------------------------------------ a knock from below

        private static readonly string[] BelowFuseHuman =
        {
            "Sigortalara bakayım dedim. Kapı arkamdan kapandı, açılmadı. Vurdum... duymadın mı?",
            "Işık titredi, aşağı indim. Kapı sıkıştı. Kaç kere vurdum, biliyor musun?"
        };
        private static readonly string[] BelowStoreHuman =
        {
            "Depoda maske var mı diye bakıyordum. Kapı arkamdan kapandı. Vurdum, kimse gelmedi.",
            "Raflarda konserve kalmış mı diye baktım. Kapı kendi kendine kapandı. Burası insanın içini sıkıyor."
        };
        private static readonly string[] BelowEcho =
        {
            "Kapı kapandı. Ben de bekledim. Birinin gelmesini. Sen geldin.",
            "Vurdum. Üç kere. Kapı her zaman üçüncüde açılır."
        };

        /// <summary>
        /// Three knocks from below. Nothing is explained, and no task. A resident is behind
        /// the fuse room or storeroom door; when the player is in the corridor right in front of it
        /// and looking at it, it swings open and they are standing in the doorway.
        /// </summary>
        private IEnumerator KnockFromBelow(int day)
        {
            if (Cast == null || Scares == null || Game.Player == null) yield break;
            string id = PickUnseenResident();
            if (id == null) yield break;
            bool fuse = Random.value < 0.5f;
            Door door = Door.Find(fuse ? "fuse" : "storage");
            if (door == null) yield break;

            // Well inside the room on the handle side, clear of the leaf as it swings in, facing the door.
            Vector3 frame = door.FramePosition;
            Vector3 handle = door.HandlePoint(1f);
            Vector3 along = handle - frame;
            along.y = 0f;
            float width = along.magnitude;
            along = width > 0.01f ? along / width : Vector3.right;
            Vector3 doorMid = frame + along * (width * 0.5f);
            Vector3 roomSpot = door.OutsidePoint(frame + along * Mathf.Min(0.62f, width * 0.75f), -1.05f);
            if (!UnityEngine.AI.NavMesh.SamplePosition(roomSpot, out UnityEngine.AI.NavMeshHit hit, 0.5f, UnityEngine.AI.NavMesh.AllAreas)) yield break;
            Vector3 corridor = door.OutsidePoint(frame, 1f) - hit.position;
            corridor.y = 0f;
            Quaternion facing = Quaternion.LookRotation(corridor.sqrMagnitude > 0.01f ? corridor : Vector3.forward);
            var moved = new Ref<bool>();
            yield return MoveWhenUnseen(id, hit.position, facing, 60f, moved);
            GameObject body = Cast.Body(id);
            var brain = body != null ? body.GetComponent<ResidentBrain>() : null;
            if (!moved.Value || body == null)
            {
                if (brain != null) brain.Scripted = false;
                yield break;
            }
            if (door.IsOpen && !Scares.InView(door.FramePosition + Vector3.up)) door.SetOpenImmediate(false);
            MarkMissing(id);

            Vector3 knockAt = hit.position + Vector3.up * 1.2f + corridor.normalized * 0.5f;
            for (int i = 0; i < 3; i++)
            {
                Scares.SoundAt(ScareSound.Knock, knockAt, 1f, 40f);
                yield return Wait(0.55f);
            }
            yield return Wait(0.8f);
            yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, "...Aşağıdan?");

            // No task: nothing sends the player down there. Going to look is their own choice.
            bool sprung = false;
            for (float t = 0f; t < 240f; t += Time.deltaTime)
            {
                yield return null;
                if (World.day != day || Game.Player == null) break;
                if (!CalmToNotice()) continue;
                Vector3 p = Game.Player.transform.position;
                if (Mathf.Abs(p.y - 1f - frame.y) > 1.6f) continue;
                float side = door.SideOf(p);
                if (side > -0.3f || side < -2.8f) continue;
                if (Vector3.Distance(new Vector3(p.x, 0f, p.z), new Vector3(doorMid.x, 0f, doorMid.z)) > 2.6f) continue;
                // Looking at the door, with nothing between (a point a hand in front of the leaf, so
                // the leaf itself does not count as in the way; a wall does).
                Vector3 doorFace = door.OutsidePoint(new Vector3(doorMid.x, frame.y + 1.2f, doorMid.z), 0.25f);
                if (!Scares.InView(doorFace, true, 0f)) continue;
                sprung = true;
                break;
            }
            ClearMissing(id);
            if (!sprung)
            {
                if (brain != null) brain.Scripted = false;
                Cast.ShowInGuestRoom(id);
                yield break;
            }

            // The door gives all at once; they are right there in the doorway, a step from the player.
            door.SetOpen(true);
            yield return Wait(0.12f);
            Vector3 from = body.transform.position;
            Vector3 to = door.OutsidePoint(from, 0.2f);
            var agent = body.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (agent != null && agent.enabled) agent.enabled = false;
            QuietJolt(to + Vector3.up * 1.6f);
            if (Scares.Audio != null)
            {
                Scares.Audio.Stinger(StingerKind.Big, 1f);
                Scares.Audio.Heart = 0.8f;
            }
            Director.StartCoroutine(Scares.MusicSurge(0.65f, 6f));
            Scares.Cam.Shake(0.6f, 0.5f);
            for (float t = 0f; t < 0.3f; t += Time.deltaTime)
            {
                body.transform.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / 0.3f));
                yield return null;
            }
            body.transform.position = to;
            if (agent != null && UnityEngine.AI.NavMesh.SamplePosition(to, out UnityEngine.AI.NavMeshHit back, 0.6f, UnityEngine.AI.NavMesh.AllAreas))
            {
                agent.enabled = true;
                agent.Warp(back.position);
            }
            yield return Wait(0.6f);
            Cast.SetTalking(id, true);
            string[] pool = IsEcho(id) && World.day >= 4 ? BelowEcho : fuse ? BelowFuseHuman : BelowStoreHuman;
            yield return Lines(id, DialogueMode.Face, pool[(int)(DialogueText.StableHash(id + day) % (uint)pool.Length)]);
            Cast.SetTalking(id, false);
            World.SetFlag("event:basement_knock:" + id + ":" + day);
            yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, "Kapının hemen arkasındaydı. Karanlıkta. Ne zamandır orada bekliyordu?");
            if (Scares.Audio != null) Scares.Audio.Heart = 0f;
            yield return SettleAfterJolt(id);
        }

        // ------------------------------------------------------------------ someone missing

        // Behind a shut door, so finding them is the door bursting open: the fuse room, the
        // storeroom, the small bedroom.
        private static readonly string[] MissingDoors = { "fuse", "storage", "smallroom" };

        /// <summary>
        /// One of the residents is gone from the guest room. Nothing is said and no task appears
        /// until the player walks into the guest room and sees that someone is not there; then it
        /// is a thought and a task. They are behind a shut door somewhere in the tower: whoever
        /// comes up to that door (task or not) gets them bursting out of it, right in their face.
        /// </summary>
        private IEnumerator GoneMissing(int day)
        {
            if (Cast == null || Scares == null) yield break;
            string id = Residents.Count == 1 ? Residents[0] : PickUnseenResident();
            if (id == null) yield break;
            var doors = new System.Collections.Generic.List<Door>();
            foreach (string doorId in MissingDoors)
            {
                Door d = Door.Find(doorId);
                if (d != null && doorId != lastMissingSpot) doors.Add(d);
            }
            if (doors.Count == 0) yield break;
            Door door = doors[Random.Range(0, doors.Count)];
            lastMissingSpot = door.DoorId;
            string spotName = door.DoorId == "smallroom" ? "seat_smallbed" : door.DoorId == "fuse" ? "seat_fusechair" : "basement_stair";

            // Straight to the room, the moment nobody sees them go: standing just inside the shut door.
            Vector3 frame = door.FramePosition;
            Vector3 along = door.HandlePoint(1f) - frame;
            along.y = 0f;
            float width = along.magnitude;
            along = width > 0.01f ? along / width : Vector3.right;
            Vector3 doorMid = frame + along * (width * 0.5f);
            Vector3 roomSpot = door.OutsidePoint(frame + along * Mathf.Min(0.62f, width * 0.75f), -1.0f);
            if (!UnityEngine.AI.NavMesh.SamplePosition(roomSpot, out UnityEngine.AI.NavMeshHit hit, 0.7f, UnityEngine.AI.NavMesh.AllAreas)) yield break;
            Vector3 outDir = door.OutsidePoint(frame, 1f) - hit.position;
            outDir.y = 0f;
            Quaternion facing = Quaternion.LookRotation(outDir.sqrMagnitude > 0.01f ? outDir : Vector3.forward);
            var moved = new Ref<bool>();
            yield return MoveWhenUnseen(id, hit.position, facing, 120f, moved);
            GameObject body = Cast.Body(id);
            var brain = body != null ? body.GetComponent<ResidentBrain>() : null;
            if (!moved.Value || body == null)
            {
                if (brain != null) brain.Scripted = false;
                yield break;
            }
            if (door.IsOpen && !Scares.InView(door.FramePosition + Vector3.up)) door.SetOpenImmediate(false);
            MarkMissing(id);

            // The aside ends here (the rest is a wait on the player, and the tower goes on living
            // meanwhile): noticing and finding them run on their own.
            Director.StartCoroutine(WatchMissing(id, day, door, doorMid, spotName));
        }

        /// <summary>
        /// Calm enough for the operator to notice something: nobody talking, nobody at the door.
        /// (A scene that is only waiting on the player, go here, do that, does not stop it.)
        /// </summary>
        private static bool CalmToNotice()
        {
            // Not in the middle of another small event (the stove going out, a knock below).
            if (asidesRunning > 0) return false;
            if (Game.Flow != null && Game.Flow.Phase != GamePhase.Day) return false;
            if (Game.Dialogue != null && Game.Dialogue.IsBusy) return false;
            return !Door.VisitorWaiting && !Door.EntranceHeldOpen && Game.Player != null;
        }

        private IEnumerator WatchMissing(string id, int day, Door door, Vector3 doorMid, string spotName)
        {
            GameObject body = Cast.Body(id);
            var brain = body != null ? body.GetComponent<ResidentBrain>() : null;
            Vector3 frame = door.FramePosition;
            string taskId = "missing_" + day;
            bool noticed = false, sprung = false;
            GameObject guestZone = GameObject.Find("Zone_GuestRoom");
            Collider guest = guestZone != null ? guestZone.GetComponent<Collider>() : null;
            for (float t = 0f; t < 600f; t += Time.deltaTime)
            {
                yield return null;
                if (World.day != day || Game.Player == null || (Game.Flow != null && Game.Flow.Phase != GamePhase.Day)) break;
                if (MissingCalledOff(id)) break;
                Vector3 p = Game.Player.transform.position;
                // Noticed in the guest room, at a quiet moment: then it becomes something to do.
                if (!noticed && guest != null && guest.bounds.Contains(p) && CalmToNotice())
                {
                    noticed = true;
                    NoticeMissing(id);
                    yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, Name(id) + " burada değil.", "Az önce buradaydı. Nereye gitti?");
                    if (Game.Tasks != null)
                        Game.Tasks.StartTask(new TaskDefinition
                        {
                            id = taskId, title = NameAcc(id) + " bul", completion = TaskCompletion.Manual,
                            targetId = "none", requiredCount = 1, timeCostMinutes = 5f
                        });
                    continue;
                }
                // At the door (in front of it, on its floor, looking at it): it flies open.
                if (Mathf.Abs(p.y - 1f - frame.y) > 1.6f) continue;
                float side = door.SideOf(p);
                if (side > -0.3f || side < -3.2f) continue;
                if (Vector3.Distance(new Vector3(p.x, 0f, p.z), new Vector3(doorMid.x, 0f, doorMid.z)) > 3f) continue;
                // Looking at the door, with nothing between (a point a hand in front of the leaf, so
                // the leaf itself does not count as in the way; a wall does).
                Vector3 doorFace = door.OutsidePoint(new Vector3(doorMid.x, frame.y + 1.2f, doorMid.z), 0.25f);
                if (!Scares.InView(doorFace, true, 0f)) continue;
                if (!CalmToNotice()) continue;
                sprung = true;
                break;
            }
            if (!sprung)
            {
                if (Game.Tasks != null && Game.Tasks.IsActive(taskId)) Game.Tasks.CancelTask(taskId);
                // Back with the others, from where nobody sees it happen.
                string seatName = Cast.SpotOf(id);
                Transform seat = seatName != null ? Cast.SpotPoint(seatName) : null;
                var back = new Ref<bool>();
                if (seat != null) yield return MoveWhenUnseen(id, seat.position, seat.rotation, 60f, back, true);
                ClearMissing(id);
                if (brain != null) brain.Scripted = false;
                if (seat != null) Cast.Show(id, seatName);
                else Cast.ShowInGuestRoom(id);
                if (noticed && World.day == day)
                {
                    for (float w = 0f; w < 30f && !CalmToNotice(); w += Time.deltaTime) yield return null;
                    if (CalmToNotice())
                        yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, Name(id) + " geri dönmüş. Ne zaman? Görmedim.");
                }
                yield break;
            }
            ClearMissing(id);
            // From here it is an aside: a scene waits for it to finish.
            asidesRunning++;
            try
            {
                yield return MissingReveal(id, day, door, body, brain, taskId, spotName);
            }
            finally
            {
                asidesRunning = Mathf.Max(0, asidesRunning - 1);
            }
        }

        private IEnumerator MissingReveal(string id, int day, Door door, GameObject body, ResidentBrain brain, string taskId, string spotName)
        {
            // The door bangs open and they are in the doorway, a step from the player, staring.
            door.SetOpen(true);
            Vector3 from = body.transform.position;
            Vector3 to = door.OutsidePoint(from, 0.25f);
            var agent = body.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (agent != null && agent.enabled) agent.enabled = false;
            if (Scares.Audio != null)
            {
                Scares.Audio.Stinger(StingerKind.Big, 1f);
                Scares.Audio.Heart = 0.9f;
            }
            Director.StartCoroutine(Scares.MusicSurge(0.7f, 6f));
            Scares.Cam.Shake(0.8f, 0.6f);
            Scares.Cam.Pulse(1f, 3f);
            Scares.Cam.Dread = 0.5f;
            LookAtPlayer stare = body.GetComponent<LookAtPlayer>();
            if (stare != null) stare.FixedStare = true;
            for (float t = 0f; t < 0.22f; t += Time.deltaTime)
            {
                body.transform.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / 0.22f));
                yield return null;
            }
            body.transform.position = to;
            // The view goes to their face for a moment: this cannot be missed.
            Transform head = HeadOf(body);
            if (head != null) Director.StartCoroutine(Scares.LockOn(() => head.position, 0.15f, 0.8f, 6f));
            if (agent != null && UnityEngine.AI.NavMesh.SamplePosition(to, out UnityEngine.AI.NavMeshHit back, 0.6f, UnityEngine.AI.NavMesh.AllAreas))
            {
                agent.enabled = true;
                agent.Warp(back.position);
            }
            yield return Wait(1.1f);
            if (Game.Tasks != null && Game.Tasks.IsActive(taskId)) Game.Tasks.CompleteTask(taskId);
            yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, "Tanrım...");
            Cast.SetTalking(id, true);
            yield return Lines(id, DialogueMode.Face, MissingLine(id, spotName));
            Cast.SetTalking(id, false);
            if (stare != null) stare.FixedStare = false;
            foreach (string r in Residents) World.SetFlag("knowsfound:" + r + ":" + day);
            World.SetFlag("event:found:" + id + ":" + spotName + ":" + day);
            yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, "Kapının arkasında, karanlıkta öylece duruyordu. Beni bekliyordu.");
            Scares.Cam.Dread = 0f;
            if (Scares.Audio != null) Scares.Audio.Heart = 0f;
            // Back up to the others, on their own feet.
            yield return Wait(1.2f);
            if (brain != null) brain.Scripted = false;
            Cast.ShowInGuestRoom(id);
        }

        private string MissingLine(string id, string spotName)
        {
            bool echo = IsEcho(id) && World.day >= 4;
            string[] pool;
            switch (spotName)
            {
                case "seat_fusechair":
                    pool = echo
                        ? new[] { "Sigortalar vızıldıyor. Dinleyince anlaşılıyor aslında.", "Burada oturunca yukarıdaki herkesi duyabiliyorum. Seni de." }
                        : new[] { "Yukarıda herkes birbirine bakıyor. Biraz yalnız kalmak istedim.", "Işıklar titreyince buraya indim. Sonra kalkamadım. ...Ne zamandır buradayım?" };
                    break;
                case "seat_smallbed":
                    pool = echo
                        ? new[] { "Yatak soğuk değil. Biri az önce yatmış gibi. Sen miydin?", "Burası senin odan, değil mi? Kokusu sana benziyor." }
                        : new[] { "Özür dilerim. Uyuyamadım, misafirhane çok kalabalık. Bir dakika oturayım dedim.", "Dizlerim tutmadı. Oturdum. Kimseye söyleme, olur mu?" };
                    break;
                default:
                    pool = echo
                        ? new[] { "[Sırtı sana dönük. Kıpırdamıyor.] Burada sesler daha net. Herkesin sesi.", "[Duvara bakıyor.] Duvarın öbür yanı boş değil." }
                        : new[] { "[Sırtı sana dönük.] Duvarın içinde bir ses var. Bir saattir dinliyorum. Sen de duyuyor musun?", "[Ürperiyor.] Merdivenden biri indi sandım. Arkasından geldim. Kimse yokmuş." };
                    break;
            }
            return pool[(int)(DialogueText.StableHash(id + World.day + spotName) % (uint)pool.Length)];
        }
    }
}
