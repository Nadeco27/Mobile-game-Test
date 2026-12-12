using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using StudioClock.Calendar;
using StudioClock.Core;
using StudioClock.Data;
using StudioClock.Dialogue;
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
    /// Headless play-mode probe for dialogue rewards: locked calendar/upgrade before the unlock,
    /// cash + level + feature grants, the celebration panel, the completion hold and the empty case.
    /// </summary>
    [InitializeOnLoad]
    public static class DialogueRewardRuntimeCheck
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainScene.unity";
        private const string ReportPath = "Logs/dialogue_reward_runtime_check.log";
        private const string ActiveKey = "StudioClock.RewardCheck.Active";
        private const string StepKey = "StudioClock.RewardCheck.Step";
        private const string WaitKey = "StudioClock.RewardCheck.Wait";
        private const string SaveBackupKey = "StudioClock.RewardCheck.SaveBackup";
        private const string StartKey = "StudioClock.RewardCheck.Start";

        private const double ProbeCash = 12345.0;
        private const int ProbeLevels = 2;

        private static readonly StringBuilder Report = new StringBuilder();
        private static bool _hooked;

        private static DialogueSequenceSO _rewardSequence;
        private static DialogueSequenceSO _emptySequence;

        static DialogueRewardRuntimeCheck()
        {
            if (SessionState.GetBool(ActiveKey, false))
            {
                Hook();
            }
        }

        [MenuItem("StudioClock/Run Dialogue Reward Runtime Check")]
        public static void RunFromMenu()
        {
            Run();
        }

        public static void Run()
        {
            string livePath = Path.Combine(Application.persistentDataPath, "clockidle_save.json");
            SessionState.SetString(
                SaveBackupKey,
                File.Exists(livePath) ? File.ReadAllText(livePath) : "__NONE__");

            Directory.CreateDirectory("Logs");
            Report.Clear();
            Report.AppendLine("Dialogue reward runtime check");
            File.WriteAllText(ReportPath, Report.ToString());

            SessionState.SetBool(ActiveKey, true);
            SessionState.SetInt(StepKey, 0);
            SessionState.SetInt(WaitKey, 0);
            SessionState.SetFloat(StartKey, Time.realtimeSinceStartup);

            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Hook();
            EditorApplication.EnterPlaymode();
        }

        private static void Hook()
        {
            if (_hooked)
            {
                return;
            }

            _hooked = true;
            if (Report.Length == 0 && File.Exists(ReportPath))
            {
                Report.Append(File.ReadAllText(ReportPath));
            }

            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += HandlePlayModeChanged;
        }

        private static void Unhook()
        {
            if (!_hooked)
            {
                return;
            }

            _hooked = false;
            EditorApplication.update -= Tick;
            EditorApplication.playModeStateChanged -= HandlePlayModeChanged;
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying)
            {
                return;
            }

            float started = SessionState.GetFloat(StartKey, 0f);
            if (Time.realtimeSinceStartup - started > 120f)
            {
                Fail("Timed out before the reward flow finished.");
                Finish();
                return;
            }

            int wait = SessionState.GetInt(WaitKey, 0);
            if (wait > 0)
            {
                SessionState.SetInt(WaitKey, wait - 1);
                return;
            }

            DialogueRewardPanel panel = UnityEngine.Object.FindFirstObjectByType<DialogueRewardPanel>(
                FindObjectsInactive.Include);
            DialogueDirector director = UnityEngine.Object.FindFirstObjectByType<DialogueDirector>(
                FindObjectsInactive.Include);
            if (panel == null || director == null)
            {
                return;
            }

            int step = SessionState.GetInt(StepKey, 0);
            switch (step)
            {
                case 0:
                    Prepare(director);
                    break;

                case 1:
                    VerifyLockedState();
                    break;

                case 2:
                    VerifyRewards(panel, director);
                    break;

                case 3:
                    ClosePanelAndVerifyResume(panel, director);
                    break;

                case 4:
                    VerifyEmptyDialogue(panel, director);
                    break;

                default:
                    Finish();
                    break;
            }
        }

        private static void Prepare(DialogueDirector director)
        {
            ClockEconomyManager economy = UnityEngine.Object.FindFirstObjectByType<ClockEconomyManager>();
            SaveSystem save = UnityEngine.Object.FindFirstObjectByType<SaveSystem>();
            UpgradeManager upgrades = UnityEngine.Object.FindFirstObjectByType<UpgradeManager>();
            IdleRewardPanel idle = UnityEngine.Object.FindFirstObjectByType<IdleRewardPanel>(
                FindObjectsInactive.Include);

            if (economy == null || save == null || upgrades == null)
            {
                Fail("Core managers missing in play mode.");
                Finish();
                return;
            }

            if (idle != null && idle.IsOpen)
            {
                idle.Close();
            }

            save.WipeSave();
            upgrades.RestoreLevels(new List<UpgradeLevelEntry>());
            economy.RestoreState(0.0, 0.0);

            if (director.IsPlaying)
            {
                director.StopActiveDialogue();
            }

            // Silence every authored threshold set so only the probe conversations play.
            foreach (DialogueSequenceSO sequence in director.Sequences)
            {
                if (sequence != null)
                {
                    save.MarkDialogueSeen(sequence.DialogueId);
                }
            }

            Pass("Prepared a fresh save with every feature locked.");
            SessionState.SetInt(StepKey, 1);
            SessionState.SetInt(WaitKey, 3);
        }

        private static void VerifyLockedState()
        {
            SaveSystem save = UnityEngine.Object.FindFirstObjectByType<SaveSystem>();
            UpgradeManager upgrades = UnityEngine.Object.FindFirstObjectByType<UpgradeManager>();
            CalendarScheduler scheduler = UnityEngine.Object.FindFirstObjectByType<CalendarScheduler>();
            CalendarOverlayController calendar =
                UnityEngine.Object.FindFirstObjectByType<CalendarOverlayController>(
                    FindObjectsInactive.Include);
            UpgradeDefinitionSO eventUpgrade = upgrades.Definitions.FirstOrDefault(
                definition => definition != null && definition.UpgradeType == UpgradeType.EventChance);

            Compare("Fresh save has the calendar locked.",
                save.IsFeatureUnlocked(FeatureUnlock.EventsCalendar), false);
            Compare("Calendar launcher starts locked.",
                calendar != null && calendar.IsFeatureLocked, true);
            Compare("Event chance upgrade starts locked.",
                eventUpgrade != null && upgrades.IsUpgradeLocked(eventUpgrade), true);
            Compare("Locked event chance upgrade cannot be bought.",
                eventUpgrade != null && upgrades.TryPurchase(eventUpgrade), false);
            Compare("Scheduler does not roll while the calendar is locked.",
                scheduler != null &&
                scheduler.Tick(DateTime.UtcNow.AddHours(1)) == 0,
                true);
            if (scheduler != null)
            {
                scheduler.RestoreState(
                    new List<ScheduledCalendarEvent>
                    {
                        new ScheduledCalendarEvent
                        {
                            dayIndex = scheduler.CurrentDayIndex,
                            roll = 0,
                            eventId = "probe"
                        }
                    },
                    DateTime.UtcNow.ToString("o"));
                Compare("Locked calendar drops events saved before the lock.",
                    scheduler.Schedule.Count == 0, true);
            }

            PlayProbeDialogue(withRewards: true);
            SessionState.SetInt(StepKey, 2);
            SessionState.SetInt(WaitKey, 2);
        }

        private static void VerifyRewards(DialogueRewardPanel panel, DialogueDirector director)
        {
            ClockEconomyManager economy = UnityEngine.Object.FindFirstObjectByType<ClockEconomyManager>();
            SaveSystem save = UnityEngine.Object.FindFirstObjectByType<SaveSystem>();
            UpgradeManager upgrades = UnityEngine.Object.FindFirstObjectByType<UpgradeManager>();
            CalendarOverlayController calendar =
                UnityEngine.Object.FindFirstObjectByType<CalendarOverlayController>(
                    FindObjectsInactive.Include);
            UpgradeDefinitionSO clickUpgrade = upgrades.Definitions.FirstOrDefault(
                definition => definition != null && definition.UpgradeType == UpgradeType.ClickPower);

            Compare("Reward panel opened after the dialogue.",
                panel != null && panel.IsOpen, true);
            Compare("Cash reward landed exactly once.",
                Math.Abs(economy.CurrentGold - ProbeCash) < 0.001, true);
            Compare("Upgrade reward added its levels.",
                clickUpgrade != null && upgrades.GetLevel(clickUpgrade) == ProbeLevels, true);
            Compare("Feature unlock persisted.",
                save.IsFeatureUnlocked(FeatureUnlock.EventsCalendar), true);
            Compare("Calendar launcher unlocks immediately.",
                calendar != null && !calendar.IsFeatureLocked, true);
            Compare("Event chance upgrade unlocks immediately.",
                upgrades.IsUpgradeLocked(upgrades.Definitions.FirstOrDefault(
                    definition => definition != null && definition.UpgradeType == UpgradeType.EventChance)),
                false);
            Compare("Dialogue director waits behind the panel.",
                director.IsPlaying, false);

            SessionState.SetInt(StepKey, 3);
            SessionState.SetInt(WaitKey, 2);
        }

        private static void ClosePanelAndVerifyResume(
            DialogueRewardPanel panel,
            DialogueDirector director)
        {
            ClockEconomyManager economy = UnityEngine.Object.FindFirstObjectByType<ClockEconomyManager>();
            UpgradeManager upgrades = UnityEngine.Object.FindFirstObjectByType<UpgradeManager>();
            Button continueButton = GetPrivate<Button>(panel, "_continueButton");

            if (continueButton == null)
            {
                Fail("Reward Continue button is not wired.");
                Finish();
                return;
            }

            continueButton.onClick.Invoke();

            Compare("Continue closes the reward panel.", panel.IsOpen, false);
            Compare("Economy resumes after the panel.",
                economy.IsPassiveProgressionEnabled, true);
            Compare("Upgrades resume after the panel.",
                upgrades.IsProgressionPaused, false);

            _emptySequence = CreateSequence("reward_probe_empty", withRewards: false);
            director.PlaySequenceNow(_emptySequence);
            director.AdvanceActiveDialogue();

            Compare("Dialogue without rewards shows no panel.", panel.IsOpen, false);
            Pass("Empty reward list produced no panel.");

            SessionState.SetInt(StepKey, 4);
            SessionState.SetInt(WaitKey, 2);
        }

        private static void VerifyEmptyDialogue(DialogueRewardPanel panel, DialogueDirector director)
        {
            SaveSystem save = UnityEngine.Object.FindFirstObjectByType<SaveSystem>();

            Compare("Empty dialogue still completed.", director.IsPlaying, false);
            Compare("Empty dialogue left the panel closed.", panel.IsOpen, false);

            try
            {
                string json = File.ReadAllText(save.SavePath);
                Compare("Save file stores the unlocked feature.",
                    json.Contains("\"events_calendar\""), true);
            }
            catch (Exception exception)
            {
                Fail($"Could not read save file: {exception.Message}");
            }

            CleanupProbeSequences();
            Finish();
        }

        private static void PlayProbeDialogue(bool withRewards)
        {
            DialogueDirector director = UnityEngine.Object.FindFirstObjectByType<DialogueDirector>();
            _rewardSequence = CreateSequence("reward_probe", withRewards);
            director.PlaySequenceNow(_rewardSequence);
            director.AdvanceActiveDialogue();
        }

        private static DialogueSequenceSO CreateSequence(string id, bool withRewards)
        {
            DialogueSequenceSO sequence = ScriptableObject.CreateInstance<DialogueSequenceSO>();
            SetField(sequence, "_dialogueId", id);
            SetField(sequence, "_triggerCash", 0.0);
            SetField(sequence, "_playsOnlyWhenTriggered", true);

            DialogueLine line = new DialogueLine();
            SetField(line, "_speaker", "Boss");
            SetField(line, "_text", "Probe line.");
            SetField(sequence, "_lines", new List<DialogueLine> { line });

            List<DialogueReward> rewards = new List<DialogueReward>();
            if (withRewards)
            {
                rewards.Add(CreateReward(DialogueRewardType.Cash));
                rewards.Add(CreateReward(DialogueRewardType.UpgradeLevels));
                rewards.Add(CreateReward(DialogueRewardType.UnlockFeature));
            }

            SetField(sequence, "_rewards", rewards);
            return sequence;
        }

        private static DialogueReward CreateReward(DialogueRewardType type)
        {
            UpgradeManager upgrades = UnityEngine.Object.FindFirstObjectByType<UpgradeManager>();
            DialogueReward reward = new DialogueReward();
            SetField(reward, "_type", type);

            switch (type)
            {
                case DialogueRewardType.Cash:
                    SetField(reward, "_cashAmount", ProbeCash);
                    break;

                case DialogueRewardType.UpgradeLevels:
                    SetField(reward, "_upgrade", upgrades.Definitions.FirstOrDefault(
                        definition => definition != null && definition.UpgradeType == UpgradeType.ClickPower));
                    SetField(reward, "_upgradeLevels", ProbeLevels);
                    break;

                case DialogueRewardType.UnlockFeature:
                    SetField(reward, "_feature", FeatureUnlock.EventsCalendar);
                    break;
            }

            return reward;
        }

        private static void CleanupProbeSequences()
        {
            if (_rewardSequence != null)
            {
                UnityEngine.Object.Destroy(_rewardSequence);
                _rewardSequence = null;
            }

            if (_emptySequence != null)
            {
                UnityEngine.Object.Destroy(_emptySequence);
                _emptySequence = null;
            }
        }

        private static void Compare(string label, bool actual, bool expected)
        {
            if (actual == expected)
            {
                Pass(label);
            }
            else
            {
                Fail($"{label} Expected {expected}, got {actual}.");
            }
        }

        private static void Pass(string message)
        {
            Report.AppendLine($"PASS {message}");
            File.WriteAllText(ReportPath, Report.ToString());
        }

        private static void Fail(string message)
        {
            Report.AppendLine($"FAIL {message}");
            File.WriteAllText(ReportPath, Report.ToString());
        }

        private static void Finish()
        {
            SessionState.SetInt(StepKey, -1);
            EditorApplication.ExitPlaymode();
        }

        private static void HandlePlayModeChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredEditMode)
            {
                return;
            }

            if (!SessionState.GetBool(ActiveKey, false))
            {
                return;
            }

            CleanupProbeSequences();
            RestoreLiveSave();

            Report.AppendLine(
                Report.ToString().Contains("FAIL") ? "RESULT FAIL" : "RESULT PASS");
            File.WriteAllText(ReportPath, Report.ToString());

            SessionState.SetBool(ActiveKey, false);
            Unhook();

            int exitCode = Report.ToString().Contains("FAIL") ? 1 : 0;
            EditorApplication.Exit(exitCode);
        }

        private static void RestoreLiveSave()
        {
            string livePath = Path.Combine(Application.persistentDataPath, "clockidle_save.json");
            string backup = SessionState.GetString(SaveBackupKey, "__NONE__");
            try
            {
                if (backup == "__NONE__")
                {
                    if (File.Exists(livePath))
                    {
                        File.Delete(livePath);
                    }
                }
                else
                {
                    File.WriteAllText(livePath, backup);
                }
            }
            catch (Exception exception)
            {
                Report.AppendLine($"WARN save restore failed: {exception.Message}");
            }
        }

        private static void SetField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.NonPublic | BindingFlags.Instance);
            if (field == null)
            {
                throw new MissingFieldException(target.GetType().Name, fieldName);
            }

            field.SetValue(target, value);
        }

        private static T GetPrivate<T>(object target, string fieldName) where T : class
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.NonPublic | BindingFlags.Instance);
            return field?.GetValue(target) as T;
        }
    }
}
