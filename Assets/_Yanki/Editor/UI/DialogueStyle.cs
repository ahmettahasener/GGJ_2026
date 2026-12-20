using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using Yanki.Dialogue;

namespace Yanki.EditorTools
{
    /// <summary>
    /// Restyles the HUD: Spectral (SIL OFL, ThirdParty/Fonts/Spectral) for every HUD text and a
    /// cinematic subtitle panel for dialogue: a soft dark gradient rising from the bottom of the
    /// screen instead of a flat box, a letter-spaced speaker name, a readable serif body with a soft
    /// shadow, and a quiet pulsing "continue" hint. Menu: Yanki/UI/Apply Dialogue Style.
    /// </summary>
    public static class DialogueStyle
    {
        private const string FontFolder = "Assets/_Yanki/ThirdParty/Fonts/Spectral";
        private const string OutFolder = "Assets/_Yanki/Generated/Fonts";
        private const string ShadePath = "Assets/_Yanki/Generated/Textures/T_DialogueShade.png";

        // Every letter Turkish needs, plus punctuation used in the dialogue files.
        private const string Charset =
            " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~" +
            "ÇĞİÖŞÜçğıöşüÂâÎîÛûÉéÈèÀàÄäËëÏïÔô…–—‘’“”«»•·°";

        private static readonly Color NameColor = new Color(0.86f, 0.74f, 0.55f, 1f);
        private static readonly Color BodyColor = new Color(0.93f, 0.91f, 0.86f, 1f);
        private static readonly Color HintColor = new Color(0.85f, 0.82f, 0.76f, 0.55f);

        [MenuItem("Yanki/UI/Apply Dialogue Style")]
        public static void Apply()
        {
            Directory.CreateDirectory(OutFolder);
            TMP_FontAsset regular = FontAsset("Spectral-Regular");
            TMP_FontAsset italic = FontAsset("Spectral-Italic");
            TMP_FontAsset semibold = FontAsset("Spectral-SemiBold");
            if (regular == null)
            {
                Debug.LogError("[Yanki] Spectral fonts not found in " + FontFolder);
                return;
            }
            LinkFamily(regular, italic, semibold);
            LinkFamily(semibold, italic, semibold);
            Material bodyShadow = ShadowMaterial(regular, "Spectral-Regular Shadow", 0.75f);
            Material nameShadow = ShadowMaterial(semibold, "Spectral-SemiBold Shadow", 0.6f);
            // Every line of HUD text gets a soft dark underlay: it has to stay readable over snow
            // glare, lamps, frosted glass and the white sky, not just over the dialogue panel.
            Material italicShadow = italic != null ? ShadowMaterial(italic, "Spectral-Italic Shadow", 0.8f) : bodyShadow;
            Sprite shade = ShadeSprite();

            var view = Object.FindFirstObjectByType<DialogueView>(FindObjectsInactive.Include);
            if (view == null)
            {
                Debug.LogError("[Yanki] No DialogueView in the open scene.");
                return;
            }

            // Every HUD text gets the new family.
            foreach (TMP_Text text in view.GetComponentsInChildren<TMP_Text>(true))
            {
                text.font = regular;
                text.fontSharedMaterial = regular.material;
                EditorUtility.SetDirty(text);
            }

            var so = new SerializedObject(view);
            var panel = so.FindProperty("panel").objectReferenceValue as Image;
            var speaker = so.FindProperty("speakerName").objectReferenceValue as TMP_Text;
            var body = so.FindProperty("body").objectReferenceValue as TMP_Text;
            var marker = so.FindProperty("continueMarker").objectReferenceValue as GameObject;
            so.FindProperty("panelColor").colorValue = new Color(0.015f, 0.015f, 0.02f, 0.92f);
            so.FindProperty("faceNameColor").colorValue = NameColor;
            so.FindProperty("radioNameColor").colorValue = new Color(0.62f, 0.8f, 0.66f, 1f);
            so.FindProperty("bodyColor").colorValue = BodyColor;
            so.FindProperty("thoughtColor").colorValue = new Color(0.74f, 0.77f, 0.84f, 1f);
            so.ApplyModifiedPropertiesWithoutUndo();

            if (panel != null)
            {
                // Full-width shade rising from the bottom edge.
                var rt = panel.rectTransform;
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(1f, 0f);
                rt.pivot = new Vector2(0.5f, 0f);
                rt.anchoredPosition = Vector2.zero;
                rt.sizeDelta = new Vector2(0f, 330f);
                panel.sprite = shade;
                panel.type = Image.Type.Simple;
                panel.preserveAspect = false;
                panel.raycastTarget = false;
                EditorUtility.SetDirty(panel);
            }

            if (speaker != null)
            {
                Place(speaker.rectTransform, new Vector2(0f, -96f), new Vector2(1100f, 34f));
                speaker.font = semibold;
                speaker.fontSharedMaterial = nameShadow;
                speaker.fontSize = 21f;
                speaker.fontStyle = FontStyles.UpperCase;
                speaker.characterSpacing = 14f;
                speaker.alignment = TextAlignmentOptions.Top;
                speaker.textWrappingMode = TextWrappingModes.NoWrap;
                EditorUtility.SetDirty(speaker);
            }

            if (body != null)
            {
                Place(body.rectTransform, new Vector2(0f, -136f), new Vector2(1080f, 140f));
                body.font = regular;
                body.fontSharedMaterial = bodyShadow;
                body.fontSize = 31f;
                body.lineSpacing = 6f;
                body.characterSpacing = 0.5f;
                body.alignment = TextAlignmentOptions.Top;
                body.textWrappingMode = TextWrappingModes.Normal;
                body.color = BodyColor;
                EditorUtility.SetDirty(body);
            }

            if (marker != null)
            {
                var rt = (RectTransform)marker.transform;
                Place(rt, new Vector2(0f, -286f), new Vector2(400f, 26f));
                var hint = marker.GetComponent<TMP_Text>();
                if (hint != null)
                {
                    hint.font = italic != null ? italic : regular;
                    hint.fontSharedMaterial = italicShadow;
                    hint.fontSize = 17f;
                    hint.characterSpacing = 4f;
                    hint.alignment = TextAlignmentOptions.Center;
                    hint.color = HintColor;
                    hint.text = "E  ·  devam";
                    EditorUtility.SetDirty(hint);
                }
            }

            StyleChoices(view, regular, italic, bodyShadow, italicShadow);
            ShadowHudText(view, regular, italic, bodyShadow, italicShadow);

            EditorSceneManager.MarkSceneDirty(view.gameObject.scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[Yanki] Dialogue style applied (Spectral, cinematic subtitle panel).");
        }

        /// <summary>Top-centre anchoring inside the shade panel.</summary>
        private static void Place(RectTransform rt, Vector2 position, Vector2 size)
        {
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
        }

        /// <summary>The interaction prompt, task list, captions and skip hint: same underlay as the subtitles.</summary>
        private static void ShadowHudText(DialogueView view, TMP_FontAsset regular, TMP_FontAsset italic, Material regularShadow, Material italicShadow)
        {
            Canvas canvas = view.GetComponentInParent<Canvas>();
            if (canvas == null) return;
            Transform root = canvas.rootCanvas.transform;
            foreach (TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true))
            {
                Material current = text.fontSharedMaterial;
                if (current != null && current.name.Contains("Shadow")) continue;
                // A material only works with its own font's atlas.
                if (text.font == regular) text.fontSharedMaterial = regularShadow;
                else if (text.font == italic && italic != null) text.fontSharedMaterial = italicShadow;
                else continue;
                EditorUtility.SetDirty(text);
            }
        }

