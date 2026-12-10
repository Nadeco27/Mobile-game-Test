using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace StudioClock.UI
{
    /// <summary>
    /// Red notification dot for a button. Pulses with a squash-jump every few seconds while
    /// visible and is cleared by the owner when the button is pressed.
    /// </summary>
    public sealed class NotificationBadge : MonoBehaviour
    {
        [SerializeField] private Image _icon;
        [SerializeField] private float _jumpIntervalSeconds = 7f;
        [SerializeField] private float _jumpHeight = 12f;

        private Vector2 _basePosition;
        private Vector3 _baseScale = Vector3.one;
        private float _elapsed;
        private bool _isVisible;
        private bool _hasExplicitVisibility;
        private bool _hasBase;
        private Sequence _sequence;

        public bool IsVisible => _isVisible;

        private void Awake()
        {
            CaptureBase();

            // Owners may set visibility before this Awake runs; only default to hidden otherwise.
            if (!_hasExplicitVisibility)
            {
                ApplyVisual(false, false);
            }
        }

        private void OnDisable()
        {
            _sequence?.Kill();
            _sequence = null;

            if (_hasBase)
            {
                RestoreBase();
            }
        }

        private void Update()
        {
            if (!_isVisible || _icon == null)
            {
                return;
            }

            _elapsed += Time.deltaTime;
            if (_elapsed < _jumpIntervalSeconds)
            {
                return;
            }

            _elapsed -= _jumpIntervalSeconds;
            PlayJump();
        }

        public void SetVisible(bool visible)
        {
            _hasExplicitVisibility = true;
            if (_isVisible == visible)
            {
                return;
            }

            _isVisible = visible;
            if (visible)
            {
                _elapsed = 0f;
            }

            ApplyVisual(visible, true);
        }

        private void ApplyVisual(bool visible, bool resetVisual)
        {
            if (_icon == null)
            {
                return;
            }

            if (resetVisual)
            {
                _sequence?.Kill();
                _sequence = null;

                if (_hasBase)
                {
                    RestoreBase();
                }
            }

            _icon.enabled = visible;
        }

        private void CaptureBase()
        {
            if (_icon == null || _hasBase)
            {
                return;
            }

            RectTransform rect = _icon.rectTransform;
            _basePosition = rect.anchoredPosition;
            _baseScale = rect.localScale;
            _hasBase = true;
        }

        private void RestoreBase()
        {
            RectTransform rect = _icon.rectTransform;
            rect.anchoredPosition = _basePosition;
            rect.localScale = _baseScale;
        }

        private void PlayJump()
        {
            if (_icon == null)
            {
                return;
            }

            CaptureBase();
            _sequence?.Kill();

            RectTransform rect = _icon.rectTransform;
            rect.anchoredPosition = _basePosition;
            rect.localScale = _baseScale;

            // Anticipation squash, airborne stretch, landing squash, then settle.
            _sequence = DOTween.Sequence();
            _sequence.Append(
                rect.DOScale(new Vector3(_baseScale.x * 1.22f, _baseScale.y * 0.78f, 1f), 0.08f)
                    .SetEase(Ease.OutQuad));
            _sequence.Append(
                rect.DOAnchorPosY(_basePosition.y + _jumpHeight, 0.18f)
                    .SetEase(Ease.OutQuad));
            _sequence.Join(
                rect.DOScale(new Vector3(_baseScale.x * 0.88f, _baseScale.y * 1.16f, 1f), 0.18f)
                    .SetEase(Ease.OutQuad));
            _sequence.Append(
                rect.DOAnchorPosY(_basePosition.y, 0.16f)
                    .SetEase(Ease.InQuad));
            _sequence.Join(
                rect.DOScale(new Vector3(_baseScale.x * 1.12f, _baseScale.y * 0.86f, 1f), 0.16f)
                    .SetEase(Ease.InQuad));
            _sequence.Append(
                rect.DOScale(_baseScale, 0.1f)
                    .SetEase(Ease.OutBack));
        }
    }
}
