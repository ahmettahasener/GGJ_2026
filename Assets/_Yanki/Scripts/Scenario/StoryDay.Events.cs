using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Yanki.Core;
using Yanki.Dialogue;
using Yanki.Tasks;
using Yanki.World;
using ScareSound = Yanki.Scenario.Scares.ScareSound;
using StingerKind = Yanki.Scenario.Scares.StingerKind;

namespace Yanki.Scenario
{
    /// <summary>
    /// What happens between the set pieces, so a day never goes quiet and every person let in
    /// changes it: the morning accusations (and what comes of ignoring them), the technician at the
    /// radio-room window, someone running in after a radio call, small wrong things when nothing
    /// else is going on, the full tower (four is the most it holds) and going out alone.
    /// </summary>
    public abstract partial class StoryDay
    {
        public const int MaxResidents = 4;

        // ------------------------------------------------------------------ mornings

        /// <summary>
        /// The start of a day from day four: whatever yesterday left behind comes first (an ignored
        /// demand), otherwise someone waits at the radio-room door, mostly to accuse someone else.
        /// </summary>
        protected IEnumerator MorningEvent()
        {
            if (Cast == null || World == null) yield break;
            Director.StartCoroutine(TechnicianAtWindowIfDue());
            List<string> residents = Residents;
            if (residents.Count == 0) yield break;

            foreach (string flag in World.flags.ToList())
            {
                if (!flag.StartsWith("demanded:")) continue;
                string[] parts = flag.Split(':');
                if (parts.Length < 4 || parts[3] != (World.day - 1).ToString()) continue;
                string accuser = parts[1], target = parts[2];
                if (residents.Contains(accuser) && residents.Contains(target))
                {
                    yield return IgnoredDemand(accuser, target);
                    yield break;
                }
            }

            if (residents.Count >= 2 && Random.value < 0.75f) yield return MorningAccusation();
            else yield return NpcBehindRadioDoor();
        }

        private static readonly string[] AccusationOpeners =
        {
            "Dün gece ışıklar gitmeden hemen önce {0} sigorta odasının önündeydi. Ben gördüm. Sonra hiçbir şey olmamış gibi yukarı çıktı.",
            "Bu gece {0} kalktı. Ana kapının sürgüsüne dokundu. Uzun süre öyle durdu. Sonra yerine yattı.",
            "{0} sen uyurken telsizin başındaydı. Kulaklığı takmıştı. Bir şey dinliyordu. Ya da biriyle konuşuyordu.",
            "{0} jeneratörün kapağını açmış. Kapatmayı unutmuş ya da unutmamış. Sana söyledi mi?",
            "{0} gece pencereye yaslanıp dışarıya bir şeyler fısıldadı. Dışarıda kimse yoktu. Ya da vardı."
        };

        /// <summary>Someone waits at the shut radio-room door, and the first thing they say is about someone else.</summary>
        private IEnumerator MorningAccusation()
        {
            List<string> residents = Residents;
            string accuser = residents[Random.Range(0, residents.Count)];
            string echo = residents.FirstOrDefault(IsEcho);
            List<string> others = residents.Where(r => r != accuser).ToList();
            string target;
            if (IsEcho(accuser)) target = others.Where(r => !IsEcho(r)).DefaultIfEmpty(others[0]).OrderBy(_ => Random.value).First();
            else if (echo != null && echo != accuser && Random.value < 0.5f) target = echo;
            else target = others[Random.Range(0, others.Count)];

            Door door = Door.Find("radio");
            GameObject body = Cast.Body(accuser);
            if (door == null || body == null) yield break;
            door.SetOpenImmediate(false);
            var brain = body.GetComponent<ResidentBrain>();
            if (brain != null) brain.Scripted = true;
            var anchor = new GameObject("AccuserSpot").transform;
            anchor.SetPositionAndRotation(new Vector3(6.55f, 2.2f, 5.0f), Quaternion.LookRotation(Vector3.forward));
            if (brain != null) brain.Warp(anchor, false);
            else body.transform.SetPositionAndRotation(anchor.position, anchor.rotation);
            body.SetActive(true);
            Object.Destroy(anchor.gameObject);
            // Pacing outside: a board creaks now and then until the door opens.
            float creak = 6f;
            for (float t = 0f; t < 150f && door.OpenAmount < 0.2f; t += Time.deltaTime)
            {
                creak -= Time.deltaTime;
                if (creak <= 0f && Scares != null)
                {
                    creak = Random.Range(7f, 12f);
                    Scares.SoundAt(ScareSound.FloorCreak, body.transform.position, 0.6f, 12f);
                }
                yield return null;
            }
            if (door.OpenAmount < 0.2f)
            {
                if (brain != null) brain.Scripted = false;
                Cast.ShowInGuestRoom(accuser);
                yield break;
            }

            QuietJolt(body.transform.position + Vector3.up * 1.6f);
            yield return Wait(0.5f);
            World.SetFlag("accused:" + accuser + ":" + target + ":" + World.day);
            Cast.SetTalking(accuser, true);
            yield return Lines(accuser, DialogueMode.Face, "Kapıyı açmanı bekliyordum. Konuşmamız lazım. Ötekiler duymadan.");
            Cast.SetTalking(accuser, false);
            yield return Accuse(accuser, target);
            if (IsEcho(accuser)) yield return NpcSay(accuser, "echo.persuade", Name(target));

            var reply = new ChoiceResult();
            yield return Choose(reply, Name(accuser) + " cevap bekliyor.", "\"Kanıtın var mı?\"", "\"Bu akşam onunla konuşacağım.\"", "\"Birbirinizi suçlamayı bırakın.\"");
            Cast.SetTalking(accuser, true);
            switch (reply.Index)
            {
                case 0:
                    Cast.SetTalking(accuser, false);
                    yield return ProofFromAccuser(accuser, target);
                    World.SetFlag("proved:" + accuser + ":" + target + ":" + World.day);
                    Cast.SetTalking(accuser, true);
                    break;
                case 1:
                    yield return Lines(accuser, DialogueMode.Face, "Konuş. Ama yüzüne bakarak konuş. Ve sonra bana söyle: aynı kişi miydi?");
                    break;
                default:
                    yield return Lines(accuser, DialogueMode.Face, "Bırakırım. Sonra bir sabah kalkarsın, birimiz eksik olur. O zaman hatırla bu konuşmayı.");
                    break;
            }
            Cast.SetTalking(accuser, false);
            yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, "İkisinden biri yalan söylüyor olabilir. Ya o, ya hakkında konuştuğu.");
            if (brain != null)
            {
                brain.Scripted = false;
                brain.WalkHome();
            }
        }

