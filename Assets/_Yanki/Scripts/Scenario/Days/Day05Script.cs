using System.Collections;
using System.Linq;
using UnityEngine;
using Yanki.Core;
using Yanki.Tasks;
using Yanki.World;

namespace Yanki.Scenario.Days
{
    /// <summary>
    /// Day 5. Nobody let in so far: the scream, the sheriff's body, the Echo breaks in (death).
    /// Otherwise: interrogation, firewood, the stove, a radio call, and maybe sending someone away.
    /// </summary>
    public class Day05Script : StoryDay
    {
        public override int Day => 5;

        public override IEnumerator Run()
        {
            PlaceResidents();
            yield return Wait(1f);

            if (World.ResidentCount == 0)
            {
                yield return Alone();
                yield break;
            }

            yield return InterrogationRound();
            var companion = new Ref<string>();
            yield return CompanionChoice(companion);
            yield return WoodRun(companion.Value);
            yield return DoTask("light_stove");
            yield return Think("day5.stove");

            yield return Wait(2f);
            yield return RadioCall(World.NextVisitor());
            yield return ExpelChoice(false);
            yield return Think("bed.prompt");
        }

        private IEnumerator Alone()
        {
            yield return Think("day5.scream");
            CarIntroSequence car = Object.FindFirstObjectByType<CarIntroSequence>();
            if (car != null) car.ShowParked(true);
            if (Cast != null) Cast.Show("blood_trail", "blood_trail");

            yield return DoTask("go_yard");
            yield return Think("day5.sheriffCar");
            yield return Think("day5.bloodTrail");
            if (Cast != null)
            {
                // The baked body (eyes gone, blood), not the living sheriff tipped over.
                if (Cast.Has("sheriff_corpse")) Cast.Show("sheriff_corpse", "forest_corpse");
                else Cast.Show("sheriff", "forest_body");
            }
            yield return DoTask("follow_blood");
            yield return Think("day5.body");
            World.sheriffAlive = false;

            // Run back. Nothing catches the player out here; the storm and the noise only stop inside.
            if (Game.Weather != null) Game.Weather.SetOverride(1f, 3f);
            yield return DoTask("run_to_tower");
            CloseEntrance();
            if (Game.Weather != null) Game.Weather.ClearOverride(8f);
            yield return Think("day5.insideSafe");
            yield return DoTask("call_help");
            yield return Radio("hq", "day5.help");
            yield return Think("day5.glass");
            yield return Chase(false, 9f, new Ref<bool>());
        }
    }
}
