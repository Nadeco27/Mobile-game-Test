using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using StudioClock.Calendar;
using StudioClock.Dialogue;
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
        public int version = 7;
        public double totalSeconds;
        public double currentGold;
        public List<UpgradeLevelEntry> upgrades = new List<UpgradeLevelEntry>();
        public List<string> seenDialogues = new List<string>();
        public string lastSavedTimestampUtc;

        /// <summary>Offline game time waiting for the idle reward panel. Zero once claimed.</summary>
        public double pendingIdleSeconds;

        /// <summary>Cash already priced for the pending idle seconds, so a reload cannot reprice it.</summary>
        public double pendingIdleGold;

        /// <summary>Wall-clock window behind the pending reward, kept for the "away for" line.</summary>
        public double pendingAwaySeconds;

        /// <summary>First launch date, ISO yyyy-MM-dd. Empty on saves made before the calendar existed.</summary>
        public string startDateLocal;

        /// <summary>One entry per scheduled game day. Empty until the scheduler lands an event.</summary>
        public List<ScheduledCalendarEvent> scheduledEvents = new List<ScheduledCalendarEvent>();

        /// <summary>Wall clock of the last roll attempt, so offline catch-up knows what it missed.</summary>
        public string lastEventRollTimestampUtc;

        /// <summary>Mixer levels, saved from version 5. Older saves migrate to half volume.</summary>
        public float masterVolume = 0.5f;
        public float musicVolume = 0.5f;
        public float sfxVolume = 0.5f;
        public float voiceVolume = 0.5f;

        /// <summary>True once the $20M debt is paid. The tracker stays hidden from then on.</summary>
        public bool storyDebtPaid;

        /// <summary>True after the completion panel is dismissed. Endless mode is active.</summary>
        public bool storyCompleted;

        /// <summary>Stable keys for features unlocked by dialogue rewards.</summary>
        public List<string> unlockedFeatures = new List<string>();
    }

    /// <summary>
    /// Persists economy and upgrade progress. Capped offline idle progress is priced on launch and
    /// parked as a pending reward; only the idle reward panel may claim it.
    /// </summary>
    public sealed class SaveSystem : MonoBehaviour
    {
        private const int CurrentVersion = 7;
        private const string DefaultFileName = "clockidle_save.json";

        // Android SharedPreferences mirror. The JSON file is still the source of truth, but a
        // killed process during a write can leave no file; the mirror keeps the run recoverable.
        private const string MirrorKey = "clockidle_save_mirror_v7";

        // The first dialogue after the intro owns the calendar unlock reward.
        private const string FeatureMigrationDialogueId = "cash_10k";

        // A reward shorter than this stays parked instead of flashing a 00:00 panel.
        private const double MinimumVisibleIdleSeconds = 1.0;

        [SerializeField] private ClockEconomyManager _economyManager;
        [SerializeField] private UpgradeManager _upgradeManager;
        [SerializeField] private GameCalendar _gameCalendar;
        [SerializeField] private CalendarScheduler _calendarScheduler;
        [SerializeField] private StudioClock.Audio.AudioManager _audioManager;
        [SerializeField] private float _autoSaveIntervalSeconds = 10f;
        [SerializeField] private float _maxOfflineHours = 8f;
        [SerializeField] private string _saveFilePathOverride;

        private readonly HashSet<string> _seenDialogues = new HashSet<string>();
        private readonly HashSet<string> _unlockedFeatures = new HashSet<string>();

        private float _saveTimer;
        private string _savePath;

        // Saves are refused until the first load settles: Android can deliver a pause before
        // Start, and overwriting the existing file with fresh defaults would erase all progress.
        private bool _isLoaded;
        private bool _isLoading;

        private double _pendingIdleSeconds;
        private double _pendingIdleGold;
        private double _pendingAwaySeconds;

        // Fresh installs open at half volume so the first launch is never startling.
        private float _masterVolume = 0.5f;
        private float _musicVolume = 0.5f;
        private float _sfxVolume = 0.5f;
        private float _voiceVolume = 0.5f;

        private bool _storyDebtPaid;
        private bool _storyCompleted;

        public float MasterVolume => _masterVolume;
        public float MusicVolume => _musicVolume;
        public float SfxVolume => _sfxVolume;
        public float VoiceVolume => _voiceVolume;

        public bool StoryDebtPaid => _storyDebtPaid;
        public bool StoryCompleted => _storyCompleted;
        public bool IsStoryFinished => _storyDebtPaid || _storyCompleted;

        public string SavePath => string.IsNullOrEmpty(_savePath) ? ResolveSavePath() : _savePath;

        public bool HasPendingIdleReward => _pendingIdleSeconds >= MinimumVisibleIdleSeconds;
        public double PendingIdleSeconds => _pendingIdleSeconds;
        public double PendingIdleGold => _pendingIdleGold;
        public double PendingAwaySeconds => _pendingAwaySeconds;

        /// <summary>Raised after a load attempt settles, so UI can react to a freshly computed reward.</summary>
        public event Action OnLoadCompleted;

        /// <summary>Raised when a reward is parked or claimed.</summary>
        public event Action OnPendingIdleRewardChanged;

        /// <summary>Raised when a dialogue reward unlocks a feature.</summary>
        public event Action OnFeaturesChanged;

        private void Awake()
        {
            _savePath = ResolveSavePath();

            if (_audioManager == null)
            {
                _audioManager = FindFirstObjectByType<StudioClock.Audio.AudioManager>(
                    FindObjectsInactive.Include);
            }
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

        private void OnApplicationFocus(bool hasFocus)
        {
            // Some Android launchers deliver focus loss without a pause callback first.
            if (!hasFocus)
            {
                SaveGame();
            }
        }

        private void OnApplicationQuit()
        {
            SaveGame();
        }

        /// <summary>
        /// Test harness hook: wiring managers also marks the save as loaded so a harness can
        /// write a fixture without waiting for Start.
        /// </summary>
        public void Initialize(ClockEconomyManager economyManager, UpgradeManager upgradeManager, string savePathOverride = null)
        {
            _economyManager = economyManager;
            _upgradeManager = upgradeManager;

            if (_audioManager == null)
            {
                _audioManager = FindFirstObjectByType<StudioClock.Audio.AudioManager>(
                    FindObjectsInactive.Include);
            }

            if (!string.IsNullOrEmpty(savePathOverride))
            {
                _saveFilePathOverride = savePathOverride;
                _savePath = savePathOverride;
            }

            _isLoaded = true;
        }

        /// <summary>
        /// Applies and remembers the four mixer levels. Persistence waits for the next autosave
        /// or quit, so dragging a slider does not hammer the disk.
        /// </summary>
        public void SetAudioVolumes(float master, float music, float sfx, float voice)
        {
            _masterVolume = Mathf.Clamp01(master);
            _musicVolume = Mathf.Clamp01(music);
            _sfxVolume = Mathf.Clamp01(sfx);
            _voiceVolume = Mathf.Clamp01(voice);
            ApplyAudioVolumes();
        }

        private void ApplyAudioVolumes()
        {
            _audioManager?.ApplyVolumes(_masterVolume, _musicVolume, _sfxVolume, _voiceVolume);
        }

        public void LoadGame()
        {
            if (_economyManager == null || _upgradeManager == null)
            {
                Debug.LogError("[SaveSystem] Manager references are missing.", this);
                return;
            }

            if (_isLoading)
            {
                return;
            }

            _saveTimer = 0f;
            _isLoading = true;

            bool loaded = false;
            bool needsResave = false;
            try
            {
                string path = SavePath;
                if (File.Exists(path))
                {
                    loaded = TryApplySaveFile(path);
                }
                else
                {
                    Debug.Log($"[SaveSystem] No save file at {path}.");
                }

                // A killed process can die between the temp write and the rename; recover it.
                string tempPath = path + ".tmp";
                if (!loaded && File.Exists(tempPath))
                {
                    loaded = TryApplySaveFile(tempPath);
                    needsResave = loaded;
                    if (loaded)
                    {
                        Debug.Log("[SaveSystem] Recovered an interrupted save write.");
                    }
                }

                if (!loaded)
                {
                    loaded = TryApplyMirror();
                }

                if (!loaded)
                {
                    Debug.Log("[SaveSystem] Starting fresh; no readable save or mirror.");
                    // No saved mix yet: push the half-volume defaults so launch is quiet.
                    ApplyAudioVolumes();
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[SaveSystem] Failed to load save: {exception}");
                ApplyAudioVolumes();
            }
            finally
            {
                _isLoading = false;
                _isLoaded = true;
            }

            if (needsResave)
            {
                SaveGame();
            }

            OnLoadCompleted?.Invoke();
        }

        private bool TryApplySaveFile(string path)
        {
            try
            {
                string json = File.ReadAllText(path);
                SaveData data = JsonUtility.FromJson<SaveData>(json);
                if (data == null)
                {
                    Debug.LogWarning($"[SaveSystem] Save at {path} parsed empty.");
                    return false;
                }

                ApplySaveData(data, path);
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[SaveSystem] Could not read save at {path}: {exception}");
                return false;
            }
        }

        private bool TryApplyMirror()
        {
            string json = PlayerPrefs.GetString(MirrorKey, string.Empty);
            if (string.IsNullOrEmpty(json))
            {
                return false;
            }

            try
            {
                SaveData data = JsonUtility.FromJson<SaveData>(json);
                if (data == null)
                {
                    return false;
                }

                ApplySaveData(data, "PlayerPrefs mirror");
                Debug.Log("[SaveSystem] Loaded the PlayerPrefs mirror.");
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[SaveSystem] Mirror load failed: {exception}");
                return false;
            }
        }

        private void ApplySaveData(SaveData data, string source)
        {
            // Seen ids must land before RestoreState: restoring gold fires the director's
            // threshold check, which would otherwise replay an already-finished opening.
            RestoreSeenDialogues(data.seenDialogues);
            RestoreFeatureUnlocks(data.unlockedFeatures, data.version, data.seenDialogues);
            RestoreCalendar(data.startDateLocal);
            _economyManager.RestoreState(data.totalSeconds, data.currentGold);
            _upgradeManager.RestoreLevels(data.upgrades);
            RestoreAudioVolumes(
                data.version,
                data.masterVolume,
                data.musicVolume,
                data.sfxVolume,
                data.voiceVolume);
            RestoreStoryState(data.version, data.storyDebtPaid, data.storyCompleted);
            RestorePendingReward(
                data.pendingIdleSeconds,
                data.pendingIdleGold,
                data.pendingAwaySeconds);

            double offlineCapHours = CalculateOfflineCapHours(
                _maxOfflineHours,
                _upgradeManager.OfflineCapHoursBonus,
                _economyManager.EventModifiers);
            double awaySeconds = CalculateOfflineAwaySeconds(
                data.lastSavedTimestampUtc,
                DateTime.UtcNow,
                offlineCapHours);
            double offlineSeconds = awaySeconds * _upgradeManager.AutoSecondsPerSecond;

            if (offlineSeconds > 0.0)
            {
                ParkPendingIdleReward(offlineSeconds, awaySeconds);
            }

            // The jump is loaded time, not live speed; keep the forecast tier honest.
            _gameCalendar?.ResetSpeedSampling();

            // Restore the schedule only after the reward is priced: event modifiers must never
            // amplify time that was already earned. Rolls then replay on the reached day.
            _calendarScheduler?.RestoreState(data.scheduledEvents, data.lastEventRollTimestampUtc);
            _calendarScheduler?.CatchUpOffline(DateTime.UtcNow);

            Debug.Log(
                $"[SaveSystem] Loaded {source}. Gold: {_economyManager.CurrentGold:0.##}, " +
                $"time: {_economyManager.TotalSeconds:0.##}s, pending idle: " +
                $"{_pendingIdleSeconds:0.##}s ({_pendingIdleGold:0.##} cash), " +
                $"away {_pendingAwaySeconds:0.##}s.");
        }

        /// <summary>
        /// Credits the parked reward exactly once. Saves immediately so a crash cannot replay it.
        /// </summary>
        public bool ClaimPendingIdleReward()
        {
            if (_economyManager == null || !HasPendingIdleReward)
            {
                return false;
            }

            double seconds = _pendingIdleSeconds;
            double gold = _pendingIdleGold;
            _pendingIdleSeconds = 0.0;
            _pendingIdleGold = 0.0;
            _pendingAwaySeconds = 0.0;

            _economyManager.ApplyIdleReward(seconds, gold);
            SaveGame();
            OnPendingIdleRewardChanged?.Invoke();
            return true;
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

        /// <summary>True once a dialogue reward has unlocked the feature.</summary>
        public bool IsFeatureUnlocked(FeatureUnlock feature)
        {
            return _unlockedFeatures.Contains(FeatureUnlockKeys.ToKey(feature));
        }

        /// <summary>
        /// Applies a feature unlock. The caller saves once after the whole reward batch lands.
        /// </summary>
        public void MarkFeatureUnlocked(FeatureUnlock feature)
        {
            if (_unlockedFeatures.Add(FeatureUnlockKeys.ToKey(feature)))
            {
                OnFeaturesChanged?.Invoke();
            }
        }

        /// <summary>Records that the $20M debt was paid. The outro plays next.</summary>
        public void MarkStoryDebtPaid()
        {
            _storyDebtPaid = true;
            SaveGame();
        }

        /// <summary>Records that the completion panel was dismissed and endless mode began.</summary>
        public void MarkStoryCompleted()
        {
            _storyCompleted = true;
            SaveGame();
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

            PlayerPrefs.DeleteKey(MirrorKey);
            PlayerPrefs.Save();

            ClearSeenDialogues();
            _unlockedFeatures.Clear();
            OnFeaturesChanged?.Invoke();
            _pendingIdleSeconds = 0.0;
            _pendingIdleGold = 0.0;
            _pendingAwaySeconds = 0.0;
            _storyDebtPaid = false;
            _storyCompleted = false;
            OnPendingIdleRewardChanged?.Invoke();

            // A wiped save is a fresh game, so the calendar anchors to today again.
            _gameCalendar?.SetStartDate(DateTime.Now.Date);
            _calendarScheduler?.ResetState();
            SetAudioVolumes(1f, 1f, 1f, 1f);
        }

        public void SaveGame()
        {
            if (!_isLoaded || _isLoading)
            {
                // Start may not have restored the file yet; never overwrite it with fresh state.
                return;
            }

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
                    pendingIdleSeconds = _pendingIdleSeconds,
                    pendingIdleGold = _pendingIdleGold,
                    pendingAwaySeconds = _pendingAwaySeconds,
                    startDateLocal = _gameCalendar != null ? _gameCalendar.StartDateIso : string.Empty,
                    scheduledEvents = _calendarScheduler != null
                        ? _calendarScheduler.CaptureSchedule()
                        : new List<ScheduledCalendarEvent>(),
                    lastEventRollTimestampUtc = _calendarScheduler != null
                        ? _calendarScheduler.GetRollTimestampUtc()
                        : string.Empty,
                    masterVolume = _masterVolume,
                    musicVolume = _musicVolume,
                    sfxVolume = _sfxVolume,
                    voiceVolume = _voiceVolume,
                    storyDebtPaid = _storyDebtPaid,
                    storyCompleted = _storyCompleted,
                    unlockedFeatures = new List<string>(_unlockedFeatures)
                };

                string json = JsonUtility.ToJson(data, true);
                string path = SavePath;
                string directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                // Write the temp copy first, then overwrite the save. If the process dies mid-copy,
                // the temp file still holds a complete payload and load recovers it.
                string tempPath = path + ".tmp";
                File.WriteAllText(tempPath, json);
                File.Copy(tempPath, path, true);
                File.Delete(tempPath);

                // Android mirror: SharedPreferences survives a kill between file writes.
                PlayerPrefs.SetString(MirrorKey, json);
                PlayerPrefs.Save();

                _saveTimer = 0f;
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[SaveSystem] Failed to write save: {exception}");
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
        public static double CalculateOfflineIdleSeconds(
            string lastSavedTimestampUtc,
            DateTime nowUtc,
            double autoSecondsPerSecond,
            double maxOfflineHours)
        {
            if (autoSecondsPerSecond <= 0.0)
            {
                return 0.0;
            }

            return CalculateOfflineAwaySeconds(lastSavedTimestampUtc, nowUtc, maxOfflineHours)
                * autoSecondsPerSecond;
        }

        /// <summary>
        /// Capped wall-clock window since the last save. Separate from the idle rate so the panel
        /// can say how long the player was away even when the cap shortened the paid window.
        /// </summary>
        public static double CalculateOfflineAwaySeconds(
            string lastSavedTimestampUtc,
            DateTime nowUtc,
            double maxOfflineHours)
        {
            if (maxOfflineHours <= 0.0 || string.IsNullOrEmpty(lastSavedTimestampUtc))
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

            return Math.Min(elapsedSeconds, maxOfflineHours * 3600.0);
        }

        /// <summary>
        /// Saves older than the mixer open at half volume, matching a fresh install.
        /// </summary>
        private void RestoreAudioVolumes(int version, float master, float music, float sfx, float voice)
        {
            if (version < 5)
            {
                SetAudioVolumes(0.5f, 0.5f, 0.5f, 0.5f);
                return;
            }

            SetAudioVolumes(master, music, sfx, voice);
        }

        /// <summary>
        /// Saves before version 6 were written before the debt story existed, so both flags
        /// stay false and the tracker appears as a fresh objective.
        /// </summary>
        private void RestoreStoryState(int version, bool debtPaid, bool completed)
        {
            _storyDebtPaid = version >= 6 && debtPaid;
            _storyCompleted = version >= 6 && completed;
        }

        /// <summary>
        /// Saves before version 7 had no feature unlocks. If the first post-intro dialogue was
        /// already played, keep the calendar available instead of permanently locking old saves.
        /// </summary>
        private void RestoreFeatureUnlocks(
            List<string> unlockedFeatures,
            int version,
            List<string> seenDialogues)
        {
            _unlockedFeatures.Clear();

            if (version >= 7)
            {
                if (unlockedFeatures != null)
                {
                    foreach (string feature in unlockedFeatures)
                    {
                        if (!string.IsNullOrEmpty(feature))
                        {
                            _unlockedFeatures.Add(feature);
                        }
                    }
                }
            }
            else if (seenDialogues != null &&
                     seenDialogues.Contains(FeatureMigrationDialogueId))
            {
                _unlockedFeatures.Add(FeatureUnlockKeys.EventsCalendar);
            }

            OnFeaturesChanged?.Invoke();
        }

        private void RestorePendingReward(double seconds, double gold, double awaySeconds)
        {
            _pendingIdleSeconds = Math.Max(0.0, seconds);
            _pendingIdleGold = Math.Max(0.0, gold);
            _pendingAwaySeconds = Math.Max(0.0, awaySeconds);
            OnPendingIdleRewardChanged?.Invoke();
        }

        /// <summary>
        /// Adds a fresh offline window to whatever is still unclaimed. Gold is priced against the
        /// total including pending seconds so reloading cannot award the same whole seconds twice.
        /// </summary>
        private void ParkPendingIdleReward(double idleSeconds, double awaySeconds)
        {
            if (idleSeconds <= 0.0)
            {
                return;
            }

            double startWhole = Math.Floor(_economyManager.TotalSeconds + _pendingIdleSeconds);
            double endWhole = Math.Floor(
                _economyManager.TotalSeconds + _pendingIdleSeconds + idleSeconds);
            double wholeSeconds = Math.Max(0.0, endWhole - startWhole);

            _pendingIdleSeconds += idleSeconds;
            _pendingIdleGold += wholeSeconds * _economyManager.IdleGoldPerSecond;
            _pendingAwaySeconds += Math.Max(0.0, awaySeconds);
            OnPendingIdleRewardChanged?.Invoke();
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
