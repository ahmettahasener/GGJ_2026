using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using Yanki.Core;
using Yanki.Dialogue;
using Yanki.Player;
using Yanki.World;

namespace Yanki.Scenario
{
    /// <summary>
    /// The evening questioning. A key starts it; then, one at a time, each resident stands against
    /// a wall in the dark under a single lamp, facing the operator, and answers. Questions asked on
    /// an earlier evening are not offered again (a human gets annoyed when made to repeat; the Echo
    /// says it again word for word). When everyone has been heard, they all stand in a row and the
    /// operator decides who, if anyone, goes out into the night.
    /// </summary>
    public abstract partial class StoryDay
    {
        private static readonly Vector3 StageOrigin = new Vector3(0f, -400f, 0f);
        private const int QuestionsPerEvening = 3;

        private static readonly string[] HumanRepeatLines =
        {
            "Dün söyledim ya. Aynı şeyi bir daha anlatmayacağım.",
            "Bunu bir kez daha mı soruyorsun? ...Kısaca: değişen bir şey yok.",
            "Beni yakalamaya mı çalışıyorsun? Dünküyle aynı. Ama kelimesi kelimesine hatırlamıyorum, kusura bakma.",
            "Aynı soruyu iki kez soran polislerle tanıştım. Sonunda hep yorgun düşen soran olur."
        };

        private static readonly string[] FixedKeys = { "interrogate.who", "interrogate.why", "interrogate.seen", "interrogate.secret" };
        private static readonly string[] FixedLabels =
        {
            "\"Kimsin sen, gerçekten?\"",
            "\"Neden buraya geldin?\"",
            "\"Dışarıda ne gördün?\"",
            "\"Benden sakladığın bir şey var mı?\""
        };

        // ------------------------------------------------------------------ the evening

        /// <summary>The whole evening round: the key prompt, one by one at the wall, then the row and the decision.</summary>
        protected IEnumerator EveningLineup(bool forcedExpel)
        {
            List<string> residents = Residents;
            if (residents.Count == 0) yield break;
            yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought,
                residents.Count == 1 ? "Yatmadan önce onunla konuşmalıyım. Yüzüne bakarak." : "Yatmadan önce hepsiyle tek tek konuşmalıyım. Soracağım şeyler var.");
            yield return Yanki.UI.KeyPrompt.WaitFor(Key.G, "[G]   Akşam sorgusunu başlat",
                () => (Game.Dialogue == null || !Game.Dialogue.IsBusy) && !BinocularView.Active);

            PlayerMotor player = Game.Player;
            Vector3 returnFeet = player != null ? player.transform.position - Vector3.up * 0.95f : Vector3.zero;
            Vector3 returnLook = player != null ? player.transform.position + player.transform.forward * 3f : Vector3.forward;
            var hold = new object();
            GameObject stage = EnsureStage();
            Camera cam = Camera.main;
            float baseFov = cam != null ? cam.fieldOfView : 60f;

            for (int i = 0; i < residents.Count; i++)
            {
                string id = residents[i];
                if (!Residents.Contains(id)) continue;
                yield return BlackCut(() =>
                {
                    stage.SetActive(true);
                    foreach (string other in residents) if (other != id && Cast != null) Cast.Hide(other);
                    // The player first, so the eyes of the one questioned are on them from the first frame.
                    PlacePlayer(StageOrigin + new Vector3(0f, 0f, -0.45f), StageOrigin + new Vector3(0f, 1.55f, 1.0f));
                    StandOnStage(id, StageOrigin + new Vector3(0f, 0f, 1.0f));
                    FrameInterrogation(player, cam, baseFov, 0f);
                }, 0.4f);
                if (player != null) player.AddLock(hold, PlayerLock.Move);
                yield return Wait(0.6f);
                // The evening a body was found: they talk first, and longer.
                if (KnowsDeathToday(id)) yield return AfterDeathTalk(id);
                else if (DeathToday) yield return NewcomerAfterDeath(id);
                yield return Interrogate(id, QuestionsPerEvening + (KnowsDeathToday(id) ? 2 : 0));
                if (player != null) player.RemoveLock(hold);
            }

