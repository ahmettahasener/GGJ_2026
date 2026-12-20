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
                    // Together, shoulder to shoulder, up the same path: one start, a step apart.
                    Vector3 door = Cast.SpotPosition("door");
                    Vector3 start = ApproachPoint(door);
                    Vector3 toDoor = door - start;
                    toDoor.y = 0f;
                    Vector3 side = Vector3.Cross(Vector3.up, toDoor.sqrMagnitude > 0.01f ? toDoor.normalized : Vector3.forward);
                    Vector3 startB = start + side * 0.9f;
                    if (UnityEngine.AI.NavMesh.SamplePosition(startB, out UnityEngine.AI.NavMeshHit hitB, 1.5f, UnityEngine.AI.NavMesh.AllAreas)) startB = hitB.position;
                    Director.StartCoroutine(WalkUpToDoor("officerB", "door2", startB));
                    yield return WalkUpToDoor("officerA", "door", start);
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
