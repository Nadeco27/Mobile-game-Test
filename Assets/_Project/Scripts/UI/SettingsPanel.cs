using System;
using DG.Tweening;
using StudioClock.Core;
using StudioClock.Upgrades;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace StudioClock.UI
{
    /// <summary>
    /// Modal pause/settings overlay. Opening it freezes idle progression and restores whatever
    /// pause state the dialogue system had when it closes. Sliders write straight to the mixer
    /// through <see cref="SaveSystem"/>.
    /// </summary>
    public sealed class SettingsPanel : MonoBehaviour
    {
        [Header("Data")]
        [SerializeField] private SaveSystem _saveSystem;
        [SerializeField] private ClockEconomyManager _economyManager;
        [SerializeField] private UpgradeManager _upgradeManager;

        [Header("Root")]
        [SerializeField] private CanvasGroup _canvasGroup;
        [SerializeField] private RectTransform _panelRect;
        [SerializeField] private GameObject _settingsContent;
        [SerializeField] private GameObject _quitConfirm;

        [Header("Buttons")]
        [SerializeField] private Button _openButton;
        [SerializeField] private Button _closeButton;
        [SerializeField] private Button _quitGameButton;
        [SerializeField] private Button _cancelQuitButton;
        [SerializeField] private Button _confirmQuitButton;

        [Header("Sliders")]
        [SerializeField] private Slider _masterSlider;
        [SerializeField] private Slider _musicSlider;
        [SerializeField] private Slider _sfxSlider;
        [SerializeField] private Slider _voiceSlider;
        [SerializeField] private TMP_Text _masterValue;
        [SerializeField] private TMP_Text _musicValue;
        [SerializeField] private TMP_Text _sfxValue;
        [SerializeField] private TMP_Text _voiceValue;

        [Header("Motion")]
        [SerializeField] private float _fadeDuration = 0.2f;
        [SerializeField] private float _openScale = 0.94f;

        private Tween _fadeTween;
        private Tween _scaleTween;
        private bool _isOpen;
        private bool _isConfirmingQuit;
        private bool _wasPassiveProgressionEnabled = true;
        private bool _wasProgressionPaused;

        public bool IsOpen => _isOpen;

        private void Awake()
        {
            SetVisible(false);
            _quitConfirm?.SetActive(false);

            if (_openButton != null)
            {
                _openButton.onClick.AddListener(Open);
            }

            if (_closeButton != null)
            {
                _closeButton.onClick.AddListener(Close);
            }

            if (_quitGameButton != null)
            {
                _quitGameButton.onClick.AddListener(ShowQuitConfirm);
            }

            if (_cancelQuitButton != null)
            {
                _cancelQuitButton.onClick.AddListener(HideQuitConfirm);
            }

            if (_confirmQuitButton != null)
            {
                _confirmQuitButton.onClick.AddListener(ConfirmQuit);
            }

            WireSlider(_masterSlider, HandleMasterChanged);
            WireSlider(_musicSlider, HandleMusicChanged);
            WireSlider(_sfxSlider, HandleSfxChanged);
            WireSlider(_voiceSlider, HandleVoiceChanged);

            SyncSlidersFromSave();
        }

        private void OnEnable()
        {
            if (_saveSystem != null)
            {
                _saveSystem.OnLoadCompleted += SyncSlidersFromSave;
            }
        }

        private void OnDisable()
        {
            if (_saveSystem != null)
            {
                _saveSystem.OnLoadCompleted -= SyncSlidersFromSave;
            }
        }

        private void OnDestroy()
        {
            _fadeTween?.Kill();
            _scaleTween?.Kill();
        }

        private void Update()
        {
            if (!_isOpen)
            {
                return;
            }

            bool backPressed =
                Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;

            if (!backPressed)
            {
                return;
            }

            if (_isConfirmingQuit)
            {
                HideQuitConfirm();
            }
            else
            {
                Close();
            }
        }

        public void Open()
        {
            if (_isOpen)
            {
                return;
            }

            _isOpen = true;
            _isConfirmingQuit = false;
            _quitConfirm?.SetActive(false);
            SetSettingsContentVisible(true);
            CapturePauseState();
            SetProgressionPaused(true);
            SyncSlidersFromSave();
            SetVisible(true);

            if (_canvasGroup != null)
            {
                _fadeTween?.Kill();
                _canvasGroup.alpha = 0f;
                _fadeTween = _canvasGroup.DOFade(1f, _fadeDuration).SetUpdate(true);
            }

            if (_panelRect != null)
            {
                _scaleTween?.Kill();
                _panelRect.localScale = Vector3.one * _openScale;
                _scaleTween = _panelRect
                    .DOScale(Vector3.one, _fadeDuration)
                    .SetEase(Ease.OutBack)
                    .SetUpdate(true);
            }
        }

        public void Close()
        {
            if (!_isOpen)
            {
                return;
            }

            _isOpen = false;
            _isConfirmingQuit = false;
            _saveSystem?.SaveGame();
            RestorePauseState();

            if (_canvasGroup != null)
            {
                _fadeTween?.Kill();
                _canvasGroup.interactable = false;
                _canvasGroup.blocksRaycasts = false;
                _fadeTween = _canvasGroup
                    .DOFade(0f, _fadeDuration)
                    .SetUpdate(true)
                    .OnComplete(() =>
                    {
                        if (!_isOpen)
                        {
                            SetVisible(false);
                        }
                    });
            }
            else
            {
                SetVisible(false);
            }
        }

        private void ShowQuitConfirm()
        {
            if (!_isOpen || _isConfirmingQuit)
            {
                return;
            }

            _isConfirmingQuit = true;
            SetSettingsContentVisible(false);
            _quitConfirm?.SetActive(true);
        }

        private void HideQuitConfirm()
        {
            if (!_isConfirmingQuit)
            {
                return;
            }

            _isConfirmingQuit = false;
            _quitConfirm?.SetActive(false);
            SetSettingsContentVisible(true);
        }

        /// <summary>
        /// Hides the whole sheet (border + body) while the quit confirmation owns the overlay,
        /// otherwise the gold border hangs behind the confirm card at full panel size.
        /// </summary>
        private void SetSettingsContentVisible(bool visible)
        {
            _settingsContent?.SetActive(visible);

            if (_panelRect != null && _panelRect.gameObject != _settingsContent)
            {
                _panelRect.gameObject.SetActive(visible);
            }
        }

        private void ConfirmQuit()
        {
            _saveSystem?.SaveGame();

#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void CapturePauseState()
        {
            _wasPassiveProgressionEnabled =
                _economyManager == null || _economyManager.IsPassiveProgressionEnabled;
            _wasProgressionPaused = _upgradeManager != null && _upgradeManager.IsProgressionPaused;
        }

        private void RestorePauseState()
        {
            _economyManager?.SetPassiveProgressionEnabled(_wasPassiveProgressionEnabled);

            if (_upgradeManager != null)
            {
                _upgradeManager.SetProgressionPaused(_wasProgressionPaused);
            }
        }

        private void SetProgressionPaused(bool isPaused)
        {
            _economyManager?.SetPassiveProgressionEnabled(!isPaused);
            _upgradeManager?.SetProgressionPaused(isPaused);
        }

        private void SetVisible(bool isVisible)
        {
            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = isVisible ? 1f : 0f;
                _canvasGroup.interactable = isVisible;
                _canvasGroup.blocksRaycasts = isVisible;
            }

            gameObject.SetActive(isVisible);
        }

        private void SyncSlidersFromSave()
        {
            if (_saveSystem == null)
            {
                return;
            }

            SetSliderValue(_masterSlider, _saveSystem.MasterVolume);
            SetSliderValue(_musicSlider, _saveSystem.MusicVolume);
            SetSliderValue(_sfxSlider, _saveSystem.SfxVolume);
            SetSliderValue(_voiceSlider, _saveSystem.VoiceVolume);
            RefreshValueLabels();
        }

        private static void SetSliderValue(Slider slider, float value)
        {
            if (slider != null)
            {
                slider.SetValueWithoutNotify(Mathf.Clamp01(value));
            }
        }

        private void WireSlider(Slider slider, UnityEngine.Events.UnityAction<float> handler)
        {
            if (slider == null)
            {
                return;
            }

            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.wholeNumbers = false;
            slider.onValueChanged.AddListener(handler);
        }

        private void HandleMasterChanged(float value)
        {
            ApplyVolumes();
        }

        private void HandleMusicChanged(float value)
        {
            ApplyVolumes();
        }

        private void HandleSfxChanged(float value)
        {
            ApplyVolumes();
        }

        private void HandleVoiceChanged(float value)
        {
            ApplyVolumes();
        }

        private void ApplyVolumes()
        {
            if (_saveSystem == null)
            {
                return;
            }

            _saveSystem.SetAudioVolumes(
                ReadSlider(_masterSlider),
                ReadSlider(_musicSlider),
                ReadSlider(_sfxSlider),
                ReadSlider(_voiceSlider));
            RefreshValueLabels();
        }

        private static float ReadSlider(Slider slider)
        {
            return slider != null ? slider.value : 1f;
        }

        private void RefreshValueLabels()
        {
            SetPercentLabel(_masterValue, ReadSlider(_masterSlider));
            SetPercentLabel(_musicValue, ReadSlider(_musicSlider));
            SetPercentLabel(_sfxValue, ReadSlider(_sfxSlider));
            SetPercentLabel(_voiceValue, ReadSlider(_voiceSlider));
        }

        private static void SetPercentLabel(TMP_Text label, float value)
        {
            if (label != null)
            {
                label.text = $"{Mathf.RoundToInt(Mathf.Clamp01(value) * 100f)}%";
            }
        }
    }
}
