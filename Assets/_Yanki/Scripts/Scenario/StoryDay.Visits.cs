using System.Collections;
using System.Linq;
using UnityEngine;
using Yanki.Core;
using Yanki.Dialogue;
using Yanki.World;

namespace Yanki.Scenario
{
    /// <summary>
    /// The operator shut in the radio room: now and then one of the guests comes up, knocks and
    /// calls through the door. Where have you been, any news on the radio, how long can we stay;
    /// sometimes something about one of the others, sometimes something that should not be said.
    /// Opened, the talk goes on in the doorway; left shut, they give up after a while and go back
    /// down. (With the door open they simply come in, as anyone would.)
    /// </summary>
    public abstract partial class StoryDay
    {
        private static readonly string[] KnockOpeners =
        {
            "Orada mısın? Saatlerdir sesin çıkmıyor.",
            "Telsizden bir şey var mı? Bir haber, bir ses, herhangi bir şey?",
            "Ne zamana kadar kalabiliriz burada? Kimse bir şey söylemiyor.",
            "Aşağıda herkes seni soruyor. Neredesin diye.",
            "Kapıyı neden kapattın? Bizden mi saklanıyorsun?"
        };

        private static readonly string[] KnockAboutOther =
        {
            "{0} hakkında sana anlatmam gereken şeyler var. Burada konuşamam.",
            "{0} gece kalktı. Uzun süre pencerenin önünde durdu. Sana söylemem gerektiğini düşündüm.",
            "{0} senin hakkında konuşuyor. Aşağıda, sen yokken."
        };

        private static readonly string[] KnockEcho =
        {
            "Aç. İçeride yalnız olmadığını biliyorum.",
            "Kapıyı kilitlemek seni korur mu sanıyorsun? Ahşap bu. Sadece ahşap.",
            "Nefesini duyuyorum. Kapının tam arkasındasın.",
            "Bir dakikalığına aç. Yüzünü görmek istiyorum. Sadece yüzünü."
        };

        private static readonly string[] KnockGiveUp =
        {
            "Peki. Burada değilmişsin gibi yapalım.",
            "Neyse. Sonra gelirim.",
            "Tamam. Ben aşağıdayım. Hep aşağıdayım."
        };

        private static readonly string[] DoorwayGreet =
        {
            "Ah, oradasın. Bir an kapıyı açmayacaksın sandım.",
            "Rahatsız etmek istemedim. Bir şey soracaktım.",
            "Yüzün bembeyaz. Uyudun mu hiç?"
        };

        /// <summary>
        /// Comes up to the shut radio-room door, knocks, calls through it, and waits. If the player
        /// opens, they talk in the doorway; if not, they leave with a last line.
        /// </summary>
        protected IEnumerator KnockAtRadioDoor(string id, ResidentBrain brain, Door door)
        {
            GameObject body = Cast != null ? Cast.Body(id) : null;
            if (body == null || brain == null || door == null) yield break;
            Vector3 player = Game.Player.transform.position;
            Vector3 mid = door.FramePosition;
            Renderer leaf = door.GetComponentInChildren<Renderer>();
            if (leaf != null) mid = new Vector3(leaf.bounds.center.x, door.FramePosition.y, leaf.bounds.center.z);
            Vector3 outside = door.OutsidePoint(mid, 0.75f);
            if (UnityEngine.AI.NavMesh.SamplePosition(outside, out UnityEngine.AI.NavMeshHit hit, 0.8f, UnityEngine.AI.NavMesh.AllAreas)) outside = hit.position;

            brain.Scripted = true;
            brain.KeepShut = door;
            yield return brain.Go(outside, 1.1f, 0.1f, 40f, () => door.OpenAmount > 0.2f);
            bool echo = IsEcho(id);
            // Face the door.
            Vector3 face = mid - body.transform.position;
            face.y = 0f;
            if (face.sqrMagnitude > 0.01f) body.transform.rotation = Quaternion.LookRotation(face);

            bool opened = door.OpenAmount > 0.2f;
            if (!opened && Vector3.Distance(body.transform.position, outside) < 1f)
            {
                door.PlayKnock(0.9f);
                yield return Wait(1.6f);
                string first = echo && World.day >= 5 && Random.value < 0.5f
                    ? KnockEcho[Random.Range(0, KnockEcho.Length)]
                    : KnockOpeners[Random.Range(0, KnockOpeners.Length)];
                if (door.OpenAmount < 0.2f) yield return Game.Dialogue.SayLinesTimed(id, new[] { first });

                // Sometimes they have something to say about one of the others.
                string other = Residents.Where(r => r != id).OrderBy(_ => Random.value).FirstOrDefault();
                if (door.OpenAmount < 0.2f && other != null && Random.value < 0.45f)
                {
                    yield return Wait(2.5f);
                    door.PlayKnock(0.6f);
                    yield return Wait(1f);
                    string line = string.Format(KnockAboutOther[Random.Range(0, KnockAboutOther.Length)], Name(other));
                    if (door.OpenAmount < 0.2f) yield return Game.Dialogue.SayLinesTimed(id, new[] { line });
                }

                // Waiting: a second knock, then they give up.
                for (float t = 0f; t < 22f && door.OpenAmount < 0.2f; t += Time.deltaTime)
                {
                    if (t > 9f && t - Time.deltaTime <= 9f) door.PlayKnock(echo ? 1f : 0.7f);
                    yield return null;
                }
                opened = door.OpenAmount > 0.2f;
                if (!opened && Game.Dialogue != null && !Game.Dialogue.IsBusy)
                    yield return Game.Dialogue.SayLinesTimed(id, new[] { KnockGiveUp[Random.Range(0, KnockGiveUp.Length)] });
            }

            if (opened && Game.Player != null && Game.Dialogue != null)
            {
                // In the doorway, face to face.
                yield return Wait(0.4f);
                Vector3 to = Game.Player.transform.position - body.transform.position;
                to.y = 0f;
                if (to.sqrMagnitude > 0.01f) body.transform.rotation = Quaternion.LookRotation(to);
                if (Cast != null) Cast.SetTalking(id, true);
                yield return Lines(id, DialogueMode.Face, DoorwayGreet[Random.Range(0, DoorwayGreet.Length)]);
                if (Cast != null) Cast.SetTalking(id, false);
                if (Speaker(id) != null && Speaker(id).Asks.Count > 0) yield return GuestAsksPlayer(id);
            }

            brain.KeepShut = null;
            brain.Scripted = false;
            if (brain.isActiveAndEnabled) brain.WalkHome();
        }
    }
}
