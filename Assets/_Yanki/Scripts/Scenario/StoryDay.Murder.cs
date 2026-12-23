using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Yanki.Core;
using Yanki.Dialogue;
using Yanki.Scenario.Scares;
using Yanki.Tasks;
using Yanki.World;

namespace Yanki.Scenario
{
    /// <summary>
    /// Someone killed in the night. They are not in the guest room in the morning; the player
    /// searches (not knowing yet); the body is hidden in the small room's wardrobe (blood creeping
    /// out under its door), up on the roof by the generator vent, or down in the basement corridor. The next morning the body
    /// is gone and the blood is not. That evening everyone talks longer: afraid, defending
    /// themselves, asking for the police, asking what to do with the body.
    /// </summary>
    public abstract partial class StoryDay
    {
        private static readonly string[] BloodSites = { "Blood_Wardrobe", "Blood_WardrobePool", "Blood_Basement", "Blood_Roof" };

        protected bool DeathToday => World.HasFlag("death:" + World.day);

        /// <summary>
        /// Everyone in the tower when a death came to light knows about it; someone let in later
        /// that day (or after) does not, and never talks as if they did.
        /// </summary>
        protected void MarkWitnesses()
        {
            foreach (string r in Residents) World.SetFlag("witness:" + r + ":" + World.day);
        }

        /// <summary>True if <paramref name="id"/> was in the tower when that day's death came to light.</summary>
        protected bool Witnessed(string id, int day) => World.HasFlag("witness:" + id + ":" + day);

        /// <summary>Today's death, as far as this person knows about it.</summary>
        protected bool KnowsDeathToday(string id) => DeathToday && Witnessed(id, World.day);

        /// <summary>Blood stays where it was spilled, every day after (and nowhere else).</summary>
        protected void RestoreBlood()
        {
            foreach (string site in BloodSites) StoryProps.Set(site, World.HasFlag("blood:" + site));
        }

        private void Spill(string site)
        {
            World.SetFlag("blood:" + site);
            StoryProps.Set(site, true);
        }

        /// <summary>
        /// The morning after a body was found: it is gone. Somebody moved it in the night, and the
        /// residents all say it was not them.
        /// </summary>
        protected IEnumerator BodyGoneIfDue()
        {
            string flag = World.flags.FirstOrDefault(f => f.StartsWith("bodyAt:") && f.EndsWith(":" + (World.day - 1)));
            if (flag == null) yield break;
            string[] parts = flag.Split(':');
            string place = parts.Length > 2 ? parts[2] : "corridor";
            yield return Wait(4f);
            yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, place == "wardrobe"
                ? new[] { "Küçük odadaki gardırobun önü... Ceset yok.", "Kan duruyor. Biri onu gece buradan almış. Ses duymadım." }
                : place == "basement"
                    ? new[] { "Bodrumdan bir koku yükseliyor. Ama aşağıda... ceset yok artık.", "Biri gece onu taşımış. Kim? Nereye?" }
                    : new[] { "Rüzgâr çatıda bir şey sürüklüyormuş gibi ses yapıyordu bütün gece. Çıkıp baktım.", "Ceset yok. Kan, çatının kenarına kadar uzanıyor. Sonra hiçbir şey." });
            World.SetFlag("bodyMoved:" + World.day);
        }

        /// <summary>
        /// The victim is not in the guest room. The player searches the tower and finds them. Where
        /// depends on the run; the scare depends on the place.
        /// </summary>
        protected IEnumerator FindTheBody(string victim)
        {
            // Hidden, never in the corridor or the guest room: mostly the wardrobe or the roof.
            uint roll = DialogueText.StableHash(victim + World.day + World.echoId) % 10u;
            yield return FindTheBodyAt(victim, roll < 5 ? "wardrobe" : roll < 8 ? "roof" : "basement");
        }

