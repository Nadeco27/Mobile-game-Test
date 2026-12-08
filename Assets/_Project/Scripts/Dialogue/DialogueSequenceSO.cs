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
        [SerializeField] private List<DialogueLine> _lines = new List<DialogueLine>();

        public string DialogueId => _dialogueId;
        public double TriggerCash => _triggerCash;
        public IReadOnlyList<DialogueLine> Lines => _lines;
    }
}
