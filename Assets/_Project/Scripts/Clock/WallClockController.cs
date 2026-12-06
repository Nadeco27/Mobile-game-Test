using System;
using StudioClock.Core;
using UnityEngine;

namespace StudioClock.Clock
{
    /// <summary>
    /// Drives the analog hands from elapsed time. Angles stay wrapped so long sessions never lose float precision.
    /// </summary>
    public sealed class WallClockController : MonoBehaviour
    {
        [SerializeField] private ClockEconomyManager _economyManager;
        [SerializeField] private RectTransform _secondHand;
        [SerializeField] private RectTransform _minuteHand;
        [SerializeField] private RectTransform _hourHand;

        [Header("Second hand")]
        [SerializeField] private bool _isSmoothSecondHand = true;

        private double _lastAppliedSeconds = -1.0;

        public bool IsSmoothSecondHand => _isSmoothSecondHand;

        private void OnEnable()
        {
            if (_economyManager == null)
            {
                Debug.LogError("[WallClockController] Economy manager reference is missing.", this);
                return;
            }

            _economyManager.OnTimeChanged += ApplyTime;
            ApplyTime(_economyManager.TotalSeconds);
        }

        private void OnDisable()
        {
            if (_economyManager != null)
            {
                _economyManager.OnTimeChanged -= ApplyTime;
            }
        }

        public void Initialize(
            ClockEconomyManager economyManager,
            RectTransform secondHand,
            RectTransform minuteHand,
            RectTransform hourHand)
        {
            _economyManager = economyManager;
            _secondHand = secondHand;
            _minuteHand = minuteHand;
            _hourHand = hourHand;
        }

        public void SetSmoothSecondHand(bool isSmooth)
        {
            _isSmoothSecondHand = isSmooth;
        }

        public void ApplyTime(double totalSeconds)
        {
            if (Math.Abs(totalSeconds - _lastAppliedSeconds) < 0.0001)
            {
                return;
            }

            _lastAppliedSeconds = totalSeconds;
            Rotate(_secondHand, CalculateSecondAngle(totalSeconds, _isSmoothSecondHand));
            Rotate(_minuteHand, CalculateMinuteAngle(totalSeconds));
            Rotate(_hourHand, CalculateHourAngle(totalSeconds));
        }

        private static float CalculateSecondAngle(double totalSeconds, bool isSmooth)
        {
            double seconds = totalSeconds % 60.0;
            if (!isSmooth)
            {
                seconds = Math.Floor(seconds);
            }

            return (float)(seconds * 6.0);
        }

        private static float CalculateMinuteAngle(double totalSeconds)
        {
            return (float)(totalSeconds / 60.0 % 60.0 * 6.0);
        }

        private static float CalculateHourAngle(double totalSeconds)
        {
            return (float)(totalSeconds / 3600.0 % 12.0 * 30.0);
        }

        private static void Rotate(RectTransform hand, float clockwiseAngle)
        {
            if (hand == null)
            {
                return;
            }

            // Negative Z mirrors clockwise motion on screen.
            hand.localEulerAngles = new Vector3(0f, 0f, -clockwiseAngle);
        }
    }
}