        private static void StyleChoices(DialogueView view, TMP_FontAsset regular, TMP_FontAsset italic, Material shadow, Material italicShadow)
        {
            var so = new SerializedObject(view);
            var prompt = so.FindProperty("choicePrompt").objectReferenceValue as TMP_Text;
            if (prompt != null)
            {
                prompt.font = italic != null ? italic : regular;
                prompt.fontSharedMaterial = italicShadow;
                prompt.fontSize = 24f;
                prompt.color = new Color(0.8f, 0.8f, 0.82f, 0.9f);
                prompt.alignment = TextAlignmentOptions.Center;
                EditorUtility.SetDirty(prompt);
            }

            SerializedProperty buttons = so.FindProperty("choiceButtons");
            SerializedProperty labels = so.FindProperty("choiceLabels");
            // Room between options, so a two-line option never runs into the next.
            var root = so.FindProperty("choiceRoot").objectReferenceValue as CanvasGroup;
            var list = root != null ? root.GetComponent<VerticalLayoutGroup>() : null;
            if (list != null)
            {
                list.spacing = 18f;
                EditorUtility.SetDirty(list);
            }
            for (int i = 0; i < buttons.arraySize; i++)
            {
                var button = buttons.GetArrayElementAtIndex(i).objectReferenceValue as Button;
                if (button == null) continue;
                var image = button.GetComponent<Image>();
                if (image != null)
                {
                    image.sprite = null;
                    image.color = Color.white;
                    EditorUtility.SetDirty(image);
                }
                ColorBlock colors = button.colors;
                colors.normalColor = new Color(0f, 0f, 0f, 0.45f);
                colors.highlightedColor = new Color(0.55f, 0.42f, 0.25f, 0.55f);
                colors.selectedColor = colors.highlightedColor;
                colors.pressedColor = new Color(0.75f, 0.6f, 0.38f, 0.65f);
                colors.fadeDuration = 0.12f;
                button.colors = colors;
                EditorUtility.SetDirty(button);

                // Each option is as tall as its text (plus padding): long lines wrap and push the
                // ones below down instead of spilling over them.
                var fit = button.GetComponent<HorizontalLayoutGroup>();
                if (fit == null) fit = button.gameObject.AddComponent<HorizontalLayoutGroup>();
                fit.padding = new RectOffset(22, 22, 12, 12);
                fit.childControlWidth = true;
                fit.childControlHeight = true;
                fit.childForceExpandWidth = true;
                fit.childForceExpandHeight = true;
                fit.childAlignment = TextAnchor.MiddleLeft;
                EditorUtility.SetDirty(fit);

                if (i < labels.arraySize && labels.GetArrayElementAtIndex(i).objectReferenceValue is TMP_Text label)
                {
                    label.font = regular;
                    label.fontSharedMaterial = shadow;
                    label.fontSize = 26f;
                    label.textWrappingMode = TextWrappingModes.Normal;
                    label.lineSpacing = 6f;
                    label.color = BodyColor;
                    EditorUtility.SetDirty(label);
                }
            }
        }

