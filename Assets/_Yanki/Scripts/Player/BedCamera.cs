using System.Collections;
using UnityEngine;
using Yanki.Tasks;

namespace Yanki.Player
{
    /// <summary>
    /// The view lying down in the operator's bed and getting up again: down onto the pillow
    /// looking at the ceiling, and in the morning up onto the edge of the bed and on to the feet.
    /// Drives the camera pivot directly while the player is locked; restores it after.
    /// </summary>
    public static class BedCamera
    {
        private static readonly object LockKey = new object();
        private static Vector3 restLocal;
        private static bool lying;

        public static bool IsLying => lying;

        /// <summary>The bed (the task target the player sleeps at), if the level has one.</summary>
        public static Transform Bed
        {
            get
            {
                foreach (TaskTarget target in TaskTarget.All)
                    if (target != null && target.TargetId == "bed") return target.transform;
                return null;
            }
        }

        // Bed frame: 0.9 wide (local x), 2.0 long (local z), pillow towards +z, mattress top ~0.62.
        private static Vector3 HeadPoint(Transform bed) => bed.TransformPoint(new Vector3(0f, 0.86f, 0.5f));
        private static Quaternion LyingView(Transform bed) => Quaternion.LookRotation(Vector3.up * 0.97f - bed.forward * 0.24f, bed.forward);
        private static Vector3 EdgePoint(Transform bed) => bed.TransformPoint(new Vector3(-0.5f, 1.22f, 0.05f));
        private static Vector3 StandFeet(Transform bed) => bed.TransformPoint(new Vector3(-0.95f, 0f, 0.1f));

        /// <summary>Down onto the pillow (the player stays locked; call GetUp or Restore after).</summary>
        public static IEnumerator LieDown(PlayerMotor player, float seconds = 1.8f)
        {
            Transform bed = Bed;
            if (player == null || player.CameraPivot == null || bed == null) yield break;
            Begin(player);
            Transform pivot = player.CameraPivot;
            Vector3 fromPos = pivot.position;
            Quaternion fromRot = pivot.rotation;
            Vector3 edge = EdgePoint(bed);
            Quaternion edgeRot = Quaternion.LookRotation(-bed.right * 0.8f - Vector3.up * 0.3f, Vector3.up);
            // Sit on the edge, then roll back onto the pillow.
            yield return Move(pivot, fromPos, fromRot, edge, edgeRot, seconds * 0.45f);
            yield return Move(pivot, edge, edgeRot, HeadPoint(bed), LyingView(bed), seconds * 0.55f);
        }

        /// <summary>Starts the morning already lying in bed (before the fade in).</summary>
        public static void SetLying(PlayerMotor player)
        {
            Transform bed = Bed;
            if (player == null || player.CameraPivot == null || bed == null) return;
            Begin(player);
            player.CameraPivot.SetPositionAndRotation(HeadPoint(bed), LyingView(bed));
        }

        /// <summary>Up: onto the edge of the bed, a breath, then standing beside it facing the room.</summary>
        public static IEnumerator GetUp(PlayerMotor player, float seconds = 2.2f)
        {
            Transform bed = Bed;
            if (player == null || player.CameraPivot == null || bed == null || !lying)
            {
                Restore(player);
                yield break;
            }
            Transform pivot = player.CameraPivot;
            Vector3 edge = EdgePoint(bed);
            Quaternion edgeRot = Quaternion.LookRotation(-bed.right - Vector3.up * 0.15f, Vector3.up);
            yield return Move(pivot, pivot.position, pivot.rotation, edge, edgeRot, seconds * 0.5f);
            yield return new WaitForSeconds(seconds * 0.15f);

            // Standing: put the body beside the bed, then bring the eyes up to it.
            Vector3 feet = StandFeet(bed);
            Quaternion facing = Quaternion.LookRotation(-bed.right, Vector3.up);
            player.Teleport(feet + Vector3.up * 0.95f, facing);
            var controller = player.GetComponent<CharacterController>();
            if (controller != null) controller.enabled = false;
            Vector3 standEye = player.transform.TransformPoint(restLocal);
            yield return Move(pivot, edge, edgeRot, standEye, facing, seconds * 0.35f);
            Restore(player);
        }

        /// <summary>Back to the normal first-person view (and unlocks).</summary>
        public static void Restore(PlayerMotor player)
        {
            if (player == null) return;
            if (lying && player.CameraPivot != null)
            {
                player.CameraPivot.localPosition = restLocal;
                player.SetPitch(0f);
            }
            var controller = player.GetComponent<CharacterController>();
            if (controller != null) controller.enabled = true;
            player.RemoveLock(LockKey);
            lying = false;
        }

        private static void Begin(PlayerMotor player)
        {
            if (!lying) restLocal = player.CameraPivot.localPosition;
            lying = true;
            player.AddLock(LockKey, PlayerLock.All);
            // With the controller off the motor leaves the camera alone (no head bob).
            var controller = player.GetComponent<CharacterController>();
            if (controller != null) controller.enabled = false;
        }

        private static IEnumerator Move(Transform pivot, Vector3 fromPos, Quaternion fromRot, Vector3 toPos, Quaternion toRot, float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / seconds);
                pivot.SetPositionAndRotation(Vector3.Lerp(fromPos, toPos, k), Quaternion.Slerp(fromRot, toRot, k));
                yield return null;
            }
            pivot.SetPositionAndRotation(toPos, toRot);
        }
    }
}
