using System.Collections;
using UnityEngine;
using Yanki.Core;
using Yanki.Dialogue;
using Yanki.Player;
using Yanki.Tasks;
using Yanki.World;
using ScareSound = Yanki.Scenario.Scares.ScareSound;
using StingerKind = Yanki.Scenario.Scares.StingerKind;

namespace Yanki.Scenario
{
    /// <summary>
    /// The technician and his axe. The morning after the player turns someone away (at the door or
    /// on the radio), the stove needs wood. While the player splits logs, Lyle is suddenly right
    /// behind them with a bigger axe, grinning; he found the one who was not let in, and he blames
    /// the player. Then he comes for them. The only way out is inside the tower with the entrance
    /// shut before he reaches it; then he laughs through the glass, threatens, and leaves. If he
    /// gets them, the camera falls into the snow and he keeps swinging.
    /// </summary>
    public abstract partial class StoryDay
    {
        private const string TechnicianId = "technician";
        protected const string AxeChaseDone = "axeChase.done";

        /// <summary>Remembers that someone real was turned away today (door or radio).</summary>
        protected void MarkTurnedAway(string id, bool isEcho)
        {
            // The Echo wearing a face is not a person left in the cold; the staff are not guests.
            if (string.IsNullOrEmpty(id) || isEcho || id == TechnicianId || id.StartsWith("sheriff") || id.StartsWith("officer")) return;
            World.SetFlag("turnedAway:" + id);
            World.SetFlag("turnedAwayDay:" + World.day);
            World.SetFlag("lastTurnedAway:" + id);
            foreach (string flag in World.flags.ToArray())
                if (flag.StartsWith("lastTurnedAway:") && flag != "lastTurnedAway:" + id) World.ClearFlag(flag);
        }

        /// <summary>True on a morning after a day on which someone was turned away (once a run).</summary>
        protected bool AxeChaseDue()
        {
            if (World.HasFlag(AxeChaseDone) || World.day < 3 || World.day >= 10) return false;
            if (Cast == null || !Cast.Has(TechnicianId)) return false;
            NpcRecord tech = World.Get(TechnicianId);
            if (tech != null && (tech.IsResident || tech.status == NpcStatus.Dead)) return false;
            for (int d = 1; d < World.day; d++)
                if (World.HasFlag("turnedAwayDay:" + d)) return true;
            return false;
        }

        private string LastTurnedAway()
        {
            foreach (string flag in World.flags)
                if (flag.StartsWith("lastTurnedAway:")) return flag.Substring("lastTurnedAway:".Length);
            return null;
        }

        /// <summary>Runs the axe chase if it is due today. Returns normally if the player escapes.</summary>
        protected IEnumerator TechnicianAxeChaseIfDue()
        {
            if (!AxeChaseDue()) yield break;
            World.SetFlag(AxeChaseDone);
            yield return TechnicianAxeChase();
        }

