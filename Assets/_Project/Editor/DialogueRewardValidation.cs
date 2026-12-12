using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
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
    /// Static checks for the dialogue reward system: save schema, authored rewards,
    /// calendar/upgrade locking and the generated celebration overlay.
    /// </summary>
    public static class DialogueRewardValidation
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainScene.unity";
        private const string ReportPath = "Logs/dialogue_reward_validation.log";
        private const string FirstRewardDialoguePath =
            "Assets/_Project/ScriptableObjects/Dialogue/SO_Dialogue_01_FirstHundred.asset";

        private static readonly List<string> Failures = new List<string>();
        private static readonly List<string> Passes = new List<string>();

        [MenuItem("StudioClock/Validate Dialogue Rewards")]
        public static void RunFromMenu()
        {
            Execute(false);
        }

        public static void Run()
        {
            Execute(true);
        }

        private static void Execute(bool exitWhenDone)
        {
            Failures.Clear();
            Passes.Clear();

            try
            {
                Scene scene = EditorSceneManager.GetActiveScene();
                if (scene.path != ScenePath)
                {
                    scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                }

                ValidateSaveSchema();
                ValidateApis();
                ValidateAuthoredReward();
                ValidateScene();
            }
            catch (Exception exception)
            {
                Failures.Add($"Validation threw: {exception}");
            }

            WriteReport();
            if (exitWhenDone)
            {
                EditorApplication.Exit(Failures.Count == 0 ? 0 : 1);
            }
        }

        private static void ValidateSaveSchema()
        {
            SaveData data = new SaveData();
            Check(data.version == 7, "SaveData version is 7");
            Check(data.unlockedFeatures != null && data.unlockedFeatures.Count == 0,
                "Fresh saves start with every reward feature locked");

            string json = JsonUtility.ToJson(new SaveData
            {
                unlockedFeatures = new List<string> { FeatureUnlockKeys.EventsCalendar }
            });
            SaveData roundTrip = JsonUtility.FromJson<SaveData>(json);
            Check(roundTrip.unlockedFeatures != null &&
                  roundTrip.unlockedFeatures.Contains(FeatureUnlockKeys.EventsCalendar),
                "SaveData round-trips unlocked features");
        }

        private static void ValidateApis()
        {
            Check(typeof(SaveSystem).GetMethod("IsFeatureUnlocked") != null,
                "SaveSystem can query feature unlocks");
            Check(typeof(SaveSystem).GetMethod("MarkFeatureUnlocked") != null,
                "SaveSystem can persist feature unlocks");
            Check(typeof(SaveSystem).GetEvent("OnFeaturesChanged") != null,
                "SaveSystem reports feature unlock changes");
            Check(typeof(UpgradeManager).GetMethod("AddLevels") != null,
                "UpgradeManager can grant reward levels");
            Check(typeof(UpgradeManager).GetMethod("IsUpgradeLocked") != null,
                "UpgradeManager exposes locked upgrades");
            Check(typeof(ClockEconomyManager).GetMethod("AddGold") != null,
                "Economy can grant a cash reward");
            Check(typeof(DialogueDirector).GetMethod("SetCompletionHold") != null,
                "DialogueDirector can wait for the reward panel");
            Check(typeof(DialogueSequenceSO).GetProperty("HasRewards") != null,
                "DialogueSequenceSO exposes HasRewards");
            Check(FeatureUnlockKeys.ToKey(FeatureUnlock.EventsCalendar) == "events_calendar",
                "Calendar unlock key is stable for saves");
        }

        private static void ValidateAuthoredReward()
        {
            DialogueSequenceSO dialogue =
                AssetDatabase.LoadAssetAtPath<DialogueSequenceSO>(FirstRewardDialoguePath);
            Check(dialogue != null, "First post-intro dialogue asset exists");
            if (dialogue == null)
            {
                return;
            }

            Check(dialogue.DialogueId == "cash_10k",
                "Calendar unlock is authored on cash_10k");
            Check(dialogue.HasRewards, "First post-intro dialogue carries a reward");
            Check(dialogue.Rewards.Any(reward =>
                    reward != null &&
                    reward.IsConfigured &&
                    reward.Type == DialogueRewardType.UnlockFeature &&
                    reward.Feature == FeatureUnlock.EventsCalendar),
                "First post-intro dialogue unlocks the events calendar");
            Check(dialogue.Rewards.Any(reward => reward != null && reward.IconOverride != null),
                "Calendar reward owns a panel icon");
        }

        private static void ValidateScene()
        {
            GameObject uiRootObject = GameObject.Find("UIRoot");
            Check(uiRootObject != null, "UIRoot exists");
            if (uiRootObject != null)
            {
                ValidateRewardOverlay(uiRootObject.transform);
            }

            CalendarOverlayController calendar =
                UnityEngine.Object.FindFirstObjectByType<CalendarOverlayController>(
                    FindObjectsInactive.Include);
            Check(calendar != null, "CalendarOverlayController exists");
            if (calendar != null)
            {
                SerializedObject serialized = new SerializedObject(calendar);
                Check(serialized.FindProperty("_saveSystem").objectReferenceValue is SaveSystem,
                    "Calendar launcher reads the feature lock from SaveSystem");
            }

            StudioClock.Calendar.CalendarScheduler scheduler =
                UnityEngine.Object.FindFirstObjectByType<StudioClock.Calendar.CalendarScheduler>(
                    FindObjectsInactive.Include);
            Check(scheduler != null, "CalendarScheduler exists");
            if (scheduler != null)
            {
                SerializedObject serialized = new SerializedObject(scheduler);
                Check(serialized.FindProperty("_saveSystem").objectReferenceValue is SaveSystem,
                    "Scheduler pauses rolls while the calendar is locked");
            }
        }

        private static void ValidateRewardOverlay(Transform uiRoot)
        {
            Transform overlay = uiRoot.Find("DialogueRewardOverlay");
            Check(overlay != null, "UIRoot/DialogueRewardOverlay exists");
            if (overlay == null)
            {
                return;
            }

            DialogueRewardPanel panel = overlay.GetComponent<DialogueRewardPanel>();
            Check(panel != null, "Overlay has DialogueRewardPanel");

            CanvasGroup canvasGroup = overlay.GetComponent<CanvasGroup>();
            Check(canvasGroup != null && Mathf.Approximately(canvasGroup.alpha, 0f),
                "Reward overlay starts hidden");
            Check(canvasGroup != null && !canvasGroup.blocksRaycasts,
                "Hidden reward overlay does not block input");

            TMP_Text title = overlay.Find("Panel/TitleText")?.GetComponent<TMP_Text>();
            Check(title != null && title.text == "REWARD",
                "Reward title reads REWARD");
            Check(overlay.Find("Panel/TitleText")?.GetComponent<EasyTextEffects.TextEffect>() != null,
                "Reward title has a text effect");
            Check(overlay.Find("Panel/RewardList") != null,
                "Reward panel has a row container");
            Check(overlay.Find("Panel/ContinueButton")?.GetComponent<Button>() != null,
                "Reward panel has a Continue button");

            DialogueRewardService service = overlay.GetComponent<DialogueRewardService>();
            Check(service != null, "Overlay has DialogueRewardService");
            if (service != null)
            {
                SerializedObject serialized = new SerializedObject(service);
                Check(serialized.FindProperty("_dialogueDirector").objectReferenceValue is DialogueDirector,
                    "Reward service listens to dialogue completion");
                Check(serialized.FindProperty("_economyManager").objectReferenceValue is ClockEconomyManager,
                    "Reward service can pay cash");
                Check(serialized.FindProperty("_upgradeManager").objectReferenceValue is UpgradeManager,
                    "Reward service can grant upgrade levels");
                Check(serialized.FindProperty("_saveSystem").objectReferenceValue is SaveSystem,
                    "Reward service persists unlocks");
                Check(serialized.FindProperty("_rewardPanel").objectReferenceValue is DialogueRewardPanel,
                    "Reward service owns the celebration panel");
                Check(serialized.FindProperty("_cashIcon").objectReferenceValue is Sprite,
                    "Cash reward icon is assigned");
                Check(serialized.FindProperty("_calendarIcon").objectReferenceValue is Sprite,
                    "Calendar reward icon is assigned");
            }
        }

        private static void Check(bool condition, string description)
        {
            if (condition)
            {
                Passes.Add(description);
            }
            else
            {
                Failures.Add(description);
            }
        }

        private static void WriteReport()
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine($"Dialogue reward validation: {Passes.Count} passed, {Failures.Count} failed.");
            builder.AppendLine();
            foreach (string pass in Passes)
            {
                builder.AppendLine($"PASS {pass}");
            }

            foreach (string failure in Failures)
            {
                builder.AppendLine($"FAIL {failure}");
            }

            Directory.CreateDirectory("Logs");
            File.WriteAllText(ReportPath, builder.ToString());
            if (Failures.Count == 0)
            {
                Debug.Log($"[DialogueRewardValidation] All {Passes.Count} checks passed.");
            }
            else
            {
                Debug.LogError(
                    $"[DialogueRewardValidation] {Failures.Count} check(s) failed: {string.Join(" | ", Failures)}");
            }
        }
    }
}
