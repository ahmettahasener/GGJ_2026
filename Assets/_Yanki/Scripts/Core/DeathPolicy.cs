namespace Yanki.Core
{
    /// <summary>
    /// The design's non-negotiable rules (yanki_tasarim.md, "Değişmez kurallar").
    /// Every lethal event must ask this class first. Keep it pure and tested.
    /// </summary>
    public static class DeathPolicy
    {
        /// <summary>Rule 1: until (and including) this day the player cannot die while in company.</summary>
        public const int LastShieldedDay = 6;

        /// <summary>Rule 2: from this day a settled Echo kills a player left alone with it.</summary>
        public const int HuntStartDay = 7;

        /// <summary>"More than two days in the tower."</summary>
        public const int EchoSettledAfterDays = 2;

        public static bool IsShielded(WorldState world, bool playerHasCompany)
        {
            return world.day <= LastShieldedDay && playerHasCompany;
        }

        /// <summary>Final gate for any lethal event (chase capture, jumpscare kill...).</summary>
        public static bool CanKillPlayer(WorldState world, bool playerHasCompany)
        {
            return !IsShielded(world, playerHasCompany);
        }

        public static bool IsEchoSettled(WorldState world)
        {
            NpcRecord echo = world.Echo;
            return echo != null && echo.DaysInTower(world.day) > EchoSettledAfterDays;
        }

        public static bool IsHuntActive(WorldState world)
        {
            return world.day >= HuntStartDay && IsEchoSettled(world);
        }

        /// <summary>Rule 2: going to a chore (generator, fuses, wood) with only the Echo.</summary>
        public static bool DiesOnChore(WorldState world, string companionId)
        {
            if (!IsHuntActive(world) || string.IsNullOrEmpty(companionId)) return false;
            return world.Echo.id == companionId;
        }

        /// <summary>Rule 2: ending the day when the Echo is the only other person in the tower.</summary>
        public static bool DiesOnSleep(WorldState world)
        {
            return IsHuntActive(world) && world.ResidentCount == 1;
        }

        /// <summary>Rule 3: two residents and one of them is the Echo -> it turns the other against the player.</summary>
        public static bool IsExpulsionPlotActive(WorldState world)
        {
            return world.Echo != null && world.ResidentCount == 2;
        }
    }

    public static class EndingPolicy
    {
        /// <summary>Bad ending when the player's rejections and expulsions cost this many lives (or more).</summary>
        public static bool IsBadEnding(WorldState world, int threshold)
        {
            return !world.sheriffAlive || world.expelledCount + world.deathsCausedCount >= threshold;
        }
    }
}
