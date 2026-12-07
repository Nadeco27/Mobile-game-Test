using System;
using UnityEngine;

namespace StudioClock.Data
{
    /// <summary>
    /// One clock appearance step. Index 0 is the untouched look; every owned step adds its stats once.
    /// </summary>
    [Serializable]
    public sealed class ClockSkinTier
    {
        [SerializeField] private string _displayName = "Base";
        [SerializeField] private string _summary;
        [SerializeField] private Color _faceColor = Color.white;
        [SerializeField] private Color _frameColor = Color.white;
        [SerializeField] private Color _tickColor = Color.white;
        [SerializeField] private Color _handColor = Color.white;
        [SerializeField] private Color _secondHandColor = Color.white;
        [SerializeField] private Sprite _decorationSprite;
        [SerializeField] private Color _decorationColor = Color.white;

        [Header("Tier stats (added once when owned)")]
        [SerializeField] private double _goldMultiplierBonus;
        [SerializeField] private double _clickPowerBonus;
        [SerializeField] private double _autoSecondsBonus;

        public string DisplayName => _displayName;
        public string Summary => _summary;
        public Color FaceColor => _faceColor;
        public Color FrameColor => _frameColor;
        public Color TickColor => _tickColor;
        public Color HandColor => _handColor;
        public Color SecondHandColor => _secondHandColor;
        public Sprite DecorationSprite => _decorationSprite;
        public Color DecorationColor => _decorationColor;
        public double GoldMultiplierBonus => _goldMultiplierBonus;
        public double ClickPowerBonus => _clickPowerBonus;
        public double AutoSecondsBonus => _autoSecondsBonus;
    }

    /// <summary>
    /// Cosmetic clock upgrade: each level repaints the clock and stacks a stat bundle.
    /// Stats are aggregated by the base manager, so no extra runtime wiring is needed.
    /// </summary>
    [CreateAssetMenu(fileName = "SO_Upgrade_ClockSkin", menuName = "StudioClock/Clock Skin Upgrade")]
    public sealed class ClockSkinDefinitionSO : UpgradeDefinitionSO
    {
        [SerializeField] private ClockSkinTier[] _tiers = Array.Empty<ClockSkinTier>();

        public int TierCount => _tiers?.Length ?? 0;

        public ClockSkinTier GetTier(int level)
        {
            if (_tiers == null || _tiers.Length == 0)
            {
                return null;
            }

            int clampedLevel = Math.Clamp(level, 0, _tiers.Length - 1);
            return _tiers[clampedLevel];
        }

        public override void ApplyEffect(UpgradeModifiers modifiers, int level)
        {
            if (modifiers == null || _tiers == null)
            {
                return;
            }

            // Tier 0 is the untinted default, so owned bonuses start at index 1.
            int ownedTiers = Math.Min(level, _tiers.Length - 1);
            for (int ownedLevel = 1; ownedLevel <= ownedTiers; ownedLevel++)
            {
                ClockSkinTier tier = _tiers[ownedLevel];
                if (tier == null)
                {
                    continue;
                }

                modifiers.GoldMultiplierBonus += tier.GoldMultiplierBonus;
                modifiers.ClickPowerBonus += tier.ClickPowerBonus;
                modifiers.AutoSecondsPerSecond += tier.AutoSecondsBonus;
            }
        }
    }
}
