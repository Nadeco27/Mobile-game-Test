using DG.Tweening;
using StudioClock.Audio;
using StudioClock.Core;
using UnityEngine;
using UnityEngine.EventSystems;

namespace StudioClock.Clock
{
    /// <summary>
    /// Pointer entry point for the wall clock. Delegates economy changes and owns the tactile punch.
    /// </summary>
    public sealed class ClockClickFeedback : MonoBehaviour, IPointerClickHandler
    {
        [SerializeField] private ClockEconomyManager _economyManager;
        [SerializeField] private Transform _punchTarget;
        [SerializeField] private Vector3 _punchScale = new Vector3(0.08f, 0.08f, 0f);
        [SerializeField] private float _punchDuration = 0.15f;
        [SerializeField] private int _punchVibrato = 8;
        [SerializeField] private float _punchElasticity = 0.5f;
        [Tooltip("Clock hit pitch multiplier when the tap rolls a critical.")]
        [SerializeField] private float _criticalHitPitch = 1.4f;

        private Vector3 _baseScale = Vector3.one;
        private Transform _capturedTarget;

        private void Awake()
        {
            if (_punchTarget == null)
            {
                _punchTarget = transform;
            }

            CacheBaseScale();
        }

        public void Initialize(ClockEconomyManager economyManager, Transform punchTarget)
        {
            _economyManager = economyManager;
            _punchTarget = punchTarget;
            CacheBaseScale();
        }

        private void CacheBaseScale()
        {
            if (_punchTarget == null)
            {
                return;
            }

            _baseScale = _punchTarget.localScale;
            _capturedTarget = _punchTarget;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (_economyManager == null)
            {
                Debug.LogError("[ClockClickFeedback] Economy manager reference is missing.", this);
                return;
            }

            _economyManager.RegisterClockClick();

            // Critical taps ring higher so the ear confirms the bigger payout.
            float hitPitch = _economyManager.LastTapWasCritical ? _criticalHitPitch : 1f;
            AudioManager.Play("clock_hit", 1f, hitPitch);

            if (_punchTarget == null)
            {
                return;
            }

            // A DOKill mid-punch leaves the target enlarged; reset to the authored scale first.
            if (_capturedTarget != _punchTarget)
            {
                CacheBaseScale();
            }

            _punchTarget.DOKill();
            _punchTarget.localScale = _baseScale;
            _punchTarget.DOPunchScale(_punchScale, _punchDuration, _punchVibrato, _punchElasticity);
        }
    }
}
