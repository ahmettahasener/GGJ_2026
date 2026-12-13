using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Yanki.EditorTools
{
    /// <summary>
    /// Poly Haven models (CC0, 1k FBX + textures in ThirdParty/PolyHaven/&lt;id&gt;/): sets the texture
    /// import types (normal maps, linear masks), then builds one prefab per model with Yanki/PropLit
    /// materials matched by texture-set name, an LODGroup that culls it when small on screen, and
    /// optional snow variants of each material for outdoor use.
    /// </summary>
    public class PolyHavenImport : AssetPostprocessor
    {
        public const string Root = "Assets/_Yanki/ThirdParty/PolyHaven";
        private const string MaterialFolder = Root + "/_Materials";
        private const string PrefabFolder = Root + "/_Prefabs";

        private static readonly Regex MapPattern = new Regex(
            @"^(?<set>.+?)_(?<map>diff|diffuse|col|color|nor_gl|rough|roughness|metal|metallic|alpha|opacity|arm|ao|spec)_1k$",
            RegexOptions.IgnoreCase);

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Root)) return;
            var importer = (TextureImporter)assetImporter;
            Match m = MapPattern.Match(Path.GetFileNameWithoutExtension(assetPath));
            if (!m.Success) return;
            string map = m.Groups["map"].Value.ToLowerInvariant();
            importer.maxTextureSize = 1024;
            importer.mipmapEnabled = true;
            importer.textureCompression = TextureImporterCompression.Compressed;
            if (map == "nor_gl")
            {
                importer.textureType = TextureImporterType.NormalMap;
            }
            else if (map != "diff" && map != "diffuse" && map != "col" && map != "color")
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = false;
                importer.alphaSource = TextureImporterAlphaSource.None;
            }
        }

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Root)) return;
            var importer = (ModelImporter)assetImporter;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importCameras = false;
            importer.importLights = false;
            importer.isReadable = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
        }

        /// <summary>The prefab for a Poly Haven id, built on first use. Null when the model is missing.</summary>
        public static GameObject Prefab(string id)
        {
            string prefabPath = $"{PrefabFolder}/{id}.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (existing != null) return existing;
            return Build(id);
        }

        [MenuItem("Yanki/Poly Haven/Rebuild All Prefabs")]
        public static void RebuildAll()
        {
            foreach (string dir in Directory.GetDirectories(Path.Combine(Path.GetDirectoryName(Application.dataPath), Root)))
            {
                string id = Path.GetFileName(dir);
                if (id.StartsWith("_")) continue;
                Build(id);
            }
            AssetDatabase.SaveAssets();
        }

        public static GameObject Build(string id)
        {
            string folder = $"{Root}/{id}";
            string fbx = null;
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { folder }))
            {
                fbx = AssetDatabase.GUIDToAssetPath(guid);
                break;
            }
            var model = fbx != null ? AssetDatabase.LoadAssetAtPath<GameObject>(fbx) : null;
            if (model == null) { Debug.LogWarning($"[Yanki] Poly Haven model '{id}' not found"); return null; }

            EnsureFolder(MaterialFolder);
            EnsureFolder(PrefabFolder);
            Dictionary<string, Dictionary<string, Texture2D>> sets = TextureSets(folder);

            // The FBX root keeps its axis-conversion rotation; a new root puts the pivot at the
            // bottom centre so props can be set straight onto a floor or a table top.
            var modelInstance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            PrefabUtility.UnpackPrefabInstance(modelInstance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            var instance = new GameObject(id);
            modelInstance.transform.SetParent(instance.transform, true);
            try
            {
                return SavePrefab(id, instance, sets);
            }
            finally
            {
                // Never leave the working copy in the open scene, even if the build fails.
                Object.DestroyImmediate(instance);
            }
        }

        private static GameObject SavePrefab(string id, GameObject instance, Dictionary<string, Dictionary<string, Texture2D>> sets)
        {
            GameObject modelInstance = instance.transform.GetChild(0).gameObject;
            Bounds raw = BoundsOf(modelInstance);
            modelInstance.transform.position -= new Vector3(raw.center.x, raw.min.y, raw.center.z);

            var renderers = instance.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer renderer in renderers)
            {
                Material[] mats = renderer.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    string source = mats[i] != null ? mats[i].name : id;
                    string set = MatchSet(source, id, sets);
                    mats[i] = set != null ? PropMaterial(set, sets[set], false) : mats[i];
                }
                renderer.sharedMaterials = mats;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }

            // One detail level, culled when it covers little of the screen.
            Bounds bounds = BoundsOf(instance);
            float size = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            float cull = size < 0.5f ? 0.02f : size < 2f ? 0.012f : 0.006f;
            LODGroup own = instance.GetComponentInChildren<LODGroup>();
            if (own != null)
            {
                // The model ships its own LOD chain: keep it, only make the last level cull sooner.
                LOD[] lods = own.GetLODs();
                lods[lods.Length - 1].screenRelativeTransitionHeight = Mathf.Max(cull, lods[lods.Length - 1].screenRelativeTransitionHeight);
                for (int i = lods.Length - 2; i >= 0; i--)
                    lods[i].screenRelativeTransitionHeight = Mathf.Max(lods[i].screenRelativeTransitionHeight, lods[i + 1].screenRelativeTransitionHeight + 0.01f);
                own.SetLODs(lods);
            }
            else
            {
                var lod = instance.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(cull, renderers) });
                lod.RecalculateBounds();
            }

            string prefabPath = $"{PrefabFolder}/{id}.prefab";
            return PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
        }

        /// <summary>The snow-covered twin of a Poly Haven material (for outdoor props).</summary>
        public static Material SnowVariant(Material material, float snow = 1f)
        {
            if (material == null || !AssetDatabase.GetAssetPath(material).StartsWith(MaterialFolder)) return material;
            if (material.name.EndsWith("_Snow")) return material;
            string path = $"{MaterialFolder}/{material.name}_Snow.mat";
            var variant = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (variant == null)
            {
                variant = new Material(material) { name = material.name + "_Snow" };
                AssetDatabase.CreateAsset(variant, path);
            }
            variant.CopyPropertiesFromMaterial(material);
            variant.SetFloat("_SnowAmount", snow);
            var noise = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Yanki/Generated/Textures/T_Noise.png");
            if (noise != null) variant.SetTexture("_SnowMap", noise);
            EditorUtility.SetDirty(variant);
            return variant;
        }

        /// <summary>Swaps every Poly Haven material under root for its snow variant.</summary>
        public static void SnowCover(GameObject root, float snow = 1f)
        {
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = renderer.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = SnowVariant(mats[i], snow);
                renderer.sharedMaterials = mats;
            }
        }

        public static Bounds BoundsOf(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            Bounds b = renderers[0].bounds;
            foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
            return b;
        }

        private static Dictionary<string, Dictionary<string, Texture2D>> TextureSets(string folder)
        {
            var sets = new Dictionary<string, Dictionary<string, Texture2D>>();
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Match m = MapPattern.Match(Path.GetFileNameWithoutExtension(path));
                if (!m.Success) continue;
                string set = m.Groups["set"].Value;
                string map = m.Groups["map"].Value.ToLowerInvariant();
                if (map == "diffuse" || map == "col" || map == "color") map = "diff";
                if (map == "roughness") map = "rough";
                if (map == "metallic") map = "metal";
                if (map == "opacity") map = "alpha";
                if (!sets.TryGetValue(set, out var maps)) sets[set] = maps = new Dictionary<string, Texture2D>();
                maps[map] = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            return sets;
        }

        private static string MatchSet(string materialName, string id, Dictionary<string, Dictionary<string, Texture2D>> sets)
        {
            string name = materialName.Replace(" (Instance)", "").Trim();
            string best = null;
            int bestScore = -1;
            foreach (string set in sets.Keys)
            {
                int score = -1;
                if (string.Equals(set, name, System.StringComparison.OrdinalIgnoreCase)) score = 1000;
                else if (name.IndexOf(set, System.StringComparison.OrdinalIgnoreCase) >= 0) score = 500 + set.Length;
                else if (set.IndexOf(name, System.StringComparison.OrdinalIgnoreCase) >= 0) score = 300 + name.Length;
                else if (string.Equals(set, id, System.StringComparison.OrdinalIgnoreCase)) score = 100;
                if (score > bestScore) { bestScore = score; best = set; }
            }
            return bestScore >= 0 ? best : null;
        }

        private static Material PropMaterial(string set, Dictionary<string, Texture2D> maps, bool snow)
        {
            string path = $"{MaterialFolder}/{set}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Yanki/PropLit");
            if (mat == null)
            {
                mat = new Material(shader) { name = set };
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            Texture2D t;
            if (maps.TryGetValue("diff", out t)) mat.SetTexture("_BaseMap", t);
            if (maps.TryGetValue("nor_gl", out t)) mat.SetTexture("_BumpMap", t);
            if (maps.TryGetValue("arm", out t)) { mat.SetTexture("_ArmMap", t); mat.SetFloat("_UseArm", 1f); }
            else
            {
                mat.SetFloat("_UseArm", 0f);
                if (maps.TryGetValue("rough", out t)) mat.SetTexture("_RoughMap", t);
                if (maps.TryGetValue("metal", out t)) mat.SetTexture("_MetalMap", t);
            }
            bool cutout = maps.TryGetValue("alpha", out t);
            if (cutout) mat.SetTexture("_AlphaMap", t);
            mat.SetFloat("_AlphaClip", cutout ? 1f : 0f);
            if (cutout) { mat.EnableKeyword("_ALPHATEST_ON"); mat.SetFloat("_Cull", 0f); }
            else mat.DisableKeyword("_ALPHATEST_ON");
            mat.SetFloat("_SnowAmount", snow ? 1f : 0f);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