        private static TMP_FontAsset FontAsset(string name)
        {
            string assetPath = OutFolder + "/" + name + " SDF.asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
            if (existing != null) return existing;

            var font = AssetDatabase.LoadAssetAtPath<Font>(FontFolder + "/" + name + ".ttf");
            if (font == null) return null;

            TMP_FontAsset asset = TMP_FontAsset.CreateFontAsset(font, 72, 8, GlyphRenderMode.SDFAA, 1024, 1024,
                                                                AtlasPopulationMode.Dynamic, true);
            asset.name = name + " SDF";
            AssetDatabase.CreateAsset(asset, assetPath);
            asset.atlasTextures[0].name = name + " Atlas";
            AssetDatabase.AddObjectToAsset(asset.atlasTextures[0], asset);
            asset.material.name = name + " Material";
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            asset.TryAddCharacters(Charset, out string missing);
            if (!string.IsNullOrEmpty(missing)) Debug.LogWarning($"[Yanki] {name} lacks: {missing}");
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return asset;
        }

        /// <summary>Tells TMP which file to use for italic and bold so it does not fake them.</summary>
        private static void LinkFamily(TMP_FontAsset asset, TMP_FontAsset italic, TMP_FontAsset bold)
        {
            if (asset == null) return;
            var so = new SerializedObject(asset);
            SerializedProperty table = so.FindProperty("m_FontWeightTable");
            if (table == null || table.arraySize < 8) return;
            if (italic != null)
            {
                SerializedProperty normalItalic = table.GetArrayElementAtIndex(4).FindPropertyRelative("italicTypeFace");
                if (normalItalic != null) normalItalic.objectReferenceValue = italic;
            }
            if (bold != null)
            {
                SerializedProperty boldRegular = table.GetArrayElementAtIndex(7).FindPropertyRelative("regularTypeFace");
                if (boldRegular != null) boldRegular.objectReferenceValue = bold;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Material ShadowMaterial(TMP_FontAsset font, string name, float strength)
        {
            if (font == null) return null;
            string path = OutFolder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(font.material);
                AssetDatabase.CreateAsset(material, path);
            }
            material.CopyPropertiesFromMaterial(font.material);
            material.EnableKeyword("UNDERLAY_ON");
            material.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, strength));
            material.SetFloat("_UnderlayOffsetX", 0.35f);
            material.SetFloat("_UnderlayOffsetY", -0.45f);
            material.SetFloat("_UnderlayDilate", 0.25f);
            material.SetFloat("_UnderlaySoftness", 0.55f);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>White texture whose alpha rises smoothly from the bottom edge (filmic subtitle shade).</summary>
        private static Sprite ShadeSprite()
        {
            const int width = 8, height = 256;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            for (int y = 0; y < height; y++)
            {
                float t = y / (float)(height - 1);           // 0 = bottom, 1 = top
                float alpha = Mathf.Pow(1f - t, 1.6f);       // dense at the bottom, gone at the top
                alpha = Mathf.SmoothStep(0f, 1f, alpha) * 0.95f;
                for (int x = 0; x < width; x++) texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
            texture.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(ShadePath));
            File.WriteAllBytes(ShadePath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(ShadePath, ImportAssetOptions.ForceUpdate);

            var importer = (TextureImporter)AssetImporter.GetAtPath(ShadePath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(ShadePath);
        }
    }
}
