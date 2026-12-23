using System.Collections;
using System.Linq;
using UnityEngine;
using Yanki.Core;
using Yanki.Tasks;
using Yanki.World;

namespace Yanki.Scenario.Days
{
    /// <summary>
    /// Day 5. Nobody let in so far: the scream, the sheriff's body, the Echo breaks in (death).
    /// Otherwise: interrogation, firewood, the stove, a radio call, and maybe sending someone away.
    /// </summary>
    public class Day05Script : StoryDay
    {
        public override int Day => 5;

        public override IEnumerator Run()
        {
            PlaceResidents();
            yield return Wait(1f);

            if (World.ResidentCount == 0)
            {
                yield return Alone();
                yield break;
            }

            // Somewhere in the day, at work inside, someone will be standing right behind the player.
            ArmQuietScare(QuietScare.BehindWhileWorking);
            // (The face at the window is tonight's, at bedtime: RestlessNight.)

            // Whoever is waiting at the radio-room door this morning, and what they have to say.
            yield return MorningEvent();
            yield return DoorVisitsDue();
            // The morning after someone was turned away: the technician and his axe (once a run).
            yield return TechnicianAxeChaseIfDue();
            yield return InterrogationRound();
            var companion = new Ref<string>();
            yield return CompanionChoice(companion);
            yield return WoodRun(companion.Value);
            yield return DoTask("light_stove");
            yield return Think("day5.stove");

            yield return Wait(2f);
            yield return RejectedCallsBack();
            yield return RadioCall(World.NextVisitor());
            yield return EveningRound();
            // Lying down does not bring sleep tonight.
            yield return RestlessNight();
            yield return Lines(Yanki.Dialogue.DialogueRunner.OperatorId, Yanki.Dialogue.DialogueMode.Thought, "Bir daha deneyeceğim. Gözlerimi kapatıp pencereye sırtımı döneceğim.");
        }

        private IEnumerator Alone()
        {
            // A scream far out in the trees, first; only then the thought about it.
            CarIntroSequence car = Object.FindFirstObjectByType<CarIntroSequence>();
            if (car != null) car.ShowParked(true);   // parked, nobody at the wheel
            if (Cast != null) Cast.Show("blood_trail", "blood_trail");
            Vector3 corpseSpot = Cast != null ? Cast.SpotPosition("forest_corpse") : new Vector3(0f, 0f, -55f);
            yield return Wait(2.5f);
            if (Scares != null)
            {
                Scares.SoundAt(Yanki.Scenario.Scares.ScareSound.DistantScream, corpseSpot + Vector3.up * 1.6f, 1f, 220f);
                Scares.Cam.Pulse(0.35f, 3f, 120f);
            }
            yield return Wait(2.2f);
            yield return Think("day5.scream");

            yield return DoTask("go_yard");
            yield return Think("day5.sheriffCar");
            yield return Think("day5.bloodTrail");
            if (Cast != null)
            {
                // The baked body (eyes gone, blood), not the living sheriff tipped over.
                if (Cast.Has("sheriff_corpse")) Cast.Show("sheriff_corpse", "forest_corpse");
                else Cast.Show("sheriff", "forest_body");
            }
            yield return DoTask("follow_blood");

            // The camera is dragged onto him and held there; the score lurches.
            Vector3 corpse = corpseSpot + Vector3.up * 0.35f;
            var music = Yanki.Atmosphere.TensionMusic.Instance;
            if (Scares != null)
            {
                if (Cast != null) Director.StartCoroutine(Scares.LockOn(corpse, 0.3f, 0.7f, 10f));
                if (Scares.Audio != null) Scares.Audio.Stinger(Yanki.Scenario.Scares.StingerKind.Big, 1f);
                Scares.Cam.Pulse(0.7f, 5f, 150f);
                if (Scares.Audio != null) Scares.Audio.Heart = 0.9f;
                Scares.Cam.Dread = 0.55f;
            }
            if (music != null) music.Panic = 0.45f;
            yield return Think("day5.body");
            World.sheriffAlive = false;

            // Run back. Something keeps pace between the trees. If the player stays out here (does
            // not head for the tower), it comes for them out of the forest.
            if (Game.Weather != null) Game.Weather.SetOverride(1f, 3f);
            if (Scares != null) Director.StartCoroutine(Scares.RustleAndRunner(18f, new Ref<bool>()));
            if (music != null) music.Panic = 0.7f;
            if (Scares != null) Scares.Cam.ShakeFloor = 0.03f;
            var inside = new Ref<bool>();
            ActiveTask run = Game.Tasks != null ? Game.Tasks.StartTask("run_to_tower") : null;
            yield return WaitForTowerOrLinger(run, inside);
            if (music != null) music.Panic = 0f;
            if (Scares != null) { Scares.Cam.ShakeFloor = 0f; Scares.Cam.Dread = 0f; }

            if (!inside.Value)
            {
                // Never went in: it comes out of the trees, from where it cannot be seen, and runs them down.
                if (Game.Tasks != null) Game.Tasks.CancelTask("run_to_tower");
                Vector3 player = Game.Player != null ? Game.Player.transform.position : corpseSpot;
                Vector3 from = EchoStalker.UnseenPointNear(player, 18f, 28f, player - Vector3.zero);
                if (Scares != null && Scares.Audio != null) Scares.SoundAt(Yanki.Scenario.Scares.ScareSound.CreatureScream, from + Vector3.up * 1.6f, 1f, 120f);
                yield return Wait(0.8f);
                yield return Think("day5.hunted");
                yield return Chase(false, 20f, new Ref<bool>(), from);
                yield break;
            }

            CloseEntrance();
            if (Game.Weather != null) Game.Weather.ClearOverride(8f);
            yield return Think("day5.insideSafe");
            yield return DoTask("call_help");
            yield return Radio("hq", "day5.help");
            yield return Wait(4f);

            // Glass smashes in the guest room: the sound and the shock first, then the thought.
            Vector3 breakIn = BreakGuestWindow();
            if (Scares != null)
            {
                if (Scares.Audio != null) Scares.Audio.Stinger(Yanki.Scenario.Scares.StingerKind.Mid, 0.9f);
                // A racing heartbeat, not an earthquake.
                Scares.Cam.Pulse(0.9f, 6f, 160f);
                if (Scares.Audio != null) Scares.Audio.Heart = 1f;
                Scares.Cam.Dread = 0.5f;
            }
            yield return Wait(1.2f);
            yield return Think("day5.glass");
            yield return Wait(0.6f);
            yield return Chase(false, 9f, new Ref<bool>(), breakIn);
        }

