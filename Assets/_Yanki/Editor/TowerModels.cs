using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Yanki.EditorTools
{
    /// <summary>
    /// The tower's own models (Blender sources in /Blender, FBX + textures in Models/): import
    /// settings, and one Yanki/PropLit material per name in Models/materials.json, the table the
    /// Blender kit writes. Outdoor pieces ask for the snow variant of their weathered materials.
    /// </summary>
    public class TowerModels : AssetPostprocessor
    {
        public const string Root = "Assets/_Yanki/Models";
        private const string MaterialFolder = Root + "/Materials";

        [System.Serializable] private class Row { public string name = ""; public string texture = ""; public float r = 1f, g = 1f, b = 1f; }
        [System.Serializable] private class Table { public Row[] items = new Row[0]; }

        /// <summary>Materials snow may settle on when a model stands outside.</summary>
        private static readonly HashSet<string> Weathered = new HashSet<string>
        {
            "WoodOutdoor", "WoodShingle", "PaintSiding", "PaintCream", "Foundation", "Galvanized", "RoofFelt", "Brick", "Concrete", "CastIron", "Rubber", "MetalGrey"
        };

        private static Dictionary<string, Row> rows;
        private static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Root + "/Textures")) return;
            var importer = (TextureImporter)assetImporter;
            importer.maxTextureSize = 1024;
            importer.mipmapEnabled = true;
            importer.anisoLevel = 4;
            importer.textureCompression = TextureImporterCompression.Compressed;
            string file = Path.GetFileNameWithoutExtension(assetPath);
            if (file.EndsWith("_Normal")) importer.textureType = TextureImporterType.NormalMap;
            else if (file.EndsWith("_ARM")) importer.sRGBTexture = false;
        }

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Root)) return;
            var importer = (ModelImporter)assetImporter;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.CalculateMikk;
            importer.isReadable = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
        }

        /// <summary>Forget the loaded table (a rebuild may follow a new export).</summary>
        public static void Reload() { rows = null; cache.Clear(); }

        public static Material MaterialFor(string name, float snow)
        {
            bool snowy = snow > 0f && Weathered.Contains(name);
            string file = "M_" + name + (snowy ? "_Snow" : "");
            if (cache.TryGetValue(file, out Material ready) && ready != null) return ready;
            if (rows == null)
            {
                rows = new Dictionary<string, Row>();
                foreach (Row row in JsonUtility.FromJson<Table>(File.ReadAllText(Root + "/materials.json")).items) rows[row.name] = row;
            }
            if (!rows.TryGetValue(name, out Row r)) { Debug.LogWarning($"[Yanki] Model material '{name}' is not in materials.json"); return null; }
            if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder(Root, "Materials");
            string path = $"{MaterialFolder}/{file}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Yanki/PropLit");
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            // The kit's tints are linear, as Blender multiplies them.
            m.SetColor("_BaseColor", new Color(r.r, r.g, r.b, 1f).gamma);
            m.SetFloat("_VertexTint", 1f);
            if (r.texture.Length > 0)
            {
                m.SetTexture("_BaseMap", Map(r.texture, "BaseColor"));
                m.SetTexture("_BumpMap", Map(r.texture, "Normal"));
                m.SetTexture("_ArmMap", Map(r.texture, "ARM"));
                m.SetFloat("_UseArm", 1f);
            }
            else { m.SetFloat("_UseArm", 0f); m.SetFloat("_Roughness", 0.08f); m.SetFloat("_Metallic", 0f); }
            m.SetFloat("_SnowAmount", snowy ? snow : 0f);
            if (snowy) m.SetTexture("_SnowMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Yanki/Generated/Textures/T_Noise.png"));
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            cache[file] = m;
            return m;
        }

        private static Texture2D Map(string set, string kind) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/Textures/{set}_{kind}.jpg");

        public static GameObject Load(string id)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/{id}.fbx");
            if (go == null) go = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/Tower/{id}.fbx");
            if (go == null) Debug.LogWarning($"[Yanki] Model '{id}' not found under {Root}");
            return go;
        }
    }
}
