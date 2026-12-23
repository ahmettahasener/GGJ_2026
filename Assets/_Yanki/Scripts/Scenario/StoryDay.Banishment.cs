using System.Collections;
using System.Linq;
using UnityEngine;
using Yanki.Core;
using Yanki.Dialogue;
using Yanki.Player;
using Yanki.Tasks;
using Yanki.World;
using ScareSound = Yanki.Scenario.Scares.ScareSound;
using StingerKind = Yanki.Scenario.Scares.StingerKind;

namespace Yanki.Scenario
{
    /// <summary>
    /// Turning people out of the tower, and being turned out. Nothing happens at a distance: a
    /// quarrel starts when the player walks up to it, a verdict is given face to face. Then a short
    /// cut to black and whoever was turned out is outside the bolted entrance, in the storm.
    /// </summary>
    public abstract partial class StoryDay
    {
        // The yard is about 24 m round the tower; the trees start beyond it.
        private static readonly Vector3 YardCentre = Vector3.zero;
        private const float YardLeash = 30f;
        private const float FledDistance = 37f;

        // ------------------------------------------------------------------ helpers

        /// <summary>A quick cut to black and back, with something done while the screen is dark.</summary>
        protected IEnumerator BlackCut(System.Action whileDark, float hold = 0.5f)
        {
            PlayerMotor player = Game.Player;
            if (player != null) player.AddLock(this, PlayerLock.All);
            if (Game.Fader != null) yield return Game.Fader.FadeOut(0.8f);
            whileDark?.Invoke();
            yield return Wait(hold);
            if (Game.Fader != null) yield return Game.Fader.FadeIn(0.9f);
            if (player != null) player.RemoveLock(this);
        }

        /// <summary>Puts the player on a spot (feet on it), facing a point.</summary>
        private static void PlacePlayer(Vector3 feet, Vector3 lookAt)
        {
            PlayerMotor player = Game.Player;
            if (player == null) return;
            if (UnityEngine.AI.NavMesh.SamplePosition(feet, out UnityEngine.AI.NavMeshHit hit, 1.5f, UnityEngine.AI.NavMesh.AllAreas)) feet = hit.position;
            Vector3 face = lookAt - feet;
            face.y = 0f;
            player.Teleport(feet + Vector3.up * 0.95f, Quaternion.LookRotation(face.sqrMagnitude > 0.01f ? face : Vector3.forward));
            player.SetPitch(0f);
        }

        /// <summary>Waits until the player is close to any of these people and looking at them.</summary>
        protected IEnumerator WaitUntilFacing(float distance, params string[] ids)
        {
            while (true)
            {
                PlayerMotor player = Game.Player;
                if (player != null && Cast != null)
                {
                    foreach (string id in ids)
                    {
                        GameObject body = Cast.Body(id);
                        if (body == null || !body.activeInHierarchy) continue;
                        Vector3 eyes = body.transform.position + Vector3.up * 1.55f;
                        if (Vector3.Distance(player.transform.position, body.transform.position) < distance
                            && (Scares == null || Scares.IsSeen(eyes, false))) yield break;
                    }
                }
                yield return null;
            }
        }

        // ------------------------------------------------------------------ a resident turned out

