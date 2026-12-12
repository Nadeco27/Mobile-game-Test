using System;
using System.Collections.Generic;
using System.Globalization;
using StudioClock.Core;
using StudioClock.Dialogue;
using StudioClock.Upgrades;
using UnityEngine;

namespace StudioClock.Calendar
{
    /// <summary>One forecast window step: the speed floor and how many days become visible.</summary>
    [Serializable]
    public sealed class ForecastTier
    {
        [Tooltip("Minimum measured game seconds per real second for this tier.")]
        public double minSecondsPerSecond;

        [Min(1)]
        public int days = 2;
    }

    /// <summary>
    /// Rolls for events on real time, keeps one event per game day, and owns the persisted
    /// schedule. Forecast visibility scales with measured game speed but shrinking the window
    /// never cancels an event that is already scheduled.
    /// </summary>
    public sealed class CalendarScheduler : MonoBehaviour
    {
        [SerializeField] private GameCalendar _gameCalendar;
        [SerializeField] private CalendarEventCatalogSO _catalog;
        [SerializeField] private UpgradeManager _upgradeManager;
        [SerializeField] private SaveSystem _saveSystem;

        [Header("Rolling")]
        [SerializeField] private bool _isSchedulingEnabled = true;
        [SerializeField, Min(1f)] private float _rollIntervalSeconds = 180f;
        [SerializeField, Range(0f, 100f)] private float _baseChancePercent = 3f;
        [Tooltip("Rolls missed while offline are replayed up to this many hours. 0 means no cap.")]
        [SerializeField, Min(0f)] private float _maxOfflineCatchUpHours = 24f;

        [Header("Forecast window")]
        [Tooltip("Speed tiers for how many future days the calendar shows. Highest passing tier wins.")]
        [SerializeField] private List<ForecastTier> _forecastTiers = new List<ForecastTier>
        {
            new ForecastTier { minSecondsPerSecond = 0.0, days = 2 },
            new ForecastTier { minSecondsPerSecond = 2.0, days = 4 },
            new ForecastTier { minSecondsPerSecond = 10.0, days = 7 },
            new ForecastTier { minSecondsPerSecond = 100.0, days = 14 }
        };

        private readonly List<ScheduledCalendarEvent> _schedule = new List<ScheduledCalendarEvent>();
        private DateTime _lastRollUtc;
        private double _chanceBonusPercent;

        public event Action OnScheduleChanged;
        public event Action OnEventScheduled;

        public IReadOnlyList<ScheduledCalendarEvent> Schedule => _schedule;
        public bool IsSchedulingEnabled => _isSchedulingEnabled;
        public double ChanceBonusPercent => _chanceBonusPercent;

        /// <summary>Base chance plus any upgrade and external bonus, capped at 100%.</summary>
        public double EventChancePercent => Math.Clamp(
            _baseChancePercent
                + _chanceBonusPercent
                + (_upgradeManager != null ? _upgradeManager.EventChanceBonus : 0.0),
            0.0,
            100.0);

        /// <summary>Events do not roll until a dialogue reward unlocks the calendar.</summary>
        private bool IsFeatureLocked()
        {
            return _saveSystem != null &&
                   !_saveSystem.IsFeatureUnlocked(FeatureUnlock.EventsCalendar);
        }

        /// <summary>Days of future schedule the calendar may reveal at the current speed.</summary>
        public int ForecastDays => ResolveForecastDays(
            _gameCalendar != null ? _gameCalendar.MeasuredSecondsPerSecond : 0.0,
            _forecastTiers,
            2);

        public long CurrentDayIndex => _gameCalendar != null ? _gameCalendar.CurrentDayIndex : 0L;

        private void Awake()
        {
            if (_saveSystem == null)
            {
                _saveSystem = FindFirstObjectByType<SaveSystem>(FindObjectsInactive.Include);
            }

            _lastRollUtc = DateTime.UtcNow;
        }

