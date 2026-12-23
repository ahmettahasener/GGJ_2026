using UnityEditor;
using UnityEngine;
using Yanki.Player;
using Yanki.Scenario.Scares;
using Yanki.World;

namespace Yanki.EditorTools
{
    /// <summary>
    /// The scare stage: the black figure glimpsed in the trees and at windows, the scare sounds and
    /// the anchors the scare director uses (outside every window, the yard spot for the double).
    /// </summary>
    public static partial class YankiLevelBuilder
    {
        private static void BuildScares(Transform story)
        {
            var root = new GameObject("Scares").transform;
            root.SetParent(story, false);

            ShadowFigure figure = BuildShadowFigure(root);

            var heart = root.gameObject.AddComponent<AudioSource>();
            heart.playOnAwake = false;
            heart.spatialBlend = 0f;
            var sounds = root.gameObject.AddComponent<ScareAudio>();
            sounds.Configure(heart,
                Clip("fısıltı.wav"), Clip("çığlık.wav"), Clip("aralikli hirlama.wav"), Clip("kapi tiktik.wav"),
                Clip("ışıkların gelip gitmesi.wav"), Clip("tahtada ayak sesi.ogg"), null);
            sounds.ConfigureLibrary(BuildHorrorSounds());

            var director = root.gameObject.AddComponent<ScareDirector>();
            director.Configure(figure, sounds);
            SetRefs(director, ("screenBloodShader", Shader.Find("Hidden/Yanki/ScreenBlood")));

            Transform anchors = Group("Anchors", root);
            const float mainEyes = GroundFloor + 1.5f, radioEyes = GroundFloor + 1.525f, out_ = 0.5f;
            // Outside each window, at eye height; forward points away from the room.
            Window(director, anchors, "window_guest_south_a", new Vector3(-5.5f, mainEyes, -BZ - out_), Vector3.back);
            Window(director, anchors, "window_guest_south_b", new Vector3(-1.5f, mainEyes, -BZ - out_), Vector3.back);
            Window(director, anchors, "window_guest_south_c", new Vector3(2.5f, mainEyes, -BZ - out_), Vector3.back);
            Window(director, anchors, "window_guest_west", new Vector3(-BX - out_, mainEyes, -2.6f), Vector3.left);
            Window(director, anchors, "window_small_west", new Vector3(-BX - out_, mainEyes, 3.3f), Vector3.left);
            Window(director, anchors, "window_small_north", new Vector3(-5.2f, mainEyes, BZ + out_), Vector3.forward);
            Window(director, anchors, "window_radio_west", new Vector3(RadioX0 - out_, radioEyes, 8.75f), Vector3.left);
            Window(director, anchors, "window_radio_east", new Vector3(BX + out_, radioEyes, 8.75f), Vector3.right);
            Window(director, anchors, "window_radio_north_a", new Vector3(3.7f, radioEyes, RadioZ1 + out_), Vector3.forward);
            Window(director, anchors, "window_radio_north_b", new Vector3(6.3f, radioEyes, RadioZ1 + out_), Vector3.forward);

            Point(director, anchors, "yard_double", OnGround(new Vector3(-1.5f, 0f, -17f)), Vector3.forward);
            Point(director, anchors, "radio_desk", new Vector3(5.2f, GroundFloor + 1.0f, 10.4f), Vector3.forward);
            Point(director, anchors, "roof", new Vector3(0f, RoofTop + 0.5f, 0f), Vector3.forward);
            Point(director, anchors, "fuse_room", new Vector3(-3.7f, BasementFloor + 1.2f, 1.4f), Vector3.forward);
        }

        private static AudioClip Clip(string file) => AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/My Audios/SFX/" + file);

        /// <summary>From the CC0 wood and door set (ThirdParty/WoodAudio, see its CREDITS.md).</summary>
        private static AudioClip WoodClip(string file) => AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Yanki/ThirdParty/WoodAudio/" + file);

        private static void Window(ScareDirector director, Transform parent, string name, Vector3 at, Vector3 outward)
        {
            Point(director, parent, name, at, outward);
        }

        private static void Point(ScareDirector director, Transform parent, string name, Vector3 at, Vector3 forward)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(forward));
            director.AddAnchor(name, go.transform);
        }

        /// <summary>The Echo's creature body again, but flat black: a hole in the shape of it.</summary>
        private static ShadowFigure BuildShadowFigure(Transform parent)
        {
            var root = new GameObject("ShadowFigure").transform;
            root.SetParent(parent, false);
            root.position = new Vector3(0f, -130f, 0f);
            Material black = SaveMaterial("M_ShadowFigure", Shader.Find("Yanki/PropLit"), m =>
            {
                m.SetColor("_BaseColor", new Color(0.008f, 0.008f, 0.01f));
                m.SetFloat("_Roughness", 1f);
                if (m.HasProperty("_SnowAmount")) m.SetFloat("_SnowAmount", 0f);
            });
            // A little taller than the Echo itself: seen far off, it should look too big.
            GameObject body = CreatureBody(root, "ShadowBody", 1.05f, black, ShadowController());
            if (body == null) return root.gameObject.AddComponent<ShadowFigure>();
            var animator = body.GetComponent<Animator>();

            var figure = root.gameObject.AddComponent<ShadowFigure>();
            figure.Configure(animator, Deep(body.transform, EchoHead), Deep(body.transform, EchoChest));
            return figure;
        }
    }
}