        /// <summary>
        /// Someone has been turned out (the caller has already settled who, and the world knows).
        /// A cut: they are outside the bolted entrance and the player inside by it. They knock,
        /// beg, and say things about the ones still inside that are hard to forget. The door does
        /// not open, whatever the player does. Then they turn and walk into the trees and are never
        /// seen again.
        /// </summary>
        protected IEnumerator BanishedAtDoor(string id, string other)
        {
            if (Cast == null || Cast.Body(id) == null) yield break;
            Door entrance = Door.Find(EntranceId);
            GameObject body = Cast.Body(id);
            var brain = body.GetComponent<ResidentBrain>();
            Transform outside = Cast.SpotPoint("door");
            Transform inside = Cast.SpotPoint("entrance_inside");
            yield return Think("banish.walkOut");
            yield return BlackCut(() =>
            {
                if (entrance != null) entrance.SetOpenImmediate(false);
                Door.BarEntrance(this);
                Door.SetVisitorWaiting(false);
                Cast.SetProps(id, false);
                Cast.Show(id, "door");
                // Put there, not walked there: the walk would take them through the bolted door.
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
            }, 0.7f);

            // A world beyond the glass: the wind, then the knocking.
            if (entrance != null) entrance.PlayKnock(1f);
            yield return Wait(0.9f);
            // Only someone who has spent a night here alongside them can be the one they blame.
            NpcRecord gone = World.Get(id);
            if (!string.IsNullOrEmpty(other))
            {
                NpcRecord blamed = World.Get(other);
                if (blamed == null || gone == null || blamed.arrivalDay >= World.day || blamed.arrivalDay > gone.arrivalDay)
                    other = Residents.FirstOrDefault(r => r != id && World.Get(r) != null && gone != null
                        && World.Get(r).arrivalDay < World.day && World.Get(r).arrivalDay <= gone.arrivalDay);
            }
            string otherName = !string.IsNullOrEmpty(other) ? Name(other) : null;
            yield return NpcSayThroughDoor(id, otherName != null ? "banished.door" : "banished.alone", otherName);
            if (entrance != null) entrance.PlayKnock(0.8f);
            yield return Wait(1.4f);
            yield return NpcSayThroughDoor(id, "banished.last", otherName);

            // They give up. Turn, and walk out past the fence into the trees, for good.
            yield return Wait(1.2f);
            NpcRecord record = World.Get(id);
            if (record != null) record.status = NpcStatus.Gone;
            if (brain != null)
            {
                Vector3 away = outside != null ? outside.position - (entrance != null ? entrance.FramePosition : Vector3.zero) : Vector3.back;
                away.y = 0f;
                away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.back;
                away = Quaternion.Euler(0f, Random.Range(-35f, 35f), 0f) * away;
                brain.WalkAwayAndVanish(body.transform.position + away * 40f);
            }
            else Cast.Hide(id);
            yield return Think("banish.after");
            // The bolt stays across until they are well away.
            for (float t = 0f; t < 25f && body != null && body.activeSelf; t += Time.deltaTime) yield return null;
            Door.UnbarEntrance(this);
        }

        /// <summary>
        /// Two left and no Echo among them: they quarrel. Raised voices first; the row itself starts
        /// when the player comes to them. Each accuses the other, then they put it to the player. Say
        /// nobody goes, and the one who started it throws the other out themselves.
        /// </summary>
        protected IEnumerator ResidentsQuarrel(string accuser, string accused)
        {
            yield return Think("quarrel.hear");
            ActiveTask look = Game.Tasks != null
                ? Game.Tasks.StartTask(new TaskDefinition { id = "quarrel", title = "Misafirhanedeki seslere bak", completion = TaskCompletion.Manual, targetId = "none", requiredCount = 1, timeCostMinutes = 0f })
                : null;
            // Muffled from down the corridor until then.
            if (Scares != null && Cast != null && Cast.Body(accuser) != null)
                Scares.SoundAt(ScareSound.ChairScrape, Cast.Body(accuser).transform.position, 0.8f, 25f);
            yield return WaitUntilFacing(4.5f, accuser, accused);
            if (look != null && Game.Tasks != null) Game.Tasks.CancelTask("quarrel");

            yield return Accuse(accuser, accused);
            yield return Defend(accused, accuser);
            yield return Accuse(accused, accuser);
            yield return Lines(accuser, DialogueMode.Face, "Ya o gider ya ben. Bu gece ikimiz aynı çatının altında uyumayız.", "Sen karar ver, operatör. Kule senin.");

            var choice = new ChoiceResult();
            yield return Choose(choice, "Kim gidecek?", Name(accused) + " gitsin.", Name(accuser) + " gitsin.", "Kimse gitmiyor.");
            string banished, remaining;
            if (choice.Index == 1)
            {
                banished = accuser;
                remaining = accused;
            }
            else
            {
                banished = accused;
                remaining = accuser;
            }
            if (choice.Index == 2)
            {
                // Then they decide it themselves.
                yield return Lines(accuser, DialogueMode.Face, "Kimse mi? Peki. O zaman ben karar veririm.", "[" + Name(accused) + " kolundan tutup kapıya sürüklüyor. Sen bir şey diyemeden sürgü çekiliyor.]");
            }
            else
            {
                yield return NpcSay(banished, "expel.plea");
            }
            yield return NpcSay(remaining, "expel.reaction");
            bool echo = IsEcho(banished);
            World.Expel(banished);
            if (choice.Index == 2)
                Yanki.UI.Journal.Add(remaining, "event", Name(banished) + " kimseye sormadan kapı dışarı etti. Sürgüyü kendi çekti.");
            if (echo) ReassignEcho(banished);
            yield return BanishedAtDoor(banished, remaining);
        }

