using UnityEngine;
using UnityEngine.EventSystems;

namespace StudioClock.UI
{
    /// <summary>
    /// Forwards drags from the top handle to the sheet controller.
    /// Separate component so only the handle starts a sheet drag, not the whole panel.
    /// </summary>
    public sealed class UpgradeSheetDragHandle : MonoBehaviour,
        IBeginDragHandler,
        IDragHandler,
        IEndDragHandler
    {
        [SerializeField] private UpgradeSheetController _controller;

        private void Awake()
        {
            if (_controller == null)
            {
                Debug.LogError("[UpgradeSheetDragHandle] Controller reference is missing.", this);
            }
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            _controller?.BeginHandleDrag(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            _controller?.DragHandle(eventData);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            _controller?.EndHandleDrag(eventData);
        }
    }
}
