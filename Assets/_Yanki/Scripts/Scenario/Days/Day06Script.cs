using System.Collections;
using System.Linq;
using UnityEngine;
using Yanki.Core;
using Yanki.Tasks;
using Yanki.World;

namespace Yanki.Scenario.Days
{
    /// <summary>
    /// Day 6: one of the residents stands in the yard, staring up at the window, while the same
    /// person sits in the guest room. Then the one outside knocks and says the one inside is the
    /// Echo. Guests overheard doubting each other; more people at the door; who goes tonight.
    /// </summary>
    public class Day06Script : StoryDay
    {
        public override int Day => 6;

        public override IEnumerator Run()
        {
            PlaceResidents();
            yield return Wait(1f);
            // The morning after someone was turned away: the technician and his axe (once a run).
            yield return TechnicianAxeChaseIfDue();
            // Whoever is waiting at the radio-room door this morning, and what they have to say.
            yield return MorningEvent();
            // Someone waiting behind one of the tower's doors, whenever the player opens it.
            ArmQuietScare(QuietScare.BehindTheDoor);

            var residents = Residents;
            if (residents.Count > 0)
            {
                string twin = residents.FirstOrDefault(id => !IsEcho(id)) ?? residents[0];
                yield return DoTemp("talk_" + twin, "Misafirhanede " + Name(twin) + " ile konuş", TaskCompletion.Interact, "npc_" + twin, 1, 5f);
                yield return NpcSay(twin, "bark.idle");

                // Out in the yard, the same person who is sitting inside; it comes up the steps.
                var clone = new Ref<GameObject>();
                var seenInYard = new Ref<bool>();
                Door entrance = Door.Find(EntranceId);
                if (entrance != null) entrance.SetOpenImmediate(false);
                yield return DoubleWalksToDoor(twin, clone, seenInYard);
                if (seenInYard.Value) yield return Think("day6.double");

                // It knocks. Face to face through the glass: that is when it lands.
                Door.UnlockEntrance(this);
                PlayKnock();
                var faced = new Ref<bool>();
                if (clone.Value != null)
                {
                    ActiveTask look = Game.Tasks != null
                        ? Game.Tasks.StartTask(new TaskDefinition { id = "double_look", title = "Kapıya bak", completion = TaskCompletion.Manual, targetId = "none", requiredCount = 1, timeCostMinutes = 0f })
                        : null;
                    Director.StartCoroutine(KnockWhileWaiting(() => faced.Value || clone.Value == null, 7f));
                    yield return FaceThroughTheGlass(clone.Value, faced);
                    if (look != null && Game.Tasks != null) Game.Tasks.CancelTask("double_look");
                }
                yield return SayThroughDoor(twin, "double.door", true);
                yield return NpcSay(twin, "double.inside");

                var choice = new Dialogue.ChoiceResult();
                yield return Choose(choice, "Dışarıdaki ses " + Name(twin) + " gibi konuşuyor.", "Kapıyı aç", "Açma");
                if (choice.Index == 0)
                {
                    // The lights stutter as the handle turns; when they steady, nobody is there.
                    if (Scares != null) Director.StartCoroutine(Scares.PowerStutter(0.9f));
                    yield return Wait(0.45f);
                    if (clone.Value != null) Object.Destroy(clone.Value);
                    yield return DoTask("answer_door");
                    yield return Think("day6.nobody");
                }
                else if (clone.Value != null)
                {
                    // It looks a moment longer, then goes back down the steps and is not there.
                    yield return Wait(2.5f);
                    GameObject gone = clone.Value;
                    for (float t = 0f; t < 40f && gone != null && Scares != null && Scares.BodyInView(gone); t += Time.deltaTime) yield return null;
                    if (gone != null) Object.Destroy(gone);
                }
                CloseEntrance();

                NpcRecord record = World.Get(twin);
                if (record != null) record.suspicion = Mathf.Min(2, record.suspicion + 1);
                if (residents.Count > 1)
                {
                    string other = residents.First(id => id != twin);
                    Director.StartCoroutine(OverheardLines(other, new[] { AccusationLine(other, twin) }, twin));
                }
                yield return InterrogationRound();
            }

            yield return DoorVisitsDue();
            if (residents.Count == 0) yield return DoorVisit(World.NextVisitor(), false, new Ref<bool>());

            yield return Wait(2f);
            yield return RejectedCallsBack();
            yield return RadioCall(World.NextVisitor());
            yield return DoTask("light_stove");
            yield return EveningRound();
            yield return Think("bed.prompt");
        }
    }
}
