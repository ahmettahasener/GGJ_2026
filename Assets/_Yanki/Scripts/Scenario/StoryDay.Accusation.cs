using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Yanki.Core;
using Yanki.Dialogue;

namespace Yanki.Scenario
{
    /// <summary>
    /// What the residents accuse each other of, and how they answer. Each accusation has a topic
    /// (breath, the cold, the night, the radio...) chosen from what the accused was seen doing and
    /// from what the accuser is the kind of person to notice. A person accuses plainly and can
    /// say what they saw; the Echo accuses in a way that confuses and still leaves a doubt. A
    /// person defends with something that can be checked; the Echo defends smoothly and, now and
    /// then, lets slip a detail that does not match its own story.
    /// </summary>
    public abstract partial class StoryDay
    {
        private sealed class Topic
        {
            public string[] accuse, accuseEcho, defend, defendEcho, proofAccuser, proofAccuserEcho, proofAccused, proofAccusedEcho;
            public string question;
        }

        private static readonly Dictionary<string, Topic> Topics = new Dictionary<string, Topic>
        {
            { "breath", new Topic {
                question = "nefesi",
                accuse = new[] { "{t} dışarıdan döndüğünde kapıda durdu, konuştu. Nefesinden buhar çıkmadı. Ben dikkat ettim. Sen etmedin.",
                                 "Soğukta {t} ile yan yana durdum. Benim nefesim bulut gibiydi. Onunki... hiç." },
                accuseEcho = new[] { "Nefes. {t} ile ilgili. Dün kapıda... ya da bu sabah. Buhar yoktu. Ya da vardı da ben görmedim. Sen bak. Bu gece sen bak." },
                defend = new[] { "Nefesim mi? Bütün gün sobanın dibindeydim, dışarı çıkmadım ki buhar çıksın! {a} ne gördüğünü sanıyor?" },
                defendEcho = new[] { "Nefes alıyorum. Bak. [Nefes verir. Oda sıcak; hiçbir şey görmüyorsun.] Gördün mü? Ben hep nefes alırım." },
                proofAccuser = new[] { "Kapının önündeydi, eksi yirmide. Benim nefesim bulut gibiydi, onunki yoktu. Yemin ederim gördüm." },
                proofAccuserEcho = new[] { "Kanıt mı? Sabah ikisi kapıya çıksın, yan yana dursunlar. Sonra bana anlat." },
                proofAccused = new[] { "Gel. Kapıyı arala, şimdi, dışarı nefes vereyim. [Bekliyor.] Ne duruyorsun? Bak işte." },
                proofAccusedEcho = new[] { "Kanıt istiyorsan yarın sabah dışarı çıkarız. Sen önden." } } },
            { "cold", new Topic {
                question = "üşümemesi",
                accuse = new[] { "{t} hiç üşümüyor. Herkes sobaya sokuluyor, o pencerenin dibinde oturuyor. Parmakları bile kızarmıyor." },
                accuseEcho = new[] { "{t} çok sıcak. Elini tuttum dün. Sıcaktı. İnsan bu soğukta bu kadar sıcak olur mu? Sen bilirsin." },
                defend = new[] { "Üşümek mi? Ben kuzeyde büyüdüm. Üşüdüğümü göstermem, o kadar. {a} benim neye dayanabildiğimi bilmiyor." },
                defendEcho = new[] { "Üşüyorum. Çok üşüyorum. [Ellerini ovuşturur; hareket bir an geç başlıyor.] Gördün mü? Üşüyorum." },
                proofAccuser = new[] { "Bu akşam ellerine bak. Tırnaklarının dibine. Hepimizinki morardı. Onunki pembe." },
                proofAccuserEcho = new[] { "Elini tut. Ben tuttum. Sen de tut. Sonra konuşuruz." },
                proofAccused = new[] { "[Eldivenini çıkarır, parmaklarını uzatır. Uçları kıpkırmızı, çatlamış.] Bu mu üşümeyen el?" },
                proofAccusedEcho = new[] { "[Ellerini uzatır. Bembeyaz, pürüzsüz.] İşte. Soğuk. Herkesinki gibi." } } },
            { "night", new Topic {
                question = "gece kalkması",
                accuse = new[] { "{t} gece kalkıyor. Koridorda yürüyor, sonra ana kapının önünde duruyor. Uzun süre. Ne bekliyor?",
                                 "Gece pencerenin önünde biri vardı. {t}. Dışarıya bakıyordu, alnı cama yapışık. Sabaha kadar." },
                accuseEcho = new[] { "Gece biri kalktı. {t} değildi belki. Ama {t} uyurken yatağına baktım. Boştu. Bir süre. Sonra doluydu. Garip, değil mi?" },
                defend = new[] { "Gece kalktım, evet. Tuvalete. Bu soğukta bir de onun için izin mi alacağım? {a} beni mi izliyor bütün gece? O neden uyumuyor asıl?" },
                defendEcho = new[] { "Gece hiç kalkmam. Hiç. [Bir an düşünür.] Kapının önünde durmak... uyurken mi?" },
                proofAccuser = new[] { "Döşemenin gıcırtısını say. Dokuz adım, durup bekleme, dokuz adım geri. Her gece aynı. Kim yürür böyle?" },
                proofAccuserEcho = new[] { "Bu gece uyuma. Dinle. Kim kalkarsa o." },
                proofAccused = new[] { "Bu gece kapımı dışarıdan kilitle istersen. Ciddiyim. Sabah aç. Ben yine burada olacağım." },
                proofAccusedEcho = new[] { "Kanıt mı? Bu gece benim yanımda uyu. Görürsün." } } },
            { "radio", new Topic {
                question = "telsize gitmesi",
                accuse = new[] { "{t} sen dışarıdayken telsiz odasına girdi. Kapı aralıktı, gördüm. Kulaklığı takmıştı. Biriyle konuşuyordu." },
                accuseEcho = new[] { "Telsizden bir ses geldi dün. {t} gibi konuşuyordu. Ama {t} odadaydı. Ya da değildi. Hangisi daha çok korkutur seni?" },
                defend = new[] { "Telsize baktım, evet! Ailemi aramak istedim. Kimse cevap vermedi. Suç mu bu? {a} da bakardı yerimde olsa." },
                defendEcho = new[] { "Telsize hiç dokunmadım. Frekansı sen değiştirdin. Hatırlamıyor musun?" },
                proofAccuser = new[] { "Frekans ayarına bak. Kanal dörtteydi. Sen ikide bırakmıştın, değil mi?" },
                proofAccuserEcho = new[] { "Telsizi bu gece açık bırak. Sesi duyunca anlarsın kimin sesi olduğunu." },
                proofAccused = new[] { "Kimi aradığımı söyleyeyim: kız kardeşimi, Watson Lake'te. Merkeze sorarsın, kayıtlıdır." },
                proofAccusedEcho = new[] { "Kanıt... Telsize bir daha dokunmam. Söz. Sen de dokunma ama." } } },
            { "basement", new Topic {
                question = "bodruma inmesi",
                accuse = new[] { "{t} bodruma iniyor. Tek başına. Jeneratörün yanında durup öylece bakıyor. Sorduğumda 'ses' dedi. Hangi ses?" },
                accuseEcho = new[] { "Bodrumdan çıkan biri vardı. {t} olabilir. Merdivenden çıkarken yüzü bir an başkasıydı. Belki ışıktı." },
                defend = new[] { "Jeneratör tekliyordu, baktım. Başka kim bakacak? {a} mı iniyor oraya? Korkudan yanaşamıyor." },
                defendEcho = new[] { "Bodruma inmedim. Hiç inmedim. [Paçasında taze bir yağ lekesi var.] Neden ineyim ki?" },
                proofAccuser = new[] { "Paçasına bak. Jeneratör yağı. Bugün oraya kimse inmedi; sen hariç. Bir de o." },
                proofAccuserEcho = new[] { "Aşağı in. Yalnız in. Kimi görürsen o." },
                proofAccused = new[] { "Yakıt hortumunu sıktım. Aşağı in, bak: kelepçe yeni. Ben taktım." },
                proofAccusedEcho = new[] { "Aşağı birlikte inelim. Şimdi. Sadece ikimiz." } } },
            { "tracks", new Topic {
                question = "dışarıdaki izler",
                accuse = new[] { "Arka pencerenin altında bot izleri var, ormana doğru. Herkes dışarı çıkmadım dedi. {t} sabah botlarını sobanın yanında kurutuyordu. Islaktı." },
                accuseEcho = new[] { "İzler gördüm. Ormana gidiyor. Geri dönen yok. {t} döndü ama. İz bırakmadan döndü." },
                defend = new[] { "Odun almaya çıktım, evet! Islak bot suç mu oldu? {a} dışarı adım atsa onunki de ıslanır." },
                defendEcho = new[] { "Dışarı çıkmadım. Botlarım ıslak değil. [Botunun altından küçük bir kar parçası düşüp eriyor.]" },
                proofAccuser = new[] { "Gel bak. İzler pencereden başlıyor, kapıdan değil. Biri pencereden çıkmış." },
                proofAccuserEcho = new[] { "İzleri say. Benimkini, seninkini, onunkini. Bir tane fazla." },
                proofAccused = new[] { "Odunlukta yeni kırılmış odunlar var. Kim kırdı sanıyorsun? Git bak." },
                proofAccusedEcho = new[] { "İz bırakmam ben. Hiç bırakmadım. Bunu sen de biliyorsun." } } },
            { "eat", new Topic {
                question = "yemek yememesi",
                accuse = new[] { "{t} yemek yemiyor. Tabağını alıyor, sonra sessizce sobaya atıyor. Ben gördüm. Üç gündür." },
                accuseEcho = new[] { "{t} yemek yerken izledim. Çiğnemiyordu. Yutuyordu. Ya da hiç... Bilmiyorum. Bu gece sen izle." },
                defend = new[] { "Midem kaldırmıyor! Korkudan bir lokma yiyemiyorum. {a} bu halde keyifle yiyebiliyorsa bir de ona sorun." },
                defendEcho = new[] { "Yiyorum. Hep yiyorum. [Gülümser.] En çok da sıcak şeyleri severim." },
                proofAccuser = new[] { "Sobanın külüne bak. İçinde yanmamış fasulye var. Kim yakar yemeği?" },
                proofAccuserEcho = new[] { "Akşam yemeğinde yanına otur. Yeter." },
                proofAccused = new[] { "Bak. [Cebinden yarım bir kurabiye çıkarıp ısırır, zorla yutar.] Midem bulanıyor ama yiyorum. Tamam mı?" },
                proofAccusedEcho = new[] { "Bu akşam önünde yerim. Ne istersen. Her şeyi." } } },
            { "story", new Topic {
                question = "hikâyesinin değişmesi",
                accuse = new[] { "{t} kendi hikâyesini iki kere anlattı. İkincisinde bir yer değişti. Küçük bir yer. İnsan kendi hayatını değiştirerek anlatmaz." },
                accuseEcho = new[] { "{t} çok güzel anlatıyor. Çok. Sanki ezberlemiş. Sanki biri ona anlatmış, o da tekrar ediyor." },
                defend = new[] { "Hikâyem mi değişti? Yorgunum! Günlerdir uyumuyorum, bir yeri karıştırdıysam ne olmuş? {a} hiç yanılmaz mı?" },
                defendEcho = new[] { "Hiç değişmedi. Her seferinde aynı anlatırım. Kelimesi kelimesine." },
                proofAccuser = new[] { "Sor ona: ilk gün ne demişti, bugün ne diyor. Ben aklımda tuttum. Sen de tut." },
                proofAccuserEcho = new[] { "Hikâyesini tekrar anlattır. Sonra bana da anlattır. Aynı mı, bak." },
                proofAccused = new[] { "Sor bana. İstediğin yerden sor. Yanılırsam söylerim, düzeltirim. İnsan düzeltir." },
                proofAccusedEcho = new[] { "Anlatayım. Baştan. Hepsini. Dinle." } } },
            { "voice", new Topic {
                question = "uykusunda konuşması",
                accuse = new[] { "{t} dün gece uykusunda konuştu. Kendi sesiyle değil. Başka birinin sesiyle. Çok net." },
                accuseEcho = new[] { "{t} senin sesinle konuşuyordu dün. Sen mutfaktaydın. 'Kapıyı açma' diyordu. Senin sesinle." },
                defend = new[] { "Uykumda mı? Her gece kâbus görüyorum. Anneme sesleniyorum belki. {a} benim kâbuslarımı mı dinliyor?" },
                defendEcho = new[] { "Uyurken konuşmam. Hiç. [Sesi bir an tizleşir, sonra eski haline döner.] Hiç konuşmam." },
                proofAccuser = new[] { "Bu gece onun yatağının yanında otur. Saat birde başlıyor. Dinle." },
                proofAccuserEcho = new[] { "Sesini dinle. Seninkine benziyor mu? Benziyorsa..." },
                proofAccused = new[] { "Uyurken ağzımı bağla istersen. Gülme, ciddiyim. Yeter ki bu bitsin." },
                proofAccusedEcho = new[] { "Benim sesim bu. [Tonu hiç değişmiyor.] Her zaman bu." } } },
            { "axe", new Topic {
                question = "baltası",
                accuse = new[] { "{t} baltayı yastığının altında saklıyor. Kimden korunuyor? Ya da kime hazırlanıyor?" },
                accuseEcho = new[] { "Balta. {t} ve balta. Dün gece baltayı biledi. Sesi geldi. Sen de duydun mu?" },
                defend = new[] { "Korunuyorum! Hepimiz korunmalıyız. {a} neden korunmuyor? Neden korkmuyor?" },
                defendEcho = new[] { "Balta mı? Bende balta yok. [Yastığının köşesinden bir sap görünüyor.]" },
                proofAccuser = new[] { "Yastığını kaldır. Bak. Sonra bu gece kimin yanında uyumak istediğine karar ver." },
                proofAccuserEcho = new[] { "Baltayı al ondan. Bakalım ne yapacak." },
                proofAccused = new[] { "Al, sende dursun. [Baltayı sapından uzatır.] Yeter ki bu gece kapı sağlam kalsın." },
                proofAccusedEcho = new[] { "Baltayı sana veririm. Ama gece kapıyı sen tutarsın." } } },
        };