        // ------------------------------------------------------------------ the player turned out

        /// <summary>
        /// Two left and one of them is the Echo: it has turned the other against the player. They
        /// wait together and say it to the player's face when they come over. A cut, and the player
        /// is outside the bolted entrance in the storm. Pleading does nothing. Then, inside, the
        /// screaming starts; and the door opens. Running is the only thing left: it gives up at the
        /// edge of the yard, but the cold does not.
        /// </summary>
        protected IEnumerator ExpelledByResidents(string echoId, string otherId)
        {
            yield return Think("expelled.notice");
            yield return DoTemp("talk_pair", "Misafirhanede " + Name(otherId) + " ve " + Name(echoId) + " ile konuş",
                TaskCompletion.Interact, "npc_" + otherId, 1, 5f);

            // Said to the operator's face (not about them to someone else).
            yield return NpcSay(otherId, DirectKey(otherId, "vote.against_player"));
            yield return NpcSay(echoId, DirectKey(echoId, "vote.against_player"));
            var answer = new ChoiceResult();
            yield return Choose(answer, "Ne diyorsun?",
                "\"Bu kulenin operatörü benim. Kimse kimseyi dışarı atmıyor.\"",
                "\"O sizi kandırıyor. Asıl o!\"",
                "\"Lütfen. Dışarıda bu gece donarım.\"");
            switch (answer.Index)
            {
                case 0:
                    yield return Lines(otherId, DialogueMode.Face, "Operatör. Kayıt defteri. Kurallar. Thomas da kurallara uyuyordu.", "Bak ne oldu ona.");
                    break;
                case 1:
                    yield return Lines(echoId, DialogueMode.Face, "[Hiç sinirlenmiyor. Neredeyse gülümsüyor.]", "Görüyor musun? Tam söylediğim gibi. Şimdi de beni suçluyor.");
                    yield return Lines(otherId, DialogueMode.Face, "Dün de aynı şeyi " + Name(echoId) + " senin için söyledi. Kelimesi kelimesine.");
                    break;
                default:
                    yield return Lines(otherId, DialogueMode.Face, "[Bir an duraksıyor.]", "Biz de donabilirdik. Sen bizi içeri aldın diye mi borçluyuz?");
                    break;
            }
            yield return Lines(echoId, DialogueMode.Face, "Kapıya kadar yürü. Kendi ayağınla. Zorla yapmak istemeyiz.");
            yield return Think("expelled.walk");

            // A cut: outside, the door shut and bolted behind.
            Door entrance = Door.Find(EntranceId);
            Transform outside = Cast != null ? Cast.SpotPoint("door") : null;
            yield return BlackCut(() =>
            {
                if (entrance != null) entrance.SetOpenImmediate(false);
                Door.BarEntrance(this);
                Door.SetVisitorWaiting(false);
                if (Cast != null)
                {
                    Cast.Hide(echoId);
                    Cast.Hide(otherId);
                }
                if (outside != null && entrance != null) PlacePlayer(outside.position, entrance.FramePosition + Vector3.up);
                if (Game.Weather != null) Game.Weather.SetOverride(1f, 1f);
            }, 0.9f);

            // Hammering on the door.
            if (entrance != null) entrance.PlayKnock(1f);
            yield return Lines(DialogueRunner.OperatorId, DialogueMode.Face, "Açın! Açın şu kapıyı! Burada donarım!");
            if (entrance != null) entrance.PlayKnock(1f);
            yield return Lines(DialogueRunner.OperatorId, DialogueMode.Face,
                Name(otherId) + "! Beni dinle! İçerideki o değil. Seni kandırdı!",
                "Ona nasıl güvenebiliyorsun?! Aç kapıyı!");
            if (entrance != null) entrance.PlayKnock(0.7f);
            yield return Wait(2.2f);
            yield return Lines(otherId, DialogueMode.Face, "[Kapının arkasından, boğuk] ...Git. Lütfen git.");
            yield return Wait(3f);

            // Inside: a scream, cut short. Tearing. Then nothing at all.
            Vector3 within = entrance != null ? entrance.OutsidePoint(entrance.FramePosition, -4f) : Vector3.zero;
            if (Scares != null)
            {
                Scares.SoundAt(ScareSound.Scream, within + Vector3.up * 1.6f, 1f, 40f);
                yield return Wait(1.1f);
                // Through the glass: the guest-room door bangs open and blood sprays out across
                // the corridor, onto the far wall and the floor, and runs down; then it seeps out
                // over the threshold.
                Director.StartCoroutine(GuestDoorGore());
                Scares.SoundAt(ScareSound.Gore, within + Vector3.up, 1f, 30f);
                if (Scares.Audio != null) Scares.Audio.Play2D(Scares.Audio.LibraryClip(l => l.boneCrack), 0.6f);
                Scares.Cam.Shake(0.25f, 0.35f);
                Scares.Cam.Dread = 0.6f;
                if (Scares.Audio != null) Scares.Audio.Heart = 0.9f;
                yield return Wait(1.6f);
                Scares.SoundAt(ScareSound.Gore, within + Vector3.up, 0.8f, 30f);
            }
            yield return Wait(2.2f);
            yield return Think("expelled.inside");

            // Run.
            ActiveTask flee = Game.Tasks != null
                ? Game.Tasks.StartTask(new TaskDefinition { id = "flee_tower", title = "Kuleden kaç!", completion = TaskCompletion.Manual, targetId = "none", requiredCount = 1, timeCostMinutes = 0f })
                : null;
            if (Game.Flow != null) Game.Flow.SetPhase(GamePhase.Chase);
            yield return Wait(4.5f);
            // The tower is closed to the player for good: barred, and it stays barred.
            EchoStalker monster = EchoStalker.Instance;
            bool fromDoor = (DialogueText.StableHash(echoId + World.day) & 1u) == 0u;
            Vector3 playerPos = Game.Player != null ? Game.Player.transform.position : within;
            if (monster != null)
            {
                monster.SetLeash(YardCentre, YardLeash);
                if (fromDoor && entrance != null)
                {
                    // The bolt slides back from inside; it steps out, and the door is pulled shut behind it.
                    entrance.SetOpen(true);
                    if (Scares != null)
                    {
                        Scares.SoundAt(ScareSound.CreatureScream, within + Vector3.up * 1.6f, 1f, 80f);
                        if (Scares.Audio != null) Scares.Audio.Stinger(StingerKind.Big, 1f);
                    }
                    monster.BeginHunt(entrance.OutsidePoint(entrance.FramePosition, -1.2f));
                    Director.StartCoroutine(ShutBehind(entrance, monster));
                }
                else
                {
                    // Nothing at the door. It is already out here, somewhere the player is not looking.
                    Vector3 away = playerPos - (entrance != null ? entrance.FramePosition : YardCentre);
                    Vector3 spawn = EchoStalker.UnseenPointNear(playerPos, 9f, 16f, -away);
                    monster.BeginHunt(spawn);
                    if (Scares != null)
                    {
                        Scares.SoundAt(ScareSound.CreatureScream, spawn + Vector3.up * 1.6f, 1f, 80f);
                        if (Scares.Audio != null) Scares.Audio.Stinger(StingerKind.Big, 1f);
                    }
                }
            }

            // In the yard it gets them; past the edge of the trees the cold does. There is no back.
            bool fled = false;
            for (float t = 0f; t < 90f; t += Time.deltaTime)
            {
                if (monster != null && monster.HasReached) break;
                Vector3 p = Game.Player != null ? Game.Player.transform.position : Vector3.zero;
                p.y = 0f;
                if (Vector3.Distance(p, YardCentre) > FledDistance)
                {
                    fled = true;
                    break;
                }
                yield return null;
            }
            if (flee != null && Game.Tasks != null) Game.Tasks.CancelTask("flee_tower");

            if (!fled)
            {
                if (monster != null)
                {
                    monster.ClearLeash();
                    // Hiding somewhere in the yard only buys time: it does not stop until it has them.
                    for (float t = 0f; t < 40f && !monster.HasReached; t += Time.deltaTime) yield return null;
                }
                yield return EchoTakes();
                yield return Die("deaths.expelled.taken");
            }

            // It does not follow past the yard. It stands at the edge, watching, and then it is
            // gone. The storm finishes the job.
            yield return FreezeInTheWoods(monster);
        }

