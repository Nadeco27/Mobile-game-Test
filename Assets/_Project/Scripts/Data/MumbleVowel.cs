using System;
using UnityEngine;

namespace StudioClock.Data
{
    /// <summary>Vowel targets the mumble synth can shape a vocal tract around.</summary>
    public enum MumbleVowel
    {
        A,
        E,
        EE,
        O,
        OO,
        U
    }

    /// <summary>Per-character formant tweak; an empty list keeps the shared adult table.</summary>
    [Serializable]
    public sealed class VowelFormantOverride
    {
        [SerializeField] private MumbleVowel _vowel;
        [SerializeField] private float _f1Hz = 700f;
        [SerializeField] private float _f2Hz = 1100f;
        [SerializeField] private float _f3Hz = 2400f;
        [SerializeField, Range(0.2f, 2f)] private float _gain = 1f;

        public MumbleVowel Vowel => _vowel;
        public float F1Hz => _f1Hz;
        public float F2Hz => _f2Hz;
        public float F3Hz => _f3Hz;
        public float Gain => _gain;
    }

    /// <summary>Token such as "{purr}" that plays a clip instead of a syllable.</summary>
    [Serializable]
    public sealed class InlineSfxEntry
    {
        [SerializeField] private string _trigger = "{purr}";
        [SerializeField] private AudioClip _clip;
        [SerializeField, Range(0f, 2f)] private float _volume = 0.8f;

        public string Trigger => _trigger;
        public AudioClip Clip => _clip;
        public float Volume => _volume;
    }
}
