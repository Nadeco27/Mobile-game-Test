using System.Collections.Generic;
using StudioClock.Audio;
using UnityEngine;

namespace StudioClock.Data
{
    /// <summary>
    /// Inspector-tunable voice. The same asset must be reused by every line the speaker says.
    /// </summary>
    [CreateAssetMenu(fileName = "Voice_New", menuName = "StudioClock/Character Voice Profile")]
    public sealed class CharacterVoiceProfileSO : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string _characterId = "voice_default";
        [SerializeField] private string _characterName = "Elias Vane";
        [SerializeField] private Sprite _portrait;

        [Header("Vocal Folds (source)")]
        [SerializeField, Range(60f, 400f)] private float _basePitchHz = 140f;
        [SerializeField, Range(0f, 1f)] private float _breathiness = 0.15f;
        [SerializeField, Range(0f, 0.1f)] private float _pitchJitter = 0.03f;

        [Header("Vocal Tract (formant filter)")]
        [SerializeField, Range(0.6f, 1.5f)] private float _formantScale = 1f;
        [SerializeField, Range(0.3f, 1.2f)] private float _mouthOpenness = 0.95f;

        [Header("Age and cadence")]
        [SerializeField, Range(0f, 6f)] private float _wobbleRateHz;
        [SerializeField, Range(0f, 0.06f)] private float _wobbleDepth;
        [SerializeField, Range(0.5f, 2f)] private float _speakingSpeedMultiplier = 1f;

        [Header("Vowel overrides")]
        [SerializeField] private List<VowelFormantOverride> _vowelOverrides = new List<VowelFormantOverride>();

        [Header("Inline SFX")]
        [SerializeField] private List<InlineSfxEntry> _inlineSfx = new List<InlineSfxEntry>();

        public string CharacterId => _characterId;
        public string CharacterName => _characterName;
        public Sprite Portrait => _portrait;
        public float BasePitchHz => _basePitchHz;
        public float Breathiness => _breathiness;
        public float PitchJitter => _pitchJitter;
        public float FormantScale => _formantScale;
        public float MouthOpenness => _mouthOpenness;
        public float WobbleRateHz => _wobbleRateHz;
        public float WobbleDepth => _wobbleDepth;
        public float SpeakingSpeedMultiplier => _speakingSpeedMultiplier;
        public IReadOnlyList<VowelFormantOverride> VowelOverrides => _vowelOverrides;
        public IReadOnlyList<InlineSfxEntry> InlineSfx => _inlineSfx;

        public bool TryGetSfx(string trigger, out AudioClip clip, out float volume)
        {
            clip = null;
            volume = 0.8f;

            if (string.IsNullOrEmpty(trigger))
            {
                return false;
            }

            foreach (InlineSfxEntry entry in _inlineSfx)
            {
                if (entry == null || entry.Clip == null || string.IsNullOrEmpty(entry.Trigger))
                {
                    continue;
                }

                if (string.Equals(entry.Trigger, trigger, System.StringComparison.OrdinalIgnoreCase))
                {
                    clip = entry.Clip;
                    volume = entry.Volume;
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Auditions the voice without entering Play mode. Builds a throwaway montage clip.
        /// </summary>
        [ContextMenu("Test Voice Sample")]
        public void TestVoiceSample()
        {
            GameObject host = new GameObject("VoicePreviewHost");
            host.hideFlags = HideFlags.HideAndDontSave;

            ProceduralMumbleSynthesizer synthesizer = host.AddComponent<ProceduralMumbleSynthesizer>();
            AudioClip clip = synthesizer.BuildPreviewClip(this);
            if (clip != null)
            {
                AudioSource.PlayClipAtPoint(clip, Vector3.zero, 0.9f);
            }

            Object.DestroyImmediate(host);
        }
    }
}