        private void OnEnable()
        {
            if (_gameCalendar != null)
            {
                _gameCalendar.OnDayRolled += HandleDayRolled;
            }
        }

        private void OnDisable()
        {
            if (_gameCalendar != null)
            {
                _gameCalendar.OnDayRolled -= HandleDayRolled;
            }
        }

        private void Update()
        {
            Tick(DateTime.UtcNow);
        }

        public void Initialize(
            GameCalendar gameCalendar,
            CalendarEventCatalogSO catalog,
            UpgradeManager upgradeManager = null)
        {
            _gameCalendar = gameCalendar;
            _catalog = catalog;
            _upgradeManager = upgradeManager;
        }

        /// <summary>Runtime bonus from the event-chance upgrade; percent points.</summary>
        public void SetChanceBonusPercent(double chanceBonusPercent)
        {
            _chanceBonusPercent = chanceBonusPercent;
        }

        public void SetSchedulingEnabled(bool isEnabled)
        {
            _isSchedulingEnabled = isEnabled;
        }

        /// <summary>
        /// Applies real time passed since the last roll. Live frames and the offline catch-up
        /// share this path so cadence stays consistent; the cap guards clock tampering.
        /// </summary>
        public int Tick(DateTime nowUtc)
        {
            if (IsFeatureLocked())
            {
                // Keep the roll cursor current so unlocking never replays the locked period.
                _lastRollUtc = nowUtc;
                return 0;
            }

            if (!_isSchedulingEnabled || _catalog == null)
            {
                return 0;
            }

            if (_lastRollUtc == default)
            {
                _lastRollUtc = nowUtc;
                return 0;
            }

            double elapsed = (nowUtc - _lastRollUtc).TotalSeconds;
            if (elapsed < _rollIntervalSeconds)
            {
                return 0;
            }

            int rolls = CalculateRollCount(elapsed, _rollIntervalSeconds, _maxOfflineCatchUpHours);
            if (rolls <= 0)
            {
                return 0;
            }

            int scheduled = PerformRolls(rolls);

            double capSeconds = _maxOfflineCatchUpHours > 0f ? _maxOfflineCatchUpHours * 3600.0 : 0.0;
            if (capSeconds > 0.0 && elapsed > capSeconds)
            {
                // Capped catch-up must not leave a backlog that replays again next frame.
                _lastRollUtc = nowUtc;
            }
            else
            {
                _lastRollUtc = _lastRollUtc.AddSeconds(rolls * _rollIntervalSeconds);
            }

            return scheduled;
        }

        /// <summary>
        /// Replays rolls missed while the game was closed. Mirrors live ticking with the same
        /// 24 hour cap so a long absence cannot fill the schedule several windows deep.
        /// </summary>
        public int CatchUpOffline(DateTime nowUtc)
        {
            if (IsFeatureLocked())
            {
                _lastRollUtc = nowUtc;
                return 0;
            }

            if (!_isSchedulingEnabled || _catalog == null)
            {
                return 0;
            }

            if (_lastRollUtc == default)
            {
                _lastRollUtc = nowUtc;
                return 0;
            }

            double elapsed = (nowUtc - _lastRollUtc).TotalSeconds;
            if (elapsed <= 0.0)
            {
                return 0;
            }

            int scheduled = Tick(nowUtc);

            // Tick already clamped the cursor; a negative jump must not roll backwards either.
            if ((nowUtc - _lastRollUtc).TotalSeconds < 0.0)
            {
                _lastRollUtc = nowUtc;
            }

            if (scheduled > 0)
            {
                Debug.Log(
                    $"[Calendar] Offline catch-up: {elapsed:0} real seconds, {scheduled} event(s) scheduled.");
            }

            return scheduled;
        }

