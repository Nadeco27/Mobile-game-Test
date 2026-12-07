using System;
using System.Collections.Generic;
using System.IO;
using StudioClock.Core;
using StudioClock.Data;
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
    /// Authors the stage 3 upgrade definitions, shop card prefab, bottom sheet and manager wiring.
    /// Re-running replaces generated objects so the scene stays deterministic.
    /// </summary>
    public static class Stage3SceneBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainScene.unity";
        private const string PrefabFolder = "Assets/_Project/Prefabs/UI";
        private const string CardPrefabPath = PrefabFolder + "/UpgradeCard.prefab";
        private const string DefinitionFolder = "Assets/_Project/ScriptableObjects";
        private const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

        private const string ClickPowerPath = DefinitionFolder + "/SO_Upgrade_ClickPower.asset";
        private const string AutoSecondPath = DefinitionFolder + "/SO_Upgrade_AutoSecond.asset";
        private const string GoldMultiplierPath = DefinitionFolder + "/SO_Upgrade_GoldMultiplier.asset";

        private const float SheetHeight = 820f;
        private const float CardHeight = 170f;

        private static readonly Color TextColor = new Color32(242, 244, 248, 255);
        private static readonly Color MutedColor = new Color32(150, 160, 180, 255);
        private static readonly Color GoldColor = new Color32(255, 200, 92, 255);
        private static readonly Color CardColor = new Color32(28, 34, 48, 255);
        private static readonly Color SheetColor = new Color32(14, 18, 27, 255);
        private static readonly Color ButtonColor = new Color32(64, 116, 255, 255);

        public static void Build()
        {
            try
            {
                TMP_FontAsset font = LoadFont();
                if (font == null)
                {
                    Debug.LogError("[Stage3] TMP font missing. Import TMP Essential Resources first.");
                    EditorApplication.Exit(2);
                    return;
                }

                List<UpgradeDefinitionSO> definitions = EnsureDefinitions();
                if (definitions.Count != 3)
                {
                    Debug.LogError("[Stage3] Expected 3 upgrade definitions.");
                    EditorApplication.Exit(2);
                    return;
                }

                Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

                GameObject safeAreaPanel = GameObject.Find("SafeAreaPanel");
                GameObject uiRootObject = GameObject.Find("UIRoot");
                if (safeAreaPanel == null || uiRootObject == null)
                {
                    Debug.LogError("[Stage3] SafeAreaPanel or UIRoot missing - run stage 1 and 2 first.");
                    EditorApplication.Exit(1);
                    return;
                }

                RectTransform uiRoot = (RectTransform)uiRootObject.transform;

                ResizeClock(uiRoot);
                UpgradeItemView cardPrefab = BuildCardPrefab(font);

                ClockEconomyManager economyManager = GetOrAddManager<ClockEconomyManager>();
                UpgradeManager upgradeManager = GetOrAddManager<UpgradeManager>();
                SaveSystem saveSystem = GetOrAddManager<SaveSystem>();

                WireUpgradeManager(upgradeManager, economyManager, definitions);
                WireSaveSystem(saveSystem, economyManager, upgradeManager);

                BuildSheet(uiRoot, economyManager, upgradeManager, cardPrefab, font);

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.SaveAssets();

                Debug.Log($"[Stage3] Scene built with {definitions.Count} definitions and bottom sheet {SheetHeight}px.");
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Stage3] Build failed: {exception}");
                EditorApplication.Exit(1);
            }
        }

        private static TMP_FontAsset LoadFont()
        {
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            return font != null ? font : TMP_Settings.defaultFontAsset;
        }

        private static List<UpgradeDefinitionSO> EnsureDefinitions()
        {
            EnsureFolder("Assets/_Project", "ScriptableObjects");

            List<UpgradeDefinitionSO> definitions = new List<UpgradeDefinitionSO>
            {
                EnsureDefinition(
                    ClickPowerPath,
                    upgradeId: "upgrade_click_power",
                    displayName: "Reinforced Gear",
                    description: "Increases seconds gained per tap.",
                    upgradeType: UpgradeType.ClickPower,
                    baseCost: 25.0,
                    costGrowthExponent: 1.15,
                    baseEffectValue: 1.0,
                    effectGrowthPerLevel: 0.0,
                    maxLevel: 100),
                EnsureDefinition(
                    AutoSecondPath,
                    upgradeId: "upgrade_auto_second",
                    displayName: "Pendulum Motor",
                    description: "Automatically advances the clock every second.",
                    upgradeType: UpgradeType.AutoSecondIdle,
                    baseCost: 100.0,
                    costGrowthExponent: 1.18,
                    baseEffectValue: 0.5,
                    effectGrowthPerLevel: 0.0,
                    maxLevel: 100),
                EnsureDefinition(
                    GoldMultiplierPath,
                    upgradeId: "upgrade_gold_multiplier",
                    displayName: "Golden Hands",
                    description: "Multiplies gold earned per second.",
                    upgradeType: UpgradeType.GoldMultiplier,
                    baseCost: 250.0,
                    costGrowthExponent: 1.25,
                    baseEffectValue: 0.1,
                    effectGrowthPerLevel: 0.0,
                    maxLevel: 50)
            };

            AssetDatabase.SaveAssets();
            return definitions;
        }

        private static UpgradeDefinitionSO EnsureDefinition(
            string assetPath,
            string upgradeId,
            string displayName,
            string description,
            UpgradeType upgradeType,
            double baseCost,
            double costGrowthExponent,
            double baseEffectValue,
            double effectGrowthPerLevel,
            int maxLevel)
        {
            UpgradeDefinitionSO definition = AssetDatabase.LoadAssetAtPath<UpgradeDefinitionSO>(assetPath);
            bool isNewAsset = definition == null;
            if (isNewAsset)
            {
                definition = ScriptableObject.CreateInstance<UpgradeDefinitionSO>();
                AssetDatabase.CreateAsset(definition, assetPath);
            }

            SerializedObject serializedDefinition = new SerializedObject(definition);
            serializedDefinition.FindProperty("_upgradeId").stringValue = upgradeId;
            serializedDefinition.FindProperty("_displayName").stringValue = displayName;
            serializedDefinition.FindProperty("_description").stringValue = description;
            serializedDefinition.FindProperty("_upgradeType").enumValueIndex = (int)upgradeType;
            serializedDefinition.FindProperty("_baseCost").doubleValue = baseCost;
            serializedDefinition.FindProperty("_costGrowthExponent").doubleValue = costGrowthExponent;
            serializedDefinition.FindProperty("_baseEffectValue").doubleValue = baseEffectValue;
            serializedDefinition.FindProperty("_effectGrowthPerLevel").doubleValue = effectGrowthPerLevel;
            serializedDefinition.FindProperty("_maxLevel").intValue = maxLevel;
            serializedDefinition.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(definition);

            if (isNewAsset)
            {
                Debug.Log($"[Stage3] Created definition at {assetPath}.");
            }

            return definition;
        }

        private static T GetOrAddManager<T>() where T : Component
        {
            GameObject managersObject = GameObject.Find("GameManagers");
            if (managersObject == null)
            {
                managersObject = new GameObject("GameManagers");
            }

            T manager = managersObject.GetComponent<T>();
            return manager != null ? manager : managersObject.AddComponent<T>();
        }

        private static void WireUpgradeManager(
            UpgradeManager upgradeManager,
            ClockEconomyManager economyManager,
            List<UpgradeDefinitionSO> definitions)
        {
            SerializedObject serializedManager = new SerializedObject(upgradeManager);
            serializedManager.FindProperty("_economyManager").objectReferenceValue = economyManager;

            SerializedProperty definitionList = serializedManager.FindProperty("_definitions");
            definitionList.arraySize = definitions.Count;
            for (int index = 0; index < definitions.Count; index++)
            {
                definitionList.GetArrayElementAtIndex(index).objectReferenceValue = definitions[index];
            }

            serializedManager.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(upgradeManager);
        }

        private static void WireSaveSystem(
            SaveSystem saveSystem,
            ClockEconomyManager economyManager,
            UpgradeManager upgradeManager)
        {
            SerializedObject serializedSave = new SerializedObject(saveSystem);
            serializedSave.FindProperty("_economyManager").objectReferenceValue = economyManager;
            serializedSave.FindProperty("_upgradeManager").objectReferenceValue = upgradeManager;
            serializedSave.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(saveSystem);
        }

        private static void ResizeClock(RectTransform uiRoot)
        {
            Transform clockTransform = uiRoot.Find("ClockRoot");
            if (clockTransform == null)
            {
                throw new InvalidOperationException("ClockRoot missing - run stage 2 builder first.");
            }

            RectTransform clockRoot = (RectTransform)clockTransform;
            clockRoot.sizeDelta = new Vector2(700f, 700f);
            // 0.8 scale yields a 560px clock while keeping tick and hand geometry intact.
            clockRoot.localScale = new Vector3(0.8f, 0.8f, 1f);
            clockRoot.anchoredPosition = new Vector2(0f, 260f);

            Transform hudTransform = uiRoot.Find("Hud");
            if (hudTransform == null)
            {
                throw new InvalidOperationException("Hud missing - run stage 2 builder first.");
            }

            RectTransform goldText = hudTransform.Find("GoldText") as RectTransform;
            if (goldText != null)
            {
                // Sit just above the 820px sheet.
                goldText.anchoredPosition = new Vector2(0f, 830f);
            }

            RectTransform feedbackAnchor = hudTransform.Find("FeedbackAnchor") as RectTransform;
            if (feedbackAnchor != null)
            {
                feedbackAnchor.anchoredPosition = new Vector2(0f, 600f);
            }
        }

        private static UpgradeItemView BuildCardPrefab(TMP_FontAsset font)
        {
            EnsureFolder("Assets/_Project/Prefabs", "UI");

            GameObject root = new GameObject("UpgradeCard", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            RectTransform rootRect = root.GetComponent<RectTransform>();
            rootRect.sizeDelta = new Vector2(960f, CardHeight);

            Image background = root.GetComponent<Image>();
            background.color = CardColor;

            LayoutElement layout = root.GetComponent<LayoutElement>();
            layout.minHeight = CardHeight;
            layout.preferredHeight = CardHeight;
            layout.flexibleWidth = 1f;

            GameObject iconObject = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconObject.transform.SetParent(root.transform, false);
            RectTransform iconRect = iconObject.GetComponent<RectTransform>();
            iconRect.anchorMin = new Vector2(0f, 0.5f);
            iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0.5f, 0.5f);
            iconRect.anchoredPosition = new Vector2(84f, 0f);
            iconRect.sizeDelta = new Vector2(108f, 108f);
            Image iconImage = iconObject.GetComponent<Image>();
            iconImage.color = new Color32(76, 141, 255, 255);
            iconImage.raycastTarget = false;

            TMP_Text nameText = CreateText(
                root.transform,
                "NameText",
                font,
                "Upgrade Name",
                40f,
                TextColor,
                TextAlignmentOptions.Left,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(154f, -18f),
                new Vector2(520f, 52f));
            nameText.fontStyle = FontStyles.Bold;

            TMP_Text levelText = CreateText(
                root.transform,
                "LevelText",
                font,
                "Lv 0",
                32f,
                GoldColor,
                TextAlignmentOptions.Right,
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-24f, -24f),
                new Vector2(240f, 48f));

            TMP_Text bonusText = CreateText(
                root.transform,
                "BonusText",
                font,
                "+1 s / tap",
                26f,
                MutedColor,
                TextAlignmentOptions.Left,
                new Vector2(0f, 0f),
                new Vector2(0f, 0f),
                new Vector2(0f, 0f),
                new Vector2(154f, 22f),
                new Vector2(560f, 84f));

            GameObject buttonObject = new GameObject("CostButton", typeof(RectTransform), typeof(Image), typeof(Button));
            buttonObject.transform.SetParent(root.transform, false);
            RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
            buttonRect.anchorMin = new Vector2(1f, 0.5f);
            buttonRect.anchorMax = new Vector2(1f, 0.5f);
            buttonRect.pivot = new Vector2(1f, 0.5f);
            buttonRect.anchoredPosition = new Vector2(-24f, 0f);
            buttonRect.sizeDelta = new Vector2(230f, 100f);

            Image buttonImage = buttonObject.GetComponent<Image>();
            buttonImage.color = ButtonColor;
            Button purchaseButton = buttonObject.GetComponent<Button>();
            purchaseButton.targetGraphic = buttonImage;

            TMP_Text costText = CreateText(
                buttonObject.transform,
                "CostText",
                font,
                "25",
                34f,
                TextColor,
                TextAlignmentOptions.Center,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero);
            RectTransform costRect = costText.rectTransform;
            costRect.anchorMin = Vector2.zero;
            costRect.anchorMax = Vector2.one;
            costRect.offsetMin = new Vector2(8f, 8f);
            costRect.offsetMax = new Vector2(-8f, -8f);

            UpgradeItemView itemView = root.AddComponent<UpgradeItemView>();
            SerializedObject serializedView = new SerializedObject(itemView);
            serializedView.FindProperty("_nameText").objectReferenceValue = nameText;
            serializedView.FindProperty("_levelText").objectReferenceValue = levelText;
            serializedView.FindProperty("_bonusText").objectReferenceValue = bonusText;
            serializedView.FindProperty("_costText").objectReferenceValue = costText;
            serializedView.FindProperty("_purchaseButton").objectReferenceValue = purchaseButton;
            serializedView.FindProperty("_iconImage").objectReferenceValue = iconImage;
            serializedView.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, CardPrefabPath);
            UnityEngine.Object.DestroyImmediate(root);

            GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(CardPrefabPath);
            UpgradeItemView prefabView = prefabAsset != null ? prefabAsset.GetComponent<UpgradeItemView>() : null;
            if (prefabView == null)
            {
                throw new IOException($"Upgrade card prefab could not be saved at {CardPrefabPath}.");
            }

            return prefabView;
        }

        private static void BuildSheet(
            RectTransform uiRoot,
            ClockEconomyManager economyManager,
            UpgradeManager upgradeManager,
            UpgradeItemView cardPrefab,
            TMP_FontAsset font)
        {
            Transform existing = uiRoot.Find("UpgradeSheet");
            if (existing != null)
            {
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
            }

            GameObject sheetObject = new GameObject(
                "UpgradeSheet",
                typeof(RectTransform),
                typeof(Image));
            sheetObject.transform.SetParent(uiRoot, false);

            RectTransform sheetRect = sheetObject.GetComponent<RectTransform>();
            sheetRect.anchorMin = new Vector2(0f, 0f);
            sheetRect.anchorMax = new Vector2(1f, 0f);
            sheetRect.pivot = new Vector2(0.5f, 0f);
            sheetRect.anchoredPosition = Vector2.zero;
            sheetRect.sizeDelta = new Vector2(0f, SheetHeight);

            Image sheetImage = sheetObject.GetComponent<Image>();
            sheetImage.color = SheetColor;

            CreateText(
                sheetObject.transform,
                "Header",
                font,
                "UPGRADES",
                40f,
                GoldColor,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -18f),
                new Vector2(480f, 56f));

            GameObject scrollObject = new GameObject(
                "ScrollView",
                typeof(RectTransform),
                typeof(ScrollRect),
                typeof(UpgradeListView));
            scrollObject.transform.SetParent(sheetObject.transform, false);
            RectTransform scrollRect = scrollObject.GetComponent<RectTransform>();
            scrollRect.anchorMin = Vector2.zero;
            scrollRect.anchorMax = Vector2.one;
            scrollRect.offsetMin = new Vector2(24f, 24f);
            scrollRect.offsetMax = new Vector2(-24f, -92f);

            GameObject viewportObject = new GameObject(
                "Viewport",
                typeof(RectTransform),
                typeof(Image),
                typeof(RectMask2D));
            viewportObject.transform.SetParent(scrollObject.transform, false);
            RectTransform viewportRect = viewportObject.GetComponent<RectTransform>();
            viewportRect.anchorMin = Vector2.zero;
            viewportRect.anchorMax = Vector2.one;
            viewportRect.offsetMin = Vector2.zero;
            viewportRect.offsetMax = Vector2.zero;

            Image viewportImage = viewportObject.GetComponent<Image>();
            viewportImage.color = new Color(0f, 0f, 0f, 0f);
            viewportImage.raycastTarget = true;

            GameObject contentObject = new GameObject(
                "Content",
                typeof(RectTransform),
                typeof(VerticalLayoutGroup),
                typeof(ContentSizeFitter));
            contentObject.transform.SetParent(viewportObject.transform, false);
            RectTransform contentRect = contentObject.GetComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = new Vector2(1f, 1f);
            contentRect.pivot = new Vector2(0.5f, 1f);
            contentRect.anchoredPosition = Vector2.zero;
            contentRect.sizeDelta = Vector2.zero;

            VerticalLayoutGroup layout = contentObject.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(8, 8, 8, 8);
            layout.spacing = 16f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            ContentSizeFitter fitter = contentObject.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect scroll = scrollObject.GetComponent<ScrollRect>();
            scroll.content = contentRect;
            scroll.viewport = viewportRect;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.inertia = true;
            scroll.scrollSensitivity = 30f;

            SerializedObject serializedList = new SerializedObject(scrollObject.GetComponent<UpgradeListView>());
            serializedList.FindProperty("_upgradeManager").objectReferenceValue = upgradeManager;
            serializedList.FindProperty("_economyManager").objectReferenceValue = economyManager;
            serializedList.FindProperty("_cardPrefab").objectReferenceValue = cardPrefab;
            serializedList.FindProperty("_content").objectReferenceValue = contentRect;
            serializedList.ApplyModifiedPropertiesWithoutUndo();
        }

        private static TMP_Text CreateText(
            Transform parent,
            string name,
            TMP_FontAsset font,
            string content,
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
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.text = content;
            text.color = color;
            text.raycastTarget = false;

            return text;
        }

        private static void EnsureFolder(string parent, string child)
        {
            string path = parent + "/" + child;
            if (!AssetDatabase.IsValidFolder(path))
            {
                AssetDatabase.CreateFolder(parent, child);
            }
        }
    }
}
