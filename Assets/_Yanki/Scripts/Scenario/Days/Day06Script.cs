using System.Collections;
using System.Linq;
using UnityEngine;
using Yanki.Core;
using Yanki.Tasks;
using Yanki.World;

namespace Yanki.Scenario.Days
{
    /// <summary>Day 6: someone who looks like a resident is outside and begs to be let in. More calls.</summary>
    public class Day06Script : StoryDay
    {
        public override int Day => 6;

        public override IEnumerator Run()
        {
            PlaceResidents();
            yield return Wait(1f);

            var residents = Residents;
            if (residents.Count > 0)
            {
                string twin = residents.FirstOrDefault(id => !IsEcho(id)) ?? residents[0];
                yield return Think("event.windowShadow");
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
                yield return InterrogationRound();
            }
            else
            {
                yield return DoorVisit(World.NextVisitor(), false, new Ref<bool>());
            }

            yield return Wait(2f);
            yield return RadioCall(World.NextVisitor());
            yield return DoTask("light_stove");
            yield return ExpelChoice(false);
            yield return Think("bed.prompt");
        }
    }
}
