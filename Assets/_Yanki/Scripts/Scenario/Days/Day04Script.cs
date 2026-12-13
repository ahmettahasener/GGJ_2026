using System.Collections;
using System.Linq;
using UnityEngine;
using Yanki.Core;
using Yanki.Tasks;
using Yanki.World;

namespace Yanki.Scenario.Days
{
    /// <summary>Day 4: the sheriff visits (the deer), binoculars from the lookout, a guest at the door.</summary>
    public class Day04Script : StoryDay
    {
        public override int Day => 4;

        public override IEnumerator Run()
        {
            PlaceResidents();
            CarIntroSequence car = Object.FindFirstObjectByType<CarIntroSequence>();
            if (car != null) car.ShowParked(true);
            yield return Wait(1f);
            yield return Think("day4.sheriff.car");

            yield return AnswerDoor();
            if (Cast != null) Cast.Show("sheriff", "door");
            yield return Say("sheriff", "day4.visit.door");
            yield return Say("sheriff", "day4.visit.verify");
            yield return Say("sheriff", World.ResidentCount > 0 ? "day4.visit.withGuests" : "day4.visit.alone");
            yield return Say("sheriff", "day4.visit.deer");
            yield return Say("sheriff", "day4.visit.leave");
            CloseEntrance();
            if (Cast != null) Cast.Hide("sheriff");
            if (car != null) car.ShowParked(false);

            yield return Think("day4.binoculars");
            yield return DoTask("find_deer");
            yield return Think("day4.deer.found");

            yield return Wait(4f);
            string visitor = World.invitedNpcId;
            bool invited = !string.IsNullOrEmpty(visitor);
            if (!invited) visitor = World.NextVisitor();
            World.invitedNpcId = null;
            yield return DoorVisit(visitor, invited, new Ref<bool>());
            yield return Think("bed.prompt");
        }
    }
}