        /// <summary>
        /// Waits until the player is inside the tower. If they linger outside (not getting closer
        /// to the door for ten seconds, or a long while in all), gives up and reports outside.
        /// </summary>
        private IEnumerator WaitForTowerOrLinger(ActiveTask run, Ref<bool> inside)
        {
            Vector3 door = Cast != null ? Cast.SpotPosition("door") : Vector3.zero;
            float bestDistance = float.MaxValue, sinceProgress = 0f;
            for (float t = 0f; t < 45f; t += Time.deltaTime)
            {
                if (run == null || run.IsFinished)
                {
                    inside.Value = true;
                    yield break;
                }
                float d = Game.Player != null ? Vector3.Distance(Game.Player.transform.position, door) : 0f;
                // Held (the view locked on the body, a line on screen): not the player lingering.
                bool held = (Game.Player != null && Game.Player.IsHeld)
                            || (Game.Dialogue != null && Game.Dialogue.IsBusy);
                if (d < bestDistance - 1.5f)
                {
                    bestDistance = d;
                    sinceProgress = 0f;
                }
                else if (!held) sinceProgress += Time.deltaTime;
                if (sinceProgress > 12f) break;
                yield return null;
            }
            inside.Value = run == null || run.IsFinished;
        }

        /// <summary>Smashes a guest-room window inwards; returns where it climbs in (inside, on the floor).</summary>
        internal static Vector3 BreakGuestWindow()
        {
            string[] names = { "GuestSouthB", "GuestSouthA", "GuestSouthC", "GuestWest" };
            Vector3 player = Game.Player != null ? Game.Player.transform.position : Vector3.zero;
            Transform best = null;
            float bestScore = float.NegativeInfinity;
            foreach (string n in names)
            {
                GameObject window = GameObject.Find(n);
                Transform glass = window != null ? window.transform.Find("Glass") : null;
                if (glass == null) continue;
                // Not the one right next to the player (it has to come in, not appear on them).
                float score = Mathf.Min(Vector3.Distance(glass.position, player), 12f) + Random.value;
                if (score > bestScore) { bestScore = score; best = glass; }
            }
            if (best == null) return EchoStalker.UnseenPointNear(player, 8f, 14f, Vector3.zero);
            Vector3 inward = -best.forward;
            Vector3 towardsTower = new Vector3(0f, best.position.y, -2f) - best.position;
            if (Vector3.Dot(inward, towardsTower) < 0f) inward = -inward;
            inward.y = 0f;
            inward.Normalize();
            var breakable = best.GetComponent<BreakableGlass>() ?? best.gameObject.AddComponent<BreakableGlass>();
            breakable.Break(inward);
            Vector3 landing = best.position + inward * 0.9f;
            if (UnityEngine.AI.NavMesh.SamplePosition(landing, out UnityEngine.AI.NavMeshHit hit, 2.5f, UnityEngine.AI.NavMesh.AllAreas))
                return hit.position;
            return landing;
        }
    }
}
