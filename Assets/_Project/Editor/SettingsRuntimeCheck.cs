using System;
using System.IO;
using System.Reflection;
using System.Text;
using StudioClock.Core;
using StudioClock.UI;
using StudioClock.Upgrades;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace StudioClock.EditorTools
{
    /// <summary>
    /// Headless play-mode probe: opens the panel through the launcher Button, verifies that
    /// idle progression freezes and restores, moves a slider into the mixer, then exercises
    /// the quit confirmation. Restores the developer save file afterwards.
    /// </summary>
    [InitializeOnLoad]
    public static class SettingsRuntimeCheck
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainScene.unity";
        private const string ReportPath = "Logs/settings_runtime_check.log";
        private const string ActiveKey = "StudioClock.SettingsCheck.Active";
        private const string StepKey = "StudioClock.SettingsCheck.Step";
        private const string WaitKey = "StudioClock.SettingsCheck.Wait";
        private const string SaveBackupKey = "StudioClock.SettingsCheck.SaveBackup";
        private const string StartKey = "StudioClock.SettingsCheck.Start";

        private static readonly StringBuilder Report = new StringBuilder();
        private static bool _hooked;

        static SettingsRuntimeCheck()
        {
            if (SessionState.GetBool(ActiveKey, false))
            {
                Hook();
            }
        }

        [MenuItem("StudioClock/Run Settings Runtime Check")]
        public static void RunFromMenu()
        {
            Run();
        }

        public static void Run()
        {
            string livePath = Path.Combine(Application.persistentDataPath, "clockidle_save.json");
            SessionState.SetString(
                SaveBackupKey,
                File.Exists(livePath) ? File.ReadAllText(livePath) : "__NONE__");

            Directory.CreateDirectory("Logs");
            Report.Clear();
            Report.AppendLine("Settings runtime check");
            File.WriteAllText(ReportPath, Report.ToString());

            SessionState.SetBool(ActiveKey, true);
            SessionState.SetInt(StepKey, 0);
            SessionState.SetInt(WaitKey, 0);
            SessionState.SetFloat(StartKey, Time.realtimeSinceStartup);

            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Hook();
            EditorApplication.EnterPlaymode();
        }

        private static void Hook()
        {
            if (_hooked)
            {
                return;
            }

            _hooked = true;
            if (Report.Length == 0 && File.Exists(ReportPath))
            {
                Report.Append(File.ReadAllText(ReportPath));
            }

            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += HandlePlayModeChanged;
        }

        private static void Unhook()
        {
            if (!_hooked)
            {
                return;
            }

            _hooked = false;
            EditorApplication.update -= Tick;
            EditorApplication.playModeStateChanged -= HandlePlayModeChanged;
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying)
            {
                return;
            }

            float started = SessionState.GetFloat(StartKey, 0f);
            if (Time.realtimeSinceStartup - started > 90f)
            {
                Fail("Timed out before the panel flow finished.");
                Finish();
                return;
            }

            int wait = SessionState.GetInt(WaitKey, 0);
            if (wait > 0)
            {
                SessionState.SetInt(WaitKey, wait - 1);
                return;
            }

            SettingsPanel panel = UnityEngine.Object.FindFirstObjectByType<SettingsPanel>(
                FindObjectsInactive.Include);
            if (panel == null)
            {
                return;
            }

            int step = SessionState.GetInt(StepKey, 0);
            switch (step)
            {
                case 0:
                    if (!panel.IsOpen && Time.frameCount > 3)
                    {
                        ClockEconomyManager economy = UnityEngine.Object.FindFirstObjectByType<ClockEconomyManager>();
                        UpgradeManager upgrades = UnityEngine.Object.FindFirstObjectByType<UpgradeManager>();
                        SaveSystem save = UnityEngine.Object.FindFirstObjectByType<SaveSystem>();
                        if (economy == null || upgrades == null || save == null)
                        {
                            Fail("Core managers missing in play mode.");
                            Finish();
                            return;
                        }

                        SessionState.SetBool("StudioClock.SettingsCheck.Passive", economy.IsPassiveProgressionEnabled);
                        SessionState.SetBool("StudioClock.SettingsCheck.Paused", upgrades.IsProgressionPaused);
                        Button openButton = GetButton(panel, "_openButton");
                        if (openButton == null)
                        {
                            Fail("Launcher button is not wired.");
                            Finish();
                            return;
                        }

                        openButton.onClick.Invoke();
                        Pass("Launcher button opens the panel.");
                        SessionState.SetInt(StepKey, 1);
                        SessionState.SetInt(WaitKey, 3);
                    }
                    break;

                case 1:
                {
                    ClockEconomyManager economy = UnityEngine.Object.FindFirstObjectByType<ClockEconomyManager>();
                    UpgradeManager upgrades = UnityEngine.Object.FindFirstObjectByType<UpgradeManager>();
                    Compare("Panel reports open.", panel.IsOpen, true);
                    Compare("Economy progression frozen.", economy.IsPassiveProgressionEnabled, false);
                    Compare("Upgrade ticks frozen.", upgrades.IsProgressionPaused, true);

                    Slider master = GetSlider(panel, "_masterSlider");
                    if (master == null)
                    {
                        Fail("Master slider missing.");
                        Finish();
                        return;
                    }

                    master.value = 0.42f;
                    Pass("Master slider moved to 42%.");
                    SessionState.SetInt(StepKey, 2);
                    SessionState.SetInt(WaitKey, 2);
                    break;
                }

                case 2:
                {
                    SaveSystem save = UnityEngine.Object.FindFirstObjectByType<SaveSystem>();
                    float applied = save.MasterVolume;
                    Compare("SaveSystem stored 42%.", Mathf.Abs(applied - 0.42f) < 0.01f, true);

                    StudioClock.Audio.AudioManager audio =
                        UnityEngine.Object.FindFirstObjectByType<StudioClock.Audio.AudioManager>();
                    AudioMixer mixer = audio != null
                        ? GetPrivate<AudioMixer>(audio, "_mixer")
                        : null;
                    float decibels = 0f;
                    bool hasParameter = mixer != null && mixer.GetFloat("MasterVolume", out decibels);
                    float expected = Mathf.Log10(0.42f) * 20f;
                    Compare("Mixer exposed MasterVolume exists.", hasParameter, true);
                    Compare("Mixer applied the slider value.",
                        hasParameter && Mathf.Abs(decibels - expected) < 0.5f,
                        true);

                    panel.Close();
                    Pass("Panel closed.");
                    SessionState.SetInt(StepKey, 3);
                    SessionState.SetInt(WaitKey, 5);
                    break;
                }

                case 3:
                {
                    ClockEconomyManager economy = UnityEngine.Object.FindFirstObjectByType<ClockEconomyManager>();
                    UpgradeManager upgrades = UnityEngine.Object.FindFirstObjectByType<UpgradeManager>();
                    bool passiveBefore = SessionState.GetBool("StudioClock.SettingsCheck.Passive", true);
                    bool pausedBefore = SessionState.GetBool("StudioClock.SettingsCheck.Paused", false);
                    Compare("Economy pause state restored.",
                        economy.IsPassiveProgressionEnabled, passiveBefore);
                    Compare("Upgrade pause state restored.",
                        upgrades.IsProgressionPaused, pausedBefore);

                    Button openButton = GetButton(panel, "_openButton");
                    openButton.onClick.Invoke();
                    SessionState.SetInt(StepKey, 4);
                    SessionState.SetInt(WaitKey, 2);
                    break;
                }

                case 4:
                {
                    Button quitButton = GetButton(panel, "_quitGameButton");
                    if (quitButton == null)
                    {
                        Fail("Quit Game button is not wired.");
                        Finish();
                        return;
                    }

                    quitButton.onClick.Invoke();
                    Transform confirm = panel.transform.Find("QuitConfirm");
                    Transform body = panel.transform.Find("Panel/Body");
                    Compare("Quit confirmation became visible.",
                        confirm != null && confirm.gameObject.activeSelf, true);
                    Compare("Settings sliders hidden during confirmation.",
                        body != null && !body.gameObject.activeSelf, true);
                    SessionState.SetInt(StepKey, 5);
                    SessionState.SetInt(WaitKey, 2);
                    break;
                }

                case 5:
                {
                    Button cancel = GetButton(panel, "_cancelQuitButton");
                    cancel.onClick.Invoke();
                    Transform confirm = panel.transform.Find("QuitConfirm");
                    Transform body = panel.transform.Find("Panel/Body");
                    Compare("Cancel hides the confirmation.",
                        confirm != null && !confirm.gameObject.activeSelf, true);
                    Compare("Cancel returns to the settings body.",
                        body != null && body.gameObject.activeSelf, true);
                    panel.Close();
                    SessionState.SetInt(StepKey, 6);
                    SessionState.SetInt(WaitKey, 2);
                    break;
                }

                default:
                    Finish();
                    break;
            }
        }

        private static void Compare(string label, bool actual, bool expected)
        {
            if (actual == expected)
            {
                Pass(label);
            }
            else
            {
                Fail($"{label} Expected {expected}, got {actual}.");
            }
        }

        private static void Pass(string message)
        {
            Report.AppendLine($"PASS {message}");
            File.WriteAllText(ReportPath, Report.ToString());
        }

        private static void Fail(string message)
        {
            Report.AppendLine($"FAIL {message}");
            File.WriteAllText(ReportPath, Report.ToString());
        }

        private static void Finish()
        {
            SessionState.SetInt(StepKey, -1);
            EditorApplication.ExitPlaymode();
        }

        private static void HandlePlayModeChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredEditMode)
            {
                return;
            }

            if (!SessionState.GetBool(ActiveKey, false))
            {
                return;
            }

            string livePath = Path.Combine(Application.persistentDataPath, "clockidle_save.json");
            string backup = SessionState.GetString(SaveBackupKey, "__NONE__");
            try
            {
                if (backup == "__NONE__")
                {
                    if (File.Exists(livePath))
                    {
                        File.Delete(livePath);
                    }
                }
                else
                {
                    File.WriteAllText(livePath, backup);
                }
            }
            catch (Exception exception)
            {
                Report.AppendLine($"WARN save restore failed: {exception.Message}");
            }

            Report.AppendLine(
                Report.ToString().Contains("FAIL") ? "RESULT FAIL" : "RESULT PASS");
            File.WriteAllText(ReportPath, Report.ToString());

            SessionState.SetBool(ActiveKey, false);
            Unhook();

            int exitCode = Report.ToString().Contains("FAIL") ? 1 : 0;
            EditorApplication.Exit(exitCode);
        }

        private static Button GetButton(SettingsPanel panel, string fieldName)
        {
            return GetPrivate<Button>(panel, fieldName);
        }

        private static Slider GetSlider(SettingsPanel panel, string fieldName)
        {
            return GetPrivate<Slider>(panel, fieldName);
        }

        private static T GetPrivate<T>(object target, string fieldName) where T : class
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.NonPublic | BindingFlags.Instance);
            return field?.GetValue(target) as T;
        }
    }
}
