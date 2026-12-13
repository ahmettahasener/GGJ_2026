using Yanki.Scenario.Days;

namespace Yanki.Scenario
{
    public static class DayScriptRegistry
    {
        /// <summary>Returns the script for a day, or null (the watchdog then sends the player to bed).</summary>
        public static DayScript Create(int day)
        {
            switch (day)
            {
                case 1: return new Day01Script();
                case 2: return new Day02Script();
                case 3: return new Day03Script();
                case 4: return new Day04Script();
                case 5: return new Day05Script();
                case 6: return new Day06Script();
                case 7: return new Day07Script();
                case 8: return new Day08Script();
                case 9: return new Day09Script();
                case 10: return new Day10Script();
                default: return null;
            }
        }
    }
}
