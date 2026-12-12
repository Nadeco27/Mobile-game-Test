using System;
using UnityEngine;

namespace StudioClock.Core
{
    /// <summary>
    /// Owns clock time and gold. Pure state + events so HUD and visuals never read gameplay state directly.
    /// Tap bonuses (crit, lucky, overtime, chrono bank) resolve here; rates come from the upgrade manager.
    /// </summary>
    public sealed class ClockEconomyManager : MonoBehaviour
    {
        public const double CritMultiplier = 10.0;
        public const double LuckyMultiplier = 5.0;

        private const double OvertimeRampSeconds = 10.0;
        private const double OvertimeResetSeconds = 1.5;
        private const double MinChronoClaimSeconds = 1.0;

        [Header("Economy")]
        [SerializeField] private double _goldPerSecond = 1.0;
        [SerializeField] private double _goldMultiplier = 1.0;
        [SerializeField] private double _clickPowerSeconds = 1.0;

        [Header("Progression")]
        [SerializeField] private bool _isPassiveProgressionEnabled = true;

        [Header("Tap bonuses")]
        [SerializeField] private double _critChancePercent;
        [SerializeField] private double _luckyTapChancePercent;
        [SerializeField] private double _overtimeMaxBonus;
        [SerializeField] private double _chronoBankCapacitySeconds;

        private double _totalSeconds;
        private double _currentGold;
        private long _rewardedWholeSeconds;

        private double _chronoBankSeconds;
        private double _overtimeMultiplier = 1.0;
        private double _overtimeElapsed;
        private double _timeSinceTap = double.MaxValue;
        private double _lastTapGoldValue;
        private bool _lastTapWasCritical;
        private EconomyEventModifiers _eventModifiers;

        public double TotalSeconds => _totalSeconds;
        public double CurrentGold => _currentGold;

        /// <summary>Upgrade click power with the active event's click modifier applied.</summary>
        public double ClickPowerSeconds => Math.Max(
            0.0,
            (_clickPowerSeconds + _eventModifiers.clickFlat) * _eventModifiers.ClickMultiplier);

        /// <summary>Upgrade gold multiplier with the active event's gold modifier applied.</summary>
        public double GoldMultiplier => Math.Max(
            0.0,
            (_goldMultiplier + _eventModifiers.goldFlat) * _eventModifiers.GoldMultiplier);

        public double GoldPerSecond => _goldPerSecond;

        /// <summary>
        /// Upgrade-only cash rate. Offline rewards are priced without calendar modifiers so a
        /// pending reward cannot grow while the panel sits open.
        /// </summary>
        public double IdleGoldPerSecond => _goldPerSecond * Math.Max(0.0, _goldMultiplier);

        public bool IsPassiveProgressionEnabled => _isPassiveProgressionEnabled;

        /// <summary>Upgrade crit chance with the active event's crit modifier applied.</summary>
        public double CritChancePercent => Math.Clamp(
            (_critChancePercent + _eventModifiers.critFlat) * _eventModifiers.CritMultiplier,
            0.0,
            100.0);

        public double ChronoBankSeconds => _chronoBankSeconds;

        /// <summary>Upgrade capacity with the active event's chrono modifier applied.</summary>
        public double ChronoBankCapacitySeconds => Math.Max(
            0.0,
            (_chronoBankCapacitySeconds + _eventModifiers.chronoFlatSeconds) * _eventModifiers.ChronoMultiplier);

        public bool IsChronoBankReady => ChronoBankCapacitySeconds > 0.0 && _chronoBankSeconds >= MinChronoClaimSeconds;
        public double OvertimeMultiplier => _overtimeMultiplier;
        public double LastTapGoldValue => _lastTapGoldValue;
        public bool LastTapWasCritical => _lastTapWasCritical;

        public EconomyEventModifiers EventModifiers => _eventModifiers;
        public double EventIdleRateMultiplier => _eventModifiers.IdleMultiplier;
        public double EventIdleFlatSecondsPerSecond => _eventModifiers.idleFlat;
        public double EventOfflineCapHoursMultiplier => _eventModifiers.OfflineMultiplier;
        public double EventOfflineCapHoursFlat => _eventModifiers.offlineFlatHours;

        public event Action<double> OnTimeChanged;
        public event Action<double> OnGoldChanged;
        public event Action OnClockClicked;
        public event Action<double> OnOvertimeChanged;
        public event Action<double> OnChronoBankChanged;
        public event Action<EconomyEventModifiers> OnEventModifiersChanged;

