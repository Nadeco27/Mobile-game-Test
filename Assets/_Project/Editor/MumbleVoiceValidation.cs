using System;
using System.Collections.Generic;
using StudioClock.Audio;
using StudioClock.Data;
using StudioClock.Dev;
using StudioClock.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StudioClock.EditorTools
{
    /// <summary>
    /// Headless check: every preset must bake non-silent audio and the scene must stay wired.
    /// </summary>
    public static class MumbleVoiceValidation
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainScene.unity";
        private const string VoicesFolder = "Assets/_Project/ScriptableObjects/Voices";

        [MenuItem("StudioClock/Validate Mumble Voice System")]
        public static void Run()
        {
            int exitCode = 0;

            try
            {
                ValidatePresets();
                ValidateScene();
                Debug.Log("[Mumble] Validation passed.");
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Mumble] Validation failed: {exception}");
                exitCode = 1;
            }
            finally
            {
                EditorApplication.Exit(exitCode);
            }
        }

        private static void ValidatePresets()
        {
            string[] guids = AssetDatabase.FindAssets("t:CharacterVoiceProfileSO", new[] { VoicesFolder });
            if (guids.Length < 4)
            {
                throw new InvalidOperationException($"Expected 4 voice presets, found {guids.Length}.");
            }

            GameObject host = new GameObject("MumbleValidationHost");
            host.hideFlags = HideFlags.HideAndDontSave;
            ProceduralMumbleSynthesizer synthesizer = host.AddComponent<ProceduralMumbleSynthesizer>();

            try
            {
                foreach (string guid in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    CharacterVoiceProfileSO profile = AssetDatabase.LoadAssetAtPath<CharacterVoiceProfileSO>(path);
                    if (profile == null)
                    {
                        continue;
                    }

                    AudioClip clip = synthesizer.BuildPreviewClip(profile);
                    if (clip == null)
                    {
                        throw new InvalidOperationException($"Preview clip null for {profile.name}.");
                    }

                    float[] samples = new float[clip.samples * clip.channels];
                    if (!clip.GetData(samples, 0))
                    {
                        throw new InvalidOperationException($"Could not read bake for {profile.name}.");
                    }

                    float sum = 0f;
                    foreach (float sample in samples)
                    {
                        sum += sample * sample;
                    }

                    float rms = Mathf.Sqrt(sum / samples.Length);
                    if (rms < 0.02f)
                    {
                        throw new InvalidOperationException($"Silent bake for {profile.name}. RMS {rms:0.0000}.");
                    }

                    Debug.Log($"[Mumble] {profile.CharacterName}: {clip.length:0.00}s montage, RMS {rms:0.000}.");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        private static void ValidateScene()
        {
            Scene scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            MumbleDialogueController controller =
                UnityEngine.Object.FindFirstObjectByType<MumbleDialogueController>(FindObjectsInactive.Include);
            ProceduralMumbleSynthesizer synthesizer =
                UnityEngine.Object.FindFirstObjectByType<ProceduralMumbleSynthesizer>(FindObjectsInactive.Include);
            MumbleTestHarness harness =
                UnityEngine.Object.FindFirstObjectByType<MumbleTestHarness>(FindObjectsInactive.Include);

            if (controller == null || synthesizer == null || harness == null)
            {
                throw new InvalidOperationException("Mumble scene objects missing.");
            }

            SerializedObject serializedController = new SerializedObject(controller);
            foreach (string field in new[] { "_synthesizer", "_voiceRegistry", "_fallbackProfile" })
            {
                if (serializedController.FindProperty(field).objectReferenceValue == null)
                {
                    throw new InvalidOperationException($"Controller field not wired: {field}");
                }
            }

            SerializedObject serializedHarness = new SerializedObject(harness);
            SerializedProperty profiles = serializedHarness.FindProperty("_profiles");
            if (profiles.arraySize < 4)
            {
                throw new InvalidOperationException("Harness profile list incomplete.");
            }

            SpeakerVoiceRegistrySO registry =
                serializedController.FindProperty("_voiceRegistry").objectReferenceValue as SpeakerVoiceRegistrySO;
            if (registry == null || registry.Profiles.Count < 4)
            {
                throw new InvalidOperationException("Registry profile list incomplete.");
            }

            foreach (CharacterVoiceProfileSO profile in registry.Profiles)
            {
                if (profile == null || registry.Resolve(profile.CharacterName) != profile)
                {
                    throw new InvalidOperationException("Registry lookup failed for a profile.");
                }
            }

            Debug.Log($"[Mumble] Scene wired. Registry profiles: {registry.Profiles.Count}.");

            DialogueView storyView = UnityEngine.Object.FindFirstObjectByType<DialogueView>(FindObjectsInactive.Include);
            if (storyView == null)
            {
                throw new InvalidOperationException("DialogueView missing; story dialogue cannot speak.");
            }

            SerializedObject serializedStoryView = new SerializedObject(storyView);
            if (serializedStoryView.FindProperty("_voice").objectReferenceValue != controller)
            {
                throw new InvalidOperationException("DialogueView is not wired to the mumble voice track.");
            }

            Debug.Log("[Mumble] Story dialogue view wired.");
        }
    }
}
