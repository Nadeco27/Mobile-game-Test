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
    /// Headless checks for the event effect layer: preset mapping, economy math, offline cap
    /// composition, the controller end-to-end path and scene wiring.
    /// </summary>
    public static class CalendarEventEffectValidation
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainScene.unity";
        private const string CatalogPath =
            "Assets/_Project/ScriptableObjects/CalendarEvents/CalendarEventCatalog.asset";
        private const double Tolerance = 0.0001;

        [MenuItem("StudioClock/Validate Calendar Event Effects")]
        public static void Run()
        {
            int exitCode = 0;

            try
            {
                CalendarEventCatalogSO catalog = LoadCatalog();
                ValidatePresetMapping(catalog);
                ValidateEconomyMath();
                ValidateOfflineCap();
                ValidateControllerEndToEnd(catalog);
                ValidateSceneWiring();
                Debug.Log("[Calendar] Event effect validation passed.");
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Calendar] Event effect validation failed: {exception}");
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

        private static void ValidatePresetMapping(CalendarEventCatalogSO catalog)
        {
            EconomyEventModifiers outage =
                CalendarEventEffectController.BuildModifiers(catalog.FindById("event_server_outage"));
            Expect(Approximately(outage.idlePercent, -0.15), "Server Outage must reduce idle by 15%.");

            EconomyEventModifiers audit =
                CalendarEventEffectController.BuildModifiers(catalog.FindById("event_audit_week"));
            Expect(Approximately(audit.critFlat, -3.0), "Audit Week must subtract 3 crit points.");

            EconomyEventModifiers renovation =
                CalendarEventEffectController.BuildModifiers(catalog.FindById("event_office_renovation"));
            Expect(Approximately(renovation.idlePercent, 0.15), "Office Renovation must add 15% idle.");
            Expect(Approximately(renovation.clickPercent, -0.05), "Office Renovation must cut 5% click power.");

            EconomyEventModifiers merger =
                CalendarEventEffectController.BuildModifiers(catalog.FindById("event_merger_rumors"));
            Expect(Approximately(merger.idlePercent, -0.05), "Merger Rumors must cut 5% idle.");
            Expect(Approximately(merger.goldPercent, 0.10), "Merger Rumors must add 10% gold.");

            EconomyEventModifiers bonus =
                CalendarEventEffectController.BuildModifiers(catalog.FindById("event_bonus_season"));
            Expect(Approximately(bonus.goldPercent, 0.08), "Bonus Season must add 8% gold.");

            Expect(
                CalendarEventEffectController.BuildModifiers(null).IsNeutral,
                "A null event must map to neutral modifiers.");

            Debug.Log("[Calendar] Preset mapping verified (percent fractions, flat crit points, multi-stat events).");
        }

        private static void ValidateEconomyMath()
        {
            GameObject host = new GameObject("VerifyEventEconomy");

            try
            {
                ClockEconomyManager economy = host.AddComponent<ClockEconomyManager>();
                economy.SetEconomyRates(2.0, 1.5, 10.0, 0.0, 0.0, 100.0);

                Expect(Approximately(economy.ClickPowerSeconds, 2.0), "Neutral click power must equal the base.");
                Expect(Approximately(economy.GoldMultiplier, 1.5), "Neutral gold multiplier must equal the base.");
                Expect(Approximately(economy.CritChancePercent, 10.0), "Neutral crit chance must equal the base.");
                Expect(
                    Approximately(economy.ChronoBankCapacitySeconds, 100.0),
                    "Neutral chrono capacity must equal the base.");

                economy.SetEventModifiers(new EconomyEventModifiers
                {
                    clickPercent = 0.12,
                    goldPercent = -0.10,
                    critFlat = -3.0,
                    chronoPercent = 0.20,
                    idlePercent = 0.10
                });

                Expect(Approximately(economy.ClickPowerSeconds, 2.24), "Click +12% on 2.0 must be 2.24.");
                Expect(Approximately(economy.GoldMultiplier, 1.35), "Gold -10% on 1.5 must be 1.35.");
                Expect(Approximately(economy.CritChancePercent, 7.0), "Crit 10 minus 3 points must be 7.");
                Expect(
                    Approximately(economy.ChronoBankCapacitySeconds, 120.0),
                    "Chrono +20% on 100 must be 120.");
                Expect(
                    Approximately(economy.EventIdleRateMultiplier, 1.10),
                    "Idle +10% must expose a 1.10 multiplier.");

                economy.SetEventModifiers(new EconomyEventModifiers
                {
                    clickFlat = 1.0,
                    clickPercent = 0.50
                });
                Expect(
                    Approximately(economy.ClickPowerSeconds, 4.5),
                    "Flat applies to the base before the percent: (2 + 1) * 1.5.");

                economy.SetEventModifiers(new EconomyEventModifiers
                {
                    critFlat = 200.0,
                    clickPercent = -5.0
                });
                Expect(economy.CritChancePercent <= 100.0, "Crit chance must clamp at 100.");
                Expect(economy.ClickPowerSeconds >= 0.0, "Click power must clamp at 0.");

                economy.SetEventModifiers(default);
                Expect(Approximately(economy.ClickPowerSeconds, 2.0), "Neutral modifiers must restore click power.");
                Expect(Approximately(economy.GoldMultiplier, 1.5), "Neutral modifiers must restore gold.");
                Expect(Approximately(economy.CritChancePercent, 10.0), "Neutral modifiers must restore crit.");

                Debug.Log("[Calendar] Economy event math verified (flat before percent, clamps, neutral restore).");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        private static void ValidateOfflineCap()
        {
            Expect(
                Approximately(SaveSystem.CalculateOfflineCapHours(8f, 2.0, default), 10.0),
                "Base 8 h plus 2 upgrade hours must be 10 h.");

            EconomyEventModifiers greedy = new EconomyEventModifiers
            {
                offlineFlatHours = 2.0,
                offlinePercent = 0.5
            };
            Expect(
                Approximately(SaveSystem.CalculateOfflineCapHours(8f, 2.0, greedy), 18.0),
                "(8 + 2 + 2) * 1.5 must be 18 h.");

            EconomyEventModifiers stingy = new EconomyEventModifiers
            {
                offlinePercent = -2.0
            };
            Expect(
                Approximately(SaveSystem.CalculateOfflineCapHours(8f, 2.0, stingy), 0.0),
                "A -200% offline event must clamp the window to 0 h.");

            Debug.Log("[Calendar] Offline cap composition verified (flat hours, percent, clamp).");
        }

        private static void ValidateControllerEndToEnd(CalendarEventCatalogSO catalog)
        {
            GameObject host = new GameObject("VerifyEventController");

            try
            {
                ClockEconomyManager economy = host.AddComponent<ClockEconomyManager>();
                economy.SetEconomyRates(1.0, 1.0, 10.0, 0.0, 0.0, 100.0);

                GameCalendar calendar = host.AddComponent<GameCalendar>();
                CalendarScheduler scheduler = host.AddComponent<CalendarScheduler>();
                scheduler.Initialize(calendar, catalog);

                CalendarEventEffectController controller =
                    host.AddComponent<CalendarEventEffectController>();
                controller.Initialize(calendar, scheduler, economy);

                scheduler.RestoreState(
                    new List<ScheduledCalendarEvent>
                    {
                        new ScheduledCalendarEvent
                        {
                            dayIndex = 0,
                            roll = 0,
                            eventId = "event_server_outage"
                        }
                    },
                    DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture));

                controller.Refresh();

                Expect(
                    controller.ActiveEvent != null &&
                    controller.ActiveEvent.EventId == "event_server_outage",
                    "The controller must resolve today's scheduled event.");
                Expect(
                    Approximately(economy.EventModifiers.idlePercent, -0.15),
                    "Today's Server Outage must reach the economy idle layer.");
                Expect(
                    Approximately(economy.EventIdleRateMultiplier, 0.85),
                    "Idle rate multiplier must read 0.85 during Server Outage.");

                scheduler.ResetState();
                controller.Refresh();
                Expect(controller.ActiveEvent == null, "No scheduled event must clear the active event.");
                Expect(economy.EventModifiers.IsNeutral, "A cleared schedule must push neutral modifiers.");

                Debug.Log("[Calendar] Effect controller verified (active day event applied and cleared).");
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

            ClockEconomyManager economy =
                UnityEngine.Object.FindFirstObjectByType<ClockEconomyManager>(FindObjectsInactive.Include);
            GameCalendar calendar =
                UnityEngine.Object.FindFirstObjectByType<GameCalendar>(FindObjectsInactive.Include);
            CalendarScheduler scheduler =
                UnityEngine.Object.FindFirstObjectByType<CalendarScheduler>(FindObjectsInactive.Include);
            CalendarEventEffectController controller =
                UnityEngine.Object.FindFirstObjectByType<CalendarEventEffectController>(FindObjectsInactive.Include);

            if (economy == null || calendar == null || scheduler == null)
            {
                throw new InvalidOperationException("Calendar managers missing; run Build Calendar System first.");
            }

            if (controller == null)
            {
                throw new InvalidOperationException("CalendarEventEffectController missing from MainScene.");
            }

            SerializedObject serializedController = new SerializedObject(controller);
            ExpectProperty(serializedController, "_economyManager", economy);
            ExpectProperty(serializedController, "_gameCalendar", calendar);
            ExpectProperty(serializedController, "_scheduler", scheduler);

            Debug.Log("[Calendar] Event effect scene wiring verified.");
        }

        private static void ExpectProperty(SerializedObject serialized, string name, UnityEngine.Object expected)
        {
            SerializedProperty property = serialized.FindProperty(name);
            if (property == null || property.objectReferenceValue != expected)
            {
                throw new InvalidOperationException($"CalendarEventEffectController.{name} is not wired.");
            }
        }

        private static bool Approximately(double left, double right)
        {
            return Math.Abs(left - right) <= Tolerance;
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
