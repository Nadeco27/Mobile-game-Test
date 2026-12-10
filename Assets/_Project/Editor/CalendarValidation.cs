using System;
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
    /// Headless checks for the calendar core: rollover math, anchor format and scene wiring.
    /// </summary>
    public static class CalendarValidation
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainScene.unity";

        [MenuItem("StudioClock/Validate Calendar System")]
        public static void Run()
        {
            int exitCode = 0;

            try
            {
                ValidateDayMath();
                ValidateScene();
                Debug.Log("[Calendar] Validation passed.");
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Calendar] Validation failed: {exception}");
                exitCode = 1;
            }
            finally
            {
                EditorApplication.Exit(exitCode);
            }
        }

        private static void ValidateDayMath()
        {
            Expect(GameCalendar.GetDayIndex(0.0) == 0, "0 s must be day 0.");
            Expect(GameCalendar.GetDayIndex(86399.9) == 0, "86399.9 s must stay on day 0.");
            Expect(GameCalendar.GetDayIndex(86400.0) == 1, "86400 s must roll to day 1.");
            Expect(GameCalendar.GetDayIndex(3.0 * 86400.0 + 5.0) == 3, "Three days plus 5 s must be day 3.");
            Expect(GameCalendar.GetDayIndex(-50.0) == 0, "Negative time must clamp to day 0.");

            DateTime anchor = new DateTime(2026, 3, 31);
            Expect(
                GameCalendar.GetDateForDayIndex(anchor, 1) == new DateTime(2026, 4, 1),
                "Day 1 after 31 March must be 1 April.");
            Expect(
                GameCalendar.GetDateForDayIndex(anchor, 366) == new DateTime(2027, 4, 1),
                "366 days after 31 March must be 1 April next year.");

            Debug.Log("[Calendar] Day math verified (rollover, clamping, month/year carry).");
        }

        private static void ValidateScene()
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

            SerializedObject serializedCalendar = new SerializedObject(calendar);
            if (serializedCalendar.FindProperty("_economyManager").objectReferenceValue == null)
            {
                throw new InvalidOperationException("GameCalendar economy reference missing.");
            }

            SaveSystem saveSystem = UnityEngine.Object.FindFirstObjectByType<SaveSystem>(FindObjectsInactive.Include);
            if (saveSystem == null)
            {
                throw new InvalidOperationException("SaveSystem missing from MainScene.");
            }

            SerializedObject serializedSave = new SerializedObject(saveSystem);
            if (serializedSave.FindProperty("_gameCalendar").objectReferenceValue != calendar)
            {
                throw new InvalidOperationException("SaveSystem is not wired to the GameCalendar anchor.");
            }

            if (!DateTime.TryParseExact(
                    calendar.StartDateIso,
                    GameCalendar.IsoDateFormat,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out _))
            {
                throw new InvalidOperationException($"Start date is not ISO formatted: {calendar.StartDateIso}");
            }

            Debug.Log($"[Calendar] Scene wired. Anchor {calendar.StartDateIso}, today {calendar.CurrentDate:dd/MM/yyyy}.");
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
