using System.Collections;
using UnityEngine;
using Yanki.Core;
using Yanki.Player;

namespace Yanki.World
{
    /// <summary>
    /// The Echo's true shape (temporary model: a stretched, dark Rocketbox figure). Hidden until a
    /// chase: it appears in the storm behind the player and runs them down; if it reaches them it
    /// takes the camera: the view snaps to it, it lunges into the lens with the head twitching and
    /// the arms raised, the scream plays, then the story ends the run.
    /// </summary>
    public class EchoStalker : MonoBehaviour
    {
        private static readonly int SpeedHash = Animator.StringToHash("Speed");

        [SerializeField] private Animator animator;
        [SerializeField] private AudioSource voice;
        [SerializeField] private AudioClip scream;
        [SerializeField] private AudioClip growl;
        [SerializeField] private float runSpeed = 6.5f;
        [SerializeField] private float catchDistance = 1.4f;
        [SerializeField] private float spawnDistance = 24f;
        [SerializeField] private float lungeSeconds = 1.5f;

        public static EchoStalker Instance { get; private set; }

        public bool IsHunting { get; private set; }
        public bool HasCaught { get; private set; }

        private Coroutine hunt;
        private bool lunging;
        private float lungeTime;
        private Transform head, neck, spine, leftArm, rightArm, leftFore, rightFore;

        private void Awake()
        {
            Instance = this;
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (animator != null && animator.isHuman)
            {
                head = animator.GetBoneTransform(HumanBodyBones.Head);
                neck = animator.GetBoneTransform(HumanBodyBones.Neck);
                spine = animator.GetBoneTransform(HumanBodyBones.Chest);
                leftArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                rightArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                leftFore = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                rightFore = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            }
            gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Appears behind the player and runs at them; arrives in about <paramref name="seconds"/>.</summary>
        public void BeginChase(float seconds)
        {
            PlayerMotor player = Game.Player;
            if (player == null) return;
            Vector3 back = -player.transform.forward;
            Vector3 spawn = player.transform.position + back * spawnDistance + player.transform.right * Random.Range(-6f, 6f);
            spawn.y = GroundAt(spawn, player.transform.position.y);
            transform.SetPositionAndRotation(spawn, Quaternion.LookRotation(-back));
            gameObject.SetActive(true);
            HasCaught = false;
            IsHunting = true;
            float speed = Mathf.Max(runSpeed * 0.6f, spawnDistance / Mathf.Max(2f, seconds));
            if (hunt != null) StopCoroutine(hunt);
            hunt = StartCoroutine(Run(speed));
            if (voice != null && growl != null) { voice.clip = growl; voice.loop = true; voice.spatialBlend = 1f; voice.Play(); }
        }

        /// <summary>The player got away (or the scene moves on).</summary>
        public void Vanish()
        {
            IsHunting = false;
            if (hunt != null) StopCoroutine(hunt);
            hunt = null;
            if (voice != null) voice.Stop();
            gameObject.SetActive(false);
        }

        /// <summary>Takes the player: call right before the story's death. Returns when the scare is over.</summary>
        public IEnumerator Catch()
        {
            PlayerMotor player = Game.Player;
            Camera cam = Camera.main;
            if (player == null || cam == null) yield break;
            if (!gameObject.activeSelf)
            {
                // Out of nowhere: from behind, just out of view.
                Vector3 behind = player.transform.position - player.transform.forward * 2.5f;
                behind.y = GroundAt(behind, player.transform.position.y);
                transform.SetPositionAndRotation(behind, Quaternion.LookRotation(player.transform.forward));
                gameObject.SetActive(true);
            }
            IsHunting = false;
            if (hunt != null) StopCoroutine(hunt);
            HasCaught = true;
            player.AddLock(this, PlayerLock.All);

            // The view is wrenched round to face it.
            Vector3 toEcho = transform.position - player.transform.position;
            toEcho.y = 0f;
            Quaternion startBody = player.transform.rotation;
            Quaternion endBody = Quaternion.LookRotation(toEcho.sqrMagnitude > 0.01f ? toEcho.normalized : player.transform.forward);
            for (float t = 0f; t < 0.22f; t += Time.deltaTime)
            {
                player.transform.rotation = Quaternion.Slerp(startBody, endBody, t / 0.22f);
                player.SetPitch(Mathf.Lerp(0f, -8f, t / 0.22f));
                yield return null;
            }
            player.transform.rotation = endBody;

            if (voice != null)
            {
                voice.Stop();
                voice.loop = false;
                voice.spatialBlend = 0f;
                if (scream != null) voice.PlayOneShot(scream, 1f);
            }

            lunging = true;
            lungeTime = 0f;
            float baseFov = cam.fieldOfView;
            Transform pivot = player.CameraPivot != null ? player.CameraPivot : cam.transform;
            Quaternion pivotRest = pivot.localRotation;
            while (lungeTime < lungeSeconds)
            {
                lungeTime += Time.deltaTime;
                float k = Mathf.Clamp01(lungeTime / 0.35f);
                // Its face fills the lens: placed so the head sits just in front of the camera.
                Vector3 camPos = cam.transform.position;
                Vector3 fwd = cam.transform.forward;
                fwd.y = 0f;
                fwd.Normalize();
                float headHeight = head != null ? head.position.y - transform.position.y : 1.9f;
                Vector3 target = camPos + fwd * Mathf.Lerp(1.6f, 0.62f, k * k) - Vector3.up * (headHeight - 0.08f);
                transform.SetPositionAndRotation(target, Quaternion.LookRotation(-fwd));
                cam.fieldOfView = Mathf.Lerp(baseFov, baseFov - 14f, k);
                float shake = (1f - Mathf.Clamp01((lungeTime - 0.9f) / 0.6f)) * 2.2f;
                pivot.localRotation = pivotRest * Quaternion.Euler(Random.Range(-shake, shake), Random.Range(-shake, shake), Random.Range(-shake, shake) * 0.5f);
                yield return null;
            }
            pivot.localRotation = pivotRest;
            cam.fieldOfView = baseFov;
            lunging = false;
        }

        private IEnumerator Run(float speed)
        {
            while (IsHunting)
            {
                PlayerMotor player = Game.Player;
                if (player == null) yield break;
                Vector3 to = player.transform.position - transform.position;
                to.y = 0f;
                float distance = to.magnitude;
                if (distance < catchDistance) { IsHunting = false; yield break; }
                Vector3 step = to / Mathf.Max(distance, 0.001f) * speed * Time.deltaTime;
                Vector3 next = transform.position + step;
                next.y = GroundAt(next, transform.position.y);
                transform.SetPositionAndRotation(next, Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), Time.deltaTime * 8f));
                if (animator != null) animator.SetFloat(SpeedHash, speed);
                yield return null;
            }
        }

