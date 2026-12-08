using System;
using System.Collections.Generic;
using StudioClock.Audio;
using StudioClock.Data;
using StudioClock.Dev;
using StudioClock.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StudioClock.EditorTools
{
    /// <summary>
    /// Creates the voice presets, the speaker registry and the scene harness.
    /// Existing preset assets are left untouched so hand tuning survives a re-run.
    /// </summary>
    public static class MumbleVoiceSetup
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainScene.unity";
        private const string VoicesFolder = "Assets/_Project/ScriptableObjects/Voices";
        private const string RegistryPath = VoicesFolder + "/SpeakerVoiceRegistry.asset";
        private const string FontPath = "Assets/_Project/Font/W95F SDF.asset";

        private sealed class VoicePreset
        {
            public string FileName;
            public string CharacterId;
            public string CharacterName;
            public float PitchHz;
            public float Breathiness;
            public float PitchJitter;
            public float FormantScale;
            public float MouthOpenness;
            public float WobbleRateHz;
            public float WobbleDepth;
            public float Speed;
        }

        private static readonly VoicePreset[] Presets =
        {
            new VoicePreset
            {
                FileName = "Voice_Default.asset",
                CharacterId = "voice_default",
                CharacterName = "Elias Vane",
                PitchHz = 140f,
                Breathiness = 0.15f,
                PitchJitter = 0.03f,
                FormantScale = 1f,
                MouthOpenness = 0.95f,
                WobbleRateHz = 0f,
                WobbleDepth = 0f,
                Speed = 1f
            },
            new VoicePreset
            {
                FileName = "Voice_DeepGuard.asset",
                CharacterId = "voice_deep_guard",
                CharacterName = "Captain Rook",
                PitchHz = 95f,
                Breathiness = 0.28f,
                PitchJitter = 0.025f,
                FormantScale = 0.88f,
                MouthOpenness = 0.85f,
                WobbleRateHz = 0f,
                WobbleDepth = 0f,
                Speed = 0.92f
            },
            new VoicePreset
            {
                FileName = "Voice_BrightYouth.asset",
                CharacterId = "voice_bright_youth",
                CharacterName = "Pip",
                PitchHz = 280f,
                Breathiness = 0.12f,
                PitchJitter = 0.05f,
                FormantScale = 1.32f,
                MouthOpenness = 1.05f,
                WobbleRateHz = 0f,
                WobbleDepth = 0f,
                Speed = 1.15f
            },
            new VoicePreset
            {
                FileName = "Voice_Elderly.asset",
                CharacterId = "voice_elderly",
                CharacterName = "Madame Vell",
                PitchHz = 120f,
                Breathiness = 0.35f,
                PitchJitter = 0.06f,
                FormantScale = 0.97f,
                MouthOpenness = 0.75f,
                WobbleRateHz = 2f,
                WobbleDepth = 0.02f,
                Speed = 0.82f
            }
        };

        [MenuItem("StudioClock/Build Mumble Voice System")]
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
                List<CharacterVoiceProfileSO> profiles = EnsurePresets();
                SpeakerVoiceRegistrySO registry = EnsureRegistry(profiles);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                // Opening a scene can invalidate asset instances loaded before it, so reload by path.
                Scene scene = EditorSceneManager.GetActiveScene();
                if (scene.path != ScenePath)
                {
                    scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                }

                profiles = LoadPresets();
                registry = AssetDatabase.LoadAssetAtPath<SpeakerVoiceRegistrySO>(RegistryPath);

                WireScene(profiles, registry);

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.SaveAssets();

                Debug.Log($"[Mumble] Voice system ready. Profiles: {profiles.Count}.");
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Mumble] Setup failed: {exception}");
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

        private static List<CharacterVoiceProfileSO> EnsurePresets()
        {
            EnsureFolder(VoicesFolder);
            List<CharacterVoiceProfileSO> profiles = new List<CharacterVoiceProfileSO>(Presets.Length);

            foreach (VoicePreset preset in Presets)
            {
                string path = $"{VoicesFolder}/{preset.FileName}";
                CharacterVoiceProfileSO profile = AssetDatabase.LoadAssetAtPath<CharacterVoiceProfileSO>(path);

                if (profile == null)
                {
                    profile = ScriptableObject.CreateInstance<CharacterVoiceProfileSO>();
                    AssetDatabase.CreateAsset(profile, path);
                    ApplyPreset(profile, preset);
                }

                profiles.Add(profile);
            }

            return profiles;
        }

        private static void ApplyPreset(CharacterVoiceProfileSO profile, VoicePreset preset)
        {
            SerializedObject serialized = new SerializedObject(profile);
            serialized.FindProperty("_characterId").stringValue = preset.CharacterId;
            serialized.FindProperty("_characterName").stringValue = preset.CharacterName;
            serialized.FindProperty("_basePitchHz").floatValue = preset.PitchHz;
            serialized.FindProperty("_breathiness").floatValue = preset.Breathiness;
            serialized.FindProperty("_pitchJitter").floatValue = preset.PitchJitter;
            serialized.FindProperty("_formantScale").floatValue = preset.FormantScale;
            serialized.FindProperty("_mouthOpenness").floatValue = preset.MouthOpenness;
            serialized.FindProperty("_wobbleRateHz").floatValue = preset.WobbleRateHz;
            serialized.FindProperty("_wobbleDepth").floatValue = preset.WobbleDepth;
            serialized.FindProperty("_speakingSpeedMultiplier").floatValue = preset.Speed;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(profile);
        }

        private static SpeakerVoiceRegistrySO EnsureRegistry(List<CharacterVoiceProfileSO> profiles)
        {
            SpeakerVoiceRegistrySO registry = AssetDatabase.LoadAssetAtPath<SpeakerVoiceRegistrySO>(RegistryPath);
            if (registry == null)
            {
                registry = ScriptableObject.CreateInstance<SpeakerVoiceRegistrySO>();
                AssetDatabase.CreateAsset(registry, RegistryPath);
            }

            SerializedObject serialized = new SerializedObject(registry);
            SerializedProperty list = serialized.FindProperty("_profiles");
            list.arraySize = profiles.Count;

            for (int index = 0; index < profiles.Count; index++)
            {
                list.GetArrayElementAtIndex(index).objectReferenceValue = profiles[index];
            }

            serialized.FindProperty("_defaultIndex").intValue = 0;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(registry);
            return registry;
        }

        private static List<CharacterVoiceProfileSO> LoadPresets()
        {
            List<CharacterVoiceProfileSO> profiles = new List<CharacterVoiceProfileSO>(Presets.Length);

            foreach (VoicePreset preset in Presets)
            {
                CharacterVoiceProfileSO profile =
                    AssetDatabase.LoadAssetAtPath<CharacterVoiceProfileSO>($"{VoicesFolder}/{preset.FileName}");
                if (profile == null)
                {
                    throw new InvalidOperationException($"Voice preset missing after creation: {preset.FileName}");
                }

                profiles.Add(profile);
            }

            return profiles;
        }

        private static void WireScene(List<CharacterVoiceProfileSO> profiles, SpeakerVoiceRegistrySO registry)
        {
            if (registry == null)
            {
                throw new InvalidOperationException("Speaker registry missing.");
            }

            GameObject managers = GameObject.Find("GameManagers");
            if (managers == null)
            {
                throw new InvalidOperationException("GameManagers missing from MainScene.");
            }

            Transform voiceTransform = managers.transform.Find("MumbleVoice");
            GameObject voiceObject = voiceTransform != null
                ? voiceTransform.gameObject
                : new GameObject("MumbleVoice");

            if (voiceTransform == null)
            {
                voiceObject.transform.SetParent(managers.transform, false);
            }

            ProceduralMumbleSynthesizer synthesizer = EnsureComponent<ProceduralMumbleSynthesizer>(voiceObject);
            MumbleDialogueController controller = EnsureComponent<MumbleDialogueController>(voiceObject);

            SerializedObject serializedSynthesizer = new SerializedObject(synthesizer);
            serializedSynthesizer.FindProperty("_masterVolume").floatValue = 0.7f;
            // Six sources cover overlapping syllables at the faster reveal cadence.
            serializedSynthesizer.FindProperty("_voicePoolSize").intValue = 6;
            serializedSynthesizer.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(synthesizer);

            SerializedObject serializedController = new SerializedObject(controller);
            serializedController.FindProperty("_synthesizer").objectReferenceValue = synthesizer;
            serializedController.FindProperty("_voiceRegistry").objectReferenceValue = registry;
            serializedController.FindProperty("_fallbackProfile").objectReferenceValue = profiles[0];
            serializedController.FindProperty("_baseCharacterDelaySeconds").floatValue =
                DialogueProsodyParser.BaseCharacterDelaySeconds;
            serializedController.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(controller);

            WireHarness(controller, profiles);
            WireStoryDialogue(controller);
        }

        private static void WireHarness(MumbleDialogueController controller, List<CharacterVoiceProfileSO> profiles)
        {
            GameObject uiRoot = GameObject.Find("UIRoot");
            if (uiRoot == null)
            {
                throw new InvalidOperationException("UIRoot missing from MainScene.");
            }

            Transform harnessTransform = uiRoot.transform.Find("MumbleTestRoot");
            GameObject harnessObject = harnessTransform != null
                ? harnessTransform.gameObject
                : new GameObject("MumbleTestRoot", typeof(RectTransform));

            if (harnessTransform == null)
            {
                harnessObject.transform.SetParent(uiRoot.transform, false);
            }

            RectTransform rect = harnessObject.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            MumbleTestHarness harness = EnsureComponent<MumbleTestHarness>(harnessObject);

            SerializedObject serializedHarness = new SerializedObject(harness);
            serializedHarness.FindProperty("_controller").objectReferenceValue = controller;

            SerializedProperty profileList = serializedHarness.FindProperty("_profiles");
            profileList.arraySize = profiles.Count;
            for (int index = 0; index < profiles.Count; index++)
            {
                profileList.GetArrayElementAtIndex(index).objectReferenceValue = profiles[index];
            }

            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (font != null)
            {
                serializedHarness.FindProperty("_font").objectReferenceValue = font;
            }

            serializedHarness.FindProperty("_showHarness").boolValue = true;
            serializedHarness.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(harness);

            // Story dialogue owns the last sibling slot; keep the harness behind it.
            Transform dialogueRoot = uiRoot.transform.Find("DialogueRoot");
            if (dialogueRoot != null)
            {
                harnessObject.transform.SetSiblingIndex(dialogueRoot.GetSiblingIndex());
            }
        }

        private static void WireStoryDialogue(MumbleDialogueController controller)
        {
            DialogueView view = UnityEngine.Object.FindFirstObjectByType<DialogueView>(FindObjectsInactive.Include);
            if (view == null)
            {
                Debug.LogWarning("[Mumble] DialogueView missing; story lines will stay silent.");
                return;
            }

            SerializedObject serializedView = new SerializedObject(view);
            SerializedProperty voiceProperty = serializedView.FindProperty("_voice");
            if (voiceProperty == null)
            {
                throw new InvalidOperationException("DialogueView has no voice field; recompile the scripts first.");
            }

            voiceProperty.objectReferenceValue = controller;

            // Keep the no-voice fallback typing at the same cadence as the spoken track.
            SerializedProperty delayProperty = serializedView.FindProperty("_characterDelaySeconds");
            if (delayProperty != null)
            {
                delayProperty.floatValue = DialogueProsodyParser.BaseCharacterDelaySeconds;
            }

            serializedView.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(view);

            Debug.Log("[Mumble] Story dialogue wired to the voice track.");
        }

        private static T EnsureComponent<T>(GameObject host) where T : Component
        {
            T component = host.GetComponent<T>();
            if (component == null)
            {
                component = host.AddComponent<T>();
            }

            return component;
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
