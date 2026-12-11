using System;
using System.IO;
using StudioClock.Core;
using StudioClock.UI;
using StudioClock.Upgrades;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace StudioClock.EditorTools
{
    /// <summary>
    /// Builds the top-right settings launcher plus the modal pause panel: title, four mixer
    /// sliders, close X and a two-button quit confirmation. Safe to re-run.
    /// </summary>
    public static class SettingsPanelSetup
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainScene.unity";
        private const string FontPath = "Assets/_Project/Font/W95F SDF.asset";
        private const string GearSpritePath = "Assets/_Project/Art/Sprites/Gear.png";
        private const string OverlayName = "SettingsOverlay";

        private static readonly Color TextColor = new Color32(242, 244, 248, 255);
        private static readonly Color MutedColor = new Color32(150, 160, 180, 255);
        private static readonly Color GoldColor = new Color32(255, 200, 92, 255);
        private static readonly Color PanelColor = new Color32(20, 26, 40, 255);
        private static readonly Color CardColor = new Color32(28, 34, 48, 255);
        private static readonly Color SheetColor = new Color32(14, 18, 27, 255);
        private static readonly Color OverlayColor = new Color32(8, 11, 18, 236);
        private static readonly Color BorderColor = new Color32(255, 200, 92, 115);
        private static readonly Color CloseColor = new Color32(58, 70, 96, 255);
        private static readonly Color BlueColor = new Color32(64, 116, 255, 255);
        private static readonly Color RedColor = new Color32(255, 90, 95, 255);
        private static readonly Color QuitButtonColor = new Color32(176, 68, 74, 255);
        private static readonly Color DarkTextColor = new Color32(18, 23, 34, 255);

        [MenuItem("StudioClock/Build Settings Panel")]
        public static void SetupFromMenu()
        {
            Execute(false);
        }

        public static void Build()
        {
            Execute(true);
        }

        private static void Execute(bool exitWhenDone)
        {
            int exitCode = 0;

            try
            {
                TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
                if (font == null)
                {
                    font = TMP_Settings.defaultFontAsset;
                }

                if (font == null)
                {
                    throw new IOException("TMP font missing. Import TMP Essential Resources first.");
                }

                Scene scene = EditorSceneManager.GetActiveScene();
                if (scene.path != ScenePath)
                {
                    scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                }

                GameObject hudObject = GameObject.Find("Hud");
                GameObject uiRootObject = GameObject.Find("UIRoot");
                if (hudObject == null || uiRootObject == null)
                {
                    throw new IOException("Hud/UIRoot missing - run the stage 3 builder first.");
                }

                AudioSetup.SetupAudio();

                RectTransform hud = (RectTransform)hudObject.transform;
                RectTransform uiRoot = (RectTransform)uiRootObject.transform;

                Transform existingLauncher = hud.Find("SettingsButton");
                if (existingLauncher != null)
                {
                    UnityEngine.Object.DestroyImmediate(existingLauncher.gameObject);
                }

                Transform existingOverlay = uiRoot.Find(OverlayName);
                if (existingOverlay != null)
                {
                    UnityEngine.Object.DestroyImmediate(existingOverlay.gameObject);
                }

                Button openButton = BuildLauncher(hud, LoadOrCreateGearSprite());
                SettingsPanel panel = BuildOverlay(uiRoot, font, out Button closeButton);
                WirePanel(panel, openButton, closeButton);

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.SaveAssets();

                Debug.Log("[Settings] Launcher, modal panel, sliders and quit confirmation built.");
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Settings] Setup failed: {exception}");
                exitCode = 1;
            }
            finally
            {
                if (exitWhenDone)
                {
                    EditorApplication.Exit(exitCode);
                }
            }
        }

        private static Button BuildLauncher(RectTransform hud, Sprite gearSprite)
        {
            GameObject buttonObject = new GameObject(
                "SettingsButton",
                typeof(RectTransform),
                typeof(Image),
                typeof(Button));
            buttonObject.transform.SetParent(hud, false);

            RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
            buttonRect.anchorMin = new Vector2(1f, 1f);
            buttonRect.anchorMax = new Vector2(1f, 1f);
            buttonRect.pivot = new Vector2(1f, 1f);
            buttonRect.anchoredPosition = new Vector2(-24f, -24f);
            buttonRect.sizeDelta = new Vector2(112f, 112f);

            Image buttonImage = buttonObject.GetComponent<Image>();
            buttonImage.sprite = gearSprite;
            buttonImage.color = Color.white;
            buttonImage.preserveAspect = true;
            buttonImage.raycastTarget = true;

            Button button = buttonObject.GetComponent<Button>();
            button.targetGraphic = buttonImage;

            // The chrono bank sits below the gear and its cash popups rise through this area.
            // Drawing the gear first keeps those popups readable instead of clipped behind it.
            Transform chronoBank = hud.Find("ChronoBank");
            if (chronoBank != null)
            {
                buttonObject.transform.SetSiblingIndex(chronoBank.GetSiblingIndex());
            }

            return button;
        }

        private static Sprite LoadOrCreateGearSprite()
        {
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(GearSpritePath);
            if (sprite != null)
            {
                return sprite;
            }

            const int size = 128;
            const int samples = 4;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color32[] pixels = new Color32[size * size];
            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 gold = new Color32(255, 200, 92, 255);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int covered = 0;
                    for (int sy = 0; sy < samples; sy++)
                    {
                        for (int sx = 0; sx < samples; sx++)
                        {
                            float dx = x + (sx + 0.5f) / samples - size * 0.5f;
                            float dy = y + (sy + 0.5f) / samples - size * 0.5f;
                            float radius = Mathf.Sqrt(dx * dx + dy * dy);
                            float angle = Mathf.Atan2(dy, dx);
                            if (IsGearSolid(radius, angle))
                            {
                                covered++;
                            }
                        }
                    }

                    if (covered == 0)
                    {
                        pixels[y * size + x] = clear;
                    }
                    else
                    {
                        byte alpha = (byte)Mathf.RoundToInt(255f * covered / (samples * samples));
                        pixels[y * size + x] = new Color32(gold.r, gold.g, gold.b, alpha);
                    }
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();

            string directory = Path.GetDirectoryName(GearSpritePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllBytes(GearSpritePath, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);

            AssetDatabase.ImportAsset(GearSpritePath, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(GearSpritePath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.spritePixelsPerUnit = 100f;
                importer.SaveAndReimport();
            }

            sprite = AssetDatabase.LoadAssetAtPath<Sprite>(GearSpritePath);
            if (sprite == null)
            {
                throw new IOException($"Failed to import gear sprite at {GearSpritePath}.");
            }

            return sprite;
        }

        private static bool IsGearSolid(float radius, float angle)
        {
            const float holeRadius = 17f;
            const float bodyRadius = 45f;
            const float tipRadius = 62f;
            const int teeth = 8;

            if (radius < holeRadius || radius > tipRadius)
            {
                return false;
            }

            float sector = Mathf.PI * 2f / teeth;
            float local = Mathf.Repeat(angle, sector) / sector;
            bool inTooth = local > 0.28f && local < 0.72f;
            return radius <= (inTooth ? tipRadius : bodyRadius);
        }

        private static SettingsPanel BuildOverlay(
            RectTransform uiRoot,
            TMP_FontAsset font,
            out Button closeButton)
        {
            GameObject overlayObject = new GameObject(
                OverlayName,
                typeof(RectTransform),
                typeof(Image),
                typeof(CanvasGroup));
            overlayObject.transform.SetParent(uiRoot, false);
            overlayObject.transform.SetAsLastSibling();

            // The idle reward stays the topmost overlay; it is modal on launch, so settings
            // cannot open behind it anyway.
            Transform idleOverlay = uiRoot.Find("IdleRewardOverlay");
            if (idleOverlay != null)
            {
                overlayObject.transform.SetSiblingIndex(idleOverlay.GetSiblingIndex());
            }

            RectTransform overlayRect = overlayObject.GetComponent<RectTransform>();
            overlayRect.anchorMin = Vector2.zero;
            overlayRect.anchorMax = Vector2.one;
            overlayRect.offsetMin = Vector2.zero;
            overlayRect.offsetMax = Vector2.zero;

            Image overlayImage = overlayObject.GetComponent<Image>();
            overlayImage.color = OverlayColor;
            overlayImage.raycastTarget = true;

            GameObject panelObject = new GameObject(
                "Panel",
                typeof(RectTransform),
                typeof(Image));
            panelObject.transform.SetParent(overlayObject.transform, false);
            RectTransform panelRect = panelObject.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.pivot = new Vector2(0.5f, 0.5f);
            panelRect.anchoredPosition = Vector2.zero;
            panelRect.sizeDelta = new Vector2(880f, 1120f);
            panelObject.GetComponent<Image>().color = BorderColor;

            GameObject bodyObject = new GameObject(
                "Body",
                typeof(RectTransform),
                typeof(Image));
            bodyObject.transform.SetParent(panelObject.transform, false);
            RectTransform bodyRect = bodyObject.GetComponent<RectTransform>();
            bodyRect.anchorMin = Vector2.zero;
            bodyRect.anchorMax = Vector2.one;
            bodyRect.offsetMin = new Vector2(3f, 3f);
            bodyRect.offsetMax = new Vector2(-3f, -3f);
            bodyObject.GetComponent<Image>().color = PanelColor;

            CreateText(
                bodyObject.transform,
                "Title",
                font,
                "SETTINGS",
                66f,
                GoldColor,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -42f),
                new Vector2(640f, 84f));

            CreateText(
                bodyObject.transform,
                "Subtitle",
                font,
                "AUDIO",
                26f,
                MutedColor,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -124f),
                new Vector2(640f, 36f));

            closeButton = CreateCloseButton(bodyObject.transform, font);

            Slider masterSlider = BuildSliderRow(
                bodyObject.transform, font, "Master", "MasterValue", -180f, out TMP_Text masterValue);
            Slider musicSlider = BuildSliderRow(
                bodyObject.transform, font, "Music", "MusicValue", -340f, out TMP_Text musicValue);
            Slider sfxSlider = BuildSliderRow(
                bodyObject.transform, font, "SFX", "SfxValue", -500f, out TMP_Text sfxValue);
            Slider voiceSlider = BuildSliderRow(
                bodyObject.transform, font, "Voice Over", "VoiceValue", -660f, out TMP_Text voiceValue);

            Button quitGameButton = CreateButton(
                bodyObject.transform,
                "QuitGameButton",
                font,
                "Quit Game",
                34f,
                QuitButtonColor,
                TextColor,
                new Vector2(1f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 0f),
                new Vector2(-44f, 42f),
                new Vector2(320f, 88f));

            RectTransform confirmRect = BuildQuitConfirm(overlayObject.transform, font, out Button cancelButton, out Button confirmButton);

            SettingsPanel panel = overlayObject.AddComponent<SettingsPanel>();

            SerializedObject serialized = new SerializedObject(panel);
            serialized.FindProperty("_canvasGroup").objectReferenceValue = overlayObject.GetComponent<CanvasGroup>();
            serialized.FindProperty("_panelRect").objectReferenceValue = panelRect;
            serialized.FindProperty("_settingsContent").objectReferenceValue = bodyObject;
            serialized.FindProperty("_quitConfirm").objectReferenceValue = confirmRect != null
                ? confirmRect.gameObject
                : null;
            serialized.FindProperty("_closeButton").objectReferenceValue = closeButton;
            serialized.FindProperty("_quitGameButton").objectReferenceValue = quitGameButton;
            serialized.FindProperty("_cancelQuitButton").objectReferenceValue = cancelButton;
            serialized.FindProperty("_confirmQuitButton").objectReferenceValue = confirmButton;
            serialized.FindProperty("_masterSlider").objectReferenceValue = masterSlider;
            serialized.FindProperty("_musicSlider").objectReferenceValue = musicSlider;
            serialized.FindProperty("_sfxSlider").objectReferenceValue = sfxSlider;
            serialized.FindProperty("_voiceSlider").objectReferenceValue = voiceSlider;
            serialized.FindProperty("_masterValue").objectReferenceValue = masterValue;
            serialized.FindProperty("_musicValue").objectReferenceValue = musicValue;
            serialized.FindProperty("_sfxValue").objectReferenceValue = sfxValue;
            serialized.FindProperty("_voiceValue").objectReferenceValue = voiceValue;
            serialized.FindProperty("_saveSystem").objectReferenceValue =
                UnityEngine.Object.FindFirstObjectByType<SaveSystem>(FindObjectsInactive.Include);
            serialized.FindProperty("_economyManager").objectReferenceValue =
                UnityEngine.Object.FindFirstObjectByType<ClockEconomyManager>(FindObjectsInactive.Include);
            serialized.FindProperty("_upgradeManager").objectReferenceValue =
                UnityEngine.Object.FindFirstObjectByType<UpgradeManager>(FindObjectsInactive.Include);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            return panel;
        }

        private static void WirePanel(SettingsPanel panel, Button openButton, Button closeButton)
        {
            SerializedObject serialized = new SerializedObject(panel);
            serialized.FindProperty("_openButton").objectReferenceValue = openButton;
            serialized.FindProperty("_closeButton").objectReferenceValue = closeButton;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Slider BuildSliderRow(
            Transform parent,
            TMP_FontAsset font,
            string label,
            string valueName,
            float topOffset,
            out TMP_Text valueText)
        {
            string key = label == "SFX" ? "Sfx" : label.Replace(" ", string.Empty);
            GameObject rowObject = new GameObject(
                $"{key}Row",
                typeof(RectTransform));
            rowObject.transform.SetParent(parent, false);
            RectTransform rowRect = rowObject.GetComponent<RectTransform>();
            rowRect.anchorMin = new Vector2(0f, 1f);
            rowRect.anchorMax = new Vector2(1f, 1f);
            rowRect.pivot = new Vector2(0.5f, 1f);
            rowRect.anchoredPosition = new Vector2(0f, topOffset);
            rowRect.sizeDelta = new Vector2(-96f, 150f);

            CreateText(
                rowObject.transform,
                "Label",
                font,
                label,
                34f,
                TextColor,
                TextAlignmentOptions.Left,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                Vector2.zero,
                new Vector2(420f, 46f));

            valueText = CreateText(
                rowObject.transform,
                valueName,
                font,
                "100%",
                32f,
                GoldColor,
                TextAlignmentOptions.Right,
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                Vector2.zero,
                new Vector2(180f, 46f));

            return BuildSlider(rowObject.transform, $"{key}Slider", -70f);
        }

        private static Slider BuildSlider(Transform parent, string name, float topOffset)
        {
            GameObject sliderObject = new GameObject(
                name,
                typeof(RectTransform),
                typeof(Slider));
            sliderObject.transform.SetParent(parent, false);
            RectTransform sliderRect = sliderObject.GetComponent<RectTransform>();
            sliderRect.anchorMin = new Vector2(0f, 1f);
            sliderRect.anchorMax = new Vector2(1f, 1f);
            sliderRect.pivot = new Vector2(0.5f, 1f);
            sliderRect.anchoredPosition = new Vector2(0f, topOffset);
            sliderRect.sizeDelta = new Vector2(0f, 34f);

            GameObject backgroundObject = new GameObject(
                "Background",
                typeof(RectTransform),
                typeof(Image));
            backgroundObject.transform.SetParent(sliderObject.transform, false);
            RectTransform backgroundRect = backgroundObject.GetComponent<RectTransform>();
            backgroundRect.anchorMin = Vector2.zero;
            backgroundRect.anchorMax = Vector2.one;
            backgroundRect.offsetMin = Vector2.zero;
            backgroundRect.offsetMax = Vector2.zero;
            backgroundObject.GetComponent<Image>().color = CardColor;

            GameObject fillAreaObject = new GameObject(
                "FillArea",
                typeof(RectTransform));
            fillAreaObject.transform.SetParent(sliderObject.transform, false);
            RectTransform fillAreaRect = fillAreaObject.GetComponent<RectTransform>();
            fillAreaRect.anchorMin = Vector2.zero;
            fillAreaRect.anchorMax = Vector2.one;
            fillAreaRect.offsetMin = new Vector2(2f, 2f);
            fillAreaRect.offsetMax = new Vector2(-2f, -2f);

            GameObject fillObject = new GameObject(
                "Fill",
                typeof(RectTransform),
                typeof(Image));
            fillObject.transform.SetParent(fillAreaObject.transform, false);
            RectTransform fillRect = fillObject.GetComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = new Vector2(0f, 1f);
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
            Image fillImage = fillObject.GetComponent<Image>();
            fillImage.color = GoldColor;

            GameObject handleAreaObject = new GameObject(
                "HandleSlideArea",
                typeof(RectTransform));
            handleAreaObject.transform.SetParent(sliderObject.transform, false);
            RectTransform handleAreaRect = handleAreaObject.GetComponent<RectTransform>();
            handleAreaRect.anchorMin = Vector2.zero;
            handleAreaRect.anchorMax = Vector2.one;
            handleAreaRect.offsetMin = new Vector2(14f, 0f);
            handleAreaRect.offsetMax = new Vector2(-14f, 0f);

            GameObject handleObject = new GameObject(
                "Handle",
                typeof(RectTransform),
                typeof(Image));
            handleObject.transform.SetParent(handleAreaObject.transform, false);
            RectTransform handleRect = handleObject.GetComponent<RectTransform>();
            handleRect.anchorMin = new Vector2(0f, 0f);
            handleRect.anchorMax = new Vector2(0f, 1f);
            handleRect.pivot = new Vector2(0.5f, 0.5f);
            handleRect.anchoredPosition = Vector2.zero;
            handleRect.sizeDelta = new Vector2(28f, 20f);
            Image handleImage = handleObject.GetComponent<Image>();
            handleImage.color = TextColor;

            Slider slider = sliderObject.GetComponent<Slider>();
            slider.fillRect = fillRect;
            slider.handleRect = handleRect;
            slider.targetGraphic = handleImage;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 1f;
            return slider;
        }

        private static Button CreateCloseButton(Transform parent, TMP_FontAsset font)
        {
            GameObject buttonObject = new GameObject(
                "CloseButton",
                typeof(RectTransform),
                typeof(Image),
                typeof(Button));
            buttonObject.transform.SetParent(parent, false);

            RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
            buttonRect.anchorMin = new Vector2(1f, 1f);
            buttonRect.anchorMax = new Vector2(1f, 1f);
            buttonRect.pivot = new Vector2(1f, 1f);
            buttonRect.anchoredPosition = new Vector2(-28f, -28f);
            buttonRect.sizeDelta = new Vector2(84f, 84f);

            Image buttonImage = buttonObject.GetComponent<Image>();
            buttonImage.color = CloseColor;

            Button button = buttonObject.GetComponent<Button>();
            button.targetGraphic = buttonImage;

            CreateText(
                buttonObject.transform,
                "X",
                font,
                "X",
                44f,
                TextColor,
                TextAlignmentOptions.Center,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero);

            return button;
        }

        private static RectTransform BuildQuitConfirm(
            Transform parent,
            TMP_FontAsset font,
            out Button cancelButton,
            out Button confirmButton)
        {
            GameObject confirmObject = new GameObject(
                "QuitConfirm",
                typeof(RectTransform),
                typeof(Image));
            confirmObject.transform.SetParent(parent, false);
            RectTransform confirmRect = confirmObject.GetComponent<RectTransform>();
            confirmRect.anchorMin = new Vector2(0.5f, 0.5f);
            confirmRect.anchorMax = new Vector2(0.5f, 0.5f);
            confirmRect.pivot = new Vector2(0.5f, 0.5f);
            confirmRect.anchoredPosition = Vector2.zero;
            confirmRect.sizeDelta = new Vector2(720f, 460f);
            confirmObject.GetComponent<Image>().color = SheetColor;

            CreateText(
                confirmObject.transform,
                "Title",
                font,
                "Quit Game?",
                52f,
                GoldColor,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -48f),
                new Vector2(620f, 70f));

            CreateText(
                confirmObject.transform,
                "Body",
                font,
                "Your progress is saved before the game closes.",
                26f,
                MutedColor,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -132f),
                new Vector2(620f, 70f));

            cancelButton = CreateButton(
                confirmObject.transform,
                "CancelButton",
                font,
                "Cancel",
                32f,
                BlueColor,
                TextColor,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(-124f, 52f),
                new Vector2(224f, 82f));

            confirmButton = CreateButton(
                confirmObject.transform,
                "ConfirmButton",
                font,
                "Quit",
                32f,
                RedColor,
                DarkTextColor,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(124f, 52f),
                new Vector2(224f, 82f));

            confirmObject.SetActive(false);
            return confirmRect;
        }

        private static Button CreateButton(
            Transform parent,
            string name,
            TMP_FontAsset font,
            string label,
            float fontSize,
            Color background,
            Color textColor,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta)
        {
            GameObject buttonObject = new GameObject(
                name,
                typeof(RectTransform),
                typeof(Image),
                typeof(Button));
            buttonObject.transform.SetParent(parent, false);

            RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
            buttonRect.anchorMin = anchorMin;
            buttonRect.anchorMax = anchorMax;
            buttonRect.pivot = pivot;
            buttonRect.anchoredPosition = anchoredPosition;
            buttonRect.sizeDelta = sizeDelta;

            Image buttonImage = buttonObject.GetComponent<Image>();
            buttonImage.color = background;

            Button button = buttonObject.GetComponent<Button>();
            button.targetGraphic = buttonImage;

            CreateText(
                buttonObject.transform,
                "Label",
                font,
                label,
                fontSize,
                textColor,
                TextAlignmentOptions.Center,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero);

            return button;
        }

        private static TMP_Text CreateText(
            Transform parent,
            string name,
            TMP_FontAsset font,
            string value,
            float fontSize,
            Color color,
            TextAlignmentOptions alignment,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta)
        {
            GameObject textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            textObject.transform.SetParent(parent, false);

            RectTransform rect = textObject.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = sizeDelta;

            TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
            text.font = font;
            text.text = value;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = alignment;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            return text;
        }
    }
}
