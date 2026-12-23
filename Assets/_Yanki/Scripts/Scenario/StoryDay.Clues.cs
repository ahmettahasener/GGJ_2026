using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Yanki.Core;
using Yanki.Dialogue;
using Yanki.World;

namespace Yanki.Scenario
{
    /// <summary>
    /// The morning after a death the tower holds things that point at someone: a hatchet under the
    /// storage workbench, a few drops of blood on someone's shoe. Each gets one short look and one
    /// line of thought; the evening questions pick them up (and what each resident did that day).
    /// </summary>
    public abstract partial class StoryDay
    {
        private const string AxeClueProp = "Clue_BloodyAxe";
        private static GameObject shoeBlood;

        /// <summary>From PlaceResidents: lays out today's clues if yesterday someone died.</summary>
        protected IEnumerator CluesIfDue()
        {
            int day = World.day;
            ClearShoeBlood();
            StoryProps.Set(AxeClueProp, false);
            if (!World.HasFlag("death:" + (day - 1))) yield break;
            List<string> residents = Residents;
            if (residents.Count == 0) yield break;
            // Mostly it points at the Echo; sometimes at someone innocent.
            string echo = residents.FirstOrDefault(IsEcho);
            string PickResident(string not)
            {
                var pool = residents.Where(r => r != not).ToList();
                if (pool.Count == 0) return null;
                if (echo != null && echo != not && Random.value < 0.55f) return echo;
                return pool[Random.Range(0, pool.Count)];
            }

            string axeOwner = PickResident(null);
            if (axeOwner != null && StoryProps.Set(AxeClueProp, true))
            {
                World.SetFlag("clue:axe:" + axeOwner + ":" + day);
                Director.StartCoroutine(NoticeAxe(day));
            }
            string bloodied = Random.value < 0.75f ? PickResident(axeOwner) : null;
            if (bloodied != null && PutBloodOnShoe(bloodied, out Transform drops))
            {
                World.SetFlag("clue:shoe:" + bloodied + ":" + day);
                Director.StartCoroutine(NoticeShoe(bloodied, drops, day));
            }
        }

        private IEnumerator NoticeAxe(int day)
        {
            GameObject prop = StoryProps.Instance != null ? StoryProps.Instance.Get(AxeClueProp) : null;
            Transform focus = prop != null ? prop.transform.Find("ClueFocus") : null;
            if (focus == null) yield break;
            while (World.day == day && prop.activeInHierarchy)
            {
                if (Game.Player != null && Scares != null && !InScene
                    && Vector3.Distance(Game.Player.transform.position, focus.position) < 2.6f
                    && Scares.IsSeen(focus.position))
                {
                    World.SetFlag("seen:clue:axe:" + day);
                    yield return Focus(focus.position, 0.9f);
                    yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, "...Kurumuş.");
                    yield break;
                }
                yield return new WaitForSeconds(0.2f);
            }
        }

