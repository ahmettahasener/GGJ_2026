using System;
using System.Collections.Generic;
using NUnit.Framework;
using Yanki.Core;

namespace Yanki.Tests
{
    public class WalkUpTests
    {
        private static WorldState World(int day, params string[] queue)
        {
            return new WorldState { day = day, visitorQueue = new List<string>(queue) };
        }

        [Test]
        public void DayOne_NoWalkUps()
        {
            var world = World(1, "june", "danny");
            world.PlanWalkUps(new Random(1), 1f);
            Assert.IsFalse(world.HasVisitsDue);
        }

        [Test]
        public void FromDayTwo_SomeoneAlwaysKnocks()
        {
            for (int seed = 0; seed < 20; seed++)
            {
                var world = World(2, "june", "danny");
                world.PlanWalkUps(new Random(seed), 0f);
                var due = world.VisitsDue();
                Assert.AreEqual(1, due.Count);
                Assert.AreEqual("june", due[0].id);
                Assert.IsFalse(due[0].invited);
            }
        }

        [Test]
        public void InvitedGuestDue_NoExtraWalkUp_WhenSecondChanceIsZero()
        {
            var world = World(3, "june", "danny", "walt");
            world.day = 2;
            world.AnswerRadio("june", RadioAnswer.Invited, false);
            world.day = 3;
            world.PlanWalkUps(new Random(5), 0f);
            Assert.AreEqual(1, world.VisitsDue().Count);
        }

        [Test]
        public void SecondWalkUp_FromDayThree()
        {
            var world = World(3, "june", "danny", "walt");
            world.PlanWalkUps(new Random(2), 1f);
            Assert.AreEqual(2, world.VisitsDue().Count);
        }

        [Test]
        public void EmptyQueue_TurnedAwayGuestReturns()
        {
            var world = World(5, "june");
            world.MarkContacted("june");
            world.Reject("june", false);
            world.PlanWalkUps(new Random(3), 0f);
            var due = world.VisitsDue();
            Assert.AreEqual(1, due.Count);
            Assert.AreEqual("june", due[0].id);
            Assert.IsTrue(due[0].returning);
        }
    }
}
