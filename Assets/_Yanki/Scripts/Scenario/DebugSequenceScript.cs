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
                    var runnerSeen = new Ref<bool>();
                    if (Scares != null) yield return Scares.RustleAndRunner(20f, runnerSeen);
                    if (runnerSeen.Value) yield return Think("wood.shadow.alone");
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

                case "evening_lineup":
                    PlaceResidents();
                    yield return Wait(1.5f);
                    yield return EveningLineup(false);
                    break;

                case "morning_accusation":
                case "ignored_demand":
                    PlaceResidents();
                    yield return Wait(1f);
                    yield return MorningEvent();
                    break;

                case "full_tower":
                {
                    PlaceResidents();
                    yield return Wait(1f);
                    string newcomer = World.visitorQueue.FirstOrDefault(v => (World.Get(v) == null || !World.Get(v).IsResident) && v != World.echoId);
                    var admitted = new Ref<bool>();
                    yield return DoorVisit(newcomer, false, admitted);
                    break;
                }

                case "expel_now":
                {
                    PlaceResidents();
                    yield return Wait(1f);
                    string echo = World.Echo != null ? World.Echo.id : null;
                    string other = Residents.First(id => id != echo);
                    yield return ExpelledByResidents(echo, other);
                    break;
                }

                case "peek_pose":
                {
                    PlaceResidents();
                    yield return Wait(1f);
                    if (Scares != null && Scares.TryAnchor("window_radio_north_a", out Transform w))
                    {
                        var seen = new Ref<bool>();
                        yield return PeerThroughWindow("technician", w, false, seen, 600f, true, (World.day & 1) == 0);
                    }
                    break;
                }

                case "axe_door":
                    yield return AxeDoorTest();
                    break;

                case "radio_aftermath":
                {
                    PlaceResidents();
                    yield return Wait(1f);
                    string caller = World.visitorQueue.FirstOrDefault(v => World.Get(v) == null || !World.Get(v).IsResident);
                    yield return RadioCall(caller);
                    break;
                }

                case "tech_window":
                    PlaceResidents();
                    World.ClearFlag("event:techWindow");
                    yield return TechnicianAtWindowIfDue();
                    break;

                case "radio_knock":
                    PlaceResidents();
                    {
                        Door radio = Door.Find("radio");
                        string who = Residents.FirstOrDefault();
                        if (radio != null && who != null && Game.Player != null)
                        {
                            radio.SetOpenImmediate(false);
                            Game.Player.GetComponent<Yanki.Player.PlayerMotor>().Teleport(new Vector3(5.0f, 3.2f, 8.5f), Quaternion.LookRotation(Vector3.back));
                            yield return Wait(1f);
                            Debug.Log("[RadioKnock] side " + radio.SideOf(Game.Player.transform.position));
                            yield return KnockAtRadioDoor(who, Cast.Body(who).GetComponent<ResidentBrain>(), radio);
                            Debug.Log("[RadioKnock] done");
                        }
                    }
                    break;

                case "chat_test":
                    PlaceResidents();
                    break;

                case "corner_scare":
                    PlaceResidents();
                    ArmQuietScare(QuietScare.RoundTheCorner, 600f);
                    break;

                case "wake_face":
                    PlaceResidents();
                    World.SetFlag("wakeface.openNight:" + (World.day - 1));
                    World.SetFlag("wakeface.openNight:" + (World.day - 2));
                    if (Game.Player != null && Game.Fader != null)
                    {
                        Game.Fader.SetBlack();
                        Yanki.Player.BedCamera.SetLying(Game.Player);
                        yield return Wait(0.5f);
                        if (Yanki.Scenario.Scares.WakeFace.Due(World)) yield return Yanki.Scenario.Scares.WakeFace.Play(World);
                        yield return Game.Fader.FadeIn(1.5f);
                        yield return Yanki.Player.BedCamera.GetUp(Game.Player);
                    }
                    break;

                case "tech_window_day3":
                    PlaceResidents();
                    World.ClearFlag("event:techWindow3");
                    if (Game.Player != null)
                    {
                        Yanki.Player.BedCamera.SetLying(Game.Player);
                        yield return Wait(1.5f);
                        yield return Yanki.Player.BedCamera.GetUp(Game.Player);
                    }
                    yield return TechnicianAtWindowIfDue(true);
                    break;

                case "bed_window_day5":
                    PlaceResidents();
                    yield return Wait(1f);
                    yield return RestlessNight();
                    break;

                case "body_wardrobe":
                {
                    PlaceResidents();
                    yield return Wait(1f);
                    string victim = Residents.FirstOrDefault(r => r != World.echoId);
                    if (victim != null)
                    {
                        World.MarkDead(victim, false);
                        // Always the wardrobe here, whatever the run would pick.
                        yield return FindTheBodyAt(victim, "wardrobe");
                        yield return EveningLineup(false);
                    }
                    break;
                }

                case "roof_duty":
                {
                    PlaceResidents();
                    yield return Wait(1f);
                    string victim = Residents.FirstOrDefault(r => r != World.echoId);
                    if (victim != null)
                    {
                        Director.StartCoroutine(RoofFindings(victim));
                        yield return RoofDuty(victim);
                        yield return Wait(3f);
                        World.echoId = victim;
                        yield return DoorVisit(victim, true, new Ref<bool>(), true);
                    }
                    break;
                }

                case "alone_chore":
                    PlaceResidents();
                    World.ClearFlag("hurtAlone");
                    yield return Wait(1f);
                    yield return Chore("fix_fuses", null);
                    break;

                case "unease":
                    PlaceResidents();
                    yield return Wait(600f);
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
