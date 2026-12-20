using System.Collections;
using UnityEngine;
using Yanki.Core;
using Yanki.Tasks;
using ScareSound = Yanki.Scenario.Scares.ScareSound;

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
            StoryDay.ResetOnceScares();
            // Opening ride in the sheriff's car (player can only look around).
            CarIntroSequence intro = Object.FindFirstObjectByType<CarIntroSequence>();
            if (intro != null && intro.IsPrepared && !intro.HasPlayed) yield return intro.Play();

            yield return Wait(0.5f);
            yield return Think("day1.wake");

            // Exploration tasks can be done in any order; each one gets its own inner-voice reaction.
            ActiveTask rooms = Game.Tasks.StartTask("inspect_rooms");
            ActiveTask radio = Game.Tasks.StartTask("check_radio");
            ActiveTask notes = Game.Tasks.StartTask("read_notes");
            // The yard: three places with something to see, each its own task.
            ActiveTask shed = Game.Tasks.StartTask("inspect_woodshed");
            ActiveTask outhouse = Game.Tasks.StartTask("inspect_outhouse");
            ActiveTask tracks = Game.Tasks.StartTask("inspect_tracks");
            ActiveTask basement = Game.Tasks.StartTask("inspect_basement");
            bool upstairsDone = false;
            bool yardReacted = false;
            bool radioReacted = false;
            bool notesReacted = false;
            bool watcherShown = false;

            yield return Think("day1.yard.go");

            while (!rooms.IsFinished || !radio.IsFinished || !notes.IsFinished || !YardFinished(shed, outhouse, tracks)
                   || (basement != null && !basement.IsFinished) || !upstairsDone)
            {
                // The first thing seen: out in the yard, looking out over the open ground, someone
                // watches from behind a tree in that direction, and slips back behind it.
                if (!watcherShown && Scares != null && PlayerOutdoors(9f) && LookingOutward())
                {
                    var placed = new Ref<bool>();
                    yield return Scares.TreePeek("event.treeWatcher", placed);
                    watcherShown = placed.Value;
                }

                if (YardFinished(shed, outhouse, tracks) && !yardReacted)
                {
                    yardReacted = true;
                    yield return Think("day1.yard.done");
                }

                // Down in the basement, both rooms seen: someone crosses the floor right above.
                if (!upstairsDone && (basement == null || basement.IsFinished))
                {
                    upstairsDone = true;
                    if (basement != null && basement.IsCompleted && Scares != null)
                    {
                        yield return Wait(2f);
                        yield return Scares.FootstepsOverhead(new Vector3(-6.5f, 2.25f, 1.2f), new Vector3(-1.5f, 2.25f, 3.8f), 7);
                        yield return Think("day1.upstairs.steps");
                    }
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

            // The lookout's binoculars: scan the tree line. Someone is already looking back.
            yield return Think("day1.binoculars");
            bool peekDone = false;
            if (Scares != null) Director.StartCoroutine(RunThen(Scares.BinocularPeek("day1.binoculars.after"), () => peekDone = true));
            else peekDone = true;
            yield return DoTemp("watch_forest", "Dürbünle orman sınırını gözetle", TaskCompletion.Interact, "binoculars", 1, 10f);
            for (float t = 0f; t < 90f && !peekDone; t += Time.deltaTime) yield return null;

            // A broken call for help comes in; the player answers, nobody replies.
            yield return Wait(2f);
            yield return Radio("hq", "day1.unanswered");
            yield return DoTask("answer_radio");
            yield return Radio("hq", "day1.unanswered.afterPlayer");
            // Under the static, breathing. Close. From the speaker on the desk.
            if (Scares != null) Scares.SoundAtAnchor(ScareSound.Breath, "radio_desk", 0.9f);
            yield return Wait(2.5f);
            yield return Think("day1.radio.noAnswer");

            yield return Wait(1.5f);
            yield return Think("day1.bed");
            yield return Think("bed.prompt");
        }

        /// <summary>The view points away from the tower, out over the yard and the trees.</summary>
        private static bool LookingOutward()
        {
            Camera cam = Camera.main;
            if (cam == null || Game.Player == null) return false;
            Vector3 from = Game.Player.transform.position;
            from.y = 0f;
            Vector3 look = cam.transform.forward;
            look.y = 0f;
            return from.sqrMagnitude > 1f && look.sqrMagnitude > 0.01f && Vector3.Dot(look.normalized, from.normalized) > 0.35f;
        }

        private static bool YardFinished(ActiveTask a, ActiveTask b, ActiveTask c)
            => (a == null || a.IsFinished) && (b == null || b.IsFinished) && (c == null || c.IsFinished);
    }
}