        // What each kind of person notices first.
        private static readonly Dictionary<string, string[]> Notices = new Dictionary<string, string[]>
        {
            { "june", new[] { "breath", "cold", "eat" } },
            { "agnes", new[] { "breath", "night", "story" } },
            { "hank", new[] { "tracks", "night", "cold" } },
            { "danny", new[] { "tracks", "voice", "night" } },
            { "irene", new[] { "story", "eat", "voice" } },
            { "claire", new[] { "radio", "voice", "story" } },
            { "walt", new[] { "basement", "radio", "night" } },
            { "marta", new[] { "cold", "tracks", "breath" } },
            { "owen", new[] { "story", "radio", "night" } },
            { "benny", new[] { "voice", "radio", "night" } },
        };

        // Seen doing something: that is what they are accused of.
        private static readonly Dictionary<string, string> SightingTopic = new Dictionary<string, string>
        {
            { "window", "night" }, { "radio", "radio" }, { "basement", "basement" }, { "axe", "axe" },
            { "bite", "cold" }, { "bag", "story" }, { "watching", "night" }, { "whisper", "voice" },
        };

        // What the Echo gets wrong about the life it wears (against what it told before).
        private static readonly Dictionary<string, string> EchoSlips = new Dictionary<string, string>
        {
            { "agnes", "Harlan'ın taktığı kapı dimdikti. Elli yıl, dimdik. İyi marangozdu." },
            { "benny", "Ilona doğduğunda yanındaydım. İlk ağladığını duydum." },
            { "claire", "Babamın çiftliğinde bir radyo vardı. ...Fener mi? Hayır. Çiftlik." },
            { "danny", "Babam iz okumazdı ki. Tüfekle avlanırdı, iz okumayı hiç sevmezdi." },
            { "hank", "Pepper'ı Fort Nelson'daki bir çiftlikten almıştım. Pahalıydı." },
            { "irene", "İlk sınıfım on dört çocuktu. Hepsini hatırlıyorum." },
            { "june", "Erik hiç uçak kullanmadı ki. Kamyon şoförüydü." },
            { "marta", "Babam Krakow'da öğretmendi. Dağa hiç çıkmadı." },
            { "owen", "Kampta Mei diye biri yoktu. Ekip hep erkekti." },
            { "walt", "Saunders mı? Tanımıyorum. Kim onlar?" },
        };

