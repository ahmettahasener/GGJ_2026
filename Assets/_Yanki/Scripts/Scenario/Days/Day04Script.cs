using System.Collections;
using System.Linq;
using UnityEngine;
using Yanki.Core;
using Yanki.World;

namespace Yanki.Scenario.Days
{
    /// <summary>
    /// Day 4: the sheriff visits (the deer). Through the binoculars, something steps out beside the
    /// carcass and looks back into the lens. At dusk, two people at the door at once.
    /// </summary>
    public class Day04Script : StoryDay
    {
        public override int Day => 4;

        /// <summary>
        /// Down the porch steps and across the yard to his truck on foot. He gets in at the
        /// driver's door, the engine turns over, and the truck backs out, turns on the road and
        /// drives off down the mountain until the snow takes it.
        /// </summary>
        private IEnumerator SheriffBackToCar(CarIntroSequence car)
        {
            GameObject body = Cast != null ? Cast.Body("sheriff") : null;
            ResidentBrain brain = body != null ? body.GetComponent<ResidentBrain>() : null;
            if (brain == null || car == null || car.Car == null)
            {
                SendAway("sheriff");
                if (car != null) car.ShowParked(false);
                yield break;
            }
            brain.Scripted = true;
            brain.KeepEntranceShut = true;
            Transform c = car.Car;
            // The driver's side (left of the truck).
            Vector3 driver = c.position - c.right * 1.35f + c.forward * 0.25f;
            yield return brain.Go(driver, 1.15f, 0.3f, 60f);
            for (float t = 0f; t < 0.5f; t += Time.deltaTime)
            {
                body.transform.rotation = Quaternion.Slerp(body.transform.rotation, Quaternion.LookRotation(c.right), t / 0.5f);
                yield return null;
            }
            yield return Wait(0.6f);
            // In at the driver's door: he is at the wheel now.
            if (Cast != null) Cast.Hide("sheriff");
            brain.Scripted = false;
            car.SetDriverVisible(true);
            PlayCarDoor(c.position - c.right * 0.9f + Vector3.up);
            yield return Wait(1.2f);
            yield return car.DriveAway(p => Scares != null && Scares.IsSeen(p, true));
        }

        private void PlayCarDoor(Vector3 at)
        {
            // A heavy steel door slammed in the cold: a low, short thud.
            if (Scares != null) Scares.SoundAt(Yanki.Scenario.Scares.ScareSound.CarDoor, at, 0.8f, 60f);
        }

        /// <summary>
        /// He gets out on the side away from the player (the cab hides the swap) and walks up to the
        /// porch.
        /// </summary>
        private IEnumerator SheriffWalksUp(CarIntroSequence car)
        {
            if (Cast == null) yield break;
            GameObject body = Cast.Body("sheriff");
            if (car == null || car.Car == null || body == null)
            {
                yield return WalkUpToDoor("sheriff");
                yield break;
            }
            Transform c = car.Car;
            Vector3 player = Game.Player != null ? Game.Player.transform.position : c.position - c.forward * 10f;
            Vector3 left = c.position - c.right * 1.35f, right = c.position + c.right * 1.35f;
            Vector3 exit = Vector3.Distance(left, player) >= Vector3.Distance(right, player) ? left : right;
            Cast.Show("sheriff", "door");
            var agent = body.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (UnityEngine.AI.NavMesh.SamplePosition(exit, out UnityEngine.AI.NavMeshHit hit, 3f, UnityEngine.AI.NavMesh.AllAreas))
            {
                exit = hit.position;
                if (agent != null) { agent.enabled = true; agent.Warp(exit); }
            }
            body.transform.SetPositionAndRotation(exit, Quaternion.LookRotation(Vector3.ProjectOnPlane(Cast.SpotPosition("door") - exit, Vector3.up)));
            car.SetDriverVisible(false);
            PlayCarDoor(exit + Vector3.up);
            yield return Wait(0.8f);
            yield return WalkUpToDoor("sheriff");
        }

        private static bool CarParked(CarIntroSequence car) => car.IsParked;

