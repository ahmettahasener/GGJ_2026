using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Yanki.EditorTools
{
    /// <summary>
    /// Import settings for Microsoft Rocketbox avatars and animations (MIT) under ThirdParty/Rocketbox:
    /// - avatars and clips are Humanoid, so every clip plays on every character;
    /// - textures: *_normal as normal maps, *_opacity_* keep alpha for hair and lashes;
    /// - looping clips, root motion baked into pose for idles and seated clips.
    /// Materials are made by <see cref="FixMaterials"/> (URP Lit, specular workflow) and remapped
    /// in each model's import settings, so they survive reimports.
    /// </summary>
    public class RocketboxImport : AssetPostprocessor
    {
        public const string Root = "Assets/_Yanki/ThirdParty/Rocketbox";

        private static bool InRoot(string path) => path.Replace('\\', '/').StartsWith(Root + "/");

        private void OnPreprocessTexture()
        {
            if (!InRoot(assetPath)) return;
            var importer = (TextureImporter)assetImporter;
            string name = Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            importer.maxTextureSize = 1024;
            importer.mipmapEnabled = true;
            if (name.EndsWith("_normal"))
            {
                importer.textureType = TextureImporterType.NormalMap;
            }
            else
            {
                importer.textureType = TextureImporterType.Default;
                importer.alphaIsTransparency = name.Contains("opacity");
            }
        }

        private void OnPreprocessModel()
        {
            if (!InRoot(assetPath)) return;
            var importer = (ModelImporter)assetImporter;
            importer.importCameras = false;
            importer.importLights = false;
            // The "_facial" exports carry the face blendshapes (smile, frown...); keep those.
            importer.importBlendShapes = assetPath.Contains("_facial");
            importer.importVisibility = false;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
            bool isAnimation = assetPath.Contains("/Animations/");
            importer.importAnimation = isAnimation;
            if (isAnimation) importer.importConstraints = false;
        }

        private void OnPreprocessAnimation()
        {
            if (!InRoot(assetPath) || !assetPath.Contains("/Animations/")) return;
            var importer = (ModelImporter)assetImporter;
            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            string file = Path.GetFileNameWithoutExtension(assetPath);
            bool inPlace = !file.Contains("walk") && !file.Contains("run");
            foreach (ModelImporterClipAnimation clip in clips)
            {
                clip.name = file;
                clip.loopTime = true;
                clip.loopPose = true;
                clip.lockRootRotation = true;
                clip.keepOriginalOrientation = true;
                clip.lockRootHeightY = true;
                clip.keepOriginalPositionY = true;
                // Idles and seated clips stay put; walks keep their forward motion for root motion.
                clip.lockRootPositionXZ = inPlace;
                clip.keepOriginalPositionXZ = true;
            }
            importer.clipAnimations = clips;
        }

        [MenuItem("Yanki/Rocketbox/Fix Materials")]
        public static void FixMaterials()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            int made = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { Root + "/Avatars" }))
            {
                string modelPath = AssetDatabase.GUIDToAssetPath(guid);
                string folder = Path.GetDirectoryName(modelPath).Replace('\\', '/');
                string matFolder = folder + "/Materials";
                if (!AssetDatabase.IsValidFolder(matFolder)) AssetDatabase.CreateFolder(folder, "Materials");

                var importer = (ModelImporter)AssetImporter.GetAtPath(modelPath);
                var names = new HashSet<string>();
                foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(modelPath))
                    if (o is Material m) names.Add(m.name);
                foreach (KeyValuePair<AssetImporter.SourceAssetIdentifier, Object> remap in importer.GetExternalObjectMap())
                    if (remap.Key.type == typeof(Material)) names.Add(remap.Key.name);

                foreach (string materialName in names)
                {
                    string matPath = matFolder + "/" + materialName + ".mat";
                    Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                    if (mat == null)
                    {
                        mat = new Material(lit) { name = materialName };
                        AssetDatabase.CreateAsset(mat, matPath);
                    }
                    else mat.shader = lit;
                    SetupMaterial(mat, materialName, folder + "/Textures");
                    importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), materialName), mat);
                    made++;
                }
                importer.SaveAndReimport();
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Yanki] Rocketbox: {made} materials set up.");
        }

        private static void SetupMaterial(Material mat, string materialName, string textureFolder)
        {
            // Rocketbox material names: "m220_body", "f004_head", "f004_opacity", ... Textures share the prefix.
            string key = materialName.ToLowerInvariant().Replace("equpiment", "equipment"); // typo in m172
            System.Func<string, Texture2D> tex = suffix =>
                AssetDatabase.LoadAssetAtPath<Texture2D>(textureFolder + "/" + key + suffix + ".png");

            Texture2D color = tex("_color");
            Texture2D normal = tex("_normal");
            Texture2D specular = tex("_specular");
            if (color != null) { mat.SetTexture("_BaseMap", color); mat.SetTexture("_MainTex", color); }
            mat.SetColor("_BaseColor", Color.white);

            mat.SetFloat("_WorkflowMode", 0f);   // specular
            mat.EnableKeyword("_SPECULAR_SETUP");
            if (specular != null)
            {
                mat.SetTexture("_SpecGlossMap", specular);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            else mat.DisableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetColor("_SpecColor", new Color(0.2f, 0.2f, 0.2f));
            mat.SetFloat("_Smoothness", 0.35f);
            mat.SetFloat("_SmoothnessTextureChannel", 0f);

            if (normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.SetFloat("_BumpScale", 1f);
                mat.EnableKeyword("_NORMALMAP");
            }

            bool cutout = key.Contains("opacity") || key.Contains("hair") || key.Contains("lash");
            mat.SetFloat("_AlphaClip", cutout ? 1f : 0f);
            mat.SetFloat("_Cutoff", 0.4f);
            mat.SetFloat("_Cull", cutout ? 0f : 2f);
            if (cutout) { mat.EnableKeyword("_ALPHATEST_ON"); mat.renderQueue = 2450; }
            else { mat.DisableKeyword("_ALPHATEST_ON"); mat.renderQueue = -1; }
            EditorUtility.SetDirty(mat);
        }
    }
}
