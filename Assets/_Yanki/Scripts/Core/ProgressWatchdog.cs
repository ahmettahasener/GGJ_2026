using UnityEngine;

namespace Yanki.Core
{
    /// <summary>
    /// Rule 4: the game must never stall. If it is daytime, no scenario is running
    /// and no task is active, hand the player the "go to bed" task.
    /// </summary>
    public class ProgressWatchdog : MonoBehaviour
    {
        private float idleTimer;

        private void Update()
        {
            GameFlowManager flow = Game.Flow;
            if (flow == null || flow.Phase != GamePhase.Day || flow.IsStartingDay)
            {
                idleTimer = 0f;
                return;
            }

            bool scenarioBusy = Game.Scenario != null && Game.Scenario.IsRunning;
            bool hasTasks = Game.Tasks != null && Game.Tasks.ActiveCount > 0;

            if (scenarioBusy || hasTasks)
            {
                idleTimer = 0f;
                return;
            }

            idleTimer += Time.deltaTime;
            if (idleTimer >= flow.Balance.IdleWatchdogSeconds)
            {
                idleTimer = 0f;
                flow.EnterBedTime();
            }
        }
    }
}
