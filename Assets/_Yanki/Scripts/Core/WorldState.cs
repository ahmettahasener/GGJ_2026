using System;
using System.Collections.Generic;
using System.Linq;

namespace Yanki.Core
{
    public enum NpcStatus
    {
        InTower,        // Lives in the tower and is inside
        OnDutyOutside,  // Lives in the tower but is outside on a duty (roof, wood, supplies)
        Expelled,       // Player sent them away
        Rejected,       // Player never let them in
        Dead,
        Gone            // Left on their own
    }

    [Serializable]
    public class NpcRecord
    {
        public string id;
        public bool isEcho;
        public int arrivalDay;
        public NpcStatus status;
        /// <summary>0 trust, 1 uneasy, 2 suspicious (toward the player).</summary>
        public int suspicion;
        /// <summary>How many story parts (story.1..3) the player has heard.</summary>
        public int storyHeard;

        public bool IsResident => status == NpcStatus.InTower || status == NpcStatus.OnDutyOutside;

        public int DaysInTower(int currentDay) => IsResident ? currentDay - arrivalDay : 0;
    }

    /// <summary>
    /// Single source of truth for the run. Pure data, no Unity dependencies,
    /// so the rule checks in DeathPolicy can be unit tested.
    /// </summary>
    [Serializable]
    public class WorldState
    {
        public int day = 1;
        public bool sheriffAlive = true;
        public int expelledCount;
        public int deathsCausedCount;
        public string invitedNpcId;
        /// <summary>Which guest is secretly the Echo this run (chosen at the start).</summary>
        public string echoId;
        /// <summary>Guests in the order they reach out to the tower (shuffled per run).</summary>
        public List<string> visitorQueue = new List<string>();
        /// <summary>Guests who already called or knocked (they do not come again).</summary>
        public List<string> contacted = new List<string>();
        public List<NpcRecord> npcs = new List<NpcRecord>();
        public List<string> flags = new List<string>();

        public IEnumerable<NpcRecord> Residents => npcs.Where(n => n.IsResident);

        public int ResidentCount => npcs.Count(n => n.IsResident);

        /// <summary>The resident who is secretly the Echo, or null.</summary>
        public NpcRecord Echo => npcs.FirstOrDefault(n => n.isEcho && n.IsResident);

        public NpcRecord Get(string id) => npcs.FirstOrDefault(n => n.id == id);

        public NpcRecord AddResident(string id, bool isEcho)
        {
            NpcRecord record = Get(id);
            if (record == null)
            {
                record = new NpcRecord { id = id };
                npcs.Add(record);
            }

            record.isEcho = isEcho;
            record.arrivalDay = day;
            record.status = NpcStatus.InTower;
            return record;
        }

        public void Expel(string id)
        {
            NpcRecord record = Get(id);
            if (record == null || !record.IsResident) return;
            record.status = NpcStatus.Expelled;
            if (!record.isEcho) expelledCount++;
        }

        public void Reject(string id, bool isEcho)
        {
            NpcRecord record = Get(id) ?? new NpcRecord { id = id };
            if (!npcs.Contains(record)) npcs.Add(record);
            record.isEcho = isEcho;
            record.status = NpcStatus.Rejected;
        }

        /// <param name="causedByPlayer">True if the player's choice (rejecting, expelling) led to the death.</param>
        public void MarkDead(string id, bool causedByPlayer)
        {
            NpcRecord record = Get(id) ?? new NpcRecord { id = id };
            if (!npcs.Contains(record)) npcs.Add(record);
            record.status = NpcStatus.Dead;
            if (causedByPlayer && !record.isEcho) deathsCausedCount++;
        }

        /// <summary>Next guest who has not reached out yet, or null.</summary>
        public string NextVisitor()
        {
            foreach (string id in visitorQueue)
            {
                if (!contacted.Contains(id)) return id;
            }

            return null;
        }

        public void MarkContacted(string id)
        {
            if (!string.IsNullOrEmpty(id) && !contacted.Contains(id)) contacted.Add(id);
        }

        public bool IsEchoId(string id) => !string.IsNullOrEmpty(id) && id == echoId;

        public bool HasFlag(string flag) => flags.Contains(flag);

        public void SetFlag(string flag)
        {
            if (!flags.Contains(flag)) flags.Add(flag);
        }

        public void ClearFlag(string flag) => flags.Remove(flag);
    }
}
