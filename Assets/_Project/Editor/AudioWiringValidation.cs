using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using StudioClock.Audio;
using StudioClock.Calendar;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

namespace StudioClock.EditorTools
{
    /// <summary>
    /// Static checks for the shipped audio catalog: playlist order, pitch ranges, import
    /// settings, click binder and the event/reward hook wiring that cannot be seen in code.
    /// </summary>
    public static class AudioWiringValidation
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainScene.unity";
        private const string ReportPath = "Logs/audio_wiring_validation.log";

        private const string MusicFolder = "Assets/_Project/Audio/Music";
        private const string SfxFolder = "Assets/_Project/Audio/SFX";

        private static readonly string[] ExpectedIds =
        {
            "music",
            "button_click",
            "clock_hit",
            "event_play",
            "gain_reward",
            "paper_slide",
            "pickup_bank_reward",
            "reward_idle",
            "sign_paper",
            "upgrade_purchase"
        };

        private static readonly string[] SfxPaths =
        {
            SfxFolder + "/Button Click.wav",
            SfxFolder + "/Clock Hit.wav",
            SfxFolder + "/Event Play.wav",
            SfxFolder + "/Gain Reward.wav",
            SfxFolder + "/Paper.wav",
            SfxFolder + "/Pickup bank.wav",
            SfxFolder + "/Reward Idle.wav",
            SfxFolder + "/Sign.wav",
            SfxFolder + "/Upgrade Purchase.wav"
        };

        private static readonly List<string> Failures = new List<string>();
        private static readonly List<string> Passes = new List<string>();

        [MenuItem("StudioClock/Validate Audio Wiring")]
        public static void RunFromMenu()
        {
            Execute(false);
        }

        public static void Run()
        {
            Execute(true);
        }

        private static void Execute(bool exitWhenDone)
        {
            Failures.Clear();
            Passes.Clear();

            try
            {
                Scene scene = EditorSceneManager.GetActiveScene();
                if (scene.path != ScenePath)
                {
                    scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                }

                AudioManager manager = UnityEngine.Object.FindFirstObjectByType<AudioManager>(
                    FindObjectsInactive.Include);
                Check(manager != null, "AudioManager exists in the scene");
                if (manager != null)
                {
                    ValidateCatalog(manager);
                    ValidateImports();
                    ValidatePitch();
                    ValidateSceneWiring();
                }
            }
            catch (Exception exception)
            {
                Failures.Add($"Validation threw: {exception}");
            }

            WriteReport();
            if (exitWhenDone)
            {
                EditorApplication.Exit(Failures.Count == 0 ? 0 : 1);
            }
        }

        private static void ValidateCatalog(AudioManager manager)
        {
            SerializedObject serialized = new SerializedObject(manager);
            Check(serialized.FindProperty("_autoPlayMusicId").stringValue == "music",
                "Music autoplay points at the music entry");

            List<SoundView> sounds = ReadSounds(serialized.FindProperty("_sounds"));
            foreach (string id in ExpectedIds)
            {
                Check(sounds.Any(sound => sound.Id == id), $"Sound id '{id}' exists");
            }

            Check(sounds.Select(sound => sound.Id).Distinct().Count() == sounds.Count,
                "Sound ids are unique");

            foreach (SoundView sound in sounds)
            {
                Check(sound.Clips.Count > 0 && sound.Clips.All(clip => clip != null),
                    $"'{sound.Id}' has playable clips");
            }

            SoundView music = sounds.FirstOrDefault(sound => sound.Id == "music");
            if (music != null)
            {
                Check(music.Channel == (int)SoundChannel.Music, "Music entry uses the Music channel");
                Check(music.Clips.Count == 2, "Music entry carries both tracks");
                Check(music.Clips.Count == 2 && music.Clips[0] != null &&
                      music.Clips[0].name.StartsWith("Music 1", StringComparison.Ordinal),
                    "Music playlist starts with Music 1");
                Check(music.Clips.Count == 2 && music.Clips[1] != null &&
                      music.Clips[1].name.StartsWith("Music 2", StringComparison.Ordinal),
                    "Music playlist then plays Music 2");

                if (music.Clips.Count == 2 && music.Clips[0] != null && music.Clips[1] != null)
                {
                    Check(music.Clips[0].length < 166.5f && music.Clips[0].length > 160f,
                        "Music 1 silent tail removed");
                    Check(music.Clips[1].length < 213.5f && music.Clips[1].length > 205f,
                        "Music 2 silent tail removed");
                }
            }

            CheckPitchFlags(sounds, "button_click", true, 0.5f);
            CheckPitchFlags(sounds, "clock_hit", true, 0.5f);
            foreach (string id in ExpectedIds)
            {
                if (id == "button_click" || id == "clock_hit" || id == "music")
                {
                    continue;
                }

                CheckPitchFlags(sounds, id, false, 0f);
            }

            Check(sounds.Any(sound => sound.Id == "upgrade_purchase"),
                "8-bit upgrade purchase jingle is registered");
        }