        protected IEnumerator TechnicianAxeChase()
        {
            string victim = LastTurnedAway();
            string victimName = !string.IsNullOrEmpty(victim) ? Name(victim) : "o adam";
            yield return Think("axe.morning");

            // Split wood at the block until the first piece is done and the player is busy there.
            ActiveTask chop = Game.Tasks != null ? Game.Tasks.StartTask("collect_wood") : null;
            while (chop != null && !chop.IsFinished && chop.Progress < 1) yield return null;
            yield return Wait(1.2f);

            // Right behind them, close, axe in hand. Never seen arriving.
            GameObject body = Cast.Body(TechnicianId);
            var brain = body != null ? body.GetComponent<ResidentBrain>() : null;
            PlayerMotor player = Game.Player;
            if (body == null || brain == null || player == null) yield break;
            // Behind them, but where they can actually see him when they turn: never through a wall.
            Vector3 eyes = Camera.main != null ? Camera.main.transform.position : player.transform.position + Vector3.up * 0.7f;
            Vector3 behind;
            if (!FindStandingSpot(eyes, player.transform.position.y - 0.95f, -player.transform.forward, 2f, 1.2f, out behind))
            {
                behind = player.transform.position - player.transform.forward * 2f;
                if (UnityEngine.AI.NavMesh.SamplePosition(behind, out UnityEngine.AI.NavMeshHit spot, 2f, UnityEngine.AI.NavMesh.AllAreas)) behind = spot.position;
            }
            Cast.Show(TechnicianId, "door");
            brain.Scripted = true;
            brain.KeepEntranceShut = true;
            var agent = body.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (agent != null) { agent.enabled = true; agent.Warp(behind); }
            body.transform.SetPositionAndRotation(behind, Quaternion.LookRotation(Flat(player.transform.position - behind)));
            GuestActing acting = Cast.GiveAxe(TechnicianId, true);
            var look = body.GetComponent<LookAtPlayer>();
            if (look != null) look.FixedStare = true;

            // He speaks from behind; the player turns round to him.
            yield return Say(TechnicianId, "axe.behind");
            Vector3 face = body.transform.position + Vector3.up * 1.65f;
            for (float t = 0f; t < 5f && Scares != null && !Scares.IsSeen(face); t += Time.deltaTime) yield return null;
            if (Scares != null) yield return Scares.Glimpse(face);

            // The jolt of seeing him there.
            if (Scares != null)
            {
                if (Scares.Audio != null) Scares.Audio.Stinger(StingerKind.Mid, 1f);
                Scares.Cam.Shake(0.35f, 0.45f);
                Scares.Cam.Pulse(0.6f, 5f, 140f);
                if (Scares.Audio != null) Scares.Audio.Heart = 0.8f;
                Scares.Cam.Dread = 0.35f;
            }
            if (acting != null) acting.Perform("raise_axe");
            yield return Think("axe.turned");
            yield return Say(TechnicianId, "axe.better");
            if (acting != null) acting.EndPerform();
            yield return Think("axe.uneasy");
            yield return Lines(TechnicianId, DialogueMode.Face, NameIn(TechnicianId, "axe.corpse", victimName));
            if (Scares != null) Scares.Cam.Dread = 0.45f;
            // Questions, each with only one thing to say back, and every answer makes it worse.
            yield return AxeInterrogation(body, acting, victimName);
            if (Scares != null) Scares.Cam.Dread = 0.65f;

            // He steps in, slowly. The task appears. Then he runs.
            if (Game.Tasks != null) Game.Tasks.CancelTask("collect_wood");
            ActiveTask flee = Game.Tasks != null
                ? Game.Tasks.StartTask(new TaskDefinition { id = "flee_technician", title = "Teknisyenden kaç! Kuleye gir, kapıyı kapat.", completion = TaskCompletion.Manual, targetId = "none", requiredCount = 1, timeCostMinutes = 0f })
                : null;
            yield return Say(TechnicianId, "axe.come");
            yield return Think("axe.run");
            if (acting != null) acting.Perform("raise_axe");
            var music = Yanki.Atmosphere.TensionMusic.Instance;
            if (music != null) music.Panic = 0.5f;
            float slow = 0f;
            while (slow < 3.5f)
            {
                slow += Time.deltaTime;
                if (agent != null && agent.enabled && agent.isOnNavMesh)
                {
                    agent.speed = 0.9f;
                    agent.SetDestination(player.transform.position);
                }
                yield return null;
            }

            // The chase. He is a little slower than a running player: a head start is enough, if
            // the door is shut behind them.
            var escaped = new Ref<bool>();
            var caught = new Ref<bool>();
            if (Game.Flow != null) Game.Flow.SetPhase(GamePhase.Chase);
            yield return AxeHunt(body, agent, escaped, caught);
            if (Game.Flow != null && !caught.Value) Game.Flow.SetPhase(GamePhase.Day);
            if (music != null) music.Panic = 0f;
            if (flee != null && Game.Tasks != null) Game.Tasks.CancelTask("flee_technician");

            if (caught.Value)
            {
                yield return AxeDeath(body, acting);
                yield return Die("deaths.axe.killed");
                yield break;
            }

            // Safe behind the glass. He comes to the door, laughs, and promises to come back.
            if (Scares != null) { Scares.Cam.Dread = 0.3f; Scares.Cam.ShakeFloor = 0f; }
            yield return Think("axe.escaped");
            Transform door = Cast.SpotPoint("door");
            if (door != null && agent != null && agent.enabled && agent.isOnNavMesh)
            {
                agent.speed = 1.2f;
                agent.SetDestination(door.position);
                for (float t = 0f; t < 20f && Vector3.Distance(body.transform.position, door.position) > 0.5f; t += Time.deltaTime) yield return null;
                brain.Warp(door, false);
            }
            if (acting != null) acting.Perform("lower_axe");
            if (Scares != null) Scares.SoundAt(ScareSound.Laugh, body.transform.position + Vector3.up * 1.6f, 1f, 40f);
            yield return Say(TechnicianId, "axe.glass.laugh");
            yield return Lines(TechnicianId, DialogueMode.Face, NameIn(TechnicianId, "axe.glass.threat", victimName));
            yield return Say(TechnicianId, "axe.leave");
            if (acting != null) acting.EndPerform();
            if (look != null) look.FixedStare = false;
            if (Scares != null) { Scares.Cam.Dread = 0f; if (Scares.Audio != null) Scares.Audio.Heart = 0f; }
            SendAway(TechnicianId);
            yield return Wait(4f);
        }

