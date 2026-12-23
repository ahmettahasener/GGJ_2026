using System.IO;
using UnityEditor;
using UnityEngine;

namespace Yanki.EditorTools
{
    /// <summary>Procedural detail textures (grey, tinted by material colour) and all level materials.</summary>
    public static partial class YankiLevelBuilder
    {
        private static Texture2D texNoise, texPlanks, texFloor, texConcrete, texGrime, texRoof, texBark, texFabric, texFlake, texMetal;
        private static Texture2D texWallAged, texDoorWood;
        private const string SurfaceTextureFolder = "Assets/_Yanki/ThirdParty/SurfaceTextures";

        private static Material matSiding, matPaint, matPaintWarm, matPaintBlue, matFloor, matCeiling, matConcrete, matFoundation,
            matDoorWood, matRoof, matTrim, matMetal, matMetalDark, matRedMetal, matWhiteMetal, matBrass, matWoodDark, matWoodOutdoor,
            matLog, matLogEnd, matFabricRed, matFabricGreen, matFabricBeige, matBlanket, matIron, matPaper, matBulb,
            matScreenGreen, matRedLight, matBlueLight, matHeadlight, matTaillight, matRock, matMountain, matTree,
            matGround, matTerrain, matGlass, matGlassClear, matGlassFrosted, matFlake, matCarGreen, matCarWhite, matRubber, matChrome, matSkin,
            matJacket, matHat, matSky, matRug, matMap, matStoveGlow;

        // ------------------------------------------------------------------ textures

        private static void CreateTextures()
        {
            texNoise = SaveTexture("T_Noise", 256, (x, y) => Gray(Fbm(x, y, 256, 8, 5)), false);
            texPlanks = SaveTexture("T_Planks", 128, PlankSiding, false);
            texFloor = SaveTexture("T_FloorPlanks", 128, FloorPlanks, false);
            texConcrete = SaveTexture("T_Concrete", 128, Concrete, false);
            texGrime = SaveTexture("T_Grime", 128, (x, y) => Gray(0.86f + (Fbm(x, y, 128, 4, 4) - 0.5f) * 0.18f), false);
            texRoof = SaveTexture("T_Roof", 128, RoofPaper, false);
            texBark = SaveTexture("T_Bark", 128, Bark, false);
            texFabric = SaveTexture("T_Fabric", 64, Fabric, false);
            texWallAged = BuildAgedWall();
            texDoorWood = SourceTexture("Wood066_1K-JPG_Color.jpg");
            texMetal = SaveTexture("T_Metal", 64, (x, y) => Gray(0.8f + (Fbm(x * 0.2f, y * 4f, 64, 16, 3) - 0.5f) * 0.3f), false);
            texFlake = SaveTexture("T_Flake", 32, Flake, true);
        }

        private static Color Gray(float v) => new Color(v, v, v, 1f);

