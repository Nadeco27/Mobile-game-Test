using DG.Tweening;
using StudioClock.Audio;
using StudioClock.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StudioClock.UI
{
    /// <summary>
    /// Claim control for the chrono bank. The button only appears once the bank upgrade is owned.
    /// </summary>
    public sealed class ChronoBankView : MonoBehaviour
    {
        [SerializeField] private ClockEconomyManager _economyManager;
        [SerializeField] private GameObject _buttonRoot;
        [SerializeField] private Button _claimButton;
        [SerializeField] private TMP_Text _amountText;
        [SerializeField] private NotificationBadge _notificationBadge;
        [SerializeField] private RectTransform _feedbackAnchor;
        [SerializeField] private TMP_Text _floatingTextPrefab;

        [Header("Claim feedback")]
        [SerializeField] private int _maxFloatingInstances = 6;
        [SerializeField] private float _floatingRiseDistance = 140f;
        [SerializeField] private float _floatingDuration = 0.8f;
        [SerializeField] private float _floatingScale = 0.75f;
        [SerializeField] private float _floatingJitter = 24f;

        private Vector3 _buttonBaseScale;
        private bool _hasButtonBaseScale;
        private int _activeFloatingInstances;

        private void OnEnable()
        {
            if (_economyManager == null)
            {
                Debug.LogError("[ChronoBankView] Economy manager reference is missing.", this);
                return;
            }

            _economyManager.OnChronoBankChanged += HandleBankChanged;
            if (_claimButton != null)
            {
                _claimButton.onClick.AddListener(HandleClaimClicked);
            }

            Refresh(_economyManager.ChronoBankSeconds);
        }

        private void OnDisable()
        {
            if (_economyManager != null)
            {
                _economyManager.OnChronoBankChanged -= HandleBankChanged;
            }

            if (_claimButton != null)
            {
                _claimButton.onClick.RemoveListener(HandleClaimClicked);
            }
        }

        private void HandleBankChanged(double seconds)
        {
            Refresh(seconds);
        }

        private void HandleClaimClicked()
        {
            if (_economyManager == null)
            {
                return;
            }

            double claimedSeconds = _economyManager.ClaimChronoBank();
            if (claimedSeconds <= 0.0)
            {
                return;
            }

            AudioManager.Play("pickup_bank_reward");

            if (_notificationBadge != null)
            {
                _notificationBadge.SetVisible(false);
            }

            SpawnCashFeedback(claimedSeconds);
            PunchButton();
        }

        private void SpawnCashFeedback(double claimedSeconds)
        {
            // AdvanceTime pays whole seconds at the idle rate; the popup mirrors that value.
            double cash = claimedSeconds * _economyManager.GoldPerSecond * _economyManager.GoldMultiplier;
            if (cash <= 0.0 || _floatingTextPrefab == null || _feedbackAnchor == null ||
                _activeFloatingInstances >= _maxFloatingInstances)
            {
                return;
            }

            _activeFloatingInstances++;
            FloatingCashPopup.Spawn(
                _floatingTextPrefab,
                _feedbackAnchor,
                cash,
                FloatingCashPopup.CashTextColor,
                _floatingScale,
                _floatingJitter,
                _floatingRiseDistance,
                _floatingDuration,
                () => _activeFloatingInstances--);
        }

        private void PunchButton()
        {
            if (_claimButton == null)
            {
                return;
            }

            Transform buttonTransform = _claimButton.transform;

            if (!_hasButtonBaseScale)
            {
                _buttonBaseScale = buttonTransform.localScale;
                _hasButtonBaseScale = true;
            }

            buttonTransform.DOKill();
            // Reset first: killing mid-punch would otherwise leave the button enlarged.
            buttonTransform.localScale = _buttonBaseScale;
            buttonTransform.DOPunchScale(new Vector3(0.08f, 0.08f, 0f), 0.2f, 6, 0.5f);
        }

        private void Refresh(double seconds)
        {
            bool hasBank = _economyManager != null && _economyManager.ChronoBankCapacitySeconds > 0.0;
            if (_buttonRoot != null && _buttonRoot.activeSelf != hasBank)
            {
                _buttonRoot.SetActive(hasBank);
            }

            if (!hasBank)
            {
                if (_notificationBadge != null)
                {
                    _notificationBadge.SetVisible(false);
                }

                return;
            }

            bool isReady = _economyManager.IsChronoBankReady;
            if (_claimButton != null)
            {
                _claimButton.interactable = isReady;
            }

            if (_amountText != null)
            {
                _amountText.text = $"{NumberFormatter.FormatCompact(seconds)}s";
            }

            if (_notificationBadge != null)
            {
                double capacity = _economyManager.ChronoBankCapacitySeconds;
                _notificationBadge.SetVisible(seconds >= capacity - 0.0001);
            }
        }
    }
}