        // What the player can say to each of his questions: one thing, every time.
        private static readonly string[] AxeAnswers =
        {
            "\"Kurallara uydum. Yapmam gerekeni yaptım.\"",
            "\"Onun gerçekten o olduğunu bilemezdim.\"",
            "\"Lyle. Baltayı indir. Konuşalım.\"",
            "\"...Ne demek istiyorsun?\""
        };

        /// <summary>
        /// He asks; the player has one answer; he answers that ruder, and a step closer each time,
        /// until it is plain what he came for. The last thing he says leaves no doubt.
        /// </summary>
        private IEnumerator AxeInterrogation(GameObject body, GuestActing acting, string victimName)
        {
            PlayerMotor player = Game.Player;
            for (int i = 0; i < AxeAnswers.Length; i++)
            {
                yield return Lines(TechnicianId, DialogueMode.Face, NameIn(TechnicianId, "axe.q" + (i + 1), victimName));
                var answer = new Dialogue.ChoiceResult();
                yield return Choose(answer, "Teknisyen cevap bekliyor.", AxeAnswers[i]);
                if (i == 1)
                {
                    // He drives the axe into the block beside him.
                    if (acting != null) acting.Perform("raise_axe");
                    if (Scares != null)
                    {
                        Scares.SoundAt(ScareSound.Gore, body.transform.position + Vector3.up, 0.5f, 20f);
                        Scares.Cam.Shake(0.2f, 0.25f);
                    }
                }
                yield return Lines(TechnicianId, DialogueMode.Face, NameIn(TechnicianId, "axe.r" + (i + 1), victimName));
                if (i == 1 && acting != null) acting.EndPerform();
                // A step closer.
                if (player != null && body != null)
                {
                    Vector3 from = body.transform.position;
                    Vector3 to = player.transform.position - from;
                    to.y = 0f;
                    float step = Mathf.Min(0.4f, Mathf.Max(0f, to.magnitude - 1.3f));
                    Vector3 goal = from + to.normalized * step;
                    if (Scares != null) Scares.SoundAt(ScareSound.Footsteps, from, 0.5f, 10f);
                    var agent = body.GetComponent<UnityEngine.AI.NavMeshAgent>();
                    for (float t = 0f; t < 0.6f && step > 0.01f; t += Time.deltaTime)
                    {
                        Vector3 next = Vector3.Lerp(from, goal, Mathf.SmoothStep(0f, 1f, t / 0.6f));
                        // On the NavMesh the agent owns the position: move it, not the transform.
                        if (agent != null && agent.enabled && agent.isOnNavMesh) agent.Move(next - body.transform.position);
                        else body.transform.position = next;
                        yield return null;
                    }
                }
                if (Scares != null)
                {
                    Scares.Cam.Dread = 0.45f + i * 0.07f;
                    if (Scares.Audio != null) Scares.Audio.Heart = 0.6f + i * 0.1f;
                }
                var music = Yanki.Atmosphere.TensionMusic.Instance;
                if (music != null) music.Panic = 0.1f + i * 0.08f;
            }
            if (acting != null) acting.Perform("raise_axe");
            if (Scares != null && Scares.Audio != null) Scares.Audio.Stinger(StingerKind.Mid, 0.9f);
            yield return Lines(TechnicianId, DialogueMode.Face, NameIn(TechnicianId, "axe.verdict", victimName));
            if (acting != null) acting.EndPerform();
        }

