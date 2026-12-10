namespace StudioClock.Data
{
    /// <summary>
    /// Mutable aggregation buffer filled by upgrade definitions, consumed by the upgrade manager.
    /// </summary>
    public sealed class UpgradeModifiers
    {
        public double ClickPowerBonus { get; set; }
        public double AutoSecondsPerSecond { get; set; }
        public double GoldMultiplierBonus { get; set; }

        /// <summary>Percentage points, 0-100.</summary>
        public double CritChanceBonus { get; set; }

        /// <summary>Percentage points, 0-100.</summary>
        public double LuckyTapChanceBonus { get; set; }

        /// <summary>Extra tap cash multiplier ceiling, e.g. 2.0 means up to 3x.</summary>
        public double OvertimeBonus { get; set; }

        /// <summary>Chrono bank capacity in seconds.</summary>
        public double ChronoBankSeconds { get; set; }

        /// <summary>Extra offline cap hours on top of the base cap.</summary>
        public double OfflineCapHoursBonus { get; set; }

        /// <summary>Percentage points added to the calendar event roll chance.</summary>
        public double EventChanceBonus { get; set; }

        public void Reset()
        {
            ClickPowerBonus = 0.0;
            AutoSecondsPerSecond = 0.0;
            GoldMultiplierBonus = 0.0;
            CritChanceBonus = 0.0;
            LuckyTapChanceBonus = 0.0;
            OvertimeBonus = 0.0;
            ChronoBankSeconds = 0.0;
            OfflineCapHoursBonus = 0.0;
            EventChanceBonus = 0.0;
        }
    }
}