            // Everyone at once, in a row, looking back.
            List<string> row = Residents;
            yield return BlackCut(() =>
            {
                float half = (row.Count - 1) * 0.5f;
                PlacePlayer(StageOrigin + new Vector3(0f, 0f, -1.0f), StageOrigin + new Vector3(0f, 1.45f, 1.3f));
                for (int i = 0; i < row.Count; i++) StandOnStage(row[i], StageOrigin + new Vector3(-half + i * 1.0f, 0f, 1.3f));
                FrameInterrogation(player, cam, baseFov, half);
            }, 0.4f);
            if (player != null) player.AddLock(hold, PlayerLock.Move);
            yield return Wait(0.8f);
            if (DeathToday) yield return BodyDecision();
            yield return AccuserDemands();

            var chosen = new Ref<string>();
            yield return ExpelChoice(forcedExpel, chosen);
            if (player != null) player.RemoveLock(hold);

            // Back to the tower, where the player was standing.
            yield return BlackCut(() =>
            {
                stage.SetActive(false);
                foreach (string id in Residents)
                {
                    Cast.ShowInGuestRoom(id);
                    GameObject body = Cast.Body(id);
                    var brain = body != null ? body.GetComponent<ResidentBrain>() : null;
                    if (brain != null) brain.Scripted = false;
                    LookAtPlayer look = body != null ? body.GetComponent<LookAtPlayer>() : null;
                    if (look != null) look.ClearLook();
                }
                if (!string.IsNullOrEmpty(chosen.Value) && Cast != null) Cast.Hide(chosen.Value);
                if (player != null) player.ClearLookLimit();
                if (cam != null) cam.fieldOfView = baseFov;
                PlacePlayer(returnFeet, returnLook);
            }, 0.5f);

            if (!string.IsNullOrEmpty(chosen.Value))
            {
                string other = Residents.FirstOrDefault(r => r != chosen.Value);
                yield return BanishedAtDoor(chosen.Value, other);
            }
        }

        /// <summary>Let in after today's death came to light: they only know the faces are wrong.</summary>
        private IEnumerator NewcomerAfterDeath(string id)
        {
            bool echo = IsEcho(id);
            if (Cast != null) Cast.SetTalking(id, true);
            yield return Lines(id, DialogueMode.Face, echo
                ? "Herkes bana bakıyor. Bir şey mi oldu ben gelmeden önce? Anlat. Dinliyorum."
                : "Ben bugün geldim. Burada bir şey olmuş, değil mi? Kimse söylemiyor ama yüzlerinden belli.");
            if (Cast != null) Cast.SetTalking(id, false);
        }

        /// <summary>
        /// The questioning is close: a narrower view, and the head kept on the people in front
        /// (enough to look along the row, not round at the dark).
        /// </summary>
        private static void FrameInterrogation(PlayerMotor player, Camera cam, float baseFov, float rowHalfWidth)
        {
            if (cam != null) cam.fieldOfView = baseFov - 8f;
            if (player != null) player.LimitLook(rowHalfWidth > 0.1f ? 42f : 30f, 22f);
        }

