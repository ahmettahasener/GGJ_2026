using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Yanki.World;

namespace Yanki.Scenario
{
    /// <summary>
    /// What two residents say when they stand together and talk. About the operator (behind their
    /// back: overheard from the next room, it stops the moment they notice the player), or between
    /// themselves (home, the cold, the radio, the others). Each exchange is used once a run, so
    /// nobody repeats anybody. The Echo's half of an exchange is only slightly off: a question
    /// answered a beat too precisely, a detail nobody else noticed.
    /// </summary>
    public abstract partial class StoryDay
    {
        private static readonly HashSet<int> chatUsed = new HashSet<int>();

        // Each exchange: lines alternate first, second, first, second...
        private static readonly string[][] AboutPlayer =
        {
            new[] { "Operatör yine telsizin başında. Saatlerdir.", "Bir şey duymuş olmalı. Ya da duymamış, onu bekliyor.", "Bize söylemez ama. Hiçbir şeyi söylemiyor." },
            new[] { "Sence bize güveniyor mu?", "Kapıyı açtı, değil mi? Açmasa ölmüştük.", "Açtı ama her gece kafa sayıyor. Gördüm." },
            new[] { "Dün gece koridorda yürüdüğünü duydum. Kapı kapı dinliyordu.", "Korkuyor. Herkes korkuyor.", "Korkan insan gibi yürümüyordu ama." },
            new[] { "Sorgu dediği şey... sorguda neye bakıyor sence?", "Gözlere. Ellere. Bir de nefese.", "Nefese mi? Herkes nefes alıyor." },
            new[] { "Ona bir şey söyleyecektim ama vazgeçtim.", "Neden?", "Yanlış anlarsa beni kapı dışarı eder. Dışarısı ölüm." },
            new[] { "Operatör yalnız kalınca kendi kendine konuşuyor.", "Bu kulede yalnız kalan herkes konuşur.", "Cevap verildiğini duydum ama." },
        };

        private static readonly string[][] AboutPlayerEchoTurn =
        {
            // The second speaker is the Echo: a little too exact.
            new[] { "Operatör kaç gündür uyumuyor sence?", "Üç gece. Sağ gözü dün akşamdan beri seğiriyor.", "...Bunu nereden biliyorsun?" },
            new[] { "Bizi neden içeri aldı sence?", "Yalnız kalmamak için. İnsanlar yalnız kalınca çabuk bozulur.", "Bozulur mu? Ne demek bozulur?" },
            new[] { "Operatörün ailesi var mı, biliyor musun?", "Masada bir fotoğraf var. Ters çevrilmiş. Her sabah düzeltiyor, her akşam yine ters.", "Ben hiç fark etmedim." },
        };

        private static readonly string[][] Between =
        {
            new[] { "Ayakların hâlâ buz gibi mi?", "Hissetmiyorum artık. Bu iyiye işaret değil, değil mi?", "Sobaya yaklaş. Uzat şunları." },
            new[] { "Evde kimse seni bekliyor mu?", "Bir kedi. Komşuya bıraktım. Üç günlük mama koymuştum.", "Üç gün geçti ama." },
            new[] { "Telsizden ses gelince irkiliyorum.", "Ben de. Gelmeyince daha çok irkiliyorum ama.", "Haklısın. Sessizlik daha kötü." },
            new[] { "Şu kar dinecek mi sence?", "Bu mevsim? Haftalarca sürer.", "Haftalarca burada kalamayız." },
            new[] { "Konservelerden kaç tane kaldı biliyor musun?", "Saydım. Çok değil.", "Kimseye söyleme. Panik çıkmasın." },
            new[] { "Gece pencereden bir ışık gördüm. Ormanda.", "Fener mi?", "Fener gibi değildi. Yanıp sönmüyordu, bakıyordu." },
            new[] { "Kasabadakiler bizi arar mı sence?", "Yollar açılınca. Belki.", "Belki. Hep belki." },
        };