        /// <summary>Blood out of the guest-room door into the corridor: two sprays, then a pool.</summary>
        private IEnumerator GuestDoorGore()
        {
            Door guest = Door.Find("guest");
            if (guest == null) yield break;
            Renderer leaf = guest.GetComponentInChildren<Renderer>();
            // Middle of the doorway at floor level (the leaf, still shut, fills it).
            Vector3 frame = leaf != null ? new Vector3(leaf.bounds.center.x, guest.FramePosition.y, leaf.bounds.center.z) : guest.FramePosition;
            // Out of the room is away from where the guests sit.
            Transform seat = Cast != null ? Cast.SpotPoint("guest0") : null;
            Vector3 room = seat != null ? seat.position : frame - guest.transform.forward;
            Vector3 outward = frame - room;
            outward.y = 0f;
            outward.Normalize();
            // From the doorway itself (the leaf swings into the room, beside the opening).
            Vector3 mouth = new Vector3(frame.x, frame.y + 1.25f, frame.z) + outward * 0.1f;
            // Flung open from inside, all at once (as if something was thrown against it).
            guest.SetOpenImmediate(true);
            guest.PlayKnock(1f);
            yield return Wait(0.12f);
            BloodSpray.Burst(mouth, (outward + Vector3.up * 0.18f).normalized, 70, 6.5f, 20f);
            yield return Wait(1.5f);
            BloodSpray.Burst(mouth - Vector3.up * 0.35f, (outward + Vector3.up * 0.05f + Random.insideUnitSphere * 0.15f).normalized, 45, 5f, 28f);
            yield return Wait(0.8f);
            BloodSpray.Pool(new Vector3(frame.x, frame.y, frame.z) + outward * 0.05f, outward, 0.75f, 9f);
        }