        private void Update()
        {
            double deltaSeconds = Time.deltaTime;

            if (_isPassiveProgressionEnabled)
            {
                AdvanceTime(deltaSeconds);
            }

            UpdateOvertime(deltaSeconds);
        }

        public void RegisterClockClick()
        {
            _timeSinceTap = 0.0;
            if (_overtimeMaxBonus > 0.0)
            {
                // Starting marker: the ramp advances over the next frames.
                if (_overtimeElapsed <= 0.0)
                {
                    _overtimeElapsed = double.Epsilon;
                }

                SetOvertimeMultiplier(1.0 + _overtimeMaxBonus * Math.Min(1.0, _overtimeElapsed / OvertimeRampSeconds));
            }

            double seconds = ClickPowerSeconds;
            _lastTapWasCritical = RollChance(CritChancePercent);
            if (_lastTapWasCritical)
            {
                seconds *= CritMultiplier;
            }

            double tapCashMultiplier = _overtimeMultiplier;
            if (RollChance(_luckyTapChancePercent))
            {
                tapCashMultiplier *= LuckyMultiplier;
            }

            _lastTapGoldValue = seconds * GoldMultiplier * tapCashMultiplier * _goldPerSecond;
            AdvanceTime(seconds, tapCashMultiplier);
            OnClockClicked?.Invoke();
        }

        public void AdvanceTime(double seconds)
        {
            AdvanceTime(seconds, 1.0);
        }

        public void SetPassiveProgressionEnabled(bool isEnabled)
        {
            _isPassiveProgressionEnabled = isEnabled;
        }

        /// <summary>
        /// Credits an already-priced reward (offline idle). Time and gold land together so the
        /// pending panel can never show one value and pay another.
        /// </summary>
        public void ApplyIdleReward(double seconds, double gold)
        {
            double safeSeconds = Math.Max(0.0, seconds);
            double safeGold = Math.Max(0.0, gold);
            if (safeSeconds <= 0.0 && safeGold <= 0.0)
            {
                return;
            }

            _totalSeconds += safeSeconds;
            _currentGold += safeGold;
            // The reward is already paid; only future whole-second crossings may award again.
            _rewardedWholeSeconds = (long)Math.Floor(_totalSeconds);
            OnTimeChanged?.Invoke(_totalSeconds);
            OnGoldChanged?.Invoke(_currentGold);
        }

        /// <summary>
        /// Replaces the active-event layer. Base rates stay untouched so removing the event
        /// restores the upgrade-only values exactly.
        /// </summary>
        public void SetEventModifiers(EconomyEventModifiers modifiers)
        {
            double previousCapacity = ChronoBankCapacitySeconds;
            _eventModifiers = modifiers;
            double capacity = ChronoBankCapacitySeconds;
            bool clamped = _chronoBankSeconds > capacity;
            if (clamped)
            {
                _chronoBankSeconds = capacity;
            }

            OnEventModifiersChanged?.Invoke(_eventModifiers);

            if (clamped || !Mathf.Approximately((float)previousCapacity, (float)capacity))
            {
                OnChronoBankChanged?.Invoke(_chronoBankSeconds);
            }
        }

        public void SetEconomyRates(
            double clickPowerSeconds,
            double goldMultiplier,
            double critChancePercent,
            double luckyTapChancePercent,
            double overtimeMaxBonus,
            double chronoBankCapacitySeconds)
        {
            _clickPowerSeconds = Math.Max(0.0, clickPowerSeconds);
            _goldMultiplier = Math.Max(0.0, goldMultiplier);
            _critChancePercent = Math.Clamp(critChancePercent, 0.0, 100.0);
            _luckyTapChancePercent = Math.Clamp(luckyTapChancePercent, 0.0, 100.0);
            _overtimeMaxBonus = Math.Max(0.0, overtimeMaxBonus);

            double capacity = Math.Max(0.0, chronoBankCapacitySeconds);
            bool capacityChanged = !capacity.Equals(_chronoBankCapacitySeconds);
            _chronoBankCapacitySeconds = capacity;

            double effectiveCapacity = ChronoBankCapacitySeconds;
            bool clamped = _chronoBankSeconds > effectiveCapacity;
            if (clamped)
            {
                _chronoBankSeconds = effectiveCapacity;
            }

            if (capacityChanged || clamped)
            {
                OnChronoBankChanged?.Invoke(_chronoBankSeconds);
            }
        }

