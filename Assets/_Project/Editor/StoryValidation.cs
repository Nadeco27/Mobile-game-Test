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
    /// Static checks for the debt story: save migration fields, explicit-only outro asset,
    /// tracker layout and the completion overlay wiring.
    /// </summary>
    public static class StoryValidation
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainScene.unity";
        private const string ReportPath = "Logs/story_validation.log";
        private const string OutroPath = "Assets/_Project/ScriptableObjects/Dialogue/SO_Dialogue_05_DebtPaid.asset";

        private static readonly List<string> Failures = new List<string>();
        private static readonly List<string> Passes = new List<string>();

        [MenuItem("StudioClock/Validate Story Debt")]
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

                ValidateSaveState();
                ValidateDialogueHooks();
                ValidateOutroAsset();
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

        private static void ValidateSaveState()
        {
            SaveData data = new SaveData();
            Check(data.version == 7, "SaveData version is 7");
            Check(!data.storyDebtPaid && !data.storyCompleted,
                "Fresh saves start with the story unfinished");
            Check(data.unlockedFeatures != null && data.unlockedFeatures.Count == 0,
                "Fresh saves start with features locked");

            string json = JsonUtility.ToJson(new SaveData
            {
                storyDebtPaid = true,
                storyCompleted = true
            });
            SaveData roundTrip = JsonUtility.FromJson<SaveData>(json);
            Check(roundTrip.storyDebtPaid && roundTrip.storyCompleted,
                "SaveData round-trips both story flags");
            Check(typeof(SaveSystem).GetProperty("StoryDebtPaid") != null,
                "SaveSystem exposes StoryDebtPaid");
            Check(typeof(SaveSystem).GetProperty("StoryCompleted") != null,
                "SaveSystem exposes StoryCompleted");
            Check(typeof(SaveSystem).GetProperty("IsStoryFinished") != null,
                "SaveSystem exposes IsStoryFinished");
            Check(typeof(SaveSystem).GetMethod("MarkStoryDebtPaid") != null,
                "SaveSystem can mark the debt paid");
            Check(typeof(SaveSystem).GetMethod("MarkStoryCompleted") != null,
                "SaveSystem can mark the story completed");
        }

        private static void ValidateDialogueHooks()
        {
            Check(typeof(DialogueSequenceSO).GetProperty("PlaysOnlyWhenTriggered") != null,
                "DialogueSequenceSO exposes PlaysOnlyWhenTriggered");
            Check(typeof(DialogueDirector).GetEvent("OnSequenceCompleted") != null,
                "DialogueDirector reports sequence completion");
            Check(StoryDebtTracker.DebtTarget.Equals(20_000_000.0),
                "Debt target is exactly $20M");
        }

        private static void ValidateOutroAsset()
        {
            DialogueSequenceSO outro = AssetDatabase.LoadAssetAtPath<DialogueSequenceSO>(OutroPath);
            Check(outro != null, "Debt outro asset exists");
            if (outro == null)
            {
                return;
            }

            Check(outro.DialogueId == "debt_paid", "Outro id is debt_paid");
            Check(outro.PlaysOnlyWhenTriggered,
                "Outro is explicit-only and cannot auto-play from the gold scan");
            Check(outro.Lines.Count >= 6, "Outro has a full conversation");
            Check(outro.Lines.Any(line => line.Speaker == "Boss"),
                "Outro has a Boss line");
            Check(outro.Lines.Any(line => line.Speaker == "You"),
                "Outro has a You line");
        }

        private static void ValidateScene()
        {
            GameObject hudObject = GameObject.Find("Hud");
            Check(hudObject != null, "Hud exists");
            if (hudObject != null)
            {
                ValidateTracker(hudObject.transform);
            }

            GameObject uiRootObject = GameObject.Find("UIRoot");
            Check(uiRootObject != null, "UIRoot exists");
            if (uiRootObject != null)
            {
                ValidateCompletionPanel(uiRootObject.transform);
            }

            ValidateWiring();
        }

        private static void ValidateTracker(Transform hud)
        {
            Transform trackerTransform = hud.Find("DebtTracker");
            Check(trackerTransform != null, "Hud/DebtTracker exists");
            if (trackerTransform == null)
            {
                return;
            }

            StoryDebtTracker tracker = trackerTransform.GetComponent<StoryDebtTracker>();
            Check(tracker != null, "DebtTracker has StoryDebtTracker");
            Check(trackerTransform.GetSiblingIndex() == hud.childCount - 1,
                "DebtTracker draws above the rest of the HUD");

            Transform content = trackerTransform.Find("Content");
            Check(content != null, "DebtTracker has content root");
            Check(content != null && content.gameObject.activeSelf,
                "DebtTracker content starts visible in the authored scene");

            RectTransform fill = trackerTransform.Find("Content/Bar/Fill") as RectTransform;
            Check(fill != null, "Debt bar has a fill");
            if (fill != null)
            {
                Check(Mathf.Approximately(fill.anchorMin.y, 0f) &&
                      Mathf.Approximately(fill.anchorMax.y, 0f),
                    "Debt fill starts empty at the bar bottom");
                Check(Mathf.Approximately(fill.anchorMin.x, 0f) &&
                      Mathf.Approximately(fill.anchorMax.x, 1f),
                    "Debt fill spans the bar width");
            }

            RectTransform bar = trackerTransform.Find("Content/Bar") as RectTransform;
            Check(bar != null, "Debt bar exists");
            if (bar != null)
            {
                Check(bar.rect.height > bar.rect.width,
                    "Debt bar is vertical, not horizontal");
                Check(bar.rect.height >= 600f,
                    "Debt bar spans the clock and cash text height");
            }

            RectTransform targetRect = trackerTransform.Find("Content/TargetText") as RectTransform;
            TMP_Text target = targetRect?.GetComponent<TMP_Text>();
            Check(target != null && target.text == "$20M",
                "Debt label shows the $20M target only");
            Check(targetRect != null && Mathf.Approximately(targetRect.anchorMin.y, 0f),
                "Debt label sits below the bar bottom");

            Transform payButtonTransform = hud.Find("PayDebtButton");
            Check(payButtonTransform != null, "Pay Debt button exists");
            if (payButtonTransform != null)
            {
                Check(payButtonTransform.GetComponent<Button>() != null,
                    "Pay Debt button is clickable");
                Check(!payButtonTransform.gameObject.activeSelf,
                    "Pay Debt button starts hidden");
                RectTransform payButtonRect = payButtonTransform as RectTransform;
                RectTransform bannerRect = hud.Find("ActiveEventBanner") as RectTransform;
                Check(payButtonRect != null && bannerRect != null &&
                      payButtonRect.anchoredPosition.y < bannerRect.anchoredPosition.y,
                    "Pay Debt button sits below the event banner");
                Check(payButtonRect != null && payButtonRect.sizeDelta.x >= 480f &&
                      payButtonRect.sizeDelta.y >= 96f,
                    "Pay Debt button is a wide call to action");
                TMP_Text label = payButtonTransform.Find("Label")?.GetComponent<TMP_Text>();
                Check(label != null && label.text == "Pay Debt",
                    "Debt button label reads Pay Debt");
            }
        }

        private static void ValidateCompletionPanel(Transform uiRoot)
        {
            Transform overlayTransform = uiRoot.Find("StoryCompletionOverlay");
            Check(overlayTransform != null, "UIRoot/StoryCompletionOverlay exists");
            if (overlayTransform == null)
            {
                return;
            }

            StoryCompletionPanel panel = overlayTransform.GetComponent<StoryCompletionPanel>();
            Check(panel != null, "Overlay has StoryCompletionPanel");

            CanvasGroup canvasGroup = overlayTransform.GetComponent<CanvasGroup>();
            Check(canvasGroup != null && Mathf.Approximately(canvasGroup.alpha, 0f),
                "Completion overlay starts hidden");
            Check(canvasGroup != null && !canvasGroup.blocksRaycasts,
                "Hidden completion overlay does not block input");

            TMP_Text title = overlayTransform.Find("Panel/TitleText")?.GetComponent<TMP_Text>();
            Check(title != null && title.text == "Story Completed",
                "Completion title reads Story Completed");
            Check(overlayTransform.Find("Panel/TitleText")?.GetComponent<EasyTextEffects.TextEffect>() != null,
                "Completion title has a text effect");

            TMP_Text body = overlayTransform.Find("Panel/BodyText")?.GetComponent<TMP_Text>();
            Check(body != null && body.text.Length > 0,
                "Completion panel has body copy");
            Check(body != null && body.text.Contains("Endless Mode"),
                "Body copy explains endless mode");

            Button continueButton = overlayTransform.Find("Panel/ContinueButton")?.GetComponent<Button>();
            Check(continueButton != null, "Completion panel has a Continue button");
            TMP_Text continueLabel = overlayTransform
                .Find("Panel/ContinueButton/Label")?.GetComponent<TMP_Text>();
            Check(continueLabel != null && continueLabel.text == "CONTINUE",
                "Continue button label reads CONTINUE");
        }

        private static void ValidateWiring()
        {
            StoryDebtTracker tracker = UnityEngine.Object.FindFirstObjectByType<StoryDebtTracker>(
                FindObjectsInactive.Include);
            if (tracker != null)
            {
                SerializedObject serialized = new SerializedObject(tracker);
                Check(serialized.FindProperty("_economyManager").objectReferenceValue is ClockEconomyManager,
                    "DebtTracker reads the economy");
                Check(serialized.FindProperty("_saveSystem").objectReferenceValue is SaveSystem,
                    "DebtTracker persists through SaveSystem");
                Check(serialized.FindProperty("_dialogueDirector").objectReferenceValue is DialogueDirector,
                    "DebtTracker can start the outro");
                Check(serialized.FindProperty("_outroSequence").objectReferenceValue is DialogueSequenceSO,
                    "DebtTracker has the outro asset");
                Check(serialized.FindProperty("_completionPanel").objectReferenceValue is StoryCompletionPanel,
                    "DebtTracker owns the completion panel");
                Check(serialized.FindProperty("_barFillRect").objectReferenceValue is RectTransform,
                    "DebtTracker animates the bar fill");
                Check(serialized.FindProperty("_targetText").objectReferenceValue is TMP_Text,
                    "DebtTracker owns the target label");
                Check(serialized.FindProperty("_payButton").objectReferenceValue is Button,
                    "DebtTracker owns the Pay Debt button");
            }

            StoryCompletionPanel panel = UnityEngine.Object.FindFirstObjectByType<StoryCompletionPanel>(
                FindObjectsInactive.Include);
            if (panel != null)
            {
                SerializedObject serialized = new SerializedObject(panel);
                Check(serialized.FindProperty("_saveSystem").objectReferenceValue is SaveSystem,
                    "Completion panel writes through SaveSystem");
                Check(serialized.FindProperty("_economyManager").objectReferenceValue is ClockEconomyManager,
                    "Completion panel freezes the economy");
                Check(serialized.FindProperty("_upgradeManager").objectReferenceValue is UpgradeManager,
                    "Completion panel freezes upgrades");
                Check(serialized.FindProperty("_canvasGroup").objectReferenceValue is CanvasGroup,
                    "Completion panel fades its CanvasGroup");
                Check(serialized.FindProperty("_closeButton").objectReferenceValue is Button,
                    "Completion panel has its Continue button wired");
                Check(serialized.FindProperty("_titleEffect").objectReferenceValue != null,
                    "Completion panel has its title effect wired");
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
            builder.AppendLine($"Story validation: {Passes.Count} passed, {Failures.Count} failed.");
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
                Debug.Log($"[StoryValidation] All {Passes.Count} checks passed.");
            }
            else
            {
                Debug.LogError($"[StoryValidation] {Failures.Count} check(s) failed: {string.Join(" | ", Failures)}");
            }
        }
    }
}
