using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Yanki.Player;
using Yanki.World;

namespace Yanki.EditorTools
{
    /// <summary>
    /// Character prefabs from the Rocketbox avatars (MIT): one prefab per story character with a
    /// humanoid Animator (idle / walk / run / talk / sit / look-around), a capsule and nothing else,
    /// so the NPC systems can be built on top later. The sheriff is seated in the car.
    /// </summary>
    public static partial class YankiLevelBuilder
    {
        private const string CharacterFolder = "Assets/_Yanki/Prefabs/Characters";
        private const string AnimFolder = RocketboxImport.Root + "/Animations";

        // Heights (top of head or cap, metres) follow the character sheets: the Rocketbox avatars all
        // come in at 1.75-1.89 m, which made everyone look tall next to the 2.1 m doors.
        private static readonly (string id, string avatar, bool female, float height)[] Cast =
        {
            ("Sheriff_Ray", "Police_Male_01", false, 1.81f),
            ("Officer_A", "Police_Male_03", false, 1.79f),
            ("Officer_B", "Police_Male_04", false, 1.76f),
            ("June", "Medical_Female_02", true, 1.65f),   // 52
            ("Danny", "Male_Adult_08", false, 1.78f),     // 19
            ("Walt", "Delivery_Male_01", false, 1.74f),   // 61
            ("Claire", "Female_Adult_04", true, 1.68f),   // 34
            ("Benny", "Construction_Male_02", false, 1.82f), // 44, trucker
            ("Agnes", "Female_Adult_14", true, 1.59f),    // 74
            // Lyle, the technician: a pale, too-calm face that keeps smiling and staring.
            ("Lyle", "Male_Adult_11", false, 1.84f),
            // The big man at the door on day 3: tall, broad, heavy, and smiling. The facial
            // export (blendshapes) so the smile can go out of his face while he forces the door.
            ("BigMan", "Gardener_Male_01", false, 1.97f),
            ("Marta", "Female_Adult_01", true, 1.70f),    // 29, ski patrol
            ("Hank", "Male_Adult_05", false, 1.83f),      // 57, trapper
            ("Irene", "Female_Adult_09", true, 1.66f),    // 46, schoolteacher
            ("Owen", "Male_Adult_13", false, 1.75f),      // 23, survey student
            ("Eddie", "Male_Adult_02", false, 1.73f),
        };

        private static RuntimeAnimatorController npcMale, npcFemale, seatedMale;
        private static readonly Dictionary<string, GameObject> characterPrefabs = new Dictionary<string, GameObject>();

        private static bool HasRocketbox() =>
            AssetDatabase.LoadAssetAtPath<GameObject>(RocketboxImport.Root + "/Avatars/Police_Male_01/Police_Male_01.fbx") != null;

        private static void BuildCharacterAssets()
        {
            characterPrefabs.Clear();
            if (!HasRocketbox()) return;
            EnsureFolder("Assets/_Yanki/Prefabs");
            EnsureFolder(CharacterFolder);
            EnsureFolder(GeneratedFolder + "/Animation");

            npcMale = MakeNpcController("AC_NPC_Male", "m");
            npcFemale = MakeNpcController("AC_NPC_Female", "f");
            seatedMale = MakeSingleClipController("AC_Seated_Male", "m_sit_chair_idle_neutral_01", true);
            // Write the new controllers to disk before prefabs reference them: a prefab saved against
            // an unsaved controller imported with an empty Animator, and the NPCs stood in T-pose.
            AssetDatabase.SaveAssets();

            foreach ((string id, string avatar, bool female, float height) in Cast)
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{RocketboxImport.Root}/Avatars/{avatar}/{avatar}.fbx")
                            ?? AssetDatabase.LoadAssetAtPath<GameObject>($"{RocketboxImport.Root}/Avatars/{avatar}/{avatar}_facial.fbx");
                if (model == null) continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
                go.name = "NPC_" + id;
                var animator = go.GetComponent<Animator>();
                animator.runtimeAnimatorController = female ? npcFemale : npcMale;
                animator.applyRootMotion = false;
                // Few characters: always animate. Culled transforms left them stuck in the bind (T) pose.
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                foreach (SkinnedMeshRenderer smr in go.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    smr.updateWhenOffscreen = false;
                    smr.skinnedMotionVectors = false;
                    smr.sharedMaterials = SnowyCopies(smr.sharedMaterials);
                }
                // Steps on boards and snow, like the player's.
                var stepSource = go.AddComponent<AudioSource>();
                stepSource.playOnAwake = false;
                stepSource.spatialBlend = 1f;
                go.AddComponent<FootstepAudio>().Configure(WoodStepClip(), 0.85f, WoodStepClips(), BoardCreakClips());
                go.transform.localScale = Vector3.one * (height / Mathf.Max(0.5f, ModelHeight(go)));
                var capsule = go.AddComponent<CapsuleCollider>();
                capsule.center = new Vector3(0f, 0.9f, 0f);
                capsule.radius = 0.28f;
                capsule.height = 1.8f;
                AddWinterClothes(go, id);
                // Lyle wears one expression all the time: a wide, closed-lip smile.
                if (id == "Lyle") FixedSmile(go);
                if (id == "BigMan") MakeBig(go);
                go.AddComponent<LookAtPlayer>().Configure(id == "Lyle" || id == "BigMan");
                string path = $"{CharacterFolder}/NPC_{id}.prefab";
                PrefabUtility.SaveAsPrefabAsset(go, path);
                Object.DestroyImmediate(go);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                characterPrefabs[id] = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (characterPrefabs[id].GetComponent<Animator>().runtimeAnimatorController == null)
                    Debug.LogError("[Yanki] " + path + " lost its animator controller");
            }
        }

