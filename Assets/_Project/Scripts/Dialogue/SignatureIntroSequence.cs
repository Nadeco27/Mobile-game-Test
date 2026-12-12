using System;
using DG.Tweening;
using StudioClock.Audio;
using UnityEngine;
using UnityEngine.UI;

namespace StudioClock.Dialogue
{
    /// <summary>
    /// Opening beat: the paper is thrown in, the player signs it, then it leaves the screen.
    /// The overlay reuses the dialogue backdrop colour so the hand-off to DialogueView is seamless.
    /// </summary>
    public sealed class SignatureIntroSequence : PreDialogueSequence
    {
        [Header("Scene")]
        [SerializeField] private CanvasGroup _overlayGroup;
        [SerializeField] private RectTransform _paperRect;
        [SerializeField] private Image _signatureImage;
        [SerializeField] private Button _signButton;
        [SerializeField] private CanvasGroup _signHintGroup;

        [Header("Layout")]
        [SerializeField] private Vector2 _restPosition = new Vector2(0f, -20f);

        [Header("Motion")]
        [SerializeField] private float _fadeDuration = 0.22f;
        [SerializeField] private float _dropDuration = 0.62f;
        [SerializeField] private float _dropTilt = 12f;
        [SerializeField] private float _signDuration = 0.38f;
        [SerializeField] private float _signedHold = 0.45f;
        [SerializeField] private float _exitDuration = 0.55f;

        private RectTransform _overlayRect;
        private Sequence _sequence;
        private Tween _hintTween;
        private Action _onComplete;
        private bool _isPlaying;
        private bool _isSigned;

        public override bool IsPlaying => _isPlaying;

        private void Awake()
        {
            _overlayRect = _overlayGroup != null
                ? _overlayGroup.GetComponent<RectTransform>()
                : null;

            if (_signButton != null)
            {
                _signButton.onClick.AddListener(HandleSignTapped);
            }

            SetOverlayVisible(false);
            ResetVisuals();
        }

        private void OnDestroy()
        {
            if (_signButton != null)
            {
                _signButton.onClick.RemoveListener(HandleSignTapped);
            }

            KillTweens();
        }

        public override void Play(Action onComplete)
        {
            if (_overlayGroup == null || _paperRect == null)
            {
                Debug.LogError("[SignatureIntro] Overlay or paper reference is missing.", this);
                onComplete?.Invoke();
                return;
            }

            Stop();
            _onComplete = onComplete;
            _isPlaying = true;
            _isSigned = false;

            ResetVisuals();
            AudioManager.Play("paper_slide");

            // Start transparent but blocking; the first tween fades the backdrop in while the paper drops.
            _overlayGroup.alpha = 0f;
            _overlayGroup.interactable = true;
            _overlayGroup.blocksRaycasts = true;

            // The paper starts fully above the screen and slightly off-centre, like a tossed sheet.
            float travel = GetDropTravel();
            _paperRect.anchoredPosition = _restPosition + new Vector2(-70f, travel);
            _paperRect.localRotation = Quaternion.Euler(0f, 0f, _dropTilt);
            _paperRect.localScale = Vector3.one;

            _sequence = DOTween.Sequence().SetUpdate(true);
            _sequence.Append(_overlayGroup.DOFade(1f, _fadeDuration));
            _sequence.Append(
                _paperRect
                    .DOAnchorPos(_restPosition, _dropDuration)
                    .SetEase(Ease.OutBack, 1.15f));
            _sequence.Join(
                _paperRect
                    .DORotate(Vector3.zero, _dropDuration)
                    .SetEase(Ease.OutCubic));
            _sequence.AppendCallback(EnableSigning);
            _sequence.Append(
                _paperRect.DOPunchScale(new Vector3(0.015f, 0.015f, 0f), 0.18f, 4, 0.5f));
        }

        public override void Stop()
        {
            _isPlaying = false;
            _isSigned = false;
            _onComplete = null;
            KillTweens();
            SetOverlayVisible(false);
        }

        private void EnableSigning()
        {
            if (!_isPlaying || _isSigned)
            {
                return;
            }

            if (_signButton != null)
            {
                _signButton.interactable = true;
            }

            if (_signHintGroup != null)
            {
                _signHintGroup.alpha = 1f;
                _hintTween?.Kill();
                _hintTween = _signHintGroup
                    .DOFade(0.25f, 0.7f)
                    .SetLoops(-1, LoopType.Yoyo)
                    .SetUpdate(true);
            }
        }

        private void HandleSignTapped()
        {
            if (!_isPlaying || _isSigned)
            {
                return;
            }

            _isSigned = true;
            AudioManager.Play("sign_paper");
            if (_signButton != null)
            {
                _signButton.interactable = false;
            }

            _hintTween?.Kill();
            _hintTween = null;
            if (_signHintGroup != null)
            {
                _signHintGroup.DOFade(0f, 0.18f).SetUpdate(true);
            }

            _sequence?.Kill();
            _sequence = DOTween.Sequence().SetUpdate(true);

            if (_signatureImage != null)
            {
                _signatureImage.fillAmount = 0f;
                _sequence.Append(
                    _signatureImage
                        .DOFillAmount(1f, _signDuration)
                        .SetEase(Ease.Linear));
            }

            _sequence.Join(
                _paperRect.DOPunchScale(new Vector3(0.01f, 0.01f, 0f), 0.22f, 4, 0.5f));
            _sequence.AppendInterval(_signedHold);

            float exitY = _restPosition.y + GetDropTravel();
            _sequence.Append(
                _paperRect
                    .DOAnchorPos(new Vector2(_restPosition.x, exitY), _exitDuration)
                    .SetEase(Ease.InCubic));
            _sequence.Join(
                _paperRect
                    .DORotate(new Vector3(0f, 0f, -8f), _exitDuration)
                    .SetEase(Ease.InCubic));
            _sequence.Join(_paperRect.DOScale(0.96f, _exitDuration));
            _sequence.Append(_overlayGroup.DOFade(0f, _fadeDuration));
            _sequence.OnComplete(Finish);
        }

        private void Finish()
        {
            _isPlaying = false;
            _isSigned = false;
            SetOverlayVisible(false);
            ResetVisuals();

            Action callback = _onComplete;
            _onComplete = null;
            callback?.Invoke();
        }

        private void ResetVisuals()
        {
            if (_paperRect != null)
            {
                _paperRect.anchoredPosition = _restPosition;
                _paperRect.localRotation = Quaternion.identity;
                _paperRect.localScale = Vector3.one;
            }

            if (_signatureImage != null)
            {
                _signatureImage.fillAmount = 0f;
            }

            if (_signButton != null)
            {
                _signButton.interactable = false;
            }

            if (_signHintGroup != null)
            {
                _signHintGroup.alpha = 0f;
            }
        }

        private void SetOverlayVisible(bool isVisible)
        {
            if (_overlayGroup == null)
            {
                return;
            }

            _overlayGroup.alpha = isVisible ? 1f : 0f;
            _overlayGroup.interactable = isVisible;
            _overlayGroup.blocksRaycasts = isVisible;
        }

        private float GetDropTravel()
        {
            float overlayHeight = _overlayRect != null ? _overlayRect.rect.height : 1920f;
            float paperHeight = _paperRect != null ? _paperRect.rect.height : 1000f;
            return overlayHeight * 0.5f + paperHeight;
        }

        private void KillTweens()
        {
            _sequence?.Kill();
            _sequence = null;
            _hintTween?.Kill();
            _hintTween = null;
        }
    }
}
