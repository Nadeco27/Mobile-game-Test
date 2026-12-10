using System;
using System.Collections.Generic;
using StudioClock.Calendar;
using UnityEditor;
using UnityEngine;

namespace StudioClock.EditorTools
{
    /// <summary>
    /// Creates the corporate event presets and the weighted catalog.
    /// Existing assets are never overwritten so hand edits survive a re-run.
    /// </summary>
    public static class CalendarContentSetup
    {
        private const string EventsFolder = "Assets/_Project/ScriptableObjects/CalendarEvents";
        private const string CatalogPath = EventsFolder + "/CalendarEventCatalog.asset";

        private readonly struct EffectSpec
        {
            public EffectSpec(EventStat stat, EventModifierMode mode, double value)
            {
                Stat = stat;
                Mode = mode;
                Value = value;
            }

            public EventStat Stat { get; }
            public EventModifierMode Mode { get; }
            public double Value { get; }
        }

        private sealed class EventPreset
        {
            public string FileName;
            public string EventId;
            public string DisplayName;
            public string ShortDescription;
            public string DetailDescription;
            public int Weight;
            public EffectSpec[] Effects;
        }

        private static readonly EventPreset[] Presets =
        {
            new EventPreset
            {
                FileName = "SO_Event_QuarterlyReview.asset",
                EventId = "event_quarterly_review",
                DisplayName = "Quarterly Review",
                ShortDescription = "Numbers are up. The board is pleased.",
                DetailDescription = "Slides look good, coffee is fresh, and nobody asks about the budget. Idle output ticks up for the day.",
                Weight = 10,
                Effects = new[] { new EffectSpec(EventStat.IdleRate, EventModifierMode.Percent, 10.0) }
            },
            new EventPreset
            {
                FileName = "SO_Event_ServerOutage.asset",
                EventId = "event_server_outage",
                DisplayName = "Server Outage",
                ShortDescription = "IT is on it. Probably.",
                DetailDescription = "The build server is down and every dashboard shows a spinning icon. Idle output drops until the cables are found.",
                Weight = 8,
                Effects = new[] { new EffectSpec(EventStat.IdleRate, EventModifierMode.Percent, -15.0) }
            },
            new EventPreset
            {
                FileName = "SO_Event_MandatoryOvertime.asset",
                EventId = "event_mandatory_overtime",
                DisplayName = "Mandatory Overtime",
                ShortDescription = "Everyone stays late. Taps hit harder.",
                DetailDescription = "The deadline moved up again. Extra hours sharpen every tap on the clock.",
                Weight = 10,
                Effects = new[] { new EffectSpec(EventStat.ClickPower, EventModifierMode.Percent, 12.0) }
            },
            new EventPreset
            {
                FileName = "SO_Event_BudgetFreeze.asset",
                EventId = "event_budget_freeze",
                DisplayName = "Budget Freeze",
                ShortDescription = "Finance locked the purse.",
                DetailDescription = "Every purchase needs three signatures. Gold output slips for the day.",
                Weight = 8,
                Effects = new[] { new EffectSpec(EventStat.GoldRate, EventModifierMode.Percent, -10.0) }
            },
            new EventPreset
            {
                FileName = "SO_Event_AuditWeek.asset",
                EventId = "event_audit_week",
                DisplayName = "Audit Week",
                ShortDescription = "The auditors found the receipts.",
                DetailDescription = "Spreadsheets are cross-checked twice. Lucky taps are rarer while the auditors hover.",
                Weight = 7,
                Effects = new[] { new EffectSpec(EventStat.CritChance, EventModifierMode.Flat, -3.0) }
            },
            new EventPreset
            {
                FileName = "SO_Event_BonusSeason.asset",
                EventId = "event_bonus_season",
                DisplayName = "Bonus Season",
                ShortDescription = "The quarterly bonus cleared.",
                DetailDescription = "Payroll adds a little extra and the office celebrates. Gold output rises for the day.",
                Weight = 9,
                Effects = new[] { new EffectSpec(EventStat.GoldRate, EventModifierMode.Percent, 8.0) }
            },
            new EventPreset
            {
                FileName = "SO_Event_CoffeeMachineDown.asset",
                EventId = "event_coffee_machine_down",
                DisplayName = "Coffee Machine Down",
                ShortDescription = "The caffeine supply is gone.",
                DetailDescription = "Someone unplugged the machine to charge a laptop. Every tap feels heavier.",
                Weight = 7,
                Effects = new[] { new EffectSpec(EventStat.ClickPower, EventModifierMode.Percent, -10.0) }
            },
            new EventPreset
            {
                FileName = "SO_Event_OfficeRenovation.asset",
                EventId = "event_office_renovation",
                DisplayName = "Office Renovation",
                ShortDescription = "New desks, fresh paint, drills.",
                DetailDescription = "Idle work flows better in the new layout, but the noise slows the hands.",
                Weight = 6,
                Effects = new[]
                {
                    new EffectSpec(EventStat.IdleRate, EventModifierMode.Percent, 15.0),
                    new EffectSpec(EventStat.ClickPower, EventModifierMode.Percent, -5.0)
                }
            },
            new EventPreset
            {
                FileName = "SO_Event_NewHire.asset",
                EventId = "event_new_hire",
                DisplayName = "New Hire Onboarding",
                ShortDescription = "Fresh energy in the room.",
                DetailDescription = "A junior joins the team and asks good questions. Idle output rises slightly.",
                Weight = 10,
                Effects = new[] { new EffectSpec(EventStat.IdleRate, EventModifierMode.Percent, 6.0) }
            },
            new EventPreset
            {
                FileName = "SO_Event_TaxSeason.asset",
                EventId = "event_tax_season",
                DisplayName = "Tax Season",
                ShortDescription = "Accounting borrowed the stapler.",
                DetailDescription = "Filing deadlines eat the day. Gold output drops while forms are stamped.",
                Weight = 7,
                Effects = new[] { new EffectSpec(EventStat.GoldRate, EventModifierMode.Percent, -12.0) }
            },
            new EventPreset
            {
                FileName = "SO_Event_CompanyRetreat.asset",
                EventId = "event_company_retreat",
                DisplayName = "Company Retreat",
                ShortDescription = "Team building by the lake.",
                DetailDescription = "Half the office is out, but the ones who stay are focused. Everyone gains a little.",
                Weight = 6,
                Effects = new[]
                {
                    new EffectSpec(EventStat.ClickPower, EventModifierMode.Percent, 5.0),
                    new EffectSpec(EventStat.IdleRate, EventModifierMode.Percent, 5.0)
                }
            },
            new EventPreset
            {
                FileName = "SO_Event_MergerRumors.asset",
                EventId = "event_merger_rumors",
                DisplayName = "Merger Rumors",
                ShortDescription = "Nobody knows who is buying whom.",
                DetailDescription = "Whispers in the hallway stall the work but inflate the numbers. Idle drops, gold rises.",
                Weight = 6,
                Effects = new[]
                {
                    new EffectSpec(EventStat.IdleRate, EventModifierMode.Percent, -5.0),
                    new EffectSpec(EventStat.GoldRate, EventModifierMode.Percent, 10.0)
                }
            }
        };

