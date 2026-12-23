using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Yanki.Core;
using Yanki.Dialogue;
using Yanki.Tasks;
using Yanki.World;

namespace Yanki.Scenario
{
    /// <summary>
    /// How much the people of the mountain know, and when. The first days, nobody at the door
    /// understands why they are questioned; by the middle of the run the rumours have spread and
    /// everyone is wary; at the end, whoever knocks already knows what it is about. The thing has
    /// no name for the player until the technician gives it one; the locals have always had it.
    /// </summary>
    public abstract partial class StoryDay
    {
        /// <summary>The technician has said the name (day 2).</summary>
        protected const string LegendNamedFlag = "legend.named";
        /// <summary>The residents have heard the name from the player (or from one of the locals).</summary>
        protected const string NameSharedFlag = "legend.shared";

        // Born here, or worked these woods long enough: they have always called it by its name.
        private static readonly HashSet<string> Locals = new HashSet<string> { "agnes", "hank", "walt", "danny" };

        /// <summary>0: nobody knows anything yet. 1: rumours, unease. 2: everyone knows.</summary>
        protected int Awareness => World.day <= 2 ? 0 : World.day <= 4 ? 1 : 2;

        protected static bool IsLocal(string id) => Locals.Contains(id);

        /// <summary>Whether this person would call it by its name today.</summary>
        protected bool SaysTheName(string id) => World.HasFlag(LegendNamedFlag) && (IsLocal(id) || World.HasFlag(NameSharedFlag) || Awareness >= 2);

        protected bool HasLine(string id, string key)
        {
            DialogueSpeaker speaker = Speaker(id);
            return speaker != null && speaker.TryGetEntry(key, out _);
        }

        /// <summary>A part of their story: the Echo tells its own version where there is one.</summary>
        protected string StoryKey(string id, int part)
        {
            string echoKey = "story." + part + ".echo";
            return IsEcho(id) && HasLine(id, echoKey) ? echoKey : "story." + part;
        }

        /// <summary>One line of a pool, different for each person and day, the same if asked twice.</summary>
        private string Pick(string[] pool, string id, int salt = 0)
        {
            if (pool == null || pool.Length == 0) return null;
            int h = (int)(DialogueText.StableHash(id + ":" + World.day + ":" + salt) % 100000u);
            return pool[h % pool.Length];
        }

        private string NameOrIt(string id, string line)
            => line.Replace("{it}", SaysTheName(id) ? "Yankı" : "o şey").Replace("{It}", SaysTheName(id) ? "Yankı" : "O şey");

        // ------------------------------------------------------------------ at the door

        private static readonly string[] DoorUnaware =
        {
            "[Titriyor.] Bir şey mi oldu? Neden kapıyı hemen açmıyorsun?",
            "Kuleye ilk kez geliyorum. Burada hep böyle mi karşılarsınız? Camın arkasından?",
            "Ne bu, gümrük mü? [Gülmeye çalışır. Dişleri birbirine vuruyor.]",
        };

        private static readonly string[] DoorRumours =
        {
            "Yolda bir avcıyla karşılaştım. Bu kulenin kapısını kimseye açmadığını söyledi. Neden? Burada ne oluyor?",
            "Aşağıdaki kulübelerde insanlar kapılarını çivilemiş. Kimse bir şey söylemiyor. Sen biliyor musun nedenini?",
            "Telsizde bir şeyler duydum. Yarım yamalak. Birilerinin kaybolduğunu... Doğru mu?",
        };

        private static readonly string[] DoorKnows =
        {
            "Biliyorum, biliyorum. Soracaksın. Sor. Telsizde duydum; insanların kılığına giren bir şey varmış. Ben o değilim. Ama bunu o da derdi, değil mi?",
            "Nefesime bak. [Cama hohlar.] Ellerime bak. Ne istersen. Sadece çabuk ol. Arkamda ağaçlar var ve arkama bakmaya korkuyorum.",
            "{It}... Adını bile söylemek istemiyorum. Bütün dağ konuşuyor. Kapıda bekletmen normal. Ben de bekletirdim.",
        };

        private static readonly string[] DoorKnowsEcho =
        {
            "Korkuyorsun. Haklısın. Ama bak, ben buradayım, kapının bu tarafında. Asıl soru şu: içeriye kimleri aldın?",
            "Biliyorum ne soracağını. Sor. Ben de içeridekilere soracağım. Hepsine. Birinin cevabı yanlış olacak.",
            "Telsizde duydum. Kılık değiştiren şey. Korkunç. [Yüzünde hiçbir şey kıpırdamaz.] Çok korkunç.",
        };