        /// <summary>The technician runs the player down until he has them or the entrance is shut on him.</summary>
        private IEnumerator AxeHunt(GameObject body, UnityEngine.AI.NavMeshAgent agent, Ref<bool> escaped, Ref<bool> caught)
        {
            PlayerMotor player = Game.Player;
            Door entrance = Door.Find(EntranceId);
            float repath = 0f;
            bool wasOpen = entrance != null && entrance.IsOpen;
            float bangAt = 0f;
            for (float t = 0f; t < 150f; t += Time.deltaTime)
            {
                Vector3 me = body.transform.position;
                Vector3 target = player.transform.position;
                float distance = Vector3.Distance(me, target);
                // Inside: indoors, or just over the threshold (the hall by the door is barely insulated).
                bool playerInside = Yanki.Atmosphere.InteriorVolume.InsulationAt(target + Vector3.up) > 0.5f
                                    || (entrance != null && entrance.SideOf(target) > 0.3f && Mathf.Abs(target.y - entrance.FramePosition.y) < 2f);
                bool shut = entrance != null && !entrance.IsOpen;
                if (shut && wasOpen)
                {
                    // Slammed on him: caught in the frame but not yet through, he is shoved back out;
                    // already over the threshold, he is in with the player and keeps coming.
                    float side = entrance.SideOf(me);
                    if (side < 0.45f && side > -1.2f)
                    {
                        Vector3 outside = entrance.OutsidePoint(me, 0.8f);
                        if (UnityEngine.AI.NavMesh.SamplePosition(outside, out UnityEngine.AI.NavMeshHit pushed, 1f, UnityEngine.AI.NavMesh.AllAreas)) outside = pushed.position;
                        if (agent != null && agent.enabled) agent.Warp(outside);
                        else body.transform.position = outside;
                        if (Scares != null) Scares.SoundAt(ScareSound.Knock, entrance.FramePosition + Vector3.up, 1f, 25f);
                        me = body.transform.position;
                    }
                }
                wasOpen = entrance != null && entrance.IsOpen;
                // The NavMesh runs through the doorway whether the door is open or not: while it is
                // shut and he is on the outside, he cannot cross the frame. He beats on the glass.
                if (shut && entrance.SideOf(me) <= 0.05f)
                {
                    bool atFrame = Vector3.Distance(me, entrance.FramePosition) < 1.7f;
                    if (atFrame && entrance.SideOf(me) > -0.55f)
                    {
                        Vector3 back = entrance.OutsidePoint(me, 0.75f);
                        if (UnityEngine.AI.NavMesh.SamplePosition(back, out UnityEngine.AI.NavMeshHit held, 1f, UnityEngine.AI.NavMesh.AllAreas)) back = held.position;
                        if (agent != null && agent.enabled && agent.isOnNavMesh) { agent.ResetPath(); agent.Warp(back); }
                        else body.transform.position = back;
                        me = body.transform.position;
                        bangAt -= Time.deltaTime;
                        if (bangAt <= 0f && Scares != null)
                        {
                            bangAt = 0.9f;
                            Scares.SoundAt(ScareSound.Knock, entrance.FramePosition + Vector3.up, 1f, 25f);
                            Scares.Cam.Shake(0.15f, 0.2f);
                        }
                    }
                }
                // In the building: over the threshold (the frame plane), and either well indoors or
                // still in the doorway (where the interior volume has not taken him in yet).
                bool techIndoors = Yanki.Atmosphere.InteriorVolume.InsulationAt(me + Vector3.up) > 0.5f;
                bool techInside = entrance != null
                    ? entrance.SideOf(me) > 0f && (techIndoors || Vector3.Distance(me, entrance.FramePosition) < 2.5f)
                    : techIndoors;
                // Shut out: the player is in, he is not, and the entrance is closed between them.
                if (playerInside && !techInside && shut)
                {
                    escaped.Value = true;
                    yield break;
                }
                // A shut door between them is a wall: no reaching through it from the doorstep.
                bool doorBetween = entrance != null && !entrance.IsOpen
                                   && Mathf.Sign(entrance.SideOf(me)) != Mathf.Sign(entrance.SideOf(target))
                                   && Vector3.Distance(me, entrance.FramePosition) < 4f;
                if (!doorBetween && distance < 1.35f && Mathf.Abs(me.y - target.y) < 1.5f)
                {
                    caught.Value = true;
                    yield break;
                }
                float closeness = 1f - Mathf.InverseLerp(2f, 20f, distance);
                if (Scares != null)
                {
                    Scares.Cam.ShakeFloor = 0.02f + closeness * 0.12f;
                    Scares.Cam.Dread = 0.3f + closeness * 0.5f;
                    if (Scares.Audio != null) Scares.Audio.Heart = 0.6f + closeness * 0.4f;
                }
                var music = Yanki.Atmosphere.TensionMusic.Instance;
                if (music != null) music.Panic = 0.5f + closeness * 0.5f;

                if (agent != null && agent.enabled && agent.isOnNavMesh)
                {
                    // Slightly slower than a sprint; outside the shut entrance he cannot get in.
                    agent.speed = 4.0f;
                    repath -= Time.deltaTime;
                    if (repath <= 0f)
                    {
                        repath = 0.25f;
                        if (UnityEngine.AI.NavMesh.SamplePosition(target, out UnityEngine.AI.NavMeshHit hit, 2f, UnityEngine.AI.NavMesh.AllAreas))
                            agent.SetDestination(hit.position);
                    }
                    if (agent.velocity.sqrMagnitude > 0.05f)
                        body.transform.rotation = Quaternion.Slerp(body.transform.rotation, Quaternion.LookRotation(Flat(agent.velocity)), Time.deltaTime * 10f);
                    var animator = body.GetComponent<Animator>();
                    if (animator != null && animator.runtimeAnimatorController != null) animator.SetFloat("Speed", agent.velocity.magnitude);
                    // Inner doors he throws open; the entrance only if it is standing open already.
                    OpenInnerDoorsAhead(body.transform);
                }
                yield return null;
            }
            caught.Value = true;
        }

