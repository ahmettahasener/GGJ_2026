using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Yanki.Atmosphere;
using Yanki.Core;
using Yanki.Player;
using Yanki.World;

namespace Yanki.Scenario.Scares
{
    /// <summary>
    /// Stages the scares so the player actually sees them. A scare waits until the player looks
    /// at it (angle and line of sight); until then it lures: a sound from that direction, then the
    /// inner voice, then a gentle pull of the view. When seen it hits (stinger, heartbeat, FOV
    /// punch, vignette) and plays out, and only then does the inner voice comment.
    /// Not a manager: day scripts call its sequences, it owns the figure and the scare sounds.
    /// </summary>
    public class ScareDirector : MonoBehaviour
    {
        [Serializable]
        private class Anchor
        {
            public string name;
            public Transform point;
        }

        [SerializeField] private ShadowFigure figure;
        [SerializeField] private ScareAudio scareAudio;
        [SerializeField] private List<Anchor> anchors = new List<Anchor>();
        [SerializeField] private float seenAngle = 26f;
        [SerializeField] private float hintAfter = 6f;
        // Kept referenced here so the build includes it (ScreenBlood is made at runtime).
        [SerializeField] private Shader screenBloodShader;

        private Volume punchVolume;
        private Vignette punchVignette;
        private ChromaticAberration punchAberration;
        private List<Light> interiorLights;
        private ScareCamera scareCamera;

        public static ScareDirector Instance { get; private set; }

        public ShadowFigure Figure => figure;
        public ScareAudio Audio => scareAudio;

        /// <summary>Shake and the dread post-process layer.</summary>
        public ScareCamera Cam => scareCamera;

        // Lock key for holding the player in place (separate from the look lock of LockOn).
        private readonly object holdStill = new object();

        private void Awake()
        {
            Instance = this;
            if (screenBloodShader != null) ScreenBlood.ShaderAsset = screenBloodShader;
            BuildPunchVolume();
            scareCamera = new ScareCamera(transform);
        }

        private void Start()
        {
            // Every placed sound in the tower now fades with distance and through walls and floors.
            AudioOcclusion.ApplyToScene();
        }