        private static readonly string[][] BetweenAboutOther =
        {
            // {third} is someone not in the conversation.
            new[] { "{third} bugün hiç yemek yemedi. Fark ettin mi?", "Midesi bulanıyormuş.", "Dün de bulanıyordu. Önceki gün de." },
            new[] { "{third} ile konuştun mu? Garip davranıyor.", "Hepimiz garip davranıyoruz.", "Onunki başka. Gözünü kırpmıyor." },
            new[] { "{third} gece yatağında değildi.", "Tuvalete kalkmıştır.", "İki saat boyunca mı?" },
            new[] { "{third}'a güveniyor musun?", "Kimseye güvenmiyorum. Sana da.", "Dürüstsün en azından." },
        };

        // Two who do not get on (one accused the other, or they just grate): short, sharp.
        private static readonly string[][] Hostile =
        {
            new[] { "Benim yatağıma oturma.", "Senin yatağın mı? Burada kimsenin bir şeyi yok.", "Benim olan bir şey varsa o yatak. Kalk." },
            new[] { "Dün gece kapını kilitledin.", "Evet. Kilitledim.", "Kimden korkuyorsun? ...Benden mi?" },
            new[] { "Operatöre benim hakkımda ne söyledin?", "Bir şey söylemedim.", "Bana bakarken bir şey söylemiş gibi bakıyordu." },
            new[] { "Konuşma benimle.", "Ben sadece—", "Konuşma dedim." },
            new[] { "Senin hikâyen her gün biraz değişiyor, biliyor musun?", "Herkesinki değişir. Yorgunuz.", "Benimki değişmiyor." },
            new[] { "Yemeğini neden hiç bitirmiyorsun?", "Aç değilim.", "Kimse bu kadar uzun aç kalmadan duramaz." },
        };

        // Two who lean on each other.
        private static readonly string[][] Friendly =
        {
            new[] { "Uyudun mu biraz?", "Bir saat kadar. Sen nöbet tuttun, değil mi?", "Biri tutmalıydı. Bu gece sen tut, ben yatarım." },
            new[] { "Elin titriyor.", "Soğuktan.", "Ver bakayım. ...Soğuktan değil bu." },
            new[] { "Buradan çıkınca ilk ne yapacaksın?", "Sıcak bir duş. Saatlerce.", "Ben bir daha karı görmek istemiyorum. Hiç." },
            new[] { "Bir şey olursa yanımda dur, olur mu?", "Dururum.", "Söz mü?", "Söz." },
            new[] { "Sana bir şey söyleyeceğim ama gülme.", "Gülmem.", "Rüyamda bu kuleyi gördüm. Gelmeden önce." },
        };

        // The day after a body: what is left of the morning.
        private static readonly string[][] AfterDeath =
        {
            new[] { "Dün geceki çığlığı duydun mu?", "Duymadım. Uyuyordum.", "Uyuyor muydun gerçekten? Yatağın boştu." },
            new[] { "Kimin yaptığını düşünüyorsun?", "Burada olmayan biri.", "Burada olmayan kimse yok ki." },
            new[] { "Kanı temizlemedi kimse.", "Ben ona dokunmam.", "Ben de. Orada öylece duruyor işte." },
            new[] { "Bu gece sıra kimde sence?", "Öyle konuşma.", "Ama düşünüyorsun. Ben de düşünüyorum." },
            new[] { "Operatör bir şey biliyor. Ceset bulunca hiç şaşırmadı.", "Şaşırmayı unutmuştur. Ben de unutuyorum.", "Bu daha kötü." },
        };

        // Someone went off by themselves today ({third}).
        private static readonly string[][] AboutMissing =
        {
            new[] { "{third} bugün bir saat kayboldu.", "Aşağıdaydı galiba.", "Aşağıda ne işi var? Orada ışık bile yok." },
            new[] { "{third} döndüğünde üstü tozluydu.", "Bodrum toz dolu.", "Bodruma inmediğini söyledi ama." },
            new[] { "{third}'ı küçük odada buldular. Yatakta oturuyormuş. Karanlıkta.", "Dinleniyordur.", "Gözleri açıkmış." },
        };