        /// <summary>
        /// The big man: a heavier trunk and thicker limbs (bone scale, which humanoid clips leave
        /// alone), the head kept to a normal size, and a wide, fixed, wrong smile from the face
        /// blendshapes. Not a monster: just too big, and too pleased to see you.
        /// </summary>
        private static void MakeBig(GameObject go)
        {
            var animator = go.GetComponent<Animator>();
            if (animator == null || !animator.isHuman) return;
            void Scale(HumanBodyBones bone, float s)
            {
                Transform t = animator.GetBoneTransform(bone);
                if (t != null) t.localScale = Vector3.one * s;
            }
            // Belly and chest wider (each scales everything above it, so the head is scaled back).
            Scale(HumanBodyBones.Spine, 1.12f);
            Scale(HumanBodyBones.Chest, 1.07f);
            Scale(HumanBodyBones.Neck, 1f / (1.12f * 1.07f) * 1.04f);
            Scale(HumanBodyBones.LeftUpperLeg, 1.1f);
            Scale(HumanBodyBones.RightUpperLeg, 1.1f);
            SetFace(go, Smile);
        }

        /// <summary>Blendshape weights (0-100) for the big man's smile.</summary>
        public static readonly (string shape, float weight)[] Smile =
        {
            // Rocketbox deltas are small: weights above 100 are deliberate (overdrive, not clamped).
            ("AK_44_MouthSmileLeft", 150f), ("AK_45_MouthSmileRight", 150f), ("AU_12_LipCornerPuller", 70f),
            ("AU_06_CheekRaiser", 60f), ("AK_21_EyeWideLeft", 70f), ("AK_22_EyeWideRight", 70f),
        };

        private static void SetFace(GameObject go, (string shape, float weight)[] face)
        {
            foreach (SkinnedMeshRenderer smr in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                Mesh mesh = smr.sharedMesh;
                if (mesh == null || mesh.blendShapeCount == 0) continue;
                foreach ((string shape, float weight) in face)
                {
                    int index = mesh.GetBlendShapeIndex("blendShape1." + shape);
                    if (index >= 0) smr.SetBlendShapeWeight(index, weight);
                }
            }
        }

        /// <summary>
        /// Pulls the mouth-corner, cheek and lip bones into a smile (Rocketbox face rig). Humanoid
        /// clips never touch these bones, so the pose saved in the prefab stays on the face.
        /// </summary>
        private static void FixedSmile(GameObject go)
        {
            var animator = go.GetComponent<Animator>();
            Transform head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            if (head == null) return;
            Vector3 up = go.transform.up, fwd = go.transform.forward, right = go.transform.right;
            void Shift(string bone, float outward, float lift, float back)
            {
                Transform t = head.Find(bone);
                if (t == null) t = FindDeep(head, bone);
                if (t == null) return;
                float side = Mathf.Sign(Vector3.Dot(t.position - head.position, right));
                if (Mathf.Abs(Vector3.Dot(t.position - head.position, right)) < 0.004f) side = 0f;
                Vector3 world = right * (outward * side) + up * lift - fwd * back;
                t.position += world;
            }
            Shift("Bip01 LMouthCorner", 0.0095f, 0.0105f, 0.005f);
            Shift("Bip01 RMouthCorner", 0.0095f, 0.0105f, 0.005f);
            Shift("Bip01 LCheek", 0.003f, 0.006f, 0f);
            Shift("Bip01 RCheek", 0.003f, 0.006f, 0f);
            Shift("Bip01 LUpperlip", 0.002f, 0.0015f, 0.001f);
            Shift("Bip01 RUpperlip", 0.002f, 0.0015f, 0.001f);
            Shift("Bip01 LMouthBottom", 0.003f, 0.003f, 0.002f);
            Shift("Bip01 RMouthBottom", 0.003f, 0.003f, 0.002f);
            // Lower lids pushed up a little: the smile reaches the eyes, which is worse.
            Shift("Bip01 LEyeBlinkBottom", 0f, 0.0015f, 0f);
            Shift("Bip01 REyeBlinkBottom", 0f, 0.0015f, 0f);
        }

