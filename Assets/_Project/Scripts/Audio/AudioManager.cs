using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace StudioClock.Audio
{
    public enum SoundChannel
    {
        Music,
        Sfx,
        VoiceOver
    }

    /// <summary>
    /// One authored sound. Every clip the game can play lives here with its channel, level,
    /// looping flag and optional pitch randomization.
    /// </summary>
    [Serializable]
    public sealed class SoundEntry
    {
        [SerializeField] private string _id = "sound_id";
        [SerializeField] private List<AudioClip> _clips = new List<AudioClip>();
        [SerializeField] private SoundChannel _channel = SoundChannel.Sfx;
        [SerializeField, Range(0f, 1f)] private float _volume = 1f;
        [SerializeField] private bool _loop;
        [SerializeField] private bool _randomizePitch;
        [Tooltip("Pitch range: 0 = none, 0.5 = +/-0.5, 1 = +/-1.")]
        [SerializeField, Range(0f, 1f)] private float _pitchRandomization;

        public string Id => _id;
        public SoundChannel Channel => _channel;
        public float Volume => _volume;
        public bool Loop => _loop;
        public int ClipCount => _clips != null ? _clips.Count : 0;

        public AudioClip GetClipAt(int index)
        {
            if (_clips == null || index < 0 || index >= _clips.Count)
            {
                return null;
            }

            return _clips[index];
        }

        public AudioClip GetClip()
        {
            if (_clips == null || _clips.Count == 0)
            {
                return null;
            }

            AudioClip clip = _clips[UnityEngine.Random.Range(0, _clips.Count)];
            return clip != null ? clip : null;
        }

        public float ResolvePitch()
        {
            if (!_randomizePitch)
            {
                return 1f;
            }

            float offset = UnityEngine.Random.Range(-1f, 1f) * _pitchRandomization;
            return Mathf.Clamp(1f + offset, 0.1f, 3f);
        }
    }

    /// <summary>
    /// Central sound bus. Audio is routed through Master/Music/SFX/Voice mixer groups, and any
    /// script can fire a sound by id with one line: <c>AudioManager.Play("id");</c>
    /// </summary>
    public sealed class AudioManager : MonoBehaviour
    {
        private const string MasterParameter = "MasterVolume";
        private const string MusicParameter = "MusicVolume";
        private const string SfxParameter = "SFXVolume";
        private const string VoiceParameter = "VoiceVolume";
        private const float MuteDecibels = -80f;

        // Measured with ffmpeg (RMS/peak) and rebalanced so no shipped clip sits far from the mix:
        // music was ~7 dB hotter than the UI clicks and plays continuously, while the paper and
        // signature clips were 14-24 dB below everything else. Positive offsets are applied to the
        // sample data because AudioSource.volume cannot exceed 1; the peaks leave headroom for it.
        private static readonly Dictionary<string, float> MixOffsetsDb =
            new Dictionary<string, float>(StringComparer.Ordinal)
            {
                { "music", -7f },
                { "button_click", 0f },
                { "clock_hit", -3f },
                { "event_play", 1.5f },
                { "gain_reward", -2f },
                { "paper_slide", 14f },
                { "pickup_bank_reward", -1.5f },
                { "reward_idle", 0f },
                { "sign_paper", 24f },
                { "upgrade_purchase", 0f }
            };

        private static readonly Dictionary<string, float> MixGains =
            new Dictionary<string, float>(StringComparer.Ordinal);

        private readonly Dictionary<AudioClip, AudioClip> _boostedClips =
            new Dictionary<AudioClip, AudioClip>();

        [Header("Mixer")]
        [SerializeField] private AudioMixer _mixer;
        [SerializeField] private AudioMixerGroup _musicGroup;
        [SerializeField] private AudioMixerGroup _sfxGroup;
        [SerializeField] private AudioMixerGroup _voiceGroup;

        [Header("Sounds")]
        [SerializeField] private List<SoundEntry> _sounds = new List<SoundEntry>();

        [Header("Music")]
        [Tooltip("Music entry played on launch. Clips play in list order, then repeat.")]
        [SerializeField] private string _autoPlayMusicId = "music";

        [Header("Voices")]
        [SerializeField, Range(1, 16)] private int _sfxVoices = 8;
        [SerializeField, Range(1, 8)] private int _voiceVoices = 4;

        private static AudioManager _instance;

        private readonly Dictionary<string, SoundEntry> _lookup =
            new Dictionary<string, SoundEntry>(StringComparer.Ordinal);
        private readonly HashSet<string> _missingReported = new HashSet<string>(StringComparer.Ordinal);

        private AudioSource _musicSource;
        private readonly List<AudioClip> _musicQueue = new List<AudioClip>();
        private SoundEntry _musicEntry;
        private int _musicIndex;
        private float _musicVolumeScale = 1f;
        private bool _musicPlaylistActive;
        private AudioSource[] _sfxSources;
        private AudioSource[] _voiceSources;
        private int _nextSfx;
        private int _nextVoice;

        private float _masterVolume = 0.5f;
        private float _musicVolume = 0.5f;
        private float _sfxVolume = 0.5f;
        private float _voiceVolume = 0.5f;

        public static AudioManager Instance => _instance;
        public IReadOnlyList<SoundEntry> Sounds => _sounds;

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
            BuildLookup();
            BuildSources();

            // Mixer defaults are 0 dB; trim to the half-volume defaults before anything plays.
            ApplyVolumes(_masterVolume, _musicVolume, _sfxVolume, _voiceVolume);
        }

        private void Start()
        {
            if (!string.IsNullOrEmpty(_autoPlayMusicId))
            {
                PlaySound(_autoPlayMusicId);
            }
        }

        private void Update()
        {
            if (!_musicPlaylistActive || _musicSource == null ||
                _musicSource.isPlaying || _musicQueue.Count == 0)
            {
                return;
            }

            _musicIndex = (_musicIndex + 1) % _musicQueue.Count;
            PlayMusicClip();
        }

        private void OnDestroy()
        {
            foreach (AudioClip copy in _boostedClips.Values)
            {
                if (copy != null)
                {
                    Destroy(copy);
                }
            }

            _boostedClips.Clear();

            if (_instance == this)
            {
                _instance = null;
            }
        }

        /// <summary>One-line play from any script. Returns false when the id is unknown.</summary>
        public static bool Play(string id, float volumeScale = 1f, float pitchScale = 1f)
        {
            AudioManager manager = _instance;
            if (manager == null)
            {
                manager = UnityEngine.Object.FindFirstObjectByType<AudioManager>(
                    FindObjectsInactive.Include);
            }

            return manager != null && manager.PlaySound(id, volumeScale, pitchScale);
        }

        public bool PlaySound(string id, float volumeScale = 1f, float pitchScale = 1f)
        {
            if (string.IsNullOrEmpty(id) || !_lookup.TryGetValue(id, out SoundEntry entry) || entry == null)
            {
                ReportMissing(id);
                return false;
            }

            if (entry.Channel == SoundChannel.Music)
            {
                return PlayMusic(entry, volumeScale);
            }

            AudioClip clip = GetPlayableClip(entry);
            if (clip == null)
            {
                Debug.LogWarning($"[AudioManager] Sound '{id}' has no clip assigned.", this);
                return false;
            }

            AudioSource source = TakeSource(entry.Channel);
            if (source == null)
            {
                return false;
            }

            source.Stop();
            source.outputAudioMixerGroup =
                entry.Channel == SoundChannel.VoiceOver ? _voiceGroup : _sfxGroup;
            source.clip = clip;
            source.loop = entry.Loop;
            source.pitch = Mathf.Clamp(
                entry.ResolvePitch() * Mathf.Clamp(pitchScale, 0.1f, 3f),
                0.1f,
                3f);
            source.volume = ResolveVolume(entry, volumeScale);
            source.Play();
            return true;
        }

        public void StopMusic()
        {
            _musicPlaylistActive = false;
            _musicQueue.Clear();
            _musicEntry = null;
            _musicIndex = 0;

            if (_musicSource != null)
            {
                _musicSource.Stop();
            }
        }

        public void StopAll()
        {
            StopMusic();
            StopSources(_sfxSources);
            StopSources(_voiceSources);
        }

        public void ApplyVolumes(float master, float music, float sfx, float voice)
        {
            SetMasterVolume(master);
            SetMusicVolume(music);
            SetSfxVolume(sfx);
            SetVoiceVolume(voice);
        }

        public void SetMasterVolume(float value)
        {
            _masterVolume = Mathf.Clamp01(value);
            SetMixerVolume(MasterParameter, _masterVolume);
        }

        public void SetMusicVolume(float value)
        {
            _musicVolume = Mathf.Clamp01(value);
            SetMixerVolume(MusicParameter, _musicVolume);
        }

        public void SetSfxVolume(float value)
        {
            _sfxVolume = Mathf.Clamp01(value);
            SetMixerVolume(SfxParameter, _sfxVolume);
        }

        public void SetVoiceVolume(float value)
        {
            _voiceVolume = Mathf.Clamp01(value);
            SetMixerVolume(VoiceParameter, _voiceVolume);
        }

        private bool PlayMusic(SoundEntry entry, float volumeScale)
        {
            if (_musicSource == null || entry.ClipCount == 0)
            {
                return false;
            }

            if (_musicPlaylistActive && _musicEntry == entry && _musicSource.isPlaying)
            {
                return true;
            }

            _musicQueue.Clear();
            for (int index = 0; index < entry.ClipCount; index++)
            {
                AudioClip clip = entry.GetClipAt(index);
                if (clip != null)
                {
                    _musicQueue.Add(clip);
                }
            }

            if (_musicQueue.Count == 0)
            {
                return false;
            }

            _musicEntry = entry;
            _musicIndex = 0;
            _musicVolumeScale = volumeScale;
            PlayMusicClip();
            return true;
        }

        private void PlayMusicClip()
        {
            if (_musicSource == null || _musicQueue.Count == 0)
            {
                return;
            }

            _musicSource.Stop();
            _musicSource.outputAudioMixerGroup = _musicGroup;
            _musicSource.clip = _musicQueue[_musicIndex];
            // A single-track entry keeps a seamless engine loop; playlists advance in Update.
            _musicSource.loop = _musicQueue.Count == 1;
            _musicSource.pitch = _musicEntry != null ? _musicEntry.ResolvePitch() : 1f;
            _musicSource.volume = _musicEntry != null
                ? ResolveVolume(_musicEntry, _musicVolumeScale)
                : 1f;
            _musicSource.Play();
            _musicPlaylistActive = true;
        }

        private void BuildLookup()
        {
            _lookup.Clear();
            foreach (SoundEntry entry in _sounds)
            {
                if (entry == null || string.IsNullOrEmpty(entry.Id))
                {
                    continue;
                }

                if (_lookup.ContainsKey(entry.Id))
                {
                    Debug.LogWarning($"[AudioManager] Duplicate sound id '{entry.Id}'.", this);
                    continue;
                }

                _lookup.Add(entry.Id, entry);
            }
        }

        private void BuildSources()
        {
            _musicSource = CreateSource("MusicSource");
            _musicSource.loop = true;
            _sfxSources = CreatePool("SfxVoice", Mathf.Max(1, _sfxVoices));
            _voiceSources = CreatePool("Voice", Mathf.Max(1, _voiceVoices));
        }

        private AudioSource[] CreatePool(string prefix, int count)
        {
            AudioSource[] pool = new AudioSource[count];
            for (int index = 0; index < count; index++)
            {
                pool[index] = CreateSource($"{prefix}{index}");
            }

            return pool;
        }

        private AudioSource CreateSource(string sourceName)
        {
            GameObject sourceObject = new GameObject(sourceName);
            sourceObject.transform.SetParent(transform, false);

            AudioSource source = sourceObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            return source;
        }

        private AudioSource TakeSource(SoundChannel channel)
        {
            if (channel == SoundChannel.VoiceOver)
            {
                return TakeFromPool(_voiceSources, ref _nextVoice);
            }

            return TakeFromPool(_sfxSources, ref _nextSfx);
        }

        private static AudioSource TakeFromPool(AudioSource[] pool, ref int next)
        {
            if (pool == null || pool.Length == 0)
            {
                return null;
            }

            AudioSource source = pool[next];
            next = (next + 1) % pool.Length;
            return source;
        }

        private float ResolveVolume(SoundEntry entry, float volumeScale)
        {
            float channelScale = _mixer != null
                ? 1f
                : _masterVolume * GetChannelVolume(entry.Channel);
            return Mathf.Clamp01(
                entry.Volume * Mathf.Clamp01(volumeScale) * channelScale * GetMixGain(entry.Id));
        }

        /// <summary>
        /// Linear trim for the attenuation side of the mix. Clips with a positive offset are
        /// boosted in <see cref="GetPlayableClip"/> instead, since volume stops at 1.
        /// </summary>
        private static float GetMixGain(string id)
        {
            float offset = GetMixOffsetDb(id);
            if (offset >= 0f)
            {
                return 1f;
            }

            if (MixGains.TryGetValue(id, out float cached))
            {
                return cached;
            }

            float gain = Mathf.Pow(10f, offset / 20f);
            MixGains[id] = gain;
            return gain;
        }

        private static float GetMixOffsetDb(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return 0f;
            }

            return MixOffsetsDb.TryGetValue(id, out float decibels) ? decibels : 0f;
        }

        /// <summary>
        /// Returns the authored clip, or a one-time boosted copy for entries the mix has to lift
        /// above unity. Copies live for the manager's lifetime and are released in OnDestroy.
        /// </summary>
        private AudioClip GetPlayableClip(SoundEntry entry)
        {
            AudioClip clip = entry.GetClip();
            float offset = GetMixOffsetDb(entry.Id);
            if (clip == null || offset <= 0f)
            {
                return clip;
            }

            if (_boostedClips.TryGetValue(clip, out AudioClip boosted))
            {
                return boosted;
            }

            float[] samples = new float[clip.samples * clip.channels];
            if (!clip.GetData(samples, 0))
            {
                // Compressed or streaming clips cannot be rewritten; play the original.
                return clip;
            }

            float gain = Mathf.Pow(10f, offset / 20f);
            for (int index = 0; index < samples.Length; index++)
            {
                samples[index] = Mathf.Clamp(samples[index] * gain, -1f, 1f);
            }

            AudioClip copy = AudioClip.Create(
                clip.name + " (mix)",
                clip.samples,
                clip.channels,
                clip.frequency,
                false);
            copy.SetData(samples, 0);
            _boostedClips[clip] = copy;
            return copy;
        }

        private float GetChannelVolume(SoundChannel channel)
        {
            return channel switch
            {
                SoundChannel.Music => _musicVolume,
                SoundChannel.VoiceOver => _voiceVolume,
                _ => _sfxVolume
            };
        }

        private void SetMixerVolume(string parameter, float linear)
        {
            if (_mixer == null)
            {
                return;
            }

            float decibels = linear <= 0.0001f
                ? MuteDecibels
                : Mathf.Log10(linear) * 20f;
            _mixer.SetFloat(parameter, decibels);
        }

        private void ReportMissing(string id)
        {
            if (string.IsNullOrEmpty(id) || !_missingReported.Add(id))
            {
                return;
            }

            Debug.LogWarning($"[AudioManager] Unknown sound id '{id}'.", this);
        }

        private static void StopSources(AudioSource[] sources)
        {
            if (sources == null)
            {
                return;
            }

            foreach (AudioSource source in sources)
            {
                if (source != null)
                {
                    source.Stop();
                }
            }
        }
    }
}
