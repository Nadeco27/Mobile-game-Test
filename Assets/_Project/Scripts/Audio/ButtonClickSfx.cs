using UnityEngine;
using UnityEngine.UI;

namespace StudioClock.Audio
{
    /// <summary>
    /// Plays the shared UI click on the button it is attached to. Added at runtime so scene and
    /// prefab buttons share one sound without hand-wiring every onClick.
    /// </summary>
    public sealed class ButtonClickSfx : MonoBehaviour
    {
        private const string SoundId = "button_click";

        private Button _button;

        private void Awake()
        {
            _button = GetComponent<Button>();
            if (_button != null)
            {
                _button.onClick.AddListener(HandleClicked);
            }
        }

        private void OnDestroy()
        {
            if (_button != null)
            {
                _button.onClick.RemoveListener(HandleClicked);
            }
        }

        private void HandleClicked()
        {
            AudioManager.Play(SoundId);
        }
    }
}
