using System;
using System.Collections.Generic;
using StudioClock.Core;
using StudioClock.Data;
using StudioClock.Dialogue;
using UnityEngine;

namespace StudioClock.Upgrades
{
    /// <summary>
    /// Owns upgrade levels, purchase validation and aggregated economy rates.
    /// </summary>
    public sealed class UpgradeManager : MonoBehaviour
    {
        [SerializeField] private ClockEconomyManager _economyManager;
        [SerializeField] private SaveSystem _saveSystem;
        [SerializeField] private List<UpgradeDefinitionSO> _definitions = new List<UpgradeDefinitionSO>();

        private readonly Dictionary<string, int> _levels = new Dictionary<string, int>();
        private readonly UpgradeModifiers _modifiers = new UpgradeModifiers();

        private bool _isProgressionPaused;

        public IReadOnlyList<UpgradeDefinitionSO> Definitions => _definitions;
        public double TotalClickPowerSeconds { get; private set; } = 1.0;
        public double AutoSecondsPerSecond { get; private set; }
        public double TotalGoldMultiplier { get; private set; } = 1.0;
        public double CritChancePercent { get; private set; }
        public double LuckyTapChancePercent { get; private set; }
        public double OvertimeMaxBonus { get; private set; }
        public double ChronoBankCapacitySeconds { get; private set; }
        public double OfflineCapHoursBonus { get; private set; }
        public double EventChanceBonus { get; private set; }

        public event Action OnUpgradesChanged;

        private void Awake()
        {
            if (_saveSystem == null)
            {
                _saveSystem = FindFirstObjectByType<SaveSystem>(FindObjectsInactive.Include);
            }

            Recalculate();
        }

        private void OnEnable()
        {
            if (_saveSystem != null)
            {
                _saveSystem.OnFeaturesChanged += HandleFeaturesChanged;
            }
        }

        private void OnDisable()
        {
            if (_saveSystem != null)
            {
                _saveSystem.OnFeaturesChanged -= HandleFeaturesChanged;
            }
        }

        private void Update()
        {
            TickAutoProgression(Time.deltaTime);
        }

        public void Initialize(ClockEconomyManager economyManager, List<UpgradeDefinitionSO> definitions)
        {
            _economyManager = economyManager;
            _definitions = definitions ?? new List<UpgradeDefinitionSO>();
            Recalculate();
        }

        public int GetLevel(UpgradeDefinitionSO definition)
        {
            if (definition == null)
            {
                return 0;
            }

            return _levels.TryGetValue(definition.UpgradeId, out int level) ? level : 0;
        }

        public double GetNextCost(UpgradeDefinitionSO definition)
        {
            return definition == null ? 0.0 : definition.GetCostAtLevel(GetLevel(definition));
        }

        public bool TryPurchase(UpgradeDefinitionSO definition)
        {
            if (definition == null || _economyManager == null || IsUpgradeLocked(definition))
            {
                return false;
            }

            int level = GetLevel(definition);
            if (definition.IsMaxLevel(level))
            {
                return false;
            }

            double cost = definition.GetCostAtLevel(level);
            if (!_economyManager.TrySpendGold(cost))
            {
                return false;
            }

            _levels[definition.UpgradeId] = level + 1;
            Recalculate();
            return true;
        }

        /// <summary>
        /// Feature gate: event-chance levels only make sense once the calendar is unlocked.
        /// </summary>
        public bool IsUpgradeLocked(UpgradeDefinitionSO definition)
        {
            if (definition == null)
            {
                return false;
            }

            return definition.UpgradeType == UpgradeType.EventChance &&
                   _saveSystem != null &&
                   !_saveSystem.IsFeatureUnlocked(FeatureUnlock.EventsCalendar);
        }

