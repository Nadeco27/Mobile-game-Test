using System.Collections.Generic;
using StudioClock.Data;
using StudioClock.Upgrades;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StudioClock.EditorTools
{
    /// <summary>
    /// Assigns every upgrade definition asset to the scene's UpgradeManager.
    /// Order follows the enum so the shop shows click, auto, then gold.
    /// Re-run after adding a new definition asset.
    /// </summary>
    public static class UpgradeDefinitionWiring
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainScene.unity";
        private const string DefinitionFolder = "Assets/_Project/ScriptableObjects";

        [MenuItem("StudioClock/Wire Upgrade Definitions")]
        public static void WireFromMenu()
        {
            // Open the scene before loading definitions: opening a scene can unload
            // freshly created assets, which would leave null entries in the list.
            Scene scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            List<UpgradeDefinitionSO> definitions = LoadDefinitions();
            if (definitions.Count == 0)
            {
                Debug.LogError($"[UpgradeWiring] No definitions found in {DefinitionFolder}.");
                return;
            }

            UpgradeManager manager = Object.FindFirstObjectByType<UpgradeManager>(FindObjectsInactive.Include);
            if (manager == null)
            {
                Debug.LogError("[UpgradeWiring] UpgradeManager missing from MainScene.");
                return;
            }

            SerializedObject serializedManager = new SerializedObject(manager);
            SerializedProperty definitionList = serializedManager.FindProperty("_definitions");
            definitionList.arraySize = definitions.Count;
            for (int index = 0; index < definitions.Count; index++)
            {
                definitionList.GetArrayElementAtIndex(index).objectReferenceValue = definitions[index];
            }

            serializedManager.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(manager);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();

            Debug.Log($"[UpgradeWiring] Assigned {definitions.Count} definitions to UpgradeManager.");
        }

        private static List<UpgradeDefinitionSO> LoadDefinitions()
        {
            string[] guids = AssetDatabase.FindAssets("t:UpgradeDefinitionSO", new[] { DefinitionFolder });
            List<UpgradeDefinitionSO> definitions = new List<UpgradeDefinitionSO>(guids.Length);
            foreach (string guid in guids)
            {
                UpgradeDefinitionSO definition = AssetDatabase.LoadAssetAtPath<UpgradeDefinitionSO>(
                    AssetDatabase.GUIDToAssetPath(guid));
                if (definition != null)
                {
                    definitions.Add(definition);
                }
            }

            definitions.Sort((left, right) =>
            {
                int byType = ((int)left.UpgradeType).CompareTo((int)right.UpgradeType);
                return byType != 0 ? byType : string.CompareOrdinal(left.UpgradeId, right.UpgradeId);
            });

            return definitions;
        }
    }
}
