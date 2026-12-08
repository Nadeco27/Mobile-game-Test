using System;
using EasyTextEffects;
using StudioClock.Audio;
using StudioClock.Dialogue;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace StudioClock.UI
{
    /// <summary>
    /// Full-screen dialogue overlay. Owns the typewriter and turns taps into advance requests.
    /// Its stretched background doubles as the input blocker so the shop stays inert mid-conversation.
    /// </summary>
    public sealed class DialogueView : MonoBehaviour, IPointerClickHandler
    {
        // Punctuation reads as a beat, not a stutter, so it holds the next character longer.
        private const float PunctuationDelayScale = 4f;

        [SerializeField] private TMP_Text _speakerText;
        [SerializeField] private TMP_Text _bodyText;
        [SerializeField] private GameObject _continueIndicator;
        [SerializeField] private float _characterDelaySeconds = 0.03f;
        [SerializeField] private TextEffect _textEffect;
        [SerializeField] private MumbleDialogueController _voice;

        private ParsedDialogue _parsedLine;
        private int _characterCount;
        private int _visibleCharacters;
        private float _characterTimer;
        private bool _isTyping;

        public event Action AdvanceRequested;

        public bool IsTyping => _isTyping;

        private void OnEnable()
        {
            ResetTypingState();
        }

        public void Show()
        {
            gameObject.SetActive(true);
        }

        public void Hide()
        {
            ResetTypingState();
            gameObject.SetActive(false);
        }

        public void PlayLine(DialogueLine line)
        {
            if (line == null || _bodyText == null || _speakerText == null)
            {
                return;
            }

            _speakerText.text = line.Speaker;

            // The voice track returns the same line with inline SFX tokens removed.
            string displayText = line.Text ?? string.Empty;
            if (_voice != null)
            {
                _parsedLine = _voice.Prepare(line.Speaker, line.Text);
                displayText = _parsedLine.DisplayText;
            }
            else
            {
                _parsedLine = null;
            }

            _bodyText.text = displayText;

            // Parse the whole line once so the reveal can index characters of any length.
            _bodyText.maxVisibleCharacters = int.MaxValue;
            _bodyText.ForceMeshUpdate();

            // Link tags are parsed from the finished line; the package starts their animations here.
            if (_textEffect != null)
            {
                _textEffect.Refresh();
            }

            _characterCount = _bodyText.textInfo.characterCount;
            _visibleCharacters = 0;
            _characterTimer = 0f;
            _bodyText.maxVisibleCharacters = 0;
            _isTyping = _characterCount > 0;
            SetContinueVisible(!_isTyping);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left)
            {
                return;
            }

            // First tap finishes the line, the next one moves on: standard mobile dialogue feel.
            if (_isTyping)
            {
                CompleteTyping();
                return;
            }

            AdvanceRequested?.Invoke();
        }

        private void Update()
        {
            if (!_isTyping)
            {
                return;
            }

            AdvanceTyping(Time.unscaledDeltaTime);
        }

        private void AdvanceTyping(float deltaTime)
        {
            _characterTimer -= deltaTime;

            while (_characterTimer <= 0f && _visibleCharacters < _characterCount)
            {
                float delay;

                // Voice lines carry their own per-character timing, so audio and reveal stay in lockstep.
                if (_parsedLine != null && _visibleCharacters < _parsedLine.Steps.Count && _voice != null)
                {
                    ProsodyStep step = _parsedLine.Steps[_visibleCharacters];
                    _voice.SpeakStep(step);
                    delay = step.DelaySeconds;
                }
                else
                {
                    char character = _bodyText.textInfo.characterInfo[_visibleCharacters].character;
                    delay = GetCharacterDelay(character);
                }

                _visibleCharacters++;
                _characterTimer += delay;
            }

            _bodyText.maxVisibleCharacters = _visibleCharacters;

            if (_visibleCharacters >= _characterCount)
            {
                _isTyping = false;
                SetContinueVisible(true);
            }
        }

        private void CompleteTyping()
        {
            _visibleCharacters = _characterCount;
            _bodyText.maxVisibleCharacters = _characterCount;
            _isTyping = false;
            _voice?.StopVoice();
            SetContinueVisible(true);
        }

        private void ResetTypingState()
        {
            _isTyping = false;
            _visibleCharacters = 0;
            _characterCount = 0;
            _parsedLine = null;
            _voice?.StopVoice();

            if (_bodyText != null)
            {
                _bodyText.text = string.Empty;
                _bodyText.maxVisibleCharacters = 0;
            }

            if (_speakerText != null)
            {
                _speakerText.text = string.Empty;
            }

            SetContinueVisible(false);
        }

        private void SetContinueVisible(bool isVisible)
        {
            if (_continueIndicator != null && _continueIndicator.activeSelf != isVisible)
            {
                _continueIndicator.SetActive(isVisible);
            }
        }

        private float GetCharacterDelay(char character)
        {
            return character switch
            {
                '.' or '!' or '?' or ':' or ';' or ',' => _characterDelaySeconds * PunctuationDelayScale,
                _ => _characterDelaySeconds
            };
        }
    }
}
