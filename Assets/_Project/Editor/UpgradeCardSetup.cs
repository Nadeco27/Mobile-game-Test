using System;
using System.IO;
using StudioClock.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace StudioClock.EditorTools
{
    /// <summary>
    /// Rebuilds the reusable UpgradeCard prefab: icon, title, level, description, effect line,
    /// and a cost button carrying the cash sprite. Card logic stays in UpgradeItemView.
    /// The prefab is edited in place so the scene reference to its view component survives.
    /// </summary>
    public static class UpgradeCardSetup
    {
        private const string PrefabFolder = "Assets/_Project/Prefabs/UI";
        private const string PrefabPath = PrefabFolder + "/UpgradeCard.prefab";
        private const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
        private const string CashSpriteAssetPath = "Assets/_Project/Art/Sprites/CashSpriteAsset.asset";
        private const string PlaceholderIconPath = "UI/Skin/Knob.psd";

        private const float CardHeight = 190f;
        private const float CardReferenceWidth = 960f;

        private static readonly Color CardColor = new Color32(34, 41, 58, 255);
        private static readonly Color TextColor = new Color32(242, 244, 248, 255);
        private static readonly Color MutedColor = new Color32(160, 170, 188, 255);
        private static readonly Color GoldColor = new Color32(255, 200, 92, 255);
        private static readonly Color ButtonColor = new Color32(64, 116, 255, 255);
        private static readonly Color PlaceholderIconColor = new Color32(76, 141, 255, 255);

        [MenuItem("StudioClock/Rebuild Upgrade Card")]
        public static void RebuildFromMenu()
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
                TMP_FontAsset font = LoadFont();
                TMP_SpriteAsset cashSpriteAsset = AssetDatabase.LoadAssetAtPath<TMP_SpriteAsset>(CashSpriteAssetPath);
                if (font == null)
                {
                    Debug.LogError("[CardSetup] TMP font missing.");
                    exitCode = 2;
                    return;
                }

                if (cashSpriteAsset == null)
                {
                    Debug.LogError($"[CardSetup] Cash sprite asset missing at {CashSpriteAssetPath}.");
                    exitCode = 2;
                    return;
                }

                if (!AssetDatabase.IsValidFolder(PrefabFolder))
                {
                    throw new IOException($"Prefab folder missing at {PrefabFolder}.");
                }

                Sprite placeholderIcon = AssetDatabase.GetBuiltinExtraResource<Sprite>(PlaceholderIconPath);
                RebuildPrefab(font, cashSpriteAsset, placeholderIcon);

                GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                UpgradeItemView prefabView = prefabAsset != null ? prefabAsset.GetComponent<UpgradeItemView>() : null;
                if (prefabView == null)
                {
                    throw new IOException($"Upgrade card prefab could not be read back at {PrefabPath}.");
                }

                Debug.Log($"[CardSetup] UpgradeCard rebuilt at {PrefabPath} with view={prefabView != null}.");
            }
            catch (Exception exception)
            {
                Debug.LogError($"[CardSetup] Build failed: {exception}");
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

        private static TMP_FontAsset LoadFont()
        {
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            return font != null ? font : TMP_Settings.defaultFontAsset;
        }

        private static void RebuildPrefab(
            TMP_FontAsset font,
            TMP_SpriteAsset cashSpriteAsset,
            Sprite placeholderIcon)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null)
            {
                CreatePlaceholderPrefab();
            }

            using (PrefabUtility.EditPrefabContentsScope scope = new PrefabUtility.EditPrefabContentsScope(PrefabPath))
            {
                ConfigureCard(scope.prefabContentsRoot, font, cashSpriteAsset, placeholderIcon);
            }
        }

        /// <summary>
        /// Creates an empty card prefab when none exists yet. The scene stores a reference to the
        /// prefab's view component, so this path is only for a first-time build.
        /// </summary>
        private static void CreatePlaceholderPrefab()
        {
            GameObject root = new GameObject(
                "UpgradeCard",
                typeof(RectTransform),
                typeof(Image),
                typeof(LayoutElement),
                typeof(UpgradeItemView));
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
        }

        private static void ConfigureCard(
            GameObject root,
            TMP_FontAsset font,
            TMP_SpriteAsset cashSpriteAsset,
            Sprite placeholderIcon)
        {
            root.name = "UpgradeCard";

            RectTransform rootRect = root.GetComponent<RectTransform>();
            rootRect.anchorMin = new Vector2(0.5f, 1f);
            rootRect.anchorMax = new Vector2(0.5f, 1f);
            rootRect.pivot = new Vector2(0.5f, 1f);
            rootRect.anchoredPosition = Vector2.zero;
            rootRect.sizeDelta = new Vector2(CardReferenceWidth, CardHeight);

            Image background = root.GetComponent<Image>();
            background.color = CardColor;

            LayoutElement layout = root.GetComponent<LayoutElement>();
            layout.minHeight = CardHeight;
            layout.preferredHeight = CardHeight;
            layout.flexibleWidth = 1f;

            for (int index = root.transform.childCount - 1; index >= 0; index--)
            {
                UnityEngine.Object.DestroyImmediate(root.transform.GetChild(index).gameObject);
            }

            Image iconImage = CreateIcon(root.transform, placeholderIcon);
            TMP_Text nameText = CreateText(
                root.transform,
                "NameText",
                font,
                "Upgrade Name",
                38f,
                TextColor,
                TextAlignmentOptions.Left,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(156f, -14f),
                new Vector2(480f, 46f));
            nameText.fontStyle = FontStyles.Bold;

            TMP_Text levelText = CreateText(
                root.transform,
                "LevelText",
                font,
                "Lv 0",
                30f,
                GoldColor,
                TextAlignmentOptions.Right,
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-24f, -16f),
                new Vector2(200f, 42f));

            TMP_Text descriptionText = CreateText(
                root.transform,
                "DescriptionText",
                font,
                "Short description of the upgrade.",
                23f,
                MutedColor,
                TextAlignmentOptions.Left,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(156f, -62f),
                new Vector2(520f, 52f));

            TMP_Text bonusText = CreateText(
                root.transform,
                "BonusText",
                font,
                "+1 s / tap",
                24f,
                GoldColor,
                TextAlignmentOptions.Left,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(156f, -116f),
                new Vector2(520f, 40f));

            Button purchaseButton = CreateCostButton(root.transform, font, cashSpriteAsset, out TMP_Text costText);

            UpgradeItemView itemView = root.GetComponent<UpgradeItemView>();
            if (itemView == null)
            {
                // Adding one here would change the component id the scene points at.
                throw new IOException("UpgradeCard prefab is missing UpgradeItemView; scene reference would break.");
            }

            SerializedObject serializedView = new SerializedObject(itemView);
            serializedView.FindProperty("_nameText").objectReferenceValue = nameText;
            serializedView.FindProperty("_levelText").objectReferenceValue = levelText;
            serializedView.FindProperty("_descriptionText").objectReferenceValue = descriptionText;
            serializedView.FindProperty("_bonusText").objectReferenceValue = bonusText;
            serializedView.FindProperty("_costText").objectReferenceValue = costText;
            serializedView.FindProperty("_purchaseButton").objectReferenceValue = purchaseButton;
            serializedView.FindProperty("_iconImage").objectReferenceValue = iconImage;
            serializedView.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Image CreateIcon(Transform parent, Sprite placeholderIcon)
        {
            GameObject iconObject = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconObject.transform.SetParent(parent, false);

            RectTransform iconRect = iconObject.GetComponent<RectTransform>();
            iconRect.anchorMin = new Vector2(0f, 0.5f);
            iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0.5f, 0.5f);
            iconRect.anchoredPosition = new Vector2(84f, 0f);
            iconRect.sizeDelta = new Vector2(116f, 116f);

            Image iconImage = iconObject.GetComponent<Image>();
            iconImage.sprite = placeholderIcon;
            iconImage.preserveAspect = true;
            iconImage.color = PlaceholderIconColor;
            iconImage.raycastTarget = false;

            return iconImage;
        }

        private static Button CreateCostButton(
            Transform parent,
            TMP_FontAsset font,
            TMP_SpriteAsset cashSpriteAsset,
            out TMP_Text costText)
        {
            GameObject buttonObject = new GameObject("CostButton", typeof(RectTransform), typeof(Image), typeof(Button));
            buttonObject.transform.SetParent(parent, false);

            RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
            buttonRect.anchorMin = new Vector2(1f, 0.5f);
            buttonRect.anchorMax = new Vector2(1f, 0.5f);
            buttonRect.pivot = new Vector2(1f, 0.5f);
            buttonRect.anchoredPosition = new Vector2(-24f, 0f);
            buttonRect.sizeDelta = new Vector2(230f, 96f);

            Image buttonImage = buttonObject.GetComponent<Image>();
            buttonImage.color = ButtonColor;

            Button purchaseButton = buttonObject.GetComponent<Button>();
            purchaseButton.targetGraphic = buttonImage;

            costText = CreateText(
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
            costRect.offsetMin = new Vector2(10f, 8f);
            costRect.offsetMax = new Vector2(-10f, -8f);

            costText.spriteAsset = cashSpriteAsset;

            return purchaseButton;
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
    }
}
