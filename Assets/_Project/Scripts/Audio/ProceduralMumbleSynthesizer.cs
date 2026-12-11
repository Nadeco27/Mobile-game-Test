using System;
using System.Collections.Generic;
using StudioClock.Data;
using UnityEngine;
using UnityEngine.Audio;

namespace StudioClock.Audio
{
    /// <summary>
    /// Bakes tiny vowel clips per profile and plays them through a small source pool.
    /// Baking keeps mobile CPU flat; playback only bends pitch and volume.
    /// </summary>
    public sealed class ProceduralMumbleSynthesizer : MonoBehaviour
    {
        private const int SampleRate = 22050;
        private const int ClipLengthSamples = 4410; // 0.2 s keeps four voices under 1 MB.
        private const int GlottalTableSize = 2048;
        private const int GlottalHarmonics = 48;
        private const float AttackSeconds = 0.015f;
        private const float ReleaseSeconds = 0.06f;
        private const float PeakLevel = 0.85f;

        [SerializeField, Range(0f, 1f)] private float _masterVolume = 0.7f;
        [SerializeField, Range(1, 8)] private int _voicePoolSize = 4;
        [SerializeField] private AudioMixerGroup _voiceMixerGroup;
        [SerializeField] private AudioMixerGroup _sfxMixerGroup;

        private AudioSource[] _sources;
        private float[] _sourceBasePitch;
        private bool[] _sourceIsVoice;
        private int _nextSource;
        private float _wobblePhase;
        private uint _noiseState = 0x9E3779B9u;

        private CharacterVoiceProfileSO _profile;
        private readonly Dictionary<int, AudioClip[]> _clipCache = new Dictionary<int, AudioClip[]>();
        private float[] _glottalTable;

        public float MasterVolume
        {
            get => _masterVolume;
            set => _masterVolume = Mathf.Clamp01(value);
        }

        private void Awake()
        {
            // Awake is skipped for editor previews, so pool creation also happens lazily.
            EnsurePool();
        }

        private void Update()
        {
            if (_profile == null || _profile.WobbleDepth <= 0f || _profile.WobbleRateHz <= 0f)
            {
                return;
            }

            _wobblePhase += Time.unscaledDeltaTime * _profile.WobbleRateHz * Mathf.PI * 2f;
            float wobble = 1f + Mathf.Sin(_wobblePhase) * _profile.WobbleDepth;

            for (int index = 0; index < _sources.Length; index++)
            {
                AudioSource source = _sources[index];
                if (_sourceIsVoice[index] && source != null && source.isPlaying)
                {
                    source.pitch = _sourceBasePitch[index] * wobble;
                }
            }
        }

        public void SetProfile(CharacterVoiceProfileSO profile)
        {
            _profile = profile;
        }

        public void Prewarm(CharacterVoiceProfileSO profile)
        {
            if (profile == null)
            {
                return;
            }

            for (int index = 0; index < 6; index++)
            {
                GetVowelClip(profile, (MumbleVowel)index);
            }
        }

        public void PlayVowel(MumbleVowel vowel, float pitchMultiplier, float volumeMultiplier)
        {
            CharacterVoiceProfileSO profile = _profile;
            if (profile == null)
            {
                return;
            }

            AudioClip clip = GetVowelClip(profile, vowel);
            if (clip == null)
            {
                return;
            }

            float jitter = 1f + (NextNoise() - 0.5f) * 2f * profile.PitchJitter;
            float pitch = Mathf.Clamp(pitchMultiplier * jitter, 0.6f, 1.6f);
            PlayClip(clip, pitch, Mathf.Clamp01(volumeMultiplier), true);
        }

        public void PlaySfx(CharacterVoiceProfileSO profile, string trigger)
        {
            if (profile == null || string.IsNullOrEmpty(trigger))
            {
                return;
            }

            if (profile.TryGetSfx(trigger, out AudioClip clip, out float volume) && clip != null)
            {
                PlayClip(clip, 1f, volume, false);
            }
        }

        public void StopAll()
        {
            if (_sources == null)
            {
                return;
            }

            foreach (AudioSource source in _sources)
            {
                if (source != null)
                {
                    source.Stop();
                }
            }
        }

