using DG.Tweening;
using StudioClock.Audio;
using StudioClock.Core;
using StudioClock.Data;
using StudioClock.Upgrades;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StudioClock.UI
{
    /// <summary>
    /// One shop card. Reads costs and bonuses from the definition, never from hardcoded formulas.
    /// </summary>
    public sealed class UpgradeItemView : MonoBehaviour
    {
        // Index 0 of the TMP sprite asset assigned on the cost label.
        private const string CashIconTag = "<sprite=0>";

        [SerializeField] private TMP_Text _nameText;
        [SerializeField] private TMP_Text _levelText;
        [SerializeField] private TMP_Text _descriptionText;
        [SerializeField] private TMP_Text _bonusText;
        [SerializeField] private TMP_Text _costText;
        [SerializeField] private Button _purchaseButton;
        [SerializeField] private Image _iconImage;
        [SerializeField] private NotificationBadge _notificationBadge;

        private ClockEconomyManager _economyManager;
        private UpgradeManager _upgradeManager;
        private UpgradeDefinitionSO _definition;
        private bool _isSubscribed;
        private Vector3 _buttonBaseScale;
        private bool _hasButtonBaseScale;

        public void Initialize(
            UpgradeManager upgradeManager,
            ClockEconomyManager economyManager,
            UpgradeDefinitionSO definition)
        {
            _upgradeManager = upgradeManager;
            _economyManager = economyManager;
            _definition = definition;

            if (_purchaseButton != null)
            {
                _purchaseButton.onClick.RemoveListener(HandlePurchaseClicked);
                _purchaseButton.onClick.AddListener(HandlePurchaseClicked);
                ButtonClickSfxBinder.Attach(_purchaseButton);
            }

            Subscribe();
            Refresh();
        }

        private void OnEnable()
        {
            Subscribe();
            Refresh();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void OnDestroy()
        {
            if (_purchaseButton != null)
            {
                _purchaseButton.onClick.RemoveListener(HandlePurchaseClicked);
            }

            Unsubscribe();
        }

        private void Subscribe()
        {
            if (_isSubscribed)
            {
                return;
            }

            // OnEnable can fire before Initialize supplies the managers; retry until they exist.
            if (_economyManager == null && _upgradeManager == null)
            {
                return;
            }

            if (_economyManager != null)
            {
                _economyManager.OnGoldChanged += HandleGoldChanged;
            }

            if (_upgradeManager != null)
            {
                _upgradeManager.OnUpgradesChanged += Refresh;
            }

            _isSubscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_isSubscribed)
            {
                return;
            }

            if (_economyManager != null)
            {
                _economyManager.OnGoldChanged -= HandleGoldChanged;
            }

            if (_upgradeManager != null)
            {
                _upgradeManager.OnUpgradesChanged -= Refresh;
            }

            _isSubscribed = false;
        }

        private void HandleGoldChanged(double gold)
        {
            Refresh();
        }

        private void HandlePurchaseClicked()
        {
            if (_notificationBadge != null)
            {
                _notificationBadge.SetVisible(false);
            }

            if (_upgradeManager == null || _definition == null)
            {
                return;
            }

            if (!_upgradeManager.TryPurchase(_definition))
            {
                return;
            }

            AudioManager.Play("upgrade_purchase");

            if (_purchaseButton != null)
            {
                Transform buttonTransform = _purchaseButton.transform;

                if (!_hasButtonBaseScale)
                {
                    _buttonBaseScale = buttonTransform.localScale;
                    _hasButtonBaseScale = true;
                }

                buttonTransform.DOKill();
                // Reset first: killing mid-punch would otherwise leave the button enlarged.
                buttonTransform.localScale = _buttonBaseScale;
                buttonTransform.DOPunchScale(new Vector3(0.06f, 0.06f, 0f), 0.18f, 6, 0.5f);
            }
        }

        private void Refresh()
        {
            if (_definition == null)
            {
                return;
            }

            if (_upgradeManager == null || _economyManager == null)
            {
                return;
            }

            int level = _upgradeManager.GetLevel(_definition);
            bool isMaxLevel = _definition.IsMaxLevel(level);
            bool isLocked = _upgradeManager.IsUpgradeLocked(_definition);
            double effect = _definition.GetEffectAtLevel(level);
            double nextCost = _definition.GetCostAtLevel(level);

            if (_nameText != null)
            {
                _nameText.text = _definition.DisplayName;
            }

            if (_levelText != null)
            {
                _levelText.text = isMaxLevel ? $"Lv {level} MAX" : $"Lv {level}";
            }

            if (_descriptionText != null)
            {
                _descriptionText.text = _definition.Description;
            }

            if (_bonusText != null)
            {
                _bonusText.text = _definition is ClockSkinDefinitionSO skinDefinition
                    ? BuildSkinText(skinDefinition, level)
                    : BuildBonusText(_definition, effect);
            }

            if (_costText != null)
            {
                // Skip the tag entirely when no sprite asset is bound, otherwise TMP prints it raw.
                string cashIcon = _costText.spriteAsset != null ? CashIconTag + " " : string.Empty;
                _costText.text = isMaxLevel
                    ? "MAX"
                    : isLocked
                        ? "LOCKED"
                        : $"{cashIcon}{NumberFormatter.FormatCompact(nextCost)}";
            }

            if (_purchaseButton != null)
            {
                bool canAfford = _economyManager.CurrentGold >= nextCost;
                _purchaseButton.interactable = !isLocked && !isMaxLevel && canAfford;

                if (_notificationBadge != null)
                {
                    // Only a never-bought upgrade the player can pay for right now gets a dot.
                    _notificationBadge.SetVisible(!isLocked && level == 0 && !isMaxLevel && canAfford);
                }
            }

            if (_iconImage != null)
            {
                if (_definition.Icon != null)
                {
                    _iconImage.sprite = _definition.Icon;
                }

                Color iconColor = _definition.Icon != null
                    ? Color.white
                    : GetTypeColor(_definition.UpgradeType);
                _iconImage.color = isLocked
                    ? new Color(iconColor.r, iconColor.g, iconColor.b, 0.35f)
                    : iconColor;
            }
        }

        private static string BuildBonusText(UpgradeDefinitionSO definition, double effect)
        {
            return definition.UpgradeType switch
            {
                UpgradeType.ClickPower => $"+{NumberFormatter.FormatDecimal(effect)} s / tap",
                UpgradeType.AutoSecondIdle => $"+{NumberFormatter.FormatDecimal(effect)} s / s",
                UpgradeType.GoldMultiplier => $"+{NumberFormatter.FormatDecimal(effect)}x gold",
                UpgradeType.ClickCritChance => $"+{NumberFormatter.FormatDecimal(effect)}% crit",
                UpgradeType.LuckyTapChance => $"+{NumberFormatter.FormatDecimal(effect)}% lucky",
                UpgradeType.OvertimeBonus => $"+{NumberFormatter.FormatDecimal(effect)}x combo",
                UpgradeType.ChronoBankSeconds => $"+{NumberFormatter.FormatDecimal(effect)} s bank",
                UpgradeType.OfflineCapHours => $"+{NumberFormatter.FormatDecimal(effect)} h offline",
                UpgradeType.EventChance => $"+{NumberFormatter.FormatDecimal(effect)}% event",
                _ => $"+{NumberFormatter.FormatDecimal(effect)}"
            };
        }

        private static string BuildSkinText(ClockSkinDefinitionSO skin, int level)
        {
            ClockSkinTier tier = skin.GetTier(level);
            if (tier == null)
            {
                return string.Empty;
            }

            return string.IsNullOrEmpty(tier.Summary)
                ? tier.DisplayName
                : $"{tier.DisplayName} - {tier.Summary}";
        }

        private static Color GetTypeColor(UpgradeType upgradeType)
        {
            return upgradeType switch
            {
                UpgradeType.ClickPower => new Color32(76, 141, 255, 255),
                UpgradeType.AutoSecondIdle => new Color32(76, 255, 158, 255),
                UpgradeType.GoldMultiplier => new Color32(255, 200, 92, 255),
                UpgradeType.ClickCritChance => new Color32(255, 106, 76, 255),
                UpgradeType.LuckyTapChance => new Color32(255, 128, 214, 255),
                UpgradeType.OvertimeBonus => new Color32(255, 158, 66, 255),
                UpgradeType.ChronoBankSeconds => new Color32(96, 226, 255, 255),
                UpgradeType.OfflineCapHours => new Color32(176, 152, 255, 255),
                UpgradeType.EventChance => new Color32(255, 170, 80, 255),
                UpgradeType.ClockSkin => new Color32(255, 215, 94, 255),
                _ => new Color32(150, 156, 170, 255)
            };
        }
    }
}
