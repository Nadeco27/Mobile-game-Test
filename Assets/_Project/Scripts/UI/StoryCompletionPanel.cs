using DG.Tweening;
using EasyTextEffects;
using StudioClock.Core;
using StudioClock.Upgrades;
using UnityEngine;
using UnityEngine.UI;

namespace StudioClock.UI
{
    /// <summary>
    /// Modal end-of-story panel. It appears after the debt outro, freezes progression while it is
    /// open, and dismisses into endless mode once the player presses Continue.
    /// </summary>
    public sealed class StoryCompletionPanel : MonoBehaviour
    {
        [Header("Data")]
        [SerializeField] private SaveSystem _saveSystem;
        [SerializeField] private ClockEconomyManager _economyManager;
        [SerializeField] private UpgradeManager _upgradeManager;

        [Header("Root")]
        [SerializeField] private CanvasGroup _canvasGroup;
        [SerializeField] private RectTransform _panelRect;
        [SerializeField] private TextEffect _titleEffect;
        [SerializeField] private Button _closeButton;

        [Header("Motion")]
        [SerializeField] private float _fadeDuration = 0.24f;
        [SerializeField] private float _openScale = 0.92f;

        private Tween _fadeTween;
        private Tween _scaleTween;
        private bool _isOpen;
        private bool _loadSettled;
        private bool _wasPassiveProgressionEnabled = true;
        private bool _wasProgressionPaused;

        public bool IsOpen => _isOpen;

        private void Awake()
        {
            SetVisible(false);

            if (_closeButton != null)
            {
                _closeButton.onClick.AddListener(Close);
            }
        }

        private void OnEnable()
        {
            if (_saveSystem != null)
            {
                _saveSystem.OnLoadCompleted += HandleLoadCompleted;
                _saveSystem.OnPendingIdleRewardChanged += HandlePendingIdleRewardChanged;
            }
        }

        private void Start()
        {
            TryShowFromSave();
        }

        private void OnDisable()
        {
            if (_saveSystem != null)
            {
                _saveSystem.OnLoadCompleted -= HandleLoadCompleted;
                _saveSystem.OnPendingIdleRewardChanged -= HandlePendingIdleRewardChanged;
            }
        }

        private void OnDestroy()
        {
            _fadeTween?.Kill();
            _scaleTween?.Kill();
        }

        private void HandleLoadCompleted()
        {
            // Offline idle is priced after the pending event, so only the settled load may show.
            _loadSettled = true;
            TryShowFromSave();
        }

        private void HandlePendingIdleRewardChanged()
        {
            // The idle panel owns the screen until its reward is claimed.
            if (_loadSettled)
            {
                TryShowFromSave();
            }
        }

        /// <summary>
        /// Shows only for a paid debt whose completion panel has not been dismissed yet. A pending
        /// idle reward keeps priority so the two launch modals never stack.
        /// </summary>
        public void TryShowFromSave()
        {
            if (_isOpen || _saveSystem == null)
            {
                return;
            }

            if (!_saveSystem.StoryDebtPaid ||
                _saveSystem.StoryCompleted ||
                _saveSystem.HasPendingIdleReward)
            {
                return;
            }

            Show();
        }

        public void Show()
        {
            if (_isOpen || _saveSystem == null || !_saveSystem.StoryDebtPaid ||
                _saveSystem.StoryCompleted)
            {
                return;
            }

            if (_saveSystem.HasPendingIdleReward)
            {
                return;
            }

            _isOpen = true;
            CapturePauseState();
            SetProgressionPaused(true);
            SetVisible(true);

            if (_titleEffect != null)
            {
                // Restart wave and rainbow after the panel has been hidden.
                _titleEffect.Refresh();
            }

            if (_canvasGroup != null)
            {
                _fadeTween?.Kill();
                _canvasGroup.alpha = 0f;
                _fadeTween = _canvasGroup.DOFade(1f, _fadeDuration).SetUpdate(true);
            }

            if (_panelRect != null)
            {
                _scaleTween?.Kill();
                _panelRect.localScale = Vector3.one * _openScale;
                _scaleTween = _panelRect
                    .DOScale(Vector3.one, _fadeDuration)
                    .SetEase(Ease.OutBack)
                    .SetUpdate(true);
            }
        }

        public void Close()
        {
            if (!_isOpen)
            {
                return;
            }

            _isOpen = false;
            _saveSystem?.MarkStoryCompleted();
            RestorePauseState();

            if (_canvasGroup == null)
            {
                SetVisible(false);
                return;
            }

            _canvasGroup.interactable = false;
            _canvasGroup.blocksRaycasts = false;
            _fadeTween?.Kill();
            _fadeTween = _canvasGroup
                .DOFade(0f, _fadeDuration)
                .SetUpdate(true)
                .OnComplete(() =>
                {
                    if (!_isOpen)
                    {
                        SetVisible(false);
                    }
                });
        }

        private void CapturePauseState()
        {
            _wasPassiveProgressionEnabled =
                _economyManager == null || _economyManager.IsPassiveProgressionEnabled;
            _wasProgressionPaused = _upgradeManager != null && _upgradeManager.IsProgressionPaused;
        }

        private void RestorePauseState()
        {
            _economyManager?.SetPassiveProgressionEnabled(_wasPassiveProgressionEnabled);

            if (_upgradeManager != null)
            {
                _upgradeManager.SetProgressionPaused(_wasProgressionPaused);
            }
        }

        private void SetProgressionPaused(bool isPaused)
        {
            _economyManager?.SetPassiveProgressionEnabled(!isPaused);
            _upgradeManager?.SetProgressionPaused(isPaused);
        }

        private void SetVisible(bool visible)
        {
            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = visible ? 1f : 0f;
                _canvasGroup.interactable = visible;
                _canvasGroup.blocksRaycasts = visible;
            }

            if (_titleEffect != null)
            {
                // The animated title does not need to rebuild its mesh while hidden.
                _titleEffect.enabled = visible;
            }
        }
    }
}
