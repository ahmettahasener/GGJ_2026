using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Yanki.World;

namespace Yanki.EditorTools
{
    /// <summary>
    /// The Echo's real body: a flayed, eyeless creature with a split mouth ("3D Horror Game Monster"
    /// by HorrorGameMaker.com, CC0). Its Maya rig has generic, repeated joint names, so the builder
    /// gives every joint a unique name and builds a humanoid avatar for it by hand (in a T-pose it
    /// is put into first). That lets it play fast, predatory humanoid motion from the Quaternius
    /// animation libraries (CC0): a crouched stalk, a flat-out sprint, a still stand.
    /// The same body, flat black, is the shadow glimpsed between the trees.
    /// </summary>
    public static partial class YankiLevelBuilder
    {
        private const string EchoModelFolder = "Assets/_Yanki/ThirdParty/HorrorMonster";
        private const string QuaterniusFolder = "Assets/_Yanki/ThirdParty/QuaterniusAnimations";
        // "Original" (raw, bloody) or "Black" (the darker skin set).
        private const string EchoSkinSet = "Original";

        // Bones on the creature rig (unique names after PrepareCreatureRig).
        private const string EchoHips = "joint1";
        private const string EchoSpine = "joint2";
        private const string EchoChest = "joint3";
        private const string EchoHead = "joint4";
        private const string EchoJaw = "Jaw";
        // Upper snout: from the head bone it points out of the face.
        private const string EchoFaceTip = "joint20";

        private static RuntimeAnimatorController echoController, shadowController;
        private static Avatar echoAvatar;

