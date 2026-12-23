using System.Collections;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using Yanki.Core;
using Yanki.Scenario;
using Yanki.World;

namespace Yanki.EditorTools
{
    /// <summary>
    /// Checks the tower in Play mode without anyone at the keyboard: a capsule of the player's size
    /// walks every room and both stairs, the NavMesh joins them, the stove, wardrobe and fridge
    /// open and shut. Batch use (no -quit): -executeMethod Yanki.EditorTools.TowerPlayCheck.Batch
    /// -out dir [-autopilot seconds]; the report goes to dir/check.txt.
    /// </summary>
    public static class TowerPlayCheck
    {
        private static IEnumerator routine;
        private static float waitUntil;
        private static readonly StringBuilder report = new StringBuilder();
        private static string folder;
        private static float pilotSeconds;
        private static int errors;

        public static void Batch()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, "-out"), p = System.Array.IndexOf(args, "-autopilot");
            folder = args[i + 1];
            pilotSeconds = p >= 0 ? float.Parse(args[p + 1]) : 0f;
            Directory.CreateDirectory(folder);
            EditorSceneManager.OpenScene("Assets/Scenes/Yanki_Main.unity", OpenSceneMode.Single);
            report.Clear();
            errors = 0;
            Application.logMessageReceived += OnLog;
            routine = pilotSeconds > 0f ? Pilot() : Run();
            EditorApplication.update += Step;
            EditorApplication.EnterPlaymode();
        }

        private static void OnLog(string message, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            if (errors++ < 12) Say("ERROR " + message.Split('\n')[0]);
        }

        private static void Say(string line) { report.AppendLine(line); File.WriteAllText(Path.Combine(folder, "check.txt"), report.ToString()); }

        private static void Step()
        {
            if (!EditorApplication.isPlaying || Game.Player == null || Time.realtimeSinceStartup < waitUntil) return;
            bool more;
            try
            {
                more = routine.MoveNext();
                if (more && routine.Current is IEnumerator inner) while (inner.MoveNext()) { }
            }
            catch (System.Exception e) { Say("FAILED " + e); more = false; }
            if (more) { waitUntil = routine.Current is float s ? Time.realtimeSinceStartup + s : 0f; return; }
            Say("errors " + errors);
            EditorApplication.update -= Step;
            Application.logMessageReceived -= OnLog;
            EditorApplication.Exit(0);
        }

        /// <summary>The game played by the autopilot for a while, for errors and places it cannot reach.</summary>
        private static IEnumerator Pilot()
        {
            yield return 2f;
            AutoPilot.Begin(1, AutoPilot.ChoicePolicy.Random, 5f, 3);
            for (float t = 0f; t < pilotSeconds && !AutoPilot.Finished; t += 5f) yield return 5f;
            Say(AutoPilot.Status);
            AutoPilot.End();
            yield return 0.5f;
        }

        private static IEnumerator Run()
        {
            yield return 2f;
            foreach (Door d in Object.FindObjectsByType<Door>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (d.DoorId != "wardrobe") d.SetOpenImmediate(true);
            yield return 0.5f;

            const float gf = 2.2f, bf = -0.6f;
            yield return Walk("corridor>guest>hall", new Vector3(6.55f, gf, -5f), new Vector3(6.55f, gf, -0.5f), new Vector3(6.55f, gf, 4.5f));
            var paths = new (string name, Vector3 a, Vector3 b)[]
            {
                ("entrance>guest", new Vector3(6.55f, gf, -5f), new Vector3(1.5f, gf, -4f)),
                ("guest>hall", new Vector3(1.5f, gf, -4f), new Vector3(1.6f, gf, 1.6f)),
                ("hall>sitting", new Vector3(1.6f, gf, 1.6f), new Vector3(-1.75f, gf, 7f)),
                ("sitting>bath", new Vector3(-1.75f, gf, 7f), new Vector3(-3.2f, gf, 10.35f)),
                ("hall>small", new Vector3(1.6f, gf, 1.6f), new Vector3(-4.5f, gf, 3.4f)),
                ("corridor>radio", new Vector3(6.55f, gf, 4.5f), new Vector3(6.0f, gf, 9.5f)),
                ("hall>basement", new Vector3(1.6f, gf, 1.6f), new Vector3(-3f, bf, 3.7f)),
                ("basement>generator", new Vector3(-3f, bf, 3.7f), new Vector3(-5.6f, bf, 4.8f)),
                ("basement>fuse", new Vector3(-3f, bf, 3.7f), new Vector3(-3.4f, bf, 1.6f)),
                ("basement>storage", new Vector3(-3f, bf, 3.7f), new Vector3(0.8f, bf, 1.4f)),
                ("basement>corridor (up)", new Vector3(-3f, bf, 3.7f), new Vector3(6.55f, gf, 0f)),
                ("yard>entrance", new Vector3(6.55f, 0f, -11f), new Vector3(6.55f, gf, -5f)),
                ("roof>lookout", new Vector3(0f, 5.3f, 0f), new Vector3(-6.3f, 7.39f, -3.6f)),
            };
            foreach ((string name, Vector3 a, Vector3 b) in paths)
            {
                var path = new NavMeshPath();
                bool from = NavMesh.SamplePosition(a, out NavMeshHit ha, 1.5f, NavMesh.AllAreas), to = NavMesh.SamplePosition(b, out NavMeshHit hb, 1f, NavMesh.AllAreas);
                if (from && to) NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, path);
                Say($"nav {name}: {(from && to ? path.status.ToString() : "no mesh " + from + "/" + to)}");
                if (from && to && path.status == NavMeshPathStatus.PathComplete) yield return Walk(name, path.corners);
            }

            yield return Walk("sitting>bath", new Vector3(-1.75f, gf, 6.8f), new Vector3(-2.2f, gf, 8f), new Vector3(-2.6f, gf, 8.9f), new Vector3(-3.7f, gf, 9.2f), new Vector3(-3.7f, gf, 10.1f), new Vector3(-2f, gf, 10.2f));

            yield return Walk("guest>stove", new Vector3(-3.5f, gf, -2.5f), new Vector3(-3.4f, gf, -0.6f), new Vector3(-6.1f, gf, -0.5f));

            // People in the seats.
            var cast = Object.FindFirstObjectByType<GuestCast>();
            string[] who = { "agnes", "benny", "claire", "danny" }, seats = { "guest0", "guest1", "guest2", "guest4" };
            for (int i = 0; i < who.Length; i++)
                if (cast.Has(who[i])) cast.Show(who[i], seats[i]);
            yield return 2f;
            foreach (string seat in seats)
            {
                Transform at = cast.SpotPoint(seat);
                Shot("play_" + seat, at.position + at.forward * 1.9f + at.right * 0.9f + Vector3.up * 1.4f, at.position + Vector3.up * 0.6f);
            }
            foreach (string id in who) if (cast.Has(id)) cast.Hide(id);

            // Things that open.
            var stove = Object.FindFirstObjectByType<StoveMechanism>();
            var handle = Object.FindFirstObjectByType<StoveDoorHandle>();
            // What a player at the stove really points at.
            Vector3 eye = new Vector3(-5.75f, gf + 1.62f, -0.05f), aim = handle.GetComponent<Collider>().bounds.center;
            Say("stove aimed at: " + (Physics.Raycast(eye, aim - eye, out RaycastHit seen, 2.4f, ~0, QueryTriggerInteraction.Collide) ? seen.collider.name : "nothing"));
            Say("stove prompt: " + handle.Prompt + " angle " + handle.transform.localEulerAngles.y);
            Shot("play_stove_shut", stove.transform.TransformPoint(new Vector3(0.25f, 1.1f, 1.5f)), stove.transform.TransformPoint(new Vector3(0f, 0.5f, 0f)));
            handle.Interact();
            yield return 1.2f;
            foreach (ParticleSystem ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
                if (ps.name == "Flames" || ps.name == "Embers") ps.Simulate(1f, true, true); // nothing draws them in batch mode, so they sleep
            yield return 0.1f; // their bounds follow a frame later
            Say("stove opened: " + handle.Prompt + " angle " + handle.transform.localEulerAngles.y);
            Shot("play_stove_open", stove.transform.TransformPoint(new Vector3(0.25f, 1.1f, 1.5f)), stove.transform.TransformPoint(new Vector3(0f, 0.5f, 0f)));
            handle.Interact();
            yield return 1.2f;
            Say("stove shut: " + handle.Prompt + " angle " + handle.transform.localEulerAngles.y);
            Door wardrobe = Door.Find("wardrobe");
            wardrobe.SetOpen(true);
            foreach (SwitchableProp s in Object.FindObjectsByType<SwitchableProp>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) s.Set(true);
            yield return 1.5f;
            Shot("play_wardrobe", new Vector3(-5.2f, 3.8f, 3.6f), new Vector3(-6f, 3.2f, 1f));
            Shot("play_fridge", new Vector3(5.4f, 3.7f, 7.6f), new Vector3(7.3f, 3.0f, 6.5f));
            Shot("play_kitchen", new Vector3(5.4f, 3.8f, 8.1f), new Vector3(5.4f, 3.1f, 6.2f));

            // Frame cost of the player's camera from a few places.
            foreach ((string n, Vector3 p, Vector3 l) in Places) Say($"render {n}: {Cost(p, l):0.0} ms");
        }

        private static readonly (string n, Vector3 p, Vector3 l)[] Places =
        {
            ("guest", new Vector3(4.6f, 3.85f, -5.2f), new Vector3(-5f, 3f, -1.5f)), ("radio", new Vector3(4.2f, 3.85f, 9.6f), new Vector3(6.6f, 2.9f, 6.2f)),
            ("corridor", new Vector3(6.55f, 3.85f, -5.3f), new Vector3(6.55f, 3.2f, 4f)), ("basement", new Vector3(-0.9f, 1.05f, 3.75f), new Vector3(-5f, 0.6f, 3.75f)),
            ("yard", new Vector3(-6f, 1.8f, -19f), new Vector3(0f, 4.2f, -4f)),
        };

        /// <summary>The same cost in edit mode (no culling by RenderBudget) for each scene in -scenes a;b.</summary>
        public static void Compare()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            folder = args[System.Array.IndexOf(args, "-out") + 1];
            report.Clear();
            foreach (string scene in args[System.Array.IndexOf(args, "-scenes") + 1].Split(';'))
            {
                EditorSceneManager.OpenScene(scene, OpenSceneMode.Single);
                int drawn = 0;
                long triangles = 0;
                foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    Vector3 at = r.bounds.center;
                    Mesh mesh = r.enabled && r.TryGetComponent(out MeshFilter f) ? f.sharedMesh : null;
                    if (mesh == null || Mathf.Abs(at.x) > 9f || at.z < -10f || at.z > 12.5f || at.y > 11f) continue;
                    drawn++;
                    for (int i = 0; i < mesh.subMeshCount; i++) triangles += mesh.GetIndexCount(i) / 3;
                }
                Say($"{Path.GetFileName(scene)} tower: {drawn} renderers, {triangles} triangles");
                foreach ((string n, Vector3 p, Vector3 l) in Places) Say($"{Path.GetFileName(scene)} {n}: {Cost(p, l):0.0} ms");
            }
        }

        /// <summary>Walks a player-sized CharacterController through the points; says where it stops.</summary>
        private static IEnumerator Walk(string name, params Vector3[] points)
        {
            var source = Game.Player.GetComponent<CharacterController>();
            var go = new GameObject("Probe");
            var c = go.AddComponent<CharacterController>();
            c.height = source.height; c.radius = source.radius; c.center = source.center;
            c.stepOffset = source.stepOffset; c.slopeLimit = source.slopeLimit; c.skinWidth = source.skinWidth;
            float foot = c.height * 0.5f - c.center.y + c.skinWidth;
            c.enabled = false;
            go.transform.position = points[0] + Vector3.up * (foot + 0.05f);
            c.enabled = true;
            foreach (Collider other in Game.Player.GetComponentsInChildren<Collider>()) if (other != source) Physics.IgnoreCollision(c, other);
            Physics.IgnoreCollision(c, source);
            Physics.SyncTransforms();
            string result = "ok";
            for (int i = 1; i < points.Length && result == "ok"; i++)
            {
                float best = float.MaxValue;
                int idle = 0;
                while (true)
                {
                    Vector3 d = points[i] - go.transform.position;
                    d.y = 0f;
                    if (d.magnitude < 0.12f) break;
                    if (d.magnitude < best - 0.002f) { best = d.magnitude; idle = 0; }
                    else if (++idle > 120)
                    {
                        Vector3 at = go.transform.position - Vector3.up * foot;
                        string by = "";
                        foreach (Collider hit in Physics.OverlapSphere(go.transform.position + d.normalized * 0.35f, 0.5f, ~0, QueryTriggerInteraction.Ignore)) if (hit.gameObject != go) by += " " + hit.name;
                        result = $"STUCK at {at} towards {points[i]}, near{by}";
                        break;
                    }
                    c.Move(d.normalized * Mathf.Min(0.05f, d.magnitude) + Vector3.down * 0.06f);
                }
            }
            float feet = go.transform.position.y - foot;
            Say($"walk {name}: {result}, feet {feet:0.00} (aim {points[points.Length - 1].y:0.00})");
            Object.DestroyImmediate(go);
            yield return null;
        }

        private static void Shot(string name, Vector3 from, Vector3 to)
        {
            TowerSnapshots.Render(new[] { string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0} {1} {2} {3} {4} {5} {6} 60", name, from.x, from.y, from.z, to.x, to.y, to.z) }, folder);
        }

        private static float Cost(Vector3 from, Vector3 to)
        {
            Camera camera = Camera.main;
            Vector3 p = camera.transform.position;
            Quaternion q = camera.transform.rotation;
            camera.transform.position = from;
            camera.transform.LookAt(to);
            var rt = new RenderTexture(1920, 1080, 24);
            var pixel = new Texture2D(1, 1);
            camera.targetTexture = rt;
            var clock = new System.Diagnostics.Stopwatch();
            double best = double.MaxValue;
            for (int i = 0; i < 40; i++)
            {
                clock.Restart();
                camera.Render();
                RenderTexture.active = rt;
                pixel.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); // waits for the GPU
                best = System.Math.Min(best, clock.Elapsed.TotalMilliseconds); // the least disturbed frame
            }
            RenderTexture.active = null;
            camera.targetTexture = null;
            camera.transform.SetPositionAndRotation(p, q);
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(pixel);
            return (float)best;
        }
    }
}
