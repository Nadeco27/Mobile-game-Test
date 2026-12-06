using System;
using System.Globalization;
using DG.Tweening;
using StudioClock.Core;
using TMPro;
using UnityEngine;

namespace StudioClock.UI
{
    /// <summary>
    /// Formats clock time and gold for the HUD. Rebuilds text only when displayed values change.
    /// </summary>
    public sealed class ClockHudView : MonoBehaviour
    {
        private static readonly double[] GoldThresholds = { 1e12, 1e9, 1e6, 1e3 };
        private static readonly string[] GoldSuffixes = { "T", "B", "M", "K" };

        [SerializeField] private ClockEconomyManager _economyManager;
        [SerializeField] private TMP_Text _timeText;
        [SerializeField] private TMP_Text _goldText;
        [SerializeField] private RectTransform _feedbackAnchor;
        [SerializeField] private TMP_Text _floatingTextPrefab;

        [Header("Feedback")]
        [SerializeField] private int _maxFloatingInstances = 12;
        [SerializeField] private float _floatingRiseDistance = 160f;
        [SerializeField] private float _floatingDuration = 0.7f;

        private long _displayedWholeSeconds = -1;
        private double _displayedGold = -1.0;
        private int _activeFloatingInstances;

        private void OnEnable()
        {
            if (_economyManager == null)
            {
                Debug.LogError("[ClockHudView] Economy manager reference is missing.", this);
                return;
            }

            _economyManager.OnTimeChanged += HandleTimeChanged;
            _economyManager.OnGoldChanged += HandleGoldChanged;
            _economyManager.OnClockClicked += HandleClockClicked;

            HandleTimeChanged(_economyManager.TotalSeconds);
            HandleGoldChanged(_economyManager.CurrentGold);
        }

        private void OnDisable()
        {
            if (_economyManager == null)
            {
                return;
            }

            _economyManager.OnTimeChanged -= HandleTimeChanged;
            _economyManager.OnGoldChanged -= HandleGoldChanged;
            _economyManager.OnClockClicked -= HandleClockClicked;
        }

        public void Initialize(
            ClockEconomyManager economyManager,
            TMP_Text timeText,
            TMP_Text goldText,
            RectTransform feedbackAnchor,
            TMP_Text floatingTextPrefab)
        {
            _economyManager = economyManager;
            _timeText = timeText;
            _goldText = goldText;
            _feedbackAnchor = feedbackAnchor;
            _floatingTextPrefab = floatingTextPrefab;
        }

        private void HandleTimeChanged(double totalSeconds)
        {
            if (_timeText == null)
            {
                return;
            }

            long wholeSeconds = (long)Math.Floor(Math.Max(0.0, totalSeconds));
            if (wholeSeconds == _displayedWholeSeconds)
            {
                return;
            }

            _displayedWholeSeconds = wholeSeconds;
            _timeText.text = FormatTime(wholeSeconds);
        }

        private void HandleGoldChanged(double gold)
        {
            if (_goldText == null || Math.Abs(gold - _displayedGold) < 0.0001)
            {
                return;
            }

            _displayedGold = gold;
            _goldText.text = FormatGold(gold);
        }

        private void HandleClockClicked()
        {
            PunchTimeText();
            SpawnFloatingFeedback();
        }

        private void PunchTimeText()
        {
            if (_timeText == null)
            {
                return;
            }

            Transform target = _timeText.transform;
            target.DOKill();
            target.DOPunchScale(new Vector3(0.12f, 0.12f, 0f), 0.2f, 6, 0.4f);
        }

        private void SpawnFloatingFeedback()
        {
            if (_floatingTextPrefab == null || _feedbackAnchor == null ||
                _activeFloatingInstances >= _maxFloatingInstances)
            {
                return;
            }

            TMP_Text instance = Instantiate(_floatingTextPrefab, _feedbackAnchor);
            RectTransform instanceRect = (RectTransform)instance.transform;
            instance.text = $"+{_economyManager.ClickPowerSeconds.ToString("0.#", CultureInfo.InvariantCulture)}s";
            instanceRect.anchoredPosition = new Vector2(UnityEngine.Random.Range(-60f, 60f), 0f);
            instance.alpha = 1f;

            _activeFloatingInstances++;

            CanvasGroup canvasGroup = instance.GetComponent<CanvasGroup>();
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
                canvasGroup.DOFade(0f, _floatingDuration).SetEase(Ease.InQuad);
            }

            instanceRect
                .DOAnchorPosY(instanceRect.anchoredPosition.y + _floatingRiseDistance, _floatingDuration)
                .SetEase(Ease.OutCubic)
                .OnComplete(() =>
                {
                    _activeFloatingInstances--;
                    if (instance != null)
                    {
                        Destroy(instance.gameObject);
                    }
                });
        }

        private static string FormatTime(long totalSeconds)
        {
            long days = totalSeconds / 86400;
            long hours = totalSeconds % 86400 / 3600;
            long minutes = totalSeconds % 3600 / 60;
            long seconds = totalSeconds % 60;

            return days > 0
                ? $"{days}d {hours:00}:{minutes:00}:{seconds:00}"
                : $"{hours:00}:{minutes:00}:{seconds:00}";
        }

        private static string FormatGold(double gold)
        {
            if (gold < 1000.0)
            {
                return ((long)Math.Floor(Math.Max(0.0, gold))).ToString(CultureInfo.InvariantCulture);
            }

            for (int index = 0; index < GoldThresholds.Length; index++)
            {
                if (gold >= GoldThresholds[index])
                {
                    double scaled = gold / GoldThresholds[index];
                    return scaled.ToString("0.#", CultureInfo.InvariantCulture) + GoldSuffixes[index];
                }
            }

            return ((long)Math.Floor(gold)).ToString(CultureInfo.InvariantCulture);
        }
    }
}