        // A person, tired and frightened, gets small things wrong too, and corrects themselves.
        private static readonly string[] HumanCorrections =
        {
            "...Hayır, dur. Salı değil, pazartesiydi. Günler birbirine karıştı.",
            "Yani... sanırım öyleydi. Dört gündür doğru dürüst uyumadım.",
        };

        // ------------------------------------------------------------------ topic and relationship

        /// <summary>The topic of an accusation by <paramref name="accuser"/> against <paramref name="target"/>: kept once chosen.</summary>
        protected string TopicOf(string accuser, string target)
        {
            string prefix = "topic:" + accuser + ":" + target + ":";
            string known = World.flags.FirstOrDefault(f => f.StartsWith(prefix));
            if (known != null) return known.Substring(prefix.Length);
            string topic = null;
            // Something they were actually seen doing, first.
            foreach (string seen in World.SightingsOf(target))
                if (SightingTopic.TryGetValue(seen, out string t)) { topic = t; break; }
            if (topic == null)
            {
                string[] notices = Notices.TryGetValue(accuser, out string[] n) ? n : new[] { "night", "story", "cold" };
                topic = notices[(int)(DialogueText.StableHash(accuser + target + World.day) % (uint)notices.Length)];
            }
            World.SetFlag(prefix + topic);
            return topic;
        }

