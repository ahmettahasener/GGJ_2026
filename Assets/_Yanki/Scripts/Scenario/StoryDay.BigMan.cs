using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Yanki.Core;
using Yanki.Dialogue;
using Yanki.Scenario.Scares;
using Yanki.Tasks;
using Yanki.World;

namespace Yanki.Scenario
{
    /// <summary>
    /// Day 3 morning: a big, smiling man is standing at the entrance when the operator comes out.
    /// He says nothing through the glass, whatever he is asked. Then the smile goes out of his face
    /// and he wrenches at the locked door for a few seconds, staring in; then he turns and runs for
    /// the trees and is gone. Not part of the story: a stranger. Some guests mention him later.
    /// </summary>
    public abstract partial class StoryDay
    {
        public const string BigManId = "bigman";
        public const string BigManSeenFlag = "bigman.seen";

        private static readonly (string shape, float weight)[] FaceSmile =
        {
            // Rocketbox deltas are small: weights above 100 are deliberate (overdrive, not clamped).
            ("AK_44_MouthSmileLeft", 150f), ("AK_45_MouthSmileRight", 150f), ("AU_12_LipCornerPuller", 70f),
            ("AU_06_CheekRaiser", 60f), ("AK_21_EyeWideLeft", 70f), ("AK_22_EyeWideRight", 70f),
        };

        private static readonly (string shape, float weight)[] FaceAngry =
        {
            ("AK_01_BrowDownLeft", 140f), ("AK_02_BrowDownRight", 140f), ("SR_04_Eye_Frown", 60f),
            ("AU_24_LipPressor", 90f), ("AU_09_NoseWrinkler", 50f),
        };

        /// <summary>Once a run, on day 3 (and only if nothing else big already happened this morning).</summary>
        protected IEnumerator BigManAtDoorIfDue()
        {
            if (World.HasFlag(BigManSeenFlag) || Cast == null || Cast.Body(BigManId) == null) yield break;
            yield return Scene(BigManAtDoor());
        }

        protected IEnumerator BigManAtDoor()
        {
            GameObject body = Cast.Body(BigManId);
            Door door = Door.Find(EntranceId);
            if (body == null || door == null) yield break;
            World.SetFlag(BigManSeenFlag);
            yield return WaitUntilPlayerInside();

            // Already there: on the porch, square to the glass, smiling, watching.
            door.SetOpenImmediate(false);
            Door.SetVisitorWaiting(true);
            Cast.Show(BigManId, "door");
            var brain = body.GetComponent<ResidentBrain>();
            if (brain != null) { brain.Scripted = true; brain.KeepEntranceShut = true; }
            body.transform.rotation = Quaternion.LookRotation(Flat(door.HandlePoint() - body.transform.position));
            SetFace(body, FaceSmile, 1f);
            GuestActing acting = body.GetComponent<GuestActing>() ?? body.AddComponent<GuestActing>();
            if (acting != null) acting.Perform("stare");
            var look = body.GetComponent<LookAtPlayer>();
            if (look != null) look.FixedStare = true;

            // The first sight of him, from the corridor: a small start, not a jumpscare.
            Transform head = HeadOf(body);
            yield return WaitUntilSightOf(head != null ? head : body.transform, 240f);
            if (Scares != null)
            {
                Scares.Cam.Shake(0.14f, 0.45f);
                Scares.Cam.Pulse(0.45f, 1.2f);
                Scares.Audio.Stinger(StingerKind.Mid, 0.55f);
            }
            yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, "Aman Tanrım...", "Bu koca adam da kim? Ne zamandır orada duruyor?");

            // To the glass. He never knocks; he does not need to.
            ActiveTask task = Game.Tasks != null ? Game.Tasks.StartTask("answer_door") : null;
            while (task != null && !task.IsFinished) yield return null;

