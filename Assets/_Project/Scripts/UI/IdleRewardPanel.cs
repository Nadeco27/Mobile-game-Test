using System;
using DG.Tweening;
using EasyTextEffects;
using StudioClock.Audio;
using StudioClock.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StudioClock.UI
{
    /// <summary>
    /// Modal panel shown after launch when offline idle progress is waiting. The reward is only
    /// credited when Claim is pressed; confetti bursts from behind the panel, then it fades out.
    /// </summary>
    public sealed class IdleRewardPanel : MonoBehaviour
    {
        [Header("Data")]
        [SerializeField] private SaveSystem _saveSystem;
        [SerializeField] private Sprite _cashIcon;
        [SerializeField] private Sprite _timeIcon;

        [Header("Panel")]
        [SerializeField] private CanvasGroup _canvasGroup;
        [SerializeField] private RectTransform _panelRect;
        [SerializeField] private TextEffect _titleEffect;
        [SerializeField] private TMP_Text _awayText;
        [SerializeField] private TMP_Text _cashText;
        [SerializeField] private TMP_Text _timeText;
        [SerializeField] private Button _claimButton;
        [SerializeField] private RectTransform _confettiRoot;

        [Header("Motion")]
        [SerializeField] private float _fadeDuration = 0.24f;
        [SerializeField] private float _openScale = 0.92f;
        [SerializeField] private int _confettiCount = 44;
        [SerializeField] private float _confettiSpread = 760f;
        [SerializeField] private float _confettiRise = 360f;
        [SerializeField] private float _confettiFall = 460f;
        [SerializeField] private float _confettiDuration = 1.1f;
        [SerializeField] private float _closeDelaySeconds = 0.85f;

        private Tween _fadeTween;
        private Sequence _panelSequence;
        private bool _isOpen;
        private bool _isClaiming;

        public bool IsOpen => _isOpen;

        private void Awake()
        {
            SetVisible(false);

            if (_claimButton != null)
            {
                _claimButton.onClick.AddListener(HandleClaimClicked);
            }
        }

        private void OnEnable()
        {
            if (_saveSystem != null)
            {
                _saveSystem.OnLoadCompleted += HandleLoadCompleted;
            }
        }

        private void Start()
        {
            if (_saveSystem != null && _saveSystem.HasPendingIdleReward)
            {
                Show();
            }
        }

        private void OnDisable()
        {
            if (_saveSystem != null)
            {
                _saveSystem.OnLoadCompleted -= HandleLoadCompleted;
            }
        }

        private void OnDestroy()
        {
            _fadeTween?.Kill();
            _panelSequence?.Kill();
        }

        private void HandleLoadCompleted()
        {
            if (_saveSystem != null && _saveSystem.HasPendingIdleReward)
            {
                Show();
            }
        }

        public void Show()
        {
            if (_isOpen || _saveSystem == null || !_saveSystem.HasPendingIdleReward)
            {
                return;
            }

            _isOpen = true;
            _isClaiming = false;
            Populate();

            if (_claimButton != null)
            {
                _claimButton.interactable = true;
            }

            SetVisible(true);

            if (_canvasGroup != null)
            {
                _fadeTween?.Kill();
                _canvasGroup.alpha = 0f;
                _fadeTween = _canvasGroup.DOFade(1f, _fadeDuration).SetUpdate(true);
            }

            if (_titleEffect != null)
            {
                // Restart the wave and rainbow after the panel has been hidden.
                _titleEffect.Refresh();
            }

            if (_panelRect != null)
            {
                _panelSequence?.Kill();
                _panelSequence = DOTween.Sequence().SetUpdate(true);
                _panelRect.localScale = Vector3.one * _openScale;
                _panelRect.localRotation = Quaternion.Euler(0f, 0f, -2f);
                _panelSequence
                    .Append(_panelRect.DOScale(Vector3.one, _fadeDuration).SetEase(Ease.OutBack))
                    .Join(_panelRect.DORotate(Vector3.zero, _fadeDuration).SetEase(Ease.OutCubic));
            }
        }

        public void Close()
        {
            if (!_isOpen)
            {
                return;
            }

            _isOpen = false;
            _isClaiming = false;
            _panelSequence?.Kill();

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
                .OnComplete(() => SetVisible(false));
        }

        private void Populate()
        {
            if (_saveSystem == null)
            {
                return;
            }

            if (_awayText != null)
            {
                _awayText.text =
                    $"You were away for {FormatAwayDuration(_saveSystem.PendingAwaySeconds)}";
            }

            if (_cashText != null)
            {
                _cashText.text = NumberFormatter.FormatCompact(_saveSystem.PendingIdleGold);
            }

            if (_timeText != null)
            {
                _timeText.text = FormatIdleTime(_saveSystem.PendingIdleSeconds);
            }
        }

        private void HandleClaimClicked()
        {
            if (_isClaiming || _saveSystem == null)
            {
                return;
            }

            _isClaiming = true;
            if (_claimButton != null)
            {
                _claimButton.interactable = false;
            }

            if (!_saveSystem.ClaimPendingIdleReward())
            {
                _isClaiming = false;
                Close();
                return;
            }

            SpawnConfetti();
            AudioManager.Play("reward_idle");

            _panelSequence?.Kill();
            _panelSequence = DOTween.Sequence().SetUpdate(true);
            if (_claimButton != null)
            {
                _panelSequence.Append(
                    _claimButton.transform.DOPunchScale(
                        new Vector3(0.12f, 0.12f, 0f),
                        0.24f,
                        6,
                        0.5f));
            }

            _panelSequence.AppendInterval(_closeDelaySeconds).OnComplete(Close);
        }

        private void SpawnConfetti()
        {
            if (_confettiRoot == null || _cashIcon == null || _timeIcon == null)
            {
                return;
            }

            Vector2 origin = GetPanelCenterInConfettiSpace();
            for (int index = 0; index < _confettiCount; index++)
            {
                bool isCash = index % 2 == 0;
                Sprite sprite = isCash ? _cashIcon : _timeIcon;
                Vector2 size = isCash ? new Vector2(104f, 46f) : new Vector2(48f, 48f);

                GameObject iconObject = new GameObject(
                    "Confetti",
                    typeof(RectTransform),
                    typeof(Image));
                iconObject.transform.SetParent(_confettiRoot, false);

                RectTransform rect = iconObject.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0.5f, 0.5f);
                rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = size;
                rect.anchoredPosition = origin;
                rect.localScale = Vector3.one * UnityEngine.Random.Range(0.75f, 1.15f);
                rect.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(-18f, 18f));

                Image image = iconObject.GetComponent<Image>();
                image.sprite = sprite;
                image.preserveAspect = true;
                image.raycastTarget = false;

                float angle = UnityEngine.Random.Range(15f, 165f);
                Vector3 direction = Quaternion.Euler(0f, 0f, angle) * Vector3.right;
                float distance = UnityEngine.Random.Range(
                    _confettiSpread * 0.55f,
                    _confettiSpread);
                Vector2 peak = origin + new Vector2(
                    direction.x * distance,
                    Mathf.Abs(direction.y) * _confettiRise +
                    UnityEngine.Random.Range(0f, _confettiRise * 0.3f));
                Vector2 landing = new Vector2(
                    peak.x + UnityEngine.Random.Range(-80f, 80f),
                    peak.y - _confettiFall);

                float duration = _confettiDuration * UnityEngine.Random.Range(0.85f, 1.2f);
                float spin = UnityEngine.Random.Range(-420f, 420f);

                Sequence burst = DOTween.Sequence().SetUpdate(true);
                burst.Append(rect.DOAnchorPos(peak, duration * 0.55f).SetEase(Ease.OutCubic));
                burst.Append(rect.DOAnchorPos(landing, duration * 0.45f).SetEase(Ease.InQuad));
                burst.Join(rect
                    .DORotate(new Vector3(0f, 0f, spin), duration, RotateMode.FastBeyond360)
                    .SetEase(Ease.Linear));
                burst.Insert(duration * 0.68f, image.DOFade(0f, duration * 0.32f).SetEase(Ease.InQuad));
                burst.OnComplete(() =>
                {
                    if (iconObject != null)
                    {
                        Destroy(iconObject);
                    }
                });
            }
        }

        private Vector2 GetPanelCenterInConfettiSpace()
        {
            if (_panelRect == null)
            {
                return Vector2.zero;
            }

            Vector3 worldCenter = _panelRect.TransformPoint(_panelRect.rect.center);
            Vector3 localCenter = _confettiRoot.InverseTransformPoint(worldCenter);
            return new Vector2(localCenter.x, localCenter.y);
        }

        private void SetVisible(bool visible)
        {
            if (_canvasGroup == null)
            {
                return;
            }

            _canvasGroup.alpha = visible ? 1f : 0f;
            _canvasGroup.interactable = visible;
            _canvasGroup.blocksRaycasts = visible;

            if (_titleEffect != null)
            {
                // The animated title does not need to rebuild its mesh while hidden.
                _titleEffect.enabled = visible;
            }
        }

        /// <summary>Short away duration such as "2h 15m" or "3d 4h".</summary>
        public static string FormatAwayDuration(double seconds)
        {
            long total = (long)Math.Floor(Math.Max(0.0, seconds));
            long days = total / 86400;
            long hours = total % 86400 / 3600;
            long minutes = total % 3600 / 60;

            if (days > 0)
            {
                return hours > 0 ? $"{days}d {hours}h" : $"{days}d";
            }

            if (hours > 0)
            {
                return minutes > 0 ? $"{hours}h {minutes}m" : $"{hours}h";
            }

            if (minutes > 0)
            {
                return $"{minutes}m";
            }

            return $"{total}s";
        }

        /// <summary>Clock-style idle time, matching the HUD readout.</summary>
        public static string FormatIdleTime(double seconds)
        {
            long total = (long)Math.Floor(Math.Max(0.0, seconds));
            long days = total / 86400;
            long hours = total % 86400 / 3600;
            long minutes = total % 3600 / 60;
            long remainingSeconds = total % 60;

            if (days > 0)
            {
                return $"{days}d {hours:00}:{minutes:00}";
            }

            if (hours > 0)
            {
                return $"{hours:00}:{minutes:00}:{remainingSeconds:00}";
            }

            return $"{minutes:00}:{remainingSeconds:00}";
        }
    }
}
