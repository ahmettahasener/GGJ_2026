using System.Collections;
using System.Linq;
using UnityEngine;
using Yanki.Core;
using Yanki.Tasks;
using Yanki.World;

namespace Yanki.Scenario.Days
{
    /// <summary>Day 8: firewood again. With the Echo as company it kills; alone, an escapable chase.</summary>
    public class Day08Script : StoryDay
    {
        public override int Day => 8;

        public override IEnumerator Run()
        {
            PlaceResidents();
            yield return Wait(1f);

            NpcRecord echo = World.Echo;
            if (echo != null && World.ResidentCount == 2)
            {
                // The Echo works on the other one; the player overhears.
                string other = Residents.FirstOrDefault(id => id != echo.id);
                yield return NpcSay(echo.id, "echo.persuade", Name(other));
            }
            else if (World.ResidentCount != 1)
            {
                yield return RadioCall(World.NextVisitor());
            }

            var companion = new Ref<string>();
            yield return CompanionChoice(companion);
            yield return WoodRun(companion.Value);

            if (string.IsNullOrEmpty(companion.Value))
            {
                yield return Think("day8.chase.start");
                var safe = new Ref<bool>();
                yield return Chase(true, 28f, safe);
                yield return Think("day8.chase.safe");
            }

            yield return DoTask("light_stove");
            yield return ExpelChoice(false);
            yield return Think("bed.prompt");
        }
    }
}