        private static Transform FindDeep(Transform parent, string name)
        {
            foreach (Transform t in parent.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        /// <summary>Everyone has come in from the storm: snow on shoulders, cap and boots.</summary>
        private static Material[] SnowyCopies(Material[] source)
        {
            var result = new Material[source.Length];
            for (int i = 0; i < source.Length; i++)
            {
                Material src = source[i];
                if (src == null) continue;
                bool hair = src.name.Contains("opacity") || src.name.Contains("hair");
                result[i] = SaveMaterial("M_NPC_" + src.name, Shader.Find("Yanki/PropLit"),
                    m => CopyCharacterMaterial(src, m, hair ? 0.3f : 0.55f, 0f, Vector3.zero, 0.01f));
            }
            return result;
        }

        private static AudioClip WoodStepClip() =>
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/My Audios/SFX/tahtada ayak sesi.ogg");

        /// <summary>Single steps cut from a CC0 recording of someone walking on a wooden floor (ThirdParty/WoodAudio).</summary>
        private static AudioClip[] WoodStepClips()
        {
            var clips = new List<AudioClip>();
            for (int i = 1; i <= 7; i++)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/_Yanki/ThirdParty/WoodAudio/Steps/wood_step_{i:00}.wav");
                if (clip != null) clips.Add(clip);
            }
            return clips.ToArray();
        }

        /// <summary>Recorded wooden squeaks (CC0) for boards giving under the weight.</summary>
        private static AudioClip[] BoardCreakClips()
        {
            var clips = new List<AudioClip>();
            foreach (string file in new[] { "wood_squeak_01.ogg", "wood_squeak_02.ogg", "wood_misc_03.ogg", "wood_misc_04.ogg" })
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Yanki/ThirdParty/WoodAudio/" + file);
                if (clip != null) clips.Add(clip);
            }
            return clips.ToArray();
        }

        /// <summary>Top of the skinned meshes above the root (bind pose), in the model's own scale.</summary>
        private static float ModelHeight(GameObject go)
        {
            float top = 0f;
            foreach (SkinnedMeshRenderer smr in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (smr.sharedMesh == null) continue;
                top = Mathf.Max(top, smr.bounds.max.y - go.transform.position.y);
            }
            return top / Mathf.Max(1e-4f, go.transform.lossyScale.y);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
        }

