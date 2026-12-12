using System;
using System.IO;
using EasyTextEffects;
using EasyTextEffects.Effects;
using StudioClock.Core;
using StudioClock.Dialogue;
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
    /// Builds the dialogue reward overlay and authors the calendar unlock on the first
    /// post-intro dialogue. Re-running replaces only the generated overlay.
    /// </summary>
    public static class DialogueRewardSetup
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainScene.unity";
        private const string FontPath = "Assets/_Project/Font/W95F SDF.asset";
        private const string FirstRewardDialoguePath =
            "Assets/_Project/ScriptableObjects/Dialogue/SO_Dialogue_01_FirstHundred.asset";
        private const string CashIconPath = "Assets/_Project/Art/Sprites/Cash.png";
        private const string CalendarIconPath = "Assets/_Project/Art/Sprites/Calendar.png";
        private const string FallbackIconPath = "Assets/_Project/Art/Sprites/Clock.png";
        private const string WaveEffectPath = "Assets/Samples/Easy Text Effects/Effects/Move_Wave.asset";
        private const string RainbowEffectPath = "Assets/_Project/Effects/Color_Rainbow.asset";
        private const string OverlayName = "DialogueRewardOverlay";

        private static readonly Color TextColor = new Color32(242, 244, 248, 255);
        private static readonly Color MutedColor = new Color32(150, 160, 180, 255);
        private static readonly Color GoldColor = new Color32(255, 200, 92, 255);
        private static readonly Color ButtonTextColor = new Color32(18, 23, 34, 255);
        private static readonly Color OverlayColor = new Color32(8, 11, 18, 236);
        private static readonly Color PanelColor = new Color32(20, 26, 40, 255);
        private static readonly Color BorderColor = new Color32(255, 200, 92, 115);

        [MenuItem("StudioClock/Build Dialogue Reward UI")]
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

                Sprite cashIcon = LoadSprite(CashIconPath);
                Sprite calendarIcon = LoadSprite(CalendarIconPath);
                Sprite fallbackIcon = LoadSprite(FallbackIconPath);
                TextEffectInstance wave = LoadEffect(WaveEffectPath);
                TextEffectInstance rainbow = LoadEffect(RainbowEffectPath);

                Scene scene = EditorSceneManager.GetActiveScene();
                if (scene.path != ScenePath)
                {
                    scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                }

                GameObject uiRootObject = GameObject.Find("UIRoot");
                if (uiRootObject == null)
                {
                    throw new IOException("UIRoot missing - run the stage 3 builder first.");
                }

                RectTransform uiRoot = (RectTransform)uiRootObject.transform;
                Transform existing = uiRoot.Find(OverlayName);
                if (existing != null)
                {
                    UnityEngine.Object.DestroyImmediate(existing.gameObject);
                }

                BuildOverlay(
                    uiRoot,
                    font,
                    cashIcon,
                    calendarIcon,
                    fallbackIcon,
                    wave,
                    rainbow);

                AuthorCalendarReward(calendarIcon);
                WireFeatureConsumers();

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.SaveAssets();

                Debug.Log("[DialogueReward] Reward overlay built and calendar unlock authored.");
            }
            catch (Exception exception)
            {
                Debug.LogError($"[DialogueReward] Setup failed: {exception}");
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

        private static void BuildOverlay(
            RectTransform uiRoot,
            TMP_FontAsset font,
            Sprite cashIcon,
            Sprite calendarIcon,
            Sprite fallbackIcon,
            TextEffectInstance wave,
            TextEffectInstance rainbow)
        {
            GameObject overlayObject = new GameObject(
                OverlayName,
                typeof(RectTransform),
                typeof(Image),
                typeof(CanvasGroup),
                typeof(DialogueRewardPanel));
            overlayObject.transform.SetParent(uiRoot, false);
            overlayObject.transform.SetAsLastSibling();

            RectTransform overlayRect = overlayObject.GetComponent<RectTransform>();
            overlayRect.anchorMin = Vector2.zero;
            overlayRect.anchorMax = Vector2.one;
            overlayRect.offsetMin = Vector2.zero;
            overlayRect.offsetMax = Vector2.zero;

            Image overlayImage = overlayObject.GetComponent<Image>();
            overlayImage.color = OverlayColor;
            overlayImage.raycastTarget = true;

            CanvasGroup canvasGroup = overlayObject.GetComponent<CanvasGroup>();
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;

            // Sits before the panel so icon bursts start behind it.
            GameObject confettiObject = new GameObject("ConfettiRoot", typeof(RectTransform));
            confettiObject.transform.SetParent(overlayObject.transform, false);
            RectTransform confettiRoot = confettiObject.GetComponent<RectTransform>();
            confettiRoot.anchorMin = Vector2.zero;
            confettiRoot.anchorMax = Vector2.one;
            confettiRoot.offsetMin = Vector2.zero;
            confettiRoot.offsetMax = Vector2.zero;

            GameObject panelObject = new GameObject(
                "Panel",
                typeof(RectTransform),
                typeof(Image),
                typeof(Outline));
            panelObject.transform.SetParent(overlayObject.transform, false);

            RectTransform panelRect = panelObject.GetComponent<RectTransform>();
            ConfigureRect(
                panelRect,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, -20f),
                new Vector2(920f, 820f));

            Image panelImage = panelObject.GetComponent<Image>();
            panelImage.color = PanelColor;

            Outline panelOutline = panelObject.GetComponent<Outline>();
            panelOutline.effectColor = BorderColor;
            panelOutline.effectDistance = new Vector2(3f, -3f);

            GameObject accentObject = new GameObject("TopAccent", typeof(RectTransform), typeof(Image));
            accentObject.transform.SetParent(panelObject.transform, false);
            RectTransform accentRect = accentObject.GetComponent<RectTransform>();
            accentRect.anchorMin = new Vector2(0f, 1f);
            accentRect.anchorMax = new Vector2(1f, 1f);
            accentRect.pivot = new Vector2(0.5f, 1f);
            accentRect.anchoredPosition = Vector2.zero;
            accentRect.sizeDelta = new Vector2(0f, 6f);
            Image accentImage = accentObject.GetComponent<Image>();
            accentImage.color = GoldColor;
            accentImage.raycastTarget = false;

            GameObject titleObject = new GameObject(
                "TitleText",
                typeof(RectTransform),
                typeof(TextMeshProUGUI),
                typeof(TextEffect));
            titleObject.transform.SetParent(panelObject.transform, false);
            ConfigureRect(
                titleObject.GetComponent<RectTransform>(),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -52f),
                new Vector2(840f, 100f));

            TextMeshProUGUI titleText = titleObject.GetComponent<TextMeshProUGUI>();
            titleText.font = font;
            titleText.fontSize = 60f;
            titleText.fontStyle = FontStyles.Bold;
            titleText.color = GoldColor;
            titleText.alignment = TextAlignmentOptions.Center;
            titleText.text = "REWARD";
            titleText.raycastTarget = false;

            TextEffect titleEffect = titleObject.GetComponent<TextEffect>();
            ConfigureTitleEffects(titleEffect, titleText, wave, rainbow);

            TMP_Text subtitle = CreateText(
                panelObject.transform,
                "Subtitle",
                font,
                "DIALOGUE COMPLETE",
                24f,
                MutedColor,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -152f),
                new Vector2(820f, 36f));
            subtitle.characterSpacing = 6f;

            GameObject listObject = new GameObject("RewardList", typeof(RectTransform));
            listObject.transform.SetParent(panelObject.transform, false);
            RectTransform listContent = listObject.GetComponent<RectTransform>();
            ConfigureRect(
                listContent,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -206f),
                new Vector2(860f, 420f));

            Button continueButton = BuildContinueButton(panelObject.transform, font);

            DialogueRewardPanel panel = overlayObject.GetComponent<DialogueRewardPanel>();
            SerializedObject panelSerialized = new SerializedObject(panel);
            panelSerialized.FindProperty("_font").objectReferenceValue = font;
            panelSerialized.FindProperty("_canvasGroup").objectReferenceValue = canvasGroup;
            panelSerialized.FindProperty("_panelRect").objectReferenceValue = panelRect;
            panelSerialized.FindProperty("_titleEffect").objectReferenceValue = titleEffect;
            panelSerialized.FindProperty("_listContent").objectReferenceValue = listContent;
            panelSerialized.FindProperty("_continueButton").objectReferenceValue = continueButton;
            panelSerialized.FindProperty("_confettiRoot").objectReferenceValue = confettiRoot;
            panelSerialized.FindProperty("_fallbackIcon").objectReferenceValue = fallbackIcon;
            panelSerialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(panel);

            DialogueRewardService service = overlayObject.AddComponent<DialogueRewardService>();
            DialogueDirector director = UnityEngine.Object.FindFirstObjectByType<DialogueDirector>(
                FindObjectsInactive.Include);
            ClockEconomyManager economy = UnityEngine.Object.FindFirstObjectByType<ClockEconomyManager>(
                FindObjectsInactive.Include);
            UpgradeManager upgrades = UnityEngine.Object.FindFirstObjectByType<UpgradeManager>(
                FindObjectsInactive.Include);
            SaveSystem saveSystem = UnityEngine.Object.FindFirstObjectByType<SaveSystem>(
                FindObjectsInactive.Include);

            if (director == null || economy == null || upgrades == null || saveSystem == null)
            {
                throw new IOException("Dialogue, economy, upgrade or save manager missing from MainScene.");
            }

            SerializedObject serviceSerialized = new SerializedObject(service);
            serviceSerialized.FindProperty("_dialogueDirector").objectReferenceValue = director;
            serviceSerialized.FindProperty("_economyManager").objectReferenceValue = economy;
            serviceSerialized.FindProperty("_upgradeManager").objectReferenceValue = upgrades;
            serviceSerialized.FindProperty("_saveSystem").objectReferenceValue = saveSystem;
            serviceSerialized.FindProperty("_rewardPanel").objectReferenceValue = panel;
            serviceSerialized.FindProperty("_cashIcon").objectReferenceValue = cashIcon;
            serviceSerialized.FindProperty("_calendarIcon").objectReferenceValue = calendarIcon;
            serviceSerialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(service);
        }

        private static Button BuildContinueButton(Transform parent, TMP_FontAsset font)
        {
            GameObject buttonObject = new GameObject(
                "ContinueButton",
                typeof(RectTransform),
                typeof(Image),
                typeof(Button));
            buttonObject.transform.SetParent(parent, false);

            RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
            ConfigureRect(
                buttonRect,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 68f),
                new Vector2(460f, 112f));

            Image buttonImage = buttonObject.GetComponent<Image>();
            buttonImage.color = GoldColor;

            Button button = buttonObject.GetComponent<Button>();
            button.targetGraphic = buttonImage;

            TMP_Text label = CreateText(
                buttonObject.transform,
                "Label",
                font,
                "CONTINUE",
                40f,
                ButtonTextColor,
                TextAlignmentOptions.Center,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero);
            label.fontStyle = FontStyles.Bold;
            label.characterSpacing = 4f;

            return button;
        }

        private static void WireFeatureConsumers()
        {
            SaveSystem saveSystem = UnityEngine.Object.FindFirstObjectByType<SaveSystem>(
                FindObjectsInactive.Include);
            if (saveSystem == null)
            {
                throw new IOException("SaveSystem missing from MainScene.");
            }

            CalendarOverlayController calendar =
                UnityEngine.Object.FindFirstObjectByType<CalendarOverlayController>(
                    FindObjectsInactive.Include);
            if (calendar != null)
            {
                SerializedObject serialized = new SerializedObject(calendar);
                serialized.FindProperty("_saveSystem").objectReferenceValue = saveSystem;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(calendar);
            }

            StudioClock.Calendar.CalendarScheduler scheduler =
                UnityEngine.Object.FindFirstObjectByType<StudioClock.Calendar.CalendarScheduler>(
                    FindObjectsInactive.Include);
            if (scheduler != null)
            {
                SerializedObject serialized = new SerializedObject(scheduler);
                serialized.FindProperty("_saveSystem").objectReferenceValue = saveSystem;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(scheduler);
            }

            UpgradeManager upgradeManager = UnityEngine.Object.FindFirstObjectByType<UpgradeManager>(
                FindObjectsInactive.Include);
            if (upgradeManager != null)
            {
                SerializedObject serialized = new SerializedObject(upgradeManager);
                SerializedProperty property = serialized.FindProperty("_saveSystem");
                if (property != null && property.objectReferenceValue == null)
                {
                    property.objectReferenceValue = saveSystem;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(upgradeManager);
                }
            }
        }

        private static void AuthorCalendarReward(Sprite calendarIcon)
        {
            DialogueSequenceSO dialogue =
                AssetDatabase.LoadAssetAtPath<DialogueSequenceSO>(FirstRewardDialoguePath);
            if (dialogue == null)
            {
                throw new IOException($"Dialogue asset missing at {FirstRewardDialoguePath}.");
            }

            SerializedObject serialized = new SerializedObject(dialogue);
            SerializedProperty rewards = serialized.FindProperty("_rewards");
            if (rewards.arraySize == 0)
            {
                rewards.arraySize = 1;
                SerializedProperty entry = rewards.GetArrayElementAtIndex(0);
                entry.FindPropertyRelative("_type").enumValueIndex =
                    (int)DialogueRewardType.UnlockFeature;
                entry.FindPropertyRelative("_feature").enumValueIndex =
                    (int)FeatureUnlock.EventsCalendar;
                entry.FindPropertyRelative("_iconOverride").objectReferenceValue = calendarIcon;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(dialogue);
        }

        private static void ConfigureTitleEffects(
            TextEffect textEffect,
            TMP_Text titleText,
            TextEffectInstance wave,
            TextEffectInstance rainbow)
        {
            SerializedObject serialized = new SerializedObject(textEffect);
            serialized.FindProperty("text").objectReferenceValue = titleText;
            serialized.FindProperty("usePreset").boolValue = false;
            serialized.FindProperty("updatesPerSecond").intValue = 60;

            SerializedProperty entries = serialized.FindProperty("globalEffects");
            entries.arraySize = 2;
            SetGlobalEffect(entries.GetArrayElementAtIndex(0), wave);
            SetGlobalEffect(entries.GetArrayElementAtIndex(1), rainbow);

            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(textEffect);
        }

        private static void SetGlobalEffect(SerializedProperty entry, TextEffectInstance effect)
        {
            entry.FindPropertyRelative("triggerWhen").enumValueIndex = 0;
            entry.FindPropertyRelative("effect").objectReferenceValue = effect;
            entry.FindPropertyRelative("overrideTagEffects").boolValue = false;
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
            ConfigureRect(rect, anchorMin, anchorMax, pivot, anchoredPosition, sizeDelta);

            TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
            text.font = font;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = alignment;
            text.text = value;
            text.raycastTarget = false;
            return text;
        }

        private static void ConfigureRect(
            RectTransform rect,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = sizeDelta;
        }

        private static Sprite LoadSprite(string path)
        {
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
            {
                throw new IOException($"Sprite missing at {path}.");
            }

            return sprite;
        }

        private static TextEffectInstance LoadEffect(string path)
        {
            TextEffectInstance effect = AssetDatabase.LoadAssetAtPath<TextEffectInstance>(path);
            if (effect == null)
            {
                throw new IOException($"Text effect missing at {path}.");
            }

            return effect;
        }
    }
}
