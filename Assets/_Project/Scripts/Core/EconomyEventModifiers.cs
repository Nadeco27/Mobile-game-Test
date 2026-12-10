using System;

namespace StudioClock.Core
{
    /// <summary>
    /// Active-event rate changes, layered on top of the upgrade totals.
    /// Percent fields are fractions (0.10 = +10%); flat fields are raw units, where the stat
    /// defines them (seconds, multiplier points, crit points, hours).
    /// </summary>
    public struct EconomyEventModifiers
    {
        public double idlePercent;
        public double idleFlat;
        public double clickPercent;
        public double clickFlat;
        public double goldPercent;
        public double goldFlat;
        public double critPercent;
        public double critFlat;
        public double offlinePercent;
        public double offlineFlatHours;
        public double chronoPercent;
        public double chronoFlatSeconds;

        public double IdleMultiplier => Math.Max(0.0, 1.0 + idlePercent);
        public double ClickMultiplier => Math.Max(0.0, 1.0 + clickPercent);
        public double GoldMultiplier => Math.Max(0.0, 1.0 + goldPercent);
        public double CritMultiplier => Math.Max(0.0, 1.0 + critPercent);
        public double OfflineMultiplier => Math.Max(0.0, 1.0 + offlinePercent);
        public double ChronoMultiplier => Math.Max(0.0, 1.0 + chronoPercent);

        public bool IsNeutral
        {
            get
            {
                return idlePercent == 0.0 && idleFlat == 0.0
                    && clickPercent == 0.0 && clickFlat == 0.0
                    && goldPercent == 0.0 && goldFlat == 0.0
                    && critPercent == 0.0 && critFlat == 0.0
                    && offlinePercent == 0.0 && offlineFlatHours == 0.0
                    && chronoPercent == 0.0 && chronoFlatSeconds == 0.0;
            }
        }
    }
}
