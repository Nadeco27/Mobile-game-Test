using System;
using System.Globalization;
using StudioClock.Core;
using UnityEngine;

namespace StudioClock.Calendar
{
    /// <summary>
    /// Derives the in-game date from clock time and keeps the first-launch date as the anchor.
    /// The anchor is persisted once; later device date changes are ignored.
    /// </summary>
    public sealed class GameCalendar : MonoBehaviour
    {
        public const double SecondsPerDay = 86400.0;
        public const string IsoDateFormat = "yyyy-MM-dd";

        [SerializeField] private ClockEconomyManager _economyManager;

        [Tooltip("Testing only. Empty means the device local date on first launch.")]
        [SerializeField] private string _startDateOverride = string.Empty;

        [Header("Speed sampling")]
        [SerializeField, Min(0.1f)] private float _speedHalfLifeSeconds = 2f;
        [SerializeField, Tooltip("Upper bound for one speed sample; guards against offline jumps.")]
        private double _maxSampleSecondsPerSecond = 1000000.0;

        private DateTime _startDate;
        private bool _hasStartDate;
        private long _dayIndex;
        private DateTime _currentDate;
        private bool _hasPolled;
        private bool _hasSpeedBaseline;
        private double _lastTotalSeconds;
        private double _measuredSpeed;

        /// <summary>First launch date. Never re-read from the device once set.</summary>
        public DateTime StartDate
        {
            get
            {
                EnsureStartDate();
                return _startDate;
            }
        }

        public string StartDateIso => StartDate.ToString(IsoDateFormat, CultureInfo.InvariantCulture);

        public DateTime CurrentDate
        {
            get
            {
                EnsureStartDate();
                double totalSeconds = _economyManager != null ? _economyManager.TotalSeconds : 0.0;
                return GetDateForDayIndex(_startDate, GetDayIndex(totalSeconds));
            }
        }

        public long CurrentDayIndex
        {
            get
            {
                return _economyManager != null ? GetDayIndex(_economyManager.TotalSeconds) : _dayIndex;
            }
        }

        /// <summary>Smoothed game seconds per real second, including taps.</summary>
        public double MeasuredSecondsPerSecond => _measuredSpeed;

        /// <summary>Fires once whenever the derived date changes, including multi-day jumps.</summary>
        public event Action<DateTime> OnDateChanged;

        /// <summary>New day index plus its date. Also fires for multi-day jumps, once per jump.</summary>
        public event Action<long, DateTime> OnDayRolled;

        private void Awake()
        {
            EnsureStartDate();
            RefreshDate(notify: false);
        }

        private void Update()
        {
            TrackSpeed();
            RefreshDate(notify: true);
        }

        public void Initialize(ClockEconomyManager economyManager, DateTime? startDate = null)
        {
            _economyManager = economyManager;

            if (startDate.HasValue)
            {
                SetStartDate(startDate.Value);
                return;
            }

            RefreshDate(notify: true);
        }

        /// <summary>
        /// Restores the persisted anchor. Changing it recalculates the current date immediately.
        /// </summary>
        public void SetStartDate(DateTime startDate)
        {
            DateTime normalized = startDate.Date;
            bool changed = !_hasStartDate || normalized != _startDate;

            _startDate = normalized;
            _hasStartDate = true;

            if (changed && _hasPolled)
            {
                RefreshDate(notify: true);
                return;
            }

            RefreshDate(notify: false);
        }

        public bool TryGetStartDate(out DateTime startDate)
        {
            EnsureStartDate();
            startDate = _startDate;
            return _hasStartDate;
        }

        public DateTime GetDateForDayIndex(long dayIndex)
        {
            return GetDateForDayIndex(StartDate, dayIndex);
        }

        public long GetDayIndexForDate(DateTime date)
        {
            return (long)(date.Date - StartDate).TotalDays;
        }

        public double GetSecondsUntilNextDay()
        {
            double totalSeconds = _economyManager != null ? _economyManager.TotalSeconds : 0.0;
            double secondsIntoDay = totalSeconds % SecondsPerDay;
            if (secondsIntoDay < 0.0)
            {
                secondsIntoDay += SecondsPerDay;
            }

            return SecondsPerDay - secondsIntoDay;
        }

        /// <summary>
        /// Call after loading or granting offline time so the jump does not read as a speed spike.
        /// </summary>
        public void ResetSpeedSampling()
        {
            _measuredSpeed = 0.0;
            _hasSpeedBaseline = false;
            _lastTotalSeconds = _economyManager != null ? _economyManager.TotalSeconds : 0.0;
        }

        public static long GetDayIndex(double totalSeconds)
        {
            if (double.IsNaN(totalSeconds) || double.IsInfinity(totalSeconds) || totalSeconds <= 0.0)
            {
                return 0;
            }

            return (long)Math.Floor(totalSeconds / SecondsPerDay);
        }

        public static DateTime GetDateForDayIndex(DateTime startDate, long dayIndex)
        {
            return startDate.Date.AddDays(dayIndex);
        }

        private void EnsureStartDate()
        {
            if (_hasStartDate)
            {
                return;
            }

            if (!string.IsNullOrWhiteSpace(_startDateOverride) &&
                DateTime.TryParseExact(
                    _startDateOverride.Trim(),
                    IsoDateFormat,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out DateTime parsedOverride))
            {
                _startDate = parsedOverride.Date;
            }
            else
            {
                _startDate = DateTime.Now.Date;
            }

            _hasStartDate = true;
        }

        private void RefreshDate(bool notify)
        {
            EnsureStartDate();

            double totalSeconds = _economyManager != null ? _economyManager.TotalSeconds : 0.0;
            long index = GetDayIndex(totalSeconds);
            DateTime date = GetDateForDayIndex(_startDate, index);

            bool wasPolled = _hasPolled;
            bool dateChanged = index != _dayIndex || date != _currentDate;

            _dayIndex = index;
            _currentDate = date;
            _hasPolled = true;

            if (!notify || !wasPolled || !dateChanged)
            {
                return;
            }

            OnDateChanged?.Invoke(date);
            OnDayRolled?.Invoke(index, date);
        }

        private void TrackSpeed()
        {
            if (_economyManager == null)
            {
                return;
            }

            double totalSeconds = _economyManager.TotalSeconds;
            float deltaTime = Time.unscaledDeltaTime;

            if (!_hasSpeedBaseline || deltaTime <= 0f)
            {
                _lastTotalSeconds = totalSeconds;
                _hasSpeedBaseline = true;
                return;
            }

            double gained = Math.Max(0.0, totalSeconds - _lastTotalSeconds);
            _lastTotalSeconds = totalSeconds;

            double instant = Math.Min(Math.Max(1.0, _maxSampleSecondsPerSecond), gained / deltaTime);
            double alpha = 1.0 - Math.Exp(-deltaTime / Math.Max(0.1f, _speedHalfLifeSeconds));
            _measuredSpeed += (instant - _measuredSpeed) * alpha;
        }
    }
}
