using System;
using System.Collections.Generic;
using EasyTextEffects;
using EasyTextEffects.Effects;
using StudioClock.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StudioClock.EditorTools
{
    /// <summary>
    /// Attaches the Easy Text Effects component to the dialogue body and registers the tag effects.
    /// Tag syntax stays authored in the dialogue assets: <link=wave>animated words</link>.
    /// </summary>
    public static class DialogueTextEffectsSetup
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainScene.unity";
        private const string EffectFolder = "Assets/Samples/Easy Text Effects/Effects";
        private const int UpdatesPerSecond = 60;

        // Curated sample effects; keep tags unique because the first match wins.
        private static readonly (string Tag, string FileName)[] TagEffects =
        {
            ("wave", "Move_Wave.asset"),
            ("bounce", "Move_Bounce.asset"),
            ("shake", "Move_Shake.asset"),
            ("wiggle", "Move_Wiggle.asset"),
            ("size", "Scale_Default.asset"),
            ("rotate", "Rotate_Default.asset"),
            ("pendulum", "Rotate_Pendulum.asset"),
            ("title", "Color_Title.asset")
        };

        [MenuItem("StudioClock/Add Dialogue Text Effects")]
        public static void SetupFromMenu()
        {
            Execute(false);
        }

        public static void Build()
        {
            Execute(true);
        }

        /// <summary>
        /// Shared with DialogueSetup so rebuilding the overlay keeps the effects wired.
        /// </summary>
        public static void ApplyTo(DialogueView view)
        {
            if (view == null)
            {
                throw new ArgumentNullException(nameof(view));
            }

            Transform bodyTransform = view.transform.Find("DialoguePanel/BodyText");
            TMP_Text bodyText = bodyTransform != null ? bodyTransform.GetComponent<TMP_Text>() : null;
            if (bodyText == null)
            {
                throw new InvalidOperationException("BodyText missing under DialoguePanel.");
            }

            TextEffect textEffect = bodyText.GetComponent<TextEffect>();
            if (textEffect == null)
            {
                textEffect = bodyText.gameObject.AddComponent<TextEffect>();
            }

            List<TextEffectInstance> effects = LoadTagEffects();
            SerializedObject serializedEffect = new SerializedObject(textEffect);
            serializedEffect.FindProperty("text").objectReferenceValue = bodyText;
            serializedEffect.FindProperty("usePreset").boolValue = false;
            serializedEffect.FindProperty("updatesPerSecond").intValue = UpdatesPerSecond;

            SerializedProperty entries = serializedEffect.FindProperty("tagEffects");
            entries.arraySize = effects.Count;
            for (int index = 0; index < effects.Count; index++)
            {
                SerializedProperty entry = entries.GetArrayElementAtIndex(index);
                entry.FindPropertyRelative("triggerWhen").enumValueIndex = 0;
                entry.FindPropertyRelative("effect").objectReferenceValue = effects[index];
            }

            serializedEffect.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(textEffect);

            SerializedObject serializedView = new SerializedObject(view);
            serializedView.FindProperty("_textEffect").objectReferenceValue = textEffect;
            serializedView.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(view);
        }

        private static List<TextEffectInstance> LoadTagEffects()
        {
            List<TextEffectInstance> effects = new List<TextEffectInstance>(TagEffects.Length);

            foreach ((string tag, string fileName) in TagEffects)
            {
                string path = $"{EffectFolder}/{fileName}";
                TextEffectInstance effect = AssetDatabase.LoadAssetAtPath<TextEffectInstance>(path);
                if (effect == null)
                {
                    Debug.LogWarning($"[DialogueEffects] Missing effect asset for '{tag}': {path}");
                    continue;
                }

                effects.Add(effect);
            }

            return effects;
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

                DialogueView view = UnityEngine.Object.FindFirstObjectByType<DialogueView>(
                    FindObjectsInactive.Include);
                if (view == null)
                {
                    throw new InvalidOperationException("DialogueRoot missing; run Build Dialogue System first.");
                }

                ApplyTo(view);

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.SaveAssets();

                Debug.Log($"[DialogueEffects] Registered {LoadTagEffects().Count} tag effects on BodyText.");
            }
            catch (Exception exception)
            {
                Debug.LogError($"[DialogueEffects] Setup failed: {exception}");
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
