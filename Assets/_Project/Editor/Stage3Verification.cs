using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using StudioClock.Core;
using StudioClock.Data;
using StudioClock.Upgrades;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace StudioClock.EditorTools
{
    /// <summary>
    /// Headless acceptance check for the stage 3 upgrade economy, save roundtrip and offline math.
    /// Runs in a throwaway scene so MainScene is never touched.
    /// </summary>
    public static class Stage3Verification
    {
        private const double MathTolerance = 0.0001;
        private const double LoadedTimeTolerance = 0.5;
        private const string DefinitionFolder = "Assets/_Project/ScriptableObjects";
        private const string SaveTestPath = "Logs/stage3_save_test.json";

        public static void Run()
        {
            StringBuilder report = new StringBuilder();
            bool passed = true;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            try
            {
                UpgradeDefinitionSO clickDefinition = LoadDefinition("SO_Upgrade_ClickPower");
                UpgradeDefinitionSO autoDefinition = LoadDefinition("SO_Upgrade_AutoSecond");
                UpgradeDefinitionSO goldDefinition = LoadDefinition("SO_Upgrade_GoldMultiplier");

                passed &= Check(report, "definitions load", clickDefinition != null && autoDefinition != null && goldDefinition != null ? 1 : 0, 1, 0);

                passed &= Check(report, "click cost L0", clickDefinition.GetCostAtLevel(0), 25, MathTolerance);
                passed &= Check(report, "click cost L5", clickDefinition.GetCostAtLevel(5), 50, MathTolerance);
                passed &= Check(report, "auto cost L0", autoDefinition.GetCostAtLevel(0), 100, MathTolerance);
                passed &= Check(report, "auto cost L5", autoDefinition.GetCostAtLevel(5), 229, MathTolerance);
                passed &= Check(report, "gold cost L5", goldDefinition.GetCostAtLevel(5), 763, MathTolerance);
                passed &= Check(report, "click effect L0", clickDefinition.GetEffectAtLevel(0), 0.5, MathTolerance);
                passed &= Check(report, "auto effect L0", autoDefinition.GetEffectAtLevel(0), 0.2, MathTolerance);
                passed &= Check(report, "gold effect L0", goldDefinition.GetEffectAtLevel(0), 0.1, MathTolerance);
                passed &= Check(report, "click unlimited below cap", clickDefinition.IsMaxLevel(99) ? 1 : 0, 0, 0);
                passed &= Check(report, "click capped at max", clickDefinition.IsMaxLevel(100) ? 1 : 0, 1, 0);

                ClockEconomyManager economyManager = new GameObject("VerifyEconomy").AddComponent<ClockEconomyManager>();
                economyManager.SetPassiveProgressionEnabled(false);

                UpgradeManager upgradeManager = new GameObject("VerifyUpgrades").AddComponent<UpgradeManager>();
                List<UpgradeDefinitionSO> definitions = new List<UpgradeDefinitionSO>
                {
                    clickDefinition,
                    autoDefinition,
                    goldDefinition
                };
                upgradeManager.Initialize(economyManager, definitions);

                SaveSystem saveSystem = new GameObject("VerifySave").AddComponent<SaveSystem>();
                saveSystem.Initialize(economyManager, upgradeManager, SaveTestPath);

                passed &= Check(report, "initial click power", upgradeManager.TotalClickPowerSeconds, 1.0, MathTolerance);
                passed &= Check(report, "initial auto rate", upgradeManager.AutoSecondsPerSecond, 0.0, MathTolerance);
                passed &= Check(report, "initial gold multiplier", upgradeManager.TotalGoldMultiplier, 1.0, MathTolerance);
                passed &= Check(report, "economy click rate synced", economyManager.ClickPowerSeconds, 1.0, MathTolerance);
                passed &= Check(report, "economy multiplier synced", economyManager.GoldMultiplier, 1.0, MathTolerance);

                economyManager.RestoreState(0, 1000);
                passed &= Check(report, "purchase click succeeds", upgradeManager.TryPurchase(clickDefinition) ? 1 : 0, 1, 0);
                passed &= Check(report, "gold deducted exactly", economyManager.CurrentGold, 975, MathTolerance);
                passed &= Check(report, "click level reached 1", upgradeManager.GetLevel(clickDefinition), 1, 0);
                passed &= Check(report, "click power 1 to 1.5", upgradeManager.TotalClickPowerSeconds, 1.5, MathTolerance);
                passed &= Check(report, "economy click rate pushed", economyManager.ClickPowerSeconds, 1.5, MathTolerance);
                passed &= Check(report, "next click cost grows", upgradeManager.GetNextCost(clickDefinition), 29, MathTolerance);

                economyManager.RestoreState(0, 0);
                passed &= Check(report, "insufficient gold rejected", upgradeManager.TryPurchase(autoDefinition) ? 1 : 0, 0, 0);
                passed &= Check(report, "auto level stays 0", upgradeManager.GetLevel(autoDefinition), 0, 0);

                economyManager.RestoreState(0, 1000000000000);
                upgradeManager.RestoreLevels(new List<UpgradeLevelEntry>
                {
                    new UpgradeLevelEntry { upgradeId = autoDefinition.UpgradeId, level = 100 }
                });
                passed &= Check(report, "max level rejected", upgradeManager.TryPurchase(autoDefinition) ? 1 : 0, 0, 0);
                passed &= Check(report, "max level gold untouched", economyManager.CurrentGold, 1000000000000, 1.0);

                upgradeManager.RestoreLevels(new List<UpgradeLevelEntry>
                {
                    new UpgradeLevelEntry { upgradeId = autoDefinition.UpgradeId, level = 1 }
                });
                economyManager.RestoreState(0, 0);
                upgradeManager.TickAutoProgression(10.0);
                passed &= Check(report, "auto tick advances 2s", economyManager.TotalSeconds, 2.0, MathTolerance);
                passed &= Check(report, "auto tick gold = 2", economyManager.CurrentGold, 2.0, MathTolerance);

                upgradeManager.RestoreLevels(new List<UpgradeLevelEntry>
                {
                    new UpgradeLevelEntry { upgradeId = goldDefinition.UpgradeId, level = 2 }
                });
                passed &= Check(report, "gold multiplier additive", upgradeManager.TotalGoldMultiplier, 1.2, MathTolerance);
                passed &= Check(report, "economy multiplier pushed", economyManager.GoldMultiplier, 1.2, MathTolerance);
                economyManager.RestoreState(0, 0);
                economyManager.AdvanceTime(10.0);
                passed &= Check(report, "multiplied gold = 12", economyManager.CurrentGold, 12.0, MathTolerance);

                upgradeManager.RestoreLevels(new List<UpgradeLevelEntry>
                {
                    new UpgradeLevelEntry { upgradeId = clickDefinition.UpgradeId, level = 2 },
                    new UpgradeLevelEntry { upgradeId = autoDefinition.UpgradeId, level = 3 },
                    new UpgradeLevelEntry { upgradeId = goldDefinition.UpgradeId, level = 4 }
                });
                economyManager.RestoreState(120.5, 777);

                saveSystem.MarkDialogueSeen("stage3_test_dialogue");
                saveSystem.SaveGame();
                passed &= Check(report, "save file written", File.Exists(SaveTestPath) ? 1 : 0, 1, 0);

                economyManager.RestoreState(0, 0);
                upgradeManager.RestoreLevels(new List<UpgradeLevelEntry>());
                saveSystem.LoadGame();

                passed &= Check(
                    report,
                    "loaded total seconds",
                    economyManager.TotalSeconds,
                    120.5,
                    LoadedTimeTolerance);
                passed &= Check(report, "loaded gold", economyManager.CurrentGold, 777, MathTolerance);
                passed &= Check(report, "loaded click level", upgradeManager.GetLevel(clickDefinition), 2, 0);
                passed &= Check(report, "loaded auto level", upgradeManager.GetLevel(autoDefinition), 3, 0);
                passed &= Check(report, "loaded gold level", upgradeManager.GetLevel(goldDefinition), 4, 0);
                passed &= Check(report, "restored click power", upgradeManager.TotalClickPowerSeconds, 2.0, MathTolerance);
                passed &= Check(report, "restored auto rate", upgradeManager.AutoSecondsPerSecond, 0.6, MathTolerance);
                passed &= Check(report, "restored gold multiplier", upgradeManager.TotalGoldMultiplier, 1.4, MathTolerance);

                SaveSystem reloadedSave = new GameObject("VerifySaveReload").AddComponent<SaveSystem>();
                reloadedSave.Initialize(economyManager, upgradeManager, SaveTestPath);
                reloadedSave.LoadGame();
                passed &= Check(report, "loaded seen dialogue", reloadedSave.IsDialogueSeen("stage3_test_dialogue") ? 1 : 0, 1, 0);
                passed &= Check(report, "unknown dialogue unseen", reloadedSave.IsDialogueSeen("unknown_dialogue") ? 1 : 0, 0, 0);

                string savedJson = File.ReadAllText(SaveTestPath);
                passed &= Check(report, "save has totalSeconds", savedJson.Contains("\"totalSeconds\"") ? 1 : 0, 1, 0);
                passed &= Check(report, "save has upgrades", savedJson.Contains("\"upgrades\"") ? 1 : 0, 1, 0);
                passed &= Check(report, "save has seen dialogues", savedJson.Contains("\"seenDialogues\"") ? 1 : 0, 1, 0);
                passed &= Check(report, "save has timestamp", savedJson.Contains("\"lastSavedTimestampUtc\"") ? 1 : 0, 1, 0);

                DateTime nowUtc = DateTime.UtcNow;
                string twoHoursAgo = nowUtc.AddHours(-2).ToString("o", CultureInfo.InvariantCulture);
                string tenHoursAgo = nowUtc.AddHours(-10).ToString("o", CultureInfo.InvariantCulture);
                string oneHourAhead = nowUtc.AddHours(1).ToString("o", CultureInfo.InvariantCulture);

                passed &= Check(
                    report,
                    "offline 2h at 0.5/s",
                    SaveSystem.CalculateOfflineIdleSeconds(twoHoursAgo, nowUtc, 0.5, 8.0),
                    3600,
                    MathTolerance);
                passed &= Check(
                    report,
                    "offline capped at 8h",
                    SaveSystem.CalculateOfflineIdleSeconds(tenHoursAgo, nowUtc, 0.5, 8.0),
                    14400,
                    MathTolerance);
                passed &= Check(
                    report,
                    "future timestamp gives 0",
                    SaveSystem.CalculateOfflineIdleSeconds(oneHourAhead, nowUtc, 0.5, 8.0),
                    0,
                    MathTolerance);
                passed &= Check(
                    report,
                    "zero auto rate gives 0",
                    SaveSystem.CalculateOfflineIdleSeconds(twoHoursAgo, nowUtc, 0.0, 8.0),
                    0,
                    MathTolerance);
                passed &= Check(
                    report,
                    "malformed timestamp gives 0",
                    SaveSystem.CalculateOfflineIdleSeconds("not-a-date", nowUtc, 0.5, 8.0),
                    0,
                    MathTolerance);
            }
            catch (Exception exception)
            {
                passed = false;
                report.AppendLine($"FAIL exception: {exception}");
            }
            finally
            {
                DeleteFile(SaveTestPath);
                DeleteFile(SaveTestPath + ".tmp");
            }

            report.AppendLine(passed ? "RESULT: PASS" : "RESULT: FAIL");
            File.WriteAllText("Logs/stage3_verify.log", report.ToString());
            Debug.Log("[Stage3] Verification " + (passed ? "PASS" : "FAIL"));
            EditorApplication.Exit(passed ? 0 : 1);
        }

        private static UpgradeDefinitionSO LoadDefinition(string assetName)
        {
            return AssetDatabase.LoadAssetAtPath<UpgradeDefinitionSO>($"{DefinitionFolder}/{assetName}.asset");
        }

        private static void DeleteFile(string path)
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }

        private static bool Check(StringBuilder report, string label, double actual, double expected, double tolerance)
        {
            bool isMatch = Math.Abs(actual - expected) <= tolerance;
            string status = isMatch ? "PASS" : "FAIL";
            report.AppendLine(
                $"{status} {label} | actual={actual.ToString("0.#####", CultureInfo.InvariantCulture)} " +
                $"expected={expected.ToString("0.#####", CultureInfo.InvariantCulture)}");
            return isMatch;
        }
    }
}
