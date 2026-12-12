using System;
using System.Collections.Generic;
using UnityEngine;

namespace StudioClock.Dialogue
{
    /// <summary>
    /// One spoken line. Speaker and text are authored per line so a set can mix characters.
    /// </summary>
    [Serializable]
    public sealed class DialogueLine
    {
        [SerializeField] private string _speaker = "???";
        [SerializeField, TextArea(2, 5)] private string _text;

        public string Speaker => _speaker;
        public string Text => _text;
    }

    /// <summary>
    /// A one-shot conversation unlocked by a cash threshold. 0 triggers at game start.
    /// </summary>
    [CreateAssetMenu(fileName = "SO_Dialogue_New", menuName = "StudioClock/Dialogue Sequence")]
    public sealed class DialogueSequenceSO : ScriptableObject
    {
        [SerializeField] private string _dialogueId = "dialogue_id";
        [SerializeField] private double _triggerCash;

        /// <summary>
        /// Explicit sets (story outros) are hidden from the gold-threshold scan and only play
        /// when gameplay code calls for them.
        /// </summary>
        [SerializeField] private bool _playsOnlyWhenTriggered;
        [SerializeField] private List<DialogueLine> _lines = new List<DialogueLine>();

        /// <summary>Rewards granted once the last line closes. Empty means no reward panel.</summary>
        [SerializeField] private List<DialogueReward> _rewards = new List<DialogueReward>();

        public string DialogueId => _dialogueId;
        public double TriggerCash => _triggerCash;
        public bool PlaysOnlyWhenTriggered => _playsOnlyWhenTriggered;
        public IReadOnlyList<DialogueLine> Lines => _lines;
        public IReadOnlyList<DialogueReward> Rewards => _rewards ??= new List<DialogueReward>();

        public bool HasRewards
        {
            get
            {
                foreach (DialogueReward reward in Rewards)
                {
                    if (reward != null && reward.IsConfigured)
                    {
                        return true;
                    }
                }

                return false;
            }
        }
    }
}