        private static float Hash(int x, int y, int seed = 0)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + seed * 1442695041;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
            }
        }

        /// <summary>Tileable value-noise fbm. period = texture size in pixels, cells = base cells across.</summary>
        private static float Fbm(float x, float y, int period, int cells, int octaves)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int o = 0; o < octaves; o++)
            {
                int c = cells << o;
                float fx = x / period * c, fy = y / period * c;
                int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy);
                float tx = fx - x0, ty = fy - y0;
                tx = tx * tx * (3f - 2f * tx);
                ty = ty * ty * (3f - 2f * ty);
                float a = Hash(Mod(x0, c), Mod(y0, c), o), b = Hash(Mod(x0 + 1, c), Mod(y0, c), o);
                float d = Hash(Mod(x0, c), Mod(y0 + 1, c), o), e = Hash(Mod(x0 + 1, c), Mod(y0 + 1, c), o);
                sum += Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(d, e, tx), ty) * amp;
                norm += amp;
                amp *= 0.5f;
            }
            return sum / norm;
        }

        private static int Mod(int v, int m) => ((v % m) + m) % m;

        private static Color PlankSiding(int x, int y)
        {
            const int plank = 16; // 8 boards per texture
            int row = y / plank;
            int inRow = y % plank;
            float tone = 0.72f + Hash(row, 3) * 0.22f;
            float grain = (Fbm(x * 0.25f, y * 3f, 128, 8, 3) - 0.5f) * 0.25f;
            float lap = inRow < 2 ? 0.45f : (inRow > plank - 3 ? 0.85f : 1f); // shadow under each lapped board
            float weather = (Fbm(x, y, 128, 4, 3) - 0.5f) * 0.2f;
            return Gray(Mathf.Clamp01((tone + grain + weather) * lap));
        }

        private static Color FloorPlanks(int x, int y)
        {
            const int plank = 16;
            int row = y / plank;
            int offset = (int)(Hash(row, 9) * 128);
            int column = (x + offset) / 64;
            bool joint = (x + offset) % 64 < 1 || y % plank < 1;
            float tone = 0.7f + Hash(row * 7 + column, 11) * 0.28f;
            float grain = (Fbm(x * 0.2f, y * 3f, 128, 8, 3) - 0.5f) * 0.3f;
            return Gray(joint ? 0.35f : Mathf.Clamp01(tone + grain));
        }

        private static Color Concrete(int x, int y)
        {
            float blotch = Fbm(x, y, 128, 4, 5);
            float speck = Hash(x, y, 5) > 0.97f ? -0.15f : 0f;
            return Gray(Mathf.Clamp01(0.75f + (blotch - 0.5f) * 0.35f + speck));
        }

        private static Color RoofPaper(int x, int y)
        {
            int band = y / 32;
            int inBand = y % 32;
            float tone = 0.8f + Hash(band, 21) * 0.15f;
            float seam = inBand < 2 ? 0.55f : 1f;
            float n = (Fbm(x, y, 128, 8, 4) - 0.5f) * 0.3f;
            return Gray(Mathf.Clamp01((tone + n) * seam));
        }

        private static Color Bark(int x, int y)
        {
            float streak = Fbm(x * 4f, y * 0.25f, 128, 8, 4);
            float crack = Mathf.Abs(Fbm(x * 2f, y * 0.5f, 128, 8, 2) - 0.5f) < 0.04f ? 0.5f : 1f;
            return Gray(Mathf.Clamp01((0.55f + streak * 0.5f) * crack));
        }

        private static Color Fabric(int x, int y)
        {
            bool weave = ((x / 2) + (y / 2)) % 2 == 0;
            float n = (Fbm(x, y, 64, 4, 3) - 0.5f) * 0.15f;
            return Gray(Mathf.Clamp01((weave ? 0.92f : 0.8f) + n));
        }

        private static Color Flake(int x, int y)
        {
            float dx = (x + 0.5f) / 16f - 1f, dy = (y + 0.5f) / 16f - 1f;
            float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
            a = a * a * (3f - 2f * a);
            return new Color(1f, 1f, 1f, a);
        }

        private static Texture2D SaveTexture(string name, int size, System.Func<int, int, Color> pixel, bool alpha)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    pixels[y * size + x] = pixel(x, y);
            texture.SetPixels(pixels);
            texture.Apply();

            string path = GeneratedFolder + "/Textures/" + name + ".png";
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.wrapMode = alpha ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Bilinear;
            importer.mipmapEnabled = true;
            importer.alphaIsTransparency = alpha;
            importer.sRGBTexture = !(name == "T_Noise");
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ------------------------------------------------------------------ materials

        private static void CreateMaterials()
        {
            Shader lit = Shader.Find("Yanki/SnowLit");

            matSiding = Lit("M_Siding", new Color(0.45f, 0.36f, 0.28f), texPlanks, 1f, 1f);
            // Painted plaster that has lived through winters: soot, water tide lines, drips, rust.
            Texture2D wall = texWallAged != null ? texWallAged : texGrime;
            float wallTiling = texWallAged != null ? 0.42f : 1.2f;
            matPaint = Lit("M_Paint", new Color(0.6f, 0.64f, 0.54f), wall, wallTiling, 0f);
            matPaintWarm = Lit("M_PaintWarm", new Color(0.72f, 0.62f, 0.47f), wall, wallTiling, 0f);
            matPaintBlue = Lit("M_PaintBlue", new Color(0.5f, 0.57f, 0.62f), wall, wallTiling, 0f);
            // The interior walls are large and lit flat: no visible repeat, no single flat colour.
            foreach (Material paint in new[] { matPaint, matPaintWarm, matPaintBlue })
            {
                paint.SetFloat("_Stochastic", 1f);
                paint.SetFloat("_MacroVariation", 0.8f);
                EditorUtility.SetDirty(paint);
            }
            matDoorWood = texDoorWood != null
                ? Lit("M_DoorWood", new Color(0.62f, 0.5f, 0.4f), texDoorWood, 0.9f, 0f)
                : Lit("M_DoorWood", new Color(0.33f, 0.21f, 0.13f), texFloor, 1.4f, 0f);
            matFloor = Lit("M_Floor", new Color(0.46f, 0.32f, 0.21f), texFloor, 1.25f, 0f);
            matCeiling = Lit("M_Ceiling", new Color(0.72f, 0.7f, 0.63f), texPlanks, 1.25f, 0f);
            matConcrete = Lit("M_Concrete", new Color(0.5f, 0.5f, 0.48f), texConcrete, 0.9f, 0f);
            matFoundation = Lit("M_Foundation", new Color(0.44f, 0.44f, 0.42f), texConcrete, 0.4f, 1f);
            matRoof = Lit("M_Roof", new Color(0.17f, 0.16f, 0.16f), texRoof, 0.5f, 1f);
            matTrim = Lit("M_Trim", new Color(0.8f, 0.78f, 0.72f), texGrime, 1f, 0.6f);
            matMetal = Lit("M_Metal", new Color(0.36f, 0.37f, 0.38f), texMetal, 1f, 1f);
            matMetalDark = Lit("M_MetalDark", new Color(0.1f, 0.1f, 0.11f), texMetal, 1f, 0f);
            matRedMetal = Lit("M_RedMetal", new Color(0.6f, 0.13f, 0.1f), texMetal, 1f, 1f);
            matWhiteMetal = Lit("M_WhiteMetal", new Color(0.82f, 0.82f, 0.8f), texMetal, 1f, 1f);
            matBrass = Lit("M_Brass", new Color(0.62f, 0.48f, 0.24f), texMetal, 1f, 0f);
            matWoodDark = Lit("M_WoodDark", new Color(0.3f, 0.19f, 0.12f), texFloor, 1.4f, 0f);
            matWoodOutdoor = Lit("M_WoodOutdoor", new Color(0.38f, 0.32f, 0.26f), texPlanks, 0.8f, 1f);
            matLog = Lit("M_Log", new Color(0.36f, 0.28f, 0.21f), texBark, 1f, 1f);
            matLogEnd = Lit("M_LogEnd", new Color(0.66f, 0.53f, 0.38f), texConcrete, 2f, 1f);
            matFabricRed = Lit("M_FabricRed", new Color(0.46f, 0.13f, 0.11f), texFabric, 2f, 0f);
            matFabricGreen = Lit("M_FabricGreen", new Color(0.22f, 0.31f, 0.23f), texFabric, 2f, 0f);
            matFabricBeige = Lit("M_FabricBeige", new Color(0.68f, 0.6f, 0.47f), texFabric, 2f, 0f);
            matBlanket = Lit("M_Blanket", new Color(0.36f, 0.26f, 0.2f), texFabric, 1f, 0f);
            matRug = Lit("M_Rug", new Color(0.45f, 0.2f, 0.16f), texFabric, 1.5f, 0f);
            matIron = Lit("M_Iron", new Color(0.07f, 0.07f, 0.07f), texMetal, 1f, 0f);
            matPaper = Lit("M_Paper", new Color(0.66f, 0.64f, 0.58f), texGrime, 2f, 0f);
            matMap = Lit("M_Map", new Color(0.7f, 0.72f, 0.6f), texNoise, 0.6f, 0f);
            matSkin = Lit("M_Skin", new Color(0.74f, 0.57f, 0.46f), texGrime, 1f, 0f);
            matJacket = Lit("M_Jacket", new Color(0.33f, 0.26f, 0.18f), texFabric, 2f, 0f);
            matHat = Lit("M_Hat", new Color(0.42f, 0.33f, 0.22f), texFabric, 2f, 0f);
            matCarGreen = Lit("M_CarGreen", new Color(0.1f, 0.2f, 0.15f), texMetal, 1f, 1f);
            matCarWhite = Lit("M_CarWhite", new Color(0.86f, 0.86f, 0.83f), texMetal, 1f, 1f);
            matRubber = Lit("M_Rubber", new Color(0.05f, 0.05f, 0.05f), texFabric, 2f, 0.3f);
            matChrome = Lit("M_Chrome", new Color(0.72f, 0.73f, 0.75f), texMetal, 1f, 0.4f);
            matRock = Lit("M_Rock", new Color(0.38f, 0.38f, 0.4f), texConcrete, 0.3f, 1f);

            matMountain = Lit("M_Mountain", new Color(0.27f, 0.26f, 0.27f), texConcrete, 0.02f, 1f);
            matMountain.SetFloat("_SnowSharpness", 3f);
            matMountain.SetFloat("_SnowWorldScale", 0.01f);

            matTree = Lit("M_Tree", Color.white, texNoise, 0.5f, 0.62f);
            matTree.SetFloat("_UseVertexColor", 1f);
            matTree.SetFloat("_WindStrength", 0.7f);
            matTree.SetFloat("_SnowSharpness", 5f);
            matTree.enableInstancing = true;

            matBulb = Emissive("M_Bulb", new Color(1f, 0.85f, 0.6f), new Color(4f, 2.8f, 1.6f));
            matStoveGlow = Emissive("M_StoveGlow", new Color(1f, 0.5f, 0.2f), new Color(3f, 1.1f, 0.3f));
            matScreenGreen = Emissive("M_ScreenGreen", new Color(0.3f, 0.9f, 0.4f), new Color(0.4f, 1.6f, 0.6f));
            matRedLight = Emissive("M_RedLight", new Color(1f, 0.1f, 0.08f), new Color(4f, 0.3f, 0.2f));
            matBlueLight = Emissive("M_BlueLight", new Color(0.1f, 0.2f, 1f), new Color(0.3f, 0.6f, 4f));
            matHeadlight = Emissive("M_Headlight", new Color(1f, 0.95f, 0.8f), new Color(6f, 5.6f, 4.5f));
            matTaillight = Emissive("M_Taillight", new Color(0.8f, 0.05f, 0.05f), new Color(2f, 0.1f, 0.1f));

            matGround = SaveMaterial("M_SnowGround", Shader.Find("Yanki/SnowGround"), m => m.SetTexture("_NoiseMap", texNoise));
            matTerrain = SaveMaterial("M_SnowTerrain", Shader.Find("Yanki/SnowGround"), m =>
            {
                m.SetTexture("_NoiseMap", texNoise);
                m.SetFloat("_UseMaskMap", 1f);
                m.SetFloat("_SparkleScale", 30f);
            });

            matGlass = SaveMaterial("M_Glass", Shader.Find("Yanki/Glass"), m => { });
            matGlassClear = SaveMaterial("M_GlassClear", Shader.Find("Yanki/Glass"), m =>
            {
                m.SetColor("_Tint", new Color(0.55f, 0.65f, 0.7f, 0.08f));
                m.SetFloat("_FrostHeight", 0.12f);
            });

            matGlassFrosted = SaveMaterial("M_GlassFrosted", Shader.Find("Yanki/Glass"), m =>
            {
                m.SetFloat("_Frosted", 1f);
                m.SetColor("_FrostedColor", new Color(0.78f, 0.82f, 0.86f, 0.56f));
                m.SetColor("_RimColor", new Color(0.7f, 0.8f, 0.85f, 0.12f));
                m.SetFloat("_FrostHeight", 0f);
            });

            matFlake = SaveMaterial("M_SnowFlake", Shader.Find("Yanki/SnowFlake"), m => m.SetTexture("_MainTex", texFlake));
            matSky = SaveMaterial("M_Sky", Shader.Find("Yanki/Sky"), m =>
            {
                m.SetFloat("_SunSize", 0.00016f);
                m.SetFloat("_MoonSize", 0.00022f);
                m.SetFloat("_CloudScale", 1.5f);
                m.SetFloat("_CloudCoverage", 0.56f);
            });
        }

        // ------------------------------------------------------------------ photo surfaces

        /// <summary>A texture from ThirdParty/SurfaceTextures, imported as a repeating colour map.</summary>
        private static Texture2D SourceTexture(string file)
        {
            string path = SurfaceTextureFolder + "/" + file;
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer)) return null;
            bool dirty = false;
            if (importer.isReadable) { importer.isReadable = false; dirty = true; }
            if (importer.wrapMode != TextureWrapMode.Repeat) { importer.wrapMode = TextureWrapMode.Repeat; dirty = true; }
            if (importer.maxTextureSize > 1024) { importer.maxTextureSize = 1024; dirty = true; }
            if (dirty) importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>
        /// The plaster photo, made grey (the material tints it) and aged: soot blooms, water tide
        /// lines with darker rims, drips running down, a few rust spots bleeding from nail heads.
        /// Everything tiles, since walls are mapped in world space.
        /// </summary>
        private static Texture2D BuildAgedWall()
        {
            // Read from the file: switching the import to readable and back cost two reimports each
            // build and now and then came back unreadable, which stopped the build.
            string source = SurfaceTextureFolder + "/PaintedPlaster017_2K-JPG_Color.jpg";
            if (!System.IO.File.Exists(source)) return null;
            var plaster = new Texture2D(2, 2) { wrapMode = TextureWrapMode.Repeat };
            plaster.LoadImage(System.IO.File.ReadAllBytes(source));
            const int size = 1024;
            // Average brightness, so the result sits round a known level whatever the photo is.
            float mean = 0f;
            for (int i = 0; i < 64; i++) mean += plaster.GetPixelBilinear(Hash(i, 3) , Hash(i, 7)).grayscale;
            mean = Mathf.Max(0.05f, mean / 64f);
            var nails = new Vector3[9];
            for (int i = 0; i < nails.Length; i++) nails[i] = new Vector3(Hash(i, 41) * size, Hash(i, 43) * size, 3f + Hash(i, 47) * 5f);

            Texture2D result = SaveTexture("T_WallAged", size, (x, y) =>
            {
                float u = x / (float)size, v = y / (float)size;
                // The photo's peeled patches read as tears everywhere: keep a third of their contrast.
                float photo = (1f + (plaster.GetPixelBilinear(u, v).grayscale / mean - 1f) * 0.33f) * 0.84f;
                // Soot / damp blooms and their tide lines.
                float bloom = Fbm(x, y, size, 5, 5);
                float stain = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 0.76f, bloom));
                float rim = Mathf.Exp(-Mathf.Pow((bloom - 0.625f) / 0.012f, 2f));
                // Drips: thin columns that fade as they run down from somewhere above (v grows upward).
                int column = x / 6;
                float dripOn = Hash(column, 91) > 0.93f ? 1f : 0f;
                float dripStart = Hash(column, 93);
                float runDown = Mathf.Repeat(dripStart - v, 1f);
                float drip = dripOn * Mathf.Clamp01(1f - runDown / (0.25f + Hash(column, 97) * 0.5f)) * (0.6f + 0.4f * Fbm(x, y, size, 32, 2));
                float edge = Mathf.Abs((x % 6) - 2.5f) / 3f;
                drip *= 1f - edge * edge;
                // Rust bleeding from nail heads, running down.
                float rust = 0f;
                foreach (Vector3 n in nails)
                {
                    float dx = Mathf.Abs(Mathf.Repeat(x - n.x + size * 0.5f, size) - size * 0.5f);
                    float dy = Mathf.Repeat(n.y - y + size * 0.5f, size) - size * 0.5f;   // >0 below the nail
                    float head = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) / n.z);
                    float run = dy > 0f ? Mathf.Clamp01(1f - dx / (n.z * 0.7f)) * Mathf.Clamp01(1f - dy / (40f + n.z * 12f)) : 0f;
                    rust = Mathf.Max(rust, Mathf.Max(head, run * 0.7f));
                }
                float shade = photo * (1f - stain * 0.22f - rim * 0.16f - drip * 0.18f);
                var c = new Color(shade, shade, shade, 1f);
                return Color.Lerp(c, new Color(shade * 0.82f, shade * 0.52f, shade * 0.3f, 1f), rust * 0.85f);
            }, false);

            // The photo does not need to stay readable (or in memory) at runtime.
            Object.DestroyImmediate(plaster);
            SourceTexture("PaintedPlaster017_2K-JPG_Color.jpg");
            return result;
        }

        private static Material Lit(string name, Color color, Texture2D texture, float tilesPerMetre, float snow)
        {
            return SaveMaterial(name, Shader.Find("Yanki/SnowLit"), m =>
            {
                m.SetColor("_BaseColor", color);
                m.SetTexture("_BaseMap", texture);
                m.SetTextureScale("_BaseMap", Vector2.one * tilesPerMetre);
                m.SetFloat("_SnowAmount", snow);
                m.SetTexture("_SnowMap", texNoise);
                m.SetFloat("_UseVertexColor", 0f);
                m.SetFloat("_WindStrength", 0f);
                m.SetColor("_EmissionColor", Color.black);
            });
        }

        private static Material Emissive(string name, Color color, Color emission)
        {
            return SaveMaterial(name, Shader.Find("Yanki/SnowLit"), m =>
            {
                m.SetColor("_BaseColor", color);
                m.SetTexture("_BaseMap", texGrime);
                m.SetFloat("_SnowAmount", 0f);
                m.SetTexture("_SnowMap", texNoise);
                m.SetColor("_EmissionColor", emission);
            });
        }

        private static Material SaveMaterial(string name, Shader shader, System.Action<Material> setup)
        {
            string path = GeneratedFolder + "/Materials/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            setup(material);
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
