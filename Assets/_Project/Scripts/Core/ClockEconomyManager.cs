using System;
using UnityEngine;

namespace StudioClock.Core
{
    /// <summary>
    /// Owns clock time and gold. Pure state + events so HUD and visuals never read gameplay state directly.
    /// </summary>
    public sealed class ClockEconomyManager : MonoBehaviour
    {
        [Header("Economy")]
        [SerializeField] private double _goldPerSecond = 1.0;
        [SerializeField] private double _goldMultiplier = 1.0;
        [SerializeField] private double _clickPowerSeconds = 1.0;

        [Header("Progression")]
        [SerializeField] private bool _isPassiveProgressionEnabled = true;

        private double _totalSeconds;
        private double _currentGold;
        private long _rewardedWholeSeconds;

        public double TotalSeconds => _totalSeconds;
        public double CurrentGold => _currentGold;
        public double ClickPowerSeconds => _clickPowerSeconds;
        public double GoldMultiplier => _goldMultiplier;
        public double GoldPerSecond => _goldPerSecond;
        public bool IsPassiveProgressionEnabled => _isPassiveProgressionEnabled;

        public event Action<double> OnTimeChanged;
        public event Action<double> OnGoldChanged;
        public event Action OnClockClicked;

        private void Update()
        {
            if (_isPassiveProgressionEnabled)
            {
                AdvanceTime(Time.deltaTime);
            }
        }

        public void RegisterClockClick()
        {
            AdvanceTime(_clickPowerSeconds);
            OnClockClicked?.Invoke();
        }

        public void AdvanceTime(double seconds)
        {
            if (seconds <= 0.0)
            {
                return;
            }

            _totalSeconds += seconds;
            RewardCrossedSeconds();
            OnTimeChanged?.Invoke(_totalSeconds);
        }

        public void SetPassiveProgressionEnabled(bool isEnabled)
        {
            _isPassiveProgressionEnabled = isEnabled;
        }

        private void RewardCrossedSeconds()
        {
            // Whole seconds are the payout boundary; the fractional remainder carries to the next call.
            long wholeSeconds = (long)Math.Floor(_totalSeconds);
            if (wholeSeconds <= _rewardedWholeSeconds)
            {
                return;
            }

            long newlyRewardedSeconds = wholeSeconds - _rewardedWholeSeconds;
            _rewardedWholeSeconds = wholeSeconds;
            _currentGold += newlyRewardedSeconds * _goldPerSecond * _goldMultiplier;
            OnGoldChanged?.Invoke(_currentGold);
        }
    }
}
