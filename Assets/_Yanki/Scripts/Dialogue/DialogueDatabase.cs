using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Yanki.Dialogue
{
    [Serializable]
    public class VoiceSetting
    {
        public string speakerId;
        [Range(0.4f, 2f)] public float pitch = 1f;
    }

    /// <summary>
    /// Reads the dialogue JSON files (Assets/Data/Dialogue) into speakers.
    /// Nested objects that carry their own "lines" become sub-speakers (e.g. "endings.newOperator");
    /// other nested arrays become keys on the file's speaker (e.g. "endings" / "deaths.chase.caught").
    /// </summary>
    [CreateAssetMenu(menuName = "Yanki/Dialogue Database", fileName = "DialogueDatabase")]
    public class DialogueDatabase : ScriptableObject
    {
        [SerializeField] private List<TextAsset> sources = new List<TextAsset>();
        [SerializeField] private List<VoiceSetting> voices = new List<VoiceSetting>();
        [SerializeField] private Vector2 hashedPitchRange = new Vector2(0.8f, 1.25f);

        [NonSerialized] private Dictionary<string, DialogueSpeaker> speakers;

        public IEnumerable<DialogueSpeaker> Speakers
        {
            get
            {
                EnsureBuilt();
                return speakers.Values;
            }
        }

        public bool TryGetSpeaker(string speakerId, out DialogueSpeaker speaker)
        {
            EnsureBuilt();
            return speakers.TryGetValue(speakerId ?? string.Empty, out speaker);
        }

        public string GetDisplayName(string speakerId)
        {
            return TryGetSpeaker(speakerId, out DialogueSpeaker speaker) ? speaker.DisplayName : speakerId;
        }

        /// <summary>Lines for a key. Bark keys ("bark.*") return one random line from the pool.</summary>
        public string[] GetLines(string speakerId, string key, DialogueTier tier = DialogueTier.Trust, bool isEcho = false)
        {
            if (!TryGetSpeaker(speakerId, out DialogueSpeaker speaker))
            {
                Debug.LogWarning($"[Dialogue] Unknown speaker '{speakerId}'.", this);
                return Array.Empty<string>();
            }

            if (!speaker.TryGetEntry(key, out DialogueEntry entry))
            {
                Debug.LogWarning($"[Dialogue] Speaker '{speakerId}' has no key '{key}'.", this);
                return Array.Empty<string>();
            }

            string[] lines = entry.Resolve(tier, isEcho);
            if (DialogueText.IsBarkKey(key) && lines.Length > 1)
            {
                return new[] { lines[UnityEngine.Random.Range(0, lines.Length)] };
            }

            return lines;
        }

        public float GetVoicePitch(string speakerId)
        {
            VoiceSetting setting = voices.Find(v => v.speakerId == speakerId);
            if (setting != null) return setting.pitch;

            float t = (DialogueText.StableHash(speakerId) % 1000u) / 999f;
            return Mathf.Lerp(hashedPitchRange.x, hashedPitchRange.y, t);
        }

        /// <summary>Drops the parsed cache (call after editing JSON in play mode).</summary>
        public void Reload() => speakers = null;

#if UNITY_EDITOR
        public void SetSources(IEnumerable<TextAsset> assets)
        {
            sources = assets.Where(a => a != null).ToList();
            speakers = null;
        }
#endif

        private void OnEnable() => speakers = null;

        private void EnsureBuilt()
        {
            if (speakers != null) return;

            speakers = new Dictionary<string, DialogueSpeaker>();
            foreach (TextAsset source in sources)
            {
                if (source == null) continue;
                try
                {
                    ParseFile(JObject.Parse(source.text), source.name);
                }
                catch (Exception exception)
                {
                    Debug.LogError($"[Dialogue] Could not parse '{source.name}': {exception.Message}", this);
                }
            }
        }

        private void ParseFile(JObject root, string fallbackId)
        {
            string id = (string)root["id"] ?? fallbackId;
            DialogueSpeaker speaker = GetOrCreate(id, (string)root["name"] ?? id);

            if (root["registry"] is JObject registry)
            {
                speaker.RegistryQuestion = (string)registry["question"];
                speaker.RegistryTruth = (string)registry["truth"];
            }

            if (root["lines"] is JObject lines) ReadLines(speaker, lines);
            if (root["props"] is JArray props) speaker.Props.AddRange(ToStrings(props));
            speaker.DoorIdle = (string)root["doorIdle"];
            speaker.Occupation = (string)root["occupation"];
            speaker.Age = root["age"] != null ? (int)root["age"] : 0;
            ReadQuestions(root["doorQuestions"] as JArray, speaker.DoorQuestions);
            ReadQuestions(root["radioQuestions"] as JArray, speaker.RadioQuestions);
            if (root["asks"] is JArray asks)
            {
                foreach (JObject ask in asks.OfType<JObject>())
                {
                    var item = new GuestAsk { Question = (string)ask["q"] };
                    if (ask["answers"] is JArray answers)
                    {
                        int i = 0;
                        foreach (JObject answer in answers.OfType<JObject>())
                        {
                            if (i >= 3) break;
                            item.Answers[i] = (string)answer["a"];
                            item.Replies[i] = (string)answer["reply"];
                            item.Suspicion[i] = (int?)answer["suspicion"] ?? 0;
                            i++;
                        }
                    }
                    speaker.Asks.Add(item);
                }
            }

            foreach (JProperty property in root.Properties())
            {
                if (property.Name == "lines" || property.Name == "registry") continue;
                if (property.Value is JObject child) ParseNested(speaker, child, id, property.Name);
            }
        }

        private void ParseNested(DialogueSpeaker fileSpeaker, JObject node, string rootId, string path)
        {
            if (node["lines"] is JObject lines)
            {
                DialogueSpeaker sub = GetOrCreate($"{rootId}.{path}", (string)node["name"] ?? path);
                ReadLines(sub, lines);
            }

            foreach (JProperty property in node.Properties())
            {
                if (property.Name == "lines" || property.Name == "name") continue;

                string key = $"{path}.{property.Name}";
                if (property.Value is JArray array) fileSpeaker.AddEntry(key, new DialogueEntry(ToStrings(array)));
                else if (property.Value is JObject child) ParseNested(fileSpeaker, child, rootId, key);
            }
        }

        private static void ReadLines(DialogueSpeaker speaker, JObject lines)
        {
            foreach (JProperty property in lines.Properties())
            {
                if (property.Value is JArray array)
                {
                    speaker.AddEntry(property.Name, new DialogueEntry(ToStrings(array)));
                }
                else if (property.Value is JObject tiered)
                {
                    var branches = new Dictionary<string, string[]>();
                    foreach (JProperty branch in tiered.Properties())
                    {
                        if (branch.Value is JArray branchLines) branches[branch.Name] = ToStrings(branchLines);
                    }

                    speaker.AddEntry(property.Name, new DialogueEntry(branches));
                }
            }
        }

        /// <summary>[{ "q": "...", "human": [..], "echo": [..], "telling": true }]</summary>
        private static void ReadQuestions(JArray array, List<GuestQuestion> into)
        {
            if (array == null) return;
            foreach (JObject node in array.OfType<JObject>())
            {
                string[] human = node["human"] is JArray h ? ToStrings(h) : Array.Empty<string>();
                string[] echo = node["echo"] is JArray e ? ToStrings(e) : human;
                into.Add(new GuestQuestion
                {
                    Question = (string)node["q"],
                    Human = human,
                    Echo = echo,
                    Telling = (bool?)node["telling"] ?? false,
                    When = (string)node["when"],
                    Act = (string)node["act"],
                    EchoAct = (string)node["echoAct"] ?? (string)node["act"]
                });
            }
        }

        private DialogueSpeaker GetOrCreate(string id, string displayName)
        {
            if (!speakers.TryGetValue(id, out DialogueSpeaker speaker))
            {
                speaker = new DialogueSpeaker(id, displayName);
                speakers[id] = speaker;
            }

            return speaker;
        }

        private static string[] ToStrings(JArray array) => array.Select(token => (string)token).Where(s => s != null).ToArray();
    }
}