        /// <summary>
        /// Chrono bank fills at the idle rate so the claim is worth the same as idle time.
        /// </summary>
        public void TickChronoBank(double deltaSeconds, double fillRatePerSecond)
        {
            double capacity = ChronoBankCapacitySeconds;
            if (capacity <= 0.0 || fillRatePerSecond <= 0.0 || deltaSeconds <= 0.0)
            {
                return;
            }

            double before = _chronoBankSeconds;
            _chronoBankSeconds = Math.Min(
                capacity,
                _chronoBankSeconds + fillRatePerSecond * deltaSeconds);

            if (_chronoBankSeconds - before > 0.0001)
            {
                OnChronoBankChanged?.Invoke(_chronoBankSeconds);
            }
        }

        public double ClaimChronoBank()
        {
            double amount = _chronoBankSeconds;
            if (amount < MinChronoClaimSeconds)
            {
                return 0.0;
            }

            _chronoBankSeconds = 0.0;
            AdvanceTime(amount);
            OnChronoBankChanged?.Invoke(_chronoBankSeconds);
            return amount;
        }

        public bool TrySpendGold(double amount)
        {
            if (amount < 0.0 || _currentGold < amount)
            {
                return false;
            }

            _currentGold -= amount;
            OnGoldChanged?.Invoke(_currentGold);
            return true;
        }

        /// <summary>
        /// Credits a lump sum without touching time. Used by dialogue and other authored rewards.
        /// </summary>
        public void AddGold(double amount)
        {
            if (amount <= 0.0)
            {
                return;
            }

            _currentGold += amount;
            OnGoldChanged?.Invoke(_currentGold);
        }

        public void RestoreState(double totalSeconds, double currentGold)
        {
            _totalSeconds = Math.Max(0.0, totalSeconds);
            _currentGold = Math.Max(0.0, currentGold);
            // Loaded time is already paid out; only future crossings may award gold.
            _rewardedWholeSeconds = (long)Math.Floor(_totalSeconds);
            OnTimeChanged?.Invoke(_totalSeconds);
            OnGoldChanged?.Invoke(_currentGold);
        }

        private void UpdateOvertime(double deltaSeconds)
        {
            if (_overtimeMaxBonus <= 0.0 || _overtimeElapsed <= 0.0)
            {
                return;
            }

            _timeSinceTap += deltaSeconds;

            // A pause longer than the reset window drops the streak back to 1x.
            if (_timeSinceTap > OvertimeResetSeconds)
            {
                _overtimeElapsed = 0.0;
                SetOvertimeMultiplier(1.0);
                return;
            }

            _overtimeElapsed = Math.Min(OvertimeRampSeconds, _overtimeElapsed + deltaSeconds);
            SetOvertimeMultiplier(1.0 + _overtimeMaxBonus * (_overtimeElapsed / OvertimeRampSeconds));
        }

        private void SetOvertimeMultiplier(double value)
        {
            if (Math.Abs(value - _overtimeMultiplier) < 0.001)
            {
                return;
            }

            _overtimeMultiplier = value;
            OnOvertimeChanged?.Invoke(_overtimeMultiplier);
        }

        private void AdvanceTime(double seconds, double tapCashMultiplier)
        {
            if (seconds <= 0.0)
            {
                return;
            }

            _totalSeconds += seconds;
            RewardCrossedSeconds(tapCashMultiplier);
            OnTimeChanged?.Invoke(_totalSeconds);
        }

        private void RewardCrossedSeconds(double tapCashMultiplier)
        {
            // Whole seconds are the payout boundary; the fractional remainder carries to the next call.
            long wholeSeconds = (long)Math.Floor(_totalSeconds);
            if (wholeSeconds <= _rewardedWholeSeconds)
            {
                return;
            }

            long newlyRewardedSeconds = wholeSeconds - _rewardedWholeSeconds;
            _rewardedWholeSeconds = wholeSeconds;
            _currentGold += newlyRewardedSeconds * _goldPerSecond * GoldMultiplier * tapCashMultiplier;
            OnGoldChanged?.Invoke(_currentGold);
        }

        private static bool RollChance(double chancePercent)
        {
            if (chancePercent <= 0.0)
            {
                return false;
            }

            if (chancePercent >= 100.0)
            {
                return true;
            }

            return UnityEngine.Random.value * 100.0 < chancePercent;
        }
    }
}
