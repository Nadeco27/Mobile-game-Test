using System;
using System.Collections.Generic;
using System.Globalization;
using StudioClock.Calendar;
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
    /// Headless checks for the calendar overlay: effect wording, forecast entry collection,
    /// scene wiring and the closed-by-default panel state.
    /// </summary>
    public static class CalendarOverlayValidation
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainScene.unity";
        private const string CatalogPath =
            "Assets/_Project/ScriptableObjects/CalendarEvents/CalendarEventCatalog.asset";

        [MenuItem("StudioClock/Validate Calendar Overlay")]
        public static void Run()
        {
            int exitCode = 0;

            try
            {
                CalendarEventCatalogSO catalog = LoadCatalog();
                ValidateEffectWording(catalog);
                ValidateMonthLabels();
                ValidateForecastEntries(catalog);
                ValidateSceneWiring();
                Debug.Log("[Calendar] Overlay validation passed.");
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Calendar] Overlay validation failed: {exception}");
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

        private static void ValidateEffectWording(CalendarEventCatalogSO catalog)
        {
            ExpectEqual(
                CalendarOverlayController.FormatEffect(FirstEffect(catalog, "event_bonus_season")),
                "+8% gold output");

            ExpectEqual(
                CalendarOverlayController.FormatEffect(FirstEffect(catalog, "event_audit_week")),
                "-3 crit points");

            ExpectEqual(
                CalendarOverlayController.FormatEffect(FirstEffect(catalog, "event_server_outage")),
                "-15% idle speed");

            CalendarEventDefinitionSO renovation = catalog.FindById("event_office_renovation");
            Expect(renovation != null && renovation.Effects.Count >= 2, "Office Renovation effects missing.");
            ExpectEqual(
                CalendarOverlayController.FormatEffect(renovation.Effects[1]),
                "-5% tap power");

            Debug.Log("[Calendar] Overlay effect wording verified (percent, crit points, sign placement).");
        }

        private static void ValidateMonthLabels()
        {
            string[] expected =
            {
                "JAN", "FEB", "MAR", "APR", "MAY", "JUN",
                "JUL", "AUG", "SEP", "OCT", "NOV", "DEC"
            };

            for (int month = 1; month <= 12; month++)
            {
                ExpectEqual(
                    CalendarOverlayController.FormatMonth(new DateTime(2026, month, 1)),
                    expected[month - 1]);
            }

            ExpectEqual(
                CalendarOverlayController.FormatDay(new DateTime(2026, 1, 5)),
                "05");
            ExpectEqual(
                CalendarOverlayController.FormatDay(new DateTime(2026, 12, 17)),
                "17");

            Debug.Log("[Calendar] Launcher labels verified (zero-padded day, JAN-DEC months).");
        }

        private static EventEffectEntry FirstEffect(CalendarEventCatalogSO catalog, string eventId)        {
            CalendarEventDefinitionSO definition = catalog.FindById(eventId);
            if (definition == null || definition.Effects == null || definition.Effects.Count == 0)
            {
                throw new InvalidOperationException($"Event {eventId} has no effects.");
            }

            return definition.Effects[0];
        }

        private static void ValidateForecastEntries(CalendarEventCatalogSO catalog)
        {
            GameObject host = new GameObject("VerifyCalendarOverlay");

            try
            {
                GameCalendar calendar = host.AddComponent<GameCalendar>();
                CalendarScheduler scheduler = host.AddComponent<CalendarScheduler>();
                scheduler.Initialize(calendar, catalog);
                scheduler.RestoreState(
                    new List<ScheduledCalendarEvent>
                    {
                        new ScheduledCalendarEvent
                        {
                            dayIndex = 1,
                            roll = 0,
                            eventId = "event_quarterly_review"
                        },
                        new ScheduledCalendarEvent
                        {
                            dayIndex = 5,
                            roll = 0,
                            eventId = "event_tax_season"
                        }
                    },
                    DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture));

                List<CalendarDayEntry> entries =
                    CalendarOverlayController.CollectEntries(calendar, scheduler, 21);

                Expect(
                    entries.Count == scheduler.ForecastDays,
                    "The overlay list must span exactly the forecast window.");
                Expect(entries[0].DayIndex == 0, "The first row must be today.");
                Expect(entries[0].Definition == null, "Today has no event in this fixture.");
                Expect(
                    entries[0].Date == calendar.GetDateForDayIndex(0),
                    "Row date must come from the game calendar.");

                Expect(
                    entries.Count > 1 && entries[1].DayIndex == 1,
                    "Tomorrow must be the second row.");
                Expect(
                    entries[1].Definition != null &&
                    entries[1].Definition.EventId == "event_quarterly_review",
                    "Tomorrow's row must resolve the scheduled event.");

                bool containsDayFive = false;
                foreach (CalendarDayEntry entry in entries)
                {
                    if (entry.DayIndex == 5)
                    {
                        containsDayFive = true;
                    }
                }

                Expect(!containsDayFive, "An event outside the forecast window must stay hidden.");
                Expect(
                    scheduler.GetScheduledEvent(5) != null,
                    "Hiding a row must not cancel the underlying schedule.");

                Expect(
                    CalendarOverlayController.CollectEntries(calendar, scheduler, 1).Count == 1,
                    "The row budget must cap the list.");
                Expect(
                    CalendarOverlayController.CollectEntries(calendar, null, 21).Count == 0,
                    "A missing scheduler must yield an empty list.");

                Debug.Log("[Calendar] Overlay forecast entries verified (window, today first, hidden future kept).");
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

            GameCalendar calendar = UnityEngine.Object.FindFirstObjectByType<GameCalendar>(FindObjectsInactive.Include);
            CalendarScheduler scheduler =
                UnityEngine.Object.FindFirstObjectByType<CalendarScheduler>(FindObjectsInactive.Include);
            CalendarOverlayController controller =
                UnityEngine.Object.FindFirstObjectByType<CalendarOverlayController>(FindObjectsInactive.Include);

            if (calendar == null || scheduler == null)
            {
                throw new InvalidOperationException("Calendar managers missing; run Build Calendar System first.");
            }

            if (controller == null)
            {
                throw new InvalidOperationException("CalendarOverlayController missing; run Build Calendar Overlay.");
            }

            SerializedObject serialized = new SerializedObject(controller);
            ExpectProperty(serialized, "_gameCalendar", calendar);
            ExpectProperty(serialized, "_scheduler", scheduler);

            string[] textFields =
            {
                "_buttonDayText",
                "_buttonMonthText",
                "_headerDateText",
                "_detailDateText",
                "_detailNameText",
                "_detailShortText",
                "_detailLongText",
                "_detailEffectsText"
            };

            foreach (string field in textFields)
            {
                if (serialized.FindProperty(field).objectReferenceValue == null)
                {
                    throw new InvalidOperationException($"CalendarOverlayController.{field} is not wired.");
                }
            }

            ExpectReference(serialized, "_openButton");
            ExpectReference(serialized, "_closeButton");
            ExpectReference(serialized, "_panelCanvasGroup");
            ExpectReference(serialized, "_listContent");
            ExpectReference(serialized, "_font");

            GameObject hudObject = GameObject.Find("Hud");
            Transform launcher = hudObject != null ? hudObject.transform.Find("CalendarButton") : null;
            if (launcher == null || launcher.GetComponent<Button>() == null)
            {
                throw new InvalidOperationException("Hud/CalendarButton with a Button is missing.");
            }

            Image launcherImage = launcher.GetComponent<Image>();
            if (launcherImage == null || launcherImage.sprite == null)
            {
                throw new InvalidOperationException("Hud/CalendarButton has no calendar sprite assigned.");
            }

            if (launcher.Find("DayText")?.GetComponent<TMP_Text>() == null)
            {
                throw new InvalidOperationException("Hud/CalendarButton/DayText is missing.");
            }

            if (launcher.Find("MonthText")?.GetComponent<TMP_Text>() == null)
            {
                throw new InvalidOperationException("Hud/CalendarButton/MonthText is missing.");
            }

            GameObject uiRootObject = GameObject.Find("UIRoot");
            Transform overlay = uiRootObject != null ? uiRootObject.transform.Find("CalendarOverlay") : null;
            if (overlay == null)
            {
                throw new InvalidOperationException("UIRoot/CalendarOverlay is missing.");
            }

            for (int index = overlay.GetSiblingIndex() + 1; index < overlay.parent.childCount; index++)
            {
                Transform above = overlay.parent.GetChild(index);
                if (above.name != "IdleRewardOverlay" &&
                    above.name != "SettingsOverlay" &&
                    above.name != "SignatureIntroRoot" &&
                    above.name != "StoryCompletionOverlay" &&
                    above.name != "DialogueRewardOverlay")
                {
                    throw new InvalidOperationException(
                        $"CalendarOverlay is covered by unexpected UIRoot child '{above.name}'.");
                }
            }

            CanvasGroup canvasGroup = overlay.GetComponent<CanvasGroup>();
            if (canvasGroup == null || canvasGroup.alpha > 0f || canvasGroup.blocksRaycasts)
            {
                throw new InvalidOperationException("CalendarOverlay must start closed and non-interactive.");
            }

            Image overlayImage = overlay.GetComponent<Image>();
            if (overlayImage == null || !overlayImage.raycastTarget)
            {
                throw new InvalidOperationException("CalendarOverlay must block clicks with a raycast image.");
            }

            Debug.Log("[Calendar] Overlay scene wiring verified (launcher, idle-reward layered above, closed state).");
        }

        private static void ExpectReference(SerializedObject serialized, string name)
        {
            SerializedProperty property = serialized.FindProperty(name);
            if (property == null || property.objectReferenceValue == null)
            {
                throw new InvalidOperationException($"CalendarOverlayController.{name} is not wired.");
            }
        }

        private static void ExpectProperty(SerializedObject serialized, string name, UnityEngine.Object expected)
        {
            SerializedProperty property = serialized.FindProperty(name);
            if (property == null || property.objectReferenceValue != expected)
            {
                throw new InvalidOperationException($"CalendarOverlayController.{name} is not wired to the expected object.");
            }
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
