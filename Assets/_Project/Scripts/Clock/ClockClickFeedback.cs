using DG.Tweening;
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

        private void Awake()
        {
            if (_punchTarget == null)
            {
                _punchTarget = transform;
            }
        }

        public void Initialize(ClockEconomyManager economyManager, Transform punchTarget)
        {
            _economyManager = economyManager;
            _punchTarget = punchTarget;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (_economyManager == null)
            {
                Debug.LogError("[ClockClickFeedback] Economy manager reference is missing.", this);
                return;
            }

            _economyManager.RegisterClockClick();

            // Killing first keeps spam clicks from stacking punch offsets or drifting the scale.
            _punchTarget.DOKill();
            _punchTarget.DOPunchScale(_punchScale, _punchDuration, _punchVibrato, _punchElasticity);
        }
    }
}
