using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Yanki.EditorTools
{
    /// <summary>
    /// Renders the tower from a list of fixed viewpoints to PNGs, for looking at the level without
    /// playing. Batch use: -executeMethod Yanki.EditorTools.TowerSnapshots.Batch -shots file -out dir
    /// (file: one "name x y z  lookX lookY lookZ [fov]" per line; -rebuild rebuilds the level first).
    /// </summary>
    public static class TowerSnapshots
    {
        private const string ScenePath = "Assets/Scenes/Yanki_Main.unity";

        public static void Batch()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            string shots = Arg(args, "-shots"), folder = Arg(args, "-out");
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (System.Array.IndexOf(args, "-rebuild") >= 0)
            {
                YankiLevelBuilder.BuildLevel();
                EditorSceneManager.SaveOpenScenes();
                AssetDatabase.SaveAssets();
            }
            if (!string.IsNullOrEmpty(shots)) Render(File.ReadAllLines(shots), folder);
        }

        public static void Render(IEnumerable<string> lines, string folder)
        {
            Directory.CreateDirectory(folder);
            var go = new GameObject("SnapshotCamera") { hideFlags = HideFlags.HideAndDontSave };
            var camera = go.AddComponent<Camera>();
            Camera main = Camera.main;
            if (main != null) camera.CopyFrom(main);
            camera.nearClipPlane = 0.05f;
            var target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            // A torch in the hand, as the player would have it.
            var torch = go.AddComponent<Light>();
            torch.type = LightType.Spot;
            torch.spotAngle = 75f;
            torch.range = 14f;
            torch.color = new Color(1f, 0.93f, 0.8f);
            foreach (string line in lines)
            {
                string[] p = line.Split(new[] { ' ', '\t' }, System.StringSplitOptions.RemoveEmptyEntries);
                if (p.Length < 7 || p[0].StartsWith("#")) continue;
                float F(int i) => float.Parse(p[i], CultureInfo.InvariantCulture);
                go.transform.position = new Vector3(F(1), F(2), F(3));
                go.transform.LookAt(new Vector3(F(4), F(5), F(6)));
                camera.fieldOfView = p.Length > 7 ? F(7) : 65f;
                torch.intensity = p.Length > 8 ? F(8) : 0f;
                camera.targetTexture = target;
                camera.Render();
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(folder, p[0] + ".png"), image.EncodeToPNG());
            }
            RenderTexture.active = null;
            camera.targetTexture = null;
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(image);
        }

        private static string Arg(string[] args, string name)
        {
            int i = System.Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}