        /// <summary>Debug helper: ignores the chance roll and fills the next free forecast day.</summary>
        public bool TryScheduleRandomEvent(out long dayIndex)
        {
            dayIndex = CurrentDayIndex;
            if (IsFeatureLocked() || _catalog == null || _catalog.TotalWeight <= 0)
            {
                return false;
            }

            if (!TryFindFreeDay(ForecastDays, out dayIndex))
            {
                return false;
            }

            int roll = UnityEngine.Random.Range(0, _catalog.TotalWeight);
            return TryScheduleForDay(dayIndex, roll);
        }

        public void ClearSchedule()
        {
            ResetState();
        }

        public bool TryScheduleForDay(long dayIndex, int roll)
        {
            if (_catalog == null || _catalog.TotalWeight <= 0)
            {
                return false;
            }

            if (dayIndex < CurrentDayIndex || HasEventOnDay(dayIndex))
            {
                return false;
            }

            CalendarEventDefinitionSO definition = _catalog.PickByRoll(roll);
            if (definition == null)
            {
                return false;
            }

            _schedule.Add(new ScheduledCalendarEvent
            {
                dayIndex = dayIndex,
                roll = roll,
                eventId = definition.EventId
            });

            OnEventScheduled?.Invoke();
            OnScheduleChanged?.Invoke();
            return true;
        }

        public bool HasEventOnDay(long dayIndex)
        {
            foreach (ScheduledCalendarEvent scheduled in _schedule)
            {
                if (scheduled != null && scheduled.dayIndex == dayIndex)
                {
                    return true;
                }
            }

            return false;
        }

        public ScheduledCalendarEvent GetScheduledEvent(long dayIndex)
        {
            foreach (ScheduledCalendarEvent scheduled in _schedule)
            {
                if (scheduled != null && scheduled.dayIndex == dayIndex)
                {
                    return scheduled;
                }
            }

            return null;
        }

        /// <summary>Event that owns today, if any.</summary>
        public ScheduledCalendarEvent GetActiveEvent()
        {
            return GetScheduledEvent(CurrentDayIndex);
        }

        /// <summary>True while the day still falls inside the current forecast window.</summary>
        public bool IsWithinForecast(long dayIndex)
        {
            long current = CurrentDayIndex;
            return dayIndex >= current && dayIndex < current + ForecastDays;
        }

        public CalendarEventDefinitionSO ResolveDefinition(ScheduledCalendarEvent scheduled)
        {
            if (scheduled == null || _catalog == null)
            {
                return null;
            }

            CalendarEventDefinitionSO byId = _catalog.FindById(scheduled.eventId);
            return byId != null ? byId : _catalog.PickByRoll(scheduled.roll);
        }

        public void RestoreState(List<ScheduledCalendarEvent> scheduledEvents, string lastRollTimestampUtc)
        {
            _schedule.Clear();

            // A locked calendar keeps its roll cursor but drops events saved before the lock:
            // the launcher is hidden, so stale entries would only feed the economy unseen.
            if (!IsFeatureLocked() && scheduledEvents != null)
            {
                foreach (ScheduledCalendarEvent scheduled in scheduledEvents)
                {
                    if (scheduled != null && scheduled.dayIndex >= 0 && !HasEventOnDay(scheduled.dayIndex))
                    {
                        _schedule.Add(scheduled);
                    }
                }
            }

            _lastRollUtc = TryParseTimestamp(lastRollTimestampUtc, out DateTime parsed)
                ? parsed
                : DateTime.UtcNow;

            PrunePastDays();
            OnScheduleChanged?.Invoke();
        }

        public void ResetState()
        {
            _schedule.Clear();
            _lastRollUtc = DateTime.UtcNow;
            OnScheduleChanged?.Invoke();
        }

        public List<ScheduledCalendarEvent> CaptureSchedule()
        {
            return new List<ScheduledCalendarEvent>(_schedule);
        }

        /// <summary>Timestamp to persist: now minus the in-progress roll interval.</summary>
        public string GetRollTimestampUtc()
        {
            return _lastRollUtc.ToString("o", CultureInfo.InvariantCulture);
        }

