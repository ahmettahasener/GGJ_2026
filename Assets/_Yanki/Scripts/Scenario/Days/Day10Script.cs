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

        public override IEnumerator Run()
        {
            if (Game.Weather != null) Game.Weather.TransitionTo(Atmosphere.WeatherKind.Overcast, 20f);
            NpcRecord echo = World.Echo;
            if (World.ResidentCount == 1 && echo != null)
            {
                yield return EchoTakes();
                yield return Die("deaths.sleep.killed");
            }

            PlaceResidents();
            yield return Wait(1f);

            if (EndingPolicy.IsBadEnding(World, Game.Flow != null ? Game.Flow.Balance.BadEndingThreshold : 3))
            {
                yield return Think("day10.bad.sirens");
                yield return AnswerDoor();
                if (Cast != null)
                {
                    Cast.Show("officerA", "door");
                    Cast.Show("officerB", "door2");
                }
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
