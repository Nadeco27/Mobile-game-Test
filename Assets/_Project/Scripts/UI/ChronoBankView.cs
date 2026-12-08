using DG.Tweening;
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

        private Vector3 _buttonBaseScale;
        private bool _hasButtonBaseScale;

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
            if (_economyManager == null || _economyManager.ClaimChronoBank() <= 0.0)
            {
                return;
            }

            if (_claimButton != null)
            {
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
        }
    }
}
