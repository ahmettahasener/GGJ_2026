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

        public IEnumerable<string> Keys => entries.Keys;

        public void AddEntry(string key, DialogueEntry entry) => entries[key] = entry;

        public bool TryGetEntry(string key, out DialogueEntry entry) => entries.TryGetValue(key, out entry);
    }
}