        /// <summary>After the greeting at the glass: what they make of being kept outside.</summary>
        protected IEnumerator AwarenessAtDoor(string id, bool echo)
        {
            string line;
            switch (Awareness)
            {
                case 0: line = echo ? null : Pick(DoorUnaware, id); break;
                case 1: line = echo ? "Herkes kapısını kilitliyor bu aralar. Ben de kilitlerdim. Yine de... açacaksın, değil mi?" : Pick(DoorRumours, id); break;
                default: line = Pick(echo ? DoorKnowsEcho : DoorKnows, id); break;
            }
            if (string.IsNullOrEmpty(line)) yield break;
            yield return Lines(id, DialogueMode.Face, NameOrIt(id, line));
        }

        private static readonly string[] AnswerWhyAsk =
        {
            "Neden soruyorsun bunu? Dışarısı eksi otuz, ben burada sınav mı veriyorum?",
            "Bu ne biçim soru? ...Tamam. Cevap verdim işte. Açacak mısın?",
            "Ne olduğunu anlamıyorum. Bir şey mi arıyorsun? Birini mi?",
        };

        private static readonly string[] AnswerWary =
        {
            "Herkes soru soruyor bu aralar. Herkes herkesten şüpheleniyor. Ben de senden şüphelenmeye başlayacağım, bak.",
            "Sorgulamakta haklısın galiba. Ama içeri girince ben de soracağım. Herkese.",
        };

        private static readonly string[] AnswerKnows =
        {
            "Doğru soru. Ben de sorardım. Ve içeridekilere de soracağım, bilesin.",
            "Tamam. Bir tane daha sor istersen. Bu gece kimse kimseye güvenmiyor, ben de güvenmiyorum.",
        };

        private static readonly string[] AnswerEcho =
        {
            "Sor. İstediğin kadar sor. Bekleyebilirim.",
            "Güzel soru. [Gülümser.] Başka sorun var mı?",
            "Cevabım bu. Şimdi sıra sende: sen kimsin? Gerçekten?",
        };

        /// <summary>After they have answered the one question at the glass.</summary>
        protected IEnumerator AwarenessAfterQuestion(string id, bool echo)
        {
            string line = echo ? Pick(AnswerEcho, id, 1)
                : Awareness == 0 ? Pick(AnswerWhyAsk, id, 1)
                : Awareness == 1 ? Pick(AnswerWary, id, 1)
                : Pick(AnswerKnows, id, 1);
            // Not every time: the answer itself is usually enough.
            if (string.IsNullOrEmpty(line) || Random.value > 0.65f) yield break;
            yield return Lines(id, DialogueMode.Face, line);
        }

        // ------------------------------------------------------------------ on the radio

        private static readonly string[] RadioOddThings =
        {
            "Bir şey daha. Belki aptalca. Yolda bir ses beni adımla çağırdı. Ağaçların arasından. Kimse yoktu.",
            "Buraya gelirken telefon direklerinden birinin tepesinde birinin durduğunu gördüm. Bu soğukta. Kıpırdamıyordu.",
            "Bu kanalda benden önce biri konuşuyordu. Benim sesimle. Ya da bana öyle geldi. Uykusuzluk herhalde.",
            "Yanımdaki adam... Yolda bir adamla karşılaştım, birlikte yürüdük. Hiç nefes nefese kalmadı. Hiç. Sonra yolu ayırdık. İyi ki ayırmışız.",
        };

        private static readonly string[] RadioTense =
        {
            "Kanal güvenli mi? Bu aralar kanalda başka sesler de oluyor. Konuşmadan önce bunu bilmem lazım.",
            "Adımı söyleyeceğim ama nerede olduğumu yavaş söyleyeceğim. Bu aralar kim dinliyor, bilmiyorum.",
        };

        private static readonly string[] RadioKnows =
        {
            "Adımı söyleyeceğim ama yerimi tam söylemeyeceğim. Biliyorsun neden. {It} dinliyor.",
            "Bu kanalda konuştuğum her şeyi başkası da duyuyor. Biliyorum. Ama başka çarem yok.",
        };

