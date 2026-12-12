using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using StudioClock.Audio;
using StudioClock.Core;
using StudioClock.UI;
using StudioClock.Upgrades;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace StudioClock.EditorTools
{
    /// <summary>
    /// Static checks for the pause/settings feature: mixer routing, save volume fields,
    /// scene wiring and the quit confirmation.
    /// </summary>
    public static class SettingsValidation
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainScene.unity";
        private const string ReportPath = "Logs/settings_validation.log";

        private static readonly List<string> Failures = new List<string>();
        private static readonly List<string> Passes = new List<string>();

        [MenuItem("StudioClock/Validate Settings")]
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

                ValidateMixer();
                ValidateAudioManager();
                ValidateSaveSystem();
                ValidateSynthesizer();
                ValidateScene();
                ValidateSoundEntryApi();
                ValidatePauseApi();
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

        private static void ValidateMixer()
        {
            AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(AudioSetup.MixerPath);
            Check(mixer != null, "Mixer asset exists");
            if (mixer == null)
            {
                return;
            }

            List<AudioMixerGroup> groups = AssetDatabase
                .LoadAllAssetsAtPath(AudioSetup.MixerPath)
                .OfType<AudioMixerGroup>()
                .ToList();

            string[] required = { "Master", "Music", "SFX", "VoiceOver" };
            foreach (string groupName in required)
            {
                Check(
                    groups.Any(group => group != null && group.name == groupName),
                    $"Mixer group '{groupName}' exists");
            }

            HashSet<string> exposed = ReadExposedParameters(mixer);
            foreach (string parameter in new[] { "MasterVolume", "MusicVolume", "SFXVolume", "VoiceVolume" })
            {
                Check(exposed.Contains(parameter), $"Mixer exposes '{parameter}'");
            }
        }

        private static HashSet<string> ReadExposedParameters(AudioMixer mixer)
        {
            HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);
            SerializedObject serialized = new SerializedObject(mixer);
            SerializedProperty parameters = serialized.FindProperty("m_ExposedParameters");
            if (parameters == null || !parameters.isArray)
            {
                return names;
            }

            for (int index = 0; index < parameters.arraySize; index++)
            {
                SerializedProperty entry = parameters.GetArrayElementAtIndex(index);
                SerializedProperty name = entry.FindPropertyRelative("name");
                if (name != null && !string.IsNullOrEmpty(name.stringValue))
                {
                    names.Add(name.stringValue);
                }
            }

            return names;
        }

        private static void ValidateAudioManager()
        {
            AudioManager manager = UnityEngine.Object.FindFirstObjectByType<AudioManager>(
                FindObjectsInactive.Include);
            Check(manager != null, "AudioManager exists in the scene");
            if (manager == null)
            {
                return;
            }

            Check(manager.transform.parent != null &&
                  manager.transform.parent.name == "GameManagers",
                "AudioManager sits under GameManagers");

            SerializedObject serialized = new SerializedObject(manager);
            Check(serialized.FindProperty("_mixer").objectReferenceValue is AudioMixer,
                "AudioManager has the mixer assigned");
            Check(serialized.FindProperty("_musicGroup").objectReferenceValue is AudioMixerGroup,
                "AudioManager has the Music group assigned");
            Check(serialized.FindProperty("_sfxGroup").objectReferenceValue is AudioMixerGroup,
                "AudioManager has the SFX group assigned");
            Check(serialized.FindProperty("_voiceGroup").objectReferenceValue is AudioMixerGroup,
                "AudioManager has the VoiceOver group assigned");
            Check(serialized.FindProperty("_sounds") != null,
                "AudioManager exposes the sound catalog field");
        }

        private static void ValidateSaveSystem()
        {
            SaveSystem saveSystem = UnityEngine.Object.FindFirstObjectByType<SaveSystem>(
                FindObjectsInactive.Include);
            Check(saveSystem != null, "SaveSystem exists in the scene");
            if (saveSystem != null)
            {
                SerializedObject serialized = new SerializedObject(saveSystem);
                Check(serialized.FindProperty("_audioManager").objectReferenceValue is AudioManager,
                    "SaveSystem can reach AudioManager");
            }

            SaveData data = new SaveData();
            Check(data.version == 7, "SaveData version is 7");
            Check(Mathf.Approximately(data.masterVolume, 0.5f) &&
                  Mathf.Approximately(data.musicVolume, 0.5f) &&
                  Mathf.Approximately(data.sfxVolume, 0.5f) &&
                  Mathf.Approximately(data.voiceVolume, 0.5f),
                "SaveData defaults every volume to half");

            string json = JsonUtility.ToJson(new SaveData
            {
                masterVolume = 0.25f,
                musicVolume = 0.5f,
                sfxVolume = 0.75f,
                voiceVolume = 0.1f
            });
            SaveData roundTrip = JsonUtility.FromJson<SaveData>(json);
            Check(
                Mathf.Approximately(roundTrip.masterVolume, 0.25f) &&
                Mathf.Approximately(roundTrip.musicVolume, 0.5f) &&
                Mathf.Approximately(roundTrip.sfxVolume, 0.75f) &&
                Mathf.Approximately(roundTrip.voiceVolume, 0.1f),
                "SaveData round-trips all four volumes");
        }

        private static void ValidateSynthesizer()
        {
            ProceduralMumbleSynthesizer synthesizer =
                UnityEngine.Object.FindFirstObjectByType<ProceduralMumbleSynthesizer>(
                    FindObjectsInactive.Include);
            Check(synthesizer != null, "ProceduralMumbleSynthesizer exists");
            if (synthesizer == null)
            {
                return;
            }

            SerializedObject serialized = new SerializedObject(synthesizer);
            Check(serialized.FindProperty("_voiceMixerGroup").objectReferenceValue is AudioMixerGroup,
                "Mumble voice routes through the VoiceOver group");
            Check(serialized.FindProperty("_sfxMixerGroup").objectReferenceValue is AudioMixerGroup,
                "Mumble inline SFX routes through the SFX group");
        }

        private static void ValidateScene()
        {
            GameObject hudObject = GameObject.Find("Hud");
            Check(hudObject != null, "Hud exists");
            if (hudObject != null)
            {
                Transform launcher = hudObject.transform.Find("SettingsButton");
                Check(launcher != null, "Hud/SettingsButton exists");
                if (launcher != null)
                {
                    RectTransform rect = launcher.GetComponent<RectTransform>();
                    Check(launcher.GetComponent<Button>() != null, "SettingsButton has a Button");
                    Check(rect != null &&
                          Mathf.Approximately(rect.anchorMin.x, 1f) &&
                          Mathf.Approximately(rect.anchorMax.x, 1f) &&
                          Mathf.Approximately(rect.anchorMin.y, 1f),
                        "SettingsButton is anchored top-right");

                    Image launcherImage = launcher.GetComponent<Image>();
                    Check(launcherImage != null && launcherImage.sprite != null,
                        "SettingsButton uses the gear sprite");
                    Check(launcherImage != null && launcherImage.color == Color.white,
                        "Gear sprite is not tinted with a background colour");

                    Transform chronoBank = hudObject.transform.Find("ChronoBank");
                    Check(chronoBank != null &&
                          launcher.GetSiblingIndex() < chronoBank.GetSiblingIndex(),
                        "Gear renders behind chrono bank popups");
                }
            }

            SettingsPanel panel = UnityEngine.Object.FindFirstObjectByType<SettingsPanel>(
                FindObjectsInactive.Include);
            Check(panel != null, "SettingsPanel exists in the scene");
            if (panel == null)
            {
                return;
            }

            SerializedObject serialized = new SerializedObject(panel);
            Check(serialized.FindProperty("_openButton").objectReferenceValue is Button,
                "SettingsPanel has the launcher button");
            Check(serialized.FindProperty("_closeButton").objectReferenceValue is Button,
                "SettingsPanel has the X close button");
            Check(serialized.FindProperty("_quitGameButton").objectReferenceValue is Button,
                "SettingsPanel has the Quit Game button");
            Check(serialized.FindProperty("_cancelQuitButton").objectReferenceValue is Button,
                "Quit confirmation has Cancel");
            Check(serialized.FindProperty("_confirmQuitButton").objectReferenceValue is Button,
                "Quit confirmation has Quit");
            Check(serialized.FindProperty("_saveSystem").objectReferenceValue is SaveSystem,
                "SettingsPanel writes through SaveSystem");
            Check(serialized.FindProperty("_economyManager").objectReferenceValue is ClockEconomyManager,
                "SettingsPanel can freeze the economy");
            Check(serialized.FindProperty("_upgradeManager").objectReferenceValue is UpgradeManager,
                "SettingsPanel can freeze upgrades");
            Check(serialized.FindProperty("_canvasGroup").objectReferenceValue is CanvasGroup,
                "SettingsPanel fades its CanvasGroup");

            Transform overlay = panel.transform;
            Check(overlay.Find("Panel/Body/Title") != null, "SETTINGS title exists");
            TMP_Text title = overlay.Find("Panel/Body/Title")?.GetComponent<TMP_Text>();
            Check(title != null && title.text == "SETTINGS", "Title reads SETTINGS");

            string[] sliderPaths =
            {
                "Panel/Body/MasterRow/MasterSlider",
                "Panel/Body/MusicRow/MusicSlider",
                "Panel/Body/SfxRow/SfxSlider",
                "Panel/Body/VoiceOverRow/VoiceOverSlider"
            };

            string[] labelPaths =
            {
                "Panel/Body/MasterRow/Label",
                "Panel/Body/MusicRow/Label",
                "Panel/Body/SfxRow/Label",
                "Panel/Body/VoiceOverRow/Label"
            };

            string[] expectedLabels = { "Master", "Music", "SFX", "Voice Over" };
            for (int index = 0; index < sliderPaths.Length; index++)
            {
                Transform sliderTransform = overlay.Find(sliderPaths[index]);
                Slider slider = sliderTransform != null ? sliderTransform.GetComponent<Slider>() : null;
                Check(slider != null, $"Slider {expectedLabels[index]} exists");
                if (slider != null)
                {
                    Check(slider.fillRect != null, $"Slider {expectedLabels[index]} has a fill");
                    Check(slider.handleRect != null, $"Slider {expectedLabels[index]} has a handle");
                }

                TMP_Text label = overlay.Find(labelPaths[index])?.GetComponent<TMP_Text>();
                Check(label != null && label.text == expectedLabels[index],
                    $"Slider label reads {expectedLabels[index]}");
            }

            Transform confirm = overlay.Find("QuitConfirm");
            Check(confirm != null, "Quit confirmation panel exists");
            if (confirm != null)
            {
                TMP_Text confirmTitle = confirm.Find("Title")?.GetComponent<TMP_Text>();
                Check(confirmTitle != null && confirmTitle.text == "Quit Game?",
                    "Confirmation text reads Quit Game?");

                Button cancel = confirm.Find("CancelButton")?.GetComponent<Button>();
                Button quit = confirm.Find("ConfirmButton")?.GetComponent<Button>();
                Check(cancel != null && quit != null, "Cancel and Quit buttons exist");
                if (cancel != null && quit != null)
                {
                    Color cancelColor = cancel.targetGraphic.color;
                    Color quitColor = quit.targetGraphic.color;
                    Check(cancelColor != quitColor, "Cancel and Quit use distinct colours");
                    Check(quitColor.r > quitColor.b, "Quit button reads as the red/destructive choice");
                }

                Check(!confirm.gameObject.activeSelf, "Quit confirmation starts hidden");
            }
        }

        private static void ValidateSoundEntryApi()
        {
            System.Reflection.FieldInfo[] fields = typeof(SoundEntry).GetFields(
                System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance);
            string[] required = { "_id", "_clips", "_channel", "_volume", "_loop", "_randomizePitch", "_pitchRandomization" };
            foreach (string fieldName in required)
            {
                Check(fields.Any(field => field.Name == fieldName),
                    $"SoundEntry keeps '{fieldName}'");
            }

            RangeAttribute pitchRange = fields
                .FirstOrDefault(field => field.Name == "_pitchRandomization")
                ?.GetCustomAttributes(typeof(RangeAttribute), false)
                .OfType<RangeAttribute>()
                .FirstOrDefault();
            Check(pitchRange != null && Mathf.Approximately(pitchRange.min, 0f) &&
                  Mathf.Approximately(pitchRange.max, 1f),
                "Pitch randomizer slider spans 0..1");

            SoundEntry half = new SoundEntry();
            SetPitchFields(half, true, 0.5f);
            bool halfInRange = true;
            for (int index = 0; index < 128; index++)
            {
                float pitch = half.ResolvePitch();
                halfInRange &= pitch >= 0.5f - 0.0001f && pitch <= 1.5f + 0.0001f;
            }

            Check(halfInRange, "Pitch 0.5 means -0.5 to +0.5 semitone-free variation");

            SoundEntry none = new SoundEntry();
            SetPitchFields(none, true, 0f);
            bool noneStable = true;
            for (int index = 0; index < 32; index++)
            {
                noneStable &= Mathf.Approximately(none.ResolvePitch(), 1f);
            }

            Check(noneStable, "Pitch 0 means no variation");

            Check(typeof(AudioManager).GetMethod(
                    "Play",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static) != null,
                "AudioManager.Play(string) one-line API exists");
        }

        private static void SetPitchFields(SoundEntry entry, bool randomize, float range)
        {
            System.Reflection.FieldInfo randomizeField = typeof(SoundEntry).GetField(
                "_randomizePitch",
                System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance);
            System.Reflection.FieldInfo rangeField = typeof(SoundEntry).GetField(
                "_pitchRandomization",
                System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance);
            randomizeField?.SetValue(entry, randomize);
            rangeField?.SetValue(entry, range);
        }

        private static void ValidatePauseApi()
        {
            Check(typeof(UpgradeManager).GetProperty("IsProgressionPaused") != null,
                "UpgradeManager exposes IsProgressionPaused");
            Check(typeof(ClockEconomyManager).GetProperty("IsPassiveProgressionEnabled") != null,
                "ClockEconomyManager exposes IsPassiveProgressionEnabled");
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
            builder.AppendLine($"Settings validation: {Passes.Count} passed, {Failures.Count} failed.");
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
                Debug.Log($"[SettingsValidation] All {Passes.Count} checks passed.");
            }
            else
            {
                Debug.LogError($"[SettingsValidation] {Failures.Count} check(s) failed: {string.Join(" | ", Failures)}");
            }
        }
    }
}
