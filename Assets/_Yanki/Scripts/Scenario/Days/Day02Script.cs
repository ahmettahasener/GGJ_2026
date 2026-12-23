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
            // The fuse room is shut this morning (whatever was left open yesterday).
            Door fuseDoor = Door.Find("fuse");
            if (fuseDoor != null) fuseDoor.SetOpenImmediate(false);
            yield return Wait(3f);
            // The generator is heard dying (and the lights stutter) before the operator thinks of it.
            GeneratorMechanism generator = Object.FindFirstObjectByType<GeneratorMechanism>();
            if (Scares != null) Director.StartCoroutine(Scares.PowerStutter(1.6f));
            if (generator != null) yield return generator.Fail();
            else yield return Wait(2f);
            yield return Wait(0.8f);
            yield return Think("day2.wake.generator");
            yield return FlashlightHint("Bodrum karanlık olur. Fenerim yanımda.");
            yield return DoTask("fix_generator");
            yield return Think("day2.generator.fixed");

            // First scare: the fuse-room door moves by itself, and the operator goes to look.
            yield return FuseRoomStirs(fuseDoor);

            yield return Wait(2f);
            yield return RadioCall(World.NextVisitor());

            yield return Wait(2f);
            yield return Scene(TechnicianVisit());

            // Bedtime: the radio whispers. Only a sound, and the operator's own name in it.
            yield return Wait(4f);
            if (Scares != null) Scares.SoundAtAnchor(ScareSound.Whisper, "radio_desk", 0.85f);
            yield return Wait(2f);
            yield return Think("day2.night.whisper");
            yield return EveningRound();
            yield return Think("bed.prompt");
        }

        /// <summary>
        /// The generator has just caught. Down here, within earshot: the fuse-room door moves by
        /// itself. Shut (as it was left this morning), it swings slowly open on a long creak, and
        /// the chair inside scrapes and rocks. If the player opened it before the generator was
        /// fixed, it swings slowly shut instead, and the chair scrapes behind it. Either way the
        /// sound comes first, to turn the player round. Going in, the room is empty, and the
        /// operator says so the moment they step in, before looking at anything.
        /// </summary>
        private IEnumerator FuseRoomStirs(Door door)
        {
            if (door == null || Scares == null) yield break;
            Vector3 at = door.FramePosition + Vector3.up * 1.2f;
            yield return Scares.WaitUntilNear(at, 12f, 2.2f, 90f);
            yield return Wait(1.4f);
            Scares.SoundAt(ScareSound.DoorCreak, at, 0.95f, 25f);
            if (door.IsOpen)
            {
                door.CloseBySelf(3.4f);
                yield return Wait(2.2f);
                Scares.SoundAt(ScareSound.ChairScrape, at + door.transform.TransformDirection(Vector3.back) * 0.8f, 0.7f, 20f);
                Scares.StartCoroutine(Scares.ShoveAndRock("FuseChair", new Vector3(0.35f, 0f, 0.3f), 35f, 40f));
            }
            else
            {
                door.OpenBySelf(3.8f);
                yield return Wait(1.6f);
                Scares.SoundAt(ScareSound.ChairScrape, at, 0.7f, 20f);
                Scares.StartCoroutine(Scares.ShoveAndRock("FuseChair", new Vector3(0.35f, 0f, 0.3f), 35f, 40f));
            }
            yield return Wait(2f);
            yield return DoTemp("check_fuseroom", "Sigorta odasına bak", TaskCompletion.EnterZone, "fuse_room", 1, 4f);
            yield return Think("day2.fuseRoom.empty");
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
                // He tells it anyway, through the glass, with his face too close to it.
                yield return Say(id, "door.legend.glass");
                World.SetFlag(LegendNamedFlag);
                var guess = new Dialogue.ChoiceResult();
                yield return Choose(guess, "Teknisyen camın ardından cevap bekliyor.", "\"Anlardım.\"", "\"Bilmiyorum.\"", "[Cevap verme]");
                Door glass = Door.Find(EntranceId);
                if (glass != null) glass.PlayKnock(1f);
                if (Scares != null)
                {
                    if (Scares.Audio != null) Scares.Audio.Stinger(Yanki.Scenario.Scares.StingerKind.Jolt, 0.9f);
                    Scares.Cam.Shake(0.45f, 0.35f);
                    Scares.SoundAt(ScareSound.Laugh, Cast.SpotPosition("door") + Vector3.up * 1.6f, 0.8f, 30f);
                }
                yield return Say(id, "door.legend.joke");
                CloseEntrance();
                SendAway(id);
                yield return Think("day2.technician.gone");
                yield return Think("day2.technician.glass");
                yield break;
            }

            yield return Say(id, "door.accepted");
            Door.SetVisitorWaiting(false);
            Door door = Door.Find(EntranceId);
            if (door != null) door.SetOpen(true);
            // He comes in on foot: up the steps, down the corridor, to the radio desk.
            GameObject tech = Cast != null ? Cast.Body(id) : null;
            ResidentBrain techBrain = tech != null ? tech.GetComponent<ResidentBrain>() : null;
            GuestActing waiting = Acting(id);
            if (waiting != null) waiting.EndDoorWait();
            if (techBrain != null)
            {
                techBrain.Scripted = true;
                techBrain.KeepEntranceShut = false;
                Director.StartCoroutine(TechnicianToRadio(techBrain));
            }
            else if (Cast != null) Cast.Show(id, "radio_work");
            // The door stays open until he is through it (never shut in his face).
            yield return WaitThroughEntrance(tech, 25f);
            CloseEntrance();

            yield return DoTemp("talk_technician", "Telsiz odasında teknisyenin yanına git", TaskCompletion.Interact, "npc_technician", 1, 45f);
            yield return Say(id, "work.start");
            yield return GuestAsksPlayer(id);
            yield return Say(id, "work.thomas");
            yield return Say(id, "work.stories");

            // The legend, and the name. Then the question.
            yield return Say(id, "work.legend");
            World.SetFlag(LegendNamedFlag);
            yield return Say(id, "work.legend.ask");
            var guessAnswer = new Dialogue.ChoiceResult();
            yield return Choose(guessAnswer, "Teknisyen gözünü senden ayırmıyor.", "\"Anlardım.\"", "\"...Bilmiyorum.\"", "\"Bu şakaysa komik değil.\"");
            yield return Say(id, guessAnswer.Index == 0 ? "work.legend.reply.yes" : guessAnswer.Index == 1 ? "work.legend.reply.no" : "work.legend.reply.joke");

            // He talks as if he were it, in the player's own voice; then he comes at them.
            yield return Say(id, "work.asEcho");
            if (techBrain != null)
            {
                // A step back first, to have room to run.
                Vector3 away = tech.transform.position - (Game.Player.transform.position - Vector3.up * 0.95f);
                away.y = 0f;
                if (away.sqrMagnitude < 0.01f) away = -tech.transform.forward;
                Vector3 back = tech.transform.position + away.normalized * 2.2f;
                if (UnityEngine.AI.NavMesh.SamplePosition(back, out UnityEngine.AI.NavMeshHit room, 1.5f, UnityEngine.AI.NavMesh.AllAreas))
                    yield return techBrain.Go(room.position, 0.9f, 0.15f, 2.5f);
                yield return Wait(0.7f);
                yield return RushAtPlayer(id, 5.2f);
            }
            // Dead still, a hand's breadth away. Then the laugh.
            yield return Wait(1.1f);
            if (Scares != null) Scares.SoundAt(ScareSound.Laugh, tech != null ? tech.transform.position + Vector3.up * 1.6f : Vector3.zero, 0.9f, 20f);
            yield return Say(id, "work.joke");
            if (Scares != null)
            {
                Scares.Cam.Dread = 0.15f;
                if (Scares.Audio != null) Scares.Audio.Heart = 0.4f;
            }
            yield return Say(id, "work.doubt");
            yield return GuestAsksPlayer(id);
            yield return Say(id, "work.advice");
            yield return Say(id, "work.leave");

            // He walks out the way he came, opens the door himself; it shuts behind him.
            yield return Wait(0.8f);
            yield return LeaveThroughEntrance(id);
            if (techBrain != null) techBrain.Scripted = false;
            SendAway(id);
            yield return Think("day2.technician.gone");
            yield return Think("day2.technician.named");
            yield return Think("day2.technician.doubt");
            if (Scares != null)
            {
                Scares.Cam.Dread = 0f;
                if (Scares.Audio != null) Scares.Audio.Heart = 0f;
            }
        }
    }
}
