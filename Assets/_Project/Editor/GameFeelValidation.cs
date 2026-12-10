using System;
using StudioClock.Core;
using StudioClock.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace StudioClock.EditorTools
{
    /// <summary>
    /// Headless checks for the game-feel pass: critical-hit popup emphasis and the chrono bank
    /// icon layout, plus the runtime crit flag the popup colour depends on.
    /// </summary>
    public static class GameFeelValidation
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainScene.unity";
        private const string BankSpritePath = "Assets/_Project/Art/Sprites/Bank.png";

        [MenuItem("StudioClock/Validate Game Feel")]
        public static void Run()
        {
            int exitCode = 0;

            try
            {
                ValidateCriticalFlag();
                ValidateSceneWiring();
                Debug.Log("[GameFeel] Validation passed.");
            }
            catch (Exception exception)
            {
                Debug.LogError($"[GameFeel] Validation failed: {exception}");
                exitCode = 1;
            }
            finally
            {
                EditorApplication.Exit(exitCode);
            }
        }

        private static void ValidateCriticalFlag()
        {
            GameObject host = new GameObject("GameFeelCritProbe", typeof(ClockEconomyManager));
            try
            {
                ClockEconomyManager economy = host.GetComponent<ClockEconomyManager>();
                SerializedObject serialized = new SerializedObject(economy);
                serialized.FindProperty("_clickPowerSeconds").doubleValue = 1.0;
                serialized.FindProperty("_goldPerSecond").doubleValue = 1.0;
                serialized.FindProperty("_goldMultiplier").doubleValue = 1.0;
                serialized.FindProperty("_critChancePercent").doubleValue = 100.0;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                economy.RegisterClockClick();
                Expect(economy.LastTapWasCritical, "A forced critical tap must raise the crit flag.");
                Expect(
                    Math.Abs(economy.LastTapGoldValue - ClockEconomyManager.CritMultiplier) < 0.001,
                    "A forced critical tap must pay the crit multiplier.");

                serialized.FindProperty("_critChancePercent").doubleValue = 0.0;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                economy.RegisterClockClick();
                Expect(!economy.LastTapWasCritical, "A non-critical tap must clear the crit flag.");

                Debug.Log("[GameFeel] Critical tap flag verified.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        private static void ValidateSceneWiring()
        {
            Scene scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            ClockHudView hudView =
                UnityEngine.Object.FindFirstObjectByType<ClockHudView>(FindObjectsInactive.Include);
            ChronoBankView bankView =
                UnityEngine.Object.FindFirstObjectByType<ChronoBankView>(FindObjectsInactive.Include);

            if (hudView == null)
            {
                throw new InvalidOperationException("ClockHudView missing from MainScene.");
            }

            if (bankView == null)
            {
                throw new InvalidOperationException("ChronoBankView missing; run Add New Upgrades.");
            }

            SerializedObject hudSerialized = new SerializedObject(hudView);
            ExpectReference(hudSerialized, "_feedbackAnchor");
            ExpectReference(hudSerialized, "_floatingTextPrefab");

            float critScale = hudSerialized.FindProperty("_critFloatingScale").floatValue;
            if (critScale <= 1.0f)
            {
                throw new InvalidOperationException("Critical popups must be larger than normal popups.");
            }

            Color critColor = hudSerialized.FindProperty("_critTextColor").colorValue;
            Color normalColor = FloatingCashPopup.CashTextColor;
            float colorDistance =
                Math.Abs(critColor.r - normalColor.r) +
                Math.Abs(critColor.g - normalColor.g) +
                Math.Abs(critColor.b - normalColor.b);
            if (colorDistance < 0.2f)
            {
                throw new InvalidOperationException("Critical popups must use a distinct colour.");
            }

            SerializedObject bankSerialized = new SerializedObject(bankView);
            ExpectReference(bankSerialized, "_buttonRoot");
            ExpectReference(bankSerialized, "_claimButton");
            ExpectReference(bankSerialized, "_amountText");
            ExpectReference(bankSerialized, "_feedbackAnchor");
            ExpectReference(bankSerialized, "_floatingTextPrefab");

            Button claimButton = bankSerialized.FindProperty("_claimButton").objectReferenceValue as Button;
            TMP_Text amountText = bankSerialized.FindProperty("_amountText").objectReferenceValue as TMP_Text;
            RectTransform feedbackAnchor =
                bankSerialized.FindProperty("_feedbackAnchor").objectReferenceValue as RectTransform;

            if (claimButton == null || amountText == null || feedbackAnchor == null)
            {
                throw new InvalidOperationException("Chrono bank references are incomplete.");
            }

            Image buttonImage = claimButton.GetComponent<Image>();
            Sprite bankSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BankSpritePath);
            if (bankSprite == null)
            {
                throw new InvalidOperationException($"Bank sprite missing at {BankSpritePath}.");
            }

            if (buttonImage == null || buttonImage.sprite != bankSprite)
            {
                throw new InvalidOperationException("Chrono bank claim button must use Bank.png.");
            }

            if (!buttonImage.preserveAspect)
            {
                throw new InvalidOperationException("Chrono bank icon must preserve its aspect ratio.");
            }

            RectTransform amountRect = (RectTransform)amountText.transform;
            if (amountRect.anchorMin.y > 0.01f || amountRect.pivot.y < 0.99f)
            {
                throw new InvalidOperationException("Elapsed seconds must hang below the bank icon.");
            }

            RectTransform claimRect = (RectTransform)claimButton.transform;
            if (feedbackAnchor.parent != claimRect.parent ||
                feedbackAnchor.GetSiblingIndex() <= claimRect.GetSiblingIndex())
            {
                throw new InvalidOperationException("Bank popup anchor must draw above the claim button.");
            }

            Debug.Log("[GameFeel] Scene wiring verified (crit popup, bank icon, seconds label, popup anchor).");
        }

        private static void ExpectReference(SerializedObject serialized, string field)
        {
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null || property.objectReferenceValue == null)
            {
                throw new InvalidOperationException($"Missing reference on {field}.");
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
