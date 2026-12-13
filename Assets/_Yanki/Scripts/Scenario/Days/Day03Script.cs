using System.Collections;
using System.Linq;
using UnityEngine;
using Yanki.Core;
using Yanki.Tasks;
using Yanki.World;

namespace Yanki.Scenario.Days
{
    /// <summary>Day 3: the invited guest knocks, the fuse trips (alone or with company), another call.</summary>
    public class Day03Script : StoryDay
    {
        public override int Day => 3;

        public override IEnumerator Run()
        {
            PlaceResidents();
            yield return Wait(1f);

            string invited = World.invitedNpcId;
            if (!string.IsNullOrEmpty(invited))
            {
                World.invitedNpcId = null;
                yield return DoorVisit(invited, true, new Ref<bool>());
            }

            yield return Radio("sheriff", "radio.day3.check");

            yield return Wait(3f);
            yield return Think("day3.fuse.trip");
            var companion = new Ref<string>();
            yield return CompanionChoice(companion);
            yield return Chore("fix_fuses", companion.Value);
            yield return Think("day3.props.moved");

            yield return Wait(2f);
            yield return RadioCall(World.NextVisitor());
            yield return Think("bed.prompt");
        }
    }
}