        /// <summary>Kept active (it hides itself on Awake) far under the map.</summary>
        private static void BuildEcho(Transform story)
        {
            var root = new GameObject("Echo").transform;
            root.SetParent(story, false);
            root.position = new Vector3(0f, -120f, 0f);
            // 2.06 m: just under the 2.1 m door frames (and it runs low).
            GameObject body = CreatureBody(root, "EchoBody", 0.95f, EchoSkinMaterial(), EchoController());
            if (body == null) return;
            var animator = body.GetComponent<Animator>();

            var voice = root.gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 1f;
            voice.minDistance = 3f;
            voice.maxDistance = 45f;
            voice.rolloffMode = AudioRolloffMode.Linear;
            var stalker = root.gameObject.AddComponent<EchoStalker>();
            stalker.Configure(animator, voice,
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/My Audios/SFX/jumpscare sesi.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/My Audios/SFX/aralikli hirlama.wav"));
            Transform t = body.transform;
            // Humanoid bones come from the avatar; the jaw opens round its local +Z on this rig.
            stalker.ConfigureRig(Deep(t, EchoHead), Deep(t, EchoChest), Deep(t, EchoSpine), null, null, null, null,
                Deep(t, EchoJaw), Vector3.forward, Deep(t, EchoFaceTip));
            // Its head is big and its skin pale and wet: kept a little further off, lit softer,
            // the jaw dropped just far enough to bare every tooth, hands wide of the face.
            stalker.ConfigureLunge(1.1f, 38f, 0.5f, 0.85f);
        }

        /// <summary>
        /// An instance of the creature under <paramref name="parent"/>: Maya leftovers stripped,
        /// joints renamed, the humanoid avatar and the given controller, one material on the skin.
        /// </summary>
        private static GameObject CreatureBody(Transform parent, string name, float scale, Material skin, RuntimeAnimatorController controller)
        {
            GameObject model = PrepareEchoModel();
            if (model == null)
            {
                Debug.LogWarning("[Yanki] Echo creature model missing under " + EchoModelFolder);
                return null;
            }
            var body = (GameObject)PrefabUtility.InstantiatePrefab(model);
            PrefabUtility.UnpackPrefabInstance(body, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            body.name = name;
            body.transform.SetParent(parent, false);
            body.transform.localPosition = Vector3.zero;
            body.transform.localRotation = Quaternion.identity;
            body.transform.localScale = Vector3.one * scale;
            PrepareCreatureRig(body);

            var animator = body.GetComponent<Animator>();
            if (animator == null) animator = body.AddComponent<Animator>();
            animator.avatar = EchoAvatar();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            foreach (SkinnedMeshRenderer smr in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mats = new Material[smr.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = skin;
                smr.sharedMaterials = mats;
                smr.updateWhenOffscreen = true;
                smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            return body;
        }

        /// <summary>
        /// Strips the Maya scene leftovers (curves, IK handles, locators, grease pencil planes,
        /// proxy cubes) and makes every joint name unique: the right side's joints are suffixed _R,
        /// the left's _L, and the repeated finger joints get their parent's name as well. A humanoid
        /// avatar binds bones by name, so the avatar and every body must be renamed the same way.
        /// </summary>
        private static void PrepareCreatureRig(GameObject body)
        {
            var junk = new List<GameObject>();
            foreach (Transform child in body.transform)
            {
                string n = child.name;
                if (n.StartsWith("curve") || n.StartsWith("ikHandle") || n.StartsWith("locator") || n.StartsWith("pCube")
                    || n.StartsWith("greasePencil") || n.StartsWith("transform"))
                    junk.Add(child.gameObject);
            }
            foreach (GameObject go in junk) Object.DestroyImmediate(go);

            Transform hips = body.transform.Find(EchoHips);
            if (hips == null) return;
            Transform chest = hips.Find("joint2/joint3");
            SuffixBelow(chest != null ? chest.Find("Clav_L") : null, "_L");
            SuffixBelow(chest != null ? chest.Find("Clav_R") : null, "_R");
            foreach (string leg in new[] { "joint5", "joint64" })
            {
                Transform l = hips.Find(leg);
                if (l == null) continue;
                // The model faces +Z: its left is -X.
                bool left = body.transform.InverseTransformPoint(l.position).x < 0f;
                SuffixBelow(l, left ? "_L" : "_R");
            }
            var used = new HashSet<string>();
            foreach (Transform t in body.GetComponentsInChildren<Transform>(true))
            {
                if (t == body.transform) continue;
                if (used.Contains(t.name) && t.parent != null) t.name = t.name + "_" + t.parent.name;
                string unique = t.name;
                for (int i = 2; used.Contains(unique); i++) unique = t.name + "_" + i;
                t.name = unique;
                used.Add(unique);
            }
        }

        private static void SuffixBelow(Transform top, string suffix)
        {
            if (top == null) return;
            foreach (Transform t in top.GetComponentsInChildren<Transform>(true))
                if (t != top && !t.name.EndsWith(suffix)) t.name += suffix;
        }

        private static Transform Deep(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        /// <summary>
        /// The creature's humanoid avatar, built once per build from a renamed copy put into a
        /// T-pose: spine and neck straight up, the face forward, arms straight out to the sides,
        /// legs straight down, feet forward.
        /// </summary>
        private static Avatar EchoAvatar()
        {
            if (echoAvatar != null) return echoAvatar;
            GameObject model = PrepareEchoModel();
            if (model == null) return null;
            var rig = (GameObject)PrefabUtility.InstantiatePrefab(model);
            PrefabUtility.UnpackPrefabInstance(rig, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            rig.name = "EchoRig";
            rig.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            PrepareCreatureRig(rig);
            Transform r = rig.transform;
            Transform hips = Deep(r, EchoHips);
            Transform j5 = Deep(r, "joint5"), j64 = Deep(r, "joint64");
            Transform legL = j5 != null && j5.Find("joint6_L") != null ? j5 : j64;
            Transform legR = legL == j5 ? j64 : j5;

            // Into the T-pose, parents first.
            Point(Deep(r, EchoSpine), Deep(r, EchoChest), Vector3.up);
            Point(Deep(r, EchoChest), Deep(r, EchoHead), Vector3.up);
            Transform head = Deep(r, EchoHead);
            Transform top = Deep(r, "joint16");
            Transform snout = Deep(r, EchoFaceTip);
            if (head != null && top != null && snout != null)
            {
                Vector3 up = (top.position - head.position).normalized;
                Vector3 fwd = Vector3.ProjectOnPlane(snout.position - head.position, up).normalized;
                head.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up) * Quaternion.Inverse(Quaternion.LookRotation(fwd, up)) * head.rotation;
            }
            foreach (string side in new[] { "_L", "_R" })
            {
                Vector3 outward = side == "_L" ? Vector3.left : Vector3.right;
                Transform clav = Deep(r, "Clav" + side);
                Point(clav, Deep(r, "joint14" + side), outward);
                Point(Deep(r, "joint14" + side), Deep(r, "joint11" + side), outward);
                Point(Deep(r, "joint11" + side), Deep(r, "joint12" + side), outward);
                Point(Deep(r, "joint12" + side), Deep(r, "joint13" + side), outward);
                Transform leg = side == "_L" ? legL : legR;
                Point(leg, Deep(r, "joint6" + side), Vector3.down);
                Point(Deep(r, "joint6" + side), Deep(r, "joint7" + side), Vector3.down);
                Point(Deep(r, "joint7" + side), Deep(r, "joint8" + side), Vector3.forward);
                Point(Deep(r, "joint8" + side), Deep(r, "joint9" + side), Vector3.forward);
            }

            var human = new List<HumanBone>();
            void Map(HumanBodyBones bone, Transform t)
            {
                if (t == null) return;
                var hb = new HumanBone { boneName = t.name, humanName = HumanTrait.BoneName[(int)bone] };
                hb.limit.useDefaultValues = true;
                human.Add(hb);
            }
            Map(HumanBodyBones.Hips, hips);
            Map(HumanBodyBones.Spine, Deep(r, EchoSpine));
            Map(HumanBodyBones.Chest, Deep(r, EchoChest));
            Map(HumanBodyBones.Head, head);
            Map(HumanBodyBones.Jaw, Deep(r, EchoJaw));
            Map(HumanBodyBones.LeftShoulder, Deep(r, "Clav_L"));
            Map(HumanBodyBones.LeftUpperArm, Deep(r, "joint14_L"));
            Map(HumanBodyBones.LeftLowerArm, Deep(r, "joint11_L"));
            Map(HumanBodyBones.LeftHand, Deep(r, "joint12_L"));
            Map(HumanBodyBones.RightShoulder, Deep(r, "Clav_R"));
            Map(HumanBodyBones.RightUpperArm, Deep(r, "joint14_R"));
            Map(HumanBodyBones.RightLowerArm, Deep(r, "joint11_R"));
            Map(HumanBodyBones.RightHand, Deep(r, "joint12_R"));
            Map(HumanBodyBones.LeftUpperLeg, legL);
            Map(HumanBodyBones.LeftLowerLeg, Deep(r, "joint6_L"));
            Map(HumanBodyBones.LeftFoot, Deep(r, "joint7_L"));
            Map(HumanBodyBones.LeftToes, Deep(r, "joint8_L"));
            Map(HumanBodyBones.RightUpperLeg, legR);
            Map(HumanBodyBones.RightLowerLeg, Deep(r, "joint6_R"));
            Map(HumanBodyBones.RightFoot, Deep(r, "joint7_R"));
            Map(HumanBodyBones.RightToes, Deep(r, "joint8_R"));

            var skeleton = new List<SkeletonBone>();
            foreach (Transform t in rig.GetComponentsInChildren<Transform>(true))
                skeleton.Add(new SkeletonBone { name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale });

            var description = new HumanDescription
            {
                human = human.ToArray(),
                skeleton = skeleton.ToArray(),
                upperArmTwist = 0.5f,
                lowerArmTwist = 0.5f,
                upperLegTwist = 0.5f,
                lowerLegTwist = 0.5f,
                armStretch = 0.05f,
                legStretch = 0.05f,
                feetSpacing = 0f,
                hasTranslationDoF = false
            };
            Avatar avatar = AvatarBuilder.BuildHumanAvatar(rig, description);
            Object.DestroyImmediate(rig);
            if (avatar == null || !avatar.isValid || !avatar.isHuman)
            {
                Debug.LogWarning("[Yanki] Echo humanoid avatar is not valid.");
                return null;
            }
            avatar.name = "EchoCreatureAvatar";
            string path = $"{GeneratedFolder}/Animation/EchoCreatureAvatar.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(avatar, path);
            echoAvatar = avatar;
            return avatar;
        }

        /// <summary>Turns <paramref name="bone"/> so its child lies in <paramref name="direction"/> (world).</summary>
        private static void Point(Transform bone, Transform child, Vector3 direction)
        {
            if (bone == null || child == null) return;
            Vector3 current = child.position - bone.position;
            if (current.sqrMagnitude < 1e-8f) return;
            bone.rotation = Quaternion.FromToRotation(current, direction) * bone.rotation;
        }

        /// <summary>
        /// Import settings: the creature as a plain model (its own avatar is built by hand), its
        /// normal map flagged as one, and the Quaternius libraries as humanoid with the clips used
        /// here looping in place.
        /// </summary>
        private static GameObject PrepareEchoModel()
        {
            string idlePath = EchoModelFolder + "/Models/Idle.fbx";
            var idleImporter = AssetImporter.GetAtPath(idlePath) as ModelImporter;
            if (idleImporter == null) return null;
            if (idleImporter.avatarSetup != ModelImporterAvatarSetup.NoAvatar || idleImporter.importAnimation)
            {
                idleImporter.animationType = ModelImporterAnimationType.Generic;
                idleImporter.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
                idleImporter.importAnimation = false;
                idleImporter.SaveAndReimport();
            }
            foreach (string set in new[] { "Original", "Black" })
            {
                string normal = EchoModelFolder + "/Textures/" + set + "/test_StingrayPBS1SG_Normal.png";
                if (AssetImporter.GetAtPath(normal) is TextureImporter ti && ti.textureType != TextureImporterType.NormalMap)
                {
                    ti.textureType = TextureImporterType.NormalMap;
                    ti.maxTextureSize = 2048;
                    ti.SaveAndReimport();
                }
            }
            PrepareQuaternius("UAL1_Standard", "Rig|Idle_Loop", "Rig|Sprint_Loop", "Rig|Crouch_Fwd_Loop", "Rig|Crouch_Idle_Loop", "Rig|Jog_Fwd_Loop");
            return AssetDatabase.LoadAssetAtPath<GameObject>(idlePath);
        }

        private static void PrepareQuaternius(string file, params string[] looping)
        {
            var importer = AssetImporter.GetAtPath(QuaterniusFolder + "/" + file + ".fbx") as ModelImporter;
            if (importer == null) return;
            bool dirty = importer.animationType != ModelImporterAnimationType.Human || importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel;
            ModelImporterClipAnimation[] clips = importer.clipAnimations.Length > 0 ? importer.clipAnimations : importer.defaultClipAnimations;
            foreach (ModelImporterClipAnimation clip in clips)
            {
                if (System.Array.IndexOf(looping, clip.name) < 0) continue;
                // In place: root motion baked into the pose, facing and height kept.
                // Body orientation: these libraries are authored facing -Z.
                if (clip.loopTime && clip.lockRootRotation && !clip.keepOriginalOrientation && clip.lockRootHeightY && clip.lockRootPositionXZ) continue;
                clip.loopTime = true;
                clip.loopPose = true;
                clip.lockRootRotation = true;
                clip.keepOriginalOrientation = false;
                clip.lockRootHeightY = true;
                clip.keepOriginalPositionY = true;
                clip.lockRootPositionXZ = true;
                clip.keepOriginalPositionXZ = true;
                dirty = true;
            }
            if (!dirty) return;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }

        private static AnimationClip QuaterniusClip(string file, string clipName)
        {
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(QuaterniusFolder + "/" + file + ".fbx"))
                if (o is AnimationClip clip && clip.name == clipName) return clip;
            Debug.LogWarning("[Yanki] Missing animation " + file + " / " + clipName);
            return null;
        }

        /// <summary>The Echo: barely stirring when it stands; a low, crouched stalk; a flat-out sprint.</summary>
        private static RuntimeAnimatorController EchoController()
        {
            if (echoController != null) return echoController;
            echoController = MakeCreatureController("AC_EchoCreature", 0.35f);
            return echoController;
        }

        /// <summary>The shadow: dead still when it stands (no breathing, nothing).</summary>
        private static RuntimeAnimatorController ShadowController()
        {
            if (shadowController != null) return shadowController;
            shadowController = MakeCreatureController("AC_ShadowCreature", 0f);
            return shadowController;
        }

        private static RuntimeAnimatorController MakeCreatureController(string name, float idleSpeed)
        {
            string path = $"{GeneratedFolder}/Animation/{name}.controller";
            AssetDatabase.DeleteAsset(path);
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            AnimatorState idle = sm.AddState("Idle", new Vector3(300f, 0f));
            idle.motion = QuaterniusClip("UAL1_Standard", "Rig|Idle_Loop");
            idle.speed = idleSpeed;
            AnimatorState walk = sm.AddState("Walk", new Vector3(550f, -80f));
            walk.motion = QuaterniusClip("UAL1_Standard", "Rig|Crouch_Fwd_Loop");
            walk.speed = 1.25f;
            AnimatorState run = sm.AddState("Run", new Vector3(800f, -80f));
            run.motion = QuaterniusClip("UAL1_Standard", "Rig|Sprint_Loop");
            run.speed = 1.05f;
            sm.defaultState = idle;

            System.Action<AnimatorState, AnimatorState, AnimatorConditionMode, float, float> link = (from, to, mode, threshold, blend) =>
            {
                AnimatorStateTransition t = from.AddTransition(to);
                t.hasExitTime = false;
                t.duration = blend;
                t.AddCondition(mode, threshold, "Speed");
            };
            link(idle, walk, AnimatorConditionMode.Greater, 0.1f, 0.2f);
            link(walk, idle, AnimatorConditionMode.Less, 0.05f, 0.25f);
            link(walk, run, AnimatorConditionMode.Greater, 2.6f, 0.15f);
            // Still to flat out in an instant: the snap is the scare.
            link(idle, run, AnimatorConditionMode.Greater, 2.6f, 0.08f);
            link(run, walk, AnimatorConditionMode.Less, 2.2f, 0.2f);
            // Down behind cover, and slowly up out of it (a head over a rock, below a window sill).
            controller.AddParameter("Crouch", AnimatorControllerParameterType.Bool);
            AnimatorState crouch = sm.AddState("Crouch", new Vector3(300f, 200f));
            crouch.motion = QuaterniusClip("UAL1_Standard", "Rig|Crouch_Idle_Loop");
            crouch.speed = idleSpeed > 0f ? 0.6f : 0.2f;
            foreach (AnimatorState from in new[] { idle, walk })
            {
                AnimatorStateTransition down = from.AddTransition(crouch);
                down.hasExitTime = false;
                down.duration = 0.3f;
                down.AddCondition(AnimatorConditionMode.If, 0f, "Crouch");
            }
            AnimatorStateTransition up = crouch.AddTransition(idle);
            up.hasExitTime = false;
            up.duration = 0.7f;
            up.AddCondition(AnimatorConditionMode.IfNot, 0f, "Crouch");
            return controller;
        }

        /// <summary>The creature's own PBR set on URP Lit: raw, wet, glistening in a torch beam.</summary>
        private static Material EchoSkinMaterial()
        {
            string folder = EchoModelFolder + "/Textures/" + EchoSkinSet + "/test_StingrayPBS1SG_";
            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "AlbedoTransparency.png");
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "Normal.png");
            var metal = AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "MetallicSmoothness.png");
            return SaveMaterial("M_EchoCreature", Shader.Find("Universal Render Pipeline/Lit"), m =>
            {
                m.SetTexture("_BaseMap", albedo);
                m.SetColor("_BaseColor", new Color(0.85f, 0.8f, 0.8f));
                if (normal != null)
                {
                    m.SetTexture("_BumpMap", normal);
                    m.SetFloat("_BumpScale", 1.2f);
                    m.EnableKeyword("_NORMALMAP");
                }
                if (metal != null)
                {
                    m.SetTexture("_MetallicGlossMap", metal);
                    m.EnableKeyword("_METALLICSPECGLOSSMAP");
                }
                m.SetFloat("_Smoothness", 0.6f);
            });
        }
    }
}
