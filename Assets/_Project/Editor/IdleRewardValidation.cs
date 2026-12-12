using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using EasyTextEffects;
using EasyTextEffects.Effects;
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
    /// Headless acceptance check for the idle reward panel: scene wiring, title effects, icon
    /// import, pending reward persistence and claim-only payout.
    /// </summary>
    public static class IdleRewardValidation
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainScene.unity";
        private const string ClockSpritePath = "Assets/_Project/Art/Sprites/Clock.png";
        private const string CashSpritePath = "Assets/_Project/Art/Sprites/Cash.png";
        private const string WaveEffectPath = "Assets/Samples/Easy Text Effects/Effects/Move_Wave.asset";
        private const string RainbowEffectPath = "Assets/_Project/Effects/Color_Rainbow.asset";
        private const string DefinitionFolder = "Assets/_Project/ScriptableObjects";
        private const string SaveTestPath = "Logs/idle_reward_save_test.json";
        private const double MathTolerance = 0.0001;

        public static void Run()
        {
            StringBuilder report = new StringBuilder();
            bool passed = true;

            try
            {
                passed &= ValidateScene(report);
                passed &= ValidatePersistence(report);
                passed &= ValidateFormatting(report);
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
            File.WriteAllText("Logs/idle_reward_verify.log", report.ToString());
            Debug.Log("[IdleReward] Validation " + (passed ? "PASS" : "FAIL"));
            EditorApplication.Exit(passed ? 0 : 1);
        }

        private static bool ValidateScene(StringBuilder report)
        {
            bool passed = true;
            Scene scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            GameObject uiRootObject = GameObject.Find("UIRoot");
            passed &= Check(report, "UIRoot exists", uiRootObject != null);
            if (uiRootObject == null)
            {
                return false;
            }

            Transform overlay = uiRootObject.transform.Find("IdleRewardOverlay");
            passed &= Check(report, "idle overlay exists", overlay != null);
            if (overlay == null)
            {
                return false;
            }

            bool onlyModalsAbove = true;
            for (int index = overlay.GetSiblingIndex() + 1;
                 index < uiRootObject.transform.childCount;
                 index++)
            {
                string name = uiRootObject.transform.GetChild(index).name;
                if (name != "StoryCompletionOverlay" && name != "DialogueRewardOverlay")
                {
                    onlyModalsAbove = false;
                    break;
                }
            }

            passed &= Check(
                report,
                "idle overlay sits above calendar and behind modal panels",
                onlyModalsAbove);

            CanvasGroup canvasGroup = overlay.GetComponent<CanvasGroup>();
            passed &= Check(report, "canvas group exists", canvasGroup != null);
            if (canvasGroup != null)
            {
                passed &= Check(report, "overlay starts hidden", canvasGroup.alpha <= 0.001f);
                passed &= Check(report, "overlay ignores input while hidden", !canvasGroup.interactable);
                passed &= Check(report, "overlay blocks no rays while hidden", !canvasGroup.blocksRaycasts);
            }

            IdleRewardPanel panel = overlay.GetComponent<IdleRewardPanel>();
            passed &= Check(report, "panel controller exists", panel != null);
            if (panel == null)
            {
                return false;
            }

            SerializedObject serializedPanel = new SerializedObject(panel);
            SaveSystem saveSystem = UnityEngine.Object.FindFirstObjectByType<SaveSystem>(
                FindObjectsInactive.Include);
            passed &= Check(
                report,
                "panel wired to SaveSystem",
                serializedPanel.FindProperty("_saveSystem").objectReferenceValue == saveSystem);

            Transform confettiRoot = overlay.Find("ConfettiRoot");
            Transform panelRoot = overlay.Find("Panel");
            passed &= Check(report, "confetti root exists", confettiRoot != null);
            passed &= Check(report, "panel body exists", panelRoot != null);
            if (confettiRoot == null || panelRoot == null)
            {
                return false;
            }

            passed &= Check(
                report,
                "confetti renders behind panel",
                confettiRoot.GetSiblingIndex() < panelRoot.GetSiblingIndex());
            passed &= Check(
                report,
                "confetti root wired",
                serializedPanel.FindProperty("_confettiRoot").objectReferenceValue ==
                confettiRoot.GetComponent<RectTransform>());

            Sprite cashSprite = AssetDatabase.LoadAssetAtPath<Sprite>(CashSpritePath);
            Sprite clockSprite = AssetDatabase.LoadAssetAtPath<Sprite>(ClockSpritePath);
            passed &= Check(report, "cash sprite loads", cashSprite != null);
            passed &= Check(report, "clock sprite loads", clockSprite != null);
            passed &= Check(
                report,
                "panel time icon uses Clock.png",
                serializedPanel.FindProperty("_timeIcon").objectReferenceValue == clockSprite);
            passed &= Check(
                report,
                "cash card icon uses Cash.png",
                GetImage(panelRoot, "Cards/CashCard/Icon")?.sprite == cashSprite);
            passed &= Check(
                report,
                "time card icon uses Clock.png",
                GetImage(panelRoot, "Cards/TimeCard/Icon")?.sprite == clockSprite);

            Image cashIcon = GetImage(panelRoot, "Cards/CashCard/Icon");
            Image timeIcon = GetImage(panelRoot, "Cards/TimeCard/Icon");
            passed &= Check(
                report,
                "card icons keep aspect and skip rays",
                cashIcon != null && timeIcon != null &&
                cashIcon.preserveAspect && timeIcon.preserveAspect &&
                !cashIcon.raycastTarget && !timeIcon.raycastTarget);

            passed &= Check(
                report,
                "away text uses W95F",
                GetText(panelRoot, "AwayText")?.font == LoadFont());
            passed &= Check(
                report,
                "cash amount text uses W95F",
                GetText(panelRoot, "Cards/CashCard/Amount")?.font == LoadFont());
            passed &= Check(
                report,
                "time amount text uses W95F",
                GetText(panelRoot, "Cards/TimeCard/Amount")?.font == LoadFont());

            Button claimButton = panelRoot.Find("ClaimButton")?.GetComponent<Button>();
            passed &= Check(report, "claim button exists", claimButton != null);
            passed &= Check(
                report,
                "claim button wired",
                claimButton != null &&
                serializedPanel.FindProperty("_claimButton").objectReferenceValue == claimButton);
            passed &= Check(
                report,
                "claim button target graphic set",
                claimButton != null && claimButton.targetGraphic != null);
            passed &= Check(
                report,
                "claim label exists",
                GetText(panelRoot, "ClaimButton/ClaimLabel") != null);

            passed &= Check(
                report,
                "panel title uses gold colour",
                GetText(panelRoot, "TitleText")?.color == new Color32(255, 200, 92, 255));

            passed &= ValidateTitleEffects(report, panelRoot);
            passed &= ValidateClockImport(report, clockSprite);
            return passed;
        }

        private static bool ValidateTitleEffects(StringBuilder report, Transform panelRoot)
        {
            bool passed = true;
            TMP_Text title = GetText(panelRoot, "TitleText");
            TextEffect effect = panelRoot.Find("TitleText")?.GetComponent<TextEffect>();
            passed &= Check(report, "title TextEffect exists", title != null && effect != null);
            if (title == null || effect == null)
            {
                return false;
            }

            SerializedObject serialized = new SerializedObject(effect);
            passed &= Check(
                report,
                "TextEffect targets the title",
                serialized.FindProperty("text").objectReferenceValue == title);
            passed &= Check(
                report,
                "title effect updates at 60 fps",
                serialized.FindProperty("updatesPerSecond").intValue == 60);

            SerializedProperty globals = serialized.FindProperty("globalEffects");
            passed &= Check(report, "title has two global effects", globals.arraySize == 2);
            if (globals.arraySize != 2)
            {
                return false;
            }

            TextEffectInstance wave = AssetDatabase.LoadAssetAtPath<TextEffectInstance>(WaveEffectPath);
            TextEffectInstance rainbow =
                AssetDatabase.LoadAssetAtPath<TextEffectInstance>(RainbowEffectPath);
            passed &= Check(report, "wave effect loads", wave != null);
            passed &= Check(report, "rainbow effect loads", rainbow != null);

            passed &= Check(
                report,
                "wave runs on start",
                globals.GetArrayElementAtIndex(0).FindPropertyRelative("effect").objectReferenceValue == wave);
            passed &= Check(
                report,
                "rainbow runs on start",
                globals.GetArrayElementAtIndex(1).FindPropertyRelative("effect").objectReferenceValue == rainbow);

            SerializedObject serializedRainbow = new SerializedObject(rainbow);
            passed &= Check(
                report,
                "rainbow has six colour keys",
                serializedRainbow.FindProperty("gradient").FindPropertyRelative("m_NumColorKeys").intValue == 6);

            return passed;
        }

        private static bool ValidateClockImport(StringBuilder report, Sprite clockSprite)
        {
            bool passed = true;
            passed &= Check(report, "clock sprite is 64 px", clockSprite != null && clockSprite.rect.width == 64f);
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(ClockSpritePath);
            passed &= Check(report, "clock texture loads", texture != null);
            if (texture != null)
            {
                passed &= Check(report, "clock texture is 64 px", texture.width == 64 && texture.height == 64);
                passed &= Check(report, "clock texture uses point filtering", texture.filterMode == FilterMode.Point);
            }

            return passed;
        }

        private static bool ValidatePersistence(StringBuilder report)
        {
            bool passed = true;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            UpgradeDefinitionSO clickDefinition = LoadDefinition("SO_Upgrade_ClickPower");
            UpgradeDefinitionSO autoDefinition = LoadDefinition("SO_Upgrade_AutoSecond");
            UpgradeDefinitionSO goldDefinition = LoadDefinition("SO_Upgrade_GoldMultiplier");
            passed &= Check(
                report,
                "upgrade definitions load",
                clickDefinition != null && autoDefinition != null && goldDefinition != null);
            if (clickDefinition == null || autoDefinition == null || goldDefinition == null)
            {
                return false;
            }

            ClockEconomyManager economy = new GameObject("IdleEconomy").AddComponent<ClockEconomyManager>();
            economy.SetPassiveProgressionEnabled(false);

            UpgradeManager upgrades = new GameObject("IdleUpgrades").AddComponent<UpgradeManager>();
            upgrades.Initialize(
                economy,
                new List<UpgradeDefinitionSO> { clickDefinition, autoDefinition, goldDefinition });

            SaveSystem saveSystem = new GameObject("IdleSave").AddComponent<SaveSystem>();
            saveSystem.Initialize(economy, upgrades, SaveTestPath);

            DateTime now = DateTime.UtcNow;
            SaveData data = new SaveData
            {
                version = 4,
                totalSeconds = 100.7,
                currentGold = 10.0,
                lastSavedTimestampUtc = now.AddHours(-2).ToString("o", CultureInfo.InvariantCulture),
                pendingIdleSeconds = 0.5,
                pendingIdleGold = 3.0,
                pendingAwaySeconds = 10.0,
                upgrades = new List<UpgradeLevelEntry>
                {
                    new UpgradeLevelEntry { upgradeId = autoDefinition.UpgradeId, level = 3 },
                    new UpgradeLevelEntry { upgradeId = goldDefinition.UpgradeId, level = 2 }
                }
            };

            Directory.CreateDirectory("Logs");
            File.WriteAllText(SaveTestPath, JsonUtility.ToJson(data, true));

            saveSystem.LoadGame();
            double autoRate = upgrades.AutoSecondsPerSecond;
            double awaySeconds = SaveSystem.CalculateOfflineAwaySeconds(
                data.lastSavedTimestampUtc,
                now,
                8.0);
            double offlineSeconds = awaySeconds * autoRate;
            double expectedSeconds = 0.5 + offlineSeconds;
            double startWhole = Math.Floor(100.7 + 0.5);
            double endWhole = Math.Floor(100.7 + 0.5 + offlineSeconds);
            double expectedGold = 3.0 + Math.Max(0.0, endWhole - startWhole) * economy.IdleGoldPerSecond;

            passed &= Check(report, "offline rate is positive", autoRate > 0.0);
            passed &= Check(report, "pending reward detected", saveSystem.HasPendingIdleReward);
            passed &= Check(
                report,
                "load does not auto-grant time",
                economy.TotalSeconds,
                100.7,
                MathTolerance);
            passed &= Check(
                report,
                "load does not auto-grant gold",
                economy.CurrentGold,
                10.0,
                MathTolerance);
            passed &= Check(
                report,
                "pending seconds accumulate",
                saveSystem.PendingIdleSeconds,
                expectedSeconds,
                0.5);
            passed &= Check(
                report,
                "pending gold priced once",
                saveSystem.PendingIdleGold,
                expectedGold,
                0.5);
            passed &= Check(
                report,
                "away window recorded",
                saveSystem.PendingAwaySeconds,
                10.0 + 7200.0,
                1.0);

            double pendingSeconds = saveSystem.PendingIdleSeconds;
            double pendingGold = saveSystem.PendingIdleGold;
            passed &= Check(report, "claim succeeds", saveSystem.ClaimPendingIdleReward());
            passed &= Check(
                report,
                "claim credits pending time",
                economy.TotalSeconds,
                100.7 + pendingSeconds,
                0.001);
            passed &= Check(
                report,
                "claim credits pending gold",
                economy.CurrentGold,
                10.0 + pendingGold,
                0.001);
            passed &= Check(report, "pending cleared after claim", !saveSystem.HasPendingIdleReward);
            passed &= Check(report, "second claim is rejected", !saveSystem.ClaimPendingIdleReward());

            ClockEconomyManager rewardEconomy =
                new GameObject("IdleRewardEconomy").AddComponent<ClockEconomyManager>();
            rewardEconomy.SetPassiveProgressionEnabled(false);
            rewardEconomy.RestoreState(5.2, 0.0);
            rewardEconomy.ApplyIdleReward(10.2, 25.0);
            rewardEconomy.AdvanceTime(0.3);
            passed &= Check(
                report,
                "reward time is not resold",
                rewardEconomy.CurrentGold,
                25.0,
                MathTolerance);

            string savedJson = File.ReadAllText(SaveTestPath);
            passed &= Check(
                report,
                "save stores pending fields",
                savedJson.Contains("\"pendingIdleSeconds\"") &&
                savedJson.Contains("\"pendingIdleGold\"") &&
                savedJson.Contains("\"pendingAwaySeconds\""));

            SaveSystem reloaded = new GameObject("IdleSaveReload").AddComponent<SaveSystem>();
            reloaded.Initialize(economy, upgrades, SaveTestPath);
            reloaded.LoadGame();
            passed &= Check(
                report,
                "claimed reward stays claimed",
                reloaded.PendingIdleSeconds < 1.0);

            double twoHours = SaveSystem.CalculateOfflineAwaySeconds(
                now.AddHours(-2).ToString("o", CultureInfo.InvariantCulture),
                now,
                8.0);
            passed &= Check(report, "away math 2h", twoHours, 7200.0, 1.0);
            passed &= Check(
                report,
                "away math capped at 8h",
                SaveSystem.CalculateOfflineAwaySeconds(
                    now.AddHours(-20).ToString("o", CultureInfo.InvariantCulture),
                    now,
                    8.0),
                28800.0,
                MathTolerance);
            passed &= Check(
                report,
                "away math future zero",
                SaveSystem.CalculateOfflineAwaySeconds(
                    now.AddHours(1).ToString("o", CultureInfo.InvariantCulture),
                    now,
                    8.0),
                0.0,
                MathTolerance);
            passed &= Check(
                report,
                "away math malformed zero",
                SaveSystem.CalculateOfflineAwaySeconds("not-a-date", now, 8.0),
                0.0,
                MathTolerance);

            return passed;
        }

        private static bool ValidateFormatting(StringBuilder report)
        {
            bool passed = true;
            passed &= Check(report, "away 59s", IdleRewardPanel.FormatAwayDuration(59), "59s");
            passed &= Check(report, "away 60s", IdleRewardPanel.FormatAwayDuration(60), "1m");
            passed &= Check(report, "away 1h", IdleRewardPanel.FormatAwayDuration(3600), "1h");
            passed &= Check(report, "away 1h30", IdleRewardPanel.FormatAwayDuration(5400), "1h 30m");
            passed &= Check(report, "away 1d", IdleRewardPanel.FormatAwayDuration(86400), "1d");
            passed &= Check(report, "away 1d1h", IdleRewardPanel.FormatAwayDuration(90000), "1d 1h");
            passed &= Check(report, "idle 59s", IdleRewardPanel.FormatIdleTime(59), "00:59");
            passed &= Check(report, "idle 1h", IdleRewardPanel.FormatIdleTime(3600), "01:00:00");
            passed &= Check(report, "idle 1d", IdleRewardPanel.FormatIdleTime(90061), "1d 01:01");
            return passed;
        }

        private static TMP_Text GetText(Transform root, string path)
        {
            Transform child = root.Find(path);
            return child != null ? child.GetComponent<TMP_Text>() : null;
        }

        private static Image GetImage(Transform root, string path)
        {
            Transform child = root.Find(path);
            return child != null ? child.GetComponent<Image>() : null;
        }

        private static TMP_FontAsset LoadFont()
        {
            return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Font/W95F SDF.asset");
        }

        private static UpgradeDefinitionSO LoadDefinition(string assetName)
        {
            return AssetDatabase.LoadAssetAtPath<UpgradeDefinitionSO>(
                $"{DefinitionFolder}/{assetName}.asset");
        }

        private static void DeleteFile(string path)
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }

        private static bool Check(StringBuilder report, string label, bool actual)
        {
            report.AppendLine($"{(actual ? "PASS" : "FAIL")} {label}");
            return actual;
        }

        private static bool Check(StringBuilder report, string label, string actual, string expected)
        {
            bool passed = string.Equals(actual, expected, StringComparison.Ordinal);
            report.AppendLine(
                $"{(passed ? "PASS" : "FAIL")} {label}: '{actual}' (expected '{expected}')");
            return passed;
        }

        private static bool Check(
            StringBuilder report,
            string label,
            double actual,
            double expected,
            double tolerance)
        {
            bool passed = Math.Abs(actual - expected) <= tolerance;
            report.AppendLine(
                $"{(passed ? "PASS" : "FAIL")} {label}: {actual:0.####} (expected {expected:0.####})");
            return passed;
        }
    }
}
