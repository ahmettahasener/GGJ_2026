using System;
using System.Collections.Generic;

namespace Yanki.Dialogue
{
    /// <summary>How the NPC currently feels about the player. Picks the tiered branch of a line.</summary>
    public enum DialogueTier
    {
        Trust,
        Uneasy,
        Suspicious
    }

    public enum DialogueMode
    {
        Face,       // Face to face, waits for input
        Radio,      // Over the radio: filtered blips, static
        Thought,    // Operator's inner voice: auto-advancing subtitle
        Bark        // Ambient NPC line: auto-advancing, never blocks
    }

    /// <summary>
    /// One dialogue key. Either a flat list of lines, or tiered branches
    /// (trust / uneasy / suspicious / echo). Missing tiers fall back downwards.
    /// </summary>
    public class DialogueEntry
    {
        public const string EchoBranch = "echo";

        private static readonly string[] Empty = Array.Empty<string>();

        private readonly string[] flat;
        private readonly Dictionary<string, string[]> tiers;

        public DialogueEntry(string[] lines)
        {
            flat = lines ?? Empty;
        }

        public DialogueEntry(Dictionary<string, string[]> tieredLines)
        {
            tiers = tieredLines ?? new Dictionary<string, string[]>();
        }

        public bool IsTiered => tiers != null;

        public string[] Resolve(DialogueTier tier, bool isEcho)
        {
            if (!IsTiered) return flat;

            if (isEcho && tiers.TryGetValue(EchoBranch, out string[] echoLines)) return echoLines;

            // suspicious -> uneasy -> trust
            for (int level = (int)tier; level >= 0; level--)
            {
                if (tiers.TryGetValue(TierKey((DialogueTier)level), out string[] lines)) return lines;
            }

            // Only higher tiers exist (or only echo): take whatever non-echo branch there is.
            foreach (KeyValuePair<string, string[]> pair in tiers)
            {
                if (pair.Key != EchoBranch) return pair.Value;
            }

            return Empty;
        }

        public static string TierKey(DialogueTier tier)
        {
            switch (tier)
            {
                case DialogueTier.Uneasy: return "uneasy";
                case DialogueTier.Suspicious: return "suspicious";
                default: return "trust";
            }
        }
    }
}