        public void PrunePastDays()
        {
            long current = CurrentDayIndex;
            int removed = _schedule.RemoveAll(scheduled => scheduled == null || scheduled.dayIndex < current);
            if (removed > 0)
            {
                OnScheduleChanged?.Invoke();
            }
        }

        public static int ResolveForecastDays(
            double measuredSecondsPerSecond,
            IReadOnlyList<ForecastTier> tiers,
            int fallbackDays)
        {
            int bestDays = Mathf.Max(1, fallbackDays);

            if (tiers == null || double.IsNaN(measuredSecondsPerSecond))
            {
                return bestDays;
            }

            double bestFloor = double.NegativeInfinity;
            foreach (ForecastTier tier in tiers)
            {
                if (tier == null || tier.minSecondsPerSecond < bestFloor)
                {
                    continue;
                }

                if (measuredSecondsPerSecond < tier.minSecondsPerSecond)
                {
                    continue;
                }

                bestFloor = tier.minSecondsPerSecond;
                bestDays = Mathf.Max(1, tier.days);
            }

            return bestDays;
        }

        /// <summary>Whole rolls earned by elapsed real time, capped by the offline limit.</summary>
        public static int CalculateRollCount(
            double elapsedSeconds,
            double intervalSeconds,
            double maxCatchUpHours)
        {
            if (intervalSeconds <= 0.0 || double.IsNaN(elapsedSeconds) || elapsedSeconds <= 0.0)
            {
                return 0;
            }

            double capped = elapsedSeconds;
            if (maxCatchUpHours > 0.0)
            {
                capped = Math.Min(capped, maxCatchUpHours * 3600.0);
            }

            double rolls = Math.Floor(capped / intervalSeconds);
            if (double.IsNaN(rolls) || rolls <= 0.0)
            {
                return 0;
            }

            return rolls >= int.MaxValue ? int.MaxValue : (int)rolls;
        }

        private int PerformRolls(int count)
        {
            int scheduled = 0;
            for (int index = 0; index < count; index++)
            {
                if (TryRollOnce())
                {
                    scheduled++;
                }
            }

            PrunePastDays();
            return scheduled;
        }

        private bool TryRollOnce()
        {
            if (_catalog == null || _catalog.TotalWeight <= 0)
            {
                return false;
            }

            // Chance is rolled first so a lucky roll still needs a free day to land on.
            if (UnityEngine.Random.value * 100f >= EventChancePercent)
            {
                return false;
            }

            if (!TryFindFreeDay(ForecastDays, out long dayIndex))
            {
                return false;
            }

            int roll = UnityEngine.Random.Range(0, _catalog.TotalWeight);
            return TryScheduleForDay(dayIndex, roll);
        }

        private bool TryFindFreeDay(int forecastDays, out long dayIndex)
        {
            long current = CurrentDayIndex;
            int freeDays = 0;
            for (int offset = 0; offset < forecastDays; offset++)
            {
                if (!HasEventOnDay(current + offset))
                {
                    freeDays++;
                }
            }

            if (freeDays <= 0)
            {
                dayIndex = current;
                return false;
            }

            int pick = UnityEngine.Random.Range(0, freeDays);
            for (int offset = 0; offset < forecastDays; offset++)
            {
                long candidate = current + offset;
                if (HasEventOnDay(candidate))
                {
                    continue;
                }

                if (pick == 0)
                {
                    dayIndex = candidate;
                    return true;
                }

                pick--;
            }

            dayIndex = current;
            return false;
        }

        private void HandleDayRolled(long dayIndex, DateTime date)
        {
            PrunePastDays();
        }

        private static bool TryParseTimestamp(string timestampUtc, out DateTime parsed)
        {
            parsed = default;
            if (string.IsNullOrWhiteSpace(timestampUtc))
            {
                return false;
            }

            return DateTime.TryParse(
                timestampUtc,
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out parsed);
        }
    }
}
