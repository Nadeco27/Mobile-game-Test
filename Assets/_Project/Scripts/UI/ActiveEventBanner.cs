using System.Text;
using StudioClock.Calendar;
using TMPro;
using UnityEngine;

namespace StudioClock.UI
{
    /// <summary>
    /// Shows today's calendar event under the cash readout: event name plus its effect lines.
    /// The card hides itself on days without an event.
    /// </summary>
    public sealed class ActiveEventBanner : MonoBehaviour
    {
        private static readonly Color NameColor = new Color32(242, 244, 248, 255);
        private static readonly Color PositiveColor = new Color32(126, 226, 160, 255);
        private static readonly Color PenaltyColor = new Color32(255, 138, 122, 255);

        [SerializeField] private CalendarEventEffectController _effectController;
        [SerializeField] private GameObject _cardRoot;
        [SerializeField] private TMP_Text _nameText;
        [SerializeField] private TMP_Text _effectText;

        private void OnEnable()
        {
            if (_effectController == null)
            {
                Debug.LogError("[ActiveEventBanner] Event effect controller reference is missing.", this);
                return;
            }

            _effectController.OnActiveEventChanged += HandleActiveEventChanged;
            Refresh(_effectController.ActiveEvent);
        }

        private void OnDisable()
        {
            if (_effectController != null)
            {
                _effectController.OnActiveEventChanged -= HandleActiveEventChanged;
            }
        }

        public void Initialize(
            CalendarEventEffectController effectController,
            GameObject cardRoot,
            TMP_Text nameText,
            TMP_Text effectText)
        {
            _effectController = effectController;
            _cardRoot = cardRoot;
            _nameText = nameText;
            _effectText = effectText;
        }

        private void HandleActiveEventChanged(CalendarEventDefinitionSO definition)
        {
            Refresh(definition);
        }

        private void Refresh(CalendarEventDefinitionSO definition)
        {
            bool hasEvent = definition != null;
            if (_cardRoot != null && _cardRoot.activeSelf != hasEvent)
            {
                _cardRoot.SetActive(hasEvent);
            }

            if (!hasEvent)
            {
                return;
            }

            if (_nameText != null)
            {
                _nameText.text = definition.DisplayName;
                _nameText.color = NameColor;
            }

            if (_effectText != null)
            {
                _effectText.text = FormatEffects(definition);
                _effectText.color = definition.IsPositive ? PositiveColor : PenaltyColor;
            }
        }

        /// <summary>One line per effect joined by a separator so multi-effect events stay readable.</summary>
        public static string FormatEffects(CalendarEventDefinitionSO definition)
        {
            if (definition == null || definition.Effects == null)
            {
                return string.Empty;
            }

            StringBuilder builder = new StringBuilder();
            foreach (EventEffectEntry effect in definition.Effects)
            {
                if (effect == null)
                {
                    continue;
                }

                if (builder.Length > 0)
                {
                    builder.Append("   ·   ");
                }

                builder.Append(CalendarOverlayController.FormatEffect(effect));
            }

            return builder.ToString();
        }
    }
}
