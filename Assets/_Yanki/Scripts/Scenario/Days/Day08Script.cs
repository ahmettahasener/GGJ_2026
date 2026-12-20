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
            // The morning after someone was turned away: the technician and his axe (once a run).
            yield return TechnicianAxeChaseIfDue();
            // Whoever is waiting at the radio-room door this morning, and what they have to say.
            yield return MorningEvent();
            // Down the corridor, the guest room door: someone bursts out of it at the player.
            ArmQuietScare(QuietScare.OutOfTheGuestRoom);

            NpcRecord echo = World.Echo;
            if (echo != null && World.ResidentCount == 2)
            {
                // The Echo works on the other one; the player overhears.
                string other = Residents.FirstOrDefault(id => id != echo.id);
                // Only if the player walks by: the Echo, quietly, working on the other one.
                yield return Overheard(echo.id, "echo.persuade", other);
            }
            else if (World.ResidentCount != 1)
            {
                yield return RadioCall(World.NextVisitor());
            }

            yield return DoorVisitsDue();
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
            yield return EveningRound();
            yield return Think("bed.prompt");
        }
    }
}
