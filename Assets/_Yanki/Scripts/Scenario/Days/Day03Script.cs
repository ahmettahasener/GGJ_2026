using System.Collections;
using UnityEngine;
using Yanki.Core;
using Yanki.World;
using Yanki.Tasks;

namespace Yanki.Scenario.Days
{
    /// <summary>
    /// Day 3: whoever was invited knocks. The fuse trips: the lights die and, in a flicker, something
    /// stands at the end of the corridor. Residents react (or claim they saw nothing). The fuses,
    /// alone or with company; props moved; another call.
    /// </summary>
    public class Day03Script : StoryDay
    {
        public override int Day => 3;

        public override IEnumerator Run()
        {
            PlaceResidents();
            // Just up: a face at the radio-room window, out of the corner of the eye.
            Director.StartCoroutine(TechnicianAtWindowIfDue(true));
            yield return Wait(1f);
            // The morning after someone was turned away: the technician and his axe (once a run).
            bool axeChaseBefore = World.HasFlag(AxeChaseDone);
            yield return TechnicianAxeChaseIfDue();
            bool axeChased = !axeChaseBefore && World.HasFlag(AxeChaseDone);
            // A big, smiling stranger at the entrance (not on a morning the axe already came).
            bool bigManBefore = World.HasFlag(BigManSeenFlag);
            if (!axeChased) yield return BigManAtDoorIfDue();
            // Otherwise, someone is waiting right outside the radio-room door this morning.
            if (Residents.Count > 0 && World.HasFlag(BigManSeenFlag) == bigManBefore) yield return NpcBehindRadioDoor();

            yield return DoorVisitsDue();
            yield return Radio("sheriff", "radio.day3.check");

            // The lights die the moment the player steps out of the radio room into the corridor,
            // so the far end of it is right in front of them.
            if (Scares != null)
            {
                yield return Scares.WaitUntilStepOut("radio", 90f);
                yield return Scares.BlackoutFigure("day3.blackout.after");
            }
            // While the tower is dark, the fuse-room cupboard (shut on day two) comes open.
            GameObject cupboard = StoryProps.Instance != null ? StoryProps.Instance.Get("FuseCupboardDoor") : null;
            if (cupboard != null) cupboard.transform.localRotation = Quaternion.Euler(0f, -72f, 0f);
            yield return Think("day3.fuse.trip");
            // Dark tower: without the flashlight, getting it is the first thing to do.
            if (!global::Yanki.World.Flashlight.Owned)
            {
                yield return Think("day3.flashlight.need");
                yield return DoTemp("take_flashlight", "Telsiz masasındaki el fenerini al", TaskCompletion.Interact, "flashlight", 1, 1f);
            }
            foreach (string id in Residents)
            {
                // A human heard the bang too; the Echo saw nothing at all. One more thing to weigh.
                if (IsEcho(id)) yield return Lines(id, Dialogue.DialogueMode.Face, "Ne gördün? Ben bir şey görmedim. Sadece ışıklar gitti.");
                else yield return NpcSay(id, "bark.react.noise");
            }

            var companion = new Ref<string>();
            yield return CompanionChoice(companion);
            yield return Chore("fix_fuses", companion.Value);
            yield return Think("day3.props.moved");

            yield return Wait(2f);
            yield return RadioCall(World.NextVisitor());
            yield return EveningRound();
            yield return Think("bed.prompt");
        }
    }
}
