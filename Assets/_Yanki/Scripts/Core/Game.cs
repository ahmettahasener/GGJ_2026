using Yanki.Atmosphere;
using Yanki.Dialogue;
using Yanki.Player;
using Yanki.Scenario;
using Yanki.Tasks;
using Yanki.TimeOfDay;
using Yanki.UI;

namespace Yanki.Core
{
    /// <summary>
    /// Lightweight service registry. Each manager registers itself in Awake,
    /// so systems can reach each other without hard scene references.
    /// Always null-check: a service may be missing in test scenes.
    /// </summary>
    public static class Game
    {
        public static GameFlowManager Flow { get; internal set; }
        public static TaskManager Tasks { get; internal set; }
        public static TimeOfDayManager Clock { get; internal set; }
        public static DayScenarioDirector Scenario { get; internal set; }
        public static PlayerMotor Player { get; internal set; }
        public static ScreenFader Fader { get; internal set; }
        public static DialogueRunner Dialogue { get; internal set; }
        public static WeatherController Weather { get; internal set; }
        public static DayNightCycle Sky { get; internal set; }

        public static WorldState World => Flow != null ? Flow.World : null;

        internal static void Register<T>(T service) where T : class
        {
            switch (service)
            {
                case GameFlowManager flow: Flow = flow; break;
                case TaskManager tasks: Tasks = tasks; break;
                case TimeOfDayManager clock: Clock = clock; break;
                case DayScenarioDirector scenario: Scenario = scenario; break;
                case PlayerMotor player: Player = player; break;
                case ScreenFader fader: Fader = fader; break;
                case DialogueRunner dialogue: Dialogue = dialogue; break;
                case WeatherController weather: Weather = weather; break;
                case DayNightCycle sky: Sky = sky; break;
            }
        }
    }
}