        /// <summary>
        /// Debug check of the door rule: the player stands just inside, the technician charges from
        /// the yard and the entrance is slammed when he is one metre short of it. Logs the outcome.
        /// </summary>
        protected IEnumerator AxeDoorTest()
        {
            Door entrance = Door.Find(EntranceId);
            GameObject body = Cast != null ? Cast.Body(TechnicianId) : null;
            PlayerMotor player = Game.Player;
            if (entrance == null || body == null || player == null) yield break;
            Vector3 frame = entrance.FramePosition;
            Vector3 outward = (entrance.OutsidePoint(frame, 1f) - frame);
            outward.y = 0f;
            outward.Normalize();
            entrance.SetOpenImmediate(true);
            player.Teleport(frame - outward * 1.0f + Vector3.up * 0.95f, Quaternion.LookRotation(outward));
            Cast.Show(TechnicianId, "door");
            var brain = body.GetComponent<ResidentBrain>();
            if (brain != null) { brain.Scripted = true; brain.KeepEntranceShut = true; }
            var agent = body.GetComponent<UnityEngine.AI.NavMeshAgent>();
            Vector3 start = frame + outward * 5f;
            if (UnityEngine.AI.NavMesh.SamplePosition(start, out UnityEngine.AI.NavMeshHit hit, 3f, UnityEngine.AI.NavMesh.AllAreas)) start = hit.position;
            if (agent != null) { agent.enabled = true; agent.Warp(start); }
            Cast.GiveAxe(TechnicianId, true);
            yield return Wait(0.5f);
            var escaped = new Ref<bool>();
            var caught = new Ref<bool>();
            Coroutine hunt = Director.StartCoroutine(AxeHunt(body, agent, escaped, caught));
            bool closed = false;
            float closedAt = 0f;
            float deepest = -99f;
            for (float t = 0f; t < 15f && !escaped.Value && !caught.Value; t += Time.deltaTime)
            {
                float side = entrance.SideOf(body.transform.position);
                if (!closed && side > -1.0f) { entrance.SetOpen(false); closed = true; closedAt = side; }
                if (closed) deepest = Mathf.Max(deepest, side);
                yield return null;
            }
            Director.StopCoroutine(hunt);
            Debug.Log($"[AxeDoorTest] closed at side {closedAt:F2}, deepest after close {deepest:F2}, escaped {escaped.Value}, caught {caught.Value}");
        }

