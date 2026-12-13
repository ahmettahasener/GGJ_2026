using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Yanki.EditorTools
{
    /// <summary>
    /// The sheriff's Toyota Tundra (Sketchfab, David_Holiday, CC-BY 4.0) comes as OBJ/MTL with flat
    /// colours only. The MTL is turned into URP Lit materials (transparent where d &lt; 1, i.e. glass
    /// and lamp covers) and remapped in the model's import settings.
    /// </summary>
    public class TundraImport : AssetPostprocessor
    {
        public const string Folder = "Assets/_Yanki/ThirdParty/SheriffTundra";
        public const string ModelPath = Folder + "/SheriffTundra.obj";

        private void OnPreprocessModel()
        {
            if (assetPath != ModelPath) return;
            var importer = (ModelImporter)assetImporter;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.isReadable = false;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.optimizeMeshPolygons = true;
            importer.optimizeMeshVertices = true;
        }

        [MenuItem("Yanki/Tundra/Fix Materials")]
        public static void FixMaterials()
        {
            string mtl = Path.Combine(Path.GetDirectoryName(Application.dataPath), Folder, "SheriffTundra.mtl");
            if (!File.Exists(mtl)) return;
            if (!AssetDatabase.IsValidFolder(Folder + "/Materials")) AssetDatabase.CreateFolder(Folder, "Materials");
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            var importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);

            string name = null;
            Color color = Color.white;
            float alpha = 1f, ns = 10f;
            System.Action flush = () =>
            {
                if (name == null) return;
                string path = $"{Folder}/Materials/{name}.mat";
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) { mat = new Material(lit) { name = name }; AssetDatabase.CreateAsset(mat, path); }
                mat.shader = lit;
                Setup(mat, color, alpha, ns);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), mat);
            };
            foreach (string raw in File.ReadAllLines(mtl))
            {
                string[] p = raw.Trim().Split(' ');
                if (p.Length < 2) continue;
                switch (p[0])
                {
                    case "newmtl": flush(); name = p[1]; color = Color.white; alpha = 1f; ns = 10f; break;
                    case "Kd": color = new Color(F(p[1]), F(p[2]), F(p[3])); break;
                    case "d": alpha = F(p[1]); break;
                    case "Ns": ns = F(p[1]); break;
                }
            }
            flush();
            importer.SaveAndReimport();
            AssetDatabase.SaveAssets();
        }

        private static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);

        private static void Setup(Material mat, Color linearish, float alpha, float ns)
        {
            // Sketchfab copied the SketchUp colours into baseColorFactor unconverted, so use them as sRGB.
            Color c = linearish;
            c.a = alpha;
            mat.SetColor("_BaseColor", c);
            mat.SetFloat("_WorkflowMode", 1f);
            mat.SetFloat("_Metallic", 0f);
            float smooth = Mathf.Clamp01(ns / 200f);
            bool glass = alpha < 0.98f;
            mat.SetFloat("_Smoothness", glass ? 0.92f : Mathf.Lerp(0.25f, 0.75f, smooth));
            mat.SetFloat("_EnvironmentReflections", 1f);
            if (glass)
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.SetFloat("_Cull", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            else
            {
                mat.SetFloat("_Surface", 0f);
                mat.SetFloat("_ZWrite", 1f);
                mat.SetFloat("_Cull", 2f);       // two-sided would show light back faces through the paint
                mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetOverrideTag("RenderType", "Opaque");
                mat.renderQueue = -1;
            }
            EditorUtility.SetDirty(mat);
        }
    }
}
