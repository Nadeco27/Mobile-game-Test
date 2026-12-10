using System.Collections.Generic;
using System.Globalization;
using StudioClock.Calendar;
using StudioClock.Core;
using StudioClock.Data;
using StudioClock.Dialogue;
using StudioClock.UI;
using StudioClock.Upgrades;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace StudioClock.Dev
{
    /// <summary>
    /// IMGUI developer overlay for testing cash, clock time, upgrade levels and dialogue sets.
    /// Lives under GameManagers; toggle it with F1 or the backquote key, and switch the whole
    /// panel off with the inspector <c>Enabled</c> flag.
    /// </summary>
    public sealed class GameDebugPanel : MonoBehaviour
    {
        private const float BaseScreenHeight = 1000f;
        private const float MinScale = 1f;
        private const float MaxScale = 3f;
        private const float ButtonHeight = 40f;

        [SerializeField] private bool _enabled = true;

        private bool _isOpen;
        private Vector2 _scroll;

        private string _goldInput = "1000000";
        private string _secondsInput = "3600";

        private ClockEconomyManager _economy;
        private UpgradeManager _upgrades;
        private SaveSystem _saveSystem;
        private DialogueDirector _dialogueDirector;
        private GameCalendar _calendar;
        private CalendarScheduler _scheduler;
        private CalendarOverlayController _calendarOverlay;
        private Canvas _canvas;
        private GameObject _inputBlocker;

        private void Awake()
        {
            if (!_enabled)
            {
                enabled = false;
            }
        }

        private void Update()
        {
            if (!_enabled)
            {
                if (_isOpen)
                {
                    _isOpen = false;
                    SetInputBlockerActive(false);
                }

                return;
            }

#if ENABLE_INPUT_SYSTEM
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            if (keyboard.f1Key.wasPressedThisFrame || keyboard.backquoteKey.wasPressedThisFrame)
            {
                Toggle();
            }
            else if (_isOpen && keyboard.escapeKey.wasPressedThisFrame)
            {
                Toggle();
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.F1) || Input.GetKeyDown(KeyCode.BackQuote))
            {
                Toggle();
            }
            else if (_isOpen && Input.GetKeyDown(KeyCode.Escape))
            {
                Toggle();
            }
#endif
        }

        private void OnDisable()
        {
            _isOpen = false;

            if (_inputBlocker != null)
            {
                _inputBlocker.SetActive(false);
            }
        }

        private void OnGUI()
        {
            if (!_isOpen)
            {
                return;
            }

            float scale = Mathf.Clamp(Screen.height / BaseScreenHeight, MinScale, MaxScale);
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));

            float width = Screen.width / scale;
            float height = Screen.height / scale;

            EnsureReferences();

            Rect panelRect = new Rect(width * 0.02f, 64f, width * 0.96f, height - 84f);
            GUI.Box(panelRect, GUIContent.none);

            GUILayout.BeginArea(new Rect(panelRect.x + 12f, panelRect.y + 12f, panelRect.width - 24f, panelRect.height - 24f));
            _scroll = GUILayout.BeginScrollView(_scroll);

            DrawState();
            DrawCash();
            DrawTime();
            DrawCalendar();
            DrawUpgrades();
            DrawDialogues();
            DrawSave();

            GUILayout.Space(24f);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void Toggle()
        {
            _isOpen = !_isOpen;
            if (_isOpen)
            {
                EnsureReferences();
            }

            SetInputBlockerActive(_isOpen);
        }

        /// <summary>
        /// IMGUI does not consume UGUI raycasts, so a transparent graphic keeps taps off the clock
        /// while the panel is open. Close the panel to interact with the game again.
        /// </summary>
        private void SetInputBlockerActive(bool isActive)
        {
            if (_inputBlocker == null)
            {
                if (_canvas == null)
                {
                    _canvas = FindFirstObjectByType<Canvas>(FindObjectsInactive.Include);
                }

                if (_canvas == null)
                {
                    return;
                }

                _inputBlocker = new GameObject("DebugInputBlocker", typeof(RectTransform), typeof(Image));
                _inputBlocker.transform.SetParent(_canvas.transform, false);

                RectTransform blockerRect = _inputBlocker.GetComponent<RectTransform>();
                blockerRect.anchorMin = Vector2.zero;
                blockerRect.anchorMax = Vector2.one;
                blockerRect.offsetMin = Vector2.zero;
                blockerRect.offsetMax = Vector2.zero;

                Image blockerImage = _inputBlocker.GetComponent<Image>();
                blockerImage.color = new Color(0f, 0f, 0f, 0f);
                blockerImage.raycastTarget = true;
                _inputBlocker.transform.SetAsLastSibling();
            }

            if (_inputBlocker != null)
            {
                _inputBlocker.SetActive(isActive);
            }
        }

        private void EnsureReferences()
        {
            if (_economy == null)
            {
                _economy = FindFirstObjectByType<ClockEconomyManager>(FindObjectsInactive.Include);
            }

            if (_upgrades == null)
            {
                _upgrades = FindFirstObjectByType<UpgradeManager>(FindObjectsInactive.Include);
            }

            if (_saveSystem == null)
            {
                _saveSystem = FindFirstObjectByType<SaveSystem>(FindObjectsInactive.Include);
            }

            if (_dialogueDirector == null)
            {
                _dialogueDirector = FindFirstObjectByType<DialogueDirector>(FindObjectsInactive.Include);
            }

            if (_calendar == null)
            {
                _calendar = FindFirstObjectByType<GameCalendar>(FindObjectsInactive.Include);
            }

            if (_scheduler == null)
            {
                _scheduler = FindFirstObjectByType<CalendarScheduler>(FindObjectsInactive.Include);
            }

            if (_calendarOverlay == null)
            {
                _calendarOverlay = FindFirstObjectByType<CalendarOverlayController>(FindObjectsInactive.Include);
            }
        }

        private void DrawState()
        {
            GUILayout.Label("<b>DEBUG PANEL</b>");

            if (_economy == null)
            {
                GUILayout.Label("ClockEconomyManager missing.");
                return;
            }

            GUILayout.Label($"Cash: {_economy.CurrentGold:N0}    Clock: {FormatSeconds(_economy.TotalSeconds)}");
            GUILayout.Label(
                $"Tap {_economy.ClickPowerSeconds:0.##}s   Auto (manager) {(_upgrades != null ? _upgrades.AutoSecondsPerSecond : 0.0):0.##}/s");
            GUILayout.Label(
                $"Crit {(_upgrades != null ? _upgrades.CritChancePercent : 0.0):0.#}%   Lucky {(_upgrades != null ? _upgrades.LuckyTapChancePercent : 0.0):0.#}%   " +
                $"Overtime +{(_upgrades != null ? _upgrades.OvertimeMaxBonus : 0.0):0.##}x   Bank {(_upgrades != null ? _upgrades.ChronoBankCapacitySeconds : 0.0):0}s");
            GUILayout.Space(10f);
        }

        private void DrawCash()
        {
            if (_economy == null)
            {
                return;
            }

            GUILayout.Label("<b>Cash</b>");
            GUILayout.BeginHorizontal();
            if (SmallButton("+1K"))
            {
                AddGold(1000);
            }

            if (SmallButton("+10K"))
            {
                AddGold(10000);
            }

            if (SmallButton("+100K"))
            {
                AddGold(100000);
            }

            if (SmallButton("+1M"))
            {
                AddGold(1000000);
            }

            if (SmallButton("+1B"))
            {
                AddGold(1000000000);
            }

            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            _goldInput = GUILayout.TextField(_goldInput, GUILayout.Height(ButtonHeight));
            if (SmallButton("Set", 80f) && TryParseAmount(_goldInput, out double gold))
            {
                SetGold(gold);
            }

            if (SmallButton("0", 56f))
            {
                SetGold(0);
            }

            GUILayout.EndHorizontal();
            GUILayout.Space(10f);
        }

        private void DrawTime()
        {
            if (_economy == null)
            {
                return;
            }

            GUILayout.Label("<b>Clock time</b>");
            GUILayout.BeginHorizontal();
            if (SmallButton("+1h"))
            {
                AddSeconds(3600);
            }

            if (SmallButton("+24h"))
            {
                AddSeconds(86400);
            }

            if (SmallButton("+7d"))
            {
                AddSeconds(604800);
            }

            if (SmallButton("Reset"))
            {
                SetSeconds(0);
            }

            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            _secondsInput = GUILayout.TextField(_secondsInput, GUILayout.Height(ButtonHeight));
            if (SmallButton("Set s", 90f) && TryParseAmount(_secondsInput, out double seconds))
            {
                SetSeconds(seconds);
            }

            GUILayout.EndHorizontal();

            if (_upgrades != null && SmallButton("Idle +1h", 160f))
            {
                _upgrades.TickAutoProgression(3600.0);
            }

            GUILayout.Space(10f);
        }

        private void DrawCalendar()
        {
            GUILayout.Label("<b>Calendar</b>");
            if (_calendar == null || _scheduler == null)
            {
                GUILayout.Label("Calendar managers missing.");
                return;
            }

            GUILayout.Label(
                $"Date {_calendar.CurrentDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}   " +
                $"Day {_scheduler.CurrentDayIndex}   Speed {_calendar.MeasuredSecondsPerSecond:0.##}/s");

            string activeEvent = "none";
            CalendarEventDefinitionSO activeDefinition = _scheduler.ResolveDefinition(_scheduler.GetActiveEvent());
            if (activeDefinition != null)
            {
                activeEvent = $"{activeDefinition.DisplayName} ({(activeDefinition.IsPositive ? "positive" : "penalty")})";
            }

            GUILayout.Label(
                $"Chance {_scheduler.EventChancePercent:0.##}%   Forecast {_scheduler.ForecastDays}d   " +
                $"Scheduled {_scheduler.Schedule.Count}   Active: {activeEvent}");

            GUILayout.BeginHorizontal();
            if (SmallButton("Open calendar", 150f) && _calendarOverlay != null)
            {
                // The debug panel owns a full-screen raycast blocker; close it so the overlay is usable.
                _calendarOverlay.Open();
                Toggle();
            }

            if (SmallButton("Roll now", 110f))
            {
                if (_scheduler.TryScheduleRandomEvent(out long dayIndex))
                {
                    Debug.Log($"[Debug] Scheduled event on day {dayIndex}.");
                }
            }

            if (SmallButton("Clear events", 140f))
            {
                _scheduler.ClearSchedule();
            }

            GUILayout.EndHorizontal();
            GUILayout.Space(10f);
        }

        private void DrawUpgrades()
        {
            GUILayout.Label("<b>Upgrade levels</b>");
            if (_upgrades == null)
            {
                GUILayout.Label("UpgradeManager missing.");
                return;
            }

            IReadOnlyList<UpgradeDefinitionSO> definitions = _upgrades.Definitions;
            for (int index = 0; index < definitions.Count; index++)
            {
                UpgradeDefinitionSO definition = definitions[index];
                if (definition == null)
                {
                    continue;
                }

                int level = _upgrades.GetLevel(definition);
                string maxText = definition.MaxLevel > 0 ? definition.MaxLevel.ToString() : "inf";
                GUILayout.Label($"{definition.DisplayName}  Lv {level}/{maxText}   next {_upgrades.GetNextCost(definition):N0}");

                GUILayout.BeginHorizontal();
                if (SmallButton("+1"))
                {
                    SetUpgradeLevel(definition, level + 1);
                }

                if (SmallButton("+5"))
                {
                    SetUpgradeLevel(definition, level + 5);
                }

                if (SmallButton("Max"))
                {
                    SetUpgradeLevel(definition, definition.MaxLevel > 0 ? definition.MaxLevel : level + 10);
                }

                if (SmallButton("0"))
                {
                    SetUpgradeLevel(definition, 0);
                }

                GUILayout.EndHorizontal();
            }

            GUILayout.Space(10f);
        }

        private void DrawDialogues()
        {
            GUILayout.Label("<b>Dialogues</b>");
            if (_dialogueDirector == null)
            {
                GUILayout.Label("DialogueDirector missing.");
                return;
            }

            if (SmallButton("Clear seen flags", 220f) && _saveSystem != null)
            {
                _saveSystem.ClearSeenDialogues();
            }

            if (SmallButton("Replay intro", 160f))
            {
                // The debug panel blocks UGUI taps; close it so the sign box can be tapped.
                _dialogueDirector.PlayOpeningSequence();
                Toggle();
            }

            if (_dialogueDirector.IsPlaying)
            {
                GUILayout.BeginHorizontal();
                if (SmallButton("Advance line", 150f))
                {
                    _dialogueDirector.AdvanceActiveDialogue();
                }

                if (SmallButton("Stop", 80f))
                {
                    _dialogueDirector.StopActiveDialogue();
                }

                GUILayout.EndHorizontal();
            }

            IReadOnlyList<DialogueSequenceSO> sequences = _dialogueDirector.Sequences;
            for (int index = 0; index < sequences.Count; index++)
            {
                DialogueSequenceSO sequence = sequences[index];
                if (sequence == null)
                {
                    continue;
                }

                bool isSeen = _saveSystem != null && _saveSystem.IsDialogueSeen(sequence.DialogueId);
                GUILayout.Label($"{sequence.DialogueId}  @ {sequence.TriggerCash:N0}  {(isSeen ? "seen" : "new")}");

                GUILayout.BeginHorizontal();
                if (SmallButton("Play", 90f))
                {
                    _dialogueDirector.PlaySequenceNow(sequence);
                }

                if (SmallButton("Clear seen", 130f) && _saveSystem != null)
                {
                    _saveSystem.ClearSeenDialogues();
                }

                GUILayout.EndHorizontal();
            }

            GUILayout.Space(10f);
        }

        private void DrawSave()
        {
            GUILayout.Label("<b>Save</b>");
            GUILayout.BeginHorizontal();
            if (SmallButton("Save now", 120f) && _saveSystem != null)
            {
                _saveSystem.SaveGame();
            }

            if (SmallButton("Reload", 110f) && _saveSystem != null)
            {
                _saveSystem.LoadGame();
            }

            if (SmallButton("Wipe + reset", 170f))
            {
                WipeProgress();
            }

            GUILayout.EndHorizontal();
        }

        private void AddGold(double amount)
        {
            if (_economy == null)
            {
                return;
            }

            SetGold(_economy.CurrentGold + amount);
        }

        private void SetGold(double amount)
        {
            if (_economy == null)
            {
                return;
            }

            _economy.RestoreState(_economy.TotalSeconds, System.Math.Max(0.0, amount));
        }

        private void AddSeconds(double seconds)
        {
            if (_economy == null)
            {
                return;
            }

            SetSeconds(_economy.TotalSeconds + seconds);
        }

        private void SetSeconds(double seconds)
        {
            if (_economy == null)
            {
                return;
            }

            _economy.RestoreState(System.Math.Max(0.0, seconds), _economy.CurrentGold);
        }

        private void SetUpgradeLevel(UpgradeDefinitionSO definition, int level)
        {
            if (_upgrades == null || definition == null)
            {
                return;
            }

            int clampedLevel = definition.MaxLevel > 0
                ? Mathf.Clamp(level, 0, definition.MaxLevel)
                : Mathf.Max(0, level);

            List<UpgradeLevelEntry> entries = _upgrades.CaptureLevels();
            bool found = false;
            foreach (UpgradeLevelEntry entry in entries)
            {
                if (entry != null && entry.upgradeId == definition.UpgradeId)
                {
                    entry.level = clampedLevel;
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                entries.Add(new UpgradeLevelEntry
                {
                    upgradeId = definition.UpgradeId,
                    level = clampedLevel
                });
            }

            _upgrades.RestoreLevels(entries);
        }

        private void WipeProgress()
        {
            if (_saveSystem != null)
            {
                _saveSystem.WipeSave();
            }

            _economy?.RestoreState(0.0, 0.0);
            _upgrades?.RestoreLevels(new List<UpgradeLevelEntry>());
        }

        private static bool SmallButton(string label, float width = 74f)
        {
            return GUILayout.Button(label, GUILayout.Width(width), GUILayout.Height(ButtonHeight));
        }

        /// <summary>
        /// Accepts plain numbers plus k/m/b suffixes so long values stay easy to type on a phone.
        /// </summary>
        private static bool TryParseAmount(string raw, out double value)
        {
            value = 0.0;
            if (string.IsNullOrWhiteSpace(raw))
            {
                return false;
            }

            string text = raw.Trim().ToLowerInvariant().Replace(",", string.Empty);
            double multiplier = 1.0;

            if (text.EndsWith("k"))
            {
                multiplier = 1e3;
                text = text.Substring(0, text.Length - 1);
            }
            else if (text.EndsWith("m"))
            {
                multiplier = 1e6;
                text = text.Substring(0, text.Length - 1);
            }
            else if (text.EndsWith("b"))
            {
                multiplier = 1e9;
                text = text.Substring(0, text.Length - 1);
            }

            if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed))
            {
                return false;
            }

            value = parsed * multiplier;
            return true;
        }

        private static string FormatSeconds(double totalSeconds)
        {
            long whole = (long)System.Math.Floor(totalSeconds);
            long hours = whole / 3600;
            long minutes = whole % 3600 / 60;
            long seconds = whole % 60;
            return $"{hours:00}:{minutes:00}:{seconds:00}";
        }
    }
}
