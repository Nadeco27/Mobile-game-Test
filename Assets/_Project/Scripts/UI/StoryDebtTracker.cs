using DG.Tweening;
using StudioClock.Core;
using StudioClock.Dialogue;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StudioClock.UI
{
    /// <summary>
    /// Left-side debt objective. The bar mirrors current gold against the $20M target, and the
    /// Pay Debt button only exists while the player can actually afford it. Paying hides the
    /// objective, plays the outro and hands control to the completion panel.
    /// </summary>
    public sealed class StoryDebtTracker : MonoBehaviour
    {
        public const double DebtTarget = 20_000_000.0;

        [Header("Data")]
        [SerializeField] private ClockEconomyManager _economyManager;
        [SerializeField] private SaveSystem _saveSystem;
        [SerializeField] private DialogueDirector _dialogueDirector;
        [SerializeField] private DialogueSequenceSO _outroSequence;
        [SerializeField] private StoryCompletionPanel _completionPanel;

        [Header("UI")]
        [SerializeField] private GameObject _content;
        [SerializeField] private RectTransform _barFillRect;
        [SerializeField] private TMP_Text _targetText;
        [SerializeField] private GameObject _payButtonRoot;
        [SerializeField] private Button _payButton;

        [Header("Motion")]
        [SerializeField] private float _fillDuration = 0.4f;

        private Tween _fillTween;
        private bool _isPaying;
        private bool _completionPending;
        private DialogueRewardPanel _rewardPanel;

        private void Awake()
        {
            if (_payButton != null)
            {
                _payButton.onClick.AddListener(HandlePayClicked);
            }

            SetTargetLabel();
        }

        private void OnEnable()
        {
            if (_economyManager != null)
            {
                _economyManager.OnGoldChanged += HandleGoldChanged;
            }

            if (_saveSystem != null)
            {
                _saveSystem.OnLoadCompleted += HandleLoadCompleted;
            }

            if (_dialogueDirector != null)
            {
                _dialogueDirector.OnSequenceCompleted += HandleSequenceCompleted;
            }

            Refresh(false);
        }

        private void OnDisable()
        {
            if (_economyManager != null)
            {
                _economyManager.OnGoldChanged -= HandleGoldChanged;
            }

            if (_saveSystem != null)
            {
                _saveSystem.OnLoadCompleted -= HandleLoadCompleted;
            }

            if (_dialogueDirector != null)
            {
                _dialogueDirector.OnSequenceCompleted -= HandleSequenceCompleted;
            }
        }

        private void OnDestroy()
        {
            _fillTween?.Kill();
        }

        private void Update()
        {
            if (!_completionPending)
            {
                return;
            }

            // The outro's reward celebration owns the screen first; it would otherwise stack
            // under the completion panel and hand back a stale pause state when it closes.
            if (_rewardPanel != null && _rewardPanel.IsOpen)
            {
                return;
            }

            _completionPending = false;
            _completionPanel?.Show();
        }

        private void HandleGoldChanged(double currentGold)
        {
            Refresh(true);
        }

        private void HandleLoadCompleted()
        {
            Refresh(true);
        }

        /// <summary>
        /// Rebuilds visibility and fill from current state. Pass false to snap instead of tween.
        /// </summary>
        public void Refresh(bool animate)
        {
            if (_isPaying)
            {
                return;
            }

            bool finished = _saveSystem != null && _saveSystem.IsStoryFinished;
            if (_content != null)
            {
                _content.SetActive(!finished);
            }

            if (finished)
            {
                _fillTween?.Kill();
                _payButtonRoot?.SetActive(false);
                return;
            }

            double gold = _economyManager != null ? _economyManager.CurrentGold : 0.0;
            float progress = Mathf.Clamp01((float)(gold / DebtTarget));
            bool canPay = gold >= DebtTarget;

            if (_payButtonRoot != null && _payButtonRoot.activeSelf != canPay)
            {
                _payButtonRoot.SetActive(canPay);
            }

            SetTargetLabel();
            SetFill(progress, animate);
        }

        private void HandlePayClicked()
        {
            if (_isPaying ||
                _saveSystem == null ||
                _economyManager == null ||
                _saveSystem.IsStoryFinished ||
                _economyManager.CurrentGold < DebtTarget)
            {
                return;
            }

            _isPaying = true;
            if (!_economyManager.TrySpendGold(DebtTarget))
            {
                _isPaying = false;
                Refresh(true);
                return;
            }

            _saveSystem.MarkStoryDebtPaid();

            _fillTween?.Kill();
            _payButtonRoot?.SetActive(false);
            _content?.SetActive(false);

            PlayOutro();
        }

        private void PlayOutro()
        {
            if (_dialogueDirector != null &&
                _outroSequence != null &&
                _outroSequence.Lines.Count > 0)
            {
                _dialogueDirector.PlaySequenceNow(_outroSequence);
                if (_dialogueDirector.IsPlaying)
                {
                    return;
                }
            }

            // No outro authored or the director refused to start: never leave the player stuck.
            RequestCompletion();
        }

        private void HandleSequenceCompleted(DialogueSequenceSO sequence)
        {
            if (sequence == null || sequence != _outroSequence)
            {
                return;
            }

            RequestCompletion();
        }

        /// <summary>
        /// Defers until the next frame because the reward panel for this same sequence opens
        /// during the completion event, after this handler may have already fired.
        /// </summary>
        private void RequestCompletion()
        {
            if (_rewardPanel == null)
            {
                _rewardPanel = FindFirstObjectByType<DialogueRewardPanel>(
                    FindObjectsInactive.Include);
            }

            _completionPending = true;
        }

        private void SetFill(float progress, bool animate)
        {
            if (_barFillRect == null)
            {
                return;
            }

            // Vertical gauge: the fill grows upward from the bar bottom.
            Vector2 target = new Vector2(1f, progress);
            _fillTween?.Kill();

            if (!animate)
            {
                _barFillRect.anchorMax = target;
                return;
            }

            _fillTween = _barFillRect
                .DOAnchorMax(target, _fillDuration)
                .SetEase(Ease.OutCubic)
                .SetUpdate(true);
        }

        private void SetTargetLabel()
        {
            if (_targetText != null)
            {
                _targetText.text = $"${NumberFormatter.FormatCompact(DebtTarget)}";
            }
        }
    }
}