        // The Echo, second in the exchange, gives itself away by a hair.
        private static readonly string[][] EchoSlip =
        {
            new[] { "Dün bana ne demiştin? Unuttum.", "\"Sabah olsun yeter. Sadece sabah olsun.\"", "...Ben bunu sana demedim. Kendi kendime söylemiştim." },
            new[] { "{third} nerede?", "Merdivende. Sola dönüyor. Duruyor. Şimdi oturdu.", "Buradan nasıl görüyorsun onu?" },
            new[] { "Çocukken nerede oturuyordun?", "Bir evde. Penceresi olan.", "Hangi şehir yani?", "...Penceresi olan bir evde." },
            new[] { "Üşüyor musun?", "Evet. Üşüyorum. [Ellerini ovuşturur, biraz geç.]", "Ellerin hiç kızarmamış ama." },
            new[] { "Adın neydi senin, tam olarak? Soyadın?", "Herkes beni ilk adımla çağırır.", "Ben soyadını sordum." },
        };

        /// <summary>-1 at odds, 0 nothing much, 1 close. Accusations between them make it worse.</summary>
        private int Stance(string a, string b)
        {
            if (World.flags.Any(f => f.StartsWith("accused:" + a + ":" + b + ":") || f.StartsWith("accused:" + b + ":" + a + ":"))) return -1;
            string pair = string.CompareOrdinal(a, b) < 0 ? a + b : b + a;
            int bias = (int)(Dialogue.DialogueText.StableHash(pair + "stance") % 3) - 1;
            // Days wear people down: from day four, the neutral ones tip towards odds now and then.
            if (bias == 0 && World.day >= 4 && Random.value < 0.4f) return -1;
            return bias;
        }

        private string MissingToday(string not1, string not2)
        {
            string prefix = "event:missing:";
            foreach (string flag in World.flags)
            {
                if (!flag.StartsWith(prefix) || !flag.EndsWith(":" + World.day)) continue;
                string id = flag.Split(':')[2];
                if (id != not1 && id != not2 && Residents.Contains(id)) return id;
            }
            return null;
        }

        private static readonly HashSet<string> mutterUsed = new HashSet<string>();

        // Said to nobody. Fine / worn down; the Echo's own are a shade off (it talks like someone
        // rehearsing, or about the others as things).
        private static readonly string[] MutterCalm =
        {
            "[Kendi kendine] Üç gün dedi. Yollar üç günde açılır dedi.",
            "[Mırıldanır] Ocağı kapattım mı? Kapattım. Kapattım herhalde.",
            "[Fısıltıyla] Bir, iki, üç, dört... Hepsi burada. Tamam.",
            "[Kendi kendine] Annem olsa şimdi çorba yapardı. Mercimek.",
            "[İç çeker] Sabah olsun yeter. Sadece sabah olsun."
        };

        private static readonly string[] MutterWorn =
        {
            "[Kendi kendine] Uyumayacağım. Uyursam yerime geçer.",
            "[Fısıltıyla] Duvarın içinde bir şey yürüyor. Duyuyorum. Herkes duymuyor mu?",
            "[Mırıldanır] Yüzüm... yüzüm benim yüzüm mü hâlâ? Aynaya bakmamak lazım.",
            "[Kendi kendine, gülerek] Kapıyı açarsan girer. Açmazsan da girer. Ha ha.",
            "[Fısıltıyla] Adımı unuttum bir an. Bir anlığına. Sonra geldi.",
            "[Kendi kendine] Herkes bana bakıyor. Bakmıyorlar. Bakıyorlar."
        };

        private static readonly string[] MutterEcho =
        {
            "[Kendi kendine] Merhaba. Merhaba. Merhaba. [Her seferinde biraz daha sıcak.]",
            "[Mırıldanır] Ellerini ovuştur. Üşüyormuş gibi. Evet, böyle.",
            "[Fısıltıyla] Operatör yorgun. Yorgun olan dinlemez.",
            "[Kendi kendine] Kahkaha. Kısa. Sonra sus. [Kısa bir kahkaha.]"
        };

        private static readonly string[] MutterEchoWorn =
        {
            "[Fısıltıyla] Az kaldı. Bir kişi daha. Sonra sessizlik.",
            "[Kendi kendine] Onların sesi çok güzel. Hepsini saklıyorum."
        };