        /// <summary>-2 (cannot stand them) .. +2 (would vouch for them). Shifts with what is said.</summary>
        protected int Relation(string a, string b)
        {
            string pair = string.CompareOrdinal(a, b) < 0 ? a + b : b + a;
            int value = (int)(DialogueText.StableHash("rel:" + pair) % 3u) - 1;
            value -= World.flags.Count(f => f == "distrusts:" + a + ":" + b);
            value += World.flags.Count(f => f == "trusts:" + a + ":" + b);
            if (World.HasFlag("accused:" + b + ":" + a + ":" + World.day) || World.flags.Any(f => f.StartsWith("accused:" + b + ":" + a + ":"))) value--;
            return Mathf.Clamp(value, -2, 2);
        }

        private string Fill(string line, string accuser, string target)
            => line.Replace("{t}", target != null ? Name(target) : "").Replace("{a}", accuser != null ? Name(accuser) : "");

        private string PickFor(string[] lines, string salt)
            => lines == null || lines.Length == 0 ? null : lines[(int)(DialogueText.StableHash(salt + World.day) % (uint)lines.Length)];

        // ------------------------------------------------------------------ saying it

        /// <summary>One accuses another, to the player's face: about something specific.</summary>
        protected IEnumerator Accuse(string accuser, string target)
        {
            Topic topic = Topics[TopicOf(accuser, target)];
            bool echo = IsEcho(accuser);
            string line = Fill(PickFor(echo ? topic.accuseEcho : topic.accuse, accuser + target), accuser, target);
            World.SetFlag("distrusts:" + accuser + ":" + target);
            if (Cast != null) Cast.SetTalking(accuser, true);
            yield return Lines(accuser, DialogueMode.Face, line);
            if (Cast != null) Cast.SetTalking(accuser, false);
        }

