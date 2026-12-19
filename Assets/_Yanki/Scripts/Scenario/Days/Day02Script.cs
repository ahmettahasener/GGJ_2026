using System.Collections;
using UnityEngine;
using Yanki.Core;
using Yanki.Tasks;
using Yanki.World;
using ScareSound = Yanki.Scenario.Scares.ScareSound;

namespace Yanki.Scenario.Days
{
    /// <summary>
    /// Day 2: the generator dies; while the player works on it the fuse-room door swings open on
    /// its own and a chair scrapes inside (nobody there). The first radio guest, the technician,
    /// and at bedtime a whisper from the radio speaker.
    /// </summary>
    public class Day02Script : StoryDay
    {
        public override int Day => 2;

        public override IEnumerator Run()
        {
            PlaceResidents();
            yield return Wait(3f);
            // The generator is heard dying (and the lights stutter) before the operator thinks of it.
            GeneratorMechanism generator = Object.FindFirstObjectByType<GeneratorMechanism>();
            if (Scares != null) Director.StartCoroutine(Scares.PowerStutter(1.6f));
            if (generator != null) yield return generator.Fail();
            else yield return Wait(2f);
            yield return Wait(0.8f);
            yield return Think("day2.wake.generator");
            yield return DoTask("fix_generator");
            yield return Think("day2.generator.fixed");

            // First scare: the fuse-room door opens by itself, a chair scrapes behind it.
            if (Scares != null)
            {
                Door fuseDoor = Door.Find("fuse");
                if (fuseDoor != null) yield return Scares.WaitUntilNear(fuseDoor.transform.position + Vector3.up * 1.2f, 10f, 2.2f, 45f);
                Scares.StartCoroutine(Scares.ShoveAndRock("FuseChair", new Vector3(0.35f, 0f, 0.3f), 35f, 30f));
                yield return Scares.DoorOpensBySelf("fuse", ScareSound.ChairScrape, "day2.fuse.hint");
            }
            yield return Think("day2.fuseRoom.noise");
            yield return DoTask("check_fuseroom");
            yield return Think("day2.fuseRoom.empty");

            yield return Wait(2f);
            yield return RadioCall(World.NextVisitor());

            yield return Wait(2f);
            yield return TechnicianVisit();

            // Bedtime: the radio whispers. Only a sound, and the operator's own name in it.
            yield return Wait(4f);
            if (Scares != null) Scares.SoundAtAnchor(ScareSound.Whisper, "radio_desk", 0.85f);
            yield return Wait(2f);
            yield return Think("day2.night.whisper");
            yield return EveningRound();
            yield return Think("bed.prompt");
        }

        /// <summary>
        /// Walks the technician from the porch to the radio desk on the NavMesh; he stands in
        /// front of the set, facing it, working.
        /// </summary>
        private IEnumerator TechnicianToRadio(ResidentBrain brain)
        {
            Vector3 desk = Cast.SpotPosition("radio_work");
            yield return brain.Go(desk, 1.05f, 0.1f, 60f);
            Quaternion from = brain.transform.rotation;
            Quaternion facing = Quaternion.LookRotation(Vector3.forward);
            for (float t = 0f; t < 0.5f; t += Time.deltaTime)
            {
                brain.transform.rotation = Quaternion.Slerp(from, facing, t / 0.5f);
                yield return null;
            }
            brain.transform.rotation = facing;
        }

        /// <summary>
        /// Lyle the technician: harmless, and wrong in every small way. He smiles too long, stares
        /// past the comfortable angle, asks odd questions and knows things he should not.
        /// </summary>
        private IEnumerator TechnicianVisit()
        {
            const string id = "technician";
            yield return WalkUpToDoor(id);
            yield return AnswerDoor();
            yield return Say(id, "door.knock");
            yield return AskThroughGlass(id, false);
            yield return GuestAsksPlayer(id);

            var decision = new Dialogue.ChoiceResult();
            yield return Choose(decision, "Teknisyen camın ardında gülümsüyor. Hâlâ.", "Kapıyı aç, içeri al", "Kapıyı açma");
            if (decision.Index != 0)
            {
                yield return Say(id, "door.rejected");
                CloseEntrance();
                SendAway(id);
                yield return Think("day2.technician.gone");
                yield break;
            }

            yield return Say(id, "door.accepted");
            Door.SetVisitorWaiting(false);
            Door door = Door.Find(EntranceId);
            if (door != null) door.SetOpen(true);
            // He comes in on foot: up the steps, down the corridor, to the radio desk.
            GameObject tech = Cast != null ? Cast.Body(id) : null;
            ResidentBrain techBrain = tech != null ? tech.GetComponent<ResidentBrain>() : null;
            if (techBrain != null)
            {
                techBrain.Scripted = true;
                Director.StartCoroutine(TechnicianToRadio(techBrain));
            }
            else if (Cast != null) Cast.Show(id, "radio_work");
            yield return Wait(4f);
            CloseEntrance();

            yield return DoTemp("talk_technician", "Telsiz odasında teknisyenin yanına git", TaskCompletion.Interact, "npc_technician", 1, 45f);
            yield return Say(id, "work.start");
            yield return GuestAsksPlayer(id);
            yield return Say(id, "work.thomas");
            yield return Say(id, "work.stories");
            yield return GuestAsksPlayer(id);
            yield return Say(id, "work.advice");
            yield return Say(id, "work.leave");

            // He walks out the way he came; the door is opened for him and shut behind him.
            if (door != null) door.SetOpen(true);
            Vector3 porch = Cast != null ? Cast.SpotPosition("door") : Vector3.zero;
            if (techBrain != null)
            {
                // On foot, the way he came, no teleport.
                yield return Wait(0.8f);
                yield return techBrain.Go(porch, 1.1f, 0.3f, 40f);
                techBrain.Scripted = false;
            }
            else if (Cast != null) Cast.Show(id, "door");
            CloseEntrance();
            SendAway(id);
            yield return Think("day2.technician.gone");
        }
    }
}
