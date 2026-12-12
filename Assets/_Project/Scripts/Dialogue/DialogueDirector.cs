using System;
using System.Collections;
using System.Collections.Generic;
using StudioClock.Core;
using StudioClock.UI;
using StudioClock.Upgrades;
using UnityEngine;

namespace StudioClock.Dialogue
{
    /// <summary>
    /// Plays one-shot dialogue sets when gold crosses their threshold.
    /// Freezes clock progression for the conversation and persists every played set.
    /// </summary>
    public sealed class DialogueDirector : MonoBehaviour
    {
        [SerializeField] private ClockEconomyManager _economyManager;
        [SerializeField] private UpgradeManager _upgradeManager;
        [SerializeField] private SaveSystem _saveSystem;
        [SerializeField] private DialogueView _dialogueView;
        [SerializeField] private PreDialogueSequenceDirector _preDialogueDirector;
        [SerializeField] private List<DialogueSequenceSO> _sequences = new List<DialogueSequenceSO>();

        public IReadOnlyList<DialogueSequenceSO> Sequences => _sequences;
        public bool IsPlaying => _activeSequence != null;

        /// <summary>Raised when the last line is dismissed, before the next threshold check.</summary>
        public event Action<DialogueSequenceSO> OnSequenceCompleted;

        private DialogueSequenceSO _activeSequence;
        private int _lineIndex;
        private bool _isPaused;
        private bool _isCompletionHeld;

        private void OnEnable()
        {
            if (_economyManager == null || _dialogueView == null)
            {
                Debug.LogError("[DialogueDirector] Economy manager or dialogue view reference is missing.", this);
                return;
            }

            _economyManager.OnGoldChanged += HandleGoldChanged;
            _dialogueView.AdvanceRequested += HandleAdvanceRequested;
            StartCoroutine(EvaluateAfterLoad());
        }

        private void OnDisable()
        {
            StopAllCoroutines();

            if (_economyManager != null)
            {
                _economyManager.OnGoldChanged -= HandleGoldChanged;
            }

            if (_dialogueView != null)
            {
                _dialogueView.AdvanceRequested -= HandleAdvanceRequested;
            }

            // Never leave the clock frozen if the director is torn down mid-conversation.
            if (_activeSequence != null)
            {
                _preDialogueDirector?.StopActive();
                _activeSequence = null;
                SetProgressionPaused(false);
                _dialogueView.Hide();
            }
        }

        /// <summary>
        /// SaveSystem loads in Start, so the first check waits one frame to see restored progress.
        /// </summary>
        private IEnumerator EvaluateAfterLoad()
        {
            yield return null;
            Evaluate();
        }

        private void HandleGoldChanged(double currentGold)
        {
            Evaluate();
        }

        /// <summary>
        /// Testing hook: ignores the cash threshold and the seen flag.
        /// </summary>
        public void PlaySequenceNow(DialogueSequenceSO sequence)
        {
            if (sequence == null || _dialogueView == null)
            {
                return;
            }

            if (_activeSequence != null)
            {
                _preDialogueDirector?.StopActive();
                _activeSequence = null;
                _dialogueView.Hide();
                SetProgressionPaused(false);
            }

            StartSequence(sequence);
        }

        /// <summary>
        /// Testing hook: replays the opening set (and its pre-dialogue beat) without wiping progress.
        /// </summary>
        public void PlayOpeningSequence()
        {
            DialogueSequenceSO opening = null;
            foreach (DialogueSequenceSO sequence in _sequences)
            {
                if (sequence != null &&
                    !sequence.PlaysOnlyWhenTriggered &&
                    (opening == null || sequence.TriggerCash < opening.TriggerCash))
                {
                    opening = sequence;
                }
            }

            if (opening != null)
            {
                PlaySequenceNow(opening);
            }
        }

        /// <summary>
        /// Testing hook: advances the current line without a pointer click.
        /// </summary>
        public void AdvanceActiveDialogue()
        {
            HandleAdvanceRequested();
        }