        /// <summary>Puts a resident on the stage, facing the player's spot, out of their routine.</summary>
        private void StandOnStage(string id, Vector3 feet)
        {
            if (Cast == null) return;
            GameObject body = Cast.Body(id);
            if (body == null) return;
            body.SetActive(true);
            var brain = body.GetComponent<ResidentBrain>();
            if (brain != null) brain.Scripted = true;
            var anchor = new GameObject("StageSpot").transform;
            anchor.SetPositionAndRotation(feet, Quaternion.LookRotation(Vector3.back));
            if (brain != null)
            {
                brain.Warp(anchor, false);
                brain.ForceStand();
            }
            else body.transform.SetPositionAndRotation(feet, anchor.rotation);
            Object.Destroy(anchor.gameObject);
            // Eyes on the player from the first frame, not swinging round from where they last looked.
            LookAtPlayer look = body.GetComponent<LookAtPlayer>();
            if (look != null)
            {
                look.ClearLook();
                look.Snap();
            }
            // No NavMesh down here: nothing else holds them to the floor, so their soles are put on it.
            var agent = body.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (agent != null) agent.enabled = false;
            var animator = body.GetComponent<Animator>();
            if (animator != null)
            {
                animator.applyRootMotion = false;
                // Standing still: no walk left over from before the cut, no talking gestures.
                if (animator.runtimeAnimatorController != null)
                    foreach (AnimatorControllerParameter p in animator.parameters)
                    {
                        if (p.type == AnimatorControllerParameterType.Float) animator.SetFloat(p.nameHash, 0f);
                        else if (p.type == AnimatorControllerParameterType.Bool) animator.SetBool(p.nameHash, false);
                    }
            }
            Director.StartCoroutine(GroundFeet(body, feet.y));
        }

        /// <summary>
        /// Once the pose has been evaluated, lifts or lowers the body so the lower sole rests on
        /// the floor, and keeps it there while they stand on the stage.
        /// </summary>
        private static IEnumerator GroundFeet(GameObject body, float floorY)
        {
            var animator = body.GetComponent<Animator>();
            if (animator == null || !animator.isHuman) yield break;
            Transform left = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            Transform right = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            if (left == null || right == null) yield break;
            var end = new WaitForEndOfFrame();
            Vector3 home = body.transform.position;
            // Measured once over a few frames of the standing pose, then set and left alone:
            // chasing the feet every frame made the body bob with the idle animation.
            float sum = 0f;
            int samples = 0;
            for (int frame = 0; frame < 8 && body != null && body.activeInHierarchy; frame++)
            {
                yield return end;
                if (body == null || (body.transform.position - home).sqrMagnitude > 0.5f) yield break; // moved on by a scene
                if (frame < 3) continue;
                // The ankle sits about 8 cm above the sole.
                sum += Mathf.Min(left.position.y, right.position.y) - 0.08f;
                samples++;
            }
            if (body == null || samples == 0) yield break;
            float error = floorY - sum / samples;
            if (Mathf.Abs(error) < 0.01f) yield break;
            Vector3 p = home;
            p.y += Mathf.Clamp(error, -0.5f, 0.5f);
            body.transform.position = p;
        }

