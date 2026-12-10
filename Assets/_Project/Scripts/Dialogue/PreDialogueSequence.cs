using System;
using UnityEngine;

namespace StudioClock.Dialogue
{
    /// <summary>
    /// Base for an interactive beat that plays before a dialogue set. The sequence id matches the
    /// <see cref="DialogueSequenceSO"/> it gates, so a future beat is a new component plus one entry
    /// in <see cref="PreDialogueSequenceDirector"/>; the dialogue code never changes.
    /// </summary>
    public abstract class PreDialogueSequence : MonoBehaviour
    {
        [SerializeField] private string _sequenceId = "intro";

        public string SequenceId => _sequenceId;

        public abstract bool IsPlaying { get; }

        /// <summary>Runs the sequence and reports once it has fully left the screen.</summary>
        public abstract void Play(Action onComplete);

        /// <summary>Tears the sequence down without invoking the completion callback.</summary>
        public abstract void Stop();
    }
}