        /// <summary>
        /// Testing hook: closes the active set. Unseen sets stay playable.
        /// </summary>
        public void StopActiveDialogue()
        {
            if (_activeSequence == null)
            {
                return;
            }

            _preDialogueDirector?.StopActive();
            _activeSequence = null;
            _dialogueView.Hide();
            SetProgressionPaused(false);
        }

        /// <summary>
        /// Reward UI holds the next threshold check until its panel closes, so two modals
        /// never stack. Releasing the hold resumes the queue.
        /// </summary>
        public void SetCompletionHold(bool isHeld)
        {
            _isCompletionHeld = isHeld;
            if (!isHeld)
            {
                Evaluate();
            }
        }

        private void HandleAdvanceRequested()
        {
            if (_activeSequence == null ||
                (_preDialogueDirector != null && _preDialogueDirector.IsPlaying))
            {
                return;
            }

            _lineIndex++;
            if (_lineIndex < _activeSequence.Lines.Count)
            {
                _dialogueView.PlayLine(_activeSequence.Lines[_lineIndex]);
                return;
            }

            FinishActiveSequence();
        }

        private void Evaluate()
        {
            if (_activeSequence != null || _isCompletionHeld)
            {
                return;
            }

            DialogueSequenceSO next = FindNextUnseenSequence();
            if (next == null)
            {
                return;
            }

            if (next.Lines.Count == 0)
            {
                MarkSeen(next);
                Evaluate();
                return;
            }

            StartSequence(next);
        }

        /// <summary>
        /// Lowest unseen threshold the player can already afford wins, so authored order is irrelevant.
        /// </summary>
        private DialogueSequenceSO FindNextUnseenSequence()
        {
            double currentGold = _economyManager.CurrentGold;
            DialogueSequenceSO best = null;

            foreach (DialogueSequenceSO sequence in _sequences)
            {
                if (sequence == null ||
                    sequence.PlaysOnlyWhenTriggered ||
                    sequence.TriggerCash > currentGold ||
                    IsSeen(sequence))
                {
                    continue;
                }

                if (best == null || sequence.TriggerCash < best.TriggerCash)
                {
                    best = sequence;
                }
            }

            return best;
        }

        private bool IsSeen(DialogueSequenceSO sequence)
        {
            return _saveSystem != null && _saveSystem.IsDialogueSeen(sequence.DialogueId);
        }

        private void StartSequence(DialogueSequenceSO sequence)
        {
            _activeSequence = sequence;
            _lineIndex = 0;

            SetProgressionPaused(true);

            // An unseen opening may own an interactive beat; the dialogue waits until it finishes.
            if (_preDialogueDirector != null &&
                _preDialogueDirector.TryPlay(sequence.DialogueId, BeginActiveDialogue))
            {
                return;
            }

            BeginActiveDialogue();
        }

        private void BeginActiveDialogue()
        {
            if (_activeSequence == null || _dialogueView == null)
            {
                return;
            }

            _dialogueView.Show();
            _dialogueView.PlayLine(_activeSequence.Lines[0]);
        }

        private void FinishActiveSequence()
        {
            DialogueSequenceSO finished = _activeSequence;
            _activeSequence = null;
            _dialogueView.Hide();
            SetProgressionPaused(false);

            MarkSeen(finished);
            OnSequenceCompleted?.Invoke(finished);

            // A save loaded far past several thresholds may owe more than one conversation.
            Evaluate();
        }

        private void MarkSeen(DialogueSequenceSO sequence)
        {
            if (_saveSystem == null || sequence == null)
            {
                return;
            }

            _saveSystem.MarkDialogueSeen(sequence.DialogueId);
            _saveSystem.SaveGame();
        }

        private void SetProgressionPaused(bool isPaused)
        {
            if (_isPaused == isPaused)
            {
                return;
            }

            _isPaused = isPaused;
            _economyManager.SetPassiveProgressionEnabled(!isPaused);

            if (_upgradeManager != null)
            {
                _upgradeManager.SetProgressionPaused(isPaused);
            }
        }
    }
}