        private static void OpenInnerDoorsAhead(Transform who)
        {
            Vector3 ahead = who.position + who.forward * 0.9f + Vector3.up;
            foreach (Collider c in Physics.OverlapSphere(ahead, 0.7f, ~0, QueryTriggerInteraction.Collide))
            {
                Door door = c.GetComponentInParent<Door>();
                if (door != null && !door.IsOpen && door.DoorId != EntranceId) door.SetOpen(true);
            }
        }

        /// <summary>
        /// He has them. The view is wrenched to him, the first blow lands, the camera drops into the
        /// snow on its side and stays open: he stands over it and keeps swinging, blood across the
        /// lens and on everything around, until it goes black.
        /// </summary>
        private IEnumerator AxeDeath(GameObject body, GuestActing acting)
        {
            PlayerMotor player = Game.Player;
            Camera cam = Camera.main;
            if (player == null || cam == null) yield break;
            player.AddLock(this, PlayerLock.All);
            var agent = body.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (agent != null && agent.enabled && agent.isOnNavMesh) agent.ResetPath();
            var animator = body.GetComponent<Animator>();
            if (animator != null && animator.runtimeAnimatorController != null) animator.SetFloat("Speed", 0f);

            Transform pivot = player.CameraPivot != null ? player.CameraPivot : cam.transform;
            player.enabled = false;
            Vector3 head = body.transform.position + Vector3.up * 1.65f;
            // Wrenched round to face him.
            Quaternion from = pivot.rotation;
            Quaternion to = Quaternion.LookRotation(head - pivot.position);
            if (Scares != null && Scares.Audio != null) Scares.Audio.Stinger(StingerKind.Big, 1f);
            for (float t = 0f; t < 0.2f; t += Time.deltaTime)
            {
                pivot.rotation = Quaternion.Slerp(from, to, t / 0.2f);
                yield return null;
            }
            if (acting != null)
            {
                acting.Perform("swing");
                acting.StrikeTarget = pivot.position;
            }
            ScreenBlood blood = ScreenBlood.Get();

            // Swings: the first takes the player down; the rest land while the camera lies there.
            Vector3 groundEye = Vector3.zero;
            Quaternion groundLook = Quaternion.identity;
            for (int blow = 0; blow < 6; blow++)
            {
                // Raise...
                if (acting != null) acting.SwingPhase = 0f;
                yield return Wait(blow == 0 ? 0.45f : 0.55f);
                if (Scares != null) Scares.SoundAt(ScareSound.Swish, body.transform.position + Vector3.up * 1.8f, 0.9f, 20f);
                // ...and down.
                for (float t = 0f; t < 0.16f; t += Time.deltaTime)
                {
                    if (acting != null) acting.SwingPhase = t / 0.16f;
                    yield return null;
                }
                if (acting != null) acting.SwingPhase = 1f;
                Vector3 impact = pivot.position;
                if (Scares != null)
                {
                    Scares.SoundAt(ScareSound.Gore, impact, 1f, 25f);
                    if (Scares.Audio != null)
                    {
                        Scares.Audio.Play2D(Scares.Audio.LibraryClip(l => l.boneCrack), 0.8f);
                        if (blow < 3) Scares.Audio.Play2D(Scares.Audio.LibraryClip(l => l.painShort), Mathf.Lerp(1f, 0.55f, blow / 3f), Random.Range(0.85f, 1f));
                        Scares.Audio.Heart = Mathf.Max(0f, 1f - blow * 0.2f);
                    }
                    Scares.Cam.Shake(0.55f, 0.35f);
                    Scares.Cam.Dread = Mathf.Min(1f, 0.6f + blow * 0.1f);
                }
                blood.Hit(2 + blow, Mathf.Clamp01(0.3f + blow * 0.15f));
                // The lens takes the blood (ScreenBlood); no particle sprites flung into the camera.

                if (blow == 0)
                {
                    // The fall: the view drops to the ground and rolls onto its side, looking up at him.
                    groundEye = player.transform.position + Vector3.up * 0.14f + Flat(player.transform.position - body.transform.position) * 0.2f;
                    Vector3 up = (body.transform.position + Vector3.up * 1.3f) - groundEye;
                    groundLook = Quaternion.LookRotation(up.normalized, Vector3.up) * Quaternion.Euler(0f, 0f, 78f);
                    Vector3 startPos = pivot.position;
                    Quaternion startRot = pivot.rotation;
                    for (float t = 0f; t < 0.5f; t += Time.deltaTime)
                    {
                        float k = t / 0.5f;
                        float bounce = k > 0.75f ? Mathf.Sin((k - 0.75f) / 0.25f * Mathf.PI) * 0.05f : 0f;
                        pivot.position = Vector3.Lerp(startPos, groundEye, k * k) + Vector3.up * bounce;
                        pivot.rotation = Quaternion.Slerp(startRot, groundLook, k);
                        yield return null;
                    }
                    pivot.position = groundEye;
                    pivot.rotation = groundLook;
                    if (Scares != null) Scares.SoundAt(ScareSound.HeavyStep, groundEye, 0.8f, 15f);
                    // He steps over the body to keep at it.
                    body.transform.rotation = Quaternion.LookRotation(Flat(groundEye - body.transform.position));
                }
                if (acting != null) acting.StrikeTarget = groundEye != Vector3.zero ? groundEye + Vector3.up * 0.1f : pivot.position;
                pivot.position = groundEye != Vector3.zero ? groundEye : pivot.position;
                pivot.rotation = groundEye != Vector3.zero ? groundLook : pivot.rotation;
            }
            yield return Wait(0.4f);
            if (Game.Fader != null) yield return Game.Fader.FadeOut(0.05f);
            blood.Clear();
            if (Scares != null) { Scares.Cam.Dread = 0f; Scares.Cam.ShakeFloor = 0f; if (Scares.Audio != null) Scares.Audio.Heart = 0f; }
        }

        /// <summary>A line set with {name} filled in.</summary>
        private string[] NameIn(string speaker, string key, string name)
        {
            DialogueDatabase db = Game.Dialogue != null ? Game.Dialogue.Database : null;
            string[] lines = db != null ? db.GetLines(speaker, key) : new string[0];
            var result = new string[lines.Length];
            for (int i = 0; i < lines.Length; i++) result[i] = lines[i].Replace("{name}", name);
            return result;
        }
    }
}