        /// <summary>
        /// The morning after a demand was ignored. If they were right, the one who warned is
        /// dead. If not, the quarrel goes on, worse, and the accuser stops trusting the player.
        /// </summary>
        private IEnumerator IgnoredDemand(string accuser, string target)
        {
            World.ClearFlag(World.flags.FirstOrDefault(f => f.StartsWith("demanded:" + accuser + ":" + target)));
            bool rightAboutIt = IsEcho(target) && !IsEcho(accuser);
            if (rightAboutIt && Residents.Count > 2 && DeathPolicy.IsEchoSettled(World))
            {
                // The warning was true. The one who gave it is not in the guest room this morning.
                World.MarkDead(accuser, false);
                yield return FindTheBody(accuser);
                yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought,
                    Name(accuser) + ". Dün akşam bana " + Name(target) + " için yalvarmıştı. Dinlemedim.");
                foreach (string id in Residents) yield return NpcSay(id, "react.body", Name(accuser));
                yield break;
            }

            // Wrong, or not yet: they were awake all night, watching each other.
            NpcRecord record = World.Get(accuser);
            if (record != null && !IsEcho(accuser)) record.suspicion = 2;
            GameObject body = Cast.Body(accuser);
            Transform door = Cast.SpotPoint("entrance_inside");
            if (body != null && door != null)
            {
                Cast.Show(accuser, "entrance_inside");
                yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, "Ana kapının sürgüsü açık. Gece biri açmış.");
                yield return DoTemp("ignored_" + accuser, "Kapının yanındaki " + Name(accuser) + " ile konuş", TaskCompletion.Interact, "npc_" + accuser, 1, 5f);
                Cast.SetTalking(accuser, true);
                yield return Lines(accuser, DialogueMode.Face, IsEcho(accuser)
                    ? new[] { "Sürgüyü ben açtım. " + Name(target) + " gece dışarı çıksın diye. Çıkmadı. Demek ki bekliyor.", "Bu gece onu sen gönderirsin. Ya da ben gönderirim." }
                    : new[] { "Bütün gece uyumadım. " + Name(target) + " da uyumadı. Karanlıkta birbirimize baktık.", "Sürgüyü ben açtım. Kaçmak için değil. Gerekirse diye.", "Sana artık bir şey söylemeyeceğim. Söyledim, dinlemedin." });
                Cast.SetTalking(accuser, false);
                Cast.ShowInGuestRoom(accuser);
            }
        }

        // ------------------------------------------------------------------ the technician at the window

        private const string TechWindowFlag = "event:techWindow";

        /// <summary>
        /// Once on day three and once more from day six: after someone has called on the radio
        /// that day, the next time the player walks into the radio room from outside, the
        /// technician's face is at one of the windows on their left, dark against the snow. A second
        /// after he is seen he goes down below the sill and is gone. No words for it.
        /// </summary>
        protected IEnumerator TechnicianAtWindowIfDue(bool wakingDayThree = false)
        {
            string flag = wakingDayThree ? TechWindowFlag + "3" : TechWindowFlag;
            if (World.HasFlag(flag) || Cast == null || Scares == null || !Cast.Has(TechnicianId)) yield break;
            if (wakingDayThree ? World.day != 3 : World.day < 6) yield break;
            NpcRecord tech = World.Get(TechnicianId);
            if (tech != null && tech.status == NpcStatus.Dead) yield break;
            if (!wakingDayThree && Random.value < 0.5f && World.day < 7) yield break;
            int day = World.day;
            Door door = Door.Find("radio");
            Transform desk = Scares.TryAnchor("radio_desk", out Transform d) ? d : null;
            if (door == null || desk == null) yield break;
            float roomSide = Mathf.Sign(door.SideOf(desk.position));

            // Someone has been on the radio today.
            while (World.day == day && !World.HasFlag(RadioContactFlag + day)) yield return new WaitForSeconds(1f);
            if (World.day != day) yield break;
            // The player out of the room...
            while (World.day == day && (Game.Player == null || door.SideOf(Game.Player.transform.position) * roomSide > -0.4f))
                yield return new WaitForSeconds(0.5f);
            // ...and walking back in through the door, at a calm moment.
            while (World.day == day)
            {
                yield return null;
                if (Game.Player == null || InScene || (Game.Dialogue != null && Game.Dialogue.IsBusy)) continue;
                // Daytime only: walking in to go to bed is not the moment (the bed is in this room).
                if (Game.Flow != null && Game.Flow.Phase != GamePhase.Day) continue;
                Vector3 p = Game.Player.transform.position;
                float side = door.SideOf(p) * roomSide;
                if (side < 0.35f || side > 1.6f) continue;
                if (Vector3.Distance(new Vector3(p.x, 0f, p.z), new Vector3(door.FramePosition.x, 0f, door.FramePosition.z)) > 2.6f) continue;
                break;
            }
            if (World.day != day) yield break;
            Transform window = WindowOnTheLeft(10f);
            if (window == null) yield break;
            World.SetFlag(flag);
            var seen = new Ref<bool>();
            yield return PeerThroughWindow(TechnicianId, window, false, seen, 40f, true, false);
            if (!seen.Value || World.day != day) yield break;
            yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, "Camda biri vardı. Beni izliyordu.", "Bu pencere yerden üç metre yukarıda...");
        }

        /// <summary>Set for the day once a radio call (scripted or a guest's) has been taken.</summary>
        protected const string RadioContactFlag = "radiocontact:";

        /// <summary>A radio-room window off to the player's left (ahead-left to beside), if any.</summary>
        protected Transform WindowOnTheLeft(float maxDistance)
        {
            Camera cam = Camera.main;
            if (cam == null || Scares == null) return null;
            Transform window = null;
            float best = 0.15f;
            Vector3 left = -Flat(cam.transform.right).normalized;
            Vector3 ahead = Flat(cam.transform.forward).normalized;
            foreach (string name in new[] { "window_radio_west", "window_radio_east", "window_radio_north_a", "window_radio_north_b" })
            {
                if (!Scares.TryAnchor(name, out Transform w)) continue;
                Vector3 to = Flat(w.position - cam.transform.position);
                if (to.magnitude > maxDistance) continue;
                to.Normalize();
                // On the left, and not behind: where a glance to the side finds it.
                float score = Vector3.Dot(to, left) + 0.35f * Vector3.Dot(to, ahead);
                if (Vector3.Dot(to, ahead) < -0.3f || score <= best) continue;
                best = score;
                window = w;
            }
            return window;
        }

        /// <summary>The radio-room window nearest the middle of the view (within 60 degrees), if any.</summary>
        protected Transform WindowInView(float maxDistance)
        {
            Camera cam = Camera.main;
            if (cam == null || Scares == null) return null;
            Transform window = null;
            float best = 60f;
            foreach (string name in new[] { "window_radio_west", "window_radio_east", "window_radio_north_a", "window_radio_north_b" })
            {
                if (!Scares.TryAnchor(name, out Transform w)) continue;
                Vector3 to = w.position - cam.transform.position;
                float angle = Vector3.Angle(cam.transform.forward, to);
                if (to.magnitude > maxDistance || angle >= best) continue;
                best = angle;
                window = w;
            }
            return window;
        }

        /// <summary>The radio-room window most behind the player.</summary>
        protected Transform WindowBehind(float maxDistance)
        {
            Camera cam = Camera.main;
            if (cam == null || Scares == null) return null;
            Transform window = null;
            float best = 0f;
            // Behind the way the player faces (lying in bed the camera looks at the ceiling, so the
            // body's heading, not the view, decides what is behind).
            Vector3 facing = Game.Player != null ? Flat(Game.Player.transform.forward) : Flat(cam.transform.forward);
            foreach (string name in new[] { "window_radio_west", "window_radio_east", "window_radio_north_a", "window_radio_north_b" })
            {
                if (!Scares.TryAnchor(name, out Transform w)) continue;
                Vector3 to = Flat(w.position - cam.transform.position);
                float angle = Vector3.Angle(facing, to);
                if ((w.position - cam.transform.position).magnitude > maxDistance || angle <= best) continue;
                best = angle;
                window = w;
            }
            return window;
        }

        /// <summary>A radio-room window off to the side of where the player is looking (not straight ahead).</summary>
        protected Transform WindowBesideView(float maxDistance)
        {
            Camera cam = Camera.main;
            if (cam == null || Scares == null) return null;
            Transform window = null;
            float best = float.MaxValue;
            foreach (string name in new[] { "window_radio_west", "window_radio_east", "window_radio_north_a", "window_radio_north_b" })
            {
                if (!Scares.TryAnchor(name, out Transform w)) continue;
                Vector3 to = w.position - cam.transform.position;
                float angle = Vector3.Angle(cam.transform.forward, to);
                if (angle < 40f || to.magnitude > maxDistance) continue;
                // Best just out of the corner of the eye: close to 70 degrees off.
                float score = Mathf.Abs(angle - 70f);
                if (score < best)
                {
                    best = score;
                    window = w;
                }
            }
            return window;
        }

        /// <summary>
        /// Someone's face at a window from outside, a dark shape against the snow (rising into view
        /// from below the sill, or already there). Once seen: a second, then down below the sill, or
        /// sideways behind the wall. The Echo's version hits harder (shake, dread music).
        /// </summary>
        protected IEnumerator PeerThroughWindow(string id, Transform window, bool echoVersion, Ref<bool> seen, float giveUp,
                                                bool rise = false, bool slideAway = false)
        {
            seen.Value = false;
            GameObject body = Cast != null ? Cast.Body(id) : null;
            if (body == null || window == null || Scares == null) yield break;
            NpcRecord record = World.Get(id);
            bool wasActive = body.activeSelf;
            Vector3 wasAt = body.transform.position;
            Quaternion wasFacing = body.transform.rotation;
            var brain = body.GetComponent<ResidentBrain>();
            bool wasScripted = brain != null && brain.Scripted;
            if (brain != null)
            {
                brain.Scripted = true;
                brain.ForceStand();
            }
            var agent = body.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (agent != null) agent.enabled = false;
            body.SetActive(true);
            var animator = body.GetComponent<Animator>();
            float eye = 1.62f;
            if (animator != null && animator.isHuman && animator.GetBoneTransform(HumanBodyBones.Head) != null)
                eye = animator.GetBoneTransform(HumanBodyBones.Head).position.y - body.transform.position.y + 0.06f;
            // At the window from outside: only the head and the tops of the shoulders over the
            // sill, close to the glass. Everything else of them is below the sill, out of sight.
            Renderer pane = PaneOf(window);
            Vector3 outward = Flat(window.forward).normalized;
            Vector3 across = Vector3.Cross(Vector3.up, outward).normalized; // window.right, horizontal
            float sill = pane != null ? pane.bounds.min.y : window.position.y - 0.6f;
            float halfWidth = pane != null ? Mathf.Abs(across.x) * pane.bounds.extents.x + Mathf.Abs(across.z) * pane.bounds.extents.z : 0.6f;
            Vector3 glass = pane != null ? pane.bounds.center : window.position - outward * 0.3f;
            float glassDepth = Vector3.Dot(window.position - glass, outward); // how far the glass sits in
            Vector3 face = new Vector3(window.position.x, sill + 0.24f, window.position.z)
                           + across * (halfWidth * 0.35f) - outward * Mathf.Clamp(glassDepth - 0.22f, 0f, 0.25f);
            Quaternion facing = Quaternion.LookRotation(-outward) * Quaternion.Euler(6f, 0f, 0f);
            Vector3 feet = face - facing * (Vector3.up * eye);
            // Hidden: the whole head a hand below the sill.
            Vector3 down = feet - Vector3.up * (0.24f + 0.42f);
            body.transform.SetPositionAndRotation(rise ? down : feet, facing);
            Shade(body, true);
            // Frost thinned on that pane while they are there, so the shape reads through it.
            ThinFrost(pane, true);
            // No breath cloud: it would drift in through the wall.
            Cast.SetBreath(id, false);
            GuestActing acting = body.GetComponent<GuestActing>();
            if (acting == null) acting = body.AddComponent<GuestActing>();
            if (acting != null) acting.Perform("stare");
            if (rise)
            {
                // Slowly up from under the sill until the eyes clear it.
                for (float t = 0f; t < 0.9f; t += Time.deltaTime)
                {
                    body.transform.position = Vector3.Lerp(down, feet, Mathf.SmoothStep(0f, 1f, t / 0.9f));
                    yield return null;
                }
                body.transform.position = feet;
            }

            for (float t = 0f; t < giveUp; t += Time.deltaTime)
            {
                if (Scares.IsSeen(face, false))
                {
                    seen.Value = true;
                    break;
                }
                yield return null;
            }
            if (seen.Value)
            {
                // The jolt and the strings, every time: someone is out there, looking in.
                if (Scares.Audio != null)
                {
                    Scares.Audio.Stinger(echoVersion ? StingerKind.Echo : StingerKind.Big, 1f);
                    Scares.Audio.Heart = echoVersion ? 0.95f : 0.8f;
                }
                Director.StartCoroutine(Scares.MusicSurge(echoVersion ? 0.75f : 0.6f, 7f));
                Scares.Cam.Shake(echoVersion ? 1.1f : 0.7f, 0.7f);
                Scares.Cam.Pulse(1f, 3.5f);
                Scares.Cam.Dread = echoVersion ? 0.7f : 0.5f;
                // Half a second of it looking back; then straight down below the sill, fast, and
                // only gone once the head is out of sight.
                yield return Wait(0.5f);
                if (acting != null) acting.EndPerform();
                Vector3 from = body.transform.position;
                Transform headBone = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
                for (float t = 0f; t < 0.5f; t += Time.deltaTime)
                {
                    float k = Mathf.Min(1f, t / 0.22f);
                    body.transform.position = Vector3.Lerp(from, down - Vector3.up * 0.2f, k * k);
                    Vector3 headNow = headBone != null ? headBone.position : body.transform.position + Vector3.up * eye;
                    if (k >= 1f && headNow.y + 0.14f < sill) break;
                    yield return null;
                }
                body.SetActive(false);
            }
            if (animator != null && animator.runtimeAnimatorController != null) animator.SetBool(CrouchParam, false);
            Shade(body, false);
            ThinFrost(pane, false);
            Cast.SetBreath(id, !IsEcho(id));
            if (record != null && record.IsResident) Cast.ShowInGuestRoom(id);
            else if (wasActive) body.transform.SetPositionAndRotation(wasAt, wasFacing);
            else body.SetActive(false);
            if (agent != null && record != null && record.IsResident) agent.enabled = true;
            if (brain != null) brain.Scripted = wasScripted;
            if (!seen.Value) yield break;
            yield return Wait(echoVersion ? 2.2f : 1.2f);
            Scares.Cam.Dread = 0f;
            if (Scares.Audio != null) Scares.Audio.Heart = 0f;
        }

        private static readonly int CrouchParam = Animator.StringToHash("Crouch");

        /// <summary>The glass of a window anchor (the anchor is at the outer face of the wall).</summary>
        private static Renderer PaneOf(Transform window)
        {
            Renderer best = null;
            float bestDistance = 1f;
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (r.name != "Glass") continue;
                float d = Vector3.Distance(r.bounds.center, window.position);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = r;
                }
            }
            return best;
        }

        private static void ThinFrost(Renderer pane, bool on)
        {
            if (pane == null) return;
            if (!on)
            {
                pane.SetPropertyBlock(null);
                return;
            }
            var block = new MaterialPropertyBlock();
            pane.GetPropertyBlock(block);
            block.SetColor("_FrostColor", new Color(0.78f, 0.84f, 0.9f, 0.1f));
            block.SetColor("_Tint", new Color(0.55f, 0.65f, 0.7f, 0.05f));
            block.SetColor("_RimColor", new Color(0.7f, 0.8f, 0.85f, 0.12f));
            pane.SetPropertyBlock(block);
        }

        /// <summary>Darkens a person almost to a silhouette (and back): seen, not recognised.</summary>
        private static void Shade(GameObject body, bool on)
        {
            var block = new MaterialPropertyBlock();
            foreach (Renderer r in body.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                if (!on)
                {
                    r.SetPropertyBlock(null);
                    continue;
                }
                r.GetPropertyBlock(block);
                block.SetColor("_BaseColor", new Color(0.022f, 0.021f, 0.025f));
                r.SetPropertyBlock(block);
            }
        }

        // ------------------------------------------------------------------ a night without sleep

        /// <summary>
        /// Day five, bedtime: going to bed does not bring sleep. A tap at the window behind the
        /// player; turning round, the Echo at the glass, looking in. A second after it is seen it
        /// steps aside behind the wall. Harder than the technician's window: more shake, the dread.
        /// </summary>
        protected IEnumerator RestlessNight()
        {
            if (Cast == null || Scares == null || Game.Player == null) yield break;
            yield return Think("bed.prompt");
            yield return DoTemp("lie_down", "Yatağa yat", TaskCompletion.Interact, "bed", 1, 0f);
            // No sleep: a tap on the glass behind.
            Transform window = WindowBehind(10f);
            if (window == null) yield break;
            NpcRecord echo = World.Echo;
            string face = echo != null && Cast.Has(echo.id) ? echo.id : Cast.Has(TechnicianId) ? TechnicianId : null;
            if (face == null) yield break;
            var seen = new Ref<bool>();
            yield return Wait(Random.Range(1.2f, 2f));
            // Never put there while the player is looking at that window.
            for (float t = 0f; t < 30f && Scares.IsSeen(window.position, false); t += Time.deltaTime) yield return null;
            Director.StartCoroutine(PeerThroughWindow(face, window, true, seen, 45f, false, false));
            yield return Wait(0.15f);
            // Something against the glass behind: one sharp crack, and a smaller one after.
            Scares.SoundAt(ScareSound.GlassTap, window.position, 1f, 25f);
            yield return Wait(0.18f);
            Scares.SoundAt(ScareSound.GlassTap, window.position, 0.45f, 25f);
            yield return Wait(1.2f);
            yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, "Cam... Arkamdaki pencere.");
            for (float t = 0f; t < 47f && !seen.Value; t += Time.deltaTime) yield return null;
            if (!seen.Value) yield break;
            yield return Wait(1.6f);
            yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, "Pencerede bir yüz vardı.", "Bu oda yerden üç metre yukarıda. Orada kimse duramaz.", "Bu gece uyuyabilecek miyim bilmiyorum.");
        }

        // ------------------------------------------------------------------ after a radio call

        /// <summary>
        /// Right after a radio call, the moment the player turns towards the door: someone from the
        /// guest room bursts in, comes right up, and wants to know who that was. Invited or not, it
        /// leaves a doubt behind.
        /// </summary>
        protected IEnumerator RadioAftermath(string caller, bool invited)
        {
            if (Cast == null || Scares == null || Game.Player == null) yield break;
            if (World.HasFlag("radioAfter:" + World.day)) yield break;
            if (World.HasFlag("radioAfter:any") && Random.value > 0.6f) yield break;
            string runner = PickUnseenResident();
            Door door = Door.Find("radio");
            if (runner == null || door == null) yield break;
            World.SetFlag("radioAfter:" + World.day);
            World.SetFlag("radioAfter:any");

            float radioSide = Mathf.Sign(door.SideOf(new Vector3(5.2f, 3.2f, 10.4f)));
            if (Mathf.Sign(door.SideOf(Game.Player.transform.position)) != radioSide) yield break;
            // Waiting in the corridor, out of sight of the door.
            Vector3 start = new Vector3(6.55f, 2.2f, 2.6f);
            if (UnityEngine.AI.NavMesh.SamplePosition(start, out UnityEngine.AI.NavMeshHit hit, 1.5f, UnityEngine.AI.NavMesh.AllAreas)) start = hit.position;
            GameObject body = Cast.Body(runner);
            var brain = body != null ? body.GetComponent<ResidentBrain>() : null;
            if (brain == null) yield break;
            brain.Scripted = true;
            var anchor = new GameObject("RunnerSpot").transform;
            anchor.SetPositionAndRotation(start, Quaternion.LookRotation(Vector3.forward));
            brain.Warp(anchor, false);
            body.SetActive(true);
            Object.Destroy(anchor.gameObject);

            Vector3 frame = door.FramePosition + Vector3.up * 1.2f;
            bool turned = false;
            for (float t = 0f; t < 45f; t += Time.deltaTime)
            {
                bool calm = Game.Dialogue == null || !Game.Dialogue.IsBusy;
                if (calm && Scares.IsSeen(frame, false))
                {
                    turned = true;
                    break;
                }
                yield return null;
            }
            if (!turned || Mathf.Sign(door.SideOf(Game.Player.transform.position)) != radioSide)
            {
                brain.Scripted = false;
                Cast.ShowInGuestRoom(runner);
                yield break;
            }

            // The door flies open, they are across the room in a second and stop dead in front:
            // the view snaps onto them three metres out, with a screech of strings.
            door.SetOpen(true);
            Scares.SoundAt(ScareSound.Footsteps, door.FramePosition, 1f, 15f);
            yield return RushAtPlayer(runner, 4.8f);
            Scares.Cam.Dread = 0.45f;

            bool echo = IsEcho(runner);
            Cast.SetTalking(runner, true);
            yield return Lines(runner, DialogueMode.Face, "Kimdi o? Telsizdeki.");
            Cast.SetTalking(runner, false);
            yield return Lines(DialogueRunner.OperatorId, DialogueMode.Face, "Biri. Adı " + Name(caller) + ". Yardım istiyor.");
            Cast.SetTalking(runner, true);
            if (invited && !echo)
                yield return Lines(runner, DialogueMode.Face, "Buraya mı çağırdın onu?",
                    "Sesini aşağıdan duydum. O ses... dün gece de vardı. Pencerenin dibinde. Biri benim adımı söylüyordu, o sesle.",
                    "Kapıya geldiğinde açma. Bana söz ver.");
            else if (invited)
                yield return Lines(runner, DialogueMode.Face, "İyi. Bir kişi daha.", "[Gülümsüyor.] Kalabalık iyidir. Kimse kimseyi tam tanımaz kalabalıkta.");
            else if (!echo)
                yield return Lines(runner, DialogueMode.Face, "İyi ettin. Kimse girmesin artık.", "Ama sesi... Tanıdık geldi. Sana da geldi mi?");
            else
                yield return Lines(runner, DialogueMode.Face, "Neden almadın onu? Dışarıda donacak.", "Senin yüzünden. Bunu bil.");
            Cast.SetTalking(runner, false);
            yield return Wait(0.8f);
            Scares.Cam.Dread = 0f;
            if (Scares.Audio != null) Scares.Audio.Heart = 0f;
            brain.Scripted = false;
            brain.WalkHome();
        }

        // ------------------------------------------------------------------ when nothing is happening

        /// <summary>
        /// Background for the whole day: whenever the player has had nothing to do for a little
        /// while (no task, nobody talking), something small and wrong happens, usually with
        /// something to go and look at. Each kind at most once a day.
        /// </summary>
        private IEnumerator Unease(int day)
        {
            yield return new WaitForSeconds(25f);
            var used = new HashSet<int>();
            float idle = 0f;
            int fired = 0;
            while (World != null && World.day == day && fired < 3)
            {
                yield return new WaitForSeconds(1f);
                bool calm = QuietMoment() && !BinocularView.Active && !Game.Player.IsLookLocked;
                bool noTask = Game.Tasks == null || Game.Tasks.Active.Count == 0;
                // Only in a real lull: nothing to do and nobody talking. Never on top of a task.
                idle = !calm || !noTask ? 0f : idle + 1f;
                if (idle < 16f) continue;
                idle = 0f;
                var kinds = new List<int>();
                for (int k = 0; k < 6; k++) if (!used.Contains(k) && !UneaseSpent(k) && UneaseFits(k)) kinds.Add(k);
                if (kinds.Count == 0) yield break;
                int kind = kinds[Random.Range(0, kinds.Count)];
                used.Add(kind);
                uneaseRunUsed.Add(kind);
                if (kind == 2) missingThisRun++;
                fired++;
                yield return Aside(UneaseEvent(kind, day));
            }
        }

        // Once a run each (the knock from below, the roof, the radio...): heard twice, it is just
        // the tower. Someone gone missing can happen twice, on different days, never more.
        private static readonly HashSet<int> uneaseRunUsed = new HashSet<int>();
        private static int missingThisRun;

        private static void ResetUnease()
        {
            uneaseRunUsed.Clear();
            missingThisRun = 0;
        }

        private static bool UneaseSpent(int kind) => kind == 2 ? missingThisRun >= 2 : uneaseRunUsed.Contains(kind);

        private bool UneaseFits(int kind)
        {
            if (Game.Player == null) return false;
            float y = Game.Player.transform.position.y;
            bool indoors = Yanki.Atmosphere.InteriorVolume.InsulationAt(Game.Player.transform.position) > 0.3f;
            switch (kind)
            {
                case 0: return y > 1.5f;                                   // knocking from the basement
                case 1: return indoors;                                    // the radio on its own
                case 2: return Residents.Count > 0 && Cast != null;        // someone not where they should be
                case 3: return indoors && y > 1.5f && y < 5f;              // steps on the roof
                case 4: return Residents.Count >= 2;                       // whispering
                case 5: return indoors;                                    // the stove going out
                default: return false;
            }
        }

        private IEnumerator UneaseEvent(int kind, int day)
        {
            switch (kind)
            {
                case 0:
                    yield return KnockFromBelow(day);
                    break;
                case 1:
                {
                    Scares.SoundAtAnchor(ScareSound.RadioCall, "radio_desk", 0.6f);
                    yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, "...Telsiz?");
                    yield return DoTemp("unease_radio_" + day, "Telsizi kontrol et", TaskCompletion.Interact, "radio", 1, 4f);
                    if (World.day != day || InScene) yield break;
                    if (Scares.Audio != null) Scares.Audio.Heart = 0.4f;
                    yield return Lines(DialogueRunner.OperatorId, DialogueMode.Radio, "...Kapıyı açma. Kim gelirse gelsin.");
                    yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, "Benim sesim.");
                    if (Scares.Audio != null) Scares.Audio.Heart = 0f;
                    break;
                }
                case 2:
                    yield return GoneMissing(day);
                    break;
                case 3:
                {
                    // Just the steps. Nothing comes of it; the operator counts heads.
                    yield return Scares.FootstepsOverhead(new Vector3(-2.5f, 6f, -2f), new Vector3(2.5f, 6f, 3f), 6);
                    if (QuietMoment() && !InScene)
                        yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, "Yukarıda biri yürüyor. Ama herkes aşağıda...");
                    break;
                }
                case 4:
                {
                    List<string> residents = Residents;
                    string a = residents[Random.Range(0, residents.Count)];
                    string b = residents.First(r => r != a);
                    yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, "Misafirhaneden fısıltılar geliyor.");
                    yield return DoTemp("unease_whisper_" + day, "Misafirhanedeki konuşmayı dinle", TaskCompletion.EnterZone, "room_inspect", 1, 3f);
                    if (World.day != day || InScene) yield break;
                    yield return OverheardLines(a, new[] { AccusationLine(a, b) }, b);
                    World.SetFlag("distrusts:" + a + ":" + b);
                    yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, "Beni görünce sustular.");
                    break;
                }
                case 5:
                {
                    yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, "Soba sönmek üzere. Oda soğuyor.");
                    yield return DoTemp("unease_stove_" + day, "Sobaya odun at", TaskCompletion.Interact, "stove", 1, 4f);
                    if (World.day != day || InScene) yield break;
                    string id = PickUnseenResident();
                    Camera cam = Camera.main;
                    if (id == null || cam == null) break;
                    Vector3 back = -cam.transform.forward;
                    float feetY = Game.Player.transform.position.y - 0.95f;
                    if (!FindStandingSpot(cam.transform.position, feetY, back, 1.4f, 0.9f, out Vector3 spot)) break;
                    GameObject body = Cast.Body(id);
                    var brain = body.GetComponent<ResidentBrain>();
                    if (brain != null) brain.Scripted = true;
                    var anchor = new GameObject("StoveBehind").transform;
                    Vector3 face = cam.transform.position - spot;
                    face.y = 0f;
                    anchor.SetPositionAndRotation(spot, Quaternion.LookRotation(face.sqrMagnitude > 0.01f ? face : Vector3.forward));
                    if (brain != null) brain.Warp(anchor, false);
                    else body.transform.SetPositionAndRotation(anchor.position, anchor.rotation);
                    body.SetActive(true);
                    Object.Destroy(anchor.gameObject);
                    Vector3 head = spot + Vector3.up * 1.6f;
                    for (float t = 0f; t < 20f && !Scares.IsSeen(head, false); t += Time.deltaTime) yield return null;
                    QuietJolt(head);
                    Cast.SetTalking(id, true);
                    yield return Lines(id, DialogueMode.Face, IsEcho(id) ? "Ateşin sesi güzel. Konuşuyor gibi." : "Ben de bakıyordum ateşe. Uyuyamadım.");
                    Cast.SetTalking(id, false);
                    yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, "Ne zamandır arkamda duruyordu? Adımını hiç duymadım.");
                    yield return SettleAfterJolt(id);
                    break;
                }
            }
        }

        // ------------------------------------------------------------------ a full tower

        private static readonly string[] ReplacedLines =
        {
            "Bana yer yok muydu? Dün gece sana bir şey söylemiştim, hatırlıyor musun? ...Söylemedim mi?",
            "İçerideki o, benim yerime aldığın. Yüzüne iyi bak. Benim yüzüme benziyor mu?",
            "Seni kapının bu tarafından daha iyi duyuyorum. Herkesi daha iyi duyuyorum.",
            "Kim olduğumu sorma bana. Ben de emin değilim artık.",
            "Soğuk değil. Garip. Hiç soğuk değil."
        };

        /// <summary>
        /// The tower holds four. At the door with a fifth: send one of them out in their place,
        /// or leave the door shut. Result: the resident to send out, or null to keep the door shut.
        /// </summary>
        protected IEnumerator FullTowerChoice(string newcomer, Ref<string> swapOut, Ref<bool> turnAway)
        {
            swapOut.Value = null;
            turnAway.Value = false;
            List<string> residents = Residents;
            if (residents.Count < MaxResidents) yield break;
            yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought,
                "Kulede yer kalmadı. Dört kişiyi zor ısıtıyorum, yiyecek de dört kişilik.", "Birini alacaksam birini dışarı göndermem gerek.");
            var options = residents.Select(r => Name(r) + " gitsin, " + Name(newcomer) + " girsin").ToList();
            options.Add("Kapıyı açma");
            var choice = new ChoiceResult();
            yield return Choose(choice, Name(newcomer) + " camın ardında bekliyor. Kule dolu.", options.ToArray());
            if (choice.Index >= 0 && choice.Index < residents.Count) swapOut.Value = residents[choice.Index];
            else turnAway.Value = true;
        }

        /// <summary>
        /// The one sent out for the newcomer: a cut to black, then they are outside the glass of the
        /// entrance, knocking, saying things that make less and less sense; then they walk off.
        /// </summary>
        protected IEnumerator ReplacedAtDoor(string id)
        {
            if (Cast == null || Cast.Body(id) == null) yield break;
            bool echo = IsEcho(id);
            World.Expel(id);
            if (echo) ReassignEcho(id);
            else World.deathsCausedCount++;
            Door entrance = Door.Find(EntranceId);
            GameObject body = Cast.Body(id);
            var brain = body.GetComponent<ResidentBrain>();
            Transform outside = Cast.SpotPoint("door");
            Transform inside = Cast.SpotPoint("entrance_inside");
            yield return BlackCut(() =>
            {
                if (entrance != null) entrance.SetOpenImmediate(false);
                Door.BarEntrance(this);
                Cast.Show(id, "door");
                if (outside != null)
                {
                    if (brain != null) brain.Warp(outside, false);
                    else body.transform.SetPositionAndRotation(outside.position, outside.rotation);
                }
                if (brain != null)
                {
                    brain.Scripted = true;
                    brain.KeepEntranceShut = true;
                }
                if (inside != null && entrance != null) PlacePlayer(inside.position, entrance.FramePosition + Vector3.up);
            }, 0.8f);

            yield return NpcSayThroughDoor(id, "expel.reaction");
            var lines = ReplacedLines.OrderBy(_ => Random.value).Take(3).ToList();
            for (int i = 0; i < lines.Count; i++)
            {
                if (entrance != null) entrance.PlayKnock(i == 0 ? 1f : 0.7f);
                yield return Wait(1f);
                yield return LinesThroughDoor(id, lines[i]);
                yield return Wait(1.2f);
            }
            yield return LinesThroughDoor(id, "[Camın ardında uzun süre sana bakıyor. Gülümsüyor mu, ağlıyor mu, seçemiyorsun.]");

            NpcRecord record = World.Get(id);
            if (record != null) record.status = NpcStatus.Gone;
            if (brain != null)
            {
                Vector3 away = outside != null && entrance != null ? outside.position - entrance.FramePosition : Vector3.back;
                away.y = 0f;
                away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.back;
                brain.WalkAwayAndVanish(body.transform.position + Quaternion.Euler(0f, Random.Range(-35f, 35f), 0f) * away * 40f);
            }
            else Cast.Hide(id);
            yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, "Yerine birini aldım. Doğru olanı mı?");
            for (float t = 0f; t < 25f && body != null && body.activeSelf; t += Time.deltaTime) yield return null;
            Door.UnbarEntrance(this);
        }

        // ------------------------------------------------------------------ going alone

        /// <summary>
        /// A chore without anyone along. Halfway through, the lights die and slow steps come from
        /// behind; finish before they arrive. Too slow: hurt the first time, dead the second.
        /// </summary>
        private IEnumerator AloneChore(string taskId)
        {
            ActiveTask task = Game.Tasks != null ? Game.Tasks.StartTask(taskId) : null;
            if (task == null || Scares == null) yield break;
            // Wait until they are at it: close to what the chore is about (or a while has passed).
            TaskTarget target = TaskTarget.All.FirstOrDefault(x => x != null && x.TargetId == task.Definition.targetId);
            for (float t = 0f; t < 120f && !task.IsFinished; t += Time.deltaTime)
            {
                if (target == null) { if (task.Progress > 0) break; }
                else
                {
                    // Near it, on the same floor.
                    Vector3 offset = target.transform.position - (Game.Player.transform.position - Vector3.up * 0.95f);
                    if (Mathf.Abs(offset.y) < 1.7f && new Vector2(offset.x, offset.z).magnitude < 3.2f) break;
                }
                yield return null;
            }
            if (task.IsFinished) yield break;
            yield return Wait(Random.Range(0.6f, 1.4f));
            if (task.IsFinished) yield break;

            Scares.LightsOut(true);
            if (Scares.Audio != null)
            {
                Scares.Audio.Stinger(StingerKind.Soft, 0.8f);
                Scares.Audio.Heart = 0.6f;
            }
            Scares.Cam.Dread = 0.5f;
            yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, "Işıklar. Yalnız gelmemeliydim.");
            // Slow steps from behind, closer each time, until they are at the player's back.
            const float limit = 22f;
            float timer = 0f, nextStep = 0f;
            int step = 0;
            while (!task.IsFinished && timer < limit)
            {
                timer += Time.deltaTime;
                nextStep -= Time.deltaTime;
                if (nextStep <= 0f && Camera.main != null)
                {
                    nextStep = 1.6f;
                    step++;
                    float distance = Mathf.Lerp(9f, 1.2f, timer / limit);
                    Vector3 behind = Camera.main.transform.position - Camera.main.transform.forward * distance;
                    Scares.SoundAt(step % 4 == 0 ? ScareSound.FloorCreak : ScareSound.HeavyStep, behind, 0.75f, 20f);
                    Scares.Cam.Dread = Mathf.Lerp(0.5f, 0.9f, timer / limit);
                }
                yield return null;
            }
            Scares.LightsOut(false);
            if (task.IsFinished)
            {
                Scares.Cam.Dread = 0f;
                if (Scares.Audio != null) Scares.Audio.Heart = 0f;
                yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, "Işıklar geldi. Arkamda kimse yok.", "Ama yerdeki kar... içeride. Arkamda. Ayak izi gibi.");
                yield break;
            }

            // Caught in the dark.
            StartCoroutineSafe(Scares.Hit(1f));
            Scares.Cam.Shake(1f, 0.8f);
            if (World.HasFlag("hurtAlone"))
            {
                yield return EchoTakes();
                yield return Die("deaths.chore.alone");
                yield break;
            }
            World.SetFlag("hurtAlone");
            Scares.Cam.Pulse(0.9f, 3f, 120f);
            yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, "Bir şey omzumu yakaladı. Tırnaklar... ceketi yırttı.", "Kanıyor. Kimse yok. Kimse yoktu.");
            Scares.Cam.Dread = 0f;
            if (Scares.Audio != null) Scares.Audio.Heart = 0f;
        }

        private void StartCoroutineSafe(IEnumerator routine)
        {
            if (Director != null) Director.StartCoroutine(routine);
        }
    }
}
