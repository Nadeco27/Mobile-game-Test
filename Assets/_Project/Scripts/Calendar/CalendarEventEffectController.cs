using System;
using StudioClock.Audio;
using StudioClock.Core;
using UnityEngine;

namespace StudioClock.Calendar
{
    /// <summary>
    /// Translates the event that owns today into the economy's event modifier layer.
    /// Upgrades stay the base rates; this layer only multiplies or offsets on top of them.
    /// </summary>
    public sealed class CalendarEventEffectController : MonoBehaviour
    {
        [SerializeField] private GameCalendar _gameCalendar;
        [SerializeField] private CalendarScheduler _scheduler;
        [SerializeField] private ClockEconomyManager _economyManager;
        [SerializeField] private SaveSystem _saveSystem;

        private CalendarEventDefinitionSO _activeEvent;
        private bool _canPlayEventSound;

        public CalendarEventDefinitionSO ActiveEvent => _activeEvent;

        public event Action<CalendarEventDefinitionSO> OnActiveEventChanged;

        private void OnEnable()
        {
            if (_gameCalendar != null)
            {
                _gameCalendar.OnDayRolled += HandleDayRolled;
            }

            if (_scheduler != null)
            {
                _scheduler.OnScheduleChanged += Refresh;
            }

            if (_saveSystem == null)
            {
                _saveSystem = FindFirstObjectByType<SaveSystem>(FindObjectsInactive.Include);
            }

            if (_saveSystem != null)
            {
                _saveSystem.OnLoadCompleted += HandleLoadCompleted;
            }
            else
            {
                // No save system in this setup: allow event stings right away.
                _canPlayEventSound = true;
            }

            Refresh();
        }

        private void OnDisable()
        {
            if (_gameCalendar != null)
            {
                _gameCalendar.OnDayRolled -= HandleDayRolled;
            }

            if (_scheduler != null)
            {
                _scheduler.OnScheduleChanged -= Refresh;
            }

            if (_saveSystem != null)
            {
                _saveSystem.OnLoadCompleted -= HandleLoadCompleted;
            }
        }

        public void Initialize(
            GameCalendar gameCalendar,
            CalendarScheduler scheduler,
            ClockEconomyManager economyManager)
        {
            _gameCalendar = gameCalendar;
            _scheduler = scheduler;
            _economyManager = economyManager;
        }

        /// <summary>Re-reads today's event and pushes its modifiers, neutral when nothing is scheduled.</summary>
        public void Refresh()
        {
            CalendarEventDefinitionSO next = _scheduler != null
                ? _scheduler.ResolveDefinition(_scheduler.GetActiveEvent())
                : null;

            bool changed = !ReferenceEquals(next, _activeEvent);
            _activeEvent = next;

            if (_economyManager != null)
            {
                _economyManager.SetEventModifiers(BuildModifiers(next));
            }

            if (changed)
            {
                // Silent during load: only events that start after the save is ready announce.
                if (next != null && _canPlayEventSound)
                {
                    AudioManager.Play("event_play");
                }

                OnActiveEventChanged?.Invoke(next);
            }
        }

        /// <summary>Maps effect entries to the economy modifier layer; pure so tests can verify it.</summary>
        public static EconomyEventModifiers BuildModifiers(CalendarEventDefinitionSO definition)
        {
            EconomyEventModifiers modifiers = default;
            if (definition == null || definition.Effects == null)
            {
                return modifiers;
            }

            foreach (EventEffectEntry effect in definition.Effects)
            {
                if (effect == null)
                {
                    continue;
                }

                bool isPercent = effect.IsPercent;
                double fraction = effect.AsFraction;
                double value = effect.Value;

                switch (effect.Stat)
                {
                    case EventStat.IdleRate:
                        if (isPercent)
                        {
                            modifiers.idlePercent += fraction;
                        }
                        else
                        {
                            modifiers.idleFlat += value;
                        }
                        break;

                    case EventStat.ClickPower:
                        if (isPercent)
                        {
                            modifiers.clickPercent += fraction;
                        }
                        else
                        {
                            modifiers.clickFlat += value;
                        }
                        break;

                    case EventStat.GoldRate:
                        if (isPercent)
                        {
                            modifiers.goldPercent += fraction;
                        }
                        else
                        {
                            modifiers.goldFlat += value;
                        }
                        break;

                    case EventStat.CritChance:
                        if (isPercent)
                        {
                            modifiers.critPercent += fraction;
                        }
                        else
                        {
                            modifiers.critFlat += value;
                        }
                        break;

                    case EventStat.OfflineCap:
                        if (isPercent)
                        {
                            modifiers.offlinePercent += fraction;
                        }
                        else
                        {
                            modifiers.offlineFlatHours += value;
                        }
                        break;

                    case EventStat.ChronoBank:
                        if (isPercent)
                        {
                            modifiers.chronoPercent += fraction;
                        }
                        else
                        {
                            modifiers.chronoFlatSeconds += value;
                        }
                        break;
                }
            }

            return modifiers;
        }

        private void HandleLoadCompleted()
        {
            _canPlayEventSound = true;
        }

        private void HandleDayRolled(long dayIndex, DateTime date)
        {
            Refresh();
        }
    }
}
