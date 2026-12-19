using System.Collections;
using System.Linq;
using UnityEngine;
using Yanki.Core;
using Yanki.Scenario.Days;
using Yanki.World;

namespace Yanki.Scenario
{
    /// <summary>
    /// The first day of a debug scenario (see <see cref="DebugScenarios"/>). Story moments that
    /// grow out of a day run that day's real script in the prepared world; scares are played on
    /// their own, straight away, and the day then falls through to bed time.
    /// </summary>
    public class DebugSequenceScript : StoryDay
    {
        private readonly string sequence;
        private readonly int day;

        public DebugSequenceScript(string sequence, int day)
        {
            this.sequence = sequence;
            this.day = day;
        }

        public override int Day => day;

        public override IEnumerator Run()
        {
            if (Game.Flow != null) Game.Flow.IsDebugRun = true;
            Debug.Log($"[Debug] Scenario '{sequence}' on day {day}.");
            switch (sequence)
            {
                case "scare_blackout":
                {
                    PlaceResidents();
                    // In the radio room, facing its door: it happens on the step out into the corridor.
                    Door radioDoor = Door.Find("radio");
                    if (radioDoor != null && Game.Player != null)
                    {
                        Vector3 inRoom = radioDoor.OutsidePoint(radioDoor.FramePosition, -2f);
                        if (UnityEngine.AI.NavMesh.SamplePosition(inRoom, out UnityEngine.AI.NavMeshHit hit, 2f, UnityEngine.AI.NavMesh.AllAreas)) inRoom = hit.position;
                        Vector3 toDoor = radioDoor.FramePosition - inRoom;
                        toDoor.y = 0f;
                        Game.Player.Teleport(inRoom + Vector3.up * 0.95f, Quaternion.LookRotation(toDoor));
                    }
                    yield return Wait(1f);
                    if (Scares != null)
                    {
                        yield return Scares.WaitUntilStepOut("radio", 60f);
                        yield return Scares.BlackoutFigure("day3.blackout.after");
                    }
                    break;
                }

                case "scare_binocular":
                {
                    StoryProps.Set("Deer", true);
                    yield return Think("day4.binoculars");
                    BinocularTarget deer = BinocularTarget.All.FirstOrDefault(t => t != null && t.Id == "deer");
                    if (Scares != null && deer != null) Director.StartCoroutine(Scares.BinocularFigure(deer.transform.position, "day4.binocular.figure"));
                    yield return DoTask("find_deer");
                    yield return Think("day4.deer.found");
                    break;
                }

                case "scare_treefigure":
                    yield return Think("debug.treefigure.go");
                    yield return DoTask("go_yard");
                    if (Scares != null) yield return Scares.TreeFigure(30f, true, "wood.shadow.hint", null);
                    yield return Think("wood.shadow.alone");
                    break;

                case "scare_glass":
                {
                    yield return Wait(2f);
                    Vector3 breakIn = Day05Script.BreakGuestWindow();
                    if (Scares != null)
                    {
                        if (Scares.Audio != null) Scares.Audio.Stinger(Yanki.Scenario.Scares.StingerKind.Mid, 0.9f);
                        Scares.Cam.Pulse(0.9f, 6f, 160f);
                        if (Scares.Audio != null) Scares.Audio.Heart = 1f;
                    }
                    yield return Wait(1.2f);
                    yield return Think("day5.glass");
                    yield return Chase(false, 9f, new Ref<bool>(), breakIn);
                    break;
                }

                case "axe_chase":
                    PlaceResidents();
                    yield return Wait(1f);
                    World.SetFlag("axeChase.done");
                    yield return TechnicianAxeChase();
                    break;

                default:
                {
                    // The real day, in the prepared world.
                    DayScript real = DayScriptRegistry.Create(day);
                    if (real == null) break;
                    real.Bind(Director);
                    yield return real.Run();
                    break;
                }
            }
        }
    }
}
