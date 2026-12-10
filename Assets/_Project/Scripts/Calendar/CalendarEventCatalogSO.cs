using System.Collections.Generic;
using UnityEngine;

namespace StudioClock.Calendar
{
    /// <summary>
    /// Weighted pool the scheduler draws from. Roll-based pick keeps scheduling deterministic
    /// when the caller stores the roll value.
    /// </summary>
    [CreateAssetMenu(fileName = "CalendarEventCatalog", menuName = "StudioClock/Calendar Event Catalog")]
    public sealed class CalendarEventCatalogSO : ScriptableObject
    {
        [SerializeField] private List<CalendarEventDefinitionSO> _events = new List<CalendarEventDefinitionSO>();

        public IReadOnlyList<CalendarEventDefinitionSO> Events => _events;

        public int TotalWeight
        {
            get
            {
                int total = 0;
                foreach (CalendarEventDefinitionSO definition in _events)
                {
                    if (definition != null)
                    {
                        total += definition.Weight;
                    }
                }

                return total;
            }
        }

        /// <summary>
        /// Deterministic weighted pick. Roll is wrapped into range so stored seeds stay valid.
        /// </summary>
        public CalendarEventDefinitionSO PickByRoll(int roll)
        {
            int total = TotalWeight;
            if (total <= 0)
            {
                return null;
            }

            int cursor = ((roll % total) + total) % total;

            foreach (CalendarEventDefinitionSO definition in _events)
            {
                if (definition == null)
                {
                    continue;
                }

                int weight = definition.Weight;
                if (weight <= 0)
                {
                    continue;
                }

                cursor -= weight;
                if (cursor < 0)
                {
                    return definition;
                }
            }

            return null;
        }

        public bool Contains(CalendarEventDefinitionSO definition)
        {
            return definition != null && _events.Contains(definition);
        }

        /// <summary>Stable lookup used when a persisted schedule is restored after assets change.</summary>
        public CalendarEventDefinitionSO FindById(string eventId)
        {
            if (string.IsNullOrEmpty(eventId))
            {
                return null;
            }

            foreach (CalendarEventDefinitionSO definition in _events)
            {
                if (definition != null && definition.EventId == eventId)
                {
                    return definition;
                }
            }

            return null;
        }
    }
}
