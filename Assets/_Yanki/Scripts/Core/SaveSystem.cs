using System.IO;
using UnityEngine;

namespace Yanki.Core
{
    /// <summary>
    /// Day checkpoints. A day's script is a long coroutine that cannot be frozen half way, so what
    /// is saved is the world as it stood when the current day began (who is in the tower, who was
    /// turned away, what was said on the radio...). Loading reloads the scene and starts that day
    /// again from its morning. Written as JSON next to the player's other data.
    /// </summary>
    public static class SaveSystem
    {
        private const string FileName = "yanki_checkpoint.json";

        public static string SavePath => Path.Combine(Application.persistentDataPath, FileName);

        public static bool HasSave => File.Exists(SavePath);

        /// <summary>Writes a day-start snapshot (JSON of <see cref="WorldState"/>).</summary>
        public static bool Save(string worldJson)
        {
            if (string.IsNullOrEmpty(worldJson)) return false;
            try
            {
                File.WriteAllText(SavePath, worldJson);
                return true;
            }
            catch (IOException exception)
            {
                Debug.LogWarning($"[Save] Could not write {SavePath}: {exception.Message}");
                return false;
            }
        }

        public static WorldState Load()
        {
            if (!HasSave) return null;
            try
            {
                return JsonUtility.FromJson<WorldState>(File.ReadAllText(SavePath));
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning($"[Save] Could not read {SavePath}: {exception.Message}");
                return null;
            }
        }

        /// <summary>Day of the saved checkpoint, or 0 if there is none.</summary>
        public static int SavedDay()
        {
            WorldState world = Load();
            return world != null ? world.day : 0;
        }

        /// <summary>Reloads the scene and starts the saved day from its morning.</summary>
        public static bool LoadAndRestart()
        {
            WorldState world = Load();
            if (world == null) return false;
            SessionBoot.Restart(world, null);
            return true;
        }
    }
}
