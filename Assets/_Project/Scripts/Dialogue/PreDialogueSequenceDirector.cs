using System;
using System.Collections.Generic;
using UnityEngine;

namespace StudioClock.Dialogue
{
    /// <summary>
    /// Routes a dialogue id to its optional pre-dialogue beat. DialogueDirector only asks whether a
    /// beat took over; adding another cutscene means registering one more component here.
    /// </summary>
    public sealed class PreDialogueSequenceDirector : MonoBehaviour
    {
        [SerializeField] private List<PreDialogueSequence> _sequences = new List<PreDialogueSequence>();

        private PreDialogueSequence _activeSequence;

        public bool IsPlaying => _activeSequence != null;
        public IReadOnlyList<PreDialogueSequence> Sequences => _sequences;

        /// <summary>
        /// Plays the beat registered for this dialogue. Returns false when none is registered, which
        /// lets the caller start the dialogue immediately.
        /// </summary>
        public bool TryPlay(string dialogueId, Action onComplete)
        {
            if (string.IsNullOrEmpty(dialogueId))
            {
                return false;
            }

            StopActive();

            PreDialogueSequence sequence = FindSequence(dialogueId);
            if (sequence == null)
            {
                return false;
            }

            _activeSequence = sequence;
            sequence.Play(() =>
            {
                // A stop mid-sequence clears the active slot, so the stale callback cannot resume dialogue.
                if (_activeSequence != sequence)
                {
                    return;
                }

                _activeSequence = null;
                onComplete?.Invoke();
            });
            return true;
        }

        public void StopActive()
        {
            if (_activeSequence == null)
            {
                return;
            }

            PreDialogueSequence sequence = _activeSequence;
            _activeSequence = null;
            sequence.Stop();
        }

        private PreDialogueSequence FindSequence(string dialogueId)
        {
            foreach (PreDialogueSequence sequence in _sequences)
            {
                if (sequence != null && sequence.SequenceId == dialogueId)
                {
                    return sequence;
                }
            }

            return null;
        }
    }
}