        /// <summary>The same, said behind the player's back (overheard from a room away).</summary>
        protected string AccusationLine(string accuser, string target)
        {
            Topic topic = Topics[TopicOf(accuser, target)];
            return Fill(PickFor(IsEcho(accuser) ? topic.accuseEcho : topic.accuse, accuser + target + "o"), accuser, target);
        }

        /// <summary>Told what they are accused of: the answer, and from the Echo, sometimes a slip.</summary>
        protected IEnumerator Defend(string id, string accuser)
        {
            Topic topic = Topics[TopicOf(accuser, id)];
            bool echo = IsEcho(id);
            var lines = new List<string> { Fill(PickFor(echo ? topic.defendEcho : topic.defend, id + accuser), accuser, id) };
            if (echo && EchoSlips.TryGetValue(id, out string slip) && Random.value < 0.6f)
            {
                lines.Add(slip);
                World.SetFlag("slipped:" + id);
            }
            else if (!echo && Random.value < 0.2f)
            {
                lines.Add(HumanCorrections[Random.Range(0, HumanCorrections.Length)]);
                World.SetFlag("slipped:" + id);
            }
            if (Cast != null) Cast.SetTalking(id, true);
            yield return Lines(id, DialogueMode.Face, lines.ToArray());
            if (Cast != null) Cast.SetTalking(id, false);
        }

