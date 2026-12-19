using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Yanki.Core;
using Yanki.Dialogue;
using Yanki.Tasks;
using Yanki.World;
using ScareSound = Yanki.Scenario.Scares.ScareSound;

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
            if (Director != null && World != null) Director.StartCoroutine(ResidentsSeekPlayer(World.day));
            foreach (string id in Residents)
            {
                Cast.ShowInGuestRoom(id);
                Cast.SetBreath(id, !IsEcho(id));
            }
        }

        /// <summary>
        /// Once, during a binocular task with someone staying in the tower: a clank from the antenna
        /// mast behind the player. While they are still at the lens, a resident is put between them
        /// and the mast, back in the dark of the hut. Turning round, they find it there; it steps
        /// out of the shadow. "What are you doing up here?" "Wanted to see what's on the roof."
        /// </summary>
        protected IEnumerator BehindYou(System.Func<bool> stillOn)
        {
            if (behindYouDone || Cast == null || Scares == null || Game.Player == null) yield break;
            string id = Residents.FirstOrDefault(r => !IsEcho(r)) ?? Residents.FirstOrDefault();
            if (id == null) yield break;
            GameObject body = Cast.Body(id);
            if (body == null) yield break;

            // A few seconds of looking through the lens first.
            for (float looked = 0f; looked < 4f; )
            {
                if (stillOn != null && !stillOn()) yield break;
                looked = BinocularView.Active ? looked + Time.deltaTime : 0f;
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
            for (float d = 2.4f; d >= 1.0f && !found; d -= 0.2f)
            {
                Vector3 p = new Vector3(eye.x, feetY, eye.z) + dir * d;
                if (Physics.Linecast(eye, p + Vector3.up * 1.6f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (!Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out RaycastHit floor, 2f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (Mathf.Abs(floor.point.y - feetY) > 0.4f) continue;
                spot = floor.point;
                found = true;
            }
            if (!found) yield break;

            var brain = body.GetComponent<ResidentBrain>();
            if (brain != null) brain.Scripted = true;
            // Placed back from the spot, deeper in the shade; it steps forward once seen.
            Vector3 back = spot + dir * 0.55f;
            var anchor = new GameObject("BehindYouSpot").transform;
            anchor.SetPositionAndRotation(back, Quaternion.LookRotation(-dir));
            if (brain != null) brain.Warp(anchor, false);
            else body.transform.SetPositionAndRotation(back, anchor.rotation);
            body.SetActive(true);
            Object.Destroy(anchor.gameObject);

            Scares.SoundAt(ScareSound.Knock, mast, 1f, 90f);
            yield return Wait(0.8f);
            yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, "Anten direğinden bir ses geldi. Arkamdan.");

            Vector3 head = back + Vector3.up * 1.6f;
            float waited = 0f;
            while (waited < 40f && !(!BinocularView.Active && Scares.IsSeen(head, false)))
            {
                waited += Time.deltaTime;
                yield return null;
            }
            if (waited >= 40f)
            {
                if (brain != null) brain.Scripted = false;
                Cast.ShowInGuestRoom(id);
                yield break;
            }

            Scares.Cam.Dread = 0.55f;
            Director.StartCoroutine(Scares.Hit(1f));
            Director.StartCoroutine(Scares.LockOn(head, 0.25f, 2.2f, 10f));
            // Out of the shadow, one slow step.
            Vector3 from = body.transform.position;
            for (float t = 0f; t < 0.9f; t += Time.deltaTime)
            {
                body.transform.position = Vector3.Lerp(from, spot, Mathf.SmoothStep(0f, 1f, t / 0.9f));
                yield return null;
            }
            yield return Wait(0.8f);
            yield return Lines(DialogueRunner.OperatorId, DialogueMode.Face, "Burada ne yapıyorsun?");
            Cast.SetTalking(id, true);
            yield return Lines(id, DialogueMode.Face, "Çatıda ne var merak ettim.");
            Cast.SetTalking(id, false);
            yield return Wait(1.2f);
            Scares.Cam.Dread = 0f;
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
            if (door != null && door.PlayKnock()) return;
            Vector3 at = door != null ? door.transform.position : (Game.Player != null ? Game.Player.transform.position : Vector3.zero);
            if (knockClip == null) knockClip = MakeKnock();
            AudioSource.PlayClipAtPoint(knockClip, at, 1f);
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

        protected void CloseEntrance()
        {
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
            if (Cast != null) Cast.SetProps(id, false);
            Door door = Door.Find(EntranceId);
            if (door != null) door.SetOpen(true);
            if (Cast != null) Cast.ShowInGuestRoom(id);
            GameObject body = Cast != null ? Cast.Body(id) : null;
            Transform inside = Cast != null ? Cast.SpotPoint("entrance_inside") : null;
            for (float t = 0f; t < 12f && body != null && inside != null; t += Time.deltaTime)
            {
                if (Vector3.Distance(body.transform.position, inside.position) < 1.2f) break;
                yield return null;
            }
            yield return Wait(0.6f);
            CloseEntrance();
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
        protected IEnumerator RadioCall(string id)
        {
            if (string.IsNullOrEmpty(id)) yield break;
            World.MarkContacted(id);
            bool echo = IsEcho(id);

            // The set rings first; the thought (and the task) come once it has been heard.
            if (Scares != null) Scares.SoundAtAnchor(Yanki.Scenario.Scares.ScareSound.RadioCall, "radio_desk", 0.9f);
            yield return Wait(1.4f);
            yield return Think("radio.incoming");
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
                }
            }

            var choice = new ChoiceResult();
            yield return Choose(choice, "Telsizdeki ses yardım istiyor.", "Kuleye davet et", "Başka bir yer tarif et", "Telsizi kapat");
            switch (choice.Index)
            {
                case 0:
                    yield return Radio(id, "radio.invited", DialogueTier.Trust, echo);
                    World.AnswerRadio(id, RadioAnswer.Invited, false);
                    yield return Think("radio.after.invited");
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

            yield return AskThroughGlass(id, echo, calledFirst);
            if (Random.value < 0.55f) yield return GuestAsksPlayer(id);

            var decision = new ChoiceResult();
            yield return Choose(decision, Name(id) + " camın ardında bekliyor.", "Kapıyı aç, içeri al", "Kapıyı açma");
            if (decision.Index == 0)
            {
                yield return Say(id, "door.accepted", DialogueTier.Trust, echo);
                if (forceEcho) World.echoId = id;
                World.AddResident(id, echo);
                admitted.Value = true;
                if (Cast != null) Cast.SetTalking(id, false);
                yield return LetIn(id);
                if (!World.HasFlag("rules.shown"))
                {
                    World.SetFlag("rules.shown");
                    yield return Wait(1.5f);
                    yield return Yanki.UI.RulesCard.Show("MİSAFİR GELİRSE", HouseRules,
                        "Kapının iç yüzüne raptiyelenmiş bir kâğıt. Thomas'ın el yazısı.   [E] devam");
                }
                Director.StartCoroutine(BarkWhenNear(id, "arrival", 4f, 120f));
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

        protected GuestActing Acting(string id)
        {
            GameObject body = Cast != null ? Cast.Body(id) : null;
            return body != null ? body.GetComponent<GuestActing>() : null;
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
        protected IEnumerator WalkUpToDoor(string id, string spotName = "door")
        {
            if (Cast == null) yield break;
            GameObject body = Cast.Body(id);
            Transform spot = Cast.SpotPoint(spotName);
            if (body == null || spot == null)
            {
                Cast.Show(id, spotName);
                yield break;
            }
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

            Vector3 start = ApproachPoint(door);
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
        private Vector3 ApproachPoint(Vector3 door)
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
            for (int i = 0; i < speaker.Asks.Count; i++) if (!World.HasFlag("asked:" + id + ":" + i)) fresh.Add(i);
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

        protected IEnumerator Interrogate(string id)
        {
            NpcRecord record = World.Get(id);
            var asked = new HashSet<int>();
            var choice = new ChoiceResult();
            while (true)
            {
                var labels = new List<string>();
                var actions = new List<int>();
                void Offer(int action, string label)
                {
                    if (asked.Contains(action)) return;
                    labels.Add(label);
                    actions.Add(action);
                }

                Offer(0, "\"Kimsin sen, gerçekten?\"");
                Offer(1, "\"Neden buraya geldin?\"");
                Offer(2, "\"Dışarıda ne gördün?\"");
                Offer(3, "\"Benden sakladığın bir şey var mı?\"");
                Offer(4, "\"Bir şey anlat.\"");
                foreach (string seen in World.SightingsOf(id))
                {
                    if (SightingQuestions.TryGetValue(seen, out string question)) Offer(10 + SightingKeys.IndexOf(seen), question);
                }
                labels.Add("Bitir");
                actions.Add(9);

                yield return Choose(choice, "Sorgu: " + Name(id), labels.ToArray());
                int action = actions[Mathf.Clamp(choice.Index, 0, actions.Count - 1)];
                if (action == 9) break;
                asked.Add(action);

                switch (action)
                {
                    case 0: yield return NpcSay(id, "interrogate.who"); break;
                    case 1: yield return NpcSay(id, "interrogate.why"); break;
                    case 2: yield return NpcSay(id, "interrogate.seen"); break;
                    case 3:
                        yield return NpcSay(id, "interrogate.secret");
                        if (record != null) record.suspicion = Mathf.Min(2, record.suspicion + 1);
                        break;
                    case 10: case 11: case 12: case 13: case 14: case 15:
                        yield return SightingAnswer(id, SightingKeys[action - 10]);
                        break;
                    case 4:
                        if (record != null && record.suspicion >= 2) yield return NpcSay(id, "story.refuse");
                        else
                        {
                            int part = record != null ? Mathf.Min(3, record.storyHeard + 1) : 1;
                            if (record != null) record.storyHeard = part;
                            yield return NpcSay(id, "story." + part);
                        }
                        break;
                }

                if (IsEcho(id) && Random.value < 0.3f && Game.Dialogue != null) Game.Dialogue.Bark(id, "bark.echo.slip", Tier(id), true);
            }

            // Sometimes they turn it around and ask the player something.
            if (Random.value < 0.45f) yield return GuestAsksPlayer(id);
        }

        /// <summary>
        /// End of every day with someone staying: one by one, before bed, each resident is
        /// questioned (a task to go to them, then the questions), and only then the decision:
        /// send one of them out into the night, or nobody. Then bed.
        /// </summary>
        protected IEnumerator EveningRound(bool forcedExpel = false)
        {
            List<string> residents = Residents;
            if (residents.Count == 0) yield break;
            yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought,
                residents.Count == 1 ? "Yatmadan önce onunla konuşmalıyım. Yüzüne bakarak." : "Yatmadan önce hepsiyle tek tek konuşmalıyım. Biri yalan söylüyor.");
            foreach (string id in residents)
            {
                if (!Residents.Contains(id)) continue;
                yield return DoTemp("evening_" + id, "Sorgu: " + Name(id) + " ile konuş", TaskCompletion.Interact, "npc_" + id, 1, 10f);
                yield return Interrogate(id);
            }
            yield return ExpelChoice(forcedExpel);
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
                bool free = Game.Dialogue != null && !Game.Dialogue.IsBusy && !BinocularView.Active
                            && Game.Player != null && !Game.Player.IsLookLocked;
                if (residents.Count > 0 && free && Cast != null)
                {
                    string id = residents[Random.Range(0, residents.Count)];
                    GameObject body = Cast.Body(id);
                    var brain = body != null ? body.GetComponent<ResidentBrain>() : null;
                    Vector3 player = Game.Player.transform.position;
                    bool indoors = Yanki.Atmosphere.InteriorVolume.InsulationAt(player) > 0.3f;
                    if (brain != null && !brain.Scripted && indoors && Mathf.Abs(body.transform.position.y - (player.y - 0.875f)) < 1.5f)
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
            List<string> residents = Residents;
            if (residents.Count == 0) yield break;

            var options = residents.Select(Name).ToList();
            options.Add("Yalnız git");
            var choice = new ChoiceResult();
            yield return Choose(choice, "Kimi yanına alıyorsun?", options.ToArray());
            if (choice.Index < 0 || choice.Index >= residents.Count) yield break;

            string id = residents[choice.Index];
            NpcRecord record = World.Get(id);
            if (record != null && record.suspicion >= 2 && !record.isEcho)
            {
                yield return NpcSay(id, "companion.refuse");
                yield break;
            }

            yield return NpcSay(id, "companion.accept");
            companion.Value = id;
        }

        /// <summary>Optionally (or forcibly) send one resident out of the tower.</summary>
        protected IEnumerator ExpelChoice(bool forced)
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

        private static readonly List<string> SightingKeys = new List<string> { "window", "bag", "radio", "basement", "axe", "bite" };

        private static readonly Dictionary<string, string> SightingQuestions = new Dictionary<string, string>
        {
            { "window", "\"Gece pencerenin önünde kiminle konuşuyordun?\"" },
            { "bag", "\"O çantada ne var?\"" },
            { "radio", "\"Telsizin frekansını neden değiştirdin?\"" },
            { "basement", "\"Bodrumda ne işin vardı?\"" },
            { "axe", "\"O baltayı neden yanından ayırmıyorsun?\"" },
            { "bite", "\"Kolundaki o yara ne?\"" }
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
            if (Cast == null || Scares == null || !Scares.TryAnchor("yard_double", out Transform spot)) yield break;
            GameObject body = Cast.Body(id);
            if (body == null) yield break;
            GameObject twin = Object.Instantiate(body, spot.position, Quaternion.LookRotation(Vector3.forward));
            twin.name = "Double_" + id;
            foreach (Collider c in twin.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            foreach (MonoBehaviour b in twin.GetComponentsInChildren<MonoBehaviour>()) b.enabled = false;
            twin.SetActive(true);

            var seen = new Ref<bool>();
            yield return Scares.WaitUntilSeen(spot.position + Vector3.up * 1.6f, ScareSound.Whisper, "day6.double.hint", seen, 40f, false);
            if (seen.Value) Director.StartCoroutine(Scares.Hit(0.9f));
            yield return Wait(2.5f);
            Object.Destroy(twin);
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
            if (Cast == null || string.IsNullOrEmpty(speaker)) yield break;
            GameObject body = Cast.Body(speaker);
            for (float t = 0f; t < 90f && body != null; t += Time.deltaTime)
            {
                if (Game.Player != null && Vector3.Distance(Game.Player.transform.position, body.transform.position) < 7f) break;
                yield return null;
            }
            if (Game.Dialogue != null) yield return Game.Dialogue.Say(speaker, key, DialogueMode.Bark, Tier(speaker), IsEcho(speaker), Name(other));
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
                    if (Scares != null)
                    {
                        yield return Scares.TreeFigure(30f, true, "wood.shadow.hint", null);
                    }
                    if (string.IsNullOrEmpty(companion)) yield return Think("wood.shadow.alone");
                    else yield return NpcSay(companion, "wood.shadow");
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
