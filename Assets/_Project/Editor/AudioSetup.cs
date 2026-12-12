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

        private const string Music1Path = MixerFolder + "/Music/Music 1.mp3";
        private const string Music2Path = MixerFolder + "/Music/Music 2.mp3";
        private const string ButtonClickPath = MixerFolder + "/SFX/Button Click.wav";
        private const string ClockHitPath = MixerFolder + "/SFX/Clock Hit.wav";
        private const string EventPlayPath = MixerFolder + "/SFX/Event Play.wav";
        private const string GainRewardPath = MixerFolder + "/SFX/Gain Reward.wav";
        private const string PaperSlidePath = MixerFolder + "/SFX/Paper.wav";
        private const string PickupBankPath = MixerFolder + "/SFX/Pickup bank.wav";
        private const string RewardIdlePath = MixerFolder + "/SFX/Reward Idle.wav";
        private const string SignPaperPath = MixerFolder + "/SFX/Sign.wav";
        private const string UpgradePurchasePath = MixerFolder + "/SFX/Upgrade Purchase.wav";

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
            managerSerialized.FindProperty("_autoPlayMusicId").stringValue = "music";
            managerSerialized.ApplyModifiedPropertiesWithoutUndo();

            ConfigureImports();
            WireSoundCatalog(manager);

            if (managers.GetComponent<ButtonClickSfxBinder>() == null)
            {
                managers.AddComponent<ButtonClickSfxBinder>();
            }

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

            StudioClock.Calendar.CalendarEventEffectController eventEffects =
                UnityEngine.Object.FindFirstObjectByType<
                    StudioClock.Calendar.CalendarEventEffectController>(
                    FindObjectsInactive.Include);
            if (eventEffects != null && saveSystem != null)
            {
                SerializedObject effectsSerialized = new SerializedObject(eventEffects);
                effectsSerialized.FindProperty("_saveSystem").objectReferenceValue = saveSystem;
                effectsSerialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(eventEffects);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
        }

        private static void ConfigureImports()
        {
            ConfigureMusicImport(Music1Path);
            ConfigureMusicImport(Music2Path);

            ConfigureSfxImport(ButtonClickPath);
            ConfigureSfxImport(ClockHitPath);
            ConfigureSfxImport(EventPlayPath);
            ConfigureSfxImport(GainRewardPath);
            ConfigureSfxImport(PaperSlidePath);
            ConfigureSfxImport(PickupBankPath);
            ConfigureSfxImport(RewardIdlePath);
            ConfigureSfxImport(SignPaperPath);
            ConfigureSfxImport(UpgradePurchasePath);
        }

        private static void ConfigureMusicImport(string path)
        {
            if (!(AssetImporter.GetAtPath(path) is AudioImporter importer))
            {
                Debug.LogWarning($"[AudioSetup] Missing music import at {path}.");
                return;
            }

            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            // Long tracks stream from disk; Vorbis at 0.7 is transparent enough for music.
            settings.loadType = AudioClipLoadType.Streaming;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.7f;
            settings.preloadAudioData = false;
            importer.defaultSampleSettings = settings;
            importer.loadInBackground = true;
            importer.SaveAndReimport();
        }

        private static void ConfigureSfxImport(string path)
        {
            if (!(AssetImporter.GetAtPath(path) is AudioImporter importer))
            {
                Debug.LogWarning($"[AudioSetup] Missing SFX import at {path}.");
                return;
            }

            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            // Short clips stay uncompressed so rapid clicks and clock taps never decode late.
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.PCM;
            settings.preloadAudioData = true;
            importer.defaultSampleSettings = settings;
            importer.loadInBackground = false;
            importer.SaveAndReimport();
        }

        private static void WireSoundCatalog(AudioManager manager)
        {
            SerializedObject serialized = new SerializedObject(manager);
            SerializedProperty sounds = serialized.FindProperty("_sounds");

            ConfigureSound(
                sounds,
                "music",
                SoundChannel.Music,
                false,
                0f,
                1f,
                LoadClip(Music1Path),
                LoadClip(Music2Path));
            ConfigureSound(
                sounds,
                "button_click",
                SoundChannel.Sfx,
                true,
                0.5f,
                1f,
                LoadClip(ButtonClickPath));
            ConfigureSound(
                sounds,
                "clock_hit",
                SoundChannel.Sfx,
                true,
                0.5f,
                1f,
                LoadClip(ClockHitPath));
            ConfigureSound(
                sounds,
                "event_play",
                SoundChannel.Sfx,
                false,
                0f,
                1f,
                LoadClip(EventPlayPath));
            ConfigureSound(
                sounds,
                "gain_reward",
                SoundChannel.Sfx,
                false,
                0f,
                1f,
                LoadClip(GainRewardPath));
            ConfigureSound(
                sounds,
                "paper_slide",
                SoundChannel.Sfx,
                false,
                0f,
                1f,
                LoadClip(PaperSlidePath));
            ConfigureSound(
                sounds,
                "pickup_bank_reward",
                SoundChannel.Sfx,
                false,
                0f,
                1f,
                LoadClip(PickupBankPath));
            ConfigureSound(
                sounds,
                "reward_idle",
                SoundChannel.Sfx,
                false,
                0f,
                1f,
                LoadClip(RewardIdlePath));
            ConfigureSound(
                sounds,
                "sign_paper",
                SoundChannel.Sfx,
                false,
                0f,
                1f,
                LoadClip(SignPaperPath));
            ConfigureSound(
                sounds,
                "upgrade_purchase",
                SoundChannel.Sfx,
                false,
                0f,
                0.8f,
                LoadClip(UpgradePurchasePath));

            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(manager);
        }

        private static void ConfigureSound(
            SerializedProperty sounds,
            string id,
            SoundChannel channel,
            bool randomizePitch,
            float pitchRandomization,
            float volume,
            params AudioClip[] clips)
        {
            SerializedProperty entry = EnsureSound(sounds, id, channel);
            entry.FindPropertyRelative("_channel").enumValueIndex = (int)channel;
            entry.FindPropertyRelative("_volume").floatValue = volume;
            entry.FindPropertyRelative("_loop").boolValue = false;
            entry.FindPropertyRelative("_randomizePitch").boolValue = randomizePitch;
            entry.FindPropertyRelative("_pitchRandomization").floatValue = pitchRandomization;

            SerializedProperty list = entry.FindPropertyRelative("_clips");
            list.arraySize = clips != null ? clips.Length : 0;
            for (int index = 0; index < list.arraySize; index++)
            {
                list.GetArrayElementAtIndex(index).objectReferenceValue = clips[index];
            }
        }

        private static SerializedProperty EnsureSound(
            SerializedProperty sounds,
            string id,
            SoundChannel channel)
        {
            for (int index = 0; index < sounds.arraySize; index++)
            {
                SerializedProperty candidate = sounds.GetArrayElementAtIndex(index);
                if (candidate.FindPropertyRelative("_id").stringValue == id)
                {
                    return candidate;
                }
            }

            sounds.InsertArrayElementAtIndex(sounds.arraySize);
            SerializedProperty entry = sounds.GetArrayElementAtIndex(sounds.arraySize - 1);
            entry.FindPropertyRelative("_id").stringValue = id;
            entry.FindPropertyRelative("_channel").enumValueIndex = (int)channel;
            entry.FindPropertyRelative("_volume").floatValue = 1f;
            entry.FindPropertyRelative("_loop").boolValue = false;
            entry.FindPropertyRelative("_randomizePitch").boolValue = false;
            entry.FindPropertyRelative("_pitchRandomization").floatValue = 0f;
            entry.FindPropertyRelative("_clips").arraySize = 0;
            return entry;
        }

        private static AudioClip LoadClip(string path)
        {
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip == null)
            {
                Debug.LogWarning($"[AudioSetup] Clip missing at {path}.");
            }

            return clip;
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
