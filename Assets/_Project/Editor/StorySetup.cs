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
    /// Builds the debt tracker under Hud and the Story Completed overlay under UIRoot, then
    /// authors the explicit-only outro sequence. Safe to re-run; hand-edited dialogue lines stay.
    /// </summary>
    public static class StorySetup
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainScene.unity";
        private const string FontPath = "Assets/_Project/Font/W95F SDF.asset";
        private const string OutroPath = "Assets/_Project/ScriptableObjects/Dialogue/SO_Dialogue_05_DebtPaid.asset";
        private const string WaveEffectPath = "Assets/Samples/Easy Text Effects/Effects/Move_Wave.asset";
        private const string RainbowEffectPath = "Assets/_Project/Effects/Color_Rainbow.asset";
        private const string OverlayName = "StoryCompletionOverlay";
        private const string TrackerName = "DebtTracker";

        private const string OutroId = "debt_paid";

        private static readonly Color TextColor = new Color32(242, 244, 248, 255);
        private static readonly Color MutedColor = new Color32(150, 160, 180, 255);
        private static readonly Color GoldColor = new Color32(255, 200, 92, 255);
        private static readonly Color DarkTextColor = new Color32(18, 23, 34, 255);
        private static readonly Color PanelColor = new Color32(20, 26, 40, 255);
        private static readonly Color OverlayColor = new Color32(8, 11, 18, 236);
        private static readonly Color BorderColor = new Color32(255, 200, 92, 115);

        private static readonly (string Speaker, string Text)[] OutroLines =
        {
            ("Boss", "You did it. The whole $20M."),
            ("Boss", "I checked the ledger twice. Every last cent is back."),
            ("You", "So the debt is gone?"),
            ("Boss", "Gone. And so is my excuse to keep you chained to that clock."),
            ("You", "Then... what happens now?"),
            ("Boss", "Now you work because you want to. The workshop is yours. The clock too."),
            ("You", "I think I can live with that."),
            ("Boss", "Good. There is no finish line now. Just how far you can take it.")
        };

        [MenuItem("StudioClock/Build Story Debt UI")]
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

                TextEffectInstance wave = LoadEffect(WaveEffectPath);
                TextEffectInstance rainbow = LoadEffect(RainbowEffectPath);
                DialogueSequenceSO outro = EnsureOutroSequence();

                Scene scene = EditorSceneManager.GetActiveScene();
                if (scene.path != ScenePath)
                {
                    scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                }

                // Opening a scene can invalidate asset instances loaded before it.
                outro = AssetDatabase.LoadAssetAtPath<DialogueSequenceSO>(OutroPath);
                if (outro == null)
                {
                    throw new IOException($"Outro asset missing at {OutroPath}.");
                }

                GameObject hudObject = GameObject.Find("Hud");
                GameObject uiRootObject = GameObject.Find("UIRoot");
                if (hudObject == null || uiRootObject == null)
                {
                    throw new IOException("Hud/UIRoot missing - run the stage 3 builder first.");
                }

                ClockEconomyManager economyManager =
                    UnityEngine.Object.FindFirstObjectByType<ClockEconomyManager>(FindObjectsInactive.Include);
                SaveSystem saveSystem =
                    UnityEngine.Object.FindFirstObjectByType<SaveSystem>(FindObjectsInactive.Include);
                UpgradeManager upgradeManager =
                    UnityEngine.Object.FindFirstObjectByType<UpgradeManager>(FindObjectsInactive.Include);
                DialogueDirector dialogueDirector =
                    UnityEngine.Object.FindFirstObjectByType<DialogueDirector>(FindObjectsInactive.Include);

                if (economyManager == null || saveSystem == null ||
                    upgradeManager == null || dialogueDirector == null)
                {
                    throw new IOException("Economy, save, upgrade or dialogue director missing from MainScene.");
                }

                RectTransform hud = (RectTransform)hudObject.transform;
                RectTransform uiRoot = (RectTransform)uiRootObject.transform;

                StoryCompletionPanel panel = BuildCompletionPanel(
                    uiRoot,
                    font,
                    wave,
                    rainbow,
                    saveSystem,
                    economyManager,
                    upgradeManager);

                StoryDebtTracker tracker = BuildDebtTracker(
                    hud,
                    font,
                    economyManager,
                    saveSystem,
                    dialogueDirector,
                    outro,
                    panel);

                WireTracker(tracker, outro, panel);

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.SaveAssets();

                Debug.Log($"[Story] Debt tracker, completion panel and '{outro.DialogueId}' outro built.");
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Story] Setup failed: {exception}");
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

        private static DialogueSequenceSO EnsureOutroSequence()
        {
            DialogueSequenceSO sequence = AssetDatabase.LoadAssetAtPath<DialogueSequenceSO>(OutroPath);
            bool created = false;

            if (sequence == null)
            {
                sequence = ScriptableObject.CreateInstance<DialogueSequenceSO>();
                AssetDatabase.CreateAsset(sequence, OutroPath);
                created = true;
            }

            SerializedObject serialized = new SerializedObject(sequence);
            serialized.FindProperty("_dialogueId").stringValue = OutroId;
            serialized.FindProperty("_triggerCash").doubleValue = 0.0;
            serialized.FindProperty("_playsOnlyWhenTriggered").boolValue = true;

            SerializedProperty lineArray = serialized.FindProperty("_lines");
            if (created || lineArray.arraySize == 0)
            {
                lineArray.arraySize = OutroLines.Length;
                for (int index = 0; index < OutroLines.Length; index++)
                {
                    SerializedProperty line = lineArray.GetArrayElementAtIndex(index);
                    line.FindPropertyRelative("_speaker").stringValue = OutroLines[index].Speaker;
                    line.FindPropertyRelative("_text").stringValue = OutroLines[index].Text;
                }
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(sequence);
            AssetDatabase.SaveAssets();

            return sequence;
        }

        private static StoryDebtTracker BuildDebtTracker(
            RectTransform hud,
            TMP_FontAsset font,
            ClockEconomyManager economyManager,
            SaveSystem saveSystem,
            DialogueDirector dialogueDirector,
            DialogueSequenceSO outro,
            StoryCompletionPanel panel)
        {
            Transform existing = hud.Find(TrackerName);
            if (existing != null)
            {
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
            }

            GameObject root = new GameObject(
                TrackerName,
                typeof(RectTransform),
                typeof(StoryDebtTracker));
            root.transform.SetParent(hud, false);
            root.transform.SetAsLastSibling();

            RectTransform rootRect = root.GetComponent<RectTransform>();
            rootRect.anchorMin = new Vector2(0f, 0.5f);
            rootRect.anchorMax = new Vector2(0f, 0.5f);
            rootRect.pivot = new Vector2(0f, 0.5f);
            // Vertical gauge beside the clock: 700 tall matches the clock art plus the cash text.
            rootRect.anchoredPosition = new Vector2(20f, 190f);
            rootRect.sizeDelta = new Vector2(170f, 700f);

            GameObject content = new GameObject("Content", typeof(RectTransform));
            content.transform.SetParent(root.transform, false);
            RectTransform contentRect = content.GetComponent<RectTransform>();
            contentRect.anchorMin = Vector2.zero;
            contentRect.anchorMax = Vector2.one;
            contentRect.offsetMin = Vector2.zero;
            contentRect.offsetMax = Vector2.zero;

            GameObject barObject = new GameObject(
                "Bar",
                typeof(RectTransform),
                typeof(Image),
                typeof(Outline));
            barObject.transform.SetParent(content.transform, false);
            ConfigureRect(
                barObject.GetComponent<RectTransform>(),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(34f, 0f));

            Image barImage = barObject.GetComponent<Image>();
            barImage.color = PanelColor;
            barImage.raycastTarget = false;

            Outline barOutline = barObject.GetComponent<Outline>();
            barOutline.effectColor = BorderColor;
            barOutline.effectDistance = new Vector2(2f, -2f);

            GameObject fillObject = new GameObject(
                "Fill",
                typeof(RectTransform),
                typeof(Image));
            fillObject.transform.SetParent(barObject.transform, false);
            RectTransform fillRect = fillObject.GetComponent<RectTransform>();
            fillRect.anchorMin = new Vector2(0f, 0f);
            fillRect.anchorMax = new Vector2(1f, 0f);
            fillRect.pivot = new Vector2(0.5f, 0f);
            fillRect.anchoredPosition = Vector2.zero;
            fillRect.sizeDelta = Vector2.zero;

            Image fillImage = fillObject.GetComponent<Image>();
            fillImage.color = GoldColor;
            fillImage.raycastTarget = false;

            TMP_Text targetText = CreateText(
                content.transform,
                "TargetText",
                font,
                $"${NumberFormatter.FormatCompact(StoryDebtTracker.DebtTarget)}",
                30f,
                GoldColor,
                TextAlignmentOptions.Center,
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -8f),
                new Vector2(0f, 40f));
            targetText.fontStyle = FontStyles.Bold;
            targetText.textWrappingMode = TextWrappingModes.NoWrap;

            // The call to action sits under the active-event banner, centred and wide, so it reads
            // as the next objective instead of a narrow strip on the gauge.
            RectTransform banner = hud.Find("ActiveEventBanner") as RectTransform;
            float bannerY = banner != null ? banner.anchoredPosition.y : 690f;

            GameObject buttonObject = new GameObject(
                "PayDebtButton",
                typeof(RectTransform),
                typeof(Image),
                typeof(Button));
            buttonObject.transform.SetParent(hud, false);
            RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
            buttonRect.anchorMin = new Vector2(0.5f, 0f);
            buttonRect.anchorMax = new Vector2(0.5f, 0f);
            buttonRect.pivot = new Vector2(0.5f, 1f);
            buttonRect.anchoredPosition = new Vector2(0f, bannerY - 16f);
            buttonRect.sizeDelta = new Vector2(520f, 104f);

            // Right after the banner in draw order; the debt gauge stays the top HUD element.
            int siblingIndex = banner != null ? banner.GetSiblingIndex() + 1 : hud.childCount;
            buttonObject.transform.SetSiblingIndex(Mathf.Min(siblingIndex, hud.childCount - 1));

            Image buttonImage = buttonObject.GetComponent<Image>();
            buttonImage.color = GoldColor;

            Button payButton = buttonObject.GetComponent<Button>();
            payButton.targetGraphic = buttonImage;

            TMP_Text label = CreateText(
                buttonObject.transform,
                "Label",
                font,
                "Pay Debt",
                36f,
                DarkTextColor,
                TextAlignmentOptions.Center,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero);
            label.fontStyle = FontStyles.Bold;
            label.textWrappingMode = TextWrappingModes.NoWrap;

            buttonObject.SetActive(false);

            StoryDebtTracker tracker = root.GetComponent<StoryDebtTracker>();
            SerializedObject serialized = new SerializedObject(tracker);
            serialized.FindProperty("_economyManager").objectReferenceValue = economyManager;
            serialized.FindProperty("_saveSystem").objectReferenceValue = saveSystem;
            serialized.FindProperty("_dialogueDirector").objectReferenceValue = dialogueDirector;
            serialized.FindProperty("_outroSequence").objectReferenceValue = outro;
            serialized.FindProperty("_completionPanel").objectReferenceValue = panel;
            serialized.FindProperty("_content").objectReferenceValue = content;
            serialized.FindProperty("_barFillRect").objectReferenceValue = fillRect;
            serialized.FindProperty("_targetText").objectReferenceValue = targetText;
            serialized.FindProperty("_payButtonRoot").objectReferenceValue = buttonObject;
            serialized.FindProperty("_payButton").objectReferenceValue = payButton;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(tracker);

            return tracker;
        }

        private static StoryCompletionPanel BuildCompletionPanel(
            RectTransform uiRoot,
            TMP_FontAsset font,
            TextEffectInstance wave,
            TextEffectInstance rainbow,
            SaveSystem saveSystem,
            ClockEconomyManager economyManager,
            UpgradeManager upgradeManager)
        {
            Transform existing = uiRoot.Find(OverlayName);
            if (existing != null)
            {
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
            }

            GameObject overlayObject = new GameObject(
                OverlayName,
                typeof(RectTransform),
                typeof(Image),
                typeof(CanvasGroup),
                typeof(StoryCompletionPanel));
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

            GameObject panelObject = new GameObject(
                "Panel",
                typeof(RectTransform),
                typeof(Image),
                typeof(Outline));
            panelObject.transform.SetParent(overlayObject.transform, false);

            RectTransform panelRect = panelObject.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.pivot = new Vector2(0.5f, 0.5f);
            panelRect.anchoredPosition = new Vector2(0f, -20f);
            panelRect.sizeDelta = new Vector2(880f, 820f);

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
                new Vector2(820f, 100f));

            TextMeshProUGUI titleText = titleObject.GetComponent<TextMeshProUGUI>();
            titleText.font = font;
            titleText.fontSize = 60f;
            titleText.fontStyle = FontStyles.Bold;
            titleText.color = GoldColor;
            titleText.alignment = TextAlignmentOptions.Center;
            titleText.text = "Story Completed";
            titleText.raycastTarget = false;

            TextEffect titleEffect = titleObject.GetComponent<TextEffect>();
            ConfigureTitleEffects(titleEffect, titleText, wave, rainbow);

            TMP_Text subtitle = CreateText(
                panelObject.transform,
                "Subtitle",
                font,
                "DEBT CLEARED",
                24f,
                MutedColor,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -154f),
                new Vector2(820f, 36f));
            subtitle.characterSpacing = 6f;

            TMP_Text body = CreateText(
                panelObject.transform,
                "BodyText",
                font,
                "The $20M debt is paid. Boss has torn up the contract and the workshop is finally yours.\n\n" +
                "The story is over, but the clock does not stop. Endless Mode is now unlocked. " +
                "Keep earning, keep upgrading, and see how far your workshop can go.",
                30f,
                TextColor,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -210f),
                new Vector2(760f, 380f));
            body.enableAutoSizing = true;
            body.fontSizeMin = 22f;
            body.fontSizeMax = 30f;
            body.textWrappingMode = TextWrappingModes.Normal;

            Button closeButton = CreateButton(
                panelObject.transform,
                "ContinueButton",
                font,
                "CONTINUE",
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 64f),
                new Vector2(420f, 108f));

            StoryCompletionPanel panel = overlayObject.GetComponent<StoryCompletionPanel>();
            SerializedObject serialized = new SerializedObject(panel);
            serialized.FindProperty("_saveSystem").objectReferenceValue = saveSystem;
            serialized.FindProperty("_economyManager").objectReferenceValue = economyManager;
            serialized.FindProperty("_upgradeManager").objectReferenceValue = upgradeManager;
            serialized.FindProperty("_canvasGroup").objectReferenceValue = canvasGroup;
            serialized.FindProperty("_panelRect").objectReferenceValue = panelRect;
            serialized.FindProperty("_titleEffect").objectReferenceValue = titleEffect;
            serialized.FindProperty("_closeButton").objectReferenceValue = closeButton;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(panel);

            return panel;
        }

        private static void WireTracker(
            StoryDebtTracker tracker,
            DialogueSequenceSO outro,
            StoryCompletionPanel panel)
        {
            SerializedObject serialized = new SerializedObject(tracker);
            serialized.FindProperty("_outroSequence").objectReferenceValue = outro;
            serialized.FindProperty("_completionPanel").objectReferenceValue = panel;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(tracker);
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

        private static Button CreateButton(
            Transform parent,
            string name,
            TMP_FontAsset font,
            string label,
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
            ConfigureRect(buttonRect, anchorMin, anchorMax, pivot, anchoredPosition, sizeDelta);

            Image buttonImage = buttonObject.GetComponent<Image>();
            buttonImage.color = GoldColor;

            Button button = buttonObject.GetComponent<Button>();
            button.targetGraphic = buttonImage;

            TMP_Text buttonLabel = CreateText(
                buttonObject.transform,
                "Label",
                font,
                label,
                34f,
                DarkTextColor,
                TextAlignmentOptions.Center,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero);
            buttonLabel.fontStyle = FontStyles.Bold;
            buttonLabel.characterSpacing = 4f;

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
