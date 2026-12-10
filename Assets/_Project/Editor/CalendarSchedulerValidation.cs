using System;
using System.Collections.Generic;
using System.Globalization;
using StudioClock.Calendar;
using StudioClock.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StudioClock.EditorTools
{
    /// <summary>
    /// Headless checks for the scheduler: roll cadence, catch-up cap, forecast tiers,
    /// one-event-per-day rules and scene wiring.
    /// </summary>
    public static class CalendarSchedulerValidation
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainScene.unity";
        private const string CatalogPath =
            "Assets/_Project/ScriptableObjects/CalendarEvents/CalendarEventCatalog.asset";

        [MenuItem("StudioClock/Validate Calendar Scheduler")]
        public static void Run()
        {
            int exitCode = 0;

            try
            {
                ValidateRollCadence();
                ValidateForecastTiers();
                ValidateSceneWiring();
                ValidateSchedulingRules();
                Debug.Log("[Calendar] Scheduler validation passed.");
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Calendar] Scheduler validation failed: {exception}");
                exitCode = 1;
            }
            finally
            {
                EditorApplication.Exit(exitCode);
            }
        }

        private static void ValidateRollCadence()
        {
            Expect(
                CalendarScheduler.CalculateRollCount(179.9, 180.0, 24.0) == 0,
                "179.9 s must not earn a roll.");
            Expect(
                CalendarScheduler.CalculateRollCount(180.0, 180.0, 24.0) == 1,
                "180 s must earn exactly one roll.");
            Expect(
                CalendarScheduler.CalculateRollCount(359.9, 180.0, 24.0) == 1,
                "359.9 s must still be one roll.");
            Expect(
                CalendarScheduler.CalculateRollCount(360.0, 180.0, 24.0) == 2,
                "360 s must earn two rolls.");

            double oneDaySeconds = 24.0 * 3600.0;
            Expect(
                CalendarScheduler.CalculateRollCount(oneDaySeconds, 180.0, 24.0) == 480,
                "One day at 180 s must earn 480 rolls.");
            Expect(
                CalendarScheduler.CalculateRollCount(oneDaySeconds * 2.0, 180.0, 24.0) == 480,
                "Two days offline must clamp to the 24 h cap.");
            Expect(
                CalendarScheduler.CalculateRollCount(oneDaySeconds * 2.0, 180.0, 0.0) == 960,
                "Cap of 0 means no cap; two days must earn 960 rolls.");
            Expect(
                CalendarScheduler.CalculateRollCount(600.0, 0.0, 24.0) == 0,
                "A zero interval must earn no rolls.");
            Expect(
                CalendarScheduler.CalculateRollCount(-5.0, 180.0, 24.0) == 0,
                "Negative elapsed time must earn no rolls.");

            Debug.Log("[Calendar] Roll cadence verified (180 s interval, 24 h catch-up cap).");
        }

        private static void ValidateForecastTiers()
        {
            List<ForecastTier> tiers = new List<ForecastTier>
            {
                new ForecastTier { minSecondsPerSecond = 0.0, days = 2 },
                new ForecastTier { minSecondsPerSecond = 2.0, days = 4 },
                new ForecastTier { minSecondsPerSecond = 10.0, days = 7 },
                new ForecastTier { minSecondsPerSecond = 100.0, days = 14 }
            };

            Expect(CalendarScheduler.ResolveForecastDays(0.0, tiers, 1) == 2, "Speed 0 must use 2 days.");
            Expect(CalendarScheduler.ResolveForecastDays(1.99, tiers, 1) == 2, "Speed 1.99 must use 2 days.");
            Expect(CalendarScheduler.ResolveForecastDays(2.0, tiers, 1) == 4, "Speed 2 must use 4 days.");
            Expect(CalendarScheduler.ResolveForecastDays(9.99, tiers, 1) == 4, "Speed 9.99 must use 4 days.");
            Expect(CalendarScheduler.ResolveForecastDays(10.0, tiers, 1) == 7, "Speed 10 must use 7 days.");
            Expect(CalendarScheduler.ResolveForecastDays(99.0, tiers, 1) == 7, "Speed 99 must use 7 days.");
            Expect(CalendarScheduler.ResolveForecastDays(100.0, tiers, 1) == 14, "Speed 100 must use 14 days.");
            Expect(CalendarScheduler.ResolveForecastDays(100000.0, tiers, 1) == 14, "Huge speed must cap at 14 days.");

            Expect(
                CalendarScheduler.ResolveForecastDays(double.NaN, tiers, 5) == 5,
                "NaN speed must fall back to the caller default.");
            Expect(
                CalendarScheduler.ResolveForecastDays(50.0, null, 3) == 3,
                "Null tiers must fall back to the caller default.");

            List<ForecastTier> unsorted = new List<ForecastTier>
            {
                new ForecastTier { minSecondsPerSecond = 10.0, days = 7 },
                new ForecastTier { minSecondsPerSecond = 0.0, days = 2 },
                new ForecastTier { minSecondsPerSecond = 2.0, days = 4 }
            };
            Expect(
                CalendarScheduler.ResolveForecastDays(50.0, unsorted, 1) == 7,
                "Unsorted tiers must still pick the highest passing floor.");

            Debug.Log("[Calendar] Forecast tiers verified (2 / 4 / 7 / 14 days by speed).");
        }

        private static void ValidateSceneWiring()
        {
            Scene scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            GameCalendar calendar = UnityEngine.Object.FindFirstObjectByType<GameCalendar>(FindObjectsInactive.Include);
            if (calendar == null)
            {
                throw new InvalidOperationException("GameCalendar missing; run Build Calendar System first.");
            }

            CalendarScheduler scheduler =
                UnityEngine.Object.FindFirstObjectByType<CalendarScheduler>(FindObjectsInactive.Include);
            if (scheduler == null)
            {
                throw new InvalidOperationException("CalendarScheduler missing; run Build Calendar System first.");
            }

            CalendarEventCatalogSO catalog =
                AssetDatabase.LoadAssetAtPath<CalendarEventCatalogSO>(CatalogPath);
            if (catalog == null)
            {
                throw new InvalidOperationException($"Event catalog missing at {CatalogPath}.");
            }

            SerializedObject serializedScheduler = new SerializedObject(scheduler);
            if (serializedScheduler.FindProperty("_gameCalendar").objectReferenceValue != calendar)
            {
                throw new InvalidOperationException("CalendarScheduler is not wired to the GameCalendar.");
            }

            if (serializedScheduler.FindProperty("_catalog").objectReferenceValue != catalog)
            {
                throw new InvalidOperationException("CalendarScheduler is not wired to the event catalog.");
            }

            SaveSystem saveSystem = UnityEngine.Object.FindFirstObjectByType<SaveSystem>(FindObjectsInactive.Include);
            if (saveSystem == null)
            {
                throw new InvalidOperationException("SaveSystem missing from MainScene.");
            }

            SerializedObject serializedSave = new SerializedObject(saveSystem);
            if (serializedSave.FindProperty("_calendarScheduler").objectReferenceValue != scheduler)
            {
                throw new InvalidOperationException("SaveSystem is not wired to the CalendarScheduler.");
            }

            Debug.Log($"[Calendar] Scheduler scene wiring verified. Schedule slots: {scheduler.Schedule.Count}.");
        }

        private static void ValidateSchedulingRules()
        {
            CalendarEventCatalogSO catalog =
                AssetDatabase.LoadAssetAtPath<CalendarEventCatalogSO>(CatalogPath);
            GameObject host = new GameObject("VerifyScheduler");

            try
            {
                GameCalendar calendar = host.AddComponent<GameCalendar>();
                CalendarScheduler scheduler = host.AddComponent<CalendarScheduler>();
                scheduler.Initialize(calendar, catalog);
                scheduler.RestoreState(
                    null,
                    DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture));

                Expect(scheduler.CurrentDayIndex == 0, "A calendar without economy time must sit on day 0.");
                Expect(
                    scheduler.TryScheduleForDay(0, 0),
                    "Scheduling the current day with a valid roll must succeed.");
                Expect(
                    !scheduler.TryScheduleForDay(0, 0),
                    "A second event on the same day must be rejected.");
                Expect(
                    !scheduler.TryScheduleForDay(-1, 0),
                    "Scheduling into the past must be rejected.");
                Expect(
                    scheduler.TryScheduleForDay(1, catalog.TotalWeight - 1),
                    "Scheduling tomorrow with the last valid roll must succeed.");
                Expect(
                    scheduler.GetScheduledEvent(1) != null,
                    "Scheduled tomorrow must be readable by day index.");
                Expect(
                    !scheduler.TryScheduleForDay(1, 0),
                    "A day that already holds an event must reject another.");
                Expect(
                    scheduler.ResolveDefinition(scheduler.GetScheduledEvent(1)) != null,
                    "A stored schedule entry must resolve back to a definition.");
                Expect(
                    scheduler.IsWithinForecast(0) && scheduler.IsWithinForecast(1),
                    "Days 0 and 1 must fall inside the default forecast window.");
                Expect(
                    !scheduler.IsWithinForecast(100),
                    "Day 100 must fall outside the forecast window.");

                List<ScheduledCalendarEvent> duplicates = new List<ScheduledCalendarEvent>
                {
                    new ScheduledCalendarEvent { dayIndex = 0, roll = 0, eventId = "first" },
                    new ScheduledCalendarEvent { dayIndex = 0, roll = 1, eventId = "second" },
                    new ScheduledCalendarEvent { dayIndex = 1, roll = 2, eventId = "third" }
                };
                scheduler.RestoreState(
                    duplicates,
                    DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture));
                Expect(scheduler.Schedule.Count == 2, "Restoring duplicate days must keep one event per day.");

                scheduler.ResetState();
                Expect(scheduler.Schedule.Count == 0, "ResetState must clear the schedule.");

                Debug.Log("[Calendar] Scheduling rules verified (one per day, no past days, restore dedupe).");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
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
