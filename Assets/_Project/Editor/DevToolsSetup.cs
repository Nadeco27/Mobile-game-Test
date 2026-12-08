using System;
using StudioClock.Dev;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StudioClock.EditorTools
{
    /// <summary>
    /// Puts the IMGUI debug overlay in the scene so its inspector toggle controls the whole panel.
    /// Previously it spawned itself at runtime, which left no place to switch it off.
    /// </summary>
    public static class DevToolsSetup
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainScene.unity";

        [MenuItem("StudioClock/Build Dev Tools")]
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

                Transform existing = managers.transform.Find("DebugPanel");
                GameObject host = existing != null ? existing.gameObject : new GameObject("DebugPanel");
                if (existing == null)
                {
                    host.transform.SetParent(managers.transform, false);
                }

                GameDebugPanel panel = host.GetComponent<GameDebugPanel>();
                if (panel == null)
                {
                    panel = host.AddComponent<GameDebugPanel>();
                }

                SerializedObject serializedPanel = new SerializedObject(panel);
                SerializedProperty enabledProperty = serializedPanel.FindProperty("_enabled");
                if (enabledProperty == null)
                {
                    throw new InvalidOperationException("GameDebugPanel has no _enabled field; recompile first.");
                }

                // Only seed the default on first creation; hand edits in the inspector survive a re-run.
                if (existing == null)
                {
                    enabledProperty.boolValue = true;
                }

                serializedPanel.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(panel);

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.SaveAssets();

                Debug.Log("[Dev] Debug tools ready. F1 or ` toggles the panel; F2 toggles the voice harness.");
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Dev] Setup failed: {exception}");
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
