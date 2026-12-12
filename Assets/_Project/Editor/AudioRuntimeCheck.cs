using System;
using System.IO;
using System.Reflection;
using System.Text;
using StudioClock.Audio;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;

namespace StudioClock.EditorTools
{
    /// <summary>
    /// Headless play-mode probe for the shipped audio: autoplay starts the playlist on Music 1,
    /// the queue advances Music 1 -> Music 2 -> Music 1, SFX entries reach an audio source and the
    /// click binder covers scene and runtime buttons without duplicating emitters.
    /// </summary>
    [InitializeOnLoad]
    public static class AudioRuntimeCheck
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainScene.unity";
        private const string ReportPath = "Logs/audio_runtime_check.log";
        private const string ActiveKey = "StudioClock.AudioCheck.Active";
        private const string StepKey = "StudioClock.AudioCheck.Step";
        private const string WaitKey = "StudioClock.AudioCheck.Wait";
        private const string StartKey = "StudioClock.AudioCheck.Start";

        private static readonly StringBuilder Report = new StringBuilder();
        private static bool _hooked;
        private static GameObject _probeButton;

        static AudioRuntimeCheck()
        {
            if (SessionState.GetBool(ActiveKey, false))
            {
                Hook();
            }
        }

        [MenuItem("StudioClock/Run Audio Runtime Check")]
        public static void RunFromMenu()
        {
            Run();
        }

        public static void Run()
        {
            Directory.CreateDirectory("Logs");
            Report.Clear();
            Report.AppendLine("Audio runtime check");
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
            if (Time.realtimeSinceStartup - started > 60f)
            {
                Fail("Timed out before the audio probe finished.");
                Finish();
                return;
            }

            int wait = SessionState.GetInt(WaitKey, 0);
            if (wait > 0)
            {
                SessionState.SetInt(WaitKey, wait - 1);
                return;
            }

            AudioManager manager = UnityEngine.Object.FindFirstObjectByType<AudioManager>(
                FindObjectsInactive.Include);
            if (manager == null)
            {
                return;
            }

            int step = SessionState.GetInt(StepKey, 0);
            switch (step)
            {
                case 0:
                    VerifyAutoplay(manager);
                    break;

                case 1:
                    VerifyPlaylistAdvance(manager);
                    break;

                case 2:
                    VerifySecondTrack(manager);
                    break;

                case 3:
                    VerifyClickBinder();
                    break;

                default:
                    Finish();
                    break;
            }
        }

        private static void VerifyAutoplay(AudioManager manager)
        {
            AudioSource musicSource = GetPrivate<AudioSource>(manager, "_musicSource");
            if (musicSource == null)
            {
                Fail("AudioManager has no music source.");
                Finish();
                return;
            }

            Compare("Music autoplay starts a clip.", musicSource.isPlaying, true);
            Compare("Playlist starts on Music 1.",
                musicSource.clip != null &&
                musicSource.clip.name.StartsWith("Music 1", StringComparison.Ordinal),
                true);
            Compare("Playlist does not engine-loop a single track.", musicSource.loop, false);

            SessionState.SetInt(StepKey, 1);
            SessionState.SetInt(WaitKey, 2);
        }

        private static void VerifyPlaylistAdvance(AudioManager manager)
        {
            AudioSource musicSource = GetPrivate<AudioSource>(manager, "_musicSource");
            if (musicSource == null)
            {
                Fail("AudioManager has no music source.");
                Finish();
                return;
            }

            // Simulating the end of the track: the next Update should pick the following clip.
            musicSource.Stop();
            SessionState.SetInt(StepKey, 2);
            SessionState.SetInt(WaitKey, 4);
        }

        private static void VerifySecondTrack(AudioManager manager)
        {
            AudioSource musicSource = GetPrivate<AudioSource>(manager, "_musicSource");
            Compare("Playlist advanced to Music 2.",
                musicSource != null &&
                musicSource.clip != null &&
                musicSource.clip.name.StartsWith("Music 2", StringComparison.Ordinal) &&
                musicSource.isPlaying,
                true);
            Compare("Playlist keeps the music channel loop off.", musicSource != null && !musicSource.loop, true);

            musicSource?.Stop();
            SessionState.SetInt(StepKey, 3);
            SessionState.SetInt(WaitKey, 4);
        }

        private static void VerifyClickBinder()
        {
            AudioManager manager = UnityEngine.Object.FindFirstObjectByType<AudioManager>();
            AudioSource musicSource = GetPrivate<AudioSource>(manager, "_musicSource");
            AudioSource[] sfxSources = GetPrivate<AudioSource[]>(manager, "_sfxSources");

            Compare("Playlist wrapped back to Music 1.",
                musicSource != null &&
                musicSource.clip != null &&
                musicSource.clip.name.StartsWith("Music 1", StringComparison.Ordinal) &&
                musicSource.isPlaying,
                true);

            Compare("Audio entries play through the SFX pool.",
                AudioManager.Play("upgrade_purchase"), true);
            bool anyPlaying = false;
            if (sfxSources != null)
            {
                foreach (AudioSource source in sfxSources)
                {
                    anyPlaying |= source != null && source.isPlaying;
                }
            }

            Compare("Purchased jingle reaches an audio source.", anyPlaying, true);

            GameObject managers = GameObject.Find("GameManagers");
            Compare("GameManagers carries the click binder.",
                managers != null && managers.GetComponent<ButtonClickSfxBinder>() != null, true);

            Button sceneButton = FindSceneButton();
            Compare("Scene buttons receive the click emitter.",
                sceneButton != null && sceneButton.GetComponent<ButtonClickSfx>() != null, true);

            _probeButton = new GameObject("ProbeButton", typeof(RectTransform), typeof(Image), typeof(Button));
            Button probeButton = _probeButton.GetComponent<Button>();
            ButtonClickSfxBinder.Attach(probeButton);
            ButtonClickSfxBinder.Attach(probeButton);
            Compare("Runtime buttons get one click emitter.",
                _probeButton.GetComponents<ButtonClickSfx>().Length == 1, true);

            AudioManager.Play("button_click");
            Finish();
        }

        private static Button FindSceneButton()
        {
            Button[] buttons = UnityEngine.Object.FindObjectsByType<Button>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
            foreach (Button button in buttons)
            {
                if (button != null && button.GetComponent<ButtonClickSfx>() != null)
                {
                    return button;
                }
            }

            return null;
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

            if (_probeButton != null)
            {
                UnityEngine.Object.DestroyImmediate(_probeButton);
                _probeButton = null;
            }

            Report.AppendLine(
                Report.ToString().Contains("FAIL") ? "RESULT FAIL" : "RESULT PASS");
            File.WriteAllText(ReportPath, Report.ToString());

            SessionState.SetBool(ActiveKey, false);
            Unhook();

            EditorApplication.Exit(Report.ToString().Contains("FAIL") ? 1 : 0);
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