        protected IEnumerator FindTheBodyAt(string victim, string place)
        {
            World.SetFlag("death:" + World.day);
            MarkWitnesses();
            if (Cast != null) Cast.Hide(victim);
            World.SetFlag("bodyAt:" + victim + ":" + place + ":" + World.day);

            // Where they lie is played out on its own; the player only learns someone is missing by
            // going into the guest room and not seeing them (or by finding them first).
            bool found = false;
            IEnumerator scene = place == "wardrobe" ? WardrobeBody(victim) : place == "roof" ? RoofBody(victim) : BasementBody(victim);
            Director.StartCoroutine(RunThen(scene, () => found = true));
            ActiveTask search = null;
            GameObject guestZone = GameObject.Find("Zone_GuestRoom");
            Collider guest = guestZone != null ? guestZone.GetComponent<Collider>() : null;
            int day = World.day;
            while (!found && World.day == day)
            {
                if (search == null && Game.Player != null && guest != null && guest.bounds.Contains(Game.Player.transform.position)
                    && (Game.Dialogue == null || !Game.Dialogue.IsBusy) && !Door.VisitorWaiting)
                {
                    yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, "Misafirhane çok sessiz. Biri eksik: " + Name(victim) + ".");
                    search = Game.Tasks != null
                        ? Game.Tasks.StartTask(new TaskDefinition { id = "search_body", title = Name(victim) + " nerede? Kuleyi ara", completion = TaskCompletion.Manual, targetId = "none", requiredCount = 1, timeCostMinutes = 10f })
                        : null;
                }
                yield return null;
            }

