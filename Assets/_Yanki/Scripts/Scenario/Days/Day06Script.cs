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
            // Someone waiting behind one of the tower's doors, whenever the player opens it.
            ArmQuietScare(QuietScare.BehindTheDoor);

            var residents = Residents;
            if (residents.Count > 0)
            {
                string twin = residents.FirstOrDefault(id => !IsEcho(id)) ?? residents[0];
                yield return DoTemp("talk_" + twin, "Misafirhanede " + Name(twin) + " ile konuş", TaskCompletion.Interact, "npc_" + twin, 1, 5f);
                yield return NpcSay(twin, "bark.idle");
                yield return DoubleInYard(twin);
                yield return Think("day6.double");

                Door entrance = Door.Find(EntranceId);
                if (entrance != null) entrance.SetOpenImmediate(false);
                Door.UnlockEntrance(this);
                PlayKnock();
                yield return Say(twin, "double.door", Tier(twin), true);
                yield return NpcSay(twin, "double.inside");

                var choice = new Dialogue.ChoiceResult();
                yield return Choose(choice, "Dışarıdaki ses " + Name(twin) + " gibi konuşuyor.", "Kapıyı aç", "Açma");
                if (choice.Index == 0)
                {
                    yield return DoTask("answer_door");
                    yield return Think("day6.nobody");
                }
                CloseEntrance();

                NpcRecord record = World.Get(twin);
                if (record != null) record.suspicion = Mathf.Min(2, record.suspicion + 1);
                if (residents.Count > 1)
                {
                    string other = residents.First(id => id != twin);
                    Director.StartCoroutine(Overheard(other, "accuse.other", twin));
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
