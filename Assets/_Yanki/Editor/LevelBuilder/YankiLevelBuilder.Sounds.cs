using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Yanki.Scenario.Scares;

namespace Yanki.EditorTools
{
    /// <summary>
    /// The recorded horror library: sorts the CC0 packs in ThirdParty/HorrorAudio into a
    /// HorrorSounds asset (stingers, glass, gore, voices, ambient beds) and sets their import
    /// settings (long beds streamed, short hits decompressed for instant play).
    /// </summary>
    public static partial class YankiLevelBuilder
    {
        private const string HorrorAudioFolder = "Assets/_Yanki/ThirdParty/HorrorAudio";

        private static HorrorSounds horrorSounds;

        private static HorrorSounds BuildHorrorSounds()
        {
            string path = GeneratedFolder + "/HorrorSounds.asset";
            var lib = AssetDatabase.LoadAssetAtPath<HorrorSounds>(path);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<HorrorSounds>();
                AssetDatabase.CreateAsset(lib, path);
            }

            lib.bigHits = Clips("Hits", "Very Bassy", "Bassy 1.", "Bassy 3.", "Bassy 5.", "Bassy 8.");
            lib.hits = Clips("Hits", "Mid ", "Bassy 2.", "Bassy 4.", "Bassy 6.", "Bassy 7.", "Bassy 9.", "Bassy 10.", "Bassy 11.");
            lib.highHits = Clips("Hits", "High ");
            lib.glassBreak = Clips("Glass", "glass_breaking", "glass_breaking_0");
            lib.glassFall = Clips("Glass", "glass_falling", "glass_hit");
            lib.gore = Clips("Gore", "impactsplat");
            lib.boneCrack = Clips("Gore", "crack");
            lib.swish = Clips("Swish", "swish-");
            lib.heartSlow = Clips("Heart", "slow");
            lib.heartFast = Clips("Heart", "fast");
            lib.creatureScream = Clips("Creature", "scream_", "alien_0", "monster_04", "monster_07", "monster-6", "monster-8");
            lib.creatureGrowl = Clips("Creature", "roar_", "monster_0", "monster-", "weird_");
            lib.creatureBreath = Clips("Creature", "breath");
            lib.painShort = Clips("Voice", "slightscream");
            lib.distantScream = Clips("Voice", "scream_horror");
            lib.laugh = Clips("Voice", "laugh");
            lib.beds = Clips("Ambience", "atmoseerie").Concat(new[] { AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/My Audios/Music/atmosfer.wav") })
                .Where(c => c != null).ToArray();
            lib.moans = Clips("Ambience", "GhostMoan", "ambience-");
            lib.music = new AudioClip[0];
            lib.stringStings = PathClips("Assets/_Yanki/ThirdParty/HorrorMusic/StringAbyss.ogg");
            lib.floorCreaks = PathClips("Assets/_Yanki/ThirdParty/WoodAudio/wood_squeak_01.ogg", "Assets/_Yanki/ThirdParty/WoodAudio/wood_squeak_02.ogg",
                "Assets/_Yanki/ThirdParty/WoodAudio/wood_misc_03.ogg");
            lib.doorCreaks = PathClips("Assets/_Yanki/ThirdParty/WoodAudio/creaky_door_hinge.wav");
            EditorUtility.SetDirty(lib);
            ConfigureAudioImport();
            horrorSounds = lib;
            return lib;
        }

        private static AudioClip[] PathClips(params string[] paths) =>
            paths.Select(p => AssetDatabase.LoadAssetAtPath<AudioClip>(p)).Where(c => c != null).ToArray();

        /// <summary>Clips in a subfolder whose file names contain any of the given pieces.</summary>
        private static AudioClip[] Clips(string folder, params string[] contains)
        {
            var result = new List<AudioClip>();
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { HorrorAudioFolder + "/" + folder }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                string file = System.IO.Path.GetFileName(p);
                if (!contains.Any(c => file.Contains(c))) continue;
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(p);
                if (clip != null) result.Add(clip);
            }
            return result.OrderBy(c => c.name).ToArray();
        }

        private static void ConfigureAudioImport()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { HorrorAudioFolder }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(p) is AudioImporter importer)) continue;
                AudioImporterSampleSettings settings = importer.defaultSampleSettings;
                bool bed = p.Contains("/Ambience/atmoseerie");
                AudioClipLoadType want = bed ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
                bool changed = settings.loadType != want || settings.compressionFormat != AudioCompressionFormat.Vorbis;
                settings.loadType = want;
                settings.compressionFormat = AudioCompressionFormat.Vorbis;
                settings.quality = 0.7f;
                // Placed sounds are mono; stingers and beds keep their stereo width.
                bool mono = p.Contains("/Glass/") || p.Contains("/Gore/") || p.Contains("/Creature/") || p.Contains("/Swish/");
                if (importer.forceToMono != mono) { importer.forceToMono = mono; changed = true; }
                if (!importer.loadInBackground) { importer.loadInBackground = true; changed = true; }
                if (!changed) continue;
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
            }
        }
    }
}
