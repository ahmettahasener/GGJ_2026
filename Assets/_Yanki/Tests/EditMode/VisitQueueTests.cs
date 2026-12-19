using NUnit.Framework;
using Yanki.Core;

namespace Yanki.Tests
{
    public class VisitQueueTests
    {
        [Test]
        public void SeveralInvites_AllKnock_NoneLost()
        {
            var world = new WorldState { day = 3 };
            world.AnswerRadio("june", RadioAnswer.Invited, false);
            world.day = 4;
            world.AnswerRadio("danny", RadioAnswer.Invited, false);
            world.day = 5;

            var due = world.VisitsDue();
            Assert.AreEqual(2, due.Count);
            Assert.AreEqual("june", due[0].id);
            Assert.IsTrue(due[0].invited);
        }

        [Test]
        public void Invite_IsDueTheNextDay_NotTheSameDay()
        {
            var world = new WorldState { day = 2 };
            world.AnswerRadio("walt", RadioAnswer.Invited, false);
            Assert.IsFalse(world.HasVisitsDue);
            world.day = 3;
            Assert.IsTrue(world.HasVisitsDue);
        }

        [Test]
        public void Resolved_Visit_LeavesTheQueue()
        {
            var world = new WorldState { day = 2 };
            world.AnswerRadio("walt", RadioAnswer.Invited, false);
            world.day = 3;
            world.ResolveVisit("walt");
            Assert.IsFalse(world.HasVisitsDue);
        }

        [Test]
        public void Directed_Guest_CanComeBack_AsReturning()
        {
            var world = new WorldState { day = 2 };
            world.AnswerRadio("benny", RadioAnswer.Directed, true);
            world.day = 4;
            var due = world.VisitsDue();
            Assert.AreEqual(1, due.Count);
            Assert.IsTrue(due[0].returning);
            Assert.IsFalse(due[0].invited);
        }

        [Test]
        public void Cut_Guest_WhoDoesNotComeBack_IsNeverQueued()
        {
            var world = new WorldState { day = 2 };
            world.AnswerRadio("agnes", RadioAnswer.Cut, false);
            world.day = 9;
            Assert.IsFalse(world.HasVisitsDue);
            Assert.IsTrue(world.contacted.Contains("agnes"));
            Assert.IsTrue(world.WasBroadcast("agnes", "radio.call"));
        }

        [Test]
        public void Sightings_AreRecordedOnce_PerBehaviour()
        {
            var world = new WorldState();
            world.AddSighting("danny", "window");
            world.AddSighting("danny", "window");
            Assert.AreEqual(1, world.sightings.Count);
            Assert.IsTrue(world.HasSighting("danny", "window"));
        }
    }
}
