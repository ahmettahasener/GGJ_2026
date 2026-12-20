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
        /// <summary>True once they have lived in the tower (the journal lists only these).</summary>
        public bool admitted;
        /// <summary>The day they died or were sent out (0 while still here).</summary>
        public int leftDay;

        public bool IsResident => status == NpcStatus.InTower || status == NpcStatus.OnDutyOutside;

        public int DaysInTower(int currentDay) => IsResident ? currentDay - arrivalDay : 0;
    }

    /// <summary>How a guest was answered on the radio.</summary>
    public enum RadioAnswer
    {
        Invited,
        Directed,
        Cut
    }

    /// <summary>Someone who will knock on a given day (invited, or coming back after being turned away).</summary>
    [Serializable]
    public class PendingVisit
    {
        public string id;
        public int dueDay;
        /// <summary>True if the player invited them; false if they show up on their own.</summary>
        public bool invited;
        /// <summary>True if they were sent elsewhere or cut off and still came (they say so at the door).</summary>
        public bool returning;
        /// <summary>True if this is the Echo wearing someone the player already turned away.</summary>
        public bool impostor;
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
        /// <summary>Everyone who will knock on a later day. Several can be due on the same day.</summary>
        public List<PendingVisit> pendingVisits = new List<PendingVisit>();
        /// <summary>Facts said aloud on the radio (the Echo hears them all): "npcId:key".</summary>
        public List<string> broadcastFacts = new List<string>();
        /// <summary>Suspicious things the player saw a resident do: "npcId:behaviour".</summary>
        public List<string> sightings = new List<string>();
        /// <summary>Which guest is secretly the Echo this run (chosen at the start).</summary>
        public string echoId;
        /// <summary>Guests in the order they reach out to the tower (shuffled per run).</summary>
        public List<string> visitorQueue = new List<string>();
        /// <summary>Guests who already called or knocked (they do not come again).</summary>
        public List<string> contacted = new List<string>();
        public List<NpcRecord> npcs = new List<NpcRecord>();
        public List<string> flags = new List<string>();
        /// <summary>The operator's notebook: "id|day|kind|text" (see Journal).</summary>
        public List<string> journal = new List<string>();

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
            record.admitted = true;
            record.leftDay = 0;
            return record;
        }

        public void Expel(string id)
        {
            NpcRecord record = Get(id);
            if (record == null || !record.IsResident) return;
            record.status = NpcStatus.Expelled;
            record.leftDay = day;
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
            record.leftDay = day;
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

        /// <summary>
        /// Records the radio answer. Invited guests knock the next day. A guest who was sent elsewhere
        /// or cut off may still find the tower two days later, and then the player cannot tell whether
        /// it is them or the Echo wearing their voice.
        /// </summary>
        public void AnswerRadio(string id, RadioAnswer answer, bool comesBackAnyway)
        {
            if (string.IsNullOrEmpty(id)) return;
            MarkContacted(id);
            broadcastFacts.Add(id + ":radio.call");
            pendingVisits.RemoveAll(v => v.id == id);
            if (answer == RadioAnswer.Invited)
            {
                pendingVisits.Add(new PendingVisit { id = id, dueDay = day + 1, invited = true });
            }
            else if (comesBackAnyway)
            {
                pendingVisits.Add(new PendingVisit { id = id, dueDay = day + 2, invited = false, returning = true });
            }
        }

        /// <summary>Visits due today or overdue, oldest first. They stay queued until <see cref="ResolveVisit"/>.</summary>
        public List<PendingVisit> VisitsDue() => pendingVisits.Where(v => v.dueDay <= day).OrderBy(v => v.dueDay).ToList();

        public bool HasVisitsDue => pendingVisits.Any(v => v.dueDay <= day);

        /// <summary>
        /// From day 2 nobody gets a quiet day: if no one is due at the door, a stranger who never
        /// called walks up out of the storm; sometimes a second one too. Who it is comes from the
        /// run's shuffled queue, so each run meets different people on different days. When the queue
        /// is empty, someone the player turned away comes back, and it may not be them.
        /// </summary>
        public void PlanWalkUps(Random random, float secondChance = 0.35f)
        {
            if (day < 2) return;
            int due = pendingVisits.Count(v => v.dueDay <= day);
            int wanted = due == 0 ? 1 : 0;
            if (day >= 3 && random.NextDouble() < secondChance) wanted++;
            for (int i = 0; i < wanted; i++)
            {
                string next = NextVisitor();
                if (next != null)
                {
                    MarkContacted(next);
                    pendingVisits.Add(new PendingVisit { id = next, dueDay = day, invited = false });
                    continue;
                }

                // Nobody new left: a face from before, turned away and back again.
                List<string> turnedAway = contacted.Where(id => !pendingVisits.Any(v => v.id == id)
                    && (Get(id) == null || Get(id).status == NpcStatus.Rejected || Get(id).status == NpcStatus.Expelled)).ToList();
                if (turnedAway.Count == 0) return;
                string back = turnedAway[random.Next(turnedAway.Count)];
                pendingVisits.Add(new PendingVisit { id = back, dueDay = day, invited = false, returning = true, impostor = random.NextDouble() < 0.6 });
            }
        }

        public void ResolveVisit(string id) => pendingVisits.RemoveAll(v => v.id == id);

        public bool WasBroadcast(string id, string key) => broadcastFacts.Contains(id + ":" + key);

        public void AddSighting(string id, string behaviour)
        {
            string entry = id + ":" + behaviour;
            if (!sightings.Contains(entry)) sightings.Add(entry);
        }

        public bool HasSighting(string id, string behaviour) => sightings.Contains(id + ":" + behaviour);

        public IEnumerable<string> SightingsOf(string id) =>
            sightings.Where(s => s.StartsWith(id + ":")).Select(s => s.Substring(id.Length + 1));

        public bool IsEchoId(string id) => !string.IsNullOrEmpty(id) && id == echoId;

        public bool HasFlag(string flag) => flags.Contains(flag);

        public void SetFlag(string flag)
        {
            if (!flags.Contains(flag)) flags.Add(flag);
        }

        public void ClearFlag(string flag) => flags.Remove(flag);
    }
}
