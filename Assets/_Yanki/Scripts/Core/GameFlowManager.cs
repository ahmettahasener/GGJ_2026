using System;
using System.Collections;
using UnityEngine;
using Yanki.Player;
using Yanki.Tasks;

namespace Yanki.Core
{
    /// <summary>
    /// Owns the run: world state, game phase and the day/sleep/ending transitions.
    /// The day content itself lives in DayScenarioDirector.
    /// </summary>
    public class GameFlowManager : MonoBehaviour
    {
        public const string BedTaskId = "go_to_bed";

        /// <summary>Guests who can call or knock (ids of Assets/Data/Dialogue/NPCs/*.json).</summary>
        public static readonly string[] Guests = { "june", "danny", "walt", "claire", "benny", "agnes", "marta", "hank", "irene", "owen" };

        [SerializeField] private GameBalance balance;
        [SerializeField] private int startDay = 1;
        [SerializeField] private bool autoStart = true;

        public WorldState World { get; private set; }
        public GamePhase Phase { get; private set; } = GamePhase.Intro;
        public GameBalance Balance => balance;
        public EndingType Ending { get; private set; } = EndingType.None;

        public event Action<GamePhase> PhaseChanged;
        public event Action<int> DayStarted;
        public event Action<EndingType, string> GameEnded;

        private void Awake()
        {
            Game.Register(this);
            // A loaded checkpoint or a debug scenario hands over a prepared world; otherwise a new run.
            // A debug scenario must never overwrite the player's real checkpoint.
            IsDebugRun = SessionBoot.PendingSequence != null;
            WorldState prepared = SessionBoot.TakeWorld();
            if (prepared != null) World = prepared;
            else
            {
                World = new WorldState { day = Mathf.Max(1, startDay) };
                CastRun(World);
            }

            if (balance == null)
            {
                Debug.LogWarning("[GameFlow] No GameBalance assigned, using defaults.", this);
                balance = ScriptableObject.CreateInstance<GameBalance>();
            }
        }

        private void OnEnable()
        {
            if (Game.Tasks != null) Game.Tasks.TaskCompleted += HandleTaskCompleted;
        }

        private void Start()
        {
            // TaskManager may register after our OnEnable, so subscribe again safely.
            if (Game.Tasks != null)
            {
                Game.Tasks.TaskCompleted -= HandleTaskCompleted;
                Game.Tasks.TaskCompleted += HandleTaskCompleted;
            }

            if (autoStart) StartCoroutine(BeginDayRoutine(firstDay: true));
        }

        private void OnDisable()
        {
            if (Game.Tasks != null) Game.Tasks.TaskCompleted -= HandleTaskCompleted;
        }

        /// <summary>Shuffles who reaches out when, and picks the Echo among the first four.</summary>
        public static void CastRun(WorldState world, int seed = 0)
        {
            var random = seed != 0 ? new System.Random(seed) : new System.Random();
            world.visitorQueue.Clear();
            world.visitorQueue.AddRange(Guests);
            for (int i = world.visitorQueue.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (world.visitorQueue[i], world.visitorQueue[j]) = (world.visitorQueue[j], world.visitorQueue[i]);
            }

            world.echoId = world.visitorQueue[random.Next(Mathf.Min(4, world.visitorQueue.Count))];
            world.contacted.Clear();
        }

        public void SetPhase(GamePhase phase)
        {
            if (Phase == phase) return;
            Phase = phase;
            PhaseChanged?.Invoke(phase);
        }

        /// <summary>Called when the day's content is done (or the watchdog decides it is).</summary>
        public void EnterBedTime()
        {
            if (Phase != GamePhase.Day) return;

            SetPhase(GamePhase.BedTime);
            if (Game.Clock != null) Game.Clock.SetFrozen(true);
            if (Game.Tasks != null && !Game.Tasks.IsActive(BedTaskId)) Game.Tasks.StartTask(BedTaskId);
        }

        public void EndGame(EndingType ending, string caption)
        {
            if (Phase == GamePhase.Ending) return;

            Ending = ending;
            SetPhase(GamePhase.Ending);
            if (Game.Scenario != null) Game.Scenario.StopDay();
            if (Game.Tasks != null) Game.Tasks.CancelAll();
            if (Game.Player != null) Game.Player.AddLock(this, PlayerLock.All);

            GameEnded?.Invoke(ending, caption);
            Debug.Log($"[GameFlow] Game ended: {ending} - {caption}");
        }