            var first = new ChoiceResult();
            yield return Choose(first, "Camın ardındaki adam gülümsüyor.", "\"Kimsin?\"", "\"Ne istiyorsun?\"", "\"Yardıma mı ihtiyacın var?\"");
            yield return Wait(1.2f);
            yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, "[Cevap yok. Gülümsüyor. Gözünü bir an bile kırpmıyor.]");
            var second = new ChoiceResult();
            yield return Choose(second, "Hâlâ gülümsüyor.", "\"Neden susuyorsun?\"", "\"Konuşsana!\"", "\"Git buradan.\"");
            yield return Wait(1.6f);
            yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, "[Hiçbir şey. Sadece sana bakıyor.]");
            yield return Wait(1.8f);

            // The handle. The smile goes out of his face, then something else comes into it.
            yield return ForceTheDoor(body, door, acting);
            Door.SetVisitorWaiting(false);

            // And then he turns and runs for the trees, faster than a man that size should.
            Director.StartCoroutine(RunForTheTrees(body, brain, door));
            yield return Wait(3.5f);
            yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, "Gitti.", "Kapıyı açmaya çalıştı. Gülümseyerek başladı...");
        }

        private IEnumerator ForceTheDoor(GameObject body, Door door, GuestActing acting)
        {
            Vector3 handle = door.OutsidePoint(door.HandlePoint(), 0.08f);
            handle.y = door.HandlePoint().y;
            // Half a step in, so the arm reaches the handle; the belly stays clear of the door
            // (the hand is held 8 cm outside the leaf, so nothing of him comes through).
            var agent = body.GetComponent<NavMeshAgent>();
            if (agent != null) agent.enabled = false;
            // A step in and a lean towards the handle (pivoting on the feet), then checked against
            // the door: whatever of him would come through is pushed back out.
            Vector3 stand = body.transform.position;
            Quaternion upright = body.transform.rotation;
            // Square in front of the handle: the right shoulder lined up with it, sideways.
            Vector3 outward = door.OutsidePoint(stand, 1f) - door.OutsidePoint(stand, 0f);
            Transform shoulder = body.GetComponent<Animator>() != null ? body.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.RightUpperArm) : null;
            Vector3 sideways = shoulder != null ? Vector3.ProjectOnPlane(handle - shoulder.position, outward) : Vector3.zero;
            sideways.y = 0f;
            Vector3 close = door.OutsidePoint(stand + sideways * 0.9f, ReachStand);
            close.y = stand.y;
            Quaternion leaning = upright * Quaternion.Euler(LeanToHandle, 0f, 0f);
            if (acting != null) acting.GrabHandle(handle, door);
            for (float t = 0f; t < 0.45f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 0.45f);
                body.transform.SetPositionAndRotation(Vector3.Lerp(stand, close, k), Quaternion.Slerp(upright, leaning, k));
                yield return null;
            }
            body.transform.SetPositionAndRotation(close, leaning);
            KeepOutside(body, door);
            Director.StartCoroutine(FaceShift(body, 1.1f, 1.4f));
            if (Scares != null)
            {
                Director.StartCoroutine(Scares.Hit(0.55f));
                Transform head = HeadOf(body);
                // A second on his face as it starts, then the player may look away (or not).
            }

            float duration = Random.Range(7f, 8f);
            Debug.Log("[Yanki] Big man forces the entrance for " + duration.ToString("F1") + " s");
            float nextRattle = 0f, nextBang = 1.2f, checkInside = 0.4f;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                // Harder as it goes on: the door knocks back and forth in its frame.
                float force = Mathf.Lerp(0.6f, 1.4f, t / duration);
                // Yanks: the whole weight thrown back on the handle, again and again, faster and
                // harder as it goes; between them the body comes forward to the door.
                float yankRate = Mathf.Lerp(4.2f, 6.4f, t / duration);
                float yank = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * yankRate)), 2.5f) * Mathf.Clamp01(force);
                float slam = Mathf.Max(0f, 1f - Mathf.Abs(nextBang - 0.12f) / 0.12f) * (nextBang < 0.24f ? 1f : 0f);
                float offset = yank * 0.09f - slam * 0.06f;
                body.transform.position = close + outward.normalized * offset;
                if (acting != null) acting.Strain = yank - slam;
                door.Jiggle = (yank * 2.4f - 0.4f + Mathf.Sin(t * 19f) * 0.35f) * force;
                if (acting != null) acting.MoveHandle(handle + outward.normalized * yank * 0.012f + Vector3.up * Mathf.Sin(t * 19f) * 0.008f);
                checkInside -= Time.deltaTime;
                if (checkInside <= 0f)
                {
                    KeepOutside(body, door);
                    close = body.transform.position - outward.normalized * offset;
                    checkInside = 0.4f;
                }
                nextRattle -= Time.deltaTime;
                if (nextRattle <= 0f)
                {
                    door.PlayLockedRattle(Mathf.Clamp01(0.7f + force * 0.25f));
                    nextRattle = Random.Range(0.22f, 0.45f) / force;
                }
                nextBang -= Time.deltaTime;
                if (nextBang <= 0f)
                {
                    // A shoulder against the door.
                    door.PlayKnock(1f);
                    door.Jiggle += 2.2f;
                    if (Scares != null) Scares.Cam.Shake(0.12f * force, 0.25f);
                    nextBang = Random.Range(1.3f, 2.2f);
                }
                yield return null;
            }
            door.Jiggle = 0f;
            if (acting != null) acting.EndPerform();
            body.transform.rotation = upright;
            if (agent != null && NavMesh.SamplePosition(body.transform.position, out NavMeshHit hit, 1f, NavMesh.AllAreas))
            {
                agent.enabled = true;
                agent.Warp(hit.position);
            }
        }

        private IEnumerator RunForTheTrees(GameObject body, ResidentBrain brain, Door door)
        {
            Vector3 from = body.transform.position;
            Vector3 away = Flat(from - door.FramePosition);
            Vector3 goal = from + away * 40f;
            float best = -1f;
            // The farthest reachable point among the trees, out to ~120 m, roughly away from the door.
            foreach (float radius in new[] { 120f, 90f, 60f, 40f })
            {
                for (int i = -4; i <= 4; i++)
                {
                    Vector3 p = from + Quaternion.Euler(0f, i * 15f, 0f) * away * radius;
                    if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 8f, NavMesh.AllAreas)) continue;
                    var path = new NavMeshPath();
                    if (!NavMesh.CalculatePath(from, hit.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                    float d = Vector3.Distance(from, hit.position) - Mathf.Abs(i) * 2f;
                    if (d > best) { best = d; goal = hit.position; }
                }
                if (best > radius * 0.6f) break;
            }

            // A sudden turn on the spot, then away.
            Quaternion turned = Quaternion.LookRotation(Flat(goal - from));
            Quaternion start = body.transform.rotation;
            for (float t = 0f; t < 0.3f; t += Time.deltaTime)
            {
                body.transform.rotation = Quaternion.Slerp(start, turned, t / 0.3f);
                yield return null;
            }
            if (Scares != null) Scares.SoundAt(ScareSound.HeavyStep, from, 0.9f, 30f);
            if (brain != null)
            {
                var running = brain.Go(goal, 5.6f, 1f, 30f, () => Vector3.Distance(body.transform.position, from) > 120f);
                while (running.MoveNext()) yield return running.Current;
            }
            // Gone among the trees: out of sight, or far enough that the snow takes him.
            for (float t = 0f; t < 10f; t += Time.deltaTime)
            {
                if (Scares == null || !Scares.IsSeen(body.transform.position + Vector3.up * 1.5f)) break;
                yield return null;
            }
            SetFace(body, FaceSmile, 1f);
            Cast.Hide(BigManId);
            if (brain != null) brain.Scripted = false;
        }

        // How he stands while he works at the handle: close enough for the arm to reach it, with a
        // small lean from the waist. A deeper lean put his head and chest through the door, and
        // being pushed back off it left the hand hanging in the air short of the handle.
        private const float LeanToHandle = 5f;
        private const float ReachStand = 0.52f;

        /// <summary>
        /// Pushes the body straight back out from the door until no part of the skinned mesh is on
        /// the inside of the door plane (the gripping hand is held outside by its own goal).
        /// </summary>
        private static void KeepOutside(GameObject body, Door door)
        {
            // The gripping hand is on the handle (which stands out from the leaf): its own goal
            // keeps it outside, so the hand and wrist are not counted here.
            var animator = body.GetComponent<Animator>();
            Transform grip = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.RightHand) : null;
            float deepest = float.NegativeInfinity;
            var baked = new Mesh();
            foreach (SkinnedMeshRenderer smr in body.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!smr.enabled || smr.sharedMesh == null) continue;
                smr.BakeMesh(baked, true);
                Vector3[] vertices = baked.vertices;
                Matrix4x4 toWorld = smr.transform.localToWorldMatrix;
                for (int i = 0; i < vertices.Length; i += 3)
                {
                    Vector3 p = toWorld.MultiplyPoint3x4(vertices[i]);
                    if (grip != null && (p - grip.position).sqrMagnitude < 0.22f * 0.22f) continue;
                    deepest = Mathf.Max(deepest, door.SideOf(p));
                }
            }
            Object.Destroy(baked);
            // Keep 2 cm of air between him and the door, but never back off so far that the arm
            // cannot reach the handle.
            float push = deepest + 0.02f;
            float standing = -door.SideOf(body.transform.position);
            if (push > 0f) body.transform.position = door.OutsidePoint(body.transform.position, Mathf.Min(standing + push, 0.62f));
        }

        /// <summary>Waits until the player, out of the radio room, has him in view (through the glass counts).</summary>
        private IEnumerator WaitUntilSightOf(Transform point, float giveUp)
        {
            Door radio = Door.Find("radio");
            for (float t = 0f; t < giveUp; t += Time.deltaTime)
            {
                if (Game.Player != null && Scares != null)
                {
                    Vector3 feet = Game.Player.transform.position;
                    bool outOfRoom = radio == null || radio.SideOf(feet) < -0.3f || Mathf.Abs(feet.y - radio.FramePosition.y) > 1.8f;
                    bool near = Vector3.Distance(feet, point.position) < 16f;
                    if (outOfRoom && near && Scares.InView(point.position, false)) yield break;
                }
                yield return null;
            }
        }

        private static Transform HeadOf(GameObject body)
        {
            var animator = body.GetComponent<Animator>();
            return animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
        }

        /// <summary>Smile → blank (over <paramref name="blank"/> s) → anger (over <paramref name="angry"/> s).</summary>
        private static IEnumerator FaceShift(GameObject body, float blank, float angry)
        {
            for (float t = 0f; t < blank; t += Time.deltaTime)
            {
                SetFace(body, FaceSmile, 1f - Mathf.SmoothStep(0f, 1f, t / blank));
                yield return null;
            }
            SetFace(body, FaceSmile, 0f);
            yield return new WaitForSeconds(0.5f);
            for (float t = 0f; t < angry; t += Time.deltaTime)
            {
                SetFace(body, FaceAngry, Mathf.SmoothStep(0f, 1f, t / angry));
                yield return null;
            }
            SetFace(body, FaceAngry, 1f);
        }

        private static void SetFace(GameObject body, (string shape, float weight)[] face, float amount)
        {
            if (body == null) return;
            foreach (SkinnedMeshRenderer smr in body.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                Mesh mesh = smr.sharedMesh;
                if (mesh == null || mesh.blendShapeCount == 0) continue;
                foreach ((string shape, float weight) in face)
                {
                    int index = mesh.GetBlendShapeIndex("blendShape1." + shape);
                    if (index >= 0) smr.SetBlendShapeWeight(index, weight * amount);
                }
            }
        }

        // ------------------------------------------------------------------ guests who saw him too

        private static readonly string[] BigManSeenLines =
        {
            "Yolda... ağaçların arasında biri vardı. Kocaman bir adam. Kar dizine kadardı, kıpırdamıyordu. Bana gülümsedi. Ben de hızlandım.",
            "Buraya çıkarken patikanın kenarında iri biri duruyordu. Üşümüyormuş gibi. El salladım, karşılık vermedi. Sadece gülümsedi.",
            "Söylemedim çünkü deli sanırsın diye. Gece pencereden baktım, aşağıda, ağaçların dibinde koca bir adam vardı. Kuleye bakıyordu. Gülümsüyordu.",
            "Ormanda bir iz gördüm. Çizme izi ama... çok büyük. Çok derin. Adımları arası benimkinin iki katı."
        };

        /// <summary>
        /// After the big man has been, at most twice a run and never twice from the same guest: an
        /// answer to "what did you see" or "anything you kept from me" turns to him. At least one
        /// guest tells it, if the player keeps asking.
        /// </summary>
        protected IEnumerator MaybeMentionBigMan(string id, int questionIndex)
        {
            if (!World.HasFlag(BigManSeenFlag) || id == BigManId) yield break;
            if (questionIndex != 2 && questionIndex != 3) yield break;
            int told = World.HasFlag("bigman.told:2") ? 2 : World.HasFlag("bigman.told:1") ? 1 : 0;
            if (told >= 2 || World.HasFlag("bigman.toldBy:" + id)) yield break;
            // The first one is likely (and certain from day 6 on); the second, rarer.
            float chance = told == 0 ? (World.day >= 6 ? 1f : 0.55f) : 0.3f;
            if (Random.value > chance) yield break;
            World.SetFlag("bigman.told:" + (told + 1));
            World.SetFlag("bigman.toldBy:" + id);
            var unused = new List<string>();
            foreach (string line in BigManSeenLines) if (!World.HasFlag("bigman.line:" + line.GetHashCode())) unused.Add(line);
            if (unused.Count == 0) yield break;
            string pick = unused[Random.Range(0, unused.Count)];
            World.SetFlag("bigman.line:" + pick.GetHashCode());
            yield return Lines(id, DialogueMode.Face, pick);
        }
    }
}
