using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Yanki.Core;
using Yanki.Dialogue;
using Yanki.World;

namespace Yanki.UI
{
    /// <summary>
    /// What the operator has written down about each guest. Fed only by what actually reached the
    /// player: lines put on screen (said to them, over the radio, or overheard nearby), things they
    /// saw, and what happened. Stored in WorldState.journal as "id|day|kind|text" so it is saved.
    /// Kinds: said, heard, seen, odd, event, about:&lt;otherId&gt;.
    /// </summary>
    public static class Journal
    {
        public const string UnlockedFlag = "journal.unlocked";

        /// <summary>Overheard chatter further away than this is not written down.</summary>
        private const float HearingRange = 9f;
        private const int MaxPerKind = 12;

        public struct Entry
        {
            public int day;
            public string kind;
            public string text;
        }

        public static bool Unlocked => Game.World != null && Game.World.HasFlag(UnlockedFlag);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Hook()
        {
            // Domain reload is off: never subscribe twice.
            DialogueRunner.LineShown -= OnLine;
            DialogueRunner.LineShown += OnLine;
        }

        public static void Add(string id, string kind, string text)
        {
            WorldState world = Game.World;
            if (world == null || string.IsNullOrEmpty(id) || string.IsNullOrEmpty(text)) return;
            text = text.Replace("|", "/").Replace("\n", " ").Trim();
            string tail = "|" + kind + "|" + text;
            string prefix = id + "|";
            if (world.journal.Any(e => e.StartsWith(prefix) && e.EndsWith(tail))) return;
            world.journal.Add(id + "|" + world.day + tail);

            // Keep the notebook to what fits: the oldest of a kind goes first.
            var same = world.journal.Where(e => e.StartsWith(prefix) && e.Split('|')[2] == kind).ToList();
            for (int i = 0; i < same.Count - MaxPerKind; i++) world.journal.Remove(same[i]);
        }

        public static List<Entry> Entries(string id)
        {
            var list = new List<Entry>();
            WorldState world = Game.World;
            if (world == null) return list;
            string prefix = id + "|";
            foreach (string e in world.journal)
            {
                if (!e.StartsWith(prefix)) continue;
                string[] parts = e.Split(new[] { '|' }, 4);
                if (parts.Length < 4) continue;
                int.TryParse(parts[1], out int day);
                list.Add(new Entry { day = day, kind = parts[2], text = parts[3] });
            }
            return list;
        }

        /// <summary>Guests to show: everyone who lived here and is still here, or died (not those sent out).</summary>
        public static List<NpcRecord> Listed()
        {
            WorldState world = Game.World;
            if (world == null) return new List<NpcRecord>();
            return world.npcs.Where(n => n.admitted && (n.IsResident || n.status == NpcStatus.Dead))
                             .OrderBy(n => n.status == NpcStatus.Dead ? 1 : 0).ThenBy(n => n.arrivalDay).ToList();
        }

        private static void OnLine(string speakerId, string line, DialogueMode mode)
        {
            WorldState world = Game.World;
            if (world == null || mode == DialogueMode.Thought || speakerId == DialogueRunner.OperatorId) return;
            NpcRecord record = world.Get(speakerId);
            if (record == null || string.IsNullOrEmpty(line) || line.Length < 12) return;

            if (mode == DialogueMode.Bark)
            {
                GameObject body = GuestCast.Instance != null ? GuestCast.Instance.Body(speakerId) : null;
                if (body == null || Game.Player == null) return;
                if (Vector3.Distance(body.transform.position, Game.Player.transform.position) > HearingRange) return;
            }

            string trimmed = line.Trim();
            bool stageOnly = trimmed.StartsWith("[") && trimmed.EndsWith("]") && trimmed.IndexOf('[', 1) < 0;
            if (stageOnly)
            {
                Add(speakerId, "seen", trimmed.Trim('[', ']'));
                return;
            }

            string kind = mode == DialogueMode.Bark ? "heard" : "said";
            bool aboutSomeone = false;
            foreach (NpcRecord other in world.npcs)
            {
                if (other.id == speakerId || !other.admitted) continue;
                string first = FirstName(other.id);
                if (first.Length > 2 && line.Contains(first))
                {
                    Add(speakerId, "about:" + other.id, line);
                    aboutSomeone = true;
                }
            }
            if (!aboutSomeone) Add(speakerId, kind, line);
        }

        public static string Name(string id)
        {
            var db = Game.Dialogue != null ? Game.Dialogue.Database : null;
            return db != null ? db.GetDisplayName(id) : id;
        }

        public static string FirstName(string id)
        {
            string full = Name(id);
            int space = full.IndexOf(' ');
            return space > 0 ? full.Substring(0, space) : full;
        }

        public static string SightingText(string behaviour)
        {
            switch (behaviour)
            {
                case "window": return "Pencerenin önünde uzun uzun dışarıyı izliyordu.";
                case "bag": return "Girişteki çantaların başında, kimse bakmazken.";
                case "radio": return "Telsiz masasının başında durduğunu gördüm.";
                case "basement": return "Bodrum merdiveninde dolaşıyordu.";
                case "axe": return "Elinde baltayla dolaşıyor.";
                case "bite": return "Kolundaki bir izi saklamaya çalışıyor.";
                case "watching": return "Beni izliyordu. Fark edince başını çevirdi.";
                case "whisper": return "Biriyle fısıldaşıyordu; yaklaşınca sustular.";
                default: return "Tuhaf bir şey yapıyordu.";
            }
        }
    }
}
