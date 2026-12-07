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

        public double TotalSeconds => _totalSeconds;
        public double CurrentGold => _currentGold;
        public double ClickPowerSeconds => _clickPowerSeconds;
        public double GoldMultiplier => _goldMultiplier;
        public double GoldPerSecond => _goldPerSecond;
        public bool IsPassiveProgressionEnabled => _isPassiveProgressionEnabled;

        public double ChronoBankSeconds => _chronoBankSeconds;
        public double ChronoBankCapacitySeconds => _chronoBankCapacitySeconds;
        public bool IsChronoBankReady => _chronoBankCapacitySeconds > 0.0 && _chronoBankSeconds >= MinChronoClaimSeconds;
        public double OvertimeMultiplier => _overtimeMultiplier;
        public double LastTapGoldValue => _lastTapGoldValue;

        public event Action<double> OnTimeChanged;
        public event Action<double> OnGoldChanged;
        public event Action OnClockClicked;
        public event Action<double> OnOvertimeChanged;
        public event Action<double> OnChronoBankChanged;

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

            double seconds = _clickPowerSeconds;
            if (RollChance(_critChancePercent))
            {
                seconds *= CritMultiplier;
            }

            double tapCashMultiplier = _overtimeMultiplier;
            if (RollChance(_luckyTapChancePercent))
            {
                tapCashMultiplier *= LuckyMultiplier;
            }

            _lastTapGoldValue = seconds * _goldMultiplier * tapCashMultiplier * _goldPerSecond;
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
            if (!capacity.Equals(_chronoBankCapacitySeconds))
            {
                _chronoBankCapacitySeconds = capacity;
                _chronoBankSeconds = Math.Min(_chronoBankSeconds, capacity);
                OnChronoBankChanged?.Invoke(_chronoBankSeconds);
            }
        }

        /// <summary>
        /// Chrono bank fills at the idle rate so the claim is worth the same as idle time.
        /// </summary>
        public void TickChronoBank(double deltaSeconds, double fillRatePerSecond)
        {
            if (_chronoBankCapacitySeconds <= 0.0 || fillRatePerSecond <= 0.0 || deltaSeconds <= 0.0)
            {
                return;
            }

            double before = _chronoBankSeconds;
            _chronoBankSeconds = Math.Min(
                _chronoBankCapacitySeconds,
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
            _currentGold += newlyRewardedSeconds * _goldPerSecond * _goldMultiplier * tapCashMultiplier;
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