        /// <summary>
        /// Grants levels from an authored reward, clamped to the definition cap.
        /// Returns how many levels actually landed.
        /// </summary>
        public int AddLevels(UpgradeDefinitionSO definition, int levels)
        {
            if (definition == null || levels <= 0)
            {
                return 0;
            }

            int current = GetLevel(definition);
            int target = definition.MaxLevel > 0
                ? Math.Min(definition.MaxLevel, current + levels)
                : current + levels;

            int added = target - current;
            if (added <= 0)
            {
                return 0;
            }

            _levels[definition.UpgradeId] = target;
            Recalculate();
            return added;
        }

        /// <summary>
        /// Dialogue freezes idle progress without touching the passive flag, which tests toggle.
        /// </summary>
        public void SetProgressionPaused(bool isPaused)
        {
            _isProgressionPaused = isPaused;
        }

        public bool IsProgressionPaused => _isProgressionPaused;

        public void TickAutoProgression(double deltaSeconds)
        {
            if (_isProgressionPaused || _economyManager == null || deltaSeconds <= 0.0)
            {
                return;
            }

            double idleRate = (AutoSecondsPerSecond + _economyManager.EventIdleFlatSecondsPerSecond)
                * _economyManager.EventIdleRateMultiplier;
            if (idleRate <= 0.0)
            {
                return;
            }

            _economyManager.AdvanceTime(deltaSeconds * idleRate);
            _economyManager.TickChronoBank(deltaSeconds, idleRate);
        }

        public List<UpgradeLevelEntry> CaptureLevels()
        {
            List<UpgradeLevelEntry> entries = new List<UpgradeLevelEntry>(_definitions.Count);
            foreach (UpgradeDefinitionSO definition in _definitions)
            {
                if (definition == null)
                {
                    continue;
                }

                entries.Add(new UpgradeLevelEntry
                {
                    upgradeId = definition.UpgradeId,
                    level = GetLevel(definition)
                });
            }

            return entries;
        }

        public void RestoreLevels(List<UpgradeLevelEntry> entries)
        {
            _levels.Clear();
            if (entries != null)
            {
                foreach (UpgradeLevelEntry entry in entries)
                {
                    if (entry == null || string.IsNullOrEmpty(entry.upgradeId))
                    {
                        continue;
                    }

                    _levels[entry.upgradeId] = Math.Max(0, entry.level);
                }
            }

            Recalculate();
        }

        private void HandleFeaturesChanged()
        {
            // Cards re-read IsUpgradeLocked, so an unlock has to repaint them.
            OnUpgradesChanged?.Invoke();
        }

        private void Recalculate()
        {
            _modifiers.Reset();

            foreach (UpgradeDefinitionSO definition in _definitions)
            {
                if (definition != null)
                {
                    definition.ApplyEffect(_modifiers, GetLevel(definition));
                }
            }

            TotalClickPowerSeconds = 1.0 + _modifiers.ClickPowerBonus;
            AutoSecondsPerSecond = _modifiers.AutoSecondsPerSecond;
            TotalGoldMultiplier = 1.0 + _modifiers.GoldMultiplierBonus;
            CritChancePercent = Math.Clamp(_modifiers.CritChanceBonus, 0.0, 100.0);
            LuckyTapChancePercent = Math.Clamp(_modifiers.LuckyTapChanceBonus, 0.0, 100.0);
            OvertimeMaxBonus = Math.Max(0.0, _modifiers.OvertimeBonus);
            ChronoBankCapacitySeconds = Math.Max(0.0, _modifiers.ChronoBankSeconds);
            OfflineCapHoursBonus = Math.Max(0.0, _modifiers.OfflineCapHoursBonus);
            EventChanceBonus = Math.Max(0.0, _modifiers.EventChanceBonus);

            if (_economyManager != null)
            {
                _economyManager.SetEconomyRates(
                    TotalClickPowerSeconds,
                    TotalGoldMultiplier,
                    CritChancePercent,
                    LuckyTapChancePercent,
                    OvertimeMaxBonus,
                    ChronoBankCapacitySeconds);
            }

            OnUpgradesChanged?.Invoke();
        }
    }
}
