using System;
using System.Globalization;

namespace StudioClock.UI
{
    /// <summary>
    /// Shared compact number formatting so HUD and shop show identical values.
    /// </summary>
    public static class NumberFormatter
    {
        private static readonly double[] Thresholds = { 1e12, 1e9, 1e6, 1e3 };
        private static readonly string[] Suffixes = { "T", "B", "M", "K" };

        public static string FormatCompact(double value)
        {
            if (value < 1000.0)
            {
                return ((long)Math.Floor(Math.Max(0.0, value))).ToString(CultureInfo.InvariantCulture);
            }

            for (int index = 0; index < Thresholds.Length; index++)
            {
                if (value >= Thresholds[index])
                {
                    double scaled = value / Thresholds[index];
                    return scaled.ToString("0.#", CultureInfo.InvariantCulture) + Suffixes[index];
                }
            }

            return ((long)Math.Floor(value)).ToString(CultureInfo.InvariantCulture);
        }

        public static string FormatDecimal(double value)
        {
            return value.ToString("0.##", CultureInfo.InvariantCulture);
        }
    }
}
