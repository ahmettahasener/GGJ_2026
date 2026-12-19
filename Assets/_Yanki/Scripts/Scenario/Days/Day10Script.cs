using System.Collections;
using System.Linq;
using UnityEngine;
using Yanki.Core;
using Yanki.Tasks;
using Yanki.World;

namespace Yanki.Scenario.Days
{
    /// <summary>Day 10: relief. Good ending with the new operator, or the officers at the door.</summary>
    public class Day10Script : StoryDay
    {
        public override int Day => 10;

        /// <summary>A point far down the road (south of the yard).</summary>
        private static Vector3 ScareFar() => new Vector3(0f, 0f, -80f);

        public override IEnumerator Run()
        {
            if (Game.Weather != null) Game.Weather.TransitionTo(Atmosphere.WeatherKind.Overcast, 20f);
            NpcRecord echo = World.Echo;
            if (World.ResidentCount == 1 && echo != null)
            {
                // Alone in the tower with it through the night: the morning never comes.
                yield return NightTerror.WakeToIt();
                yield break;
            }

            PlaceResidents();
            yield return Wait(1f);

            if (EndingPolicy.IsBadEnding(World, Game.Flow != null ? Game.Flow.Balance.BadEndingThreshold : 3))
            {
                // Sirens far down the road first, then the thought, then two officers walk up.
                if (Scares != null) Scares.SoundAt(Yanki.Scenario.Scares.ScareSound.Siren, ScareFar(), 1f, 200f);
                yield return Wait(2.5f);
                yield return Think("day10.bad.sirens");
                if (Cast != null)
                {
                    Director.StartCoroutine(WalkUpToDoor("officerB", "door2"));
                    yield return WalkUpToDoor("officerA", "door");
                }
                yield return AnswerDoor();
                yield return Say("endings.badEnding.officers", "door");
                yield return End(EndingType.Bad, "badEnding.credits");
            }

            yield return Think("day10.morning");
            CarIntroSequence car = Object.FindFirstObjectByType<CarIntroSequence>();
            if (car != null) car.ShowParked(true);
            if (Cast != null)
            {
                Cast.Show("sheriff", "yard_sheriff");
                Cast.Show("eddie", "yard_eddie");
            }

            yield return DoTask("meet_relief");
            yield return Say("sheriff", "day10.good.arrival");
            yield return Say("endings.newOperator", "greet");

            string[] keys = { "warn.radio", "warn.door", "warn.alone", "warn.breath", "warn.notes" };
            string[] labels =
            {
                "\"Telsizde yer ve isim söyleme.\"", "\"Kapıyı açmadan, telsizde söylenmemiş bir şey sor.\"",
                "\"Kimseyle yalnız kalma.\"", "\"Nefesine bak.\"", "\"Thomas'ın defterlerini oku.\""
            };
            var left = Enumerable.Range(0, keys.Length).ToList();
            for (int round = 0; round < 3; round++)
            {
                var choice = new Dialogue.ChoiceResult();
                yield return Choose(choice, "Eddie'ye ne söylüyorsun?", left.Select(i => labels[i]).ToArray());
                int pick = left[Mathf.Clamp(choice.Index, 0, left.Count - 1)];
                left.Remove(pick);
                yield return Say("endings.newOperator", keys[pick]);
            }

            yield return Say("endings.newOperator", "farewell");
            yield return Say("sheriff", "day10.good.farewell");
            yield return DoTask("get_in_car");
            yield return End(EndingType.Good, "goodEnding.credits");
        }
    }
}