        private IEnumerator NoticeShoe(string id, Transform drops, int day)
        {
            while (World.day == day && drops != null)
            {
                if (Game.Player != null && Scares != null && !InScene && Game.Dialogue != null && !Game.Dialogue.IsBusy
                    && Vector3.Distance(Game.Player.transform.position, drops.position) < 2.4f
                    && Scares.IsSeen(drops.position, false))
                {
                    World.SetFlag("seen:clue:shoe:" + id + ":" + day);
                    yield return Focus(drops.position, 0.8f);
                    yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, "Ayakkabısında...");
                    yield break;
                }
                yield return new WaitForSeconds(0.2f);
            }
        }

        /// <summary>
        /// A short look closer at something (the view narrows on it, never held): the player keeps
        /// the camera, the field of view just tightens for a moment while it is in sight.
        /// </summary>
        private static IEnumerator Focus(Vector3 point, float seconds)
        {
            Camera cam = Camera.main;
            if (cam == null) yield break;
            float baseFov = cam.fieldOfView;
            for (float t = 0f; t < seconds + 0.9f; t += Time.deltaTime)
            {
                float k = t < 0.35f ? t / 0.35f : t < seconds ? 1f : 1f - (t - seconds) / 0.9f;
                Vector3 to = point - cam.transform.position;
                float onIt = Mathf.InverseLerp(25f, 8f, Vector3.Angle(cam.transform.forward, to));
                cam.fieldOfView = baseFov - 14f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k)) * onIt;
                yield return null;
            }
            cam.fieldOfView = baseFov;
        }

        /// <summary>A few dried drops on the toe of the right shoe.</summary>
        private bool PutBloodOnShoe(string id, out Transform drops)
        {
            drops = null;
            GameObject body = Cast != null ? Cast.Body(id) : null;
            Animator animator = body != null ? body.GetComponentInChildren<Animator>() : null;
            if (animator == null || !animator.isHuman) return false;
            Transform toes = animator.GetBoneTransform(HumanBodyBones.RightToes);
            Transform foot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            Transform bone = toes != null ? toes : foot;
            if (bone == null) return false;
            Material blood = BloodMaterial();
            if (blood == null) return false;

            shoeBlood = new GameObject("ShoeBlood_" + id);
            shoeBlood.transform.SetParent(bone, false);
            Vector3 top = body.transform.up;
            Vector3 forward = body.transform.forward;
            Vector3 at = bone.position + top * 0.07f + forward * (toes != null ? 0.01f : 0.09f);
            shoeBlood.transform.position = at;
            for (int i = 0; i < 3; i++)
            {
                var spot = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.Destroy(spot.GetComponent<Collider>());
                spot.name = "Drop";
                spot.transform.SetParent(shoeBlood.transform, false);
                spot.transform.position = at + body.transform.right * (i - 1) * 0.03f + forward * (i == 1 ? 0.02f : -0.01f);
                spot.transform.rotation = Quaternion.LookRotation(-top, forward) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
                float size = Random.Range(0.045f, 0.07f);
                spot.transform.localScale = Vector3.one * size;
                var renderer = spot.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = blood;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            drops = shoeBlood.transform;
            return true;
        }

        private static Material BloodMaterial()
        {
            if (StoryProps.Instance == null) return null;
            foreach (string site in new[] { "Blood_Basement", "Blood_Wardrobe", "Blood_Roof" })
            {
                GameObject prop = StoryProps.Instance.Get(site);
                Renderer renderer = prop != null ? prop.GetComponentInChildren<Renderer>(true) : null;
                if (renderer != null && renderer.sharedMaterial != null) return renderer.sharedMaterial;
            }
            return null;
        }

        private static void ClearShoeBlood()
        {
            if (shoeBlood != null) Object.Destroy(shoeBlood);
            shoeBlood = null;
        }

        // ------------------------------------------------------------------ questions that follow them

        /// <summary>
        /// Tonight's questions built from what this resident did today (and what the player found on
        /// them): where they went off to, what came up from below, the hatchet, the shoe.
        /// </summary>
        protected List<(int action, string label)> TrackQuestions(string id, int day)
        {
            var list = new List<(int, string)>();
            string spot = FoundAt(id, day);
            if (spot != null) list.Add((500, "\"Bugün seni aradım. " + SpotWords(spot) + " ne işin vardı?\""));
            if (World.HasFlag("event:basement_knock:" + id + ":" + day)) list.Add((501, "\"Aşağıda, o kapının arkasında ne yapıyordun?\""));
            if (World.HasFlag("seen:clue:axe:" + day)) list.Add((502, "\"Depoda bir balta buldum. Kanlı.\""));
            if (World.HasFlag("seen:clue:shoe:" + id + ":" + day)) list.Add((503, "\"Ayakkabındaki ne?\""));
            if (World.HasFlag("asked:track:" + id + ":500:" + (day - 1))) list.Add((504, "\"Dün kaybolduğunda... bugün de mi?\""));
            return list.Where(q => !World.HasFlag("asked:track:" + id + ":" + q.Item1 + ":" + day)).ToList();
        }

        private string FoundAt(string id, int day)
        {
            string prefix = "event:found:" + id + ":";
            string flag = World.flags.FirstOrDefault(f => f.StartsWith(prefix) && f.EndsWith(":" + day));
            if (flag == null) return null;
            string[] parts = flag.Split(':');
            return parts.Length >= 5 ? parts[3] : null;
        }

        /// <summary>Whether a hiding place is down in the basement (the stairs, the fuse or storage room).</summary>
        private static bool InBasement(string spot)
            => spot != null && (spot.Contains("basement") || spot.Contains("fuse") || spot.Contains("storage"));

        private static string SpotWords(string spot)
        {
            switch (spot)
            {
                case "basement_stair": return "Bodrum merdiveninde";
                case "seat_fusechair": return "Sigorta odasında, o sandalyede";
                case "seat_smallbed": return "Küçük odada, yatakta";
                default: return "Orada";
            }
        }

        protected IEnumerator TrackAnswer(string id, int action, int day)
        {
            World.SetFlag("asked:track:" + id + ":" + action + ":" + day);
            bool echo = IsEcho(id);
            string axeOwner = World.flags.Where(f => f.StartsWith("clue:axe:") && f.EndsWith(":" + day))
                .Select(f => f.Split(':')[2]).FirstOrDefault();
            string[] lines;
            switch (action)
            {
                case 500:
                    lines = echo
                        ? Pick(new[] { "Oturuyordum. Orası... sessiz.", "Beni aradın mı? Ben hep oradaydım." },
                               new[] { "Dinliyordum. Aşağıdan bir şey geliyordu. Sonra kesildi.", "Ne işim mi? Hiçbir şey. Bekledim." })
                        : Pick(new[] { "Kafamı toplamam lazımdı. Herkes birbirine bakıyor burada.", "Bir saat yalnız kalmak istedim, o kadar. Suç mu?" },
                               new[] { "Uyuyakalmışım. Gece hiç uyumadım ki.", "Bir şey duydum sandım, baktım. Bir şey yoktu." });
                    break;
                case 501:
                    lines = echo
                        ? new[] { "Kapıyı çaldım. Sen geldin.", "...Açacağını biliyordum." }
                        : Pick(new[] { "Sigortalara bakıyordum, ışık titriyordu. Kapı arkamdan kapandı.", "Sesini duydum, çaldım. Seni korkutmak istemedim." },
                               new[] { "Kapı sıkıştı. İçeride kaldım. Çalmaktan başka ne yapacaktım?" });
                    break;
                case 502:
                    if (id == axeOwner)
                        lines = echo
                            ? new[] { "Balta mı? ...Odun için.", "Hepimiz odun kesiyoruz." }
                            : new[] { "O benim değil. ...Tamam, benim aldığım. Ama dün akşam yerine koymuştum.", "Biri almış. Biri kullanmış. Ben değil." };
                    else
                        lines = echo
                            ? new[] { "Kanlı mı? Herkesin elleri kirli burada." }
                            : Pick(new[] { "Görmedim. Depoya ben inmiyorum.", "Kimin olduğunu bilmiyorum. Ama bugün " + NameOrSomeone(axeOwner) + " aşağıdaydı." },
                                   new[] { "Benim olsa orada bırakır mıydım sence?" });
                    break;
                case 503:
                    lines = echo
                        ? new[] { "...", "Benim değil." }
                        : Pick(new[] { "Ne? ...Bilmiyorum. Dün cesedin yanından geçtim, oradan olmalı.", "Bunu şimdi mi fark ettin? Dün hepimiz oradaydık." },
                               new[] { "Elimi kestim, odun keserken. Bak.", "Temizlemedim, evet. Aklıma gelmedi." });
                    break;
                case 504:
                    lines = echo
                        ? new[] { "Kaybolmadım. Buradaydım. Hep buradayım." }
                        : new[] { "Bana her gün aynı şeyi soracak mısın?", "Bırak artık. Yorgunum." };
                    break;
                default:
                    yield break;
            }
            Cast.SetTalking(id, true);
            yield return Lines(id, DialogueMode.Face, lines);
            Cast.SetTalking(id, false);
            NpcRecord record = World.Get(id);
            if (record != null && (action == 502 && id == axeOwner || action == 503)) record.suspicion = Mathf.Min(2, record.suspicion + 1);
        }

        private string NameOrSomeone(string id) => id != null ? Name(id) : "biri";

        private static string[] Pick(params string[][] options) => options[Random.Range(0, options.Length)];
    }
}
