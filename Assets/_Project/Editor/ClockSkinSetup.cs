using System;
using System.IO;
using StudioClock.Data;
using StudioClock.UI;
using StudioClock.Upgrades;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace StudioClock.EditorTools
{
    /// <summary>
    /// Authors the clock skin upgrade asset and wires the view that repaints the clock.
    /// Decoration sprites are left empty so art can be dropped in later without code changes.
    /// </summary>
    public static class ClockSkinSetup
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainScene.unity";
        private const string SkinAssetPath = "Assets/_Project/ScriptableObjects/SO_Upgrade_ClockSkin.asset";

        [MenuItem("StudioClock/Add Clock Skin Upgrade")]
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
                ClockSkinDefinitionSO skinDefinition = EnsureSkinAsset();

                Scene scene = EditorSceneManager.GetActiveScene();
                if (scene.path != ScenePath)
                {
                    scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                }

                WireClockSkin(skinDefinition);

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.SaveAssets();

                UpgradeDefinitionWiring.WireFromMenu();

                Debug.Log("[ClockSkin] Skin upgrade ready with 5 tiers.");
            }
            catch (Exception exception)
            {
                Debug.LogError($"[ClockSkin] Setup failed: {exception}");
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

        private static ClockSkinDefinitionSO EnsureSkinAsset()
        {
            ClockSkinDefinitionSO existing = AssetDatabase.LoadAssetAtPath<ClockSkinDefinitionSO>(SkinAssetPath);
            if (existing != null)
            {
                return existing;
            }

            ClockSkinDefinitionSO definition = ScriptableObject.CreateInstance<ClockSkinDefinitionSO>();
            AssetDatabase.CreateAsset(definition, SkinAssetPath);

            SerializedObject serializedDefinition = new SerializedObject(definition);
            serializedDefinition.FindProperty("_upgradeId").stringValue = "clock_skin";
            serializedDefinition.FindProperty("_displayName").stringValue = "Heritage Dial";
            serializedDefinition.FindProperty("_description").stringValue =
                "Rebuild the clock in a richer finish. Raises gold, taps and idle.";
            serializedDefinition.FindProperty("_upgradeType").enumValueIndex = (int)UpgradeType.ClockSkin;
            serializedDefinition.FindProperty("_baseCost").doubleValue = 20000.0;
            serializedDefinition.FindProperty("_costGrowthExponent").doubleValue = 8.0;
            serializedDefinition.FindProperty("_baseEffectValue").doubleValue = 0.0;
            serializedDefinition.FindProperty("_effectGrowthPerLevel").doubleValue = 0.0;
            serializedDefinition.FindProperty("_maxLevel").intValue = 5;

            SerializedProperty tiers = serializedDefinition.FindProperty("_tiers");
            tiers.arraySize = 6;

            // Tier 0 mirrors the shipped look so removing the upgrade leaves the clock untouched.
            AddTier(tiers, 0, "Worn Steel", string.Empty,
                new Color32(18, 23, 34, 255), new Color32(255, 255, 255, 255),
                new Color32(91, 100, 122, 255), new Color32(242, 244, 248, 255),
                new Color32(255, 90, 95, 255), 0.0, 0.0, 0.0);

            AddTier(tiers, 1, "Brass Finish", "+0.5x gold, +1 s tap",
                new Color32(26, 20, 8, 255), new Color32(217, 178, 106, 255),
                new Color32(201, 164, 92, 255), new Color32(243, 227, 192, 255),
                new Color32(255, 122, 69, 255), 0.5, 1.0, 0.0);

            AddTier(tiers, 2, "Chrome Finish", "+1x gold, +2 s tap",
                new Color32(16, 20, 24, 255), new Color32(216, 226, 236, 255),
                new Color32(174, 187, 203, 255), new Color32(255, 255, 255, 255),
                new Color32(102, 200, 255, 255), 1.0, 2.0, 0.0);

            AddTier(tiers, 3, "Neon Circuit", "+2x gold, +5 s tap, +0.5 s/s",
                new Color32(10, 16, 32, 255), new Color32(90, 242, 255, 255),
                new Color32(123, 232, 255, 255), new Color32(234, 255, 255, 255),
                new Color32(255, 79, 216, 255), 2.0, 5.0, 0.5);

            AddTier(tiers, 4, "Solid Aurum", "+4x gold, +10 s tap, +2 s/s",
                new Color32(26, 18, 0, 255), new Color32(255, 215, 94, 255),
                new Color32(255, 215, 94, 255), new Color32(255, 246, 208, 255),
                new Color32(255, 154, 60, 255), 4.0, 10.0, 2.0);

            AddTier(tiers, 5, "Cosmic Dial", "+8x gold, +20 s tap, +5 s/s",
                new Color32(11, 6, 32, 255), new Color32(180, 140, 255, 255),
                new Color32(198, 168, 255, 255), new Color32(242, 233, 255, 255),
                new Color32(89, 240, 200, 255), 8.0, 20.0, 5.0);

            serializedDefinition.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(definition);
            AssetDatabase.SaveAssets();

            return definition;
        }

        private static void AddTier(
            SerializedProperty tiers,
            int index,
            string displayName,
            string summary,
            Color face,
            Color frame,
            Color tick,
            Color hand,
            Color secondHand,
            double goldMultiplierBonus,
            double clickPowerBonus,
            double autoSecondsBonus)
        {
            SerializedProperty tier = tiers.GetArrayElementAtIndex(index);
            tier.FindPropertyRelative("_displayName").stringValue = displayName;
            tier.FindPropertyRelative("_summary").stringValue = summary;
            tier.FindPropertyRelative("_faceColor").colorValue = face;
            tier.FindPropertyRelative("_frameColor").colorValue = frame;
            tier.FindPropertyRelative("_tickColor").colorValue = tick;
            tier.FindPropertyRelative("_handColor").colorValue = hand;
            tier.FindPropertyRelative("_secondHandColor").colorValue = secondHand;
            tier.FindPropertyRelative("_decorationColor").colorValue = Color.white;
            tier.FindPropertyRelative("_goldMultiplierBonus").doubleValue = goldMultiplierBonus;
            tier.FindPropertyRelative("_clickPowerBonus").doubleValue = clickPowerBonus;
            tier.FindPropertyRelative("_autoSecondsBonus").doubleValue = autoSecondsBonus;
        }

        private static void WireClockSkin(ClockSkinDefinitionSO skinDefinition)
        {
            GameObject clockRoot = GameObject.Find("ClockRoot");
            if (clockRoot == null)
            {
                throw new IOException("ClockRoot missing from MainScene.");
            }

            Transform faceTransform = clockRoot.transform.Find("ClockFace");
            Transform frameTransform = clockRoot.transform.Find("Bezel");
            if (faceTransform == null || frameTransform == null)
            {
                throw new IOException("ClockFace or Bezel missing under ClockRoot.");
            }

            UpgradeManager upgradeManager = UnityEngine.Object.FindFirstObjectByType<UpgradeManager>(
                FindObjectsInactive.Include);
            if (upgradeManager == null)
            {
                throw new IOException("UpgradeManager missing from MainScene.");
            }

            Image faceImage = faceTransform.GetComponent<Image>();
            Image frameImage = frameTransform.GetComponent<Image>();
            Image secondHand = FindImage(faceTransform, "SecondHand");
            Image hourHand = FindImage(faceTransform, "HourHand");
            Image minuteHand = FindImage(faceTransform, "MinuteHand");

            Transform ticksTransform = faceTransform.Find("Ticks");
            Image[] tickImages = ticksTransform != null
                ? ticksTransform.GetComponentsInChildren<Image>(true)
                : Array.Empty<Image>();

            Image decoration = EnsureDecoration(faceTransform);

            ClockSkinView skinView = clockRoot.GetComponent<ClockSkinView>();
            if (skinView == null)
            {
                skinView = clockRoot.AddComponent<ClockSkinView>();
            }

            SerializedObject serializedView = new SerializedObject(skinView);
            serializedView.FindProperty("_upgradeManager").objectReferenceValue = upgradeManager;
            serializedView.FindProperty("_skinDefinition").objectReferenceValue = skinDefinition;
            serializedView.FindProperty("_faceImage").objectReferenceValue = faceImage;
            serializedView.FindProperty("_frameImage").objectReferenceValue = frameImage;
            serializedView.FindProperty("_secondHandImage").objectReferenceValue = secondHand;
            serializedView.FindProperty("_decorationImage").objectReferenceValue = decoration;

            SerializedProperty hands = serializedView.FindProperty("_handImages");
            hands.arraySize = 2;
            hands.GetArrayElementAtIndex(0).objectReferenceValue = hourHand;
            hands.GetArrayElementAtIndex(1).objectReferenceValue = minuteHand;

            SerializedProperty ticks = serializedView.FindProperty("_tickImages");
            ticks.arraySize = tickImages.Length;
            for (int index = 0; index < tickImages.Length; index++)
            {
                ticks.GetArrayElementAtIndex(index).objectReferenceValue = tickImages[index];
            }

            serializedView.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Image FindImage(Transform parent, string childName)
        {
            Transform child = parent.Find(childName);
            return child != null ? child.GetComponent<Image>() : null;
        }

        /// <summary>
        /// Empty image behind the ticks; assigning a sprite to a skin tier lights it up.
        /// </summary>
        private static Image EnsureDecoration(Transform faceTransform)
        {
            Transform existing = faceTransform.Find("Decoration");
            if (existing != null)
            {
                return existing.GetComponent<Image>();
            }

            GameObject decorationObject = new GameObject("Decoration", typeof(RectTransform), typeof(Image));
            decorationObject.transform.SetParent(faceTransform, false);
            decorationObject.transform.SetSiblingIndex(0);

            RectTransform rect = decorationObject.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            Image image = decorationObject.GetComponent<Image>();
            image.color = Color.clear;
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.enabled = false;

            return image;
        }
    }
}
