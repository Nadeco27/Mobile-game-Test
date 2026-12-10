using System;
using System.Collections.Generic;
using StudioClock.Calendar;
using StudioClock.Core;
using StudioClock.Data;
using StudioClock.Upgrades;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StudioClock.EditorTools
{
    /// <summary>
    /// Headless checks for the event-chance upgrade: asset tuning, manager aggregation,
    /// scheduler chance math and the MainScene wiring.
    /// </summary>
    public static class CalendarUpgradeValidation
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainScene.unity";
        private const string AssetPath =
            "Assets/_Project/ScriptableObjects/SO_Upgrade_EventChance.asset";
        private const string CatalogPath =
            "Assets/_Project/ScriptableObjects/CalendarEvents/CalendarEventCatalog.asset";

        [MenuItem("StudioClock/Validate Calendar Upgrade")]
        public static void Run()
        {
            int exitCode = 0;

            try
            {
                UpgradeDefinitionSO definition = LoadDefinition();
                ValidateDefinition(definition);
                ValidateManagerAggregation(definition);
                ValidateSchedulerChance(definition);
                ValidateSceneWiring(definition);
                Debug.Log("[Calendar] Event chance upgrade validation passed.");
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Calendar] Event chance upgrade validation failed: {exception}");
                exitCode = 1;
            }
            finally
            {
                EditorApplication.Exit(exitCode);
            }
        }

        private static UpgradeDefinitionSO LoadDefinition()
        {
            UpgradeDefinitionSO definition =
                AssetDatabase.LoadAssetAtPath<UpgradeDefinitionSO>(AssetPath);
            if (definition == null)
            {
                throw new InvalidOperationException(
                    $"Event chance upgrade missing at {AssetPath}; run Build Calendar Upgrade first.");
            }

            return definition;
        }

        private static void ValidateDefinition(UpgradeDefinitionSO definition)
        {
            ExpectEqual(definition.UpgradeId, "event_chance");
            Expect(
                definition.UpgradeType == UpgradeType.EventChance,
                "The asset must use UpgradeType.EventChance.");
            Expect(definition.MaxLevel == 10, "The event chance upgrade must cap at level 10.");
            Expect(
                Math.Abs(definition.BaseEffectValue - 0.5) < 0.0001,
                "Each level must add 0.5 percent points.");
            Expect(
                Math.Abs(definition.EffectGrowthPerLevel) < 0.0001,
                "The per-level effect must stay flat.");
            Expect(
                Math.Abs(definition.GetEffectAtLevel(0) - 0.5) < 0.0001,
                "The first level must add 0.5 percent points.");
            Expect(
                Math.Abs(definition.GetCostAtLevel(0) - 750.0) < 0.0001,
                "The base cost must be 750.");
            Expect(definition.GetCostAtLevel(1) > definition.GetCostAtLevel(0),
                "The cost must grow with level.");

            Debug.Log("[Calendar] Event chance asset verified (0.5%/level, max 10, base cost 750).");
        }

        private static void ValidateManagerAggregation(UpgradeDefinitionSO definition)
        {
            GameObject host = new GameObject("VerifyCalendarUpgrade");

            try
            {
                UpgradeManager manager = host.AddComponent<UpgradeManager>();
                manager.Initialize(
                    null,
                    new List<UpgradeDefinitionSO> { definition });

                Expect(
                    Math.Abs(manager.EventChanceBonus) < 0.0001,
                    "Level 0 must add no chance.");

                manager.RestoreLevels(BuildLevels(definition, 1));
                Expect(
                    Math.Abs(manager.EventChanceBonus - 0.5) < 0.0001,
                    "Level 1 must add 0.5 percent points.");

                manager.RestoreLevels(BuildLevels(definition, 10));
                Expect(
                    Math.Abs(manager.EventChanceBonus - 5.0) < 0.0001,
                    "Level 10 must add 5.0 percent points.");

                Debug.Log("[Calendar] Event chance aggregation verified (0 / 0.5 / 5.0 points).");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        private static void ValidateSchedulerChance(UpgradeDefinitionSO definition)
        {
            CalendarEventCatalogSO catalog =
                AssetDatabase.LoadAssetAtPath<CalendarEventCatalogSO>(CatalogPath);
            if (catalog == null)
            {
                throw new InvalidOperationException($"Event catalog missing at {CatalogPath}.");
            }

            GameObject host = new GameObject("VerifyCalendarChance");

            try
            {
                UpgradeManager manager = host.AddComponent<UpgradeManager>();
                manager.Initialize(
                    null,
                    new List<UpgradeDefinitionSO> { definition });

                CalendarScheduler scheduler = host.AddComponent<CalendarScheduler>();
                scheduler.Initialize(null, catalog, manager);

                Expect(
                    Math.Abs(scheduler.EventChancePercent - 3.0) < 0.0001,
                    "The base chance must stay 3 percent.");

                manager.RestoreLevels(BuildLevels(definition, 1));
                Expect(
                    Math.Abs(scheduler.EventChancePercent - 3.5) < 0.0001,
                    "Level 1 must raise the chance to 3.5 percent.");

                manager.RestoreLevels(BuildLevels(definition, 10));
                Expect(
                    Math.Abs(scheduler.EventChancePercent - 8.0) < 0.0001,
                    "Level 10 must raise the chance to 8 percent.");

                scheduler.SetChanceBonusPercent(50.0);
                Expect(
                    Math.Abs(scheduler.EventChancePercent - 58.0) < 0.0001,
                    "External bonuses must stack on top of the upgrade.");

                scheduler.SetChanceBonusPercent(200.0);
                Expect(
                    Math.Abs(scheduler.EventChancePercent - 100.0) < 0.0001,
                    "The chance must clamp at 100 percent.");

                scheduler.SetChanceBonusPercent(0.0);
                manager.RestoreLevels(new List<UpgradeLevelEntry>());
                Expect(
                    Math.Abs(scheduler.EventChancePercent - 3.0) < 0.0001,
                    "Dropping the upgrade level must restore the base chance.");

                Debug.Log("[Calendar] Scheduler chance verified (3% base, 8% at max, clamped).");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        private static void ValidateSceneWiring(UpgradeDefinitionSO definition)
        {
            Scene scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            UpgradeManager manager = UnityEngine.Object.FindFirstObjectByType<UpgradeManager>(
                FindObjectsInactive.Include);
            CalendarScheduler scheduler = UnityEngine.Object.FindFirstObjectByType<CalendarScheduler>(
                FindObjectsInactive.Include);

            if (manager == null || scheduler == null)
            {
                throw new InvalidOperationException(
                    "UpgradeManager or CalendarScheduler missing from MainScene.");
            }

            SerializedObject serializedScheduler = new SerializedObject(scheduler);
            SerializedProperty managerProperty = serializedScheduler.FindProperty("_upgradeManager");
            if (managerProperty == null || managerProperty.objectReferenceValue != manager)
            {
                throw new InvalidOperationException(
                    "CalendarScheduler is not wired to the UpgradeManager; run Build Calendar System.");
            }

            bool hasDefinition = false;
            IReadOnlyList<UpgradeDefinitionSO> definitions = manager.Definitions;
            for (int index = 0; index < definitions.Count; index++)
            {
                if (definitions[index] == definition)
                {
                    hasDefinition = true;
                    break;
                }
            }

            if (!hasDefinition)
            {
                throw new InvalidOperationException(
                    "UpgradeManager definitions do not include the event chance asset; run Wire Upgrade Definitions.");
            }

            int eventChanceIndex = -1;
            int clockSkinIndex = -1;
            for (int index = 0; index < definitions.Count; index++)
            {
                UpgradeDefinitionSO candidate = definitions[index];
                if (candidate == null)
                {
                    continue;
                }

                if (candidate.UpgradeType == UpgradeType.EventChance)
                {
                    eventChanceIndex = index;
                }
                else if (candidate.UpgradeType == UpgradeType.ClockSkin)
                {
                    clockSkinIndex = index;
                }
            }

            Expect(eventChanceIndex >= 0, "The event chance definition must be in the shop list.");
            Expect(
                clockSkinIndex < 0 || eventChanceIndex < clockSkinIndex,
                "Shop order must place the event chance upgrade before ClockSkin.");

            Debug.Log($"[Calendar] Event chance scene wiring verified. Shop entries: {definitions.Count}.");
        }

        private static List<UpgradeLevelEntry> BuildLevels(UpgradeDefinitionSO definition, int level)
        {
            return new List<UpgradeLevelEntry>
            {
                new UpgradeLevelEntry
                {
                    upgradeId = definition.UpgradeId,
                    level = level
                }
            };
        }

        private static void ExpectEqual(string actual, string expected)
        {
            if (!string.Equals(actual, expected, StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"Expected '{expected}' but got '{actual}'.");
            }
        }

        private static void Expect(bool condition, string message)
        {
            if (!condition)
            {
                throw new InvalidOperationException(message);
            }
        }
    }
}
