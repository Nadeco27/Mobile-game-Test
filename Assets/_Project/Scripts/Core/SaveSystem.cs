using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using StudioClock.Calendar;
using StudioClock.Upgrades;
using UnityEngine;

namespace StudioClock.Core
{
    /// <summary>
    /// JSON payload. JsonUtility cannot serialize dictionaries, so levels use a list of entries.
    /// </summary>
    [Serializable]
    public sealed class SaveData
    {
        public int version = 3;
        public double totalSeconds;
        public double currentGold;
        public List<UpgradeLevelEntry> upgrades = new List<UpgradeLevelEntry>();
        public List<string> seenDialogues = new List<string>();
        public string lastSavedTimestampUtc;

        /// <summary>First launch date, ISO yyyy-MM-dd. Empty on saves made before the calendar existed.</summary>
        public string startDateLocal;

        /// <summary>One entry per scheduled game day. Empty until the scheduler lands an event.</summary>
        public List<ScheduledCalendarEvent> scheduledEvents = new List<ScheduledCalendarEvent>();

        /// <summary>Wall clock of the last roll attempt, so offline catch-up knows what it missed.</summary>
        public string lastEventRollTimestampUtc;
    }

    /// <summary>
    /// Persists economy and upgrade progress, then grants capped offline idle progress on launch.
    /// </summary>
    public sealed class SaveSystem : MonoBehaviour
    {
        private const int CurrentVersion = 3;
        private const string DefaultFileName = "clockidle_save.json";

        [SerializeField] private ClockEconomyManager _economyManager;
        [SerializeField] private UpgradeManager _upgradeManager;
        [SerializeField] private GameCalendar _gameCalendar;
        [SerializeField] private CalendarScheduler _calendarScheduler;
        [SerializeField] private float _autoSaveIntervalSeconds = 30f;
        [SerializeField] private float _maxOfflineHours = 8f;
        [SerializeField] private string _saveFilePathOverride;

        private readonly HashSet<string> _seenDialogues = new HashSet<string>();

        private float _saveTimer;
        private string _savePath;

        public string SavePath => string.IsNullOrEmpty(_savePath) ? ResolveSavePath() : _savePath;

        private void Awake()
        {
            _savePath = ResolveSavePath();
        }

        private void Start()
        {
            LoadGame();
        }

        private void Update()
        {
            if (_autoSaveIntervalSeconds <= 0f)
            {
                return;
            }

            _saveTimer += Time.unscaledDeltaTime;
            if (_saveTimer >= _autoSaveIntervalSeconds)
            {
                SaveGame();
            }
        }

        private void OnApplicationPause(bool isPaused)
        {
            if (isPaused)
            {
                SaveGame();
            }
        }

        private void OnApplicationQuit()
        {
            SaveGame();
        }

        public void Initialize(ClockEconomyManager economyManager, UpgradeManager upgradeManager, string savePathOverride = null)
        {
            _economyManager = economyManager;
            _upgradeManager = upgradeManager;

            if (!string.IsNullOrEmpty(savePathOverride))
            {
                _saveFilePathOverride = savePathOverride;
                _savePath = savePathOverride;
            }
        }

        public void LoadGame()
        {
            if (_economyManager == null || _upgradeManager == null)
            {
                Debug.LogError("[SaveSystem] Manager references are missing.", this);
                return;
            }

            _saveTimer = 0f;
            string path = SavePath;
            if (!File.Exists(path))
            {
                Debug.Log("[SaveSystem] No save file yet, starting fresh.");
                return;
            }

            try
            {
                string json = File.ReadAllText(path);
                SaveData data = JsonUtility.FromJson<SaveData>(json);
                if (data == null)
                {
                    Debug.LogWarning("[SaveSystem] Save file is empty or unreadable; ignoring it.");
                    return;
                }

                // Seen ids must land before RestoreState: restoring gold fires the director's
                // threshold check, which would otherwise replay an already-finished opening.
                RestoreSeenDialogues(data.seenDialogues);
                RestoreCalendar(data.startDateLocal);
                _economyManager.RestoreState(data.totalSeconds, data.currentGold);
                _upgradeManager.RestoreLevels(data.upgrades);

                double offlineCapHours = CalculateOfflineCapHours(
                    _maxOfflineHours,
                    _upgradeManager.OfflineCapHoursBonus,
                    _economyManager.EventModifiers);
                double offlineSeconds = CalculateOfflineIdleSeconds(
                    data.lastSavedTimestampUtc,
                    DateTime.UtcNow,
                    _upgradeManager.AutoSecondsPerSecond,
                    offlineCapHours);

                if (offlineSeconds > 0.0)
                {
                    _economyManager.AdvanceTime(offlineSeconds);
                }

                // The jump is loaded time, not live speed; keep the forecast tier honest.
                _gameCalendar?.ResetSpeedSampling();

                // Restore the schedule only after the offline grant: event modifiers must never
                // amplify time that was already paid out. Rolls then replay on the reached day.
                _calendarScheduler?.RestoreState(data.scheduledEvents, data.lastEventRollTimestampUtc);
                _calendarScheduler?.CatchUpOffline(DateTime.UtcNow);

                Debug.Log($"[SaveSystem] Loaded save. Offline idle seconds granted: {offlineSeconds:0.##}.");
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[SaveSystem] Failed to load save: {exception.Message}");
            }
        }