        private void HandleTaskCompleted(ActiveTask task)
        {
            if (task.Definition.id == BedTaskId && Phase == GamePhase.BedTime)
            {
                StartCoroutine(SleepRoutine());
            }
        }

        private IEnumerator SleepRoutine()
        {
            SetPhase(GamePhase.Sleeping);
            if (Game.Player != null) Game.Player.AddLock(this, PlayerLock.All);
            // A different thought each night as the operator lies down.
            // Down onto the pillow (the camera lies down with the operator), then the thought.
            if (Game.Player != null) yield return Yanki.Player.BedCamera.LieDown(Game.Player);
            if (Game.Dialogue != null) yield return Game.Dialogue.Think("bed.enter." + World.day);
            Yanki.Scenario.Scares.WakeFace.NoteNight(World);
            if (Game.Fader != null) yield return Game.Fader.FadeOut(balance.SleepFadeSeconds);

            // Rule 2: falling asleep with only a settled Echo in the tower is fatal.
            if (DeathPolicy.DiesOnSleep(World))
            {
                // Rule 2 kept: something wakes the player in the dark, and it is already there.
                if (Game.Player != null)
                {
                    Yanki.Player.BedCamera.Restore(Game.Player);
                    Game.Player.RemoveLock(this);
                }
                yield return Yanki.Scenario.NightTerror.WakeToIt();
                yield break;
            }

            if (World.day >= balance.TotalDays)
            {
                bool bad = EndingPolicy.IsBadEnding(World, balance.BadEndingThreshold);
                EndGame(bad ? EndingType.Bad : EndingType.Good, bad ? "badEnding.credits" : "goodEnding.credits");
                yield break;
            }

            World.day++;
            yield return new WaitForSeconds(1f);
            if (Game.Player != null) Game.Player.RemoveLock(this);
            yield return BeginDayRoutine(firstDay: false);
        }

        /// <summary>True while a new day is fading in and before its script starts.</summary>
        public bool IsStartingDay { get; private set; }

        /// <summary>The world as it stood this morning (what a save writes).</summary>
        public string DayStartSnapshot { get; private set; }

        /// <summary>True when this run was started by a debug scenario (nothing is autosaved).</summary>
        public bool IsDebugRun { get; set; }

        /// <summary>Saves this morning's checkpoint. Returns false if there is nothing to save yet.</summary>
        public bool SaveCheckpoint() => !string.IsNullOrEmpty(DayStartSnapshot) && SaveSystem.Save(DayStartSnapshot);

        private IEnumerator BeginDayRoutine(bool firstDay)
        {
            IsStartingDay = true;
            SetPhase(GamePhase.Day);
            if (Game.Clock != null) Game.Clock.ResetForNewDay();
            // Mornings start in bed, looking at the ceiling.
            if (!firstDay && Game.Player != null) Yanki.Player.BedCamera.SetLying(Game.Player);
            // The radio-room door was left open in the night: someone may be bent over the bed.
            bool face = !firstDay && Yanki.Scenario.Scares.WakeFace.Due(World);
            if (face) yield return Yanki.Scenario.Scares.WakeFace.Play(World);
            if (Game.Fader != null)
            {
                if (firstDay) Game.Fader.SetBlack();
                Game.Fader.ShowCaption($"{World.day}. GÜN", 3f);
                yield return Game.Fader.FadeIn(balance.WakeFadeSeconds);
            }

            // Checkpoint: the morning of every day after the first is saved automatically.
            DayStartSnapshot = JsonUtility.ToJson(World);
            if (!IsDebugRun && World.day > 1) SaveSystem.Save(DayStartSnapshot);
            DayStarted?.Invoke(World.day);
            // Getting up: the alarm rings (AlarmClock listens to DayStarted), a morning thought.
            if (!firstDay && Game.Dialogue != null) yield return Game.Dialogue.Think(Yanki.Scenario.Scares.WakeFace.JustHappened ? "wakeface.after" : "bed.exit." + World.day);
            // Up onto the edge of the bed, then standing.
            if (!firstDay && Game.Player != null) yield return Yanki.Player.BedCamera.GetUp(Game.Player);
            IsStartingDay = false;
            if (Game.Scenario != null) Game.Scenario.RunDay(World.day);
        }
    }
}