        [MenuItem("StudioClock/Build Calendar Content")]
        public static void SetupFromMenu()
        {
            Execute(false);
        }

        public static void Build()
        {
            Execute(true);
        }

        private static void Execute(bool exitWhenDone)
        {
            int exitCode = 0;

            try
            {
                EnsureFolder(EventsFolder);

                List<CalendarEventDefinitionSO> definitions = new List<CalendarEventDefinitionSO>(Presets.Length);
                foreach (EventPreset preset in Presets)
                {
                    string path = $"{EventsFolder}/{preset.FileName}";
                    CalendarEventDefinitionSO definition =
                        AssetDatabase.LoadAssetAtPath<CalendarEventDefinitionSO>(path);

                    if (definition == null)
                    {
                        definition = ScriptableObject.CreateInstance<CalendarEventDefinitionSO>();
                        AssetDatabase.CreateAsset(definition, path);
                        ApplyPreset(definition, preset);
                    }

                    definitions.Add(definition);
                }

                EnsureCatalog(definitions);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                Debug.Log($"[Calendar] Content ready. Events: {definitions.Count}.");
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Calendar] Content setup failed: {exception}");
                exitCode = 1;
            }
            finally
            {
                if (exitWhenDone)
                {
                    EditorApplication.Exit(exitCode);
                }
            }
        }

        private static void ApplyPreset(CalendarEventDefinitionSO definition, EventPreset preset)
        {
            SerializedObject serialized = new SerializedObject(definition);
            serialized.FindProperty("_eventId").stringValue = preset.EventId;
            serialized.FindProperty("_displayName").stringValue = preset.DisplayName;
            serialized.FindProperty("_shortDescription").stringValue = preset.ShortDescription;
            serialized.FindProperty("_detailDescription").stringValue = preset.DetailDescription;
            serialized.FindProperty("_weight").intValue = preset.Weight;

            SerializedProperty effects = serialized.FindProperty("_effects");
            effects.arraySize = preset.Effects.Length;
            for (int index = 0; index < preset.Effects.Length; index++)
            {
                SerializedProperty entry = effects.GetArrayElementAtIndex(index);
                entry.FindPropertyRelative("_stat").enumValueIndex = (int)preset.Effects[index].Stat;
                entry.FindPropertyRelative("_mode").enumValueIndex = (int)preset.Effects[index].Mode;
                entry.FindPropertyRelative("_value").doubleValue = preset.Effects[index].Value;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(definition);
        }

        private static void EnsureCatalog(List<CalendarEventDefinitionSO> definitions)
        {
            CalendarEventCatalogSO catalog = AssetDatabase.LoadAssetAtPath<CalendarEventCatalogSO>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<CalendarEventCatalogSO>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }

            SerializedObject serialized = new SerializedObject(catalog);
            SerializedProperty events = serialized.FindProperty("_events");

            // Add only missing presets so a hand-curated order survives a re-run.
            List<int> existingIds = new List<int>();
            for (int index = 0; index < events.arraySize; index++)
            {
                UnityEngine.Object existing = events.GetArrayElementAtIndex(index).objectReferenceValue;
                if (existing != null)
                {
                    existingIds.Add(existing.GetInstanceID());
                }
            }

            foreach (CalendarEventDefinitionSO definition in definitions)
            {
                if (definition == null || existingIds.Contains(definition.GetInstanceID()))
                {
                    continue;
                }

                int index = events.arraySize;
                events.InsertArrayElementAtIndex(index);
                events.GetArrayElementAtIndex(index).objectReferenceValue = definition;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(catalog);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            string name = System.IO.Path.GetFileName(path);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }
    }
}
