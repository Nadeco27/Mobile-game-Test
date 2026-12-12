using UnityEngine;
using UnityEngine.UI;

namespace StudioClock.Audio
{
    /// <summary>
    /// Attaches <see cref="ButtonClickSfx"/> to every scene button and exposes the same call for
    /// buttons built at runtime (upgrade cards, calendar rows).
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class ButtonClickSfxBinder : MonoBehaviour
    {
        public static void Attach(Button button)
        {
            if (button == null || button.GetComponent<ButtonClickSfx>() != null)
            {
                return;
            }

            button.gameObject.AddComponent<ButtonClickSfx>();
        }

        private void Start()
        {
            Button[] buttons = FindObjectsByType<Button>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
            foreach (Button button in buttons)
            {
                Attach(button);
            }
        }
    }
}