            if (search != null && Game.Tasks != null) Game.Tasks.CancelTask("search_body");
            yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, Name(victim) + ". Dün akşam benimle konuşuyordu.", "Burada, kulenin içinde. Kapılar kilitliyken.");
        }

        private IEnumerator WardrobeBody(string victim)
        {
            Spill("Blood_Wardrobe");
            Door wardrobe = Door.Find("wardrobe");
            if (wardrobe != null) wardrobe.SetOpenImmediate(false);
            // A clue on the way: a smear from the hall door. Then the blood under the wardrobe door.
            Transform spot = Cast != null ? Cast.SpotPoint("wardrobe_body") : null;
            if (spot == null || wardrobe == null) yield break;
            // "Out" is from the body towards the wardrobe's door (its leaf, not the hinge).
            Renderer leaf = wardrobe.GetComponentInChildren<Renderer>();
            Vector3 doorCenter = leaf != null ? leaf.bounds.center : wardrobe.transform.position;
            Vector3 outDir = doorCenter - spot.position;
            outDir.y = 0f;
            outDir = outDir.sqrMagnitude > 0.0001f ? outDir.normalized : -spot.forward;
            Vector3 front = new Vector3(doorCenter.x, spot.position.y, doorCenter.z) + outDir * 0.9f;
            bool Opened() => wardrobe.OpenAmount >= 0.22f;
            if (Scares != null)
            {
                // In front of it (on this floor), or already pulling the door: whichever comes first.
                IEnumerator near = Scares.WaitUntilNear(front, 2.6f, 1.2f, 600f);
                while (!Opened() && near.MoveNext()) yield return near.Current;
                if (!Opened())
                {
                    // Something knocks once from inside.
                    Scares.SoundAt(ScareSound.Knock, doorCenter, 0.45f, 10f);
                    yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, "Gardırobun altından bir şey sızıyor. Koyu. Islak.");
                    if (!Opened()) yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, "Aç onu.");
                }
            }
            // The player opens it; whatever leaned against the inside of the door comes out with it.
            while (!Opened()) yield return null;
            if (Cast == null) yield break;
            Cast.Show(victim, "wardrobe_body");
            GameObject body = Cast.Body(victim);
            Spill("Blood_WardrobePool");
            if (body != null)
            {
                // Leaning on the inside of the door, then the weight drops out with it.
                body.transform.SetPositionAndRotation(spot.position - outDir * 0.05f + Vector3.up * 0.02f,
                    Quaternion.LookRotation(outDir) * Quaternion.Euler(-8f, 0f, 0f));
                Ragdoll.Drop(body, outDir * 55f + Vector3.up * 4f);
                Director.StartCoroutine(Ragdoll.SettleAndFreeze(body));
            }
            if (Scares != null)
            {
                Scares.SoundAt(ScareSound.HeavyStep, doorCenter + outDir * 0.8f, 1f, 15f);
                Scares.Audio.Stinger(StingerKind.Big, 1f);
                Scares.Cam.Shake(0.9f, 0.5f);
                Scares.Cam.Pulse(1f, 3f);
                Scares.Cam.Dread = 0.6f;
                Vector3 look = new Vector3(doorCenter.x, spot.position.y, doorCenter.z) + outDir * 0.9f + Vector3.up * 0.2f;
                // A tower resident found dead: the one moment the view is held, for a second.
                yield return Scares.LockOn(() => look, 0.25f, 0.75f, 10f);
            }
        }

        /// <summary>A body propped inside a door drops out backwards: a short fall, faster at the end.</summary>
        private static IEnumerator Topple(GameObject body, Transform spot, float seconds)
        {
            Quaternion lying = body.transform.rotation;
            Vector3 lyingPos = body.transform.position;
            Quaternion upright = spot.rotation * Quaternion.Euler(-10f, 0f, 0f);
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float k = t / seconds;
                k *= k;
                body.transform.SetPositionAndRotation(Vector3.Lerp(spot.position, lyingPos, k), Quaternion.Slerp(upright, lying, k));
                yield return null;
            }
            body.transform.SetPositionAndRotation(lyingPos, lying);
        }

        private IEnumerator BasementBody(string victim)
        {
            Spill("Blood_Basement");
            if (Cast != null) Cast.Show(victim, "basement_body");
            Transform spot = Cast != null ? Cast.SpotPoint("basement_body") : null;
            if (spot == null) yield break;
            // The light down there gives out as the player gets close; it comes back on the body.
            if (Scares != null)
            {
                yield return Scares.WaitUntilNear(spot.position, 4.5f, 1.2f, 600f);
                Scares.SoundAt(ScareSound.FloorCreak, spot.position + Vector3.right * 2f, 0.8f, 12f);
                yield return Scares.PowerStutter(1.6f);
                var seen = new Ref<bool>();
                yield return Scares.WaitUntilSeen(spot.position + Vector3.up * 0.2f, null, null, seen, 30f);
                Scares.Audio.Stinger(StingerKind.Big, 1f);
                Scares.Cam.Pulse(1f, 3f);
                Scares.Cam.Dread = 0.55f;
                yield return Wait(1.4f);
                // Footsteps going up the stairs, behind the player. Nobody there.
                yield return Scares.FootstepsOverhead(spot.position + Vector3.right * 2.5f, spot.position + new Vector3(4.5f, 2.8f, 0f), 6);
            }
        }

        private IEnumerator RoofBody(string victim)
        {
            Spill("Blood_Roof");
            if (Cast != null) Cast.Show(victim, "roof_body");
            Transform spot = Cast != null ? Cast.SpotPoint("roof_body") : null;
            if (spot == null || Game.Player == null) yield break;
            // The hatch is open a crack; wind through it all morning. Up there, past the vent.
            while (Game.Player.transform.position.y - 0.95f < spot.position.y - 0.5f) yield return null;
            if (Scares != null)
            {
                Scares.SoundAt(ScareSound.Moan, spot.position + Vector3.up * 0.5f, 0.35f, 12f);
                var seen = new Ref<bool>();
                yield return Scares.WaitUntilSeen(spot.position + Vector3.up * 0.2f, null, null, seen, 120f);
                Scares.Audio.Stinger(StingerKind.Big, 1f);
                Scares.Cam.Shake(0.7f, 0.5f);
                Scares.Cam.Pulse(1f, 3f);
                Scares.Cam.Dread = 0.6f;
                yield return Scares.LockOn(() => spot.position + Vector3.up * 0.2f, 0.25f, 0.75f, 9f);
            }
        }

        // ------------------------------------------------------------------ the evening after

        /// <summary>
        /// Before the usual questions, the evening a body was found: they are frightened, they say
        /// where they were, they ask what the player saw, they want the police.
        /// </summary>
        protected IEnumerator AfterDeathTalk(string id)
        {
            string victim = World.flags.Where(f => f.StartsWith("bodyAt:") && f.EndsWith(":" + World.day)).Select(f => f.Split(':')[1]).FirstOrDefault();
            if (victim == null) yield break;
            bool echo = IsEcho(id);
            string v = Name(victim);
            int salt = (int)(DialogueText.StableHash(id + victim) % 3u);
            var lines = new List<string>();
            // Afraid (or acting it).
            lines.Add(echo
                ? new[] { v + "... Çok yazık. [Sesi tam olması gerektiği kadar titriyor.]", "Ölmüş. " + v + " ölmüş. [Kelimeyi tadına bakar gibi söylüyor.]", "Korkuyorum. Sen de korkuyor musun? Korkmalısın." }[salt]
                : new[] { "[Elleri titriyor.] " + v + "... Dün akşam yanımda oturuyordu.", "Bunu gördükten sonra nasıl uyuyacağız? Söyle bana. Nasıl?", "[Uzun süre konuşamıyor.] Ben... Ben cesedi görmek istemiyorum. Bir daha." }[salt]);
            // Where they were.
            lines.Add(echo
                ? "Ben bütün gece yatağımdaydım. Kımıldamadım bile. Sorabilirsin herkese. Kimse beni görmedi ama. Kimse."
                : new[] { "Ben gece hiç kalkmadım. Kapımı sandalyeyle kapattım. Sandalye sabah hâlâ yerindeydi.", "Gece bir ses duydum. Bir şey sürükleniyordu. Kafamı yorganın altına soktum. Utanıyorum ama böyle.", "Ben " + NeighbourOf(id) + " ile aynı odadaydım. Sor ona. Gece ikimiz de uyuyamadık." }[salt]);
            if (Cast != null) Cast.SetTalking(id, true);
            yield return Lines(id, DialogueMode.Face, lines.ToArray());
            if (Cast != null) Cast.SetTalking(id, false);

            // They ask the player.
            var answer = new ChoiceResult();
            yield return Choose(answer, echo ? "\"Sen nerdeydin, operatör? Gece?\"" : "\"Sen bir şey gördün mü? Bir şey duydun mu?\"",
                "\"Hiçbir şey duymadım.\"", "\"Senin hakkında soru soran benim.\"", "\"Merkeze bildireceğim.\"");
            if (Cast != null) Cast.SetTalking(id, true);
            if (answer.Index == 0)
                yield return Lines(id, DialogueMode.Face, echo ? "Hiçbir şey. [Gülümsüyor.] O çok sessizdir." : "Hiçbir şey mi? Kulenin içinde biri öldürüldü ve sen... Tamam. Tamam. Bağırmıyorum.");
            else if (answer.Index == 1)
                yield return Lines(id, DialogueMode.Face, echo ? "Haklısın. Sor. Her şeyi sor. Cevaplarım hazır." : "Haklısın. Özür dilerim. Sadece... çok korkuyorum.");
            else
                yield return Lines(id, DialogueMode.Face, echo
                    ? new[] { "Polis mi? [Bir an duraksıyor.] Gelsinler. Ne kadar çok insan, o kadar iyi." }
                    : new[] { "Evet! Ara onları. Şimdi. Fırtınayı umursamıyorum, bir helikopter, bir kar aracı, bir şey!", "Burada bir gece daha geçirmeyeceğim. Geçiremem." });
            if (Cast != null) Cast.SetTalking(id, false);
        }

        protected static readonly string[] DeathQuestions =
        {
            "\"Onu en son ne zaman gördün?\"",
            "\"Gece bir ses duydun mu?\"",
            "\"Cesedi nerede bulduğumu biliyor musun?\"",
            "\"Ellerini göster.\"",
        };

        /// <summary>
        /// About the death. A person answers with what a frightened person saw and heard; the Echo
        /// answers smoothly and knows one thing it could not know (where the body was, how quiet it
        /// was), said as if it were common knowledge.
        /// </summary>
        protected IEnumerator DeathAnswer(string id, int question)
        {
            string flag = World.flags.FirstOrDefault(f => f.StartsWith("bodyAt:") && f.EndsWith(":" + World.day));
            string[] parts = flag != null ? flag.Split(':') : new string[0];
            string victim = parts.Length > 1 ? Name(parts[1]) : "o";
            string place = parts.Length > 2 ? parts[2] : "wardrobe";
            bool echo = IsEcho(id);
            int salt = (int)(DialogueText.StableHash(id + World.day) % 2u);
            string[] lines;
            switch (question)
            {
                case 0:
                    lines = echo
                        ? new[] { "Gece. Geç saatte. Koridorda duruyordu, kapıya bakıyordu. Sonra... [kısa bir duraksama] Yani yatmadan önce. Sobanın yanında. Hepimiz gördük." }
                        : salt == 0
                            ? new[] { "Yatmadan önce. Sobanın yanındaydı, ellerini ısıtıyordu. Bana iyi geceler dedi. Son sözü buydu bana." }
                            : new[] { "Akşam sorgusundan sonra. Battaniyesini istedi benden, verdim. Ondan sonra... gözlerimi kapattım." };
                    break;
                case 1:
                    lines = echo
                        ? new[] { "Hiç ses yoktu. Hiç. O çok sessiz gitti. [Kendi sözünü düzeltmez.]" }
                        : salt == 0
                            ? new[] { "Bir şey sürüklendi. Tahtaların üstünde. Sonra bir kapı gıcırdadı, iki kere. Kalkmaya cesaret edemedim." }
                            : new[] { "Bir ara biri ağladı sandım. Sonra anladım ki rüzgârmış. Ya da öyle olsun istedim." };
                    break;
                case 2:
                    if (echo)
                        lines = place == "wardrobe"
                            ? new[] { "Küçük odadaki dolapta. Ayakta. Kapıya yaslanmış. ...Herkes konuşuyordu ya sabah. Değil mi?" }
                            : place == "roof"
                                ? new[] { "Çatıda. Vantilatörün yanında, yüzü göğe dönük. ...Biri söyledi. Sabah. Kim söyledi, hatırlamıyorum." }
                                : new[] { "Bodrumda. Jeneratör odasının kapısının önünde. ...Koku geliyordu, herkes biliyordu." };
                    else
                        lines = salt == 0
                            ? new[] { "Hayır. Söylemedin. Sormaya da korktum. Nerede?", "[Cevabı duymak istemiyormuş gibi başını çeviriyor.]" }
                            : new[] { "Hayır. Sadece yüzünden anladım bir şey olduğunu. Bilmek istemiyorum. Gerçekten istemiyorum." };
                    break;
                default:
                    lines = echo
                        ? (Random.value < 0.5f
                            ? new[] { "[Ellerini uzatıyor. Tertemiz. Hiç titremiyor.] İşte. Temiz." }
                            : new[] { "[Ellerini uzatıyor. Temiz, ama sağ elinin tırnak dibinde kurumuş, koyu bir şey var. Fark etmiyor.] İşte." })
                        : new[] { "[Ellerini uzatıyor. Titriyorlar. Parmak uçları çatlamış, tırnakları kısa ve kirli; odun kırmaktan.] Yeter mi?" };
                    break;
            }
            if (Cast != null) Cast.SetTalking(id, true);
            yield return Lines(id, DialogueMode.Face, lines);
            if (Cast != null) Cast.SetTalking(id, false);
            if (echo && question == 2)
            {
                World.SetFlag("slipped:" + id);
                yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, "Kimseye söylemedim " + victim + "'ı nerede bulduğumu.");
            }
        }

        private string NeighbourOf(string id)
        {
            string other = Residents.FirstOrDefault(r => r != id);
            return other != null ? Name(other) : "kimse";
        }

        /// <summary>All of them in a row, the evening a body was found: what do we do with it?</summary>
        protected IEnumerator BodyDecision()
        {
            string flag = World.flags.FirstOrDefault(f => f.StartsWith("bodyAt:") && f.EndsWith(":" + World.day));
            if (flag == null) yield break;
            List<string> row = Residents;
            if (row.Count == 0) yield break;
            string asker = row.FirstOrDefault(id => !IsEcho(id)) ?? row[0];
            if (Cast != null) Cast.SetTalking(asker, true);
            yield return Lines(asker, DialogueMode.Face, "Ya ceset? Orada öylece mi kalacak? Bütün gece?");
            if (Cast != null) Cast.SetTalking(asker, false);
            var choice = new ChoiceResult();
            yield return Choose(choice, "Cesede ne olacak?", "\"Bodruma taşıyalım. Soğuk orası.\"", "\"Dışarı, kara. Kapının önüne.\"", "\"Dokunmayın. Polis görmeli.\"");
            World.SetFlag("bodyPlan:" + choice.Index + ":" + World.day);
            string echoId = row.FirstOrDefault(IsEcho);
            if (echoId != null)
            {
                // It wants to help carry it. Very much.
                if (Cast != null) Cast.SetTalking(echoId, true);
                yield return Lines(echoId, DialogueMode.Face, choice.Index == 2
                    ? "Bütün gece orada mı? Yalnız mı? Ben yanında beklerim. Biri beklemeli."
                    : "Ben taşırım. Tek başıma. Ağır değildir. [Hiç düşünmeden.]");
                if (Cast != null) Cast.SetTalking(echoId, false);
            }
            string afraid = row.FirstOrDefault(id => id != echoId && id != asker);
            if (afraid != null)
            {
                if (Cast != null) Cast.SetTalking(afraid, true);
                yield return Lines(afraid, DialogueMode.Face, "Yanına kimse yalnız gitmesin. Kimse. İkişer ikişer.");
                if (Cast != null) Cast.SetTalking(afraid, false);
            }
        }

        // ------------------------------------------------------------------ the roof

        /// <summary>
        /// Sent up to clear the antenna. Time passes (a fade), then five seconds of quiet, then a
        /// scream overhead. Up on the roof: blood, nobody, and then someone at the far parapet who
        /// goes over the edge the moment they are seen. Later that one knocks at the door.
        /// </summary>
        protected IEnumerator RoofDuty(string victim)
        {
            yield return NpcSay(victim, "duty.accept");
            if (Cast != null)
            {
                GameObject body = Cast.Body(victim);
                var brain = body != null ? body.GetComponent<ResidentBrain>() : null;
                Transform hall = Cast.SpotPoint("basement_stair");
                if (brain != null && brain.isActiveAndEnabled && hall != null)
                {
                    brain.Scripted = true;
                    yield return brain.Go(hall.position, 0.6f, 1f, 12f, () => false);
                }
                yield return HideWhenUnseen(victim, 20f);
                Cast.Hide(victim);
            }
            if (Game.Fader != null)
            {
                yield return Game.Fader.FadeOut(1.2f);
                Game.Fader.ShowCaption("Yarım saat sonra", 1.2f);
                yield return Wait(2.6f);
                yield return Game.Fader.FadeIn(1.4f);
            }
            yield return Wait(5f);
            Spill("Blood_Roof");
            // What is left up there: one of their arms, and a trail over the edge to the trees.
            Transform roofEdge = Cast != null ? Cast.SpotPoint("roof_edge") : null;
            if (roofEdge != null)
            {
                Vector3 across = Vector3.Cross(Vector3.up, roofEdge.forward);
                RoofGore.SeveredLimb(Cast.Body(victim), roofEdge.position - roofEdge.forward * 2.2f + across * 0.7f, across);
                RoofGore.DragTrail(roofEdge.position, roofEdge.forward, 42f);
            }
            if (Scares != null) Scares.SoundAtAnchor(ScareSound.Scream, "roof", 1f);
            yield return Wait(1.2f);
            if (Scares != null) yield return Scares.Hit(0.7f);
            yield return Think("day9.roofScream");
            World.MarkDead(victim, false);
            // A death today: the evening asks about it; tomorrow the roof is only blood to the edge.
            World.SetFlag("death:" + World.day);
            MarkWitnesses();
            World.SetFlag("bodyAt:" + victim + ":roof:" + World.day);
            World.SetFlag("roofKnock:" + victim);

            yield return DoTemp("roof_check", "Çatıya çık", TaskCompletion.Manual, "none", 1, 3f);
        }

        /// <summary>The roof itself (runs alongside the task above; completes it).</summary>
        protected IEnumerator RoofFindings(string victim)
        {
            Transform edge = Cast != null ? Cast.SpotPoint("roof_edge") : null;
            if (edge == null || Game.Player == null) { Game.Tasks?.CancelTask("roof_check"); yield break; }
            while (Game.Player.transform.position.y - 0.95f < edge.position.y - 0.4f) yield return null;
            Game.Tasks?.CancelTask("roof_check");
            GameObject blood = StoryProps.Instance != null ? StoryProps.Instance.Get("Blood_Roof") : null;
            Vector3 bloodAt = blood != null && blood.transform.childCount > 0 ? blood.transform.GetChild(0).position : edge.position;
            if (Scares != null)
            {
                var seenBlood = new Ref<bool>();
                yield return Scares.WaitUntilSeen(bloodAt, null, null, seenBlood, 40f);
            }
            yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, "Kan. Çok kan. Antene kadar sürüklenmiş.", Name(victim) + "? Neredesin?");

            // Someone at the south parapet, back to the player, looking down at the yard.
            GameObject figure = Cast != null ? Cast.Body(victim) : null;
            if (figure == null || Scares == null) yield break;
            var brain = figure.GetComponent<ResidentBrain>();
            var agent = figure.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (brain != null) brain.enabled = false;
            if (agent != null) agent.enabled = false;
            figure.transform.SetPositionAndRotation(edge.position, edge.rotation);
            figure.SetActive(true);
            Scares.SoundAt(ScareSound.Breath, edge.position + Vector3.up * 1.5f, 0.6f, 14f);
            var seen = new Ref<bool>();
            yield return Scares.WaitUntilSeen(edge.position + Vector3.up * 1.4f, ScareSound.FloorCreak, null, seen, 25f);
            if (seen.Value)
            {
                yield return Wait(0.5f);
                Scares.Audio.Stinger(StingerKind.Big, 1f);
                Scares.Cam.Pulse(1f, 3f);
                Scares.Cam.Dread = 0.6f;
                // Over the parapet: up, forward, gone.
                Vector3 from = figure.transform.position;
                Vector3 top = from + edge.forward * 0.55f + Vector3.up * 0.6f;
                for (float t = 0f; t < 0.45f; t += Time.deltaTime)
                {
                    figure.transform.position = Vector3.Lerp(from, top, t / 0.45f);
                    yield return null;
                }
                Vector3 down = top + edge.forward * 0.8f - Vector3.up * 6f;
                for (float t = 0f; t < 0.5f; t += Time.deltaTime)
                {
                    float k = t / 0.5f;
                    figure.transform.position = Vector3.Lerp(top, down, k * k);
                    figure.transform.rotation = edge.rotation * Quaternion.Euler(70f * k, 0f, 0f);
                    yield return null;
                }
                Scares.SoundAt(ScareSound.HeavyStep, down, 1f, 40f);
                Scares.Cam.Shake(0.5f, 0.3f);
            }
            Cast.Hide(victim);
            if (agent != null) agent.enabled = true;
            if (brain != null) brain.enabled = true;
            yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, seen.Value
                ? new[] { "Atladı. Ya da düştü.", "Aşağıda kar var. Ama bu yükseklikten... kimse kalkamaz." }
                : new[] { "Kimse yok. Sadece kan ve rüzgâr." });
        }

        /// <summary>Through the glass: the one who went up to the roof, back at the door.</summary>
        protected IEnumerator RoofQuestions(string id)
        {
            var asked = new HashSet<int>();
            for (int round = 0; round < 3; round++)
            {
                var options = new List<string>();
                var keys = new List<int>();
                void Offer(int key, string text) { if (!asked.Contains(key)) { options.Add(text); keys.Add(key); } }
                Offer(0, "\"Yukarıdan çığlık sesin geldi. Neden merdivenden inmedin?\"");
                Offer(1, "\"Çatıda kan var. Kimin kanı?\"");
                Offer(2, "\"Seni kenardan düşerken gördüm.\"");
                options.Add("[Sus]");
                keys.Add(9);
                var choice = new ChoiceResult();
                yield return Choose(choice, "Kapının ardındaki " + Name(id) + "...", options.ToArray());
                int pick = keys[Mathf.Clamp(choice.Index, 0, keys.Count - 1)];
                if (pick == 9) break;
                asked.Add(pick);
                if (pick == 0)
                    yield return LinesThroughDoor(id, "Çığlık mı? Rüzgârdı. Antenin telleri öyle öter.", "Merdiven... buzlanmıştı. Ben de dışarıdan indim. Kolay oldu. Çok kolay.");
                else if (pick == 1)
                    yield return LinesThroughDoor(id, "Kan mı? [Eldivenlerini cama doğru kaldırıyor. Tertemiz.] Bir kuş vardı. Antene çarptı.", "Ben iyiyim. Hiçbir yerim acımıyor. Hiçbir yerim.");
                else
                    yield return LinesThroughDoor(id, "Düşmedim. İndim. Kar yumuşaktı.", "[Sol kolu, dirsekten olması gerekenden biraz fazla geriye dönük duruyor. Fark etmiyor.] Bak. Hiçbir şeyim yok.");
            }
        }
    }
}