        public override IEnumerator Run()
        {
            PlaceResidents();
            CarIntroSequence car = Object.FindFirstObjectByType<CarIntroSequence>();
            yield return Wait(4f);
            // The engine is heard first, coming up the road; then the thought about it.
            if (car != null) Director.StartCoroutine(car.DriveIn());
            yield return Wait(5f);
            yield return Think("day4.sheriff.car");
            if (car != null)
            {
                for (float t = 0f; t < 60f && car.Car != null && car.Car.gameObject.activeSelf && !CarParked(car); t += Time.deltaTime) yield return null;
                yield return Wait(2.5f);
            }
            yield return SheriffWalksUp(car);
            yield return AnswerDoor();
            yield return Say("sheriff", "day4.visit.door");
            yield return Say("sheriff", "day4.visit.verify");

            // One more question; whatever the answer, he wants to see the operator's face.
            yield return Say("sheriff", "day4.visit.question");
            var answer = new Dialogue.ChoiceResult();
            yield return Choose(answer, "Şerif camın ardından gözünü ayırmıyor.", "Evet, birkaç kişi geldi.", "Hayır. Kimse gelmedi.");
            yield return Say("sheriff", answer.Index == 0 ? "day4.visit.answer.yes" : "day4.visit.answer.no");
            yield return Say("sheriff", "day4.visit.openUp");
            Door entrance = Door.Find(EntranceId);
            if (entrance != null)
            {
                Door.SetVisitorWaiting(false);
                entrance.SetOpen(true);
            }
            yield return Wait(1.2f);
            yield return Say("sheriff", "day4.visit.faceToFace");

            yield return Say("sheriff", World.ResidentCount > 0 ? "day4.visit.withGuests" : "day4.visit.alone");
            // The deer is only out there once the sheriff has seen it on his way up.
            StoryProps.Set("Deer", true);
            yield return Say("sheriff", "day4.visit.deer");
            yield return Say("sheriff", "day4.visit.leave");
            CloseEntrance();
            Director.StartCoroutine(SheriffBackToCar(car));

            yield return Think("day4.binoculars");
            BinocularTarget deer = BinocularTarget.All.FirstOrDefault(t => t != null && t.Id == "deer");
            // Out in the lens, behind a tree by the deer, a black shape looks back for a moment. It
            // draws the eye out there; with someone staying in the tower, they are behind the
            // player when the lens comes down.
            bool deerOpen = true;
            var shadowShown = new Ref<bool>();
            bool shadowOver = deer == null || Scares == null;
            if (!shadowOver) Director.StartCoroutine(RunThen(Scares.BinocularTreeShadow(deer.transform.position, shadowShown), () => shadowOver = true));
            bool behindRunning = Residents.Count > 0;
            if (behindRunning) Director.StartCoroutine(RunThen(BehindYou(() => deerOpen, () => shadowOver), () => behindRunning = false));
            yield return DoTask("find_deer");
            deerOpen = false;
            // Whoever came up behind has had their say before the day goes on.
            for (float t = 0f; behindRunning && t < 90f; t += Time.deltaTime) yield return null;
            yield return Think("day4.deer.found");
            if (shadowShown.Value) yield return Lines(Dialogue.DialogueRunner.OperatorId, Dialogue.DialogueMode.Thought,
                "Ağacın arkasında biri vardı. Bana bakıyordu. Dürbüne, bana.", "Geyiğe değil. Bana.");
            yield return Wait(3f);

            // Two at the door: whoever is due, plus someone nobody invited.
            yield return DoorVisitsDue();
            string stranger = World.NextVisitor();
            if (!string.IsNullOrEmpty(stranger))
            {
                yield return Wait(Random.Range(22f, 30f));
                yield return DoorVisit(stranger, false, new Ref<bool>(), false, false,
                    "[Kapı çalıyor. Dışarıda biri daha var. Kimse davet etmedi.]");
            }
            yield return EveningRound();
            yield return Think("bed.prompt");
        }
    }
}
