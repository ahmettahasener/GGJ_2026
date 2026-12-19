using System.Collections.Generic;
using UnityEngine;

namespace Yanki.World
{
    /// <summary>
    /// Things that are only in the world once the story puts them there (the torn deer after the
    /// sheriff mentions it, the sheriff's car and body...). They are built hidden; scripts reveal
    /// them by name. Inactive objects cannot be found with GameObject.Find, hence this registry.
    /// </summary>
    public class StoryProps : MonoBehaviour
    {
        [SerializeField] private List<GameObject> props = new List<GameObject>();

        public static StoryProps Instance { get; private set; }

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public GameObject Get(string propName) => props.Find(p => p != null && p.name == propName);

        /// <summary>Shows or hides a story prop by name. False if there is no such prop.</summary>
        public static bool Set(string propName, bool visible)
        {
            GameObject prop = Instance != null ? Instance.Get(propName) : null;
            if (prop == null) return false;
            prop.SetActive(visible);
            return true;
        }

        public static bool IsShown(string propName)
        {
            GameObject prop = Instance != null ? Instance.Get(propName) : null;
            return prop != null && prop.activeSelf;
        }

#if UNITY_EDITOR
        public void Register(GameObject prop, bool startVisible)
        {
            if (prop == null) return;
            if (!props.Contains(prop)) props.Add(prop);
            prop.SetActive(startVisible);
        }
#endif
    }
}
