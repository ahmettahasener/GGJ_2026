using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.AI;
using Yanki.Core;
using Yanki.Dialogue;
using Yanki.Player;
using Yanki.Tasks;
using Yanki.World;

namespace Yanki.Scenario
{
    /// <summary>
    /// Test autopilot: plays the game the way a player would, only faster. It walks to whatever
    /// the current task points at (on the NavMesh where there is one, opening doors on the way),
    /// uses it, looks through the binoculars at what the task asks for, answers every choice by
    /// a policy (first, random, last) and goes to bed. Dialogue runs by itself, time runs faster.
    /// Everything that happens goes to Logs/autopilot.log: days, phases, tasks, every line said,
    /// errors, and the moments it got stuck (with the state at that moment). Teleports happen
    /// only when walking fails, and are logged as such.
    /// Debug only: created on demand (Begin), lives across scene reloads, removed by End.
    /// </summary>
    public class AutoPilot : MonoBehaviour
    {
        public enum ChoicePolicy { First, Random, Last }

        public static AutoPilot Instance { get; private set; }
        public static bool Running => Instance != null;

        public static string LogPath => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "autopilot.log"));
        public static string SummaryPath => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "autopilot_summary.txt"));

        private ChoicePolicy policy;
        private System.Random rng;
        private float timeScale;
        private int runsLeft;
        private int runNumber;
        private string scenario;
        private int seed;

        private readonly List<string> issues = new List<string>();
        private readonly List<string> endings = new List<string>();
        private readonly List<string> recent = new List<string>();
        private readonly HashSet<string> errorSeen = new HashSet<string>();
        private int errorCount;
        private StreamWriter log;

        private TaskManager hookedTasks;
        private int lastDay = -1;
        private GamePhase lastPhase = (GamePhase)(-1);
        private float lastProgress;
        private float lastStuckLog;
        private bool finished;
        private float endedAt = -1f;

        // Walking.
        private NavMeshPath path;
        private Vector3[] corners = new Vector3[0];
        private int corner;
        private Vector3 walkGoal;
        private float walkCheckAt;
        private Vector3 walkCheckPos;
        private float stuckFor;
        private string currentTaskId;
        private float taskSince;
        private float nextUse;
        private float nearSince = -1f;
        private int teleportsForTask;

        public static string Status
        {
            get
            {
                AutoPilot a = Instance;
                if (a == null) return "autopilot off";
                var sb = new StringBuilder();
                sb.Append("run ").Append(a.runNumber).Append(" day ").Append(Game.World != null ? Game.World.day : -1)
                  .Append(" phase ").Append(Game.Flow != null ? Game.Flow.Phase.ToString() : "-")
                  .Append(" task ").Append(a.currentTaskId ?? "-")
                  .Append(" finished ").Append(a.finished)
                  .Append(" errors ").Append(a.errorCount)
                  .Append(" issues ").Append(a.issues.Count).Append('\n');
                foreach (string line in a.recent) sb.Append(line).Append('\n');
                return sb.ToString();
            }
        }

        public static bool Finished => Instance != null && Instance.finished;

        /// <summary>Starts runs from a new game (or from a debug scenario id).</summary>
        public static void Begin(int runs = 1, ChoicePolicy choicePolicy = ChoicePolicy.Random, float speed = 3f, int randomSeed = 1, string scenarioId = null)
        {
            End();
            var host = new GameObject("AutoPilot (debug)");
            DontDestroyOnLoad(host);
            AutoPilot pilot = host.AddComponent<AutoPilot>();
            pilot.policy = choicePolicy;
            pilot.timeScale = speed;
            pilot.runsLeft = Mathf.Max(1, runs);
            pilot.seed = randomSeed;
            pilot.scenario = scenarioId;
            pilot.StartRun();
        }

        public static void End()
        {
            if (Instance == null) return;
            // Shut down now, not at the end of the frame: a Begin right after reopens the log.
            AutoPilot old = Instance;
            old.Shutdown();
            Destroy(old.gameObject);
        }

        private void Awake()
        {
            Instance = this;
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
            log = new StreamWriter(LogPath, false, new UTF8Encoding(false)) { AutoFlush = true };
            Application.logMessageReceived += OnUnityLog;
            DialogueRunner.LineShown += OnLine;
        }

        private bool shutDown;

        private void OnDestroy() => Shutdown();

        private void Shutdown()
        {
            if (shutDown) return;
            shutDown = true;
            if (Instance == this) Instance = null;
            Application.logMessageReceived -= OnUnityLog;
            DialogueRunner.LineShown -= OnLine;
            Unhook();
            DialogueRunner.AutoAdvance = false;
            DialogueRunner.AutoChooser = null;
            DialogueRunner.AutoChoice = -1;
            CarIntroSequence.AutoSkip = false;
            Time.timeScale = 1f;
            if (Game.Player != null)
            {
                Game.Player.AutoInput = Vector2.zero;
                Game.Player.AutoRun = false;
            }
            WriteSummary();
            log?.Dispose();
            log = null;
        }

        private void StartRun()
        {
            runNumber++;
            runsLeft--;
            rng = new System.Random(seed + runNumber * 7919);
            finished = false;
            endedAt = -1f;
            lastDay = -1;
            lastPhase = (GamePhase)(-1);
            currentTaskId = null;
            Write("==== RUN " + runNumber + " (" + policy + ", seed " + (seed + runNumber * 7919) + ", " + (scenario ?? "new game") + ") ====");
            DialogueRunner.AutoAdvance = true;
            DialogueRunner.AutoChooser = Pick;
            CarIntroSequence.AutoSkip = true;
            lastProgress = Time.unscaledTime;
            if (string.IsNullOrEmpty(scenario)) SessionBoot.NewGame();
            else
            {
                DebugScenarios.Entry entry = DebugScenarios.Find(scenario);
                if (entry != null) DebugScenarios.Start(entry);
                else
                {
                    Write("unknown scenario " + scenario + ": new game instead");
                    SessionBoot.NewGame();
                }
            }
        }

        // ------------------------------------------------------------------ choices and lines

        private int Pick(string prompt, string[] options)
        {
            int index;
            switch (policy)
            {
                case ChoicePolicy.First: index = 0; break;
                case ChoicePolicy.Last: index = options.Length - 1; break;
                default:
                    // "Bitir" (end the questions) last: random among the rest, so questions get asked.
                    int count = options.Length;
                    if (count > 1 && options[count - 1] == "Bitir" && rng.NextDouble() < 0.75) count--;
                    index = rng.Next(0, count);
                    break;
            }
            Write("CHOICE \"" + Short(prompt, 70) + "\" -> " + index + " \"" + Short(options[index], 60) + "\" of " + options.Length);
            Progress();
            return index;
        }

        private void OnLine(string speaker, string text, DialogueMode mode)
        {
            Write("  " + mode + " " + speaker + ": " + Short(text, 110));
            Progress();
        }

        private void OnUnityLog(string message, string stack, LogType type)
        {
            if (type == LogType.Log || type == LogType.Warning) return;
            errorCount++;
            string first = message.Split('\n')[0];
            string where = stack != null ? stack.Split('\n').FirstOrDefault(l => l.Contains("Yanki")) ?? "" : "";
            string key = first + where;
            if (!errorSeen.Add(key)) return;
            Write("ERROR " + type + ": " + Short(first, 200) + " @ " + Short(where, 160));
            issues.Add("Hata (" + DayTag() + "): " + Short(first, 200) + " @ " + Short(where, 120));
        }

        // ------------------------------------------------------------------ tasks

        private void HookTasks()
        {
            if (hookedTasks == Game.Tasks) return;
            Unhook();
            hookedTasks = Game.Tasks;
            if (hookedTasks == null) return;
            hookedTasks.TaskStarted += OnTaskStarted;
            hookedTasks.TaskCompleted += OnTaskCompleted;
            hookedTasks.TaskCancelled += OnTaskCancelled;
            hookedTasks.TaskProgressed += OnTaskProgressed;
        }

        private void Unhook()
        {
            if (hookedTasks == null) return;
            hookedTasks.TaskStarted -= OnTaskStarted;
            hookedTasks.TaskCompleted -= OnTaskCompleted;
            hookedTasks.TaskCancelled -= OnTaskCancelled;
            hookedTasks.TaskProgressed -= OnTaskProgressed;
            hookedTasks = null;
        }

        private void OnTaskStarted(ActiveTask t) { Write("TASK + " + t.Definition.id + " (" + t.Definition.completion + " " + t.Definition.targetId + ") \"" + t.Definition.title + "\""); Progress(); }
        private void OnTaskCompleted(ActiveTask t) { Write("TASK done " + t.Definition.id); Progress(); }
        private void OnTaskCancelled(ActiveTask t) { Write("TASK cancelled " + t.Definition.id); Progress(); }
        private void OnTaskProgressed(ActiveTask t) { Write("TASK progress " + t.Definition.id + " " + t.Progress); Progress(); }

        private void Progress() => lastProgress = Time.unscaledTime;

        // ------------------------------------------------------------------ the loop

        private void Update()
        {
            if (Game.Flow == null || Game.Player == null || Game.Tasks == null) return;
            HookTasks();
            DialogueRunner.AutoAdvance = true;
            DialogueRunner.AutoChooser = Pick;

            int day = Game.World != null ? Game.World.day : -1;
            if (day != lastDay)
            {
                Write("---- DAY " + day + " ----");
                lastDay = day;
                Progress();
            }
            if (Game.Flow.Phase != lastPhase)
            {
                Write("PHASE " + Game.Flow.Phase);
                lastPhase = Game.Flow.Phase;
                Progress();
            }

            if (Game.Flow.Phase == GamePhase.Ending)
            {
                Game.Player.AutoInput = Vector2.zero;
                if (endedAt < 0f)
                {
                    endedAt = Time.unscaledTime;
                    string ending = "Run " + runNumber + ": " + Game.Flow.Ending + " on day " + day;
                    endings.Add(ending);
                    Write("ENDING " + ending);
                }
                Time.timeScale = 1f;
                if (Time.unscaledTime - endedAt > 4f && !finished)
                {
                    if (runsLeft > 0) StartRun();
                    else
                    {
                        finished = true;
                        Write("==== ALL RUNS DONE ====");
                        WriteSummary();
                    }
                }
                return;
            }
            Time.timeScale = timeScale;

            CloseViewers();
            Act();
            WatchForStuck();
        }

        private void CloseViewers()
        {
            InspectionViewer viewer = InspectionViewer.Instance;
            if (viewer != null && viewer.IsInspecting && Time.unscaledTime > nextUse) viewer.Close();
        }

        private ActiveTask CurrentTask()
        {
            foreach (ActiveTask t in Game.Tasks.Active)
                if (!t.IsFinished && t.Definition.completion != TaskCompletion.Manual) return t;
            return null;
        }

        private void Act()
        {
            PlayerMotor player = Game.Player;
            ActiveTask task = CurrentTask();
            string id = task != null ? task.Definition.id : null;
            if (id != currentTaskId)
            {
                currentTaskId = id;
                taskSince = Time.time;
                teleportsForTask = 0;
                nearSince = -1f;
                corners = new Vector3[0];
            }
            // Running for it: like a player, back into the tower and the door shut behind.
            bool fleeing = Game.Flow != null && Game.Flow.Phase == GamePhase.Chase;
            foreach (ActiveTask t in Game.Tasks.Active)
                if (!t.IsFinished && t.Definition.id.StartsWith("flee")) fleeing = true;
            if (fleeing)
            {
                if (BinocularView.Active) ExitBinoculars();
                Flee(player);
                return;
            }
            // Someone is missing: search the tower like a player would, where the story hid them.
            foreach (ActiveTask t in Game.Tasks.Active)
                if (!t.IsFinished && t.Definition.id == "search_body")
                {
                    if (BinocularView.Active) ExitBinoculars();
                    SearchBody(player);
                    return;
                }
            if (task == null)
            {
                player.AutoInput = Vector2.zero;
                if (BinocularView.Active) ExitBinoculars();
                return;
            }

            string target = task.Definition.targetId;
            // Through the lens: find the thing in it.
            BinocularTarget seen = BinocularTarget.All.FirstOrDefault(b => b != null && b.Id == target);
            if (seen != null)
            {
                LookThroughBinoculars(seen);
                return;
            }
            if (BinocularView.Active) ExitBinoculars();

            if (task.Definition.completion == TaskCompletion.EnterZone)
            {
                TaskZone zone = TaskZone.All.Where(z => z != null && z.ZoneId == target && !z.HasCounted(task))
                    .OrderBy(z => (z.transform.position - player.transform.position).sqrMagnitude).FirstOrDefault();
                if (zone == null)
                {
                    StuckOnce("no zone " + target + " for " + id);
                    return;
                }
                Collider c = zone.GetComponent<Collider>();
                Vector3 centre = c != null ? c.bounds.center : zone.transform.position;
                if (c != null) centre.y = c.bounds.min.y + 0.2f;
                WalkTo(centre, 0.4f, task.Definition.outdoors);
                return;
            }

            // Interact / Collect: something that answers to the target id.
            MonoBehaviour thing = FindInteractable(target, player.transform.position);
            if (thing == null)
            {
                player.AutoInput = Vector2.zero;
                StuckOnce("nothing to use for " + id + " (" + target + ")");
                return;
            }
            Vector3 at = Centre(thing);
            Vector3 stand = StandPoint(at);
            float reach = Flat(at - player.transform.position).magnitude;
            bool sameLevel = Mathf.Abs(stand.y - FeetPos().y) < 0.9f;
            bool there = reach <= 1.7f || Flat(stand - player.transform.position).magnitude <= 0.8f || teleportsForTask >= 2;
            if (!there || !sameLevel)
            {
                nearSince = -1f;
                WalkTo(stand, 0.5f, task.Definition.outdoors);
                return;
            }
            player.AutoInput = Vector2.zero;
            Face(at);
            if (nearSince < 0f) nearSince = Time.unscaledTime;
            if (Time.unscaledTime < nextUse) return;
            nextUse = Time.unscaledTime + 0.7f;
            IInteractable usable = Usable(thing) ?? NearbyUsable(at);
            if (usable != null)
            {
                Write("USE " + ((MonoBehaviour)usable).GetType().Name + " '" + usable.Prompt + "' for " + id);
                usable.Interact();
                Progress();
            }
            else if (Time.unscaledTime - nearSince > 12f)
            {
                StuckOnce("cannot use " + thing.GetType().Name + " " + thing.name + " for " + id);
            }
        }

        private void SearchBody(PlayerMotor player)
        {
            string place = "wardrobe";
            if (Game.World != null)
                foreach (string flag in Game.World.flags)
                    if (flag.StartsWith("bodyAt:") && flag.EndsWith(":" + Game.World.day))
                    {
                        string[] parts = flag.Split(':');
                        if (parts.Length >= 4) place = parts[2];
                    }
            GuestCast cast = FindFirstObjectByType<GuestCast>();
            Transform spot = cast != null ? cast.SpotPoint(place + "_body") : null;
            if (spot == null)
            {
                StuckOnce("no spot for body at " + place);
                return;
            }
            Door wardrobe = place == "wardrobe" ? Door.Find("wardrobe") : null;
            Vector3 goal = spot.position;
            if (wardrobe != null)
            {
                // In front of the wardrobe door, then pull it open.
                Renderer leaf = wardrobe.GetComponentInChildren<Renderer>();
                Vector3 door = leaf != null ? leaf.bounds.center : wardrobe.transform.position;
                Vector3 outDir = door - spot.position;
                outDir.y = 0f;
                goal = new Vector3(door.x, spot.position.y, door.z) + outDir.normalized * 0.9f;
                if (Flat(goal - player.transform.position).magnitude < 1.0f && Mathf.Abs(goal.y - FeetPos().y) < 0.9f)
                {
                    player.AutoInput = Vector2.zero;
                    Face(door);
                    if (!wardrobe.IsOpen && Time.unscaledTime >= nextUse)
                    {
                        nextUse = Time.unscaledTime + 0.8f;
                        Write("SEARCH open the wardrobe");
                        wardrobe.Interact();
                    }
                    return;
                }
            }
            if (Flat(goal - player.transform.position).magnitude < 1.2f && Mathf.Abs(goal.y - FeetPos().y) < 1.2f)
            {
                player.AutoInput = Vector2.zero;
                Face(spot.position + Vector3.up * 0.2f);
                return;
            }
            WalkTo(goal, 0.6f, false);
        }

        private float nextShut;

        private void Flee(PlayerMotor player)
        {
            Door door = Door.Find("entrance");
            if (door == null)
            {
                player.AutoInput = Vector2.zero;
                return;
            }
            Vector3 feet = FeetPos();
            if (door.SideOf(feet) < 1.4f)
            {
                Vector3 inside = door.OutsidePoint(door.FramePosition, -2.4f);
                if (NavMesh.SamplePosition(inside, out NavMeshHit hit, 2f, NavMesh.AllAreas)) inside = hit.position;
                WalkTo(inside, 0.5f, true);
                return;
            }
            player.AutoInput = Vector2.zero;
            Face(door.FramePosition + Vector3.up * 1.2f);
            if (door.IsOpen && Time.unscaledTime >= nextShut)
            {
                nextShut = Time.unscaledTime + 0.6f;
                Write("FLEE inside, shutting the entrance");
                door.Interact();
            }
        }

        // ------------------------------------------------------------------ finding things

        private static readonly Dictionary<Type, FieldInfo[]> idFields = new Dictionary<Type, FieldInfo[]>();

        private static FieldInfo[] IdFields(Type type)
        {
            if (idFields.TryGetValue(type, out FieldInfo[] found)) return found;
            var list = new List<FieldInfo>();
            for (Type t = type; t != null && t != typeof(MonoBehaviour); t = t.BaseType)
                list.AddRange(t.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly)
                    .Where(f => f.FieldType == typeof(string) && f.Name.ToLowerInvariant().Contains("id")));
            found = list.ToArray();
            idFields[type] = found;
            return found;
        }

        private static bool Answers(MonoBehaviour behaviour, string id)
        {
            if (behaviour is TaskTarget target) return target.TargetId == id;
            foreach (FieldInfo field in IdFields(behaviour.GetType()))
                if ((string)field.GetValue(behaviour) == id) return true;
            return false;
        }

        private static MonoBehaviour FindInteractable(string id, Vector3 near)
        {
            MonoBehaviour best = null;
            float bestScore = float.MaxValue;
            foreach (MonoBehaviour b in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                if (!(b is IInteractable) || !b.isActiveAndEnabled || !Answers(b, id)) continue;
                float score = (b.transform.position - near).sqrMagnitude;
                if (!((IInteractable)b).CanInteract) score += 10000f;
                // A door that shares a name with the thing in its room is the way in, not the thing.
                if (b is Door) score += 2500f;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = b;
                }
            }
            return best;
        }

        private static IInteractable Usable(MonoBehaviour thing)
        {
            foreach (MonoBehaviour b in thing.GetComponents<MonoBehaviour>())
                if (b is IInteractable i && b.isActiveAndEnabled && i.CanInteract) return i;
            return null;
        }

        /// <summary>Anything usable right there (the split halves by the chopping block, a lid...).</summary>
        private static IInteractable NearbyUsable(Vector3 at)
        {
            IInteractable best = null;
            float bestDistance = 2.6f;
            foreach (MonoBehaviour b in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                if (!(b is IInteractable i) || !b.isActiveAndEnabled || !i.CanInteract) continue;
                if (b is Door || b is LadderTeleporter || b is RadioSet) continue;
                float d = Vector3.Distance(Centre(b), at);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = i;
                }
            }
            return best;
        }

        private static Vector3 Centre(Component c)
        {
            Collider collider = c.GetComponentInChildren<Collider>();
            if (collider != null && collider.enabled) return collider.bounds.center;
            Renderer renderer = c.GetComponentInChildren<Renderer>();
            return renderer != null ? renderer.bounds.center : c.transform.position;
        }

        /// <summary>The bottom of the player's capsule (the transform sits at its middle).</summary>
        private static Vector3 FeetPos()
        {
            PlayerMotor player = Game.Player;
            if (player == null) return Vector3.zero;
            Vector3 at = player.transform.position;
            var body = player.GetComponent<CharacterController>();
            if (body != null) at.y = body.bounds.min.y;
            return at;
        }

        /// <summary>
        /// Where a player would stand to use something: on the floor right under it (the floor it
        /// is on, not the one above or below), on the NavMesh where there is one, a step away.
        /// </summary>
        private static Vector3 StandPoint(Vector3 thing)
        {
            float floor = thing.y - 1f;
            foreach (RaycastHit hit in Physics.RaycastAll(thing + Vector3.up * 0.2f, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore)
                         .OrderBy(h => h.distance))
            {
                if (hit.distance < 0.25f) continue;
                if (hit.normal.y < 0.7f) continue;
                floor = hit.point.y;
                if (thing.y - floor > 0.35f) break;
            }
            Vector3 onFloor = new Vector3(thing.x, floor, thing.z);
            foreach (float radius in new[] { 0.8f, 1.4f, 2.2f })
                if (NavMesh.SamplePosition(onFloor, out NavMeshHit near, radius, NavMesh.AllAreas) && Mathf.Abs(near.position.y - floor) < 0.45f)
                    return near.position;
            return onFloor;
        }

        // ------------------------------------------------------------------ binoculars

        private void LookThroughBinoculars(BinocularTarget target)
        {
            PlayerMotor player = Game.Player;
            if (!BinocularView.Active)
            {
                BinocularView glasses = FindObjectsByType<BinocularView>(FindObjectsSortMode.None).OrderBy(b => (b.transform.position - player.transform.position).sqrMagnitude).FirstOrDefault();
                if (glasses == null)
                {
                    StuckOnce("no binoculars for " + target.Id);
                    return;
                }
                Vector3 at = Centre(glasses);
                Vector3 stand = StandPoint(at);
                if (Flat(at - player.transform.position).magnitude > 1.6f || Mathf.Abs(stand.y - FeetPos().y) > 0.9f)
                {
                    WalkTo(stand, 0.5f, false);
                    return;
                }
                player.AutoInput = Vector2.zero;
                Face(at);
                if (Time.unscaledTime < nextUse) return;
                nextUse = Time.unscaledTime + 1f;
                if (glasses.CanInteract)
                {
                    Write("USE binoculars for " + target.Id);
                    glasses.Interact();
                }
                return;
            }
            player.AutoInput = Vector2.zero;
            Face(target.Centre);
        }

        private static void ExitBinoculars()
        {
            foreach (BinocularView b in FindObjectsByType<BinocularView>(FindObjectsSortMode.None)) b.Exit();
        }

        // ------------------------------------------------------------------ walking

        private void WalkTo(Vector3 goal, float stopAt, bool outdoors)
        {
            PlayerMotor player = Game.Player;
            Vector3 feet = FeetPos();
            if ((goal - walkGoal).sqrMagnitude > 0.25f || corners.Length == 0)
            {
                walkGoal = goal;
                corners = PlanRoute(feet, goal);
                corner = 0;
                walkCheckAt = Time.time + 2.5f;
                walkCheckPos = feet;
                stuckFor = 0f;
            }

            // The next point on the route that is not under our feet.
            while (corner < corners.Length - 1 && Flat(corners[corner] - feet).magnitude < 0.35f) corner++;
            Vector3 next = corners.Length > 0 ? corners[Mathf.Min(corner, corners.Length - 1)] : goal;
            Vector3 to = Flat(next - feet);
            if (Flat(goal - feet).magnitude <= stopAt && Mathf.Abs(goal.y - feet.y) < 0.9f)
            {
                player.AutoInput = Vector2.zero;
                return;
            }

            OpenDoorAhead(feet, to);
            if (to.sqrMagnitude > 0.0001f)
            {
                Quaternion want = Quaternion.LookRotation(to.normalized);
                player.transform.rotation = Quaternion.RotateTowards(player.transform.rotation, want, 540f * Time.deltaTime);
                player.SetPitch(0f);
            }
            float facing = to.sqrMagnitude > 0.0001f ? Vector3.Angle(player.transform.forward, to) : 0f;
            player.AutoInput = new Vector2(0f, facing < 50f ? 1f : 0.2f);
            player.AutoRun = outdoors || (Game.Flow != null && Game.Flow.Phase == GamePhase.Chase);

            if (Time.time >= walkCheckAt)
            {
                float moved = Mathf.Max(Flat(feet - walkCheckPos).magnitude, Flat(goal - walkCheckPos).magnitude - Flat(goal - feet).magnitude);
                walkCheckAt = Time.time + 2.5f;
                walkCheckPos = feet;
                bool held = player.IsLookLocked || (Game.Dialogue != null && (Game.Dialogue.IsBusy || Game.Dialogue.Choosing));
                if (moved < 0.4f && !held)
                {
                    stuckFor += 2.5f;
                    if (stuckFor >= 5f) TeleportNear(goal, "walk blocked");
                }
                else stuckFor = 0f;
            }
        }

        /// <summary>A NavMesh route when both ends are on it, else straight there (the yard, the roof).</summary>
        private Vector3[] PlanRoute(Vector3 from, Vector3 to)
        {
            if (path == null) path = new NavMeshPath();
            bool fromOn = NavMesh.SamplePosition(from, out NavMeshHit a, 1.2f, NavMesh.AllAreas);
            bool toOn = NavMesh.SamplePosition(to, out NavMeshHit b, 1.0f, NavMesh.AllAreas) && Mathf.Abs(b.position.y - to.y) < 0.6f;
            if (fromOn && toOn && NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete)
            {
                var list = path.corners.ToList();
                list.Add(to);
                return list.ToArray();
            }
            // Different floors with no walkable link (roof ladder, porch off the mesh): straight on,
            // and teleport once that fails.
            if (Mathf.Abs(to.y - from.y) > 2.4f)
            {
                LadderTeleporter ladder = FindObjectsByType<LadderTeleporter>(FindObjectsSortMode.None)
                    .Where(l => l.CanInteract).OrderBy(l => (l.transform.position - from).sqrMagnitude).FirstOrDefault();
                if (ladder != null && Vector3.Distance(ladder.transform.position, from) < 2.2f)
                {
                    Write("USE ladder");
                    ladder.Interact();
                }
            }
            return new[] { to };
        }

        private void OpenDoorAhead(Vector3 feet, Vector3 dir)
        {
            if (Time.unscaledTime < nextUse) return;
            foreach (Door door in FindObjectsByType<Door>(FindObjectsSortMode.None))
            {
                if (door == null || door.IsOpen || !door.CanInteract) continue;
                Vector3 to = Flat(door.FramePosition - feet);
                if (to.magnitude > 1.8f || Mathf.Abs(door.FramePosition.y - feet.y) > 1.5f) continue;
                if (dir.sqrMagnitude > 0.001f && Vector3.Angle(dir, to) > 75f) continue;
                Write("OPEN door " + door.name);
                door.Interact();
                nextUse = Time.unscaledTime + 0.8f;
                return;
            }
        }

        private void TeleportNear(Vector3 goal, string why)
        {
            PlayerMotor player = Game.Player;
            Vector3 spot = goal;
            if (NavMesh.SamplePosition(goal, out NavMeshHit hit, 0.8f, NavMesh.AllAreas) && Mathf.Abs(hit.position.y - goal.y) < 0.5f) spot = hit.position;
            else if (Physics.Raycast(goal + Vector3.up * 1.2f, Vector3.down, out RaycastHit ground, 3f, ~0, QueryTriggerInteraction.Ignore)) spot = ground.point;
            Vector3 face = Flat(goal - spot);
            player.Teleport(spot + Vector3.up * 0.1f, face.sqrMagnitude > 0.01f ? Quaternion.LookRotation(face) : player.transform.rotation);
            teleportsForTask++;
            stuckFor = 0f;
            corners = new Vector3[0];
            string note = "TELEPORT (" + why + ") to " + spot.ToString("F1") + " for " + (currentTaskId ?? "-");
            Write(note);
            if (teleportsForTask == 1) issues.Add("Yürüyemedi (" + DayTag() + "): " + why + " -> " + (currentTaskId ?? "-") + " @" + spot.ToString("F1"));
        }

        private void Face(Vector3 point)
        {
            PlayerMotor player = Game.Player;
            if (player.IsLookLocked) return;
            Vector3 flat = Flat(point - player.transform.position);
            if (flat.sqrMagnitude > 0.0001f) player.transform.rotation = Quaternion.LookRotation(flat.normalized);
            Camera cam = Camera.main;
            if (cam == null) return;
            Vector3 to = point - cam.transform.position;
            float pitch = -Mathf.Atan2(to.y, Flat(to).magnitude) * Mathf.Rad2Deg;
            player.SetPitch(pitch);
        }

        // ------------------------------------------------------------------ stuck

        private void WatchForStuck()
        {
            float idle = Time.unscaledTime - lastProgress;
            if (idle < 90f || Time.unscaledTime - lastStuckLog < 90f) return;
            lastStuckLog = Time.unscaledTime;
            string state = Snapshot();
            Write("STUCK " + idle.ToString("F0") + "s without progress: " + state);
            issues.Add("Takıldı (" + DayTag() + "): " + state);
        }

        private void StuckOnce(string what)
        {
            if (Time.unscaledTime - lastStuckLog < 30f) return;
            lastStuckLog = Time.unscaledTime;
            Write("PROBLEM " + what + " | " + Snapshot());
            issues.Add("Sorun (" + DayTag() + "): " + what);
        }

        private static string Snapshot()
        {
            var sb = new StringBuilder();
            sb.Append("phase=").Append(Game.Flow != null ? Game.Flow.Phase.ToString() : "-");
            sb.Append(" tasks=[");
            if (Game.Tasks != null) sb.Append(string.Join(",", Game.Tasks.Active.Select(t => t.Definition.id + ":" + t.Definition.completion + ":" + t.Definition.targetId)));
            sb.Append("] dialogueBusy=").Append(Game.Dialogue != null && Game.Dialogue.IsBusy);
            sb.Append(" choosing=").Append(Game.Dialogue != null && Game.Dialogue.Choosing);
            if (Game.Player != null) sb.Append(" player=").Append(Game.Player.transform.position.ToString("F1")).Append(" lookLocked=").Append(Game.Player.IsLookLocked);
            return sb.ToString();
        }

        // ------------------------------------------------------------------ log

        private static string DayTag() => "gün " + (Game.World != null ? Game.World.day : -1);

        private void Write(string line)
        {
            string stamped = "[" + Time.unscaledTime.ToString("F0") + "s d" + (Game.World != null ? Game.World.day : -1) + "] " + line;
            log?.WriteLine(stamped);
            recent.Add(stamped);
            if (recent.Count > 25) recent.RemoveAt(0);
        }

        private void WriteSummary()
        {
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("Autopilot summary (" + DateTime.Now + ")");
                sb.AppendLine("Runs: " + runNumber + ", errors logged: " + errorCount);
                foreach (string e in endings) sb.AppendLine("  " + e);
                sb.AppendLine("Issues:");
                foreach (string i in issues) sb.AppendLine("  - " + i);
                File.WriteAllText(SummaryPath, sb.ToString(), new UTF8Encoding(false));
            }
            catch (Exception) { }
        }

        private static string Short(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Replace('\n', ' ');
            return s.Length <= max ? s : s.Substring(0, max) + "…";
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }
    }
}
