using System;
using StudioClock.Data;
using UnityEditor;
using UnityEngine;

namespace StudioClock.EditorTools
{
    /// <summary>
    /// Creates the event-chance upgrade and re-syncs the UpgradeManager definition list.
    /// The asset is only authored once so hand-tuned pricing survives a re-run.
    /// </summary>
    public static class CalendarUpgradeSetup
    {
        private const string AssetPath =
            "Assets/_Project/ScriptableObjects/SO_Upgrade_EventChance.asset";

        [MenuItem("StudioClock/Build Calendar Upgrade")]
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
                EnsureDefinition();
                UpgradeDefinitionWiring.WireFromMenu();
                Debug.Log("[Calendar] Event chance upgrade ready (+0.5%/level, max 10).");
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Calendar] Calendar upgrade setup failed: {exception}");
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

        private static void EnsureDefinition()
        {
            UpgradeDefinitionSO definition =
                AssetDatabase.LoadAssetAtPath<UpgradeDefinitionSO>(AssetPath);
            if (definition != null)
            {
                return;
            }

            definition = ScriptableObject.CreateInstance<UpgradeDefinitionSO>();
            AssetDatabase.CreateAsset(definition, AssetPath);

            SerializedObject serialized = new SerializedObject(definition);
            serialized.FindProperty("_upgradeId").stringValue = "event_chance";
            serialized.FindProperty("_displayName").stringValue = "Office Gossip";
            serialized.FindProperty("_description").stringValue =
                "Corporate events land on the calendar more often.";
            serialized.FindProperty("_upgradeType").enumValueIndex = (int)UpgradeType.EventChance;
            serialized.FindProperty("_baseCost").doubleValue = 750.0;
            serialized.FindProperty("_costGrowthExponent").doubleValue = 1.45;
            serialized.FindProperty("_baseEffectValue").doubleValue = 0.5;
            serialized.FindProperty("_effectGrowthPerLevel").doubleValue = 0.0;
            serialized.FindProperty("_maxLevel").intValue = 10;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(definition);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }
    }
}
