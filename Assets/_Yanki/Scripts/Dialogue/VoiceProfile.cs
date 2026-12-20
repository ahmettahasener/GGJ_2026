using System.Collections.Generic;

namespace Yanki.Dialogue
{
    public enum VoiceSex
    {
        Male,
        Female
    }

    /// <summary>
    /// How one speaker's murmur sounds: a man or a woman, young or old, and where in that range
    /// the voice sits. The operator's inner voice is its own kind, unlike anybody else's, so a
    /// thought is never mistaken for someone in the room talking.
    /// </summary>
    public struct VoiceProfile
    {
        public VoiceSex sex;
        public int age;
        /// <summary>0 = the low end of the voice range for this sex and age, 1 = the high end.</summary>
        public float height;
        /// <summary>The operator's own thoughts.</summary>
        public bool inner;

        public bool Elderly => age >= 60;
        public bool Young => age > 0 && age < 26;
    }

    /// <summary>Who sounds like what. Speakers not listed get a hashed adult voice.</summary>
    public static class VoiceProfiles
    {
        private static readonly Dictionary<string, VoiceProfile> Known = new Dictionary<string, VoiceProfile>
        {
            { "agnes",      new VoiceProfile { sex = VoiceSex.Female, age = 74, height = 0.55f } },
            { "benny",      new VoiceProfile { sex = VoiceSex.Male,   age = 44, height = 0.45f } },
            { "claire",     new VoiceProfile { sex = VoiceSex.Female, age = 34, height = 0.4f } },
            { "danny",      new VoiceProfile { sex = VoiceSex.Male,   age = 19, height = 0.75f } },
            { "hank",       new VoiceProfile { sex = VoiceSex.Male,   age = 57, height = 0.05f } },
            { "irene",      new VoiceProfile { sex = VoiceSex.Female, age = 46, height = 0.6f } },
            { "june",       new VoiceProfile { sex = VoiceSex.Female, age = 52, height = 0.3f } },
            { "marta",      new VoiceProfile { sex = VoiceSex.Female, age = 29, height = 0.75f } },
            { "owen",       new VoiceProfile { sex = VoiceSex.Male,   age = 23, height = 0.6f } },
            { "walt",       new VoiceProfile { sex = VoiceSex.Male,   age = 61, height = 0.3f } },
            { "sheriff",    new VoiceProfile { sex = VoiceSex.Male,   age = 57, height = 0.2f } },
            { "technician", new VoiceProfile { sex = VoiceSex.Male,   age = 38, height = 0.65f } },
            { "hq",         new VoiceProfile { sex = VoiceSex.Female, age = 50, height = 0.45f } },
            { "broadcast",  new VoiceProfile { sex = VoiceSex.Male,   age = 45, height = 0.35f } },
            { "endings.newOperator", new VoiceProfile { sex = VoiceSex.Male, age = 25, height = 0.55f } },
            { "endings.badEnding.officers", new VoiceProfile { sex = VoiceSex.Male, age = 40, height = 0.25f } },
            { DialogueRunner.OperatorId, new VoiceProfile { sex = VoiceSex.Male, age = 35, height = 0.35f, inner = true } }
        };

        public static VoiceProfile For(string speakerId)
        {
            if (!string.IsNullOrEmpty(speakerId))
            {
                if (Known.TryGetValue(speakerId, out VoiceProfile profile)) return profile;
                // Sub-speakers ("endings.badEnding.officers") and ids with a suffix fall back to their root.
                int dot = speakerId.IndexOf('.');
                if (dot > 0 && Known.TryGetValue(speakerId.Substring(0, dot), out profile)) return profile;
            }
            uint hash = DialogueText.StableHash(speakerId);
            return new VoiceProfile
            {
                sex = (hash & 1u) == 0u ? VoiceSex.Male : VoiceSex.Female,
                age = 30 + (int)(hash % 25u),
                height = (hash % 1000u) / 999f
            };
        }
    }
}
