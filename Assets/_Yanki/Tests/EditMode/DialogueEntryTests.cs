using System.Collections.Generic;
using NUnit.Framework;
using Yanki.Dialogue;

namespace Yanki.Tests
{
    public class DialogueEntryTests
    {
        private static DialogueEntry Tiered(params string[] branches)
        {
            var dict = new Dictionary<string, string[]>();
            foreach (string branch in branches) dict[branch] = new[] { branch };
            return new DialogueEntry(dict);
        }

        [Test]
        public void FlatEntry_IgnoresTier()
        {
            var entry = new DialogueEntry(new[] { "a", "b" });
            CollectionAssert.AreEqual(new[] { "a", "b" }, entry.Resolve(DialogueTier.Suspicious, isEcho: true));
        }

        [Test]
        public void MissingSuspicious_FallsBackToUneasy_ThenTrust()
        {
            Assert.AreEqual("uneasy", Tiered("trust", "uneasy").Resolve(DialogueTier.Suspicious, false)[0]);
            Assert.AreEqual("trust", Tiered("trust").Resolve(DialogueTier.Suspicious, false)[0]);
        }

        [Test]
        public void EchoBranch_OnlyForEcho()
        {
            DialogueEntry entry = Tiered("trust", "echo");
            Assert.AreEqual("echo", entry.Resolve(DialogueTier.Trust, isEcho: true)[0]);
            Assert.AreEqual("trust", entry.Resolve(DialogueTier.Trust, isEcho: false)[0]);
        }

        [Test]
        public void EchoWithoutEchoBranch_UsesNormalLines()
        {
            Assert.AreEqual("uneasy", Tiered("trust", "uneasy").Resolve(DialogueTier.Uneasy, isEcho: true)[0]);
        }

        [Test]
        public void TrustMissing_UsesAnyHumanBranch()
        {
            Assert.AreEqual("suspicious", Tiered("suspicious", "echo").Resolve(DialogueTier.Trust, false)[0]);
        }

        [Test]
        public void Format_ReplacesOtherAndDropsPlainStageNotes()
        {
            string text = DialogueText.Format("[Susar.] {other} yalan söylüyor.", "Walt");
            Assert.AreEqual("Walt yalan söylüyor.", text);
        }

        [Test]
        public void Format_MovesCluesToTheEnd()
        {
            string text = DialogueText.Format("[Ellerinde kurumuş bir şey var.] Merhaba.", null);
            StringAssert.StartsWith("Merhaba.", text);
            StringAssert.Contains("<i>", text);
            StringAssert.Contains("kurumuş", text);
            StringAssert.DoesNotContain("[", text);
        }

        [Test]
        public void Format_KeepsVoiceCuesInPlace()
        {
            string text = DialogueText.Format("[Misafirhaneden:] Açma.", null);
            StringAssert.StartsWith("<i>", text);
            StringAssert.EndsWith("Açma.", text);
        }
    }
}