        /// <summary>The accuser, asked what proof they have.</summary>
        protected IEnumerator ProofFromAccuser(string accuser, string target)
        {
            Topic topic = Topics[TopicOf(accuser, target)];
            string line = Fill(PickFor(IsEcho(accuser) ? topic.proofAccuserEcho : topic.proofAccuser, "p" + accuser + target), accuser, target);
            if (Cast != null) Cast.SetTalking(accuser, true);
            yield return Lines(accuser, DialogueMode.Face, line);
            if (Cast != null) Cast.SetTalking(accuser, false);
        }

        /// <summary>The accused, asked to prove it is not so.</summary>
        protected IEnumerator ProofFromAccused(string id, string accuser)
        {
            Topic topic = Topics[TopicOf(accuser, id)];
            bool echo = IsEcho(id);
            string line = Fill(PickFor(echo ? topic.proofAccusedEcho : topic.proofAccused, "q" + id + accuser), accuser, id);
            if (Cast != null) Cast.SetTalking(id, true);
            yield return Lines(id, DialogueMode.Face, line);
            if (Cast != null) Cast.SetTalking(id, false);
        }

        /// <summary>What the accusation is about, in a few words (for questions).</summary>
        protected string TopicWords(string accuser, string target) => Topics[TopicOf(accuser, target)].question;

        // ------------------------------------------------------------------ opinions

        private static readonly Dictionary<string, string> GoodSigns = new Dictionary<string, string>
        {
            { "june", "Dün fark ettirmeden nabzına baktım. Hızlı atıyordu. Korkmuş bir insanın nabzı." },
            { "agnes", "Sobaya en yakın o oturuyor. O şey sobadan uzak durur; kayınvalidem öyle derdi." },
            { "hank", "Dün odun taşırken nefesi kesildi. Buharı gördüm. İnsan." },
            { "danny", "Dışarıdaki izleri tek tek saydım. Onunkiler bizimle gidip bizimle dönüyor." },
            { "irene", "Hikâyesini iki kez sordum. İkisinde de bir yeri karıştırdı. Yalan söyleyen karıştırmaz, ezberler." },
            { "claire", "Konuşurken duraksıyor, kelime arıyor. Kayıttan konuşan kelime aramaz." },
            { "walt", "Jeneratörde bana yardım etti. Eli yağa bulandı, söylendi durdu. İnsan söylenir." },
            { "marta", "Merdivenden çıkınca benim gibi soluk soluğa kaldı. O şey yorulur mu?" },
            { "owen", "Ona tarih sordum, günler karışmış kafasında. Herkesin karışıyor. Normal bu." },
            { "benny", "Gece sessizce ağlıyordu. Kimseye göstermeden. O şey ağlamaz bence." },
        };

        private static readonly string[] NeutralViews =
        {
            "Bilmiyorum. {o} az konuşuyor. Ben de az konuşuyorum. Bu bir şey kanıtlamaz.",
            "Henüz karar veremedim. Yarın sor bana. Yarın daha çok şey bileceğim. Ya da daha az.",
            "{o} mı? Gözüm üstünde. Hepsinin üstünde. Seninkinin de.",
        };

        private static readonly string[] EchoWarmViews =
        {
            "{o} iyi biri. Çok iyi. Bu gece onun yanında uyuyacağım.",
            "{o}? [Uzun uzun bakar.] Ona hiç dikkat etmedim. Etmeli miyim?",
        };

