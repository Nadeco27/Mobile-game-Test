using System;
using DG.Tweening;
using StudioClock.Data;
using StudioClock.Upgrades;
using UnityEngine;
using UnityEngine.UI;

namespace StudioClock.UI
{
    /// <summary>
    /// Paints the clock to match the owned skin tier. Stats are applied by the definition, not here.
    /// </summary>
    public sealed class ClockSkinView : MonoBehaviour
    {
        [SerializeField] private UpgradeManager _upgradeManager;
        [SerializeField] private ClockSkinDefinitionSO _skinDefinition;
        [SerializeField] private Image _faceImage;
        [SerializeField] private Image _frameImage;
        [SerializeField] private Image[] _tickImages = Array.Empty<Image>();
        [SerializeField] private Image[] _handImages = Array.Empty<Image>();
        [SerializeField] private Image _secondHandImage;
        [SerializeField] private Image _decorationImage;
        [SerializeField] private float _transitionDuration = 0.35f;

        private int _appliedTier = -1;

        private void OnEnable()
        {
            if (_upgradeManager == null || _skinDefinition == null)
            {
                Debug.LogError("[ClockSkinView] Manager or skin definition reference is missing.", this);
                return;
            }

            _upgradeManager.OnUpgradesChanged += HandleUpgradesChanged;
            HandleUpgradesChanged();
        }

        private void OnDisable()
        {
            if (_upgradeManager != null)
            {
                _upgradeManager.OnUpgradesChanged -= HandleUpgradesChanged;
            }
        }

        private void HandleUpgradesChanged()
        {
            int level = _upgradeManager.GetLevel(_skinDefinition);
            if (level == _appliedTier)
            {
                return;
            }

            _appliedTier = level;
            ClockSkinTier tier = _skinDefinition.GetTier(level);
            if (tier == null)
            {
                return;
            }

            Tint(_faceImage, tier.FaceColor);
            Tint(_frameImage, tier.FrameColor);

            foreach (Image tick in _tickImages)
            {
                Tint(tick, tier.TickColor);
            }

            foreach (Image hand in _handImages)
            {
                Tint(hand, tier.HandColor);
            }

            Tint(_secondHandImage, tier.SecondHandColor);
            ApplyDecoration(tier);
        }

        private void ApplyDecoration(ClockSkinTier tier)
        {
            if (_decorationImage == null)
            {
                return;
            }

            Sprite sprite = tier.DecorationSprite;
            _decorationImage.sprite = sprite;
            _decorationImage.enabled = sprite != null;
            if (sprite != null)
            {
                Tint(_decorationImage, tier.DecorationColor);
            }
        }

        private void Tint(Image image, Color color)
        {
            if (image == null)
            {
                return;
            }

            image.DOKill();
            if (!Application.isPlaying || _transitionDuration <= 0f)
            {
                image.color = color;
                return;
            }

            image.DOColor(color, _transitionDuration).SetEase(Ease.OutQuad);
        }
    }
}
