using System;
using System.IO;
using StudioClock.Core;
using StudioClock.Data;
using StudioClock.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace StudioClock.EditorTools
{
    /// <summary>
    /// Creates the stage 4 upgrade assets and the chrono bank claim button, then rewires the shop.
    /// Existing assets are left alone so hand-tuned balance survives a re-run.
    /// </summary>
    public static class Stage4UpgradeSetup
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainScene.unity";
        private const string DefinitionFolder = "Assets/_Project/ScriptableObjects";
        private const string FontPath = "Assets/_Project/Font/W95F SDF.asset";
        private const string BankSpritePath = "Assets/_Project/Art/Sprites/Bank.png";
        private const string FloatingFeedbackPath = "Assets/_Project/Prefabs/UI/FloatingFeedback.prefab";

        private const float BankIconSize = 150f;
        private const float BankAmountHeight = 36f;

        private static readonly Color TextColor = new Color32(255, 200, 92, 255);

        [MenuItem("StudioClock/Add New Upgrades")]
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
                EnsureDefinitions();

                Scene scene = EditorSceneManager.GetActiveScene();
                if (scene.path != ScenePath)
                {
                    scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                }

                BuildChronoBank();

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.SaveAssets();

                UpgradeDefinitionWiring.WireFromMenu();

                Debug.Log("[Stage4] Stage 4 upgrades ready: crit, lucky, overtime, chrono bank, offline cap.");
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Stage4] Setup failed: {exception}");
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

        private static void EnsureDefinitions()
        {
            EnsureDefinition(
                "SO_Upgrade_CoffeeBreak.asset",
                "click_crit_chance",
                "Coffee Break",
                "Critical taps pay ten times the time.",
                UpgradeType.ClickCritChance,
                500.0,
                1.35,
                4.0,
                0.0,
                15);
            EnsureDefinition(
                "SO_Upgrade_LuckyMinute.asset",
                "lucky_tap_chance",
                "Lucky Minute",
                "Lucky taps pay five times the cash.",
                UpgradeType.LuckyTapChance,
                400.0,
                1.40,
                1.0,
                0.0,
                10);
            EnsureDefinition(
                "SO_Upgrade_Overtime.asset",
                "overtime_bonus",
                "Overtime",
                "Keep tapping to raise tap cash up to 3x.",
                UpgradeType.OvertimeBonus,
                350.0,
                1.32,
                0.4,
                0.0,
                5);
            EnsureDefinition(
                "SO_Upgrade_ChronoBank.asset",
                "chrono_bank_seconds",
                "Chrono Bank",
                "Banks idle seconds to claim on demand.",
                UpgradeType.ChronoBankSeconds,
                300.0,
                1.30,
                30.0,
                0.0,
                5);
            EnsureDefinition(
                "SO_Upgrade_SleepMode.asset",
                "offline_cap_hours",
                "Sleep Mode",
                "Raises the offline earning cap.",
                UpgradeType.OfflineCapHours,
                600.0,
                1.50,
                1.0,
                0.0,
                10);
        }

        private static void EnsureDefinition(
            string fileName,
            string upgradeId,
            string displayName,
            string description,
            UpgradeType upgradeType,
            double baseCost,
            double costGrowth,
            double baseEffect,
            double effectGrowth,
            int maxLevel)
        {
            string path = $"{DefinitionFolder}/{fileName}";
            if (AssetDatabase.LoadAssetAtPath<UpgradeDefinitionSO>(path) != null)
            {
                return;
            }

            UpgradeDefinitionSO definition = ScriptableObject.CreateInstance<UpgradeDefinitionSO>();
            AssetDatabase.CreateAsset(definition, path);

            SerializedObject serializedDefinition = new SerializedObject(definition);
            serializedDefinition.FindProperty("_upgradeId").stringValue = upgradeId;
            serializedDefinition.FindProperty("_displayName").stringValue = displayName;
            serializedDefinition.FindProperty("_description").stringValue = description;
            serializedDefinition.FindProperty("_upgradeType").enumValueIndex = (int)upgradeType;
            serializedDefinition.FindProperty("_baseCost").doubleValue = baseCost;
            serializedDefinition.FindProperty("_costGrowthExponent").doubleValue = costGrowth;
            serializedDefinition.FindProperty("_baseEffectValue").doubleValue = baseEffect;
            serializedDefinition.FindProperty("_effectGrowthPerLevel").doubleValue = effectGrowth;
            serializedDefinition.FindProperty("_maxLevel").intValue = maxLevel;
            serializedDefinition.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(definition);
            AssetDatabase.SaveAssets();
        }

        private static void BuildChronoBank()
        {
            GameObject hud = GameObject.Find("Hud");
            if (hud == null)
            {
                throw new IOException("Hud object missing from MainScene.");
            }

            ClockEconomyManager economyManager = UnityEngine.Object.FindFirstObjectByType<ClockEconomyManager>(
                FindObjectsInactive.Include);
            if (economyManager == null)
            {
                throw new IOException("ClockEconomyManager missing from MainScene.");
            }

            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (font == null)
            {
                font = TMP_Settings.defaultFontAsset;
            }

            Sprite bankSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BankSpritePath);
            if (bankSprite == null)
            {
                throw new IOException($"Bank sprite missing at {BankSpritePath}.");
            }

            GameObject feedbackPrefab =
                AssetDatabase.LoadAssetAtPath<GameObject>(FloatingFeedbackPath);
            TMP_Text floatingTextPrefab = feedbackPrefab != null
                ? feedbackPrefab.GetComponent<TMP_Text>()
                : null;
            if (floatingTextPrefab == null)
            {
                throw new IOException($"Floating feedback prefab missing at {FloatingFeedbackPath}.");
            }

            Transform existing = hud.transform.Find("ChronoBank");
            if (existing != null)
            {
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
            }

            GameObject root = new GameObject("ChronoBank", typeof(RectTransform), typeof(ChronoBankView));
            root.transform.SetParent(hud.transform, false);

            RectTransform rootRect = root.GetComponent<RectTransform>();
            rootRect.anchorMin = new Vector2(1f, 1f);
            rootRect.anchorMax = new Vector2(1f, 1f);
            rootRect.pivot = new Vector2(1f, 1f);
            rootRect.anchoredPosition = new Vector2(-24f, -150f);
            rootRect.sizeDelta = new Vector2(
                BankIconSize,
                BankIconSize + BankAmountHeight);

            GameObject buttonObject = new GameObject(
                "ClaimButton",
                typeof(RectTransform),
                typeof(Image),
                typeof(Button));
            buttonObject.transform.SetParent(root.transform, false);

            RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
            buttonRect.anchorMin = new Vector2(0.5f, 1f);
            buttonRect.anchorMax = new Vector2(0.5f, 1f);
            buttonRect.pivot = new Vector2(0.5f, 1f);
            buttonRect.anchoredPosition = Vector2.zero;
            buttonRect.sizeDelta = new Vector2(BankIconSize, BankIconSize);

            Image buttonImage = buttonObject.GetComponent<Image>();
            buttonImage.sprite = bankSprite;
            buttonImage.color = Color.white;
            buttonImage.preserveAspect = true;

            Button claimButton = buttonObject.GetComponent<Button>();
            claimButton.targetGraphic = buttonImage;

            GameObject textObject = new GameObject("AmountText", typeof(RectTransform), typeof(TextMeshProUGUI));
            textObject.transform.SetParent(buttonObject.transform, false);

            RectTransform textRect = textObject.GetComponent<RectTransform>();
            // Sits under the icon; the button rect has no mask so the label may overflow it.
            textRect.anchorMin = new Vector2(0.5f, 0f);
            textRect.anchorMax = new Vector2(0.5f, 0f);
            textRect.pivot = new Vector2(0.5f, 1f);
            textRect.anchoredPosition = new Vector2(0f, -4f);
            textRect.sizeDelta = new Vector2(BankIconSize, BankAmountHeight);

            TextMeshProUGUI amountText = textObject.GetComponent<TextMeshProUGUI>();
            amountText.font = font;
            amountText.fontSize = 30f;
            amountText.alignment = TextAlignmentOptions.Center;
            amountText.color = TextColor;
            amountText.text = "0s";
            amountText.raycastTarget = false;

            GameObject feedbackObject = new GameObject("FeedbackAnchor", typeof(RectTransform));
            feedbackObject.transform.SetParent(root.transform, false);

            RectTransform feedbackRect = feedbackObject.GetComponent<RectTransform>();
            // Popups rise from the middle of the icon, above the button in draw order.
            feedbackRect.anchorMin = new Vector2(0.5f, 1f);
            feedbackRect.anchorMax = new Vector2(0.5f, 1f);
            feedbackRect.pivot = new Vector2(0.5f, 0.5f);
            feedbackRect.anchoredPosition = new Vector2(0f, -BankIconSize * 0.5f);
            feedbackRect.sizeDelta = new Vector2(10f, 10f);

            buttonObject.SetActive(false);

            ChronoBankView bankView = root.GetComponent<ChronoBankView>();
            SerializedObject serializedView = new SerializedObject(bankView);
            serializedView.FindProperty("_economyManager").objectReferenceValue = economyManager;
            serializedView.FindProperty("_buttonRoot").objectReferenceValue = buttonObject;
            serializedView.FindProperty("_claimButton").objectReferenceValue = claimButton;
            serializedView.FindProperty("_amountText").objectReferenceValue = amountText;
            serializedView.FindProperty("_feedbackAnchor").objectReferenceValue = feedbackRect;
            serializedView.FindProperty("_floatingTextPrefab").objectReferenceValue = floatingTextPrefab;
            serializedView.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
