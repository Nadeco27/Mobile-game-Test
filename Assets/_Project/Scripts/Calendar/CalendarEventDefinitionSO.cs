using System.Collections.Generic;
using UnityEngine;

namespace StudioClock.Calendar
{
    /// <summary>
    /// Data-only definition of one day-long office event. Effects are additive entries so a
    /// single event can move several stats without new code.
    /// </summary>
    [CreateAssetMenu(fileName = "SO_Event_New", menuName = "StudioClock/Calendar Event")]
    public sealed class CalendarEventDefinitionSO : ScriptableObject
    {
        [SerializeField] private string _eventId = "event_id";
        [SerializeField] private string _displayName = "Office Event";
        [SerializeField, TextArea(2, 3)] private string _shortDescription;
        [SerializeField, TextArea(3, 6)] private string _detailDescription;
        [SerializeField] private Sprite _icon;

        [Header("Scheduling")]
        [Tooltip("Relative pick weight inside the catalog. Higher means more common.")]
        [SerializeField, Min(1)] private int _weight = 10;

        [Header("Effects")]
        [SerializeField] private List<EventEffectEntry> _effects = new List<EventEffectEntry>();

        public string EventId => _eventId;
        public string DisplayName => _displayName;
        public string ShortDescription => _shortDescription;
        public string DetailDescription => _detailDescription;
        public Sprite Icon => _icon;
        public int Weight => Mathf.Max(0, _weight);
        public IReadOnlyList<EventEffectEntry> Effects => _effects;

        /// <summary>True when every effect is a bonus; used by the calendar tint.</summary>
        public bool IsPositive
        {
            get
            {
                if (_effects == null || _effects.Count == 0)
                {
                    return true;
                }

                foreach (EventEffectEntry effect in _effects)
                {
                    if (effect != null && !effect.IsPositive)
                    {
                        return false;
                    }
                }

                return true;
            }
        }
    }
}