        /// <summary>Editor preview: one clip that runs through all six vowels.</summary>
        public AudioClip BuildPreviewClip(CharacterVoiceProfileSO profile)
        {
            if (profile == null)
            {
                return null;
            }

            int gapSamples = Mathf.RoundToInt(SampleRate * 0.05f);
            int totalSamples = 6 * (ClipLengthSamples + gapSamples);
            float[] montage = new float[totalSamples];
            float[] buffer = new float[ClipLengthSamples];
            int offset = 0;

            for (int index = 0; index < 6; index++)
            {
                AudioClip clip = GetVowelClip(profile, (MumbleVowel)index);
                if (clip == null || !clip.GetData(buffer, 0))
                {
                    continue;
                }

                Array.Copy(buffer, 0, montage, offset, buffer.Length);
                offset += buffer.Length + gapSamples;
            }

            AudioClip preview = AudioClip.Create($"mumble_preview_{profile.CharacterId}", totalSamples, 1, SampleRate, false);
            preview.SetData(montage, 0);
            return preview;
        }

        private AudioClip GetVowelClip(CharacterVoiceProfileSO profile, MumbleVowel vowel)
        {
            int key = profile.GetInstanceID();
            if (!_clipCache.TryGetValue(key, out AudioClip[] clips) || clips == null)
            {
                clips = new AudioClip[6];
                _clipCache[key] = clips;
            }

            int index = (int)vowel;
            if (clips[index] == null)
            {
                clips[index] = BakeVowelClip(profile, vowel);
            }

            return clips[index];
        }

