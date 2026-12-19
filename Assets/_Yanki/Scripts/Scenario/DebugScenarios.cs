using System.Collections.Generic;
using System.Linq;
using Yanki.Core;

namespace Yanki.Scenario
{
    /// <summary>
    /// Test shortcuts to the big story moments. Each one builds the world that leads to it from
    /// scratch (day, who is in the tower, who is the Echo, who was turned away), reloads the
    /// scene so nothing of the current run is left, and starts there. Some run the real day
    /// script (the moment comes out of it naturally); the scares run on their own.
    /// </summary>
    public static class DebugScenarios
    {
        public class Entry
        {
            public string id;
            public string title;
            public System.Func<WorldState> build;
        }

        public static readonly IReadOnlyList<Entry> All = new List<Entry>
        {
            new Entry { id = "sheriff_death", title = "Şerifin ölümü ve Yankı'nın baskını (5. gün, kule boş)", build = () => NewWorld(5) },
            new Entry { id = "echo_tower_kill", title = "Kılık değiştirmiş Yankı kulede bizi öldürür (9. gün)", build = EchoAlone },
            new Entry { id = "scare_blackout", title = "Korku: karartmada uzun gölge (3. gün)", build = () => NewWorld(3) },
            new Entry { id = "scare_binocular", title = "Korku: dürbünde geyik ve Yankı (4. gün)", build = () => NewWorld(4) },
            new Entry { id = "scare_treefigure", title = "Korku: ağaçların arasında gölge", build = () => NewWorld(3) },
            new Entry { id = "scare_glass", title = "Korku: misafirhane camı kırılır, Yankı avlar", build = () => NewWorld(5) },
            new Entry { id = "happy_ending", title = "Mutlu son (10. gün)", build = HappyEnding },
            new Entry { id = "echo_kills_npc", title = "Yankı kulede birini öldürür ve sonrası (7. gün)", build = EchoKillsResident },
            new Entry { id = "npc_expels_player", title = "Kandırılmış biri bizi dışarı atar (9. gün)", build = ExpelPlayer },
            new Entry { id = "npc_expels_npc", title = "Biri diğerini dışarı attırır (9. gün)", build = ExpelOther },
            new Entry { id = "axe_chase", title = "Teknisyenin baltalı kovalaması (6. gün)", build = AxeChase },
        };

        public static void Start(Entry entry)
        {
            WorldState world = entry.build();
            SessionBoot.Restart(world, entry.id);
        }

        // ------------------------------------------------------------------ worlds

        private static WorldState NewWorld(int day)
        {
            var world = new WorldState { day = day };
            GameFlowManager.CastRun(world, 7);
            return world;
        }

        private static string Guest(WorldState world, int index) => world.visitorQueue[index % world.visitorQueue.Count];

        private static void Resident(WorldState world, string id, bool echo, int arrivalDay)
        {
            NpcRecord record = world.AddResident(id, echo);
            record.arrivalDay = arrivalDay;
            world.MarkContacted(id);
            if (echo) world.echoId = id;
        }

        /// <summary>The Echo is somebody who was turned away long ago (so nobody inside is it).</summary>
        private static void EchoOutside(WorldState world, string id)
        {
            world.echoId = id;
            world.Reject(id, true);
            world.MarkContacted(id);
        }

        private static WorldState EchoAlone()
        {
            WorldState world = NewWorld(9);
            Resident(world, Guest(world, 0), true, 5);
            return world;
        }

        private static WorldState HappyEnding()
        {
            WorldState world = NewWorld(10);
            EchoOutside(world, Guest(world, 0));
            Resident(world, Guest(world, 1), false, 3);
            Resident(world, Guest(world, 2), false, 5);
            return world;
        }

        private static WorldState EchoKillsResident()
        {
            WorldState world = NewWorld(7);
            Resident(world, Guest(world, 0), true, 3);
            Resident(world, Guest(world, 1), false, 4);
            Resident(world, Guest(world, 2), false, 5);
            return world;
        }

        private static WorldState ExpelPlayer()
        {
            WorldState world = NewWorld(9);
            Resident(world, Guest(world, 0), true, 5);
            Resident(world, Guest(world, 1), false, 6);
            return world;
        }

        private static WorldState ExpelOther()
        {
            WorldState world = NewWorld(9);
            EchoOutside(world, Guest(world, 0));
            Resident(world, Guest(world, 1), false, 4);
            Resident(world, Guest(world, 2), false, 6);
            return world;
        }

        private static WorldState AxeChase()
        {
            WorldState world = NewWorld(6);
            string left = Guest(world, 1);
            world.Reject(left, false);
            world.MarkContacted(left);
            world.SetFlag("turnedAway:" + left);
            world.SetFlag("turnedAwayDay:5");
            world.SetFlag("lastTurnedAway:" + left);
            EchoOutside(world, Guest(world, 0));
            return world;
        }

        public static Entry Find(string id) => All.FirstOrDefault(e => e.id == id);
    }
}