        private void LateUpdate()
        {
            scareCamera?.Tick(Time.deltaTime);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public bool TryAnchor(string anchorName, out Transform point)
        {
            Anchor anchor = anchors.Find(a => a.name == anchorName);
            point = anchor != null ? anchor.point : null;
            return point != null;
        }

        // ------------------------------------------------------------------ seeing

        /// <summary>True if the point is near the centre of view and nothing solid is in between.</summary>
        public bool IsSeen(Vector3 point, bool needClearLine = true)
        {
            Camera cam = Camera.main;
            if (cam == null) return false;
            Vector3 to = point - cam.transform.position;
            float limit = Mathf.Min(seenAngle, cam.fieldOfView * 0.45f);
            if (Vector3.Angle(cam.transform.forward, to) > limit) return false;
            return !needClearLine || !Blocked(cam.transform.position, point);
        }

        /// <summary>
        /// True if the point is anywhere on screen (with a margin) and not behind a wall: the test
        /// for moving or hiding someone. IsSeen is "looked at"; this is "could be noticed at all".
        /// </summary>
        public bool InView(Vector3 point, bool needClearLine = true, float margin = 0.08f)
        {
            Camera cam = Camera.main;
            if (cam == null) return false;
            Vector3 v = cam.WorldToViewportPoint(point);
            if (v.z <= 0.05f) return false;
            if (v.x < -margin || v.x > 1f + margin || v.y < -margin || v.y > 1f + margin) return false;
            return !needClearLine || !Blocked(cam.transform.position, point);
        }

        /// <summary>
        /// Whether any part of a person (head, chest, hips, feet) could be noticed on screen. A
        /// seated body half hidden by an armchair still counts as seen.
        /// </summary>
        public bool BodyInView(GameObject body)
        {
            if (body == null || !body.activeInHierarchy) return false;
            Camera cam = Camera.main;
            if (cam == null) return false;
            Vector3 feet = body.transform.position;
            // Far beyond the fog nobody can make anyone out.
            if (Vector3.Distance(cam.transform.position, feet) > 70f) return false;
            var animator = body.GetComponent<Animator>();
            if (animator != null && animator.isHuman)
            {
                HumanBodyBones[] bones = { HumanBodyBones.Head, HumanBodyBones.Chest, HumanBodyBones.Hips, HumanBodyBones.LeftFoot, HumanBodyBones.RightHand };
                foreach (HumanBodyBones b in bones)
                {
                    Transform t = animator.GetBoneTransform(b);
                    if (t != null && InView(t.position)) return true;
                }
                return false;
            }
            return InView(feet + Vector3.up * 1.6f) || InView(feet + Vector3.up * 0.9f) || InView(feet + Vector3.up * 0.2f);
        }

        private static int npcLayer = -2;
        private static int NpcLayer => npcLayer != -2 ? npcLayer : (npcLayer = LayerMask.NameToLayer("NPC"));

        private bool Blocked(Vector3 from, Vector3 to)
        {
            Vector3 dir = to - from;
            float distance = dir.magnitude;
            foreach (RaycastHit hit in Physics.RaycastAll(from, dir / distance, distance - 0.3f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (figure != null && hit.transform.IsChildOf(figure.transform)) continue;
                if (Game.Player != null && hit.transform.IsChildOf(Game.Player.transform)) continue;
                // People do not hide what is behind them for this check (and never hide themselves).
                if (hit.collider.gameObject.layer == NpcLayer) continue;
                // Window glass is see-through.
                if (hit.collider.name.Contains("Glass") || hit.collider.name.Contains("Pane")) continue;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Waits until the player looks at the point. Lures meanwhile: the sound repeats from there,
        /// and the inner voice points it out; the view itself is never turned. Result false only if
        /// it gave up (the player could not be turned, e.g. in a locked cut-scene).
        /// </summary>
        public IEnumerator WaitUntilSeen(Vector3 point, ScareSound? lure, string hintKey, Ref<bool> seen, float giveUp = 30f,
                                         bool needClearLine = true)
        {
            seen.Value = false;
            float nextLure = 0f;
            bool hinted = false;
            for (float t = 0f; t < giveUp; t += Time.deltaTime)
            {
                if (IsSeen(point, needClearLine))
                {
                    seen.Value = true;
                    yield break;
                }

                if (lure.HasValue && t >= nextLure && scareAudio != null)
                {
                    scareAudio.PlayAt(lure.Value, point, 1f);
                    nextLure = t + 7f;
                }
                if (!hinted && t >= hintAfter)
                {
                    hinted = true;
                    if (scareAudio != null) scareAudio.Heart = 0.35f;
                    if (!string.IsNullOrEmpty(hintKey) && Game.Dialogue != null) StartCoroutine(Game.Dialogue.Think(hintKey));
                }
                // The view is never dragged round: the sound and the inner voice have to do it.
                yield return null;
            }
        }

        /// <summary>Draws the view round to a point (a flinch toward a sound).</summary>
        public IEnumerator TurnViewTo(Vector3 point, float seconds)
        {
            var player = Game.Player;
            Camera cam = Camera.main;
            if (player == null || cam == null || player.IsLookLocked || BinocularView.Active) yield break;
            player.AddLock(this, PlayerLock.Look);
            Vector3 flat = point - player.transform.position;
            flat.y = 0f;
            Quaternion startYaw = player.transform.rotation;
            Quaternion endYaw = Quaternion.LookRotation(flat.sqrMagnitude > 0.01f ? flat.normalized : player.transform.forward);
            float startPitch = player.Pitch;
            Vector3 toPoint = point - cam.transform.position;
            float endPitch = -Mathf.Atan2(toPoint.y, new Vector2(toPoint.x, toPoint.z).magnitude) * Mathf.Rad2Deg;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / seconds);
                player.transform.rotation = Quaternion.Slerp(startYaw, endYaw, k);
                player.SetPitch(Mathf.Lerp(startPitch, endPitch, k));
                yield return null;
            }
            player.RemoveLock(this);
        }

        // ------------------------------------------------------------------ the hit

        /// <summary>Stinger, heartbeat, a short FOV punch and a dark, smeared edge that fades.</summary>
        public IEnumerator Hit(float strength = 1f)
        {
            if (scareAudio != null)
            {
                scareAudio.Stinger(0.75f + strength * 0.25f);
                scareAudio.Heart = Mathf.Clamp01(0.6f + strength * 0.4f);
            }
            scareCamera?.Shake(0.45f + strength * 0.4f, 0.9f + strength * 0.5f);
            Camera cam = Camera.main;
            float baseFov = cam != null ? cam.fieldOfView : 60f;
            for (float t = 0f; t < 1.6f; t += Time.deltaTime)
            {
                float k = t < 0.12f ? t / 0.12f : 1f - (t - 0.12f) / 1.48f;
                if (cam != null && !BinocularView.Active) cam.fieldOfView = baseFov - 7f * strength * k;
                if (punchVolume != null) punchVolume.weight = k * strength;
                yield return null;
            }
            if (cam != null && !BinocularView.Active) cam.fieldOfView = baseFov;
            if (punchVolume != null) punchVolume.weight = 0f;
            StartCoroutine(CalmHeart(9f));
        }

        /// <summary>
        /// Pulls the view onto a point and holds it there (the player cannot look away), with a
        /// slow narrowing of the field of view while it holds. Ends by giving the view back.
        /// </summary>
        public IEnumerator LockOn(Func<Vector3> point, float turnSeconds, float holdSeconds, float zoom = 8f)
        {
            var player = Game.Player;
            Camera cam = Camera.main;
            if (player == null || cam == null || point == null) yield break;
            bool locked = !player.IsLookLocked;
            if (locked) player.AddLock(this, PlayerLock.Look);
            float baseFov = cam.fieldOfView;
            Quaternion startYaw = player.transform.rotation;
            float startPitch = player.Pitch;
            float total = turnSeconds + holdSeconds;
            for (float t = 0f; t < total; t += Time.deltaTime)
            {
                Vector3 target = point();
                Vector3 flat = target - player.transform.position;
                flat.y = 0f;
                Quaternion yaw = Quaternion.LookRotation(flat.sqrMagnitude > 0.01f ? flat.normalized : player.transform.forward);
                Vector3 to = target - cam.transform.position;
                float pitch = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / Mathf.Max(0.05f, turnSeconds)));
                player.transform.rotation = Quaternion.Slerp(startYaw, yaw, k);
                player.SetPitch(Mathf.LerpAngle(startPitch, pitch, k));
                if (!BinocularView.Active) cam.fieldOfView = baseFov - zoom * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - turnSeconds * 0.5f) / Mathf.Max(0.1f, total)));
                yield return null;
            }
            for (float t = 0f; t < 0.5f; t += Time.deltaTime)
            {
                if (!BinocularView.Active) cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, baseFov, t / 0.5f);
                yield return null;
            }
            if (!BinocularView.Active) cam.fieldOfView = baseFov;
            if (locked) player.RemoveLock(this);
        }

        public IEnumerator LockOn(Vector3 point, float turnSeconds, float holdSeconds, float zoom = 8f)
            => LockOn(() => point, turnSeconds, holdSeconds, zoom);

        // How hard a scare takes the view (camera policy):
        //   LockOn  - held for the whole moment: only deaths (the player killed) and finding a body.
        //   Glimpse - about one second, then the view is the player's again: the Echo or the
        //             technician at a window, the Echo in the trees (watching, peeking, running,
        //             through the binoculars), the technician behind the woodpile, the big man.
        //   none    - residents jumping out, and everything the player does not need to see.

        /// <summary>Turns the view onto the point and holds it for about a second, then lets go.</summary>
        public IEnumerator Glimpse(Func<Vector3> point, float zoom = 6f) => LockOn(point, 0.3f, 0.7f, zoom);

        public IEnumerator Glimpse(Vector3 point, float zoom = 6f) => Glimpse(() => point, zoom);

        private IEnumerator CalmHeart(float seconds)
        {
            yield return new WaitForSeconds(seconds);
            if (scareAudio != null) scareAudio.Heart = 0f;
        }

        private void BuildPunchVolume()
        {
            var go = new GameObject("ScarePunchVolume");
            go.transform.SetParent(transform, false);
            punchVolume = go.AddComponent<Volume>();
            punchVolume.isGlobal = true;
            punchVolume.priority = 50f;
            punchVolume.weight = 0f;
            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            punchVignette = profile.Add<Vignette>(true);
            punchVignette.intensity.Override(0.62f);
            punchVignette.smoothness.Override(0.8f);
            punchAberration = profile.Add<ChromaticAberration>(true);
            punchAberration.intensity.Override(1f);
            FilmGrain grain = profile.Add<FilmGrain>(true);
            grain.type.Override(FilmGrainLookup.Thin2);
            grain.intensity.Override(1f);
            profile.Add<LensDistortion>(true).intensity.Override(-0.32f);
            ColorAdjustments flash = profile.Add<ColorAdjustments>(true);
            flash.postExposure.Override(-0.6f);
            flash.saturation.Override(-35f);
            punchVolume.sharedProfile = profile;
        }

        // ------------------------------------------------------------------ sequences

        /// <summary>
        /// The watcher between the trees: a figure in the forest at some distance, off to the side,
        /// lured into view by a sound. Seen: it runs behind a tree and is gone, or backs away.
        /// </summary>
        public IEnumerator TreeFigure(float distance, bool runs, string hintKey, string afterKey)
        {
            if (figure == null || Game.Player == null) yield break;
            // Close enough to read as a person through the snow, not a smudge.
            distance = Mathf.Min(distance, 20f);
            Vector3 spot;
            if (!FindForestSpot(distance, out spot)) yield break;

            Vector3 player = Game.Player.transform.position;
            figure.Place(spot, player - spot);
            var seen = new Ref<bool>();
            yield return WaitUntilSeen(spot + Vector3.up * 1.4f, runs ? ScareSound.BranchSnap : ScareSound.Whisper, hintKey, seen);
            if (!seen.Value)
            {
                figure.Hide();
                yield break;
            }

            // A beat of it simply standing there, looking back.
            yield return new WaitForSeconds(runs ? 0.6f : 1.6f);
            StartCoroutine(Hit(runs ? 0.8f : 0.6f));
            if (runs)
            {
                // Off into the thickest trees nearby, flat out, and gone only once it is lost
                // among the trunks (never blinking out while still in plain view).
                Vector3 away = spot - player;
                away.y = 0f;
                away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;
                Vector3 bestDir = away;
                float bestGap = float.MaxValue;
                for (int i = -3; i <= 3; i++)
                {
                    Vector3 dir = Quaternion.Euler(0f, i * 22f, 0f) * away;
                    float gap = 0f;
                    for (int k = 1; k <= 3; k++)
                        gap += TreeTrunks.Nearest(spot + dir * (5f * k), 0f, out Vector3 trunk) ? Vector3.Distance(trunk, spot + dir * (5f * k)) : 10f;
                    if (gap < bestGap)
                    {
                        bestGap = gap;
                        bestDir = dir;
                    }
                }
                yield return figure.RetreatIntoTrees(spot - bestDir, 7.5f, () => IsSeen(figure.transform.position + Vector3.up * 1.4f), 120f);
            }
            else
            {
                figure.TiltHead(18f);
                yield return new WaitForSeconds(1.2f);
                figure.TiltHead(0f);
                // Off between the trees, quickly, and gone only once it is out of sight.
                yield return figure.RetreatIntoTrees(player, 2.6f, () => IsSeen(figure.transform.position + Vector3.up * 1.4f));
            }
            if (!string.IsNullOrEmpty(afterKey) && Game.Dialogue != null) yield return Game.Dialogue.Think(afterKey);
        }

        /// <summary>
        /// Out at the woodpile: a branch goes, then something moving through the undergrowth, off to
        /// the left at the edge of hearing. Nothing is there when the player turns to it. Then, just
        /// outside the edge of the view (further round, where they are not looking), it breaks
        /// cover and sprints across in front of them into the trees, and is gone once it is lost
        /// among the trunks. No lock, no words: a short stinger the moment it is seen. seen tells
        /// whether the player caught it.
        /// </summary>
        public IEnumerator RustleAndRunner(float distance, Ref<bool> seen)
        {
            if (seen != null) seen.Value = false;
            Camera cam = Camera.main;
            if (figure == null || Game.Player == null || cam == null) yield break;
            Vector3 player = Game.Player.transform.position;
            Vector3 fwd = Flat(cam.transform.forward);
            Vector3 left = -Flat(cam.transform.right);
            Vector3 toSound = (left * 0.85f + fwd * 0.35f).normalized;
            Vector3 sound = player + toSound * distance;
            for (int i = 0; i < 12 && new Vector2(sound.x, sound.z).magnitude < 24f; i++) sound += toSound * 2f;
            sound.y = GroundAt(sound, player.y);
            if (scareAudio != null)
            {
                scareAudio.PlayAt(ScareSound.BranchSnap, sound, 1f);
                scareAudio.PlayAt(ScareSound.Footsteps, sound + toSound * 1.5f, 0.55f);
            }

            // Until the player turns that way (the sound comes again if they do not).
            bool looking = false;
            float again = 8f;
            for (float t = 0f; t < 26f; t += Time.deltaTime)
            {
                Vector3 to = Flat(sound - cam.transform.position);
                if (Vector3.Angle(Flat(cam.transform.forward), to) < 28f)
                {
                    looking = true;
                    break;
                }
                if (t >= again && scareAudio != null)
                {
                    again += 8f;
                    scareAudio.PlayAt(ScareSound.BranchSnap, sound + UnityEngine.Random.insideUnitSphere * 2f, 0.8f);
                }
                yield return null;
            }
            if (!looking) yield break;
            // A moment of nothing there.
            yield return new WaitForSeconds(UnityEngine.Random.Range(0.6f, 1.1f));

            Vector3 eye = cam.transform.position;
            Vector3 look = Flat(cam.transform.forward);
            float halfWidth = Mathf.Atan(Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * cam.aspect) * Mathf.Rad2Deg;
            // Just past the edge of the view: the left first (where the sound was), else the right.
            Vector3 start = Vector3.zero;
            float side = -1f;
            bool found = false;
            foreach (float trySide in new[] { -1f, 1f })
            {
                foreach (float range in new[] { 16f, 20f, 13f, 24f })
                {
                    for (float extra = 10f; extra < 40f && !found; extra += 6f)
                    {
                        Vector3 dir = Quaternion.Euler(0f, trySide * (halfWidth + extra), 0f) * look;
                        Vector3 p = new Vector3(eye.x, 0f, eye.z) + dir * range;
                        p.y = GroundAt(p, player.y);
                        if (new Vector2(p.x, p.z).magnitude < 23f) continue;
                        if (InView(p + Vector3.up * 1.4f, false, -0.05f)) continue;
                        start = p;
                        side = trySide;
                        found = true;
                    }
                    if (found) break;
                }
                if (found) break;
            }
            if (!found) yield break;
            // Across the view to the far side, and on into the trees there.
            Vector3 across = Quaternion.Euler(0f, -side * 10f, 0f) * look;
            Vector3 mid = new Vector3(eye.x, 0f, eye.z) + across * 22f;
            Vector3 run = Flat(mid - start).normalized;
            figure.Place(start, run);
            bool stung = false;
            Coroutine dash = StartCoroutine(figure.RetreatIntoTrees(start - run, 7.6f, () => IsSeen(figure.transform.position + Vector3.up * 1.4f, false), 60f));
            while (figure.IsShown)
            {
                if (!stung && IsSeen(figure.transform.position + Vector3.up * 1.4f, false))
                {
                    stung = true;
                    if (seen != null) seen.Value = true;
                    if (scareAudio != null)
                    {
                        scareAudio.Stinger(StingerKind.Echo, 0.9f);
                        scareAudio.Heart = 0.75f;
                    }
                    scareCamera?.Shake(0.35f, 0.5f);
                    scareCamera.Dread = 0.4f;
                }
                yield return null;
            }
            if (stung)
            {
                scareCamera.Dread = 0f;
                StartCoroutine(CalmHeart(8f));
            }
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward;
        }

        private readonly List<Vector3> coneTrunks = new List<Vector3>();
        private readonly List<float> coneRadii = new List<float>();

        /// <summary>
        /// Outdoors, looking out over the open ground: the Echo watches from behind one of the trees
        /// in the direction the player is looking, half its body out from the trunk. Seen, it holds
        /// the look for a second, then slips back behind the trunk and is gone. placed is false (and
        /// nothing happens) when no tree fits the view yet; call again later.
        /// </summary>
        public IEnumerator TreePeek(string afterKey, Ref<bool> placed)
        {
            placed.Value = false;
            Camera cam = Camera.main;
            if (figure == null || Game.Player == null || cam == null) yield break;
            Vector3 eye = cam.transform.position;
            Vector3 look = cam.transform.forward;
            // A trunk at the edge of the view, not dead centre (it is there before it is noticed),
            // close enough to make out a shape through the snow.
            TreeTrunks.InCone(eye, look, 13f, 30f, 8f, 24f, coneTrunks, coneRadii);
            int pick = -1;
            float bestScore = float.MaxValue;
            Vector3 peek = Vector3.zero, behind = Vector3.zero, toEye = Vector3.zero;
            for (int i = 0; i < coneTrunks.Count; i++)
            {
                Vector3 trunk = coneTrunks[i];
                trunk.y = GroundAt(trunk, trunk.y);
                Vector3 back = eye - trunk;
                back.y = 0f;
                float distance = back.magnitude;
                back /= distance;
                // Lean out on the side towards the centre of the view.
                Vector3 side = Vector3.Cross(Vector3.up, back);
                Vector3 flatLook = new Vector3(look.x, 0f, look.z).normalized;
                if (Vector3.Dot(eye + flatLook * distance - trunk, side) < 0f) side = -side;
                float r = coneRadii[i];
                Vector3 hiddenAt = trunk - back * (r + 0.5f);
                Vector3 peekAt = hiddenAt + side * (r + 0.32f);
                peekAt.y = GroundAt(peekAt, trunk.y);
                Vector3 head = peekAt + Vector3.up * 1.7f;
                if (Blocked(eye, head) || Blocked(eye, peekAt + Vector3.up * 0.9f)) continue;
                // Out in the trees, past the yard fence; nearest the middle distance.
                if (new Vector2(trunk.x, trunk.z).magnitude < 22f) continue;
                float score = Mathf.Abs(distance - 20f);
                if (score < bestScore)
                {
                    bestScore = score;
                    pick = i;
                    peek = peekAt;
                    behind = hiddenAt;
                    toEye = back;
                }
            }
            if (pick < 0) yield break;
            placed.Value = true;

            figure.Place(peek, toEye);
            figure.TiltHead(10f);
            Vector3 headPoint = peek + Vector3.up * 1.6f;
            // Seen the moment the eyes find it; a branch snaps there if they do not.
            var seen = new Ref<bool>();
            float snapAt = 4f;
            for (float t = 0f; t < 16f; t += Time.deltaTime)
            {
                if (IsSeen(headPoint, false))
                {
                    seen.Value = true;
                    break;
                }
                if (t >= snapAt && scareAudio != null)
                {
                    scareAudio.PlayAt(ScareSound.BranchSnap, peek, 0.9f);
                    snapAt = float.MaxValue;
                }
                yield return null;
            }
            if (!seen.Value)
            {
                // Never looked at: it was never there.
                yield return SlideBehind(peek, behind, 0.6f);
                figure.Hide();
                yield break;
            }

            StartCoroutine(Hit(0.55f));
            if (scareAudio != null) scareAudio.Heart = 0.6f;
            yield return new WaitForSeconds(1f);
            yield return SlideBehind(peek, behind, 0.4f);
            figure.Hide();
            if (!string.IsNullOrEmpty(afterKey) && Game.Dialogue != null) yield return Game.Dialogue.Think(afterKey);
        }

        private IEnumerator SlideBehind(Vector3 from, Vector3 to, float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                Vector3 p = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / seconds));
                p.y = GroundAt(p, from.y);
                figure.transform.position = p;
                yield return null;
            }
        }

        /// <summary>
        /// A face at a window of the room the player is in, from the side they are not facing.
        /// A tap on the glass; seen: the head tilts slowly, then it drops out of sight.
        /// </summary>
        public IEnumerator WindowFace(string hintKey, string afterKey)
        {
            if (figure == null || Game.Player == null) yield break;
            // It waits for its moment: the first time the player is near a window without looking
            // at it, the face is put there. Not seen in time, it tries another window, and another.
            var seen = new Ref<bool>();
            Transform window = null;
            for (int attempt = 0; attempt < 4 && !seen.Value; attempt++)
            {
                window = null;
                for (float t = 0f; t < 120f && window == null; t += 0.25f)
                {
                    if (Game.Dialogue == null || !Game.Dialogue.IsBusy) window = BestWindow();
                    if (window == null) yield return new WaitForSeconds(0.25f);
                }
                if (window == null) yield break;
                figure.PlaceHeadAt(window.position, -window.forward);
                // Through glass: the angle is enough (window frames and panes would block a ray).
                yield return WaitUntilSeen(window.position, ScareSound.GlassTap, attempt == 0 ? hintKey : null, seen, 30f, false);
                if (!seen.Value) figure.Hide();
            }
            if (!seen.Value) yield break;

            StartCoroutine(Hit(1f));
            figure.TiltHead(-34f);
            yield return new WaitForSeconds(1.4f);
            yield return figure.Duck(1.3f, 0.35f);
            if (!string.IsNullOrEmpty(afterKey) && Game.Dialogue != null) yield return Game.Dialogue.Think(afterKey);
        }

        /// <summary>All the tower's lights off (true) or back on (false), with no flicker.</summary>
        public void LightsOut(bool off)
        {
            CollectLights();
            SetLights(!off);
        }

        /// <summary>The lights stutter with a buzz (power trouble) and settle again.</summary>
        public IEnumerator PowerStutter(float seconds = 1.4f)
        {
            CollectLights();
            if (scareAudio != null) scareAudio.PlayAt(ScareSound.LightsBuzz, Camera.main != null ? Camera.main.transform.position : transform.position, 0.7f);
            yield return Flicker(seconds);
            SetLights(true);
        }

        /// <summary>
        /// The lights die. They stutter back for a moment and something stands at the far end of the
        /// view; dark again; when the lights return it is gone.
        /// </summary>
        public IEnumerator BlackoutFigure(string afterKey)
        {
            if (figure == null || Game.Player == null) yield break;
            CollectLights();
            if (scareAudio != null) scareAudio.PlayAt(ScareSound.LightsBuzz, Camera.main != null ? Camera.main.transform.position : transform.position, 0.8f);
            yield return Flicker(0.8f);
            SetLights(false);
            yield return new WaitForSeconds(1.3f);

            // Somewhere inside the same rooms as the player (never out through a door or window),
            // under the lights, a few metres off; the player is held still and the view pulled onto
            // it, so it cannot be missed.
            var player = Game.Player;
            if (player != null) player.AddLock(holdStill, PlayerLock.Move);
            Vector3 spot;
            bool found = FindIndoorSpot(out spot);
            if (!found)
                foreach (float yaw in new[] { 0f, 40f, -40f, 90f, -90f, 180f })
                    if (FindFarPointInView(3.5f, 13f, out spot, yaw)) { found = true; break; }
            if (found)
            {
                Vector3 cam = Camera.main.transform.position;
                figure.Place(spot, cam - spot);
                Vector3 head = spot + Vector3.up * Mathf.Min(1.75f, figure.EyeHeight);
                SetLights(true);
                if (scareAudio != null) scareAudio.Stinger(StingerKind.Big, 1f);
                scareCamera.Pulse(0.8f, 4f, 150f);
                if (scareAudio != null) scareAudio.Heart = 1f;
                scareCamera.Dread = 0.75f;
                // It does not move at all. The lights stutter with it still standing there; then
                // dark, and it is gone.
                yield return new WaitForSeconds(2.6f);
                yield return Flicker(0.7f);
                SetLights(false);
                figure.Hide();
                yield return new WaitForSeconds(1.4f);
                scareCamera.Dread = 0.25f;
                StartCoroutine(CalmHeart(10f));
            }
            if (player != null) player.RemoveLock(holdStill);
            yield return Flicker(0.8f);
            SetLights(true);
            // Only a thought about it if it was really there.
            if (found && !string.IsNullOrEmpty(afterKey) && Game.Dialogue != null) yield return Game.Dialogue.Think(afterKey);
        }

        /// <summary>
        /// Waits for the moment the player steps out of a room into the corridor: through the
        /// door <paramref name="doorId"/>, from its inside to a step past the frame. If the player
        /// is not in that room, waits for them to go in and come out again; gives up (and returns)
        /// after <paramref name="giveUp"/> seconds if they are indoors by then.
        /// </summary>
        public IEnumerator WaitUntilStepOut(string doorId, float giveUp = 120f)
        {
            Door door = Door.Find(doorId);
            if (door == null || Game.Player == null) yield break;
            bool wasInside = false;
            for (float t = 0f; ; t += Time.deltaTime)
            {
                Vector3 feet = Game.Player.transform.position;
                float side = door.SideOf(feet);
                bool nearFrame = Mathf.Abs(feet.y - door.FramePosition.y) < 1.8f;
                if (nearFrame && side > 0.4f) wasInside = true;
                if (wasInside && nearFrame && side < -0.7f && door.IsOpen) yield break;
                if (t > giveUp && Yanki.Atmosphere.InteriorVolume.InsulationAt(feet + Vector3.up) > 0.5f) yield break;
                yield return null;
            }
        }

        /// <summary>
        /// Through the binoculars: a figure steps out near what the player is looking at, looks
        /// straight back into the lens, then sinks away.
        /// </summary>
        public IEnumerator BinocularFigure(Vector3 near, string afterKey)
        {
            if (figure == null) yield break;
            Camera cam = Camera.main;
            Vector3 from = cam != null ? cam.transform.position : near + Vector3.forward * 50f;
            Vector3 side = Vector3.Cross(Vector3.up, (near - from).normalized);
            Vector3 spot = near + side * 5f;
            spot.y = GroundAt(spot, near.y);
            figure.Place(spot, from - spot);
            float waited = 0f;
            while (waited < 60f && !(BinocularView.Active && IsSeen(spot + Vector3.up * 1.5f)))
            {
                waited += Time.deltaTime;
                yield return null;
            }
            if (waited >= 60f)
            {
                figure.Hide();
                yield break;
            }
            // It stands there and stares back into the lens, dead still (not a breath), for a long
            // moment...
            if (scareAudio != null) scareAudio.Stinger(StingerKind.Soft, 0.8f);
            if (scareAudio != null) scareAudio.Heart = 0.7f;
            scareCamera.Dread = 0.45f;
            yield return new WaitForSeconds(3.4f);
            // ...then it bolts: a shriek out in the trees, the score hits, the view jolts, and it
            // wheels round and runs flat out into the forest until it is lost among the trunks.
            SoundAt(ScareSound.CreatureScream, spot + Vector3.up * 1.6f, 1f, 140f);
            if (scareAudio != null)
            {
                scareAudio.Stinger(StingerKind.Big, 1f);
                scareAudio.Heart = 1f;
            }
            scareCamera.Shake(0.4f, 0.5f);
            scareCamera.Pulse(0.7f, 4f, 155f);
            scareCamera.Dread = 0.8f;
            var music = Yanki.Atmosphere.TensionMusic.Instance;
            if (music != null) StartCoroutine(PanicSwell(music, 0.6f, 5f));
            Vector3 eye = from;
            yield return figure.RetreatIntoTrees(eye, 7.5f, () => IsSeen(figure.HeadPosition), 70f);
            scareCamera.Dread = 0.2f;
            StartCoroutine(CalmHeart(10f));
            if (!string.IsNullOrEmpty(afterKey) && Game.Dialogue != null) yield return Game.Dialogue.Think(afterKey);
            scareCamera.Dread = 0f;
        }

        /// <summary>
        /// Looking at the deer through the lens: behind a tree inside the same frame, a black shape
        /// leans out and looks straight back. The moment it is on screen the corridor-shadow hit
        /// lands (the stinger, the pulse, the heart); a second and a half later it slides back
        /// behind the trunk. It pulls the eye out there, away from what is behind the player.
        /// </summary>
        public IEnumerator BinocularTreeShadow(Vector3 near, Ref<bool> shown, float giveUp = 120f)
        {
            if (shown != null) shown.Value = false;
            if (figure == null || Game.Player == null) yield break;
            // Waits until the lens is up and on the deer.
            float waited = 0f;
            while (waited < giveUp && !(BinocularView.Active && InView(near + Vector3.up * 0.5f, false, -0.1f)))
            {
                waited += Time.deltaTime;
                yield return null;
            }
            if (waited >= giveUp) yield break;
            yield return new WaitForSeconds(0.8f);
            if (!BinocularView.Active) yield break;

            Camera cam = Camera.main;
            Vector3 eye = cam.transform.position;
            // A trunk near the deer that is inside the frame right now.
            Vector3 trunk = Vector3.zero;
            bool found = false;
            for (int i = 0; i < 24 && !found; i++)
            {
                Vector3 guess = near + Quaternion.Euler(0f, i * 37f, 0f) * Vector3.forward * (4f + (i % 4) * 2.5f);
                if (!TreeTrunks.Nearest(guess, 0f, out Vector3 t)) continue;
                if ((t - near).sqrMagnitude > 18f * 18f) continue;
                t.y = GroundAt(t, near.y);
                if (!InView(t + Vector3.up * 1.5f, false, -0.12f)) continue;
                trunk = t;
                found = true;
            }
            if (!found) yield break;
            Vector3 toEye = eye - trunk;
            toEye.y = 0f;
            toEye.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, toEye);
            if (Vector3.Dot(side, near - trunk) > 0f) side = -side;   // leans out on the side away from the deer
            Vector3 hidden = trunk - toEye * 0.9f;
            Vector3 peek = trunk + side * 0.5f - toEye * 0.3f;
            figure.Place(hidden, toEye);
            figure.TiltHead(10f);
            // Out from behind the trunk, slowly, while the lens is on the deer.
            for (float t = 0f; t < 0.9f; t += Time.deltaTime)
            {
                figure.transform.position = Vector3.Lerp(hidden, peek, Mathf.SmoothStep(0f, 1f, t / 0.9f));
                yield return null;
            }
            figure.transform.position = peek;

            // On screen in the lens: the corridor hit.
            for (float t = 0f; t < 20f && !(BinocularView.Active && InView(peek + Vector3.up * 1.5f, false)); t += Time.deltaTime) yield return null;
            if (shown != null) shown.Value = true;
            if (scareAudio != null)
            {
                scareAudio.Stinger(StingerKind.Big, 1f);
                scareAudio.Heart = 1f;
            }
            scareCamera.Pulse(0.8f, 4f, 150f);
            scareCamera.Dread = 0.75f;
            yield return new WaitForSeconds(1.5f);
            for (float t = 0f; t < 0.45f; t += Time.deltaTime)
            {
                figure.transform.position = Vector3.Lerp(peek, hidden, t / 0.45f);
                yield return null;
            }
            figure.Hide();
            scareCamera.Dread = 0.3f;
            StartCoroutine(CalmHeart(8f));
        }

        /// <summary>
        /// The deer in the lens, and beside it the boulder. A second or two after the deer is in the
        /// frame, a head comes up over the top of the rock (the Echo, crouched behind it, rising
        /// slowly), looks into the lens for a moment, and goes back down. Nothing else: no lock, no
        /// words, a short stinger. Falls back to the tree version if the rock is missing.
        /// </summary>
        public IEnumerator BinocularRockPeek(Vector3 near, Ref<bool> shown, float giveUp = 120f)
        {
            if (shown != null) shown.Value = false;
            if (figure == null || Game.Player == null) yield break;
            GameObject rockGo = GameObject.Find("EchoRock");
            GameObject peekGo = GameObject.Find("EchoRockPeek");
            if (rockGo == null || peekGo == null)
            {
                yield return BinocularTreeShadow(near, shown, giveUp);
                yield break;
            }
            float waited = 0f;
            while (waited < giveUp && !(BinocularView.Active && InView(near + Vector3.up * 0.5f, false, -0.1f)))
            {
                waited += Time.deltaTime;
                yield return null;
            }
            if (waited >= giveUp) yield break;
            yield return new WaitForSeconds(UnityEngine.Random.Range(1.1f, 1.8f));
            if (!BinocularView.Active) yield break;

            // The edge of the rock as the lens sees it: its surface on the line from the peek point
            // towards the tower (the bounds top would be the far, higher back of the boulder).
            Transform peek = peekGo.transform;
            Vector3 eyeAt = Camera.main != null ? Camera.main.transform.position : peek.position + peek.forward;
            // Straight behind the middle of the rock as the lens sees it, so its whole width is in
            // front of the shoulders (at the peek point's depth behind it).
            Vector3 feet = peek.position;
            Renderer rockRenderer = rockGo.GetComponentInChildren<Renderer>();
            if (rockRenderer != null)
            {
                Vector3 centre = rockRenderer.bounds.center;
                Vector3 away = centre - eyeAt;
                away.y = 0f;
                if (away.sqrMagnitude > 0.01f)
                {
                    away.Normalize();
                    Vector3 offset = peek.position - centre;
                    offset.y = 0f;
                    float depth = Mathf.Max(0.6f, Vector3.Dot(offset, away));
                    // Along the rock, where it hides the shoulders best: the stone on both sides of
                    // the head as high as at the head itself (a rounded boulder drops off sideways).
                    Vector3 lateral = Vector3.Cross(Vector3.up, away);
                    Vector3 line = centre + away * depth;
                    float bestScore = float.MinValue;
                    feet = line;
                    for (float o = -1.2f; o <= 1.2f; o += 0.1f)
                    {
                        Vector3 at = line + lateral * o;
                        float mid = RockEdge(rockGo, at, eyeAt, false);
                        float left = RockEdge(rockGo, at - lateral * 0.28f, eyeAt, false);
                        float right = RockEdge(rockGo, at + lateral * 0.28f, eyeAt, false);
                        if (mid == float.MinValue || left == float.MinValue || right == float.MinValue) continue;
                        float score = Mathf.Min(left, right) - mid - Mathf.Abs(o) * 0.02f;
                        if (score > bestScore)
                        {
                            bestScore = score;
                            feet = at;
                        }
                    }
                    feet.y = peek.position.y;
                }
            }
            float rockEdge = RockEdge(rockGo, feet, eyeAt);
            // Only the head ever comes over it: from below the edge, up until the eyes just clear it.
            Vector3 facing = eyeAt - feet;
            facing.y = 0f;
            figure.Place(feet, facing.sqrMagnitude > 0.01f ? facing : peek.forward);
            figure.SetCrouch(false);
            float eyes = figure.EyeHeight;
            Vector3 hidden = new Vector3(feet.x, rockEdge - 0.4f - eyes, feet.z);
            Vector3 up = new Vector3(feet.x, rockEdge + 0.09f - eyes, feet.z);
            figure.transform.position = hidden;
            figure.TiltHead(6f);
            for (float t = 0f; t < 1.4f; t += Time.deltaTime)
            {
                figure.transform.position = Vector3.Lerp(hidden, up, Mathf.SmoothStep(0f, 1f, t / 1.4f));
                yield return null;
            }
            figure.transform.position = up;
            Vector3 head = up + Vector3.up * eyes;
            // Waits for the lens to find it, then half a second of it looking back.
            for (float t = 0f; t < 3f && !(BinocularView.Active && InView(head, false)); t += Time.deltaTime) yield return null;
            if (shown != null) shown.Value = true;
            if (scareAudio != null)
            {
                scareAudio.Stinger(StingerKind.Echo, 1f);
                scareAudio.Heart = 0.85f;
            }
            StartCoroutine(MusicSurge(0.7f, 6f));
            scareCamera.Pulse(0.7f, 3f, 120f);
            scareCamera.Dread = 0.6f;
            yield return new WaitForSeconds(0.5f);
            // Straight back down behind the rock, fast; gone once the head is below the edge.
            Vector3 from = figure.transform.position;
            for (float t = 0f; t < 0.22f; t += Time.deltaTime)
            {
                float k = t / 0.22f;
                figure.transform.position = Vector3.Lerp(from, hidden, k * k);
                yield return null;
            }
            figure.Hide();
            scareCamera.Dread = 0.25f;
            StartCoroutine(CalmHeart(7f));
        }

        /// <summary>The height of the rock's surface between the peek point and the eye (its silhouette edge from there).</summary>
        /// <summary>
        /// How high the rock hides, at the peek point, as seen from <paramref name="eye"/>: the line
        /// of sight over its top, carried on to the peek point. Seen from the tower (well above),
        /// that line drops behind the rock, so the hidden height there is lower than the rock.
        /// </summary>
        private static float RockEdge(GameObject rock, Vector3 peek, Vector3 eye, bool fallBack = true)
        {
            Collider[] colliders = rock.GetComponentsInChildren<Collider>();
            Vector3 toEye = eye - peek;
            toEye.y = 0f;
            float far = toEye.magnitude;
            toEye = far > 0.001f ? toEye / far : Vector3.forward;
            float top = float.MinValue;
            for (float d = 0f; d <= 3f; d += 0.1f)
            {
                float fromEye = far - d;
                if (fromEye < 0.5f) break;
                Vector3 from = peek + toEye * d + Vector3.up * 12f;
                foreach (Collider c in colliders)
                {
                    if (c == null || !c.Raycast(new Ray(from, Vector3.down), out RaycastHit hit, 30f)) continue;
                    // The sight line from the eye over this point of the rock, at the peek point.
                    top = Mathf.Max(top, eye.y + (hit.point.y - eye.y) * (far / fromEye));
                }
            }
            if (top > float.MinValue || !fallBack) return top;
            foreach (Renderer r in rock.GetComponentsInChildren<Renderer>()) top = Mathf.Max(top, r.bounds.max.y);
            return top;
        }

        /// <summary>The tension score jumps (strings) and falls away again over a few seconds.</summary>
        public IEnumerator MusicSurge(float peak, float seconds)
        {
            var music = Yanki.Atmosphere.TensionMusic.Instance;
            if (music == null) yield break;
            float before = music.Panic;
            if (before >= peak) yield break;
            float mine = peak;
            music.Panic = mine;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                yield return null;
                // Someone else (a chase) took the score over: leave it to them.
                if (!Mathf.Approximately(music.Panic, mine)) yield break;
                mine = Mathf.Lerp(peak, before, t / seconds);
                music.Panic = mine;
            }
            if (Mathf.Approximately(music.Panic, mine)) music.Panic = before;
        }

        /// <summary>
        /// Through the binoculars, in the trees: a dark, human-shaped someone half behind a trunk,
        /// looking straight into the lens. A second after the player finds it, it steps behind the
        /// tree and is gone. Waits while the player is not looking through the binoculars.
        /// </summary>
        public IEnumerator BinocularPeek(string afterKey, float giveUp = 120f)
        {
            if (figure == null || Game.Player == null) yield break;
            float waited = 0f;
            while (!BinocularView.Active && waited < giveUp)
            {
                waited += Time.deltaTime;
                yield return null;
            }
            if (!BinocularView.Active) yield break;

            Camera cam = Camera.main;
            Vector3 eye = cam.transform.position;
            Vector3 look = cam.transform.forward;
            look.y = 0f;
            look.Normalize();
            // A tree off to the side of where the lens points, 35-60 m out: it has to be searched for.
            Vector3 guess = eye + Quaternion.Euler(0f, UnityEngine.Random.Range(-25f, 25f), 0f) * look * UnityEngine.Random.Range(35f, 60f);
            if (!TreeTrunks.Nearest(guess, 0f, out Vector3 trunk)) yield break;
            trunk.y = GroundAt(trunk, trunk.y);
            Vector3 toEye = eye - trunk;
            toEye.y = 0f;
            toEye.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, toEye);
            // Half a body out from behind the trunk, facing the tower.
            Vector3 peek = trunk + side * 0.55f - toEye * 0.35f;
            figure.Place(peek, toEye);
            figure.TiltHead(12f);

            float seenFor = 0f;
            for (float t = 0f; t < 90f; t += Time.deltaTime)
            {
                bool looking = BinocularView.Active && IsSeen(peek + Vector3.up * 1.5f, false);
                seenFor = looking ? seenFor + Time.deltaTime : Mathf.Max(0f, seenFor - Time.deltaTime);
                if (seenFor >= 1f) break;
                if (!BinocularView.Active && t > 30f) break;
                yield return null;
            }
            if (seenFor < 1f)
            {
                figure.Hide();
                yield break;
            }

            StartCoroutine(Hit(0.7f));
            // Steps behind the tree.
            Vector3 behind = trunk - toEye * 0.9f;
            for (float t = 0f; t < 0.7f; t += Time.deltaTime)
            {
                figure.transform.position = Vector3.Lerp(peek, behind, t / 0.7f);
                yield return null;
            }
            figure.Hide();
            if (!string.IsNullOrEmpty(afterKey) && Game.Dialogue != null) yield return Game.Dialogue.Think(afterKey);
        }

        /// <summary>
        /// Slow, heavy steps crossing the floor overhead: a step every ~1.1 s with the boards
        /// giving under each, pausing once halfway (as if listening), then going on. Nobody is there.
        /// </summary>
        public IEnumerator FootstepsOverhead(Vector3 from, Vector3 to, int steps)
        {
            if (scareAudio != null) scareAudio.Heart = 0.35f;
            for (int i = 0; i < steps; i++)
            {
                Vector3 p = Vector3.Lerp(from, to, steps <= 1 ? 0f : i / (float)(steps - 1));
                SoundAt(ScareSound.HeavyStep, p, 1f, 30f);
                if (i % 2 == 0 || UnityEngine.Random.value < 0.4f) SoundAt(ScareSound.FloorCreak, p + Vector3.up * 0.1f, 0.85f, 30f);
                float gap = UnityEngine.Random.Range(0.95f, 1.3f);
                if (i == steps / 2) gap += 2.4f;   // it stops. Then it goes on.
                yield return new WaitForSeconds(gap);
            }
            StartCoroutine(CalmHeart(6f));
        }

        /// <summary>A door opening by itself and a sound behind it, then nobody there.</summary>
        public IEnumerator DoorOpensBySelf(string doorId, ScareSound sound, string hintKey)
        {
            Door door = Door.Find(doorId);
            if (door == null) yield break;
            Vector3 at = door.transform.position + Vector3.up * 1.2f;
            // Only when the player is close enough to hear it properly: same floor, a few rooms away
            // at most. A scare nobody hears is a line of text about nothing.
            yield return WaitUntilNear(at, 10f, 2.2f, 45f);
            if (scareAudio != null) scareAudio.PlayAt(sound, at, 1f, 30f);
            yield return new WaitForSeconds(1.1f);
            if (scareAudio != null) scareAudio.PlayAt(ScareSound.DoorCreak, at, 0.9f, 30f);
            door.OpenBySelf(2.4f);
            var seen = new Ref<bool>();
            yield return WaitUntilSeen(at, null, hintKey, seen, 22f, false);
            if (seen.Value) StartCoroutine(Hit(0.45f));
        }

        /// <summary>
        /// Something unseen shoves a piece of furniture: it skids, turns, then rocks on its legs and
        /// slowly settles, so it is still moving when the player looks in.
        /// </summary>
        public IEnumerator ShoveAndRock(string objectName, Vector3 shove, float turn, float seconds)
        {
            GameObject go = GameObject.Find(objectName);
            if (go == null) yield break;
            Transform t = go.transform;
            Vector3 start = t.position;
            Quaternion startRotation = t.rotation;
            // Shoved into the open part of the room, never into a wall: of a ring of directions,
            // the end point with the most space around it (the rocking needs room behind the back).
            shove = OpenShove(t, shove.magnitude, ref turn);
            Quaternion moved = Quaternion.Euler(0f, turn, 0f) * startRotation;
            for (float e = 0f; e < 0.45f; e += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, e / 0.45f);
                t.SetPositionAndRotation(start + shove * k, Quaternion.Slerp(startRotation, moved, k));
                yield return null;
            }
            t.SetPositionAndRotation(start + shove, moved);
            for (float e = 0f; e < seconds; e += Time.deltaTime)
            {
                // Pivots on the floor point (the group origin): a chair rocking on its back legs.
                float angle = 6f * Mathf.Exp(-e * 0.12f) * Mathf.Sin(e * 5.2f);
                t.rotation = moved * Quaternion.Euler(Mathf.Max(0f, angle), 0f, 0f);
                yield return null;
            }
            t.rotation = moved;
        }

        private static Vector3 OpenShove(Transform chair, float distance, ref float turn)
        {
            Vector3 best = Vector3.zero;
            float bestScore = float.NegativeInfinity;
            float bestTurn = turn;
            for (int i = 0; i < 12; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward;
                Vector3 end = chair.position + dir * distance;
                foreach (float candidateTurn in new[] { turn, -turn })
                {
                    Quaternion rotation = Quaternion.Euler(0f, candidateTurn, 0f) * chair.rotation;
                    float space = Clearance(chair, end, rotation);
                    if (space > bestScore)
                    {
                        bestScore = space;
                        best = dir * distance;
                        bestTurn = candidateTurn;
                    }
                }
            }
            turn = bestTurn;
            return best;
        }

        /// <summary>Free space around a point (and extra weight behind the chair's back).</summary>
        private static float Clearance(Transform chair, Vector3 at, Quaternion rotation)
        {
            float least = 9f;
            for (int k = 0; k < 16; k++)
            {
                Vector3 dir = Quaternion.Euler(0f, k * 22.5f, 0f) * Vector3.forward;
                float need = Vector3.Dot(dir, rotation * Vector3.back) > 0.7f ? 0.75f : 0.45f;
                foreach (float h in new[] { 0.45f, 0.95f })
                {
                    float d = 3f;
                    foreach (RaycastHit hit in Physics.RaycastAll(at + Vector3.up * h, dir, 3f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (hit.collider.transform.IsChildOf(chair) || hit.collider is CharacterController) continue;
                        d = Mathf.Min(d, hit.distance);
                    }
                    least = Mathf.Min(least, d - need);
                }
            }
            return least;
        }

        /// <summary>The score swells to a panic for a few seconds and settles again.</summary>
        private static IEnumerator PanicSwell(Yanki.Atmosphere.TensionMusic music, float peak, float seconds)
        {
            for (float t = 0f; t < seconds && music != null; t += Time.deltaTime)
            {
                float k = t < 0.3f ? t / 0.3f : 1f - (t - 0.3f) / (seconds - 0.3f);
                music.Panic = Mathf.Max(0f, peak * k);
                yield return null;
            }
            if (music != null) music.Panic = 0f;
        }

        /// <summary>
        /// Waits until the player is within <paramref name="radius"/> of a point (horizontally) and their
        /// feet are within <paramref name="floorTolerance"/> of the point's height (so on its floor).
        /// </summary>
        public IEnumerator WaitUntilNear(Vector3 point, float radius, float floorTolerance, float giveUp)
        {
            for (float t = 0f; t < giveUp; t += Time.deltaTime)
            {
                Transform player = Game.Player != null ? Game.Player.transform : null;
                if (player == null) yield break;
                Vector3 d = player.position - point;
                float feet = player.position.y - 0.95f;
                if (Mathf.Abs(feet - point.y) < floorTolerance && new Vector2(d.x, d.z).magnitude < radius) yield break;
                yield return null;
            }
        }

        /// <summary>A sound somewhere in the world (a scream from the roof, a whisper from the radio).</summary>
        public void SoundAt(ScareSound sound, Vector3 position, float volume = 1f, float maxDistance = 70f)
        {
            if (scareAudio != null) scareAudio.PlayAt(sound, position, volume, maxDistance);
        }

        public void SoundAtAnchor(ScareSound sound, string anchorName, float volume = 1f)
        {
            if (TryAnchor(anchorName, out Transform point)) SoundAt(sound, point.position, volume);
        }

        // ------------------------------------------------------------------ helpers

        private Transform BestWindow()
        {
            Camera cam = Camera.main;
            if (cam == null) return null;
            Transform best = null;
            float bestScore = float.MaxValue;
            foreach (Anchor anchor in anchors)
            {
                if (anchor.point == null || !anchor.name.StartsWith("window")) continue;
                Vector3 to = anchor.point.position - cam.transform.position;
                float distance = to.magnitude;
                if (distance > 9f) continue;
                // Prefer the window just outside the view: close, and not already looked at.
                float angle = Vector3.Angle(cam.transform.forward, to);
                if (angle < seenAngle + 10f) continue;
                float score = distance + Mathf.Abs(angle - 90f) * 0.03f;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = anchor.point;
                }
            }
            return best;
        }

        /// <summary>A visible spot in the trees at a distance, off to one side of where the player looks.</summary>
        private bool FindForestSpot(float distance, out Vector3 spot)
        {
            spot = Vector3.zero;
            Camera cam = Camera.main;
            if (cam == null || Game.Player == null) return false;
            Vector3 origin = Game.Player.transform.position;
            Vector3 forward = cam.transform.forward;
            forward.y = 0f;
            forward.Normalize();
            for (int attempt = 0; attempt < 48; attempt++)
            {
                float side = attempt % 2 == 0 ? 1f : -1f;
                float angle = side * (55f + (attempt / 2) * 4f);
                float d = distance + (attempt % 3) * 3f;
                Vector3 dir = Quaternion.Euler(0f, angle, 0f) * forward;
                Vector3 p = origin + dir * d;
                p.y = GroundAt(p, origin.y);
                // Out of the yard: well away from the tower.
                if (new Vector2(p.x, p.z).magnitude < 22f) continue;
                if (Blocked(cam.transform.position, p + Vector3.up * 1.4f)) continue;
                spot = p;
                return true;
            }
            return false;
        }

        /// <summary>The farthest floor point straight ahead (end of a corridor or room).</summary>
        /// <summary>
        /// A floor point 2.8-9 m away in the same building as the player (indoors, same floor),
        /// nearest to where they are already looking.
        /// </summary>
        private bool FindIndoorSpot(out Vector3 spot)
        {
            spot = Vector3.zero;
            Camera cam = Camera.main;
            if (cam == null || Game.Player == null) return false;
            Vector3 eye = cam.transform.position;
            if (Yanki.Atmosphere.InteriorVolume.InsulationAt(eye) < 0.5f) return false;
            float feet = Game.Player.transform.position.y;
            Vector3 forward = cam.transform.forward;
            forward.y = 0f;
            forward.Normalize();
            float bestTurn = float.MaxValue;
            for (int i = 0; i < 18; i++)
            {
                float yaw = (i % 2 == 0 ? 1f : -1f) * ((i + 1) / 2) * 20f;
                Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * forward;
                float reach = 9f;
                if (Physics.Raycast(eye, dir, out RaycastHit wall, 9.6f, ~0, QueryTriggerInteraction.Ignore)) reach = wall.distance - 0.6f;
                if (reach < 2.8f) continue;
                reach = Mathf.Min(reach, 7f);
                Vector3 p = eye + dir * reach;
                if (!Physics.Raycast(p, Vector3.down, out RaycastHit floor, 3f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (Mathf.Abs(floor.point.y - feet) > 0.6f) continue;
                if (Yanki.Atmosphere.InteriorVolume.InsulationAt(floor.point + Vector3.up * 1.2f) < 0.5f) continue;
                if (Mathf.Abs(yaw) < bestTurn)
                {
                    bestTurn = Mathf.Abs(yaw);
                    spot = floor.point;
                }
            }
            return bestTurn < float.MaxValue;
        }

        private bool FindFarPointInView(float min, float max, out Vector3 spot, float yaw = 0f)
        {
            spot = Vector3.zero;
            Camera cam = Camera.main;
            if (cam == null) return false;
            Vector3 forward = cam.transform.forward;
            forward.y = 0f;
            forward = Quaternion.Euler(0f, yaw, 0f) * forward.normalized;
            Vector3 eye = cam.transform.position;
            float reach = max;
            if (Physics.Raycast(eye, forward, out RaycastHit wall, max, ~0, QueryTriggerInteraction.Ignore)) reach = wall.distance - 0.6f;
            if (reach < min) return false;
            Vector3 p = eye + forward * reach;
            if (!Physics.Raycast(p, Vector3.down, out RaycastHit floor, 3f, ~0, QueryTriggerInteraction.Ignore)) return false;
            spot = floor.point;
            return true;
        }

        private void CollectLights()
        {
            if (interiorLights != null) return;
            interiorLights = new List<Light>();
            foreach (Light light in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (light.type == LightType.Directional) continue;
                if (light.GetComponentInParent<CarIntroSequence>() != null) continue;
                interiorLights.Add(light);
            }
        }

        private void SetLights(bool on)
        {
            if (interiorLights == null) return;
            foreach (Light light in interiorLights)
            {
                if (light != null) light.enabled = on;
            }
        }

        private IEnumerator Flicker(float seconds)
        {
            for (float t = 0f; t < seconds; t += 0.07f)
            {
                SetLights(UnityEngine.Random.value > 0.45f);
                yield return new WaitForSeconds(0.07f);
            }
        }

        private static float GroundAt(Vector3 p, float fallback)
        {
            return global::Yanki.World.GroundProbe.Height(p, fallback, 3f);
        }

#if UNITY_EDITOR
        public void Configure(ShadowFigure shadow, ScareAudio sounds)
        {
            figure = shadow;
            scareAudio = sounds;
            anchors.Clear();
        }

        public void AddAnchor(string anchorName, Transform point) => anchors.Add(new Anchor { name = anchorName, point = point });
#endif
    }
}
