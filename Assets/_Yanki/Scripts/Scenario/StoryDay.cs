using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Yanki.Core;
using Yanki.Dialogue;
using Yanki.Tasks;
using Yanki.World;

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
    public abstract class StoryDay : DayScript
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
            foreach (string id in Residents) Cast.ShowInGuestRoom(id);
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
        protected IEnumerator DoTemp(string id, string title, TaskCompletion completion, string targetId,
                                     int count = 1, float minutes = 5f, bool outdoors = false)
        {
            if (Game.Tasks == null) yield break;
            ActiveTask task = Game.Tasks.StartTask(new TaskDefinition
            {
                id = id, title = title, completion = completion, targetId = targetId,
                requiredCount = count, timeCostMinutes = minutes, outdoors = outdoors
            });
            while (task != null && !task.IsFinished) yield return null;
        }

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
            Vector3 at = door != null ? door.transform.position : (Game.Player != null ? Game.Player.transform.position : Vector3.zero);
            if (knockClip == null) knockClip = MakeKnock();
            AudioSource.PlayClipAtPoint(knockClip, at, 1f);
        }

        /// <summary>Knock, knock: waits until the player opens the entrance (from inside).</summary>
        protected IEnumerator AnswerDoor()
        {
            Door door = Door.Find(EntranceId);
            if (door != null) door.SetOpenImmediate(false);
            Door.UnlockEntrance(this);
            PlayKnock();
            yield return Wait(0.6f);
            yield return Think("door.knocking");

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
            Door.ReleaseEntrance(this);
            Door door = Door.Find(EntranceId);
            if (door != null) door.SetOpen(false);
        }

        // ------------------------------------------------------------------ radio calls

        /// <summary>
        /// A guest calls for help until the player answers at the radio, then: invite to the tower,
        /// send them somewhere else, or cut the call.
        /// </summary>
        protected IEnumerator RadioCall(string id)
        {
            if (string.IsNullOrEmpty(id)) yield break;
            World.MarkContacted(id);
            bool echo = IsEcho(id);

            yield return Think("radio.incoming");
            ActiveTask task = Game.Tasks != null ? Game.Tasks.StartTask("answer_radio") : null;
            float repeat = 4f;
            while (task != null && !task.IsFinished)
            {
                repeat -= Time.deltaTime;
                if (repeat <= 0f && Game.Dialogue != null && !Game.Dialogue.IsBusy)
                {
                    repeat = 16f;
                    Game.Dialogue.Bark(id, "bark.radio.repeat", DialogueTier.Trust, echo);
                }
                yield return null;
            }

            yield return Radio(id, "radio.call", DialogueTier.Trust, echo);
            var choice = new ChoiceResult();
            yield return Choose(choice, "Telsizdeki ses yardım istiyor.", "Kuleye davet et", "Başka bir yer tarif et", "Telsizi kapat");
            switch (choice.Index)
            {
                case 0:
                    World.invitedNpcId = id;
                    yield return Radio(id, "radio.invited", DialogueTier.Trust, echo);
                    break;
                case 1:
                    yield return Radio(id, "radio.directed", DialogueTier.Trust, echo);
                    break;
                default:
                    yield return Radio(id, "radio.cut", DialogueTier.Trust, echo);
                    break;
            }
        }

        // ------------------------------------------------------------------ visits

        /// <summary>
        /// Someone at the door: ask questions, check them against the registry over the radio,
        /// then let them in or send them away. Result: true if they were admitted.
        /// </summary>
        protected IEnumerator DoorVisit(string id, bool invited, Ref<bool> admitted, bool forceEcho = false)
        {
            admitted.Value = false;
            if (string.IsNullOrEmpty(id)) yield break;
            World.MarkContacted(id);
            bool echo = forceEcho || IsEcho(id);

            if (Game.Dialogue != null) Game.Dialogue.Bark(id, "bark.door.knock", DialogueTier.Trust, echo);
            yield return AnswerDoor();
            if (Cast != null) Cast.Show(id, "door");
            if (Cast != null) Cast.SetTalking(id, true);
            if (!invited) yield return Say(id, "door.uninvited", DialogueTier.Trust, echo);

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

                Offer(0, "\"Adın ne?\"");
                Offer(1, "\"Neden buradasın?\"");
                Offer(2, "\"Yolda bir şey gördün mü?\"");
                Offer(3, "Merkezden kayıtlara baktır");
                labels.Add("Karar ver");
                actions.Add(9);

                yield return Choose(choice, Name(id) + " kapıda bekliyor.", labels.ToArray());
                int action = actions[Mathf.Clamp(choice.Index, 0, actions.Count - 1)];
                if (action == 9) break;
                asked.Add(action);

                switch (action)
                {
                    case 0: yield return Say(id, "door.answer.name", DialogueTier.Trust, echo); break;
                    case 1: yield return Say(id, "door.answer.why", DialogueTier.Trust, echo); break;
                    case 2: yield return Say(id, "door.answer.seen", DialogueTier.Trust, echo); break;
                    case 3: yield return RegistryCheck(id, echo); break;
                }
            }

            var decision = new ChoiceResult();
            yield return Choose(decision, "Ne yapacaksın?", "İçeri al", "Kapıyı kapat");
            if (decision.Index == 0)
            {
                yield return Say(id, "door.accepted", DialogueTier.Trust, echo);
                World.AddResident(id, echo);
                admitted.Value = true;
                if (World.invitedNpcId == id) World.invitedNpcId = null;
                if (Cast != null) Cast.ShowInGuestRoom(id);
                Director.StartCoroutine(BarkWhenNear(id, "arrival", 4f, 120f));
            }
            else
            {
                yield return Say(id, "door.rejected", DialogueTier.Trust, echo);
                World.Reject(id, echo);
                if (echo) ReassignEcho(id);
                else World.deathsCausedCount++;
                if (Cast != null) Cast.Hide(id);
            }

            if (Cast != null) Cast.SetTalking(id, false);
            CloseEntrance();
        }

        private IEnumerator RegistryCheck(string id, bool echo)
        {
            yield return Radio("hq", "registry.lookup");
            DialogueSpeaker speaker = null;
            bool found = Game.Dialogue != null && Game.Dialogue.Database != null &&
                         Game.Dialogue.Database.TryGetSpeaker(id, out speaker) &&
                         !string.IsNullOrEmpty(speaker.RegistryQuestion);
            if (!found)
            {
                yield return Radio("hq", "registry.notfound");
                yield break;
            }

            yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, "[Merkezin verdiği soruyu sorarsın:] " + speaker.RegistryQuestion);
            yield return Say(id, "verify.answer", DialogueTier.Trust, echo);
            yield return Lines("hq", DialogueMode.Radio, echo
                ? "...Hayır. Kayıttaki cevap bu değil. Dikkatli ol, tatlım."
                : "Doğru. Kayıtla uyuşuyor.");
        }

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
            if (Cast != null) Cast.Hide(id);
        }

        // ------------------------------------------------------------------ chores and danger

        /// <summary>A chore, possibly with a companion. Rule 2: the hunt kills a player alone with the Echo.</summary>
        protected IEnumerator Chore(string taskId, string companion)
        {
            if (!string.IsNullOrEmpty(companion) && Cast != null) Cast.Hide(companion);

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
                yield return Die("deaths.sleep.killed");
            }

            if (!string.IsNullOrEmpty(companion) && Game.Dialogue != null) Game.Dialogue.Bark(companion, "bark.companion", Tier(companion), IsEcho(companion));
            yield return DoTask(taskId);
            if (!string.IsNullOrEmpty(companion) && Cast != null) Cast.ShowInGuestRoom(companion);
        }

        /// <summary>Firewood with the shadow between the trees (seen alone or with company).</summary>
        protected IEnumerator WoodRun(string companion)
        {
            if (!string.IsNullOrEmpty(companion) && Cast != null) Cast.Hide(companion);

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
                yield return Die("deaths.sleep.killed");
                    }

                    if (string.IsNullOrEmpty(companion)) yield return Think("wood.shadow.alone");
                    else yield return NpcSay(companion, "wood.shadow");
                }
                yield return null;
            }

            if (!string.IsNullOrEmpty(companion) && Cast != null) Cast.ShowInGuestRoom(companion);
        }

        /// <summary>
        /// "Run to the tower!" Escapable: reach the tower in time or die. Not escapable: the Echo
        /// catches the player after a few seconds whatever they do.
        /// </summary>
        protected IEnumerator Chase(bool escapable, float seconds, Ref<bool> survived)
        {
            survived.Value = false;
            if (Game.Flow != null) Game.Flow.SetPhase(GamePhase.Chase);
            if (Game.Weather != null) Game.Weather.SetOverride(1f, 2f);
            EchoStalker monster = EchoStalker.Instance;
            if (monster != null) monster.BeginChase(seconds);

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
                yield return DoTemp("flee", "Kaç!", TaskCompletion.Manual, "none", 1, 0f).AsTimeout(seconds);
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