        /// <summary>
        /// What one resident thinks of another, today: built from how they get on, what the one
        /// asked is the kind to notice, and what happened today. Never the same two evenings running.
        /// </summary>
        protected IEnumerator OpinionToday(string id, string other)
        {
            bool echo = IsEcho(id);
            int relation = Relation(id, other);
            var lines = new List<string>();
            string Fill2(string s) => s.Replace("{o}", Name(other));

            // Today first: they saw it too.
            if (World.HasFlag("event:missing:" + other + ":" + World.day))
                lines.Add(echo ? "Bugün kayboldu, değil mi? Bodrumda bulmuşsun. Bodrumda... bulduğun kişi o muydu?"
                               : "Bugün bir süre kayboldu. Bodrumda ne işi vardı? Sordun mu ona?");
            else if (World.HasFlag("event:companion:" + other + ":" + World.day))
                lines.Add(echo ? "Seninle dışarı çıktı bugün. Döndüğünde aynı kişi miydi? Emin misin?"
                               : "Seninle dışarı çıktı bugün. İkiniz de döndünüz. Bu bir şey demek. Bence.");

            if (echo)
            {
                // It points at someone human, or says something warm that is worse.
                if (IsEcho(other) || Random.value < 0.3f) lines.Add(Fill2(EchoWarmViews[Random.Range(0, EchoWarmViews.Length)]));
                else
                {
                    lines.Add(AccusationLine(id, other));
                    World.SetFlag("distrusts:" + id + ":" + other);
                }
            }
            else if (relation >= 1 && !(IsEcho(other) && Random.value < 0.4f))
            {
                lines.Add(Fill2("{o} mı? Ona güvenirim."));
                if (GoodSigns.TryGetValue(id, out string sign)) lines.Add(sign);
                World.SetFlag("trusts:" + id + ":" + other);
            }
            else if (relation <= -1 || (IsEcho(other) && Random.value < 0.55f))
            {
                lines.Add(AccusationLine(id, other));
                World.SetFlag("distrusts:" + id + ":" + other);
            }
            else lines.Add(Fill2(NeutralViews[(int)(DialogueText.StableHash(id + other + World.day) % (uint)NeutralViews.Length)]));

            if (Cast != null) Cast.SetTalking(id, true);
            yield return Lines(id, DialogueMode.Face, lines.ToArray());
            if (Cast != null) Cast.SetTalking(id, false);
        }

        /// <summary>"Who do you trust here?" A word about each of the others.</summary>
        protected IEnumerator TrustRound(string id)
        {
            bool echo = IsEcho(id);
            var lines = new List<string>();
            foreach (string other in Residents.Where(r => r != id))
            {
                int relation = echo ? (IsEcho(other) ? 2 : -1) : Relation(id, other);
                NpcRecord self = World.Get(id);
                bool newcomer = !echo && self != null && self.arrivalDay >= World.day;
                string view = newcomer ? "{o}: bilmiyorum. Daha yeni tanıştık."
                    : relation >= 1 ? "{o}: güvenirim. Şimdilik."
                    : relation <= -1 ? "{o}: hayır. Ona sırtımı dönmem."
                    : "{o}: bilmiyorum. Her gün başka biri gibi.";
                lines.Add(view.Replace("{o}", Name(other)));
            }
            if (lines.Count == 0) lines.Add("Kimse kalmadı ki. Sen varsın. Sana da güvenmiyorum.");
            else lines.Add(echo ? "Sana gelince... [Gülümser.] Sana güveniyorum. Tamamen." : "Sana gelince... Kapıyı sen açıyorsun. Bunu unutmuyorum.");
            if (Cast != null) Cast.SetTalking(id, true);
            yield return Lines(id, DialogueMode.Face, lines.ToArray());
            if (Cast != null) Cast.SetTalking(id, false);
        }