        /// <summary>Right after the call for help: what the caller knows, or has seen and not understood.</summary>
        protected IEnumerator AwarenessOnRadio(string id, bool echo)
        {
            string line;
            switch (Awareness)
            {
                // Early: strange things, never put together. Half of them mention none.
                case 0: line = echo || Random.value < 0.5f ? null : Pick(RadioOddThings, id, 2); break;
                case 1: line = echo ? "Kanal açık mı? Güzel. Herkes dinliyor mu?" : Pick(RadioTense, id, 2); break;
                default: line = echo ? "Yerimi söyleyebilirim. Saklayacak bir şeyim yok. Saklayan sensin, operatör." : Pick(RadioKnows, id, 2); break;
            }
            if (string.IsNullOrEmpty(line)) yield break;
            yield return Lines(id, DialogueMode.Radio, NameOrIt(id, line));
        }

        // ------------------------------------------------------------------ hard to trust

        private static readonly HashSet<string> unsettleUsed = new HashSet<string>();

        // People with nothing to hide, saying things that sound like they do.
        private static readonly string[] DoorOddHuman =
        {
            "Arkamda kimse yok. ...Neden öyle baktın? Arkamda kimse yok dedim.",
            "Ellerime bakma. Soğuktan böyle. Herkesin elleri böyle olur bu havada.",
            "Yolda biriyle karşılaştım. Bana bu kuleyi o söyledi. Adını sormadım.",
            "Benden önce gelen oldu mu? ...Hiç. Merak ettim sadece.",
            "Açarsan hemen girmem. Bir dakika kapıda dururum. Alışkanlık.",
        };

        // The Echo: one detail it should not have, said like nothing.
        private static readonly string[] DoorOddEcho =
        {
            "Sobanın yanındaki sandalye hâlâ boş mu? Orası sıcak.",
            "Telsizin sesini kısmışsın. Dün daha yüksekti.",
            "Merdivenin üçüncü basamağı gıcırdıyor. Dikkat et, düşme.",
            "Yalnız mısın? ...Hayır. Değilsin. İçeride sesler var.",
        };

        private static readonly string[] RadioOddHuman =
        {
            "Bu kanalı bana biri verdi. Kim olduğunu hatırlamıyorum. Önemli mi?",
            "Arka planda bir ses var, değil mi? Rüzgâr. Sadece rüzgâr.",
            "Size gelmeden önce bir kulübede kaldım. Orada kimse yoktu. Yemek sıcaktı ama.",
        };

        private static readonly string[] RadioOddEcho =
        {
            "Sesin yorgun geliyor, operatör. Dün gece pencerenin önünde uzun durdun.",
            "Kanal temiz. Senin nefesini bile duyuyorum. [Bir an, kendi nefesin geri gelir gibi.]",
            "Bu frekansı biliyorum. Daha önce de konuştuk. ...Hatırlamıyor musun?",
        };

        /// <summary>
        /// Now and then, after the opening lines at the door or over the radio, one line that
        /// makes them hard to trust. A person's sounds worse than it is; the Echo's knows too much.
        /// </summary>
        protected IEnumerator HardToTrust(string id, bool echo, bool radio)
        {
            if (Random.value > (echo ? 0.5f : 0.35f)) yield break;
            string[] pool = radio ? (echo ? RadioOddEcho : RadioOddHuman) : (echo ? DoorOddEcho : DoorOddHuman);
            var free = pool.Where(l => !unsettleUsed.Contains(l)).ToList();
            if (free.Count == 0) yield break;
            string line = free[Random.Range(0, free.Count)];
            unsettleUsed.Add(line);
            yield return Lines(id, radio ? DialogueMode.Radio : DialogueMode.Face, line);
        }

        private static readonly string[] RadioWhyAsk =
        {
            "Neden soruyorsun? Ben yardım istiyorum, sınav değil!",
            "Bunun ne önemi var? Lütfen... sadece ne yapacağımı söyle.",
        };

        /// <summary>After the first answer over the air.</summary>
        protected IEnumerator AwarenessAfterRadioQuestion(string id, bool echo)
        {
            string line;
            if (echo) line = Awareness == 0 ? "Neden mi soruyorsun? Bilmiyorum. Sen söyle." : "İyi sorular soruyorsun. Hepsini hatırlayacağım.";
            else if (Awareness == 0) line = Pick(RadioWhyAsk, id, 3);
            else if (Awareness == 1) line = "Sorgulamakta haklısın. Ben de seni sorgulayacağım: sen gerçekten kulenin operatörü müsün?";
            else line = "Tamam. Sor. Ama bu kanalda verdiğim her cevabı başkası da duyuyor. Bunu bilerek sor.";
            if (Random.value > 0.7f) yield break;
            yield return Lines(id, DialogueMode.Radio, line);
        }

