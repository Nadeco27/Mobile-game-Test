using System;
using System.Collections.Generic;
using StudioClock.Calendar;
using UnityEditor;
using UnityEngine;

namespace StudioClock.EditorTools
{
    /// <summary>
    /// Headless checks for the event data layer: preset count, ids, weights, effect ranges,
    /// catalog membership and deterministic weighted picks.
    /// </summary>
    public static class CalendarContentValidation
    {
        private const string EventsFolder = "Assets/_Project/ScriptableObjects/CalendarEvents";
        private const string CatalogPath = EventsFolder + "/CalendarEventCatalog.asset";
        private const int MinimumEventCount = 12;
        private const double MaxPercentMagnitude = 30.0;

        [MenuItem("StudioClock/Validate Calendar Content")]
        public static void Run()
        {
            int exitCode = 0;

            try
            {
                ValidateDefinitions();
                ValidateCatalog();
                Debug.Log("[Calendar] Content validation passed.");
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Calendar] Content validation failed: {exception}");
                exitCode = 1;
            }
            finally
            {
                EditorApplication.Exit(exitCode);
            }
        }

        private static void ValidateDefinitions()
        {
            List<CalendarEventDefinitionSO> definitions = LoadDefinitions();

            Expect(
                definitions.Count >= MinimumEventCount,
                $"Expected at least {MinimumEventCount} events, found {definitions.Count}.");

            HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            int positiveCount = 0;
            int negativeCount = 0;

            foreach (CalendarEventDefinitionSO definition in definitions)
            {
                Expect(definition != null, "Catalog folder contains a null event asset.");

                string id = definition.EventId;
                Expect(!string.IsNullOrWhiteSpace(id), $"{definition.name} has an empty event id.");
                Expect(ids.Add(id), $"Duplicate event id: {id}.");
                Expect(definition.Weight > 0, $"Event {id} has non-positive weight {definition.Weight}.");
                Expect(
                    !string.IsNullOrWhiteSpace(definition.DisplayName),
                    $"Event {id} has no display name.");
                Expect(
                    !string.IsNullOrWhiteSpace(definition.ShortDescription),
                    $"Event {id} has no short description.");
                Expect(
                    definition.Effects != null && definition.Effects.Count > 0,
                    $"Event {id} has no effects.");

                foreach (EventEffectEntry effect in definition.Effects)
                {
                    Expect(effect != null, $"Event {id} has a null effect entry.");

                    if (effect.IsPercent)
                    {
                        Expect(
                            Math.Abs(effect.Value) <= MaxPercentMagnitude,
                            $"Event {id} percent effect on {effect.Stat} is {effect.Value}; max is {MaxPercentMagnitude}.");
                    }
                    else
                    {
                        Expect(
                            Math.Abs(effect.Value) > 0.0,
                            $"Event {id} has a zero flat effect on {effect.Stat}.");
                    }
                }

                if (definition.IsPositive)
                {
                    positiveCount++;
                }
                else
                {
                    negativeCount++;
                }
            }

            Expect(positiveCount > 0, "No positive-only events exist.");
            Expect(negativeCount > 0, "No negative-bearing events exist.");

            Debug.Log(
                $"[Calendar] Definitions verified. Events {definitions.Count}, positive-only {positiveCount}, negative {negativeCount}.");
        }

        private static void ValidateCatalog()
        {
            CalendarEventCatalogSO catalog =
                AssetDatabase.LoadAssetAtPath<CalendarEventCatalogSO>(CatalogPath);
            if (catalog == null)
            {
                throw new InvalidOperationException(
                    $"Catalog missing at {CatalogPath}; run Build Calendar Content first.");
            }

            List<CalendarEventDefinitionSO> definitions = LoadDefinitions();
            foreach (CalendarEventDefinitionSO definition in definitions)
            {
                Expect(catalog.Contains(definition), $"Catalog is missing {definition.EventId}.");
            }

            int totalWeight = catalog.TotalWeight;
            Expect(totalWeight > 0, "Catalog total weight must be positive.");

            for (int roll = -totalWeight; roll < totalWeight * 2; roll++)
            {
                Expect(
                    catalog.PickByRoll(roll) != null,
                    $"PickByRoll({roll}) returned null.");
            }

            HashSet<string> pickedIds = new HashSet<string>(StringComparer.Ordinal);
            for (int roll = 0; roll < totalWeight; roll++)
            {
                CalendarEventDefinitionSO picked = catalog.PickByRoll(roll);
                if (picked != null)
                {
                    pickedIds.Add(picked.EventId);
                }
            }

            Expect(
                pickedIds.Count == definitions.Count,
                $"Weighted picks only reach {pickedIds.Count} of {definitions.Count} events.");

            Debug.Log(
                $"[Calendar] Catalog verified. Events {definitions.Count}, total weight {totalWeight}, every event reachable.");
        }

        private static List<CalendarEventDefinitionSO> LoadDefinitions()
        {
            string[] guids = AssetDatabase.FindAssets("t:CalendarEventDefinitionSO", new[] { EventsFolder });
            List<CalendarEventDefinitionSO> definitions =
                new List<CalendarEventDefinitionSO>(guids.Length);

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                CalendarEventDefinitionSO definition =
                    AssetDatabase.LoadAssetAtPath<CalendarEventDefinitionSO>(path);
                if (definition != null)
                {
                    definitions.Add(definition);
                }
            }

            return definitions;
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
