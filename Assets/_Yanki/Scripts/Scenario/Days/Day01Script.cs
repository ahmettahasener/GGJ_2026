using System.Collections;
using UnityEngine;
using Yanki.Core;
using Yanki.Tasks;

namespace Yanki.Scenario.Days
{
    /// <summary>
    /// Day 1: arrival and exploration, then the unanswered call for help.
    /// Starts with the sheriff's car ride (CarIntroSequence), then the rooms, the radio, the notes
    /// and the yard (three clues about Thomas) in any order.
    /// </summary>
    public class Day01Script : DayScript
    {
        public override int Day => 1;

        public override IEnumerator Run()
        {
            // Opening ride in the sheriff's car (player can only look around).
            CarIntroSequence intro = Object.FindFirstObjectByType<CarIntroSequence>();
            if (intro != null && intro.IsPrepared && !intro.HasPlayed) yield return intro.Play();

            yield return Wait(0.5f);
            yield return Think("day1.wake");

            // Exploration tasks can be done in any order; each one gets its own inner-voice reaction.
            ActiveTask rooms = Game.Tasks.StartTask("inspect_rooms");
            ActiveTask radio = Game.Tasks.StartTask("check_radio");
            ActiveTask notes = Game.Tasks.StartTask("read_notes");
            ActiveTask yard = Game.Tasks.StartTask("inspect_yard");
            bool yardReacted = false;
            bool radioReacted = false;
            bool notesReacted = false;

            yield return Think("day1.yard.go");

            while (!rooms.IsFinished || !radio.IsFinished || !notes.IsFinished || !yard.IsFinished)
            {
                if (yard.IsCompleted && !yardReacted)
                {
                    yardReacted = true;
                    yield return Think("day1.yard.done");
                }

                if (radio.IsCompleted && !radioReacted)
                {
                    radioReacted = true;
                    yield return Think("day1.radioRoom");
                }

                if (notes.IsCompleted && !notesReacted)
                {
                    notesReacted = true;
                    yield return Think("day1.note.found");
                }

                yield return null;
            }

            // A broken call for help comes in; the player answers, nobody replies.
            yield return Wait(2f);
            yield return Radio("hq", "day1.unanswered");
            yield return DoTask("answer_radio");
            yield return Radio("hq", "day1.unanswered.afterPlayer");
            yield return Think("day1.radio.noAnswer");

            yield return Wait(1.5f);
            yield return Think("day1.bed");
            yield return Think("bed.prompt");
        }
    }
}
