using System.Collections;
using System.Linq;
using UnityEngine;
using Yanki.Core;
using Yanki.Tasks;
using Yanki.World;

namespace Yanki.Scenario.Days
{
    /// <summary>
    /// Day 7. A settled Echo with company kills: with one other resident the player finds the body and
    /// is hunted down; with more, someone must be sent away. Otherwise the routine goes on.
    /// </summary>
    public class Day07Script : StoryDay
    {
        public override int Day => 7;

        public override IEnumerator Run()
        {
            PlaceResidents();
            yield return Wait(1f);
            // The morning after someone was turned away: the technician and his axe (once a run).
            yield return TechnicianAxeChaseIfDue();

            NpcRecord echo = World.Echo;
            if (echo != null && DeathPolicy.IsEchoSettled(World) && World.ResidentCount > 1)
            {
                string victim = Residents.FirstOrDefault(id => id != echo.id);
                bool twoOnly = World.ResidentCount == 2;
                World.MarkDead(victim, false);
                if (Cast != null)
                {
                    Cast.Hide(victim);
                    Cast.Show(victim, "corridor_body");
                }

                if (twoOnly)
                {
                    if (Cast != null) Cast.Hide(echo.id);
                    yield return Think("day7.empty");
                    yield return DoTask("search_tower");
                    if (Scares != null) yield return Scares.Hit(1f);
                    yield return Think("day7.body");
                    yield return Chase(false, 10f, new Ref<bool>());
                    yield break;
                }

                yield return DoTask("search_tower");
                if (Scares != null) yield return Scares.Hit(1f);
                yield return Think("day7.body");
                foreach (string id in Residents) yield return NpcSay(id, "react.body", Name(victim));
                yield return EveningRound(true);
            }
            else
            {
                // Someone stood in the doorway while the player slept.
                if (Residents.Count > 0)
                {
                    string watcher = echo != null ? echo.id : Residents[Random.Range(0, Residents.Count)];
                    yield return WatcherAtTheDoor(watcher);
                    yield return InterrogationRound();
                }
                yield return DoorVisitsDue();
                if (Residents.Count == 0) yield return DoorVisit(World.NextVisitor(), false, new Ref<bool>());
                yield return RadioCall(World.NextVisitor());
                yield return DoTask("light_stove");
                yield return EveningRound();
            }

            yield return Think("bed.prompt");
        }
    }
}