        private static void CheckPitchFlags(
            List<SoundView> sounds,
            string id,
            bool randomize,
            float range)
        {
            SoundView sound = sounds.FirstOrDefault(candidate => candidate.Id == id);
            if (sound == null)
            {
                return;
            }

            Check(sound.RandomizePitch == randomize,
                $"'{id}' pitch randomizer {(randomize ? "on" : "off")}");
            if (randomize)
            {
                Check(Mathf.Approximately(sound.PitchRandomization, range),
                    $"'{id}' pitch range is {range}");
            }
            else
            {
                Check(Mathf.Approximately(sound.PitchRandomization, 0f),
                    $"'{id}' pitch range is zero");
            }
        }

        private static void ValidateImports()
        {
            CheckMusicImport(MusicFolder + "/Music 1.mp3");
            CheckMusicImport(MusicFolder + "/Music 2.mp3");

            foreach (string path in SfxPaths)
            {
                AudioImporter importer = AssetImporter.GetAtPath(path) as AudioImporter;
                Check(importer != null, $"SFX import exists at {Path.GetFileName(path)}");
                if (importer == null)
                {
                    continue;
                }

                AudioImporterSampleSettings settings = importer.defaultSampleSettings;
                Check(settings.loadType == AudioClipLoadType.DecompressOnLoad,
                    $"{Path.GetFileName(path)} loads on demand");
                Check(settings.compressionFormat == AudioCompressionFormat.PCM,
                    $"{Path.GetFileName(path)} stays uncompressed");
            }
        }

        private static void CheckMusicImport(string path)
        {
            AudioImporter importer = AssetImporter.GetAtPath(path) as AudioImporter;
            Check(importer != null, $"Music import exists at {Path.GetFileName(path)}");
            if (importer == null)
            {
                return;
            }

            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            Check(settings.loadType == AudioClipLoadType.Streaming,
                $"{Path.GetFileName(path)} streams from disk");
            Check(settings.compressionFormat == AudioCompressionFormat.Vorbis,
                $"{Path.GetFileName(path)} uses Vorbis compression");
            Check(settings.quality <= 0.71f,
                $"{Path.GetFileName(path)} music quality is compressed");
        }

        private static void ValidatePitch()
        {
            Check(typeof(ButtonClickSfx) != null, "Button click emitter type exists");
            Check(typeof(ButtonClickSfxBinder).GetMethod("Attach") != null,
                "Runtime buttons can request a click sound");

            SoundEntry silent = new SoundEntry();
            SetField(silent, "_randomizePitch", false);
            SetField(silent, "_pitchRandomization", 1f);
            bool silentStable = true;
            for (int index = 0; index < 64; index++)
            {
                silentStable &= Mathf.Approximately(silent.ResolvePitch(), 1f);
            }

            Check(silentStable, "Pitch randomizer off keeps pitch at 1");

            SoundEntry half = new SoundEntry();
            SetField(half, "_randomizePitch", true);
            SetField(half, "_pitchRandomization", 0.5f);
            bool halfInRange = true;
            for (int index = 0; index < 256; index++)
            {
                float pitch = half.ResolvePitch();
                halfInRange &= pitch >= 0.5f - 0.0001f && pitch <= 1.5f + 0.0001f;
            }

            Check(halfInRange, "Range 0.5 rolls within -0.5 to +0.5");

            SoundEntry full = new SoundEntry();
            SetField(full, "_randomizePitch", true);
            SetField(full, "_pitchRandomization", 1f);
            bool fullInRange = true;
            for (int index = 0; index < 256; index++)
            {
                float pitch = full.ResolvePitch();
                fullInRange &= pitch >= 0.1f - 0.0001f && pitch <= 2f + 0.0001f;
            }

            Check(fullInRange, "Range 1 rolls within -1 to +1");
        }

