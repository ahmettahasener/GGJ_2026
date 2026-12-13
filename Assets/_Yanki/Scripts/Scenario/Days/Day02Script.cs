using System.Collections;
using System.Linq;
using UnityEngine;
using Yanki.Core;
using Yanki.Tasks;
using Yanki.World;

namespace Yanki.Scenario.Days
{
    /// <summary>Day 2: the generator dies, a noise from the fuse room, the first radio guest, the technician.</summary>
    public class Day02Script : StoryDay
    {
        public override int Day => 2;

        public override IEnumerator Run()
        {
            PlaceResidents();
            yield return Wait(1f);
            yield return Think("day2.wake.generator");
            yield return DoTask("fix_generator");
            yield return Think("day2.generator.fixed");

            // First scare: something in the fuse room, and nobody there.
            yield return Think("day2.fuseRoom.noise");
            yield return DoTask("check_fuseroom");
            yield return Think("day2.fuseRoom.empty");

            yield return Wait(2f);
            yield return RadioCall(World.NextVisitor());

            yield return Wait(2f);
            yield return TechnicianVisit();

            yield return Think("bed.prompt");
        }

        private IEnumerator TechnicianVisit()
        {
            const string id = "technician";
            yield return Say(id, "door.knock");
            yield return AnswerDoor();
            if (Cast != null) Cast.Show(id, "door");

            var asked = new System.Collections.Generic.HashSet<int>();
            var choice = new Dialogue.ChoiceResult();
            while (true)
            {
                var labels = new System.Collections.Generic.List<string>();
                var actions = new System.Collections.Generic.List<int>();
                if (!asked.Contains(0)) { labels.Add("\"Adın ne?\""); actions.Add(0); }
                if (!asked.Contains(1)) { labels.Add("\"Ne işin var burada?\""); actions.Add(1); }
                if (!asked.Contains(2)) { labels.Add("\"Bunu kanıtlayabilir misin?\""); actions.Add(2); }
                labels.Add("Karar ver");
                actions.Add(9);
                yield return Choose(choice, "Teknisyen kapıda.", labels.ToArray());
                int action = actions[Mathf.Clamp(choice.Index, 0, actions.Count - 1)];
                if (action == 9) break;
                asked.Add(action);
                yield return Say(id, action == 0 ? "door.answer.name" : action == 1 ? "door.answer.why" : "door.answer.proof");
            }

            var decision = new Dialogue.ChoiceResult();
            yield return Choose(decision, "Ne yapacaksın?", "İçeri al", "Kapıyı kapat");
            if (decision.Index != 0)
            {
                yield return Say(id, "door.rejected");
                if (Cast != null) Cast.Hide(id);
                CloseEntrance();
                yield break;
            }

            yield return Say(id, "door.accepted");
            CloseEntrance();
            if (Cast != null) Cast.Show(id, "radio_work");
            yield return DoTemp("talk_technician", "Telsiz odasında teknisyenin yanına git", TaskCompletion.Interact, "npc_technician", 1, 45f);
            yield return Say(id, "work.start");
            yield return Say(id, "work.thomas");
            yield return Say(id, "work.stories");
            yield return Say(id, "work.advice");
            yield return Say(id, "work.leave");
            if (Game.Fader != null) yield return Game.Fader.FadeOut(0.6f);
            if (Cast != null) Cast.Hide(id);
            if (Game.Fader != null) yield return Game.Fader.FadeIn(0.8f);
        }
    }
}
