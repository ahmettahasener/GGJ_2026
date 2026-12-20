using UnityEngine;

namespace Yanki.Scenario.Scares
{
    /// <summary>
    /// The recorded horror library (CC0 packs under ThirdParty/HorrorAudio), sorted by use.
    /// Filled by the level builder; read through <see cref="Instance"/> (set by ScareAudio).
    /// </summary>
    [CreateAssetMenu(menuName = "Yanki/Horror Sounds")]
    public class HorrorSounds : ScriptableObject
    {
        [Header("Stingers")]
        [Tooltip("Deep, long hits: the big scares and deaths.")]
        public AudioClip[] bigHits;
        [Tooltip("Mid hits: a glimpse, a figure.")]
        public AudioClip[] hits;
        [Tooltip("Shrill hits: strings and screeches layered on top.")]
        public AudioClip[] highHits;
        [Tooltip("Dissonant string and detuned piano stings, laid under the big scares.")]
        public AudioClip[] stringStings;

        [Header("World")]
        public AudioClip[] glassBreak;
        public AudioClip[] glassFall;
        public AudioClip[] gore;
        public AudioClip[] boneCrack;
        public AudioClip[] swish;
        public AudioClip[] heartSlow;
        public AudioClip[] heartFast;
        [Tooltip("Recorded boards and hinges: a floor giving under a weight, a door swinging.")]
        public AudioClip[] floorCreaks;
        public AudioClip[] doorCreaks;

        [Header("Voices")]
        public AudioClip[] creatureScream;
        public AudioClip[] creatureGrowl;
        public AudioClip[] creatureBreath;
        public AudioClip[] painShort;
        public AudioClip[] distantScream;
        public AudioClip[] laugh;

        [Header("Ambience")]
        public AudioClip[] beds;
        public AudioClip[] moans;
        public AudioClip[] music;

        public static HorrorSounds Instance { get; set; }

        public static AudioClip Pick(AudioClip[] set)
        {
            if (set == null || set.Length == 0) return null;
            for (int i = 0; i < 4; i++)
            {
                AudioClip clip = set[Random.Range(0, set.Length)];
                if (clip != null) return clip;
            }
            return null;
        }
    }
}
