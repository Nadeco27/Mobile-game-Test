using System;
using System.IO;
using System.Linq;
using StudioClock.Audio;
using StudioClock.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

namespace StudioClock.EditorTools
{
    /// <summary>
    /// Creates the mixer asset, the central <see cref="AudioManager"/> and wires every audio
    /// consumer to the Master/Music/SFX/VoiceOver groups. Safe to re-run.
    /// </summary>
    public static class AudioSetup
    {
        public const string ScenePath = "Assets/_Project/Scenes/MainScene.unity";
        public const string MixerFolder = "Assets/_Project/Audio";
        public const string MixerPath = MixerFolder + "/GameAudioMixer.mixer";

        private const string MasterGroupName = "Master";
        private const string MusicGroupName = "Music";
        private const string SfxGroupName = "SFX";
        private const string VoiceGroupName = "VoiceOver";

        [MenuItem("StudioClock/Build Audio System")]
        public static void SetupFromMenu()
        {
            Execute(false);
        }

        public static void Build()
        {
            Execute(true);
        }

        public static void Execute(bool exitWhenDone)
        {
            int exitCode = 0;

            try
            {
                SetupAudio();
                Debug.Log("[AudioSetup] Mixer, AudioManager and routing wired.");
            }
            catch (Exception exception)
            {
                Debug.LogError($"[AudioSetup] Setup failed: {exception}");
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

        public static void SetupAudio()
        {
            Scene scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            AudioMixer mixer = LoadMixer();
            AudioMixerGroup master = FindGroup(mixer, MasterGroupName);
            AudioMixerGroup music = FindGroup(mixer, MusicGroupName);
            AudioMixerGroup sfx = FindGroup(mixer, SfxGroupName);
            AudioMixerGroup voice = FindGroup(mixer, VoiceGroupName);

            GameObject managers = GameObject.Find("GameManagers");
            if (managers == null)
            {
                throw new IOException("GameManagers missing - run the stage 3 builder first.");
            }

            Transform audioTransform = managers.transform.Find("AudioManager");
            GameObject audioObject;
            if (audioTransform == null)
            {
                audioObject = new GameObject("AudioManager");
                audioObject.transform.SetParent(managers.transform, false);
            }
            else
            {
                audioObject = audioTransform.gameObject;
            }

            AudioManager manager = audioObject.GetComponent<AudioManager>();
            if (manager == null)
            {
                manager = audioObject.AddComponent<AudioManager>();
            }

            SerializedObject managerSerialized = new SerializedObject(manager);
            managerSerialized.FindProperty("_mixer").objectReferenceValue = mixer;
            managerSerialized.FindProperty("_musicGroup").objectReferenceValue = music;
            managerSerialized.FindProperty("_sfxGroup").objectReferenceValue = sfx;
            managerSerialized.FindProperty("_voiceGroup").objectReferenceValue = voice;
            managerSerialized.ApplyModifiedPropertiesWithoutUndo();

            SaveSystem saveSystem = UnityEngine.Object.FindFirstObjectByType<SaveSystem>(
                FindObjectsInactive.Include);
            if (saveSystem != null)
            {
                SerializedObject saveSerialized = new SerializedObject(saveSystem);
                saveSerialized.FindProperty("_audioManager").objectReferenceValue = manager;
                saveSerialized.ApplyModifiedPropertiesWithoutUndo();
            }
            else
            {
                Debug.LogWarning("[AudioSetup] SaveSystem not found; volume persistence left unwired.");
            }

            ProceduralMumbleSynthesizer synthesizer =
                UnityEngine.Object.FindFirstObjectByType<ProceduralMumbleSynthesizer>(
                    FindObjectsInactive.Include);
            if (synthesizer != null)
            {
                SerializedObject synthSerialized = new SerializedObject(synthesizer);
                synthSerialized.FindProperty("_voiceMixerGroup").objectReferenceValue = voice;
                synthSerialized.FindProperty("_sfxMixerGroup").objectReferenceValue = sfx;
                synthSerialized.ApplyModifiedPropertiesWithoutUndo();
            }

            // Master is only used for the exposed parameter; keep the reference for validation.
            if (master == null)
            {
                Debug.LogWarning("[AudioSetup] Master group not found in mixer.");
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
        }

        private static AudioMixer LoadMixer()
        {
            if (!Directory.Exists(MixerFolder))
            {
                Directory.CreateDirectory(MixerFolder);
            }

            AssetDatabase.ImportAsset(MixerPath, ImportAssetOptions.ForceUpdate);
            AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            if (mixer == null)
            {
                throw new IOException($"AudioMixer missing at {MixerPath}.");
            }

            return mixer;
        }

        private static AudioMixerGroup FindGroup(AudioMixer mixer, string groupName)
        {
            AudioMixerGroup group = AssetDatabase
                .LoadAllAssetsAtPath(MixerPath)
                .OfType<AudioMixerGroup>()
                .FirstOrDefault(candidate => candidate != null && candidate.name == groupName);

            if (group == null)
            {
                throw new InvalidOperationException(
                    $"Mixer '{mixer.name}' has no '{groupName}' group.");
            }

            return group;
        }
    }
}
