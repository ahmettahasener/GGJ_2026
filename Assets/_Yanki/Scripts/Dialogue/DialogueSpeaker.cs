using System.Collections.Generic;

namespace Yanki.Dialogue
{
    public class DialogueSpeaker
    {
        private readonly Dictionary<string, DialogueEntry> entries = new Dictionary<string, DialogueEntry>();

        public DialogueSpeaker(string id, string displayName)
        {
            Id = id;
            DisplayName = displayName;
        }

        public string Id { get; }
        public string DisplayName { get; }

        /// <summary>Verification question that was never said on the radio (guests only).</summary>
        public string RegistryQuestion { get; set; }
        public string RegistryTruth { get; set; }

        /// <summary>Questions the player can ask through the door glass (one per visit).</summary>
        public List<GuestQuestion> DoorQuestions { get; } = new List<GuestQuestion>();

        /// <summary>Questions the player can ask over the radio before deciding.</summary>
        public List<GuestQuestion> RadioQuestions { get; } = new List<GuestQuestion>();

        /// <summary>What they do for a living, as the operator would write it down (guests only).</summary>
        public string Occupation { get; set; }

        public int Age { get; set; }

        /// <summary>Things this person carries in hand when they come to the door ("axe").</summary>
        public List<string> Props { get; } = new List<string>();

        /// <summary>What they do while waiting at the door ("glance_trees"), or null.</summary>
        public string DoorIdle { get; set; }

        /// <summary>Questions this person asks the player, each with three answers.</summary>
        public List<GuestAsk> Asks { get; } = new List<GuestAsk>();

        public IEnumerable<string> Keys => entries.Keys;

        public void AddEntry(string key, DialogueEntry entry) => entries[key] = entry;

        public bool TryGetEntry(string key, out DialogueEntry entry) => entries.TryGetValue(key, out entry);
    }

    /// <summary>
    /// A question for a guest. The human and the Echo answer differently; on most questions the
    /// difference tells nothing (the Echo repeats what it heard on the radio), on the telling one
    /// the real person knows a small, concrete thing the Echo cannot have heard.
    /// </summary>
    public class GuestQuestion
    {
        public string Question;
        public string[] Human;
        public string[] Echo;
        /// <summary>True for the one question whose answer can give the Echo away.</summary>
        public bool Telling;
        /// <summary>
        /// "radio": only asked of someone who called on the radio first (it uses what they said
        /// there); "door": only of someone who came straight to the door; null: always.
        /// </summary>
        public string When;
        /// <summary>What the person does while answering (show_hands, look_back, clutch_arm...).</summary>
        public string Act;
        /// <summary>What the Echo does instead (null: the same as the human).</summary>
        public string EchoAct;
    }

    /// <summary>A question a guest asks the player: three answers and the guest's reply to each.</summary>
    public class GuestAsk
    {
        public string Question;
        public string[] Answers = new string[3];
        public string[] Replies = new string[3];
        /// <summary>Change in the guest's suspicion of the player per answer (-1, 0, +1).</summary>
        public int[] Suspicion = new int[3];
    }
}
