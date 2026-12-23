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
            new Entry { id = "expel_now", title = "Test: kovulma sahnesi doğrudan (9. gün)", build = ExpelPlayer },
            new Entry { id = "peek_pose", title = "Test: teknisyen kuzey penceresinde bekler", build = () => NewWorld(3) },
            new Entry { id = "wake_face", title = "Test: kapı açık uyunca yatağın başında yüz (4. gün)", build = ThreeInside },
            new Entry { id = "corner_scare", title = "Test: köşede bekleyen kişi (4. gün)", build = ThreeInside },
            new Entry { id = "radio_knock", title = "Test: telsiz odası kapısı çalınır (4. gün)", build = ThreeInside },
            new Entry { id = "chat_test", title = "Test: iki kişi konuşur, oyuncu yaklaşır (4. gün)", build = ThreeInside },
            new Entry { id = "axe_door", title = "Test: kapı teknisyenin 1 m önünde kapanır", build = AxeChase },
            new Entry { id = "evening_lineup", title = "Akşam sorgusu: kamera karşısında sıra (5. gün, 3 kişi)", build = ThreeInside },
            new Entry { id = "morning_accusation", title = "Sabah suçlaması telsiz odası kapısında (5. gün)", build = ThreeInside },
            new Entry { id = "ignored_demand", title = "Dinlenmeyen uyarının sonucu (6. gün)", build = IgnoredDemand },
            new Entry { id = "full_tower", title = "Kule dolu: beşinci kişi kapıda (6. gün)", build = FullTower },
            new Entry { id = "radio_aftermath", title = "Telsizden sonra biri koşarak gelir (5. gün)", build = ThreeInside },
            new Entry { id = "tech_window", title = "Teknik servisçi telsiz odası penceresinde (6. gün)", build = TechInside },
            new Entry { id = "tech_window_day3", title = "Uyanınca teknik servisçi pencerede (3. gün)", build = () => NewWorld(3) },
            new Entry { id = "bed_window_day5", title = "Yatmadan önce arka camda Yankı (5. gün)", build = ThreeInside },
            new Entry { id = "body_wardrobe", title = "Kayıp kişi gardıropta bulunur (7. gün)", build = EchoKillsResident },
            new Entry { id = "roof_duty", title = "Çatıya giden çığlık atar, sonra kapıya gelir (9. gün)", build = ExpelOther },
            new Entry { id = "bigman_door", title = "İri adam giriş kapısında, kapıyı zorlar (3. gün)", build = () => { WorldState w = NewWorld(3); Resident(w, Guest(w, 0), false, 2); return w; } },
            new Entry { id = "alone_chore", title = "Sigortaya yalnız gitmek (3. gün)", build = AloneChore },
            new Entry { id = "unease", title = "Boş anlarda tedirginlik olayları (4. gün)", build = ThreeInside },
            // The real day scripts, from the morning, for the autopilot and quick checks.
            new Entry { id = "day_2", title = "Gerçek gün: 2. gün", build = () => NewWorld(2) },
            new Entry { id = "day_3", title = "Gerçek gün: 3. gün", build = () => NewWorld(3) },
            new Entry { id = "day_4", title = "Gerçek gün: 4. gün", build = () => { WorldState w = ThreeInside(); w.day = 4; return w; } },
            new Entry { id = "day_5", title = "Gerçek gün: 5. gün", build = ThreeInside },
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

        private static WorldState ThreeInside()
        {
            WorldState world = NewWorld(5);
            Resident(world, Guest(world, 0), true, 3);
            Resident(world, Guest(world, 1), false, 3);
            Resident(world, Guest(world, 2), false, 4);
            return world;
        }

        private static WorldState IgnoredDemand()
        {
            WorldState world = ThreeInside();
            world.day = 6;
            world.SetFlag("demanded:" + Guest(world, 1) + ":" + Guest(world, 0) + ":5");
            return world;
        }

        private static WorldState FullTower()
        {
            WorldState world = NewWorld(6);
            Resident(world, Guest(world, 0), true, 2);
            Resident(world, Guest(world, 1), false, 3);
            Resident(world, Guest(world, 2), false, 4);
            Resident(world, Guest(world, 3), false, 5);
            return world;
        }

        private static WorldState TechInside()
        {
            WorldState world = NewWorld(6);
            Resident(world, Guest(world, 0), true, 3);
            if (world.Get("technician") == null || !world.Get("technician").IsResident) Resident(world, "technician", false, 4);
            return world;
        }

        private static WorldState AloneChore()
        {
            WorldState world = NewWorld(3);
            Resident(world, Guest(world, 0), false, 2);
            return world;
        }

        public static Entry Find(string id) => All.FirstOrDefault(e => e.id == id);
    }
}
