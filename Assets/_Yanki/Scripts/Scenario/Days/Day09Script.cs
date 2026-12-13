using System.Collections;
using System.Linq;
using UnityEngine;
using Yanki.Core;
using Yanki.Tasks;
using Yanki.World;

namespace Yanki.Scenario.Days
{
    /// <summary>Day 9: the blizzard. Outcomes by who is left, then headquarters asks for a report.</summary>
    public class Day09Script : StoryDay
    {
        public override int Day => 9;

        public override IEnumerator Run()
        {
            if (Game.Weather != null) Game.Weather.TransitionTo(Atmosphere.WeatherKind.Blizzard, 8f);
            PlaceResidents();
            yield return Wait(1.5f);
            yield return Think("day9.storm");

            NpcRecord echo = World.Echo;
            int count = World.ResidentCount;
            if (count == 1 && echo != null)
            {
                if (Cast != null) Cast.Hide(echo.id);
                yield return Think("day9.alone");
                yield return Chase(false, 9f, new Ref<bool>());
                yield break;
            }

            if (count == 2 && echo != null)
            {
                string other = Residents.First(id => id != echo.id);
                yield return NpcSay(other, "vote.against_player");
                yield return NpcSay(echo.id, "vote.against_player");
                yield return Die("deaths.frozen.expelled");
            }

            string roofVictim = null;
            if (count == 2)
            {
                var residents = Residents;
                string accuser = residents[0], accused = residents[1];
                yield return NpcSay(accuser, "accuse.other", Name(accused));
                yield return NpcSay(accused, "defend.other", Name(accuser));
                NpcRecord record = World.Get(accused);
                if (record != null) record.status = NpcStatus.Gone;
                if (Cast != null) Cast.Hide(accused);
                yield return Think("day9.sentAway");
            }
            else if (count > 2)
            {
                var residents = Residents;
                var choice = new Dialogue.ChoiceResult();
                yield return Choose(choice, "Anteni temizlemesi için kimi çatıya gönderiyorsun?", residents.Select(Name).ToArray());
                roofVictim = residents[Mathf.Clamp(choice.Index, 0, residents.Count - 1)];
                yield return NpcSay(roofVictim, "duty.accept");
                if (Cast != null) Cast.Hide(roofVictim);
                yield return Wait(6f);
                yield return Think("day9.roofScream");
                World.MarkDead(roofVictim, false);
            }

            yield return Wait(2f);
            yield return Radio("hq", "day9.report.request");
            var report = new Dialogue.ChoiceResult();
            yield return Choose(report, "Merkeze ne diyorsun?", "\"Herkes iyi.\"", "\"Kayıplarımız var.\"", "\"Yalnızım.\"");
            yield return Radio("hq", report.Index == 0 ? "day9.report.allWell" : report.Index == 1 ? "day9.report.losses" : "day9.report.alone");
            yield return Radio("hq", "day9.relief");

            if (!string.IsNullOrEmpty(roofVictim))
            {
                // The one sent to the roof knocks. It is not them any more.
                yield return Wait(3f);
                World.echoId = roofVictim;
                yield return DoorVisit(roofVictim, true, new Ref<bool>(), true);
            }

            yield return ExpelChoice(false);
            yield return Think("bed.prompt");
        }
    }
}