        /// <summary>Once the thing is out on the step, the entrance swings shut behind it and stays barred.</summary>
        private static IEnumerator ShutBehind(Door entrance, EchoStalker monster)
        {
            for (float t = 0f; t < 6f; t += Time.deltaTime)
            {
                if (monster == null || entrance.SideOf(monster.transform.position) < -1.4f) break;
                yield return null;
            }
            entrance.SetOpen(false);
        }

        /// <summary>Lost in the trees in the blizzard: the cold closes in, the screen with it.</summary>
        private IEnumerator FreezeInTheWoods(EchoStalker monster)
        {
            yield return Think("expelled.fled");
            for (float t = 0f; t < 8f && monster != null && monster.gameObject.activeSelf; t += Time.deltaTime)
            {
                bool seen = Scares != null && Scares.IsSeen(monster.transform.position + Vector3.up * 1.6f);
                if (t > 3f && !seen) break;
                yield return null;
            }
            if (monster != null) monster.Vanish();
            if (Game.Weather != null) Game.Weather.SetOverride(1f, 4f);
            if (Scares != null)
            {
                Scares.Cam.Dread = 0.5f;
                if (Scares.Audio != null) Scares.Audio.Heart = 0.4f;
            }
            yield return Wait(6f);
            yield return Think("expelled.cold1");
            // Slower and slower; the light goes.
            PlayerMotor player = Game.Player;
            if (player != null) player.AddLock(this, PlayerLock.Move);
            if (Game.Fader != null) Director.StartCoroutine(Game.Fader.FadeOut(9f));
            yield return Wait(2.5f);
            yield return Think("expelled.cold2");
            yield return Wait(4f);
            yield return Die("deaths.frozen.expelled");
        }
    }
}
