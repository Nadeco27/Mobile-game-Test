using System;
using StudioClock.Calendar;
using StudioClock.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StudioClock.EditorTools
{
    /// <summary>
    /// Headless checks for the HUD event banner: effect wording, multi-effect joining,
    /// scene wiring, hidden default state and draw order behind cash popups.
    /// </summary>
    public static class CalendarEventBannerValidation
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainScene.unity";
        private const string CatalogPath =
            "Assets/_Project/ScriptableObjects/CalendarEvents/CalendarEventCatalog.asset";

        [MenuItem("StudioClock/Validate Active Event Banner")]
        public static void Run()
        {
            int exitCode = 0;

            try
            {
                CalendarEventCatalogSO catalog = LoadCatalog();
                ValidateFormatting(catalog);
                ValidateSceneWiring();
                Debug.Log("[Calendar] Active event banner validation passed.");
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Calendar] Active event banner validation failed: {exception}");
                exitCode = 1;
            }
            finally
            {
                EditorApplication.Exit(exitCode);
            }
        }

        private static CalendarEventCatalogSO LoadCatalog()
        {
            CalendarEventCatalogSO catalog =
                AssetDatabase.LoadAssetAtPath<CalendarEventCatalogSO>(CatalogPath);
            if (catalog == null)
            {
                throw new InvalidOperationException($"Event catalog missing at {CatalogPath}.");
            }

            return catalog;
        }

        private static void ValidateFormatting(CalendarEventCatalogSO catalog)
        {
            ExpectEqual(
                ActiveEventBanner.FormatEffects(catalog.FindById("event_bonus_season")),
                "+8% gold output");

            CalendarEventDefinitionSO renovation = catalog.FindById("event_office_renovation");
            Expect(renovation != null && renovation.Effects.Count >= 2, "Office Renovation effects missing.");

            string combined = ActiveEventBanner.FormatEffects(renovation);
            Expect(combined.Contains("·"), "Multiple effects must be joined on one line.");
            Expect(
                combined.Contains(CalendarOverlayController.FormatEffect(renovation.Effects[0])),
                "The first effect must survive the join.");
            Expect(
                combined.Contains(CalendarOverlayController.FormatEffect(renovation.Effects[1])),
                "The second effect must survive the join.");

            ExpectEqual(
                ActiveEventBanner.FormatEffects(null),
                string.Empty);

            Debug.Log("[Calendar] Active event banner formatting verified (single and multi-effect).");
        }

        private static void ValidateSceneWiring()
        {
            Scene scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            GameObject hud = GameObject.Find("Hud");
            Transform bannerTransform = hud != null ? hud.transform.Find("ActiveEventBanner") : null;
            if (bannerTransform == null)
            {
                throw new InvalidOperationException("Hud/ActiveEventBanner missing; run Build Active Event Banner.");
            }

            ActiveEventBanner banner = bannerTransform.GetComponent<ActiveEventBanner>();
            if (banner == null)
            {
                throw new InvalidOperationException("Hud/ActiveEventBanner has no ActiveEventBanner component.");
            }

            SerializedObject serialized = new SerializedObject(banner);
            ExpectReference(serialized, "_effectController");
            ExpectReference(serialized, "_cardRoot");
            ExpectReference(serialized, "_nameText");
            ExpectReference(serialized, "_effectText");

            GameObject card = serialized.FindProperty("_cardRoot").objectReferenceValue as GameObject;
            if (card == null || card.activeSelf)
            {
                throw new InvalidOperationException("The event card must start hidden with no active event.");
            }

            Transform feedbackAnchor = hud.transform.Find("FeedbackAnchor");
            if (feedbackAnchor != null &&
                bannerTransform.GetSiblingIndex() >= feedbackAnchor.GetSiblingIndex())
            {
                throw new InvalidOperationException("Event banner must draw behind floating cash popups.");
            }

            Debug.Log("[Calendar] Active event banner wiring verified (hidden card, popup draw order).");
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

        private static void ExpectEqual(string actual, string expected)
        {
            if (actual != expected)
            {
                throw new InvalidOperationException($"Expected '{expected}', got '{actual}'.");
            }
        }
    }
}
