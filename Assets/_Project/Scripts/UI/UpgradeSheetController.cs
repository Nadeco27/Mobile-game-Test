using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace StudioClock.UI
{
    /// <summary>
    /// Animates the bottom sheet between closed, open and expanded heights.
    /// The sheet's height is the single source of truth so the header button and handle ride the top edge.
    /// </summary>
    public sealed class UpgradeSheetController : MonoBehaviour
    {
        [Header("Layout")]
        [SerializeField] private RectTransform _sheetRoot;
        [SerializeField] private float _closedHeight = 120f;
        [SerializeField] private float _openHeight = 560f;
        [SerializeField] private float _expandedHeight = 820f;

        [Header("Animation")]
        [SerializeField] private float _openDuration = 0.28f;
        [SerializeField] private float _closeDuration = 0.22f;

        [Header("Controls")]
        [SerializeField] private Button _toggleButton;
        [SerializeField] private RectTransform _arrowTransform;
        [SerializeField] private float _arrowClosedAngle = -90f;
        [SerializeField] private float _arrowOpenAngle = 90f;

        private enum SheetState
        {
            Closed,
            Open,
            Expanded
        }

        private SheetState _state = SheetState.Closed;
        private Canvas _canvas;
        private Tween _heightTween;
        private bool _isDragging;
        private float _dragStartHeight;
        private float _dragStartPointerY;

        public bool IsDragging => _isDragging;
        public float CurrentHeight => SheetRoot.sizeDelta.y;

        private RectTransform SheetRoot => _sheetRoot != null ? _sheetRoot : (RectTransform)transform;

        private void Awake()
        {
            _canvas = GetComponentInParent<Canvas>();

            if (_toggleButton != null)
            {
                _toggleButton.onClick.AddListener(ToggleFromButton);
            }

            // Scene preview stays tall for editing; runtime always starts collapsed.
            SetHeightImmediate(_closedHeight);
            _state = SheetState.Closed;
            UpdateArrow(_closedHeight);
        }

        private void OnDestroy()
        {
            if (_toggleButton != null)
            {
                _toggleButton.onClick.RemoveListener(ToggleFromButton);
            }

            _heightTween?.Kill();
        }

        /// <summary>
        /// Closed opens to the default height. Open or expanded close completely.
        /// </summary>
        public void ToggleFromButton()
        {
            if (_isDragging)
            {
                return;
            }

            AnimateTo(_state == SheetState.Closed ? SheetState.Open : SheetState.Closed);
        }

        public void Open()
        {
            AnimateTo(SheetState.Open);
        }

        public void Close()
        {
            AnimateTo(SheetState.Closed);
        }

        public void Expand()
        {
            AnimateTo(SheetState.Expanded);
        }

        public void BeginHandleDrag(PointerEventData eventData)
        {
            _heightTween?.Kill();
            _isDragging = true;
            _dragStartHeight = SheetRoot.sizeDelta.y;
            _dragStartPointerY = eventData.position.y;
        }

        public void DragHandle(PointerEventData eventData)
        {
            if (!_isDragging)
            {
                return;
            }

            // Pointer delta is in screen pixels; canvas scale converts it to reference units.
            float scaleFactor = _canvas != null ? Mathf.Max(0.0001f, _canvas.scaleFactor) : 1f;
            float deltaHeight = (eventData.position.y - _dragStartPointerY) / scaleFactor;
            SetHeightImmediate(Mathf.Clamp(_dragStartHeight + deltaHeight, _closedHeight, _expandedHeight));
            UpdateArrow(CurrentHeight);
        }

        public void EndHandleDrag(PointerEventData eventData)
        {
            if (!_isDragging)
            {
                return;
            }

            _isDragging = false;
            AnimateTo(FindNearestState(CurrentHeight));
        }

        private SheetState FindNearestState(float height)
        {
            float closedOpenMidpoint = (_closedHeight + _openHeight) * 0.5f;
            float openExpandedMidpoint = (_openHeight + _expandedHeight) * 0.5f;

            if (height < closedOpenMidpoint)
            {
                return SheetState.Closed;
            }

            return height < openExpandedMidpoint ? SheetState.Open : SheetState.Expanded;
        }

        private void AnimateTo(SheetState target)
        {
            float startHeight = CurrentHeight;
            float targetHeight = GetHeight(target);
            _state = target;

            _heightTween?.Kill();
            if (Mathf.Approximately(startHeight, targetHeight))
            {
                UpdateArrow(targetHeight);
                return;
            }

            bool isOpening = targetHeight > startHeight;
            _heightTween = SheetRoot
                .DOSizeDelta(new Vector2(SheetRoot.sizeDelta.x, targetHeight),
                    isOpening ? _openDuration : _closeDuration)
                .SetEase(isOpening ? Ease.OutCubic : Ease.InCubic)
                .SetUpdate(true)
                .OnUpdate(() => UpdateArrow(CurrentHeight));
        }

        private void SetHeightImmediate(float height)
        {
            Vector2 size = SheetRoot.sizeDelta;
            SheetRoot.sizeDelta = new Vector2(size.x, height);
        }

        private void UpdateArrow(float height)
        {
            if (_arrowTransform == null)
            {
                return;
            }

            float range = Mathf.Max(0.0001f, _openHeight - _closedHeight);
            float openAmount = Mathf.Clamp01((height - _closedHeight) / range);
            float angle = Mathf.LerpAngle(_arrowClosedAngle, _arrowOpenAngle, openAmount);
            _arrowTransform.localEulerAngles = new Vector3(0f, 0f, angle);
        }

        private float GetHeight(SheetState state)
        {
            return state switch
            {
                SheetState.Closed => _closedHeight,
                SheetState.Open => _openHeight,
                _ => _expandedHeight
            };
        }
    }
}