        /// <summary>
        /// The room nobody can walk into: far below the world, a floor, a stained wall behind the
        /// person questioned, black all round, one lamp. Built once per scene, hidden when not used.
        /// </summary>
        private static GameObject EnsureStage()
        {
            GameObject existing = GameObject.Find("InterrogationStage");
            if (existing == null)
            {
                foreach (GameObject root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                    if (root.name == "InterrogationStage") existing = root;
            }
            if (existing != null) return existing;

            var stage = new GameObject("InterrogationStage");
            stage.transform.position = StageOrigin;
            Material wall = null;
            foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (r.name.StartsWith("SmallRoomWall") && r.sharedMaterial != null)
                {
                    wall = r.sharedMaterial;
                    break;
                }
            }

            void Box(string name, Vector3 local, Vector3 size, Color tint)
            {
                GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.name = name;
                box.transform.SetParent(stage.transform, false);
                box.transform.localPosition = local;
                box.transform.localScale = size;
                var renderer = box.GetComponent<MeshRenderer>();
                if (wall != null) renderer.sharedMaterial = wall;
                var block = new MaterialPropertyBlock();
                block.SetColor("_BaseColor", tint);
                renderer.SetPropertyBlock(block);
            }

            Box("Floor", new Vector3(0f, -0.1f, 0f), new Vector3(7f, 0.2f, 7f), new Color(0.06f, 0.055f, 0.05f));
            Box("Wall", new Vector3(0f, 2f, 2.35f), new Vector3(6.4f, 4.2f, 0.2f), new Color(0.36f, 0.33f, 0.3f));
            Color black = new Color(0.005f, 0.005f, 0.006f);
            Box("Left", new Vector3(-3.3f, 2f, 0f), new Vector3(0.2f, 4.4f, 7f), black);
            Box("Right", new Vector3(3.3f, 2f, 0f), new Vector3(0.2f, 4.4f, 7f), black);
            Box("Front", new Vector3(0f, 2f, -3.4f), new Vector3(6.8f, 4.4f, 0.2f), black);
            Box("Ceiling", new Vector3(0f, 4.2f, 0f), new Vector3(7f, 0.2f, 7f), black);

            var keyGo = new GameObject("Lamp");
            keyGo.transform.SetParent(stage.transform, false);
            keyGo.transform.localPosition = new Vector3(0.6f, 3.3f, -0.4f);
            keyGo.transform.LookAt(StageOrigin + new Vector3(0f, 1.3f, 1.4f));
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Spot;
            key.range = 7.5f;
            key.spotAngle = 62f;
            key.innerSpotAngle = 30f;
            key.intensity = 9f;
            key.color = new Color(1f, 0.88f, 0.7f);
            key.shadows = LightShadows.Soft;

            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(stage.transform, false);
            fillGo.transform.localPosition = new Vector3(-1.2f, 1.7f, -1.5f);
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Point;
            fill.range = 4.5f;
            fill.intensity = 0.4f;
            fill.color = new Color(0.6f, 0.68f, 0.85f);
            fill.shadows = LightShadows.None;

            // Indoors: no snow falling through the ceiling, no storm in the ears.
            var volumeGo = new GameObject("Indoors");
            volumeGo.transform.SetParent(stage.transform, false);
            var trigger = volumeGo.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, 2f, 0f);
            trigger.size = new Vector3(6.4f, 4.2f, 6.6f);
            volumeGo.AddComponent<Yanki.Atmosphere.InteriorVolume>();

