using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;

namespace StudioClock.EditorTools
{
    /// <summary>
    /// Builds a dynamic TMP font asset from the W95F font and points every project TMP text at it.
    /// Also makes it the TMP default so new text objects start with it.
    /// </summary>
    public static class TmpFontSetup
    {
        private const string FontPath = "Assets/_Project/Font/W95F.otf";
        private const string FontAssetPath = "Assets/_Project/Font/W95F SDF.asset";
        private const string SettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";
        private const string PrefabFolder = "Assets/_Project/Prefabs";
        private const string ScenePath = "Assets/_Project/Scenes/MainScene.unity";

        // 90 px sampling keeps 20-50 px UI text crisp when downscaled.
        private const int SamplingSize = 90;
        private const int AtlasPadding = 9;
        private const int AtlasSize = 1024;

        [MenuItem("StudioClock/Apply TMP Font")]
        public static void ApplyFromMenu()
        {
            TMP_FontAsset fontAsset = EnsureFontAsset();
            if (fontAsset == null)
            {
                return;
            }

            ApplyDefaultFont(fontAsset);
            int prefabTexts = ApplyToPrefabs(fontAsset);
            int sceneTexts = ApplyToScene(fontAsset);

            AssetDatabase.SaveAssets();
            Debug.Log($"[TMPFont] W95F applied to {prefabTexts} prefab texts and {sceneTexts} scene texts.");
        }

        private static TMP_FontAsset EnsureFontAsset()
        {
            TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            if (existing != null)
            {
                return existing;
            }

            Font font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
            if (font == null)
            {
                Debug.LogError($"[TMPFont] Font missing at {FontPath}.");
                return null;
            }

            TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(
                font,
                SamplingSize,
                AtlasPadding,
                GlyphRenderMode.SDFAA,
                AtlasSize,
                AtlasSize,
                AtlasPopulationMode.Dynamic,
                true);
            fontAsset.name = "W95F SDF";

            AssetDatabase.CreateAsset(fontAsset, FontAssetPath);

            // Atlas textures and material must live inside the font asset file.
            for (int index = 0; index < fontAsset.atlasTextures.Length; index++)
            {
                Texture2D atlas = fontAsset.atlasTextures[index];
                atlas.name = index == 0 ? "W95F Atlas" : $"W95F Atlas {index}";
                AssetDatabase.AddObjectToAsset(atlas, fontAsset);
            }

            fontAsset.material.name = "W95F SDF Material";
            AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(FontAssetPath);

            Debug.Log($"[TMPFont] Created {FontAssetPath}.");
            return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
        }

        private static void ApplyDefaultFont(TMP_FontAsset fontAsset)
        {
            TMP_Settings settings = AssetDatabase.LoadAssetAtPath<TMP_Settings>(SettingsPath);
            if (settings == null)
            {
                Debug.LogWarning($"[TMPFont] TMP Settings missing at {SettingsPath}; new texts keep the old default.");
                return;
            }

            SerializedObject serializedSettings = new SerializedObject(settings);
            serializedSettings.FindProperty("m_defaultFontAsset").objectReferenceValue = fontAsset;
            serializedSettings.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(settings);
        }

        private static int ApplyToPrefabs(TMP_FontAsset fontAsset)
        {
            List<string> prefabPaths = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { PrefabFolder }))
            {
                prefabPaths.Add(AssetDatabase.GUIDToAssetPath(guid));
            }

            int applied = 0;
            foreach (string path in prefabPaths)
            {
                using (PrefabUtility.EditPrefabContentsScope scope = new PrefabUtility.EditPrefabContentsScope(path))
                {
                    TMP_Text[] texts = scope.prefabContentsRoot.GetComponentsInChildren<TMP_Text>(true);
                    foreach (TMP_Text text in texts)
                    {
                        ApplyFont(text, fontAsset);
                        applied++;
                    }
                }
            }

            return applied;
        }

        private static int ApplyToScene(TMP_FontAsset fontAsset)
        {
            Scene scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            TMP_Text[] texts = UnityEngine.Object.FindObjectsByType<TMP_Text>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
            foreach (TMP_Text text in texts)
            {
                ApplyFont(text, fontAsset);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            return texts.Length;
        }

        private static void ApplyFont(TMP_Text text, TMP_FontAsset fontAsset)
        {
            if (text == null || text.font == fontAsset)
            {
                return;
            }

            SerializedObject serializedText = new SerializedObject(text);
            serializedText.FindProperty("m_fontAsset").objectReferenceValue = fontAsset;
            serializedText.FindProperty("m_sharedMaterial").objectReferenceValue = fontAsset.material;
            serializedText.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(text);
        }
    }
}
