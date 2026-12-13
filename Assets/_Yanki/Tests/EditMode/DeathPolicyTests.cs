using NUnit.Framework;
using Yanki.Core;

namespace Yanki.Tests
{
    public class DeathPolicyTests
    {
        private static WorldState World(int day) => new WorldState { day = day };

        [Test]
        public void Rule1_PlayerWithCompany_CannotDie_UpToDay6()
        {
            for (int day = 1; day <= 6; day++)
            {
                Assert.IsFalse(DeathPolicy.CanKillPlayer(World(day), playerHasCompany: true), $"day {day}");
            }
        }

        [Test]
        public void Rule1_AlonePlayer_CanDie_Early()
        {
            Assert.IsTrue(DeathPolicy.CanKillPlayer(World(5), playerHasCompany: false));
        }

        [Test]
        public void Rule1_ShieldEnds_OnDay7()
        {
            Assert.IsTrue(DeathPolicy.CanKillPlayer(World(7), playerHasCompany: true));
        }

        [Test]
        public void Rule2_ChoreWithSettledEcho_FromDay7_IsFatal()
        {
            WorldState world = World(4);
            world.AddResident("walt", isEcho: true);
            world.day = 7; // 3 days in tower (> 2)

            Assert.IsTrue(DeathPolicy.DiesOnChore(world, "walt"));
            Assert.IsFalse(DeathPolicy.DiesOnChore(world, null), "going alone is a different (escapable) case");
        }

        [Test]
        public void Rule2_EchoNotYetSettled_IsNotFatal()
        {
            WorldState world = World(5);
            world.AddResident("walt", isEcho: true);
            world.day = 7; // exactly 2 days, not more

            Assert.IsFalse(DeathPolicy.DiesOnChore(world, "walt"));
            Assert.IsFalse(DeathPolicy.DiesOnSleep(world));
        }

        [Test]
        public void Rule2_ChoreWithSettledEcho_BeforeDay7_IsNotFatal()
        {
            WorldState world = World(2);
            world.AddResident("walt", isEcho: true);
            world.day = 6;

            Assert.IsFalse(DeathPolicy.DiesOnChore(world, "walt"));
        }

        [Test]
        public void Rule2_SleepingAloneWithSettledEcho_IsFatal()
        {
            WorldState world = World(3);
            world.AddResident("june", isEcho: true);
            world.day = 8;

            Assert.IsTrue(DeathPolicy.DiesOnSleep(world));
        }

        [Test]
        public void Rule2_SleepingWithEchoAndOthers_IsNotFatal()
        {
            WorldState world = World(3);
            world.AddResident("june", isEcho: true);
            world.AddResident("danny", isEcho: false);
            world.day = 8;

            Assert.IsFalse(DeathPolicy.DiesOnSleep(world));
        }

        [Test]
        public void Rule3_TwoResidentsWithEcho_StartsExpulsionPlot()
        {
            WorldState world = World(3);
            world.AddResident("june", isEcho: true);
            world.AddResident("danny", isEcho: false);

            Assert.IsTrue(DeathPolicy.IsExpulsionPlotActive(world));

            world.AddResident("agnes", isEcho: false);
            Assert.IsFalse(DeathPolicy.IsExpulsionPlotActive(world));
        }

        [Test]
        public void ExpelledEcho_IsNoLongerAThreat()
        {
            WorldState world = World(2);
            world.AddResident("walt", isEcho: true);
            world.day = 8;
            world.Expel("walt");

            Assert.IsNull(world.Echo);
            Assert.IsFalse(DeathPolicy.DiesOnSleep(world));
            Assert.AreEqual(0, world.expelledCount, "expelling the Echo does not count against the player");
        }

        [Test]
        public void BadEnding_CountsExpelledAndCausedDeaths()
        {
            WorldState world = World(9);
            world.AddResident("a", false);
            world.AddResident("b", false);
            world.Expel("a");
            world.MarkDead("c", causedByPlayer: true);

            Assert.IsFalse(EndingPolicy.IsBadEnding(world, threshold: 3));
            world.Expel("b");
            Assert.IsTrue(EndingPolicy.IsBadEnding(world, threshold: 3));
        }

        [Test]
        public void BadEnding_WhenSheriffDied()
        {
            WorldState world = World(10);
            world.sheriffAlive = false;
            Assert.IsTrue(EndingPolicy.IsBadEnding(world, threshold: 99));
        }
    }
}