        // ------------------------------------------------------------------ the legend among the residents

        private static readonly string[] LegendGossipEarly =
        {
            "...Teknisyen mi anlatmış? Kılık değiştiren bir şey. İnanmıyorum. Ama geceleri kapıya bakmadan da uyuyamıyorum.",
            "{other} dün gece pencerenin önündeydi. Ne yaptığını sordum. 'Dinliyorum' dedi. Neyi dinliyor?",
            "Sence içimizden biri... Hayır. Öyle deme. Ama dikkat et, {other} hiç üşümüyor.",
        };

        private static readonly string[] LegendGossipLate =
        {
            "{It}... [Fısıltı.] Adını söyleme. Duyar diyorlar.",
            "Operatör bize hiç güvenmiyor. Haklı mı? Ben {other}'a güvenmiyorum, bunu biliyorsun.",
            "Kasabada ona bir ad koymuşlar. Ad koyunca daha az korkarsın sanıyorsun. Korkuyorsun yine de.",
        };

        /// <summary>From the third day: the residents talk about it among themselves, when the player is a room away.</summary>
        protected void StartLegendGossip()
        {
            if (World.day < 3 || Director == null || World.HasFlag("legend.gossip:" + World.day)) return;
            List<string> people = Residents;
            if (people.Count < 2) return;
            World.SetFlag("legend.gossip:" + World.day);
            string speaker = people[Random.Range(0, people.Count)];
            string other = people.Where(p => p != speaker).OrderBy(_ => Random.value).First();
            string[] pool = Awareness >= 2 ? LegendGossipLate : LegendGossipEarly;
            string line = NameOrIt(speaker, pool[Random.Range(0, pool.Length)]).Replace("{other}'a", NameDat(other));
            Director.StartCoroutine(GossipLater(speaker, other, line));
        }

        private IEnumerator GossipLater(string speaker, string other, string line)
        {
            int day = World.day;
            yield return Wait(Random.Range(40f, 120f));
            if (World.day != day || !Residents.Contains(speaker) || !Residents.Contains(other)) yield break;
            yield return OverheardLines(speaker, new[] { line }, other, 150f);
        }

        /// <summary>
        /// Two of them, wondering what to call it. A local knows; otherwise they look at the player,
        /// who heard it from the technician and can say it: "Yankı."
        /// </summary>
        protected IEnumerator NameTheThing(float giveUp = 300f)
        {
            if (World.HasFlag(NameSharedFlag) || World.HasFlag("legend.naming") || !World.HasFlag(LegendNamedFlag)) yield break;
            List<string> people = AvailableResidents;
            if (people.Count < 2) yield break;
            World.SetFlag("legend.naming");
            string asker = people.FirstOrDefault(p => !IsLocal(p)) ?? people[0];
            string other = people.Where(p => p != asker).OrderBy(p => IsLocal(p) ? 0 : 1).First();

            // When the player comes to them, not across the tower.
            GameObject body = Cast != null ? Cast.Body(asker) : null;
            if (body == null) yield break;
            for (float t = 0f; t < giveUp; t += Time.deltaTime)
            {
                if (!Available(asker) || !Available(other)) yield break;
                bool near = Game.Player != null && Vector3.Distance(Game.Player.transform.position, body.transform.position) < 3.4f;
                if (near && (Game.Dialogue == null || !Game.Dialogue.IsBusy)) break;
                if (t + Time.deltaTime >= giveUp) yield break;
                yield return null;
            }

            yield return Lines(asker, DialogueMode.Face,
                "[Sesini alçaltır.] Şu kılık değiştiren şey var ya. Kapıya gelen. Telsizden konuşan.",
                "Bir adı var mı onun? Bir şeye ad koyunca insan daha az korkuyor sanki.");

            if (IsLocal(other))
            {
                yield return Lines(other, DialogueMode.Face, IsEcho(other)
                    ? new[] { "Var. Yaşlılar ona Yankı der.", "[Gülümser.] Ama o kendine öyle demez." }
                    : new[] { "Var. Yaşlılar ona Yankı der. Annem 'ağzına alma' derdi; adını söylersen duyarmış." });
                World.SetFlag(NameSharedFlag);
                yield return Lines(asker, DialogueMode.Face, "Yankı... [Sana döner.] Sen biliyor muydun?");
                var known = new ChoiceResult();
                yield return Choose(known, Name(asker) + " sana bakıyor.", "\"Evet. Teknisyen anlattı.\"", "\"Hayır.\"");
                if (known.Index == 0) yield return Lines(asker, DialogueMode.Face, "Bize söylemedin ama. [Bir süre gözünü senden ayırmaz.]");
                yield break;
            }

            yield return Lines(other, DialogueMode.Face, "Bilmiyorum. Bizim oralarda adı yoktu. Sadece 'o' derlerdi.");
            yield return Lines(asker, DialogueMode.Face, "[Sana döner.] Sen biliyor musun, operatör?");
            var choice = new ChoiceResult();
            yield return Choose(choice, "İkisi de sana bakıyor.", "\"Yankı.\"", "\"Bilmiyorum.\"", "\"Adını koymasak daha iyi.\"");
            switch (choice.Index)
            {
                case 0:
                    World.SetFlag(NameSharedFlag);
                    yield return Lines(asker, DialogueMode.Face, IsEcho(asker)
                        ? "Yankı. [Kelimeyi bir kez daha söyler, sesi bir an seninkine benziyor.] Yankı. Güzel bir ad."
                        : "Yankı. [Fısıltıyla tekrarlar.] Yankı... Kim söyledi bunu sana?");
                    yield return Lines(other, DialogueMode.Face, IsEcho(other)
                        ? "Bir daha söyle. Herkes duysun."
                        : "Söyleme onu bir daha. Bir şeyin adını koyunca... çağırmış gibi oluyorsun.");
                    yield return Think("legend.named.player");
                    break;
                case 1:
                    yield return Lines(asker, DialogueMode.Face, "Hm. Bir adı olmalı. Her şeyin bir adı vardır.");
                    break;
                default:
                    yield return Lines(other, DialogueMode.Face, IsEcho(other)
                        ? "Neden? Ad güzel bir şey. Herkesin bir adı olmalı. Benim de var."
                        : "Doğru. Koymayalım. Çağırmış gibi olur.");
                    break;
            }
        }

