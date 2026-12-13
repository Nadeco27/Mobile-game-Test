using System;
using System.IO;
using System.Reflection;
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
    /// Headless play-mode probe for the debt story: boundary visibility, exact $20M charge,
    /// outro hand-off, completion panel pause/close and persisted endless state.
    /// </summary>
    [InitializeOnLoad]
    public static class StoryRuntimeCheck
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainScene.unity";
        private const string ReportPath = "Logs/story_runtime_check.log";
        private const string ActiveKey = "StudioClock.StoryCheck.Active";
        private const string StepKey = "StudioClock.StoryCheck.Step";
        private const string WaitKey = "StudioClock.StoryCheck.Wait";
        private const string SaveBackupKey = "StudioClock.StoryCheck.SaveBackup";
        private const string StartKey = "StudioClock.StoryCheck.Start";

        private static readonly StringBuilder Report = new StringBuilder();
        private static bool _hooked;

        static StoryRuntimeCheck()
        {
            if (SessionState.GetBool(ActiveKey, false))
            {
                Hook();
            }
        }

        [MenuItem("StudioClock/Run Story Runtime Check")]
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
            Report.AppendLine("Story runtime check");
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
                Fail("Timed out before the story flow finished.");
                Finish();
                return;
            }

            int wait = SessionState.GetInt(WaitKey, 0);
            if (wait > 0)
            {
                SessionState.SetInt(WaitKey, wait - 1);
                return;
            }

            StoryDebtTracker tracker = UnityEngine.Object.FindFirstObjectByType<StoryDebtTracker>(
                FindObjectsInactive.Include);
            if (tracker == null)
            {
                return;
            }

            int step = SessionState.GetInt(StepKey, 0);
            switch (step)
            {
                case 0:
                    Prepare(tracker);
                    break;

                case 1:
                    VerifyBelowTarget(tracker);
                    break;

                case 2:
                    PayDebt(tracker);
                    break;

                case 3:
                    FinishOutro(tracker);
                    break;

                case 30:
                    VerifyCompletionPanel();
                    break;

                case 4:
                    CloseCompletionPanel();
                    break;

                case 5:
                    VerifyEndlessState(tracker);
                    break;

                default:
                    Finish();
                    break;
            }
        }

        private static void Prepare(StoryDebtTracker tracker)
        {
            ClockEconomyManager economy = UnityEngine.Object.FindFirstObjectByType<ClockEconomyManager>();
            SaveSystem save = UnityEngine.Object.FindFirstObjectByType<SaveSystem>();
            DialogueDirector director = UnityEngine.Object.FindFirstObjectByType<DialogueDirector>();
            IdleRewardPanel idle = UnityEngine.Object.FindFirstObjectByType<IdleRewardPanel>(
                FindObjectsInactive.Include);

            if (economy == null || save == null || director == null)
            {
                Fail("Core managers missing in play mode.");
                Finish();
                return;
            }

            if (idle != null && idle.IsOpen)
            {
                idle.Close();
            }

            // Start every run from a fresh story so an already-finished dev save cannot mask failures.
            save.WipeSave();

            if (director.IsPlaying)
            {
                director.StopActiveDialogue();
            }

            // Silence every threshold set so only the explicit outro can reach the view.
            foreach (DialogueSequenceSO sequence in director.Sequences)
            {
                if (sequence != null)
                {
                    save.MarkDialogueSeen(sequence.DialogueId);
                }
            }

            // One dollar short of the debt: the button must stay hidden.
            economy.RestoreState(0.0, StoryDebtTracker.DebtTarget - 1.0);
            Pass("Prepared 1 gold below the debt target.");
            SessionState.SetInt(StepKey, 1);
            SessionState.SetInt(WaitKey, 3);
        }

        private static void VerifyBelowTarget(StoryDebtTracker tracker)
        {
            ClockEconomyManager economy = UnityEngine.Object.FindFirstObjectByType<ClockEconomyManager>();
            Button payButton = GetPrivate<Button>(tracker, "_payButton");
            GameObject content = GetPrivate<GameObject>(tracker, "_content");
            TMP_Text target = GetPrivate<TMP_Text>(tracker, "_targetText");

            Compare("Tracker is visible while the story runs.",
                content != null && content.activeSelf, true);
            Compare("Pay Debt stays hidden below $20M.",
                payButton != null && payButton.gameObject.activeSelf, false);
            Compare("Target label shows $20M only.",
                target != null && target.text == "$20M", true);

            economy.RestoreState(0.0, StoryDebtTracker.DebtTarget);
            Pass("Raised gold to exactly $20M.");
            SessionState.SetInt(StepKey, 2);
            SessionState.SetInt(WaitKey, 3);
        }

        private static void PayDebt(StoryDebtTracker tracker)
        {
            ClockEconomyManager economy = UnityEngine.Object.FindFirstObjectByType<ClockEconomyManager>();
            SaveSystem save = UnityEngine.Object.FindFirstObjectByType<SaveSystem>();
            DialogueDirector director = UnityEngine.Object.FindFirstObjectByType<DialogueDirector>();
            Button payButton = GetPrivate<Button>(tracker, "_payButton");
            GameObject content = GetPrivate<GameObject>(tracker, "_content");

            Compare("Pay Debt appears at exactly $20M.",
                payButton != null && payButton.gameObject.activeSelf, true);
            if (payButton == null)
            {
                Fail("Pay Debt button is not wired.");
                Finish();
                return;
            }

            payButton.onClick.Invoke();

            Compare("Debt charge leaves exactly zero gold.",
                Math.Abs(economy.CurrentGold) < 0.001, true);
            Compare("Paid flag persisted.",
                save.StoryDebtPaid && !save.StoryCompleted, true);
            Compare("Tracker hides after payment.",
                content != null && !content.activeSelf, true);
            Compare("Outro started after payment.",
                director.IsPlaying, true);

            SessionState.SetInt(StepKey, 3);
            SessionState.SetInt(WaitKey, 2);
        }

        private static void FinishOutro(StoryDebtTracker tracker)
        {
            DialogueDirector director = UnityEngine.Object.FindFirstObjectByType<DialogueDirector>();
            DialogueRewardPanel rewardPanel =
                UnityEngine.Object.FindFirstObjectByType<DialogueRewardPanel>(
                    FindObjectsInactive.Include);

            for (int index = 0; index < 24 && director.IsPlaying; index++)
            {
                director.AdvanceActiveDialogue();
            }

            Compare("Outro finished.", director.IsPlaying, false);

            // The debt-paid set now celebrates its cash reward before the completion panel opens.
            if (rewardPanel != null && rewardPanel.IsOpen)
            {
                rewardPanel.Close();
                Pass("Outro reward claimed.");
            }

            SessionState.SetInt(StepKey, 30);
            SessionState.SetInt(WaitKey, 3);
        }

        private static void VerifyCompletionPanel()
        {
            SaveSystem save = UnityEngine.Object.FindFirstObjectByType<SaveSystem>();
            ClockEconomyManager economy = UnityEngine.Object.FindFirstObjectByType<ClockEconomyManager>();
            UpgradeManager upgrades = UnityEngine.Object.FindFirstObjectByType<UpgradeManager>();
            StoryCompletionPanel panel = UnityEngine.Object.FindFirstObjectByType<StoryCompletionPanel>(
                FindObjectsInactive.Include);

            Compare("Completion panel opened.",
                panel != null && panel.IsOpen, true);
            Compare("Story not completed before Continue.",
                save.StoryCompleted, false);
            Compare("Completion panel freezes economy progression.",
                economy.IsPassiveProgressionEnabled, false);
            Compare("Completion panel freezes upgrade ticks.",
                upgrades.IsProgressionPaused, true);

            SessionState.SetInt(StepKey, 4);
            SessionState.SetInt(WaitKey, 2);
        }

        private static void CloseCompletionPanel()
        {
            StoryCompletionPanel panel = UnityEngine.Object.FindFirstObjectByType<StoryCompletionPanel>(
                FindObjectsInactive.Include);
            if (panel == null)
            {
                Fail("Completion panel missing.");
                Finish();
                return;
            }

            Button closeButton = GetPrivate<Button>(panel, "_closeButton");
            if (closeButton == null)
            {
                Fail("Continue button is not wired.");
                Finish();
                return;
            }

            closeButton.onClick.Invoke();
            Pass("Continue button pressed.");
            SessionState.SetInt(StepKey, 5);
            SessionState.SetInt(WaitKey, 3);
        }

        private static void VerifyEndlessState(StoryDebtTracker tracker)
        {
            SaveSystem save = UnityEngine.Object.FindFirstObjectByType<SaveSystem>();
            ClockEconomyManager economy = UnityEngine.Object.FindFirstObjectByType<ClockEconomyManager>();
            UpgradeManager upgrades = UnityEngine.Object.FindFirstObjectByType<UpgradeManager>();
            StoryCompletionPanel panel = UnityEngine.Object.FindFirstObjectByType<StoryCompletionPanel>(
                FindObjectsInactive.Include);
            GameObject content = GetPrivate<GameObject>(tracker, "_content");

            Compare("Completion panel closed.",
                panel != null && !panel.IsOpen, true);
            Compare("Story completed persisted.", save.StoryCompleted, true);
            Compare("Endless mode resumes economy progression.",
                economy.IsPassiveProgressionEnabled, true);
            Compare("Endless mode resumes upgrade ticks.",
                upgrades.IsProgressionPaused, false);
            Compare("Debt tracker stays hidden in endless mode.",
                content != null && !content.activeSelf, true);

            try
            {
                string json = File.ReadAllText(save.SavePath);
                Compare("Save file stores both story flags.",
                    json.Contains("\"storyDebtPaid\": true") &&
                    json.Contains("\"storyCompleted\": true"),
                    true);
            }
            catch (Exception exception)
            {
                Fail($"Could not read save file: {exception.Message}");
            }

            Finish();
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

            Report.AppendLine(
                Report.ToString().Contains("FAIL") ? "RESULT FAIL" : "RESULT PASS");
            File.WriteAllText(ReportPath, Report.ToString());

            SessionState.SetBool(ActiveKey, false);
            Unhook();

            int exitCode = Report.ToString().Contains("FAIL") ? 1 : 0;
            EditorApplication.Exit(exitCode);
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
