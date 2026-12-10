using System;
using UnityEngine;

namespace StudioClock.Calendar
{
    /// <summary>Stat families a calendar event can touch.</summary>
    public enum EventStat
    {
        IdleRate,
        ClickPower,
        GoldRate,
        CritChance,
        OfflineCap,
        ChronoBank
    }

    /// <summary>Percent scales existing rates; Flat adds raw units (crit points, hours).</summary>
    public enum EventModifierMode
    {
        Percent,
        Flat
    }

    /// <summary>
    /// One stat change on an event. Percent mode uses percent points: 10 means +10%.
    /// Flat mode is raw units: crit points for CritChance, hours for OfflineCap.
    /// </summary>
    [Serializable]
    public sealed class EventEffectEntry
    {
        [SerializeField] private EventStat _stat = EventStat.IdleRate;
        [SerializeField] private EventModifierMode _mode = EventModifierMode.Percent;
        [SerializeField] private double _value = 10.0;

        public EventStat Stat => _stat;
        public EventModifierMode Mode => _mode;
        public double Value => _value;

        public bool IsPercent => _mode == EventModifierMode.Percent;
        public bool IsPositive => _value >= 0.0;

        /// <summary>Fraction applied to a rate: 10 percent points becomes 0.10.</summary>
        public double AsFraction => _mode == EventModifierMode.Percent ? _value / 100.0 : _value;
    }
}
