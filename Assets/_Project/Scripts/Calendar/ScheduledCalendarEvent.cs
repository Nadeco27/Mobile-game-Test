using System;

namespace StudioClock.Calendar
{
    /// <summary>
    /// Persisted schedule slot. One event per day: the day index is stored, the roll keeps the
    /// weighted pick reproducible, and the event id is the stable lookup when assets are renamed.
    /// </summary>
    [Serializable]
    public sealed class ScheduledCalendarEvent
    {
        public long dayIndex;
        public int roll;
        public string eventId = string.Empty;
    }
}
