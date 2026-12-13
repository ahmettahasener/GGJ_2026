namespace Yanki.Core
{
    /// <summary>Top-level game loop state (simple enum state machine, see rules.md).</summary>
    public enum GamePhase
    {
        Intro,      // Day 1 car ride
        Day,        // Scenario and tasks running
        BedTime,    // Only "go to bed" left; clock frozen, weather keeps moving
        Sleeping,   // Fade between days
        Chase,      // Echo chase sequence
        Ending
    }

    public enum EndingType
    {
        None,
        Good,
        Bad,
        Death
    }
}
