using System;
using System.Collections.Generic;
using StudioClock.Audio;
using StudioClock.Core;
using StudioClock.UI;
using StudioClock.Upgrades;
using UnityEngine;

namespace StudioClock.Dialogue
{
    /// <summary>
    /// Turns authored dialogue rewards into actual progress, then shows the celebration panel.
    /// The director holds its next threshold check until the panel closes so modals never stack.
    /// </summary>
    public sealed class DialogueRewardService : MonoBehaviour
    {
        private static readonly Color CashAccent = new Color32(255, 200, 92, 255);
        private static readonly Color UpgradeAccent = new Color32(76, 141, 255, 255);
        private static readonly Color UnlockAccent = new Color32(255, 200, 92, 255);

        [SerializeField] private DialogueDirector _dialogueDirector;
        [SerializeField] private ClockEconomyManager _economyManager;
        [SerializeField] private UpgradeManager _upgradeManager;
        [SerializeField] private SaveSystem _saveSystem;
        [SerializeField] private DialogueRewardPanel _rewardPanel;

        [Header("Icons")]
        [SerializeField] private Sprite _cashIcon;
        [SerializeField] private Sprite _calendarIcon;

        private bool _isPanelOpen;

        private void OnEnable()
        {
            if (_dialogueDirector != null)
            {
                _dialogueDirector.OnSequenceCompleted += HandleSequenceCompleted;
            }
        }

        private void OnDisable()
        {
            if (_dialogueDirector != null)
            {
                _dialogueDirector.OnSequenceCompleted -= HandleSequenceCompleted;
            }

            // Closing or unloading mid-panel must not leave the economy or the queue frozen.
            if (_isPanelOpen)
            {
                _isPanelOpen = false;
                SetProgressionPaused(false);
            }
        }

        private void HandleSequenceCompleted(DialogueSequenceSO sequence)
        {
            if (sequence == null || !sequence.HasRewards)
            {
                return;
            }

            if (_dialogueDirector != null)
            {
                // Set before the director's own post-completion Evaluate runs.
                _dialogueDirector.SetCompletionHold(true);
            }

            List<DialogueRewardDisplay> displays = GrantRewards(sequence);
            if (displays.Count == 0)
            {
                ReleaseHold();
                return;
            }

            _saveSystem?.SaveGame();

            // Rewards are already applied; the sting announces the panel that follows.
            AudioManager.Play("gain_reward");

            if (_rewardPanel == null)
            {
                ReleaseHold();
                return;
            }

            if (_rewardPanel.IsOpen)
            {
                // A panel is already celebrating; do not queue a second one or keep the hold.
                ReleaseHold();
                return;
            }

            SetProgressionPaused(true);
            _isPanelOpen = true;
            _rewardPanel.Show(displays, HandlePanelClosed);
        }

        private List<DialogueRewardDisplay> GrantRewards(DialogueSequenceSO sequence)
        {
            List<DialogueRewardDisplay> displays = new List<DialogueRewardDisplay>();

            foreach (DialogueReward reward in sequence.Rewards)
            {
                if (reward == null || !reward.IsConfigured)
                {
                    continue;
                }

                switch (reward.Type)
                {
                    case DialogueRewardType.Cash:
                        _economyManager?.AddGold(reward.CashAmount);
                        displays.Add(new DialogueRewardDisplay(
                            reward.IconOverride != null ? reward.IconOverride : _cashIcon,
                            "CASH REWARD",
                            $"${NumberFormatter.FormatCompact(reward.CashAmount)}",
                            CashAccent));
                        break;

                    case DialogueRewardType.UpgradeLevels:
                        int added = _upgradeManager != null
                            ? _upgradeManager.AddLevels(reward.Upgrade, reward.UpgradeLevels)
                            : 0;
                        if (added > 0 && reward.Upgrade != null)
                        {
                            displays.Add(new DialogueRewardDisplay(
                                reward.IconOverride != null ? reward.IconOverride : reward.Upgrade.Icon,
                                reward.Upgrade.DisplayName,
                                $"+{added} {(added == 1 ? "LEVEL" : "LEVELS")}",
                                UpgradeAccent));
                        }
                        break;

                    case DialogueRewardType.UnlockFeature:
                        _saveSystem?.MarkFeatureUnlocked(reward.Feature);
                        displays.Add(new DialogueRewardDisplay(
                            reward.IconOverride != null ? reward.IconOverride : ResolveFeatureIcon(reward.Feature),
                            "FEATURE UNLOCKED",
                            FeatureUnlockKeys.DisplayName(reward.Feature),
                            UnlockAccent));
                        break;
                }
            }

            return displays;
        }

        private Sprite ResolveFeatureIcon(FeatureUnlock feature)
        {
            return feature switch
            {
                FeatureUnlock.EventsCalendar => _calendarIcon,
                _ => null
            };
        }

        private void HandlePanelClosed()
        {
            if (!_isPanelOpen)
            {
                return;
            }

            _isPanelOpen = false;
            SetProgressionPaused(false);
            ReleaseHold();
        }

        private void ReleaseHold()
        {
            _dialogueDirector?.SetCompletionHold(false);
        }

        private void SetProgressionPaused(bool isPaused)
        {
            _economyManager?.SetPassiveProgressionEnabled(!isPaused);
            _upgradeManager?.SetProgressionPaused(isPaused);
        }
    }
}