        /// <summary>"What did you see today?" Their day, from where they stood.</summary>
        protected IEnumerator TodayAnswer(string id)
        {
            bool echo = IsEcho(id);
            int day = World.day;
            var lines = new List<string>();
            // Only what they were here to see: someone gone and found while they were in the tower.
            string missing = World.flags.Where(f => f.StartsWith("event:missing:") && f.EndsWith(":" + day)).Select(f => f.Split(':')[2])
                .FirstOrDefault(m => m == id || (World.HasFlag("knowsfound:" + id + ":" + day) && World.flags.Any(f => f.StartsWith("event:found:" + m + ":"))));
            NpcRecord self = World.Get(id);
            bool newcomer = self != null && self.arrivalDay >= day;
            // Arrived today: the morning (whoever waited at the door) happened before they came.
            string accusation = newcomer ? null : World.flags.FirstOrDefault(f => f.StartsWith("accused:") && f.EndsWith(":" + day));
            bool below = missing != null && InBasement(FoundAt(missing, day));
            if (missing == id)
                lines.Add(below
                    ? (echo ? "Bodrumda mıydım? Hatırlamıyorum. Merdivenden indiğimi hatırlıyorum. Sonra sen geldin."
                            : "Bodruma neden indiğimi bilmiyorum. Biri adımı çağırdı. Aşağıdan. Senin sesindi, operatör.")
                    : (echo ? "O odada mıydım? Hatırlamıyorum. Kapıyı kapattığımı hatırlıyorum. Sonra sen geldin."
                            : "O odaya neden girdiğimi bilmiyorum. Biri adımı çağırdı. Senin sesindi, operatör."));
            else if (missing != null)
                lines.Add(Name(missing) + " kayboldu. Sonra " + (below ? "bodrumda" : "küçük odada") + ", bir kapının arkasında bulundu. "
                          + (echo ? "Bulunan kişi kaybolan kişi miydi? Bunu kimse sormadı." : "Kimse orada tek başına saklanmaz. Neden saklandı?"));
            if (accusation != null)
            {
                string[] p = accusation.Split(':');
                if (p.Length >= 3 && p[1] != id && p[2] != id)
                    lines.Add(Name(p[1]) + " sabah seni kapıda bekliyordu. " + Name(p[2]) + " hakkında konuştu, değil mi? Herkes duydu.");
            }
            if (lines.Count == 0 && newcomer)
                lines.Add(echo ? "Yeni geldim. Ama herkesi çabucak öğreniyorum. Sesleri, adları."
                               : "Daha yeni geldim. Isınmaya çalıştım, o kadar. Kimseyi tanımıyorum henüz.");
            if (lines.Count == 0)
            {
                string[] calm = Awareness == 0
                    ? new[] { "Hiçbir şey. Kar, ağaçlar. Bir de pencerede kendi yüzüm.", "Rüzgâr bütün gün kapıyı yokladı. Rüzgârdı. Değil mi?" }
                    : Awareness == 1
                        ? new[] { "Ormanın kenarında bir şey kıpırdadı öğleden sonra. Geyik dedim kendime. Geyik.", "Bütün gün kimin nerede oturduğunu saydım. Başka bir şey yapamıyorum artık." }
                        : new[] { "Herkes herkesi izliyor. Ben de. Yorucu bu.", "Bir ara hepimiz aynı anda sustuk. Sonra biri güldü. Kimin güldüğünü bulamadım." };
                lines.Add(calm[(int)(DialogueText.StableHash(id + day) % (uint)calm.Length)]);
            }
            if (echo) lines.Add("Sen ne gördün, operatör? Yüzünden belli bir şey gördüğün.");
            if (Cast != null) Cast.SetTalking(id, true);
            yield return Lines(id, DialogueMode.Face, lines.ToArray());
            if (Cast != null) Cast.SetTalking(id, false);
        }

        /// <summary>"Yesterday you told it differently." A person explains; the Echo smooths it over, too well.</summary>
        protected IEnumerator ConfrontSlip(string id)
        {
            bool echo = IsEcho(id);
            World.ClearFlag("slipped:" + id);
            NpcRecord record = World.Get(id);
            if (record != null) record.suspicion = Mathf.Min(2, record.suspicion + (echo ? 1 : 0));
            if (Cast != null) Cast.SetTalking(id, true);
            yield return Lines(id, DialogueMode.Face, echo
                ? new[] { "Öyle mi dedim? [Hiç duraksamadan.] Yanlış duymuşsun. Ben hep aynı şeyi söylerim.", "Belki sen karıştırıyorsun. Kimin ne dediğini. Bu kulede bu kolay olur." }
                : new[] { "Öyle mi dedim? [Yüzünü ovuşturur.] Doğru. Karıştırdım. Uykusuzluk.", "Kontrol et istersen. Doğrusu neyse onu sor, söyleyeyim." });
            if (Cast != null) Cast.SetTalking(id, false);
        }
    }
}
