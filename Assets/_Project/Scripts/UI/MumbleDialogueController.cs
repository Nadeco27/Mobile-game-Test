using System;
using StudioClock.Audio;
using StudioClock.Data;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace StudioClock.UI
{
    /// <summary>
    /// Voice track for dialogue. Two roles live here:
    /// <see cref="Prepare"/> plus <see cref="SpeakStep"/> let the story overlay own its own typewriter,
    /// while <see cref="PlayDialogue(string,string)"/> keeps the self-typing test harness working.
    /// </summary>
    public sealed class MumbleDialogueController : MonoBehaviour, IPointerClickHandler
    {
        [SerializeField] private ProceduralMumbleSynthesizer _synthesizer;
        [SerializeField] private SpeakerVoiceRegistrySO _voiceRegistry;
        [SerializeField] private CharacterVoiceProfileSO _fallbackProfile;
        [SerializeField] private TMP_Text _bodyText;
        [SerializeField] private TMP_Text _speakerText;
        [SerializeField] private float _baseCharacterDelaySeconds = DialogueProsodyParser.BaseCharacterDelaySeconds;

        private ParsedDialogue _dialogue;
        private CharacterVoiceProfileSO _activeProfile;
        private int _visibleCharacters;
        private float _characterTimer;
        private bool _isTyping;

        public bool IsTyping => _isTyping;
        public ParsedDialogue Dialogue => _dialogue;
        public event Action LineCompleted;

        public void Bind(TMP_Text bodyText, TMP_Text speakerText)
        {
            _bodyText = bodyText;
            _speakerText = speakerText;
        }

        /// <summary>Resolves the voice by speaker name so a character always sounds the same.</summary>
        public ParsedDialogue Prepare(string speaker, string text)
        {
            CharacterVoiceProfileSO profile = _voiceRegistry != null ? _voiceRegistry.Resolve(speaker) : null;
            return Prepare(profile != null ? profile : _fallbackProfile, text);
        }

        /// <summary>Parses a line and arms the synthesizer. Does not touch any text widget.</summary>
        public ParsedDialogue Prepare(CharacterVoiceProfileSO speaker, string text)
        {
            CharacterVoiceProfileSO profile = speaker != null ? speaker : _fallbackProfile;
            _activeProfile = profile;
            _synthesizer?.SetProfile(profile);
            _synthesizer?.StopAll();

            _dialogue = DialogueProsodyParser.Parse(
                text,
                profile != null ? profile.SpeakingSpeedMultiplier : 1f,
                profile != null ? profile.PitchJitter : 0f,
                profile != null ? profile.InlineSfx : null);

            return _dialogue;
        }

        /// <summary>Fires the sound for one revealed character. Safe to call when the step is silent.</summary>
        public void SpeakStep(ProsodyStep step)
        {
            if (step.Vowel.HasValue && _synthesizer != null)
            {
                _synthesizer.PlayVowel(step.Vowel.Value, step.PitchMultiplier, step.VolumeMultiplier);
            }

            if (!string.IsNullOrEmpty(step.SfxTrigger))
            {
                _synthesizer?.PlaySfx(_activeProfile, step.SfxTrigger);
            }
        }

        public void StopVoice()
        {
            _synthesizer?.StopAll();
        }

        /// <summary>Self-typing entry point used by the audition harness.</summary>
        public void PlayDialogue(string speaker, string text)
        {
            PlayDialogue(_voiceRegistry != null ? _voiceRegistry.Resolve(speaker) : null, text);
        }

        public void PlayDialogue(CharacterVoiceProfileSO speaker, string text)
        {
            ParsedDialogue parsed = Prepare(speaker, text);

            if (_bodyText == null)
            {
                // The story overlay drives its own typewriter; nothing to reveal here.
                return;
            }

            _bodyText.text = parsed.DisplayText;
            _bodyText.maxVisibleCharacters = int.MaxValue;
            _bodyText.ForceMeshUpdate();

            if (_speakerText != null)
            {
                _speakerText.text = _activeProfile != null ? _activeProfile.CharacterName : string.Empty;
            }

            // Tags are not characters, so parsed steps must line up with TMP's visible glyphs.
            if (_bodyText.textInfo.characterCount != parsed.Steps.Count)
            {
                Debug.LogWarning(
                    $"[Mumble] Parsed {parsed.Steps.Count} steps for {_bodyText.textInfo.characterCount} TMP characters. Audio timing may drift.",
                    this);
            }

            _visibleCharacters = 0;
            _characterTimer = 0f;
            _bodyText.maxVisibleCharacters = 0;
            _isTyping = parsed.Steps.Count > 0;
        }

        public void RequestSkip()
        {
            if (!_isTyping)
            {
                return;
            }

            RevealAll();
        }

        public void Stop()
        {
            _isTyping = false;
            StopVoice();
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
            {
                RequestSkip();
            }
        }

        private void Update()
        {
            if (!_isTyping || _dialogue == null)
            {
                return;
            }

            _characterTimer -= Time.unscaledDeltaTime;
            float delayScale = _baseCharacterDelaySeconds / DialogueProsodyParser.BaseCharacterDelaySeconds;
            int guard = 0;

            while (_characterTimer <= 0f && _visibleCharacters < _dialogue.Steps.Count && guard < 64)
            {
                ProsodyStep step = _dialogue.Steps[_visibleCharacters];
                SpeakStep(step);

                _visibleCharacters++;
                _characterTimer += step.DelaySeconds * delayScale;
                guard++;
            }

            _bodyText.maxVisibleCharacters = _visibleCharacters;

            if (_visibleCharacters >= _dialogue.Steps.Count)
            {
                _isTyping = false;
                LineCompleted?.Invoke();
            }
        }

        private void RevealAll()
        {
            _isTyping = false;
            _visibleCharacters = _dialogue != null ? _dialogue.Steps.Count : 0;

            if (_bodyText != null)
            {
                _bodyText.maxVisibleCharacters = _visibleCharacters;
            }

            StopVoice();
            LineCompleted?.Invoke();
        }

        private void OnDisable()
        {
            Stop();
        }
    }
}