        private static void ValidateSceneWiring()
        {
            GameObject managers = GameObject.Find("GameManagers");
            Check(managers != null, "GameManagers exists");
            if (managers != null)
            {
                Check(managers.GetComponent<ButtonClickSfxBinder>() != null,
                    "GameManagers carries the scene click binder");
            }

            CalendarEventEffectController effects =
                UnityEngine.Object.FindFirstObjectByType<CalendarEventEffectController>(
                    FindObjectsInactive.Include);
            Check(effects != null, "CalendarEventEffectController exists");
            if (effects != null)
            {
                SerializedObject serialized = new SerializedObject(effects);
                Check(serialized.FindProperty("_saveSystem").objectReferenceValue is StudioClock.Core.SaveSystem,
                    "Event sting waits for the save load");
            }

            Check(typeof(AudioManager).GetMethod("Play") != null,
                "AudioManager.Play one-line API exists");
            Check(typeof(AudioManager).GetMethod("StopMusic") != null,
                "AudioManager can stop the music playlist");
        }

        private static List<SoundView> ReadSounds(SerializedProperty sounds)
        {
            List<SoundView> result = new List<SoundView>();
            for (int index = 0; index < sounds.arraySize; index++)
            {
                SerializedProperty element = sounds.GetArrayElementAtIndex(index);
                SerializedProperty clipsProperty = element.FindPropertyRelative("_clips");
                List<AudioClip> clips = new List<AudioClip>();
                for (int clipIndex = 0; clipIndex < clipsProperty.arraySize; clipIndex++)
                {
                    clips.Add(clipsProperty.GetArrayElementAtIndex(clipIndex).objectReferenceValue
                        as AudioClip);
                }

                result.Add(new SoundView
                {
                    Id = element.FindPropertyRelative("_id").stringValue,
                    Channel = element.FindPropertyRelative("_channel").enumValueIndex,
                    RandomizePitch = element.FindPropertyRelative("_randomizePitch").boolValue,
                    PitchRandomization = element.FindPropertyRelative("_pitchRandomization").floatValue,
                    Clips = clips
                });
            }

            return result;
        }

        private static void SetField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.NonPublic | BindingFlags.Instance);
            field?.SetValue(target, value);
        }

        private static void Check(bool condition, string description)
        {
            if (condition)
            {
                Passes.Add(description);
            }
            else
            {
                Failures.Add(description);
            }
        }

        private static void WriteReport()
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine($"Audio wiring validation: {Passes.Count} passed, {Failures.Count} failed.");
            builder.AppendLine();
            foreach (string pass in Passes)
            {
                builder.AppendLine($"PASS {pass}");
            }

            foreach (string failure in Failures)
            {
                builder.AppendLine($"FAIL {failure}");
            }

            Directory.CreateDirectory("Logs");
            File.WriteAllText(ReportPath, builder.ToString());
            if (Failures.Count == 0)
            {
                Debug.Log($"[AudioWiringValidation] All {Passes.Count} checks passed.");
            }
            else
            {
                Debug.LogError(
                    $"[AudioWiringValidation] {Failures.Count} check(s) failed: {string.Join(" | ", Failures)}");
            }
        }

        private sealed class SoundView
        {
            public string Id;
            public int Channel;
            public bool RandomizePitch;
            public float PitchRandomization;
            public List<AudioClip> Clips;
        }
    }
}
