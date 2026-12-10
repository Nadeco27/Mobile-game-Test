using System;
using UnityEngine;

namespace StudioClock.Data
{
    /// <summary>
    /// Data-only upgrade template. Subclass and override <see cref="ApplyEffect"/> for custom behaviours.
    /// </summary>
    [CreateAssetMenu(fileName = "SO_Upgrade_New", menuName = "StudioClock/Upgrade Definition")]
    public class UpgradeDefinitionSO : ScriptableObject
    {
        [SerializeField] private string _upgradeId = "upgrade_id";
        [SerializeField] private string _displayName = "Upgrade";
        [SerializeField, TextArea(2, 4)] private string _description;
        [SerializeField] private Sprite _icon;
        [SerializeField] private UpgradeType _upgradeType = UpgradeType.Custom;

        [Header("Pricing")]
        [SerializeField] private double _baseCost = 10.0;
        [SerializeField] private double _costGrowthExponent = 1.15;

        [Header("Effect")]
        [SerializeField] private double _baseEffectValue;
        [SerializeField] private double _effectGrowthPerLevel = 1.0;
        [SerializeField] private int _maxLevel;

        public string UpgradeId => _upgradeId;
        public string DisplayName => _displayName;
        public string Description => _description;
        public Sprite Icon => _icon;
        public UpgradeType UpgradeType => _upgradeType;
        public double BaseCost => _baseCost;
        public double BaseEffectValue => _baseEffectValue;
        public double EffectGrowthPerLevel => _effectGrowthPerLevel;
        public int MaxLevel => _maxLevel;

        public double GetCostAtLevel(int level)
        {
            int clampedLevel = Math.Max(0, level);
            return Math.Round(_baseCost * Math.Pow(_costGrowthExponent, clampedLevel));
        }

        public double GetEffectAtLevel(int level)
        {
            int clampedLevel = Math.Max(0, level);
            return _baseEffectValue + _effectGrowthPerLevel * clampedLevel;
        }

        public bool IsMaxLevel(int level)
        {
            return _maxLevel > 0 && level >= _maxLevel;
        }

        public virtual void ApplyEffect(UpgradeModifiers modifiers, int level)
        {
            if (modifiers == null)
            {
                return;
            }

            // Total bonus is the sum of every owned level's increment, so level 0 adds nothing.
            double totalEffect = 0.0;
            for (int ownedLevel = 0; ownedLevel < level; ownedLevel++)
            {
                totalEffect += GetEffectAtLevel(ownedLevel);
            }

            switch (_upgradeType)
            {
                case UpgradeType.ClickPower:
                    modifiers.ClickPowerBonus += totalEffect;
                    break;
                case UpgradeType.AutoSecondIdle:
                    modifiers.AutoSecondsPerSecond += totalEffect;
                    break;
                case UpgradeType.GoldMultiplier:
                    modifiers.GoldMultiplierBonus += totalEffect;
                    break;
                case UpgradeType.ClickCritChance:
                    modifiers.CritChanceBonus += totalEffect;
                    break;
                case UpgradeType.LuckyTapChance:
                    modifiers.LuckyTapChanceBonus += totalEffect;
                    break;
                case UpgradeType.OvertimeBonus:
                    modifiers.OvertimeBonus += totalEffect;
                    break;
                case UpgradeType.ChronoBankSeconds:
                    modifiers.ChronoBankSeconds += totalEffect;
                    break;
                case UpgradeType.OfflineCapHours:
                    modifiers.OfflineCapHoursBonus += totalEffect;
                    break;
                case UpgradeType.EventChance:
                    modifiers.EventChanceBonus += totalEffect;
                    break;
                case UpgradeType.Custom:
                    break;
            }
        }
    }
}