        /// <summary>A line said to nobody, or null (nothing new to say).</summary>
        private string WriteMutter(string id, int worn)
        {
            string[] pool;
            bool echo = IsEcho(id);
            // The Echo mostly mutters like everyone else; its own lines are rare.
            if (echo && Random.value < (worn > 0 ? 0.35f : 0.2f)) pool = worn > 0 ? MutterEchoWorn : MutterEcho;
            else pool = worn > 0 && Random.value < 0.7f ? MutterWorn : MutterCalm;
            var free = pool.Where(l => !mutterUsed.Contains(l)).ToList();
            if (free.Count == 0) return null;
            string line = free[Random.Range(0, free.Count)];
            mutterUsed.Add(line);
            return line;
        }

        /// <summary>
        /// From day 7 one or two of them start to fray (from day 9 more so): never only the Echo,
        /// and not always the same people, so it gives nothing away by itself.
        /// </summary>
        private void AssignUnravel()
        {
            if (Cast == null) return;
            List<string> people = Residents;
            int day = World.day;
            int count = day >= 9 ? 2 : day >= 7 ? 1 : 0;
            var order = people.OrderBy(id => Dialogue.DialogueText.StableHash(id + "unravel" + day)).ToList();
            for (int i = 0; i < order.Count; i++)
            {
                GameObject body = Cast.Body(order[i]);
                var brain = body != null ? body.GetComponent<ResidentBrain>() : null;
                if (brain != null) brain.Unravel = i < count ? (day >= 9 ? 2 : 1) : 0;
            }
        }

        /// <summary>The lines for a chat between two residents, or null (they just talk with their hands).</summary>
        private ResidentBrain.ChatScript WriteChat(string first, string second)
        {
            if (World == null) return null;
            List<string> residents = Residents;
            string third = residents.Where(r => r != first && r != second).OrderBy(_ => Random.value).FirstOrDefault();
            bool aboutPlayer = Random.value < (World.day >= 4 ? 0.5f : 0.3f);

            string[] lines = null;
            bool echoSecond = IsEcho(second) && World.day >= 3;
            // What happened first: a body yesterday, someone gone off today, then who they are to each other.
            if (!aboutPlayer)
            {
                string missing = MissingToday(first, second);
                if (World.HasFlag("death:" + (World.day - 1)) && Witnessed(first, World.day - 1) && Witnessed(second, World.day - 1)
                    && Random.value < 0.5f) lines = Take(AfterDeath, 400);
                if (lines == null && missing != null && Random.value < 0.6f)
                {
                    lines = Take(AboutMissing, 500);
                    if (lines != null) third = missing;
                }
                if (lines == null && echoSecond && Random.value < 0.3f) lines = Take(EchoSlip, 600);
                if (lines == null)
                {
                    int stance = Stance(first, second);
                    if (stance < 0 && Random.value < 0.7f) lines = Take(Hostile, 700);
                    else if (stance > 0 && Random.value < 0.6f) lines = Take(Friendly, 800);
                }
            }
            if (aboutPlayer)
            {
                if (echoSecond && Random.value < 0.5f) lines = Take(AboutPlayerEchoTurn, 100);
                if (lines == null) lines = Take(AboutPlayer, 0);
            }
            if (lines == null)
            {
                aboutPlayer = false;
                if (third != null && Random.value < 0.45f) lines = Take(BetweenAboutOther, 200);
                if (lines == null) lines = Take(Between, 300);
            }
            if (lines == null) return null;

            string thirdName = third != null ? Name(third) : "Öteki";
            var script = new ResidentBrain.ChatScript
            {
                lines = lines.Select(l => l.Replace("{third}", thirdName)).ToArray(),
                bySecond = lines.Select((_, i) => i % 2 == 1).ToArray(),
                aboutPlayer = aboutPlayer,
                firstName = Name(first),
                secondName = Name(second)
            };
            return script;
        }

        /// <summary>An exchange from the pool nobody has said yet this run (null when all are used).</summary>
        private static string[] Take(string[][] pool, int key)
        {
            var free = Enumerable.Range(0, pool.Length).Where(i => !chatUsed.Contains(key + i)).ToList();
            if (free.Count == 0) return null;
            int pick = free[Random.Range(0, free.Count)];
            chatUsed.Add(key + pick);
            return pool[pick];
        }
    }
}
