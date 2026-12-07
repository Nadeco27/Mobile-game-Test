using System.Collections.Generic;
using StudioClock.Core;
using StudioClock.Data;
using StudioClock.Upgrades;
using UnityEngine;

namespace StudioClock.UI
{
    /// <summary>
    /// Spawns one card per definition into the scroll content and keeps the list in sync.
    /// </summary>
    public sealed class UpgradeListView : MonoBehaviour
    {
        [SerializeField] private UpgradeManager _upgradeManager;
        [SerializeField] private ClockEconomyManager _economyManager;
        [SerializeField] private UpgradeItemView _cardPrefab;
        [SerializeField] private RectTransform _content;

        private readonly List<UpgradeItemView> _cards = new List<UpgradeItemView>();
        private bool _hasBuiltCards;

        private void Start()
        {
            BuildCards();
        }

        public void Initialize(
            UpgradeManager upgradeManager,
            ClockEconomyManager economyManager,
            UpgradeItemView cardPrefab,
            RectTransform content)
        {
            _upgradeManager = upgradeManager;
            _economyManager = economyManager;
            _cardPrefab = cardPrefab;
            _content = content;
        }

        private void BuildCards()
        {
            if (_hasBuiltCards)
            {
                return;
            }

            if (_upgradeManager == null || _cardPrefab == null || _content == null)
            {
                Debug.LogError("[UpgradeListView] Missing manager, card prefab or content reference.", this);
                return;
            }

            if (_upgradeManager.Definitions == null || _upgradeManager.Definitions.Count == 0)
            {
                Debug.LogError("[UpgradeListView] UpgradeManager has no definitions assigned; no cards to build.", this);
                return;
            }

            _hasBuiltCards = true;

            foreach (UpgradeDefinitionSO definition in _upgradeManager.Definitions)
            {
                if (definition == null)
                {
                    continue;
                }

                UpgradeItemView card = Instantiate(_cardPrefab, _content);
                card.gameObject.SetActive(true);
                card.Initialize(_upgradeManager, _economyManager, definition);
                _cards.Add(card);
            }
        }
    }
}
