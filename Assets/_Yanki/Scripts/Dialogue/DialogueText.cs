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
            // [stage notes]: most are dropped (the player sees the acting, or does not need telling).
            // Kept: a cue for where a voice comes from ("[Misafirhaneden:]"), a key hint, and the
            // few that show something the player has to notice (a clue), moved to the end of the line.
            var clues = new System.Text.StringBuilder();
            string spoken = StageNote.Replace(text, m =>
            {
                string note = m.Groups[1].Value.Trim();
                if (IsCue(note)) return "<i><color=#8f897d>" + note + "</color></i>";
                if (IsClue(note))
                {
                    if (clues.Length > 0) clues.Append(' ');
                    clues.Append(note);
                }
                return string.Empty;
            });
            spoken = CollapseSpaces(spoken);
            if (clues.Length == 0) return spoken;
            string clue = "<i><color=#8f897d>" + clues + "</color></i>";
            return spoken.Length == 0 ? clue : spoken + "\n" + clue;
        }

        /// <summary>True when nothing would be shown for this line (a stage note that is dropped).</summary>
        public static bool IsEmpty(string formatted) => string.IsNullOrWhiteSpace(formatted);

        private static bool IsCue(string note)
        {
            // "[Misafirhaneden, çok sakin:]" introduces a voice; "[L ile aç/kapat]" is a key hint.
            return note.EndsWith(":") || note.Contains(" ile ");
        }

        // What a player must not miss: the Echo's tells and the physical evidence.
        private static readonly string[] ClueWords =
        {
            "ısırık", "kurumuş", "tırnak", " kan", "kan.", "leke", "buğu", "buhar", "hohla", "erimiyor", "eriyip",
            "elinde bir balta", "pusula", "dirsekten", "pürüzsüz", "tertemiz", "morar", "mosmor", "çatlamış",
            "yastığının", "seninkine benz", "kırpmıyor", "kırpar", "silmez", "kar parçası"
        };

        private static bool IsClue(string note)
        {
            string lower = " " + note.ToLowerInvariant();
            foreach (string word in ClueWords)
                if (lower.Contains(word)) return true;
            return false;
        }

        private static string CollapseSpaces(string s)
        {
            s = Regex.Replace(s, @"[ \t]{2,}", " ");
            s = Regex.Replace(s, @" +([.,!?…])", "$1");
            return s.Trim();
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