        private static AnimationClip RocketboxClip(string name)
        {
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath($"{AnimFolder}/{name}.fbx"))
                if (o is AnimationClip clip && !clip.name.StartsWith("__preview")) return clip;
            Debug.LogWarning("[Yanki] Missing Rocketbox clip " + name);
            return null;
        }

        private static AnimatorController MakeNpcController(string name, string prefix)
        {
            string path = $"{GeneratedFolder}/Animation/{name}.controller";
            AssetDatabase.DeleteAsset(path);
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Talking", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Seated", AnimatorControllerParameterType.Bool);
            controller.AddParameter("LookAround", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Crouch", AnimatorControllerParameterType.Bool);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            AnimatorState idle = sm.AddState("Idle", new Vector3(300f, 0f));
            idle.motion = RocketboxClip(prefix + "_idle_neutral_01");
            AnimatorState walk = sm.AddState("Walk", new Vector3(550f, -80f));
            walk.motion = RocketboxClip(prefix + "_walk_neutral_01");
            AnimatorState run = sm.AddState("Run", new Vector3(800f, -80f));
            run.motion = RocketboxClip(prefix + "_run_fast_01");
            AnimatorState talk = sm.AddState("Talk", new Vector3(550f, 80f));
            talk.motion = RocketboxClip(prefix + "_gestic_talk_neutral_01");
            AnimatorState sit = sm.AddState("Sit", new Vector3(300f, 200f));
            sit.motion = RocketboxClip(prefix + "_sit_chair_idle_neutral_01");
            AnimatorState look = sm.AddState("LookAround", new Vector3(50f, 80f));
            look.motion = RocketboxClip(prefix + "_idle_look_around_01");
            // Down on the haunches (out of sight below a window sill, behind a rock).
            PrepareQuaternius("UAL1_Standard", "Rig|Idle_Loop", "Rig|Sprint_Loop", "Rig|Crouch_Fwd_Loop", "Rig|Crouch_Idle_Loop", "Rig|Jog_Fwd_Loop");
            AnimatorState crouch = sm.AddState("Crouch", new Vector3(50f, 200f));
            crouch.motion = QuaterniusClip("UAL1_Standard", "Rig|Crouch_Idle_Loop");
            sm.defaultState = idle;

            System.Action<AnimatorState, AnimatorState, AnimatorConditionMode, float, string> link = (from, to, mode, threshold, param) =>
            {
                AnimatorStateTransition t = from.AddTransition(to);
                t.hasExitTime = false;
                t.duration = 0.25f;
                t.AddCondition(mode, threshold, param);
            };
            link(idle, walk, AnimatorConditionMode.Greater, 0.1f, "Speed");
            link(walk, idle, AnimatorConditionMode.Less, 0.05f, "Speed");
            link(walk, run, AnimatorConditionMode.Greater, 2.6f, "Speed");
            link(run, walk, AnimatorConditionMode.Less, 2.2f, "Speed");
            link(idle, talk, AnimatorConditionMode.If, 0f, "Talking");
            link(talk, idle, AnimatorConditionMode.IfNot, 0f, "Talking");
            link(idle, sit, AnimatorConditionMode.If, 0f, "Seated");
            link(talk, sit, AnimatorConditionMode.If, 0f, "Seated");
            link(sit, idle, AnimatorConditionMode.IfNot, 0f, "Seated");
            link(idle, look, AnimatorConditionMode.If, 0f, "LookAround");
            foreach (AnimatorState from in new[] { idle, walk, talk, look })
            {
                AnimatorStateTransition down = from.AddTransition(crouch);
                down.hasExitTime = false;
                down.duration = 0.32f;
                down.AddCondition(AnimatorConditionMode.If, 0f, "Crouch");
            }
            link(crouch, idle, AnimatorConditionMode.IfNot, 0f, "Crouch");
            AnimatorStateTransition back = look.AddTransition(idle);
            back.hasExitTime = true;
            back.exitTime = 0.95f;
            back.duration = 0.3f;
            // Head and eye tracking (LookAtPlayer) needs the IK pass.
            AnimatorControllerLayer[] layers = controller.layers;
            layers[0].iKPass = true;
            controller.layers = layers;
            return controller;
        }

        private static AnimatorController MakeSingleClipController(string name, string clip, bool ikPass = false)
        {
            string path = $"{GeneratedFolder}/Animation/{name}.controller";
            AssetDatabase.DeleteAsset(path);
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            AnimatorState state = controller.layers[0].stateMachine.AddState("Pose");
            state.motion = RocketboxClip(clip);
            controller.layers[0].stateMachine.defaultState = state;
            if (ikPass)
            {
                AnimatorControllerLayer[] layers = controller.layers;
                layers[0].iKPass = true;
                controller.layers = layers;
            }
            return controller;
        }

        /// <summary>Places a character; poses it with the first frame of a clip so edit mode matches play mode.</summary>
        private static GameObject PlaceCharacter(string id, Transform parent, Vector3 localPosition, float yaw,
                                                 RuntimeAnimatorController controller = null, string poseClip = null)
        {
            if (!characterPrefabs.TryGetValue(id, out GameObject prefab) || prefab == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var animator = go.GetComponent<Animator>();
            if (controller != null) animator.runtimeAnimatorController = controller;
            if (poseClip != null)
            {
                AnimationClip clip = RocketboxClip(poseClip);
                if (clip != null)
                {
                    // Sampling a humanoid clip moves the root; keep the placement.
                    Vector3 p = go.transform.localPosition;
                    Quaternion r = go.transform.localRotation;
                    AnimationMode.StartAnimationMode();
                    AnimationMode.BeginSampling();
                    AnimationMode.SampleAnimationClip(go, clip, 0f);
                    AnimationMode.EndSampling();
                    var pose = new List<(Transform t, Vector3 p, Quaternion r)>();
                    foreach (Transform t in go.GetComponentsInChildren<Transform>()) pose.Add((t, t.localPosition, t.localRotation));
                    AnimationMode.StopAnimationMode();
                    foreach (var b in pose) { b.t.localPosition = b.p; b.t.localRotation = b.r; }
                    go.transform.localPosition = p;
                    go.transform.localRotation = r;
                }
            }
            return go;
        }
    }
}
