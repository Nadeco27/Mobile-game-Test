using System;
using StudioClock.Calendar;
using StudioClock.Core;
using StudioClock.Upgrades;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StudioClock.EditorTools
{
    /// <summary>
    /// Adds the calendar core to the scene and wires it to the economy and save system.
    /// </summary>
    public static class CalendarSetup
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainScene.unity";
        private const string CatalogPath =
            "Assets/_Project/ScriptableObjects/CalendarEvents/CalendarEventCatalog.asset";

        [MenuItem("StudioClock/Build Calendar System")]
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
                Scene scene = EditorSceneManager.GetActiveScene();
                if (scene.path != ScenePath)
                {
                    scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                }

                GameObject managers = GameObject.Find("GameManagers");
                if (managers == null)
                {
                    throw new InvalidOperationException("GameManagers missing from MainScene.");
                }

                ClockEconomyManager economy = UnityEngine.Object.FindFirstObjectByType<ClockEconomyManager>(
                    FindObjectsInactive.Include);
                if (economy == null)
                {
                    throw new InvalidOperationException("ClockEconomyManager missing from MainScene.");
                }

                Transform existing = managers.transform.Find("Calendar");
                GameObject calendarObject = existing != null ? existing.gameObject : new GameObject("Calendar");
                if (existing == null)
                {
                    calendarObject.transform.SetParent(managers.transform, false);
                }

                GameCalendar calendar = calendarObject.GetComponent<GameCalendar>();
                if (calendar == null)
                {
                    calendar = calendarObject.AddComponent<GameCalendar>();
                }

                SerializedObject serializedCalendar = new SerializedObject(calendar);
                serializedCalendar.FindProperty("_economyManager").objectReferenceValue = economy;
                serializedCalendar.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(calendar);

                CalendarEventCatalogSO catalog =
                    AssetDatabase.LoadAssetAtPath<CalendarEventCatalogSO>(CatalogPath);
                if (catalog == null)
                {
                    throw new InvalidOperationException(
                        $"Event catalog missing at {CatalogPath}; run Build Calendar Content first.");
                }

                Transform existingScheduler = managers.transform.Find("CalendarScheduler");
                GameObject schedulerObject = existingScheduler != null
                    ? existingScheduler.gameObject
                    : new GameObject("CalendarScheduler");
                if (existingScheduler == null)
                {
                    schedulerObject.transform.SetParent(managers.transform, false);
                }

                CalendarScheduler scheduler = schedulerObject.GetComponent<CalendarScheduler>();
                if (scheduler == null)
                {
                    scheduler = schedulerObject.AddComponent<CalendarScheduler>();
                }

                SerializedObject serializedScheduler = new SerializedObject(scheduler);
                serializedScheduler.FindProperty("_gameCalendar").objectReferenceValue = calendar;
                serializedScheduler.FindProperty("_catalog").objectReferenceValue = catalog;

                UpgradeManager upgradeManager = UnityEngine.Object.FindFirstObjectByType<UpgradeManager>(
                    FindObjectsInactive.Include);
                serializedScheduler.FindProperty("_upgradeManager").objectReferenceValue = upgradeManager;

                serializedScheduler.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(scheduler);

                Transform existingEffects = managers.transform.Find("CalendarEventEffects");
                GameObject effectsObject = existingEffects != null
                    ? existingEffects.gameObject
                    : new GameObject("CalendarEventEffects");
                if (existingEffects == null)
                {
                    effectsObject.transform.SetParent(managers.transform, false);
                }

                CalendarEventEffectController effectController =
                    effectsObject.GetComponent<CalendarEventEffectController>();
                if (effectController == null)
                {
                    effectController = effectsObject.AddComponent<CalendarEventEffectController>();
                }

                SerializedObject serializedEffects = new SerializedObject(effectController);
                serializedEffects.FindProperty("_gameCalendar").objectReferenceValue = calendar;
                serializedEffects.FindProperty("_scheduler").objectReferenceValue = scheduler;
                serializedEffects.FindProperty("_economyManager").objectReferenceValue = economy;
                serializedEffects.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(effectController);

                SaveSystem saveSystem = UnityEngine.Object.FindFirstObjectByType<SaveSystem>(
                    FindObjectsInactive.Include);
                if (saveSystem == null)
                {
                    throw new InvalidOperationException("SaveSystem missing from MainScene.");
                }

                SerializedObject serializedSave = new SerializedObject(saveSystem);
                serializedSave.FindProperty("_gameCalendar").objectReferenceValue = calendar;
                serializedSave.FindProperty("_calendarScheduler").objectReferenceValue = scheduler;
                serializedSave.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(saveSystem);

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.SaveAssets();

                Debug.Log(
                    "[Calendar] Time core wired: Calendar + CalendarScheduler + CalendarEventEffects + SaveSystem.");
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Calendar] Setup failed: {exception}");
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
    }
}