        private AudioClip BakeVowelClip(CharacterVoiceProfileSO profile, MumbleVowel vowel)
        {
            FormantTarget target = VowelFormantTable.Get(vowel);
            ResolveFormants(profile, vowel, target, out float f1, out float f2, out float f3, out float vowelGain);

            float scale = profile.FormantScale;
            float openness = Mathf.InverseLerp(0.3f, 1.2f, profile.MouthOpenness);
            float gainScale = Mathf.Lerp(0.6f, 1.05f, openness);
            float qScale = Mathf.Lerp(0.8f, 1.15f, openness);

            Biquad f1Filter = Biquad.BandPass(f1 * scale, VowelFormantTable.F1Q * qScale, SampleRate);
            Biquad f2Filter = Biquad.BandPass(f2 * scale, VowelFormantTable.F2Q * qScale, SampleRate);
            Biquad f3Filter = Biquad.BandPass(f3 * scale, VowelFormantTable.F3Q * qScale, SampleRate);

            float[] glottalTable = GetGlottalTable();
            float[] samples = new float[ClipLengthSamples];
            System.Random noise = new System.Random(profile.GetInstanceID() ^ ((int)vowel * 7919));
            float lengthSeconds = ClipLengthSamples / (float)SampleRate;
            float phase = 0f;

            for (int index = 0; index < ClipLengthSamples; index++)
            {
                float time = index / (float)SampleRate;
                phase += profile.BasePitchHz / SampleRate;
                if (phase >= 1f)
                {
                    phase -= 1f;
                }

                float glottal = glottalTable[(int)(phase * (GlottalTableSize - 1))];
                float breath = ((float)noise.NextDouble() * 2f - 1f) * profile.Breathiness * 0.6f;
                float source = glottal * (1f - profile.Breathiness * 0.5f) + breath;

                float filtered =
                    f1Filter.Process(source) * VowelFormantTable.F1Gain +
                    f2Filter.Process(source) * VowelFormantTable.F2Gain +
                    f3Filter.Process(source) * VowelFormantTable.F3Gain;

                samples[index] = filtered * Envelope(time, lengthSeconds) * gainScale * vowelGain;
            }

            Normalize(samples, PeakLevel);

            AudioClip clip = AudioClip.Create($"mumble_{profile.CharacterId}_{vowel}", ClipLengthSamples, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static void ResolveFormants(
            CharacterVoiceProfileSO profile,
            MumbleVowel vowel,
            FormantTarget fallback,
            out float f1,
            out float f2,
            out float f3,
            out float gain)
        {
            f1 = fallback.F1Hz;
            f2 = fallback.F2Hz;
            f3 = fallback.F3Hz;
            gain = 1f;

            IReadOnlyList<VowelFormantOverride> overrides = profile.VowelOverrides;
            if (overrides == null)
            {
                return;
            }

            foreach (VowelFormantOverride entry in overrides)
            {
                if (entry == null || entry.Vowel != vowel)
                {
                    continue;
                }

                f1 = entry.F1Hz;
                f2 = entry.F2Hz;
                f3 = entry.F3Hz;
                gain = entry.Gain;
                return;
            }
        }

        private static float Envelope(float time, float lengthSeconds)
        {
            float attack = Mathf.Clamp01(time / AttackSeconds);
            attack = attack * attack * (3f - 2f * attack);

            float release = Mathf.Clamp01((lengthSeconds - time) / ReleaseSeconds);
            release = release * release * (3f - 2f * release);

            float sustain = Mathf.Lerp(1f, 0.82f, time / lengthSeconds);
            return attack * release * sustain;
        }

        private static void Normalize(float[] samples, float peakTarget)
        {
            float peak = 0f;
            foreach (float sample in samples)
            {
                peak = Mathf.Max(peak, Mathf.Abs(sample));
            }

            if (peak <= 0.0001f)
            {
                return;
            }

            float gain = peakTarget / peak;
            for (int index = 0; index < samples.Length; index++)
            {
                samples[index] *= gain;
            }
        }

        private float[] GetGlottalTable()
        {
            if (_glottalTable != null)
            {
                return _glottalTable;
            }

            float[] table = new float[GlottalTableSize];
            float peak = 0f;

            for (int index = 0; index < GlottalTableSize; index++)
            {
                float angle = index * Mathf.PI * 2f / GlottalTableSize;
                float value = 0f;

                for (int harmonic = 1; harmonic <= GlottalHarmonics; harmonic++)
                {
                    value += Mathf.Sin(angle * harmonic) / harmonic;
                }

                table[index] = value;
                peak = Mathf.Max(peak, Mathf.Abs(value));
            }

            if (peak > 0.0001f)
            {
                for (int index = 0; index < GlottalTableSize; index++)
                {
                    table[index] /= peak;
                }
            }

            _glottalTable = table;
            return table;
        }

        private void EnsurePool()
        {
            if (_sources != null)
            {
                return;
            }

            int poolSize = Mathf.Clamp(_voicePoolSize, 1, 8);
            _sources = new AudioSource[poolSize];
            _sourceBasePitch = new float[poolSize];
            _sourceIsVoice = new bool[poolSize];

            for (int index = 0; index < poolSize; index++)
            {
                GameObject sourceObject = new GameObject($"VoiceSource{index}");
                sourceObject.transform.SetParent(transform, false);

                AudioSource source = sourceObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = false;
                source.spatialBlend = 0f;
                source.priority = 64;
                _sources[index] = source;
                _sourceBasePitch[index] = 1f;
            }
        }

        private void PlayClip(AudioClip clip, float pitch, float volume, bool isVoice)
        {
            EnsurePool();
            if (_sources == null || _sources.Length == 0)
            {
                return;
            }

            int index = _nextSource;
            _nextSource = (_nextSource + 1) % _sources.Length;

            AudioSource source = _sources[index];
            source.Stop();
            source.outputAudioMixerGroup = isVoice ? _voiceMixerGroup : _sfxMixerGroup;
            source.clip = clip;
            source.pitch = pitch;
            source.volume = Mathf.Clamp01(volume) * _masterVolume;
            source.Play();

            _sourceBasePitch[index] = pitch;
            _sourceIsVoice[index] = isVoice;
        }

        private float NextNoise()
        {
            unchecked
            {
                _noiseState = _noiseState * 1664525u + 1013904223u;
                return (_noiseState >> 8) / 16777216f;
            }
        }

        /// <summary>Direct Form I bandpass; three of these approximate the vocal tract.</summary>
        private struct Biquad
        {
            private float _b0;
            private float _b1;
            private float _b2;
            private float _a1;
            private float _a2;
            private float _x1;
            private float _x2;
            private float _y1;
            private float _y2;

            public static Biquad BandPass(float frequency, float q, int sampleRate)
            {
                float w0 = 2f * Mathf.PI * Mathf.Clamp(frequency, 20f, sampleRate * 0.45f) / sampleRate;
                float alpha = Mathf.Sin(w0) / (2f * Mathf.Max(0.1f, q));
                float a0 = 1f + alpha;

                return new Biquad
                {
                    _b0 = alpha / a0,
                    _b1 = 0f,
                    _b2 = -alpha / a0,
                    _a1 = -2f * Mathf.Cos(w0) / a0,
                    _a2 = (1f - alpha) / a0
                };
            }

            public float Process(float input)
            {
                float output = _b0 * input + _b1 * _x1 + _b2 * _x2 - _a1 * _y1 - _a2 * _y2;
                _x2 = _x1;
                _x1 = input;
                _y2 = _y1;
                _y1 = output;
                return output;
            }
        }
    }
}
