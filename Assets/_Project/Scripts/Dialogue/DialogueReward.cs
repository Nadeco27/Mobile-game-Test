using System;
using StudioClock.Data;
using UnityEngine;

namespace StudioClock.Dialogue
{
    /// <summary>What a completed dialogue can hand back to the player.</summary>
    public enum DialogueRewardType
    {
        Cash,
        UpgradeLevels,
        UnlockFeature
    }

    /// <summary>Gameplay features that a dialogue reward can unlock.</summary>
    public enum FeatureUnlock
    {
        EventsCalendar
    }

    /// <summary>
    /// One reward entry authored on a dialogue. Entries are independent, so a single
    /// conversation can pay cash, raise an upgrade and unlock a feature in one go.
    /// </summary>
    [Serializable]
    public sealed class DialogueReward
    {
        [SerializeField] private DialogueRewardType _type;
        [SerializeField] private double _cashAmount = 0.0;
        [SerializeField] private UpgradeDefinitionSO _upgrade;
        [SerializeField, Min(1)] private int _upgradeLevels = 1;
        [SerializeField] private FeatureUnlock _feature;
        [SerializeField] private Sprite _iconOverride;

        public DialogueRewardType Type => _type;
        public double CashAmount => Math.Max(0.0, _cashAmount);
        public UpgradeDefinitionSO Upgrade => _upgrade;
        public int UpgradeLevels => Math.Max(1, _upgradeLevels);
        public FeatureUnlock Feature => _feature;
        public Sprite IconOverride => _iconOverride;

        /// <summary>
        /// Typed fields are always present, so an untouched entry must not pop an empty panel.
        /// </summary>
        public bool IsConfigured
        {
            get
            {
                return _type switch
                {
                    DialogueRewardType.Cash => _cashAmount > 0.0,
                    DialogueRewardType.UpgradeLevels => _upgrade != null && _upgradeLevels > 0,
                    DialogueRewardType.UnlockFeature => true,
                    _ => false
                };
            }
        }
    }

    /// <summary>Stable save keys for feature unlocks, independent of enum ordering.</summary>
    public static class FeatureUnlockKeys
    {
        public const string EventsCalendar = "events_calendar";

        public static string ToKey(FeatureUnlock feature)
        {
            return feature switch
            {
                FeatureUnlock.EventsCalendar => EventsCalendar,
                _ => feature.ToString()
            };
        }

        public static string DisplayName(FeatureUnlock feature)
        {
            return feature switch
            {
                FeatureUnlock.EventsCalendar => "Office Calendar",
                _ => feature.ToString()
            };
        }
    }
}