        // ------------------------------------------------------------------ Thomas's pages

        private static readonly int[] DiaryDays = { 3, 5, 7 };

        /// <summary>Thomas's later diary pages turn up on their days (and stay found after).</summary>
        protected void RevealDiaryPages()
        {
            GameObject items = GameObject.Find("Inspectables");
            if (items == null) return;
            foreach (int day in DiaryDays)
            {
                Transform page = items.transform.Find("Note_Diary_Day" + day);
                if (page != null) page.gameObject.SetActive(World.day >= day);
            }
        }

        // ------------------------------------------------------------------ Dr. Ashdown always gets through

        private const string ClaireId = "claire";

        /// <summary>
        /// Every run, Dr. Ashdown reaches the tower: at the door or over the air. If she has not
        /// called by the fifth day, she calls. If she was turned away or never came, she gets
        /// through once more to say what she knows about the signal, and to warn the operator.
        /// </summary>
        protected IEnumerator ClaireContactIfDue()
        {
            if (World.day >= 9 || World.HasFlag("claire.warned")) yield break;
            NpcRecord record = World.Get(ClaireId);
            if (record != null && (record.IsResident || record.status == NpcStatus.Dead)) yield break;
            if (World.pendingVisits.Any(v => v.id == ClaireId)) yield break;
            if (!World.contacted.Contains(ClaireId))
            {
                if (World.day < 5) yield break;
                World.SetFlag("claire.called:" + World.day);
                yield return RadioCall(ClaireId);
                yield break;
            }
            // Contacted today already (and still on her way, or just sent off): the warning comes later.
            if (World.day < 4 || World.HasFlag("claire.called:" + World.day)) yield break;
            World.SetFlag("claire.warned");
            bool echo = IsEcho(ClaireId);
            if (Scares != null) Scares.SoundAtAnchor(Yanki.Scenario.Scares.ScareSound.RadioCall, "radio_desk", 0.9f);
            yield return Wait(1.2f);
            yield return Think("radio.incoming");
            yield return DoTemp("claire_warning", "Telsize cevap ver", TaskCompletion.Interact, "radio", 1, 5f);
            yield return Radio(ClaireId, "radio.warning", DialogueTier.Trust, echo);
            World.broadcastFacts.Add(ClaireId + ":radio.warning");
            yield return Think("claire.warning.after");
        }
    }
}