            stage.SetActive(false);
            return stage;
        }

        // ------------------------------------------------------------------ the questions

        private string AskedFlag(string id, int action) => "asked:" + id + ":" + action;

        /// <summary>
        /// Questions one resident. Up to maxQuestions; questions from earlier evenings are not
        /// offered again, but "say it again" compares today's telling with yesterday's.
        /// </summary>
        protected IEnumerator Interrogate(string id, int maxQuestions = QuestionsPerEvening)
        {
            NpcRecord record = World.Get(id);
            bool echo = IsEcho(id);
            var tonight = new HashSet<int>();
            var choice = new ChoiceResult();
            // Two of the others to ask about tonight (a different pair each evening).
            List<string> others = Residents.Where(r => r != id).OrderBy(_ => Random.value).Take(2).ToList();
            string accuser = AccuserOf(id);
            string accusedByMe = TargetOf(id);
            int day = World.day;
            bool defendedTonight = false;
            int asked = 0;
            while (asked < maxQuestions)
            {
                var labels = new List<string>();
                var actions = new List<int>();
                void Offer(int action, string label)
                {
                    if (tonight.Contains(action)) return;
                    labels.Add(label);
                    actions.Add(action);
                }

                if (accuser != null && !World.HasFlag("answered:" + id + ":" + accuser))
                    Offer(200, "\"" + Name(accuser) + " senden şüpheleniyor. Konu: " + TopicWords(accuser, id) + ".\"");
                if (accuser != null && defendedTonight)
                    Offer(201, "\"Kanıtla. Söylediğin doğruysa göster.\"");
                if (accusedByMe != null && !World.HasFlag("proved:" + id + ":" + accusedByMe + ":" + day))
                    Offer(210, "\"" + Name(accusedByMe) + " hakkında kanıtın ne?\"");
                if (World.HasFlag("slipped:" + id))
                    Offer(7, "\"Dün başka türlü anlatmıştın.\"");
                if (!World.HasFlag("today:" + id + ":" + day))
                    Offer(5, "\"Bugün ne gördün?\"");
                if (Residents.Count > 1 && !World.HasFlag("trustround:" + id + ":" + day))
                    Offer(6, "\"Burada kime güveniyorsun?\"");
                // The evening a body was found: the questions are about that.
                if (KnowsDeathToday(id))
                    for (int d = 0; d < DeathQuestions.Length; d++)
                        if (!World.HasFlag("deathq:" + id + ":" + d + ":" + day)) Offer(400 + d, DeathQuestions[d]);
                // What they did today, what was found on them.
                foreach ((int action, string label) in TrackQuestions(id, day)) Offer(action, label);
                for (int q = 0; q < FixedKeys.Length; q++)
                    if (!World.HasFlag(AskedFlag(id, q))) Offer(q, FixedLabels[q]);
                if (record == null || record.storyHeard < 3) Offer(4, record != null && record.storyHeard > 0 ? "\"Dün yarım kalan şeyi anlat.\"" : "\"Bir şey anlat.\"");
                foreach (string seen in World.SightingsOf(id))
                {
                    int index = SightingKeys.IndexOf(seen);
                    if (index < 0) continue;
                    int action = 10 + index;
                    if (!World.HasFlag(AskedFlag(id, action)) && SightingQuestions.TryGetValue(seen, out string question)) Offer(action, question);
                }
                for (int o = 0; o < others.Count; o++)
                    if (!World.HasFlag("askedAbout:" + id + ":" + others[o] + ":" + day)) Offer(100 + o, "\"" + Name(others[o]) + " hakkında ne düşünüyorsun?\"");
                bool anyBefore = false;
                for (int q = 0; q < FixedKeys.Length; q++) anyBefore |= World.HasFlag(AskedFlag(id, q)) && !tonight.Contains(q);
                if (anyBefore) Offer(300, "\"Dün bana anlattığını bir daha anlat.\"");
                labels.Add("Bitir");
                actions.Add(9);

                int left = maxQuestions - asked;
                yield return Choose(choice, "Sorgu: " + Name(id) + "   (" + left + " soru hakkın var)", labels.ToArray());
                int pick = actions[Mathf.Clamp(choice.Index, 0, actions.Count - 1)];
                if (pick == 9) break;
                tonight.Add(pick);
                asked++;

                if (pick >= 0 && pick < FixedKeys.Length)
                {
                    World.SetFlag(AskedFlag(id, pick));
                    yield return NpcSay(id, FixedKeys[pick]);
                    yield return MaybeMentionBigMan(id, pick);
                    if (pick == 3 && record != null) record.suspicion = Mathf.Min(2, record.suspicion + 1);
                }
                else if (pick == 4)
                {
                    if (record != null && record.suspicion >= 2) yield return NpcSay(id, "story.refuse");
                    else
                    {
                        int part = record != null ? Mathf.Min(3, record.storyHeard + 1) : 1;
                        if (record != null) record.storyHeard = part;
                        yield return NpcSay(id, StoryKey(id, part));
                    }
                }
                else if (pick >= 10 && pick < 10 + SightingKeys.Count)
                {
                    World.SetFlag(AskedFlag(id, pick));
                    yield return SightingAnswer(id, SightingKeys[pick - 10]);
                }
                else if (pick >= 100 && pick < 200)
                {
                    string other = others[pick - 100];
                    World.SetFlag("askedAbout:" + id + ":" + other + ":" + day);
                    yield return OpinionToday(id, other);
                }
                else if (pick == 200)
                {
                    World.SetFlag("answered:" + id + ":" + accuser);
                    yield return Defend(id, accuser);
                    defendedTonight = true;
                }
                else if (pick == 201)
                {
                    yield return ProofFromAccused(id, accuser);
                }
                else if (pick == 210)
                {
                    World.SetFlag("proved:" + id + ":" + accusedByMe + ":" + day);
                    yield return ProofFromAccuser(id, accusedByMe);
                }
                else if (pick == 5)
                {
                    World.SetFlag("today:" + id + ":" + day);
                    yield return TodayAnswer(id);
                }
                else if (pick == 6)
                {
                    World.SetFlag("trustround:" + id + ":" + day);
                    yield return TrustRound(id);
                }
                else if (pick == 7)
                {
                    yield return ConfrontSlip(id);
                }
                else if (pick >= 400 && pick < 400 + DeathQuestions.Length)
                {
                    World.SetFlag("deathq:" + id + ":" + (pick - 400) + ":" + day);
                    yield return DeathAnswer(id, pick - 400);
                }
                else if (pick >= 500 && pick < 520)
                {
                    yield return TrackAnswer(id, pick, day);
                }
                else if (pick == 300)
                {
                    yield return RepeatTelling(id, echo);
                }

                if (echo && Random.value < 0.3f && Game.Dialogue != null) Game.Dialogue.Bark(id, "bark.echo.slip", Tier(id), true);
            }

            // Sometimes they turn it around and ask the player something.
            if (Random.value < 0.4f) yield return GuestAsksPlayer(id);
        }

        /// <summary>
        /// "Tell it again." A person retells it differently, irritated, and short. The Echo plays it
        /// back exactly as before.
        /// </summary>
        private IEnumerator RepeatTelling(string id, bool echo)
        {
            var before = new List<int>();
            for (int q = 0; q < FixedKeys.Length; q++) if (World.HasFlag(AskedFlag(id, q))) before.Add(q);
            if (before.Count == 0) yield break;
            int pick = before[Random.Range(0, before.Count)];
            if (echo)
            {
                yield return NpcSay(id, FixedKeys[pick]);
                yield return Lines(DialogueRunner.OperatorId, DialogueMode.Thought, "Aynı kelimeler. Aynı yerde duraksadı. Dün de tam orada durmuştu.");
            }
            else
            {
                Cast.SetTalking(id, true);
                yield return Lines(id, DialogueMode.Face, HumanRepeatLines[Random.Range(0, HumanRepeatLines.Length)]);
                Cast.SetTalking(id, false);
            }
        }

        // ------------------------------------------------------------------ accusations

        /// <summary>Whom this resident accused today, if anyone still here.</summary>
        private string TargetOf(string accuser)
        {
            foreach (string flag in World.flags)
            {
                if (!flag.StartsWith("accused:" + accuser + ":")) continue;
                string[] parts = flag.Split(':');
                if (parts.Length >= 4 && parts[3] == World.day.ToString() && Residents.Contains(parts[2])) return parts[2];
            }
            return null;
        }

        private string AccuserOf(string target)
        {
            foreach (string flag in World.flags)
            {
                if (!flag.StartsWith("accused:")) continue;
                string[] parts = flag.Split(':');
                if (parts.Length >= 3 && parts[2] == target && Residents.Contains(parts[1])) return parts[1];
            }
            return null;
        }

        /// <summary>Before the decision, whoever accused someone today demands they go.</summary>
        private IEnumerator AccuserDemands()
        {
            foreach (string flag in World.flags.ToList())
            {
                if (!flag.StartsWith("accused:")) continue;
                string[] parts = flag.Split(':');
                if (parts.Length < 4 || parts[3] != World.day.ToString()) continue;
                string accuser = parts[1], target = parts[2];
                if (!Residents.Contains(accuser) || !Residents.Contains(target)) continue;
                if (IsEcho(accuser)) yield return NpcSay(accuser, "echo.persuade", Name(target));
                else
                {
                    Cast.SetTalking(accuser, true);
                    yield return Lines(accuser, DialogueMode.Face, "Bu sabah söylediğimi unutmadın, değil mi? " + Name(target) + ". " + Topics[TopicOf(accuser, target)].question.Substring(0, 1).ToUpper() + Topics[TopicOf(accuser, target)].question.Substring(1) + ". Bu gece burada kalırsa ben gözümü kırpmam.");
                    Cast.SetTalking(accuser, false);
                }
                World.SetFlag("demanded:" + accuser + ":" + target + ":" + World.day);
                yield break;
            }
        }
    }
}
