using System.Text.RegularExpressions;

namespace Yanki.Dialogue
{
    /// <summary>Turns raw JSON lines into TMP rich text.</summary>
    public static class DialogueText
    {
        public const string BarkPrefix = "bark.";

        private static readonly Regex StageNote = new Regex(@"\[(.+?)\]", RegexOptions.Compiled);

        public static bool IsBarkKey(string key) => key != null && key.StartsWith(BarkPrefix);

        /// <param name="otherName">Replaces {other} (another NPC's name).</param>
        public static string Format(string line, string otherName)
        {
            if (string.IsNullOrEmpty(line)) return string.Empty;

            string text = line.Replace("{other}", string.IsNullOrEmpty(otherName) ? "o" : otherName);
            // [stage notes] are italic and dimmed, never voiced.
            return StageNote.Replace(text, "<i><color=#8f897d>$1</color></i>");
        }

        /// <summary>Stable FNV-1a hash, used for per-speaker voice pitch.</summary>
        public static uint StableHash(string value)
        {
            unchecked
            {
                uint hash = 2166136261;
                if (value == null) return hash;
                foreach (char c in value)
                {
                    hash ^= c;
                    hash *= 16777619;
                }

                return hash;
            }
        }
    }
}