        private void LateUpdate()
        {
            if (!lunging) return;
            // On top of the run cycle: arms thrown up at the camera, head jerking, body hunched in.
            float t = lungeTime;
            Transform cam = Camera.main != null ? Camera.main.transform : null;
            if (cam == null) return;
            if (spine != null) spine.rotation = Quaternion.AngleAxis(22f, transform.right) * spine.rotation;
            AimAt(leftArm, leftFore, cam.position + cam.right * -0.45f + cam.up * 0.35f);
            AimAt(rightArm, rightFore, cam.position + cam.right * 0.45f + cam.up * 0.3f);
            if (neck != null) neck.rotation = Quaternion.AngleAxis(Mathf.Sin(t * 41f) * 9f, transform.forward) * neck.rotation;
            if (head != null)
            {
                float jerk = Mathf.PerlinNoise(t * 22f, 0.3f) - 0.5f;
                head.rotation = Quaternion.AngleAxis(jerk * 70f, transform.forward)
                                * Quaternion.AngleAxis(Mathf.Sin(t * 33f) * 12f, transform.up)
                                * Quaternion.AngleAxis(-15f, transform.right) * head.rotation;
            }
        }

        private static void AimAt(Transform bone, Transform child, Vector3 point)
        {
            if (bone == null || child == null) return;
            Vector3 current = child.position - bone.position;
            bone.rotation = Quaternion.FromToRotation(current, point - bone.position) * bone.rotation;
        }

        private static float GroundAt(Vector3 p, float fallback)
        {
            if (Physics.Raycast(p + Vector3.up * 30f, Vector3.down, out RaycastHit hit, 80f, ~0, QueryTriggerInteraction.Ignore))
                return hit.point.y;
            return fallback;
        }

#if UNITY_EDITOR
        public void Configure(Animator echoAnimator, AudioSource source, AudioClip screamClip, AudioClip growlClip)
        {
            animator = echoAnimator;
            voice = source;
            scream = screamClip;
            growl = growlClip;
        }
#endif
    }
}