        public bool IsDialogueSeen(string dialogueId)
        {
            return !string.IsNullOrEmpty(dialogueId) && _seenDialogues.Contains(dialogueId);
        }

        /// <summary>
        /// Records a played set so it never repeats. The caller decides when to persist.
        /// </summary>
        public void MarkDialogueSeen(string dialogueId)
        {
            if (!string.IsNullOrEmpty(dialogueId))
            {
                _seenDialogues.Add(dialogueId);
            }
        }

        /// <summary>
        /// Testing helper: forget every played set so thresholds can fire again.
        /// </summary>
        public void ClearSeenDialogues()
        {
            _seenDialogues.Clear();
        }

        /// <summary>
        /// Testing helper: removes the save file and forgets dialogue history.
        /// </summary>
        public void WipeSave()
        {
            try
            {
                string path = SavePath;
                if (File.Exists(path))
                {
                    File.Delete(path);
                }

                string tempPath = path + ".tmp";
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[SaveSystem] Failed to wipe save: {exception.Message}");
            }

            ClearSeenDialogues();

            // A wiped save is a fresh game, so the calendar anchors to today again.
            _gameCalendar?.SetStartDate(DateTime.Now.Date);
            _calendarScheduler?.ResetState();
        }

        public void SaveGame()
        {
            if (_economyManager == null || _upgradeManager == null)
            {
                return;
            }

            try
            {
                SaveData data = new SaveData
                {
                    version = CurrentVersion,
                    totalSeconds = _economyManager.TotalSeconds,
                    currentGold = _economyManager.CurrentGold,
                    upgrades = _upgradeManager.CaptureLevels(),
                    seenDialogues = new List<string>(_seenDialogues),
                    lastSavedTimestampUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
                    startDateLocal = _gameCalendar != null ? _gameCalendar.StartDateIso : string.Empty,
                    scheduledEvents = _calendarScheduler != null
                        ? _calendarScheduler.CaptureSchedule()
                        : new List<ScheduledCalendarEvent>(),
                    lastEventRollTimestampUtc = _calendarScheduler != null
                        ? _calendarScheduler.GetRollTimestampUtc()
                        : string.Empty
                };

                string path = SavePath;
                string directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                string tempPath = path + ".tmp";
                File.WriteAllText(tempPath, JsonUtility.ToJson(data, true));

                if (File.Exists(path))
                {
                    File.Delete(path);
                }

                File.Move(tempPath, path);
                _saveTimer = 0f;
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[SaveSystem] Failed to write save: {exception.Message}");
            }
        }

        /// <summary>
        /// Total offline window: upgrade bonus and event flat hours, then the event multiplier.
        /// </summary>
        public static double CalculateOfflineCapHours(
            float baseOfflineHours,
            double upgradeBonusHours,
            EconomyEventModifiers eventModifiers)
        {
            double flatHours = Math.Max(
                0.0,
                baseOfflineHours + upgradeBonusHours + eventModifiers.offlineFlatHours);
            return flatHours * eventModifiers.OfflineMultiplier;
        }

        /// <summary>
        /// Capped offline idle seconds. Negative or malformed timestamps yield zero (clock-tamper guard).
        /// </summary>
        public static double CalculateOfflineIdleSeconds(            string lastSavedTimestampUtc,
            DateTime nowUtc,
            double autoSecondsPerSecond,
            double maxOfflineHours)
        {
            if (autoSecondsPerSecond <= 0.0 || maxOfflineHours <= 0.0 || string.IsNullOrEmpty(lastSavedTimestampUtc))
            {
                return 0.0;
            }

            if (!DateTime.TryParse(
                    lastSavedTimestampUtc,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind,
                    out DateTime lastSaved))
            {
                return 0.0;
            }

            double elapsedSeconds = (nowUtc - lastSaved.ToUniversalTime()).TotalSeconds;
            if (elapsedSeconds <= 0.0)
            {
                return 0.0;
            }

            double cappedSeconds = Math.Min(elapsedSeconds, maxOfflineHours * 3600.0);
            return cappedSeconds * autoSecondsPerSecond;
        }

        private void RestoreSeenDialogues(List<string> seenDialogues)
        {
            _seenDialogues.Clear();
            if (seenDialogues == null)
            {
                return;
            }

            foreach (string dialogueId in seenDialogues)
            {
                if (!string.IsNullOrEmpty(dialogueId))
                {
                    _seenDialogues.Add(dialogueId);
                }
            }
        }

        /// <summary>
        /// Restores the first-launch anchor. Missing or malformed values keep the device date
        /// resolved by the calendar, which covers saves written before the calendar existed.
        /// </summary>
        private void RestoreCalendar(string startDateLocal)
        {
            if (_gameCalendar == null || string.IsNullOrWhiteSpace(startDateLocal))
            {
                return;
            }

            if (DateTime.TryParseExact(
                    startDateLocal.Trim(),
                    GameCalendar.IsoDateFormat,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out DateTime startDate))
            {
                _gameCalendar.SetStartDate(startDate);
            }
        }

        private string ResolveSavePath()
        {
            return !string.IsNullOrEmpty(_saveFilePathOverride)
                ? _saveFilePathOverride
                : Path.Combine(Application.persistentDataPath, DefaultFileName);
        }
    }
}
