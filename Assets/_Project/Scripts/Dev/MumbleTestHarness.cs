using System.Collections.Generic;
using StudioClock.Data;
using StudioClock.UI;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace StudioClock.Dev
{
    /// <summary>
    /// Runtime-built audition panel. It lives in the scene but creates its own widgets,
    /// so rebuilding authored UI can never break the harness.
    /// </summary>
    public sealed class MumbleTestHarness : MonoBehaviour
    {
        private static readonly Color PanelColor = new Color32(14, 19, 30, 235);
        private static readonly Color ButtonColor = new Color32(34, 46, 68, 255);
        private static readonly Color AccentColor = new Color32(255, 200, 92, 255);

        [SerializeField] private MumbleDialogueController _controller;
        [SerializeField] private List<CharacterVoiceProfileSO> _profiles = new List<CharacterVoiceProfileSO>();
        [SerializeField] private TMP_FontAsset _font;
        [SerializeField] private bool _showHarness = true;

        private readonly string[] _sentences =
        {
            "Ah, you found the old workshop. The gears are warm.",
            "A hundred coins? Not bad... not bad at all.",
            "Did you hear that? Something is moving behind the clock!",
            "Wait... the pendulum is slowing down...",
            "THE CLOCK REMEMBERS YOU NOW. KEEP TURNING THE HANDS."
        };

        private GameObject _panel;
        private TMP_Text _bodyText;
        private TMP_Text _speakerText;
        private CharacterVoiceProfileSO _activeProfile;

        private void Awake()
        {
            if (!_showHarness || _controller == null)
            {
                // The inspector flag is the master switch; a disabled harness never listens for keys.
                enabled = false;
                return;
            }

            BuildUi();
            _controller.Bind(_bodyText, _speakerText);
            SetPanelVisible(false);

            if (_profiles.Count > 0)
            {
                _activeProfile = _profiles[0];
            }
        }

        private void Update()
        {
            if (!_showHarness)
            {
                if (_panel != null && _panel.activeSelf)
                {
                    SetPanelVisible(false);
                }

                return;
            }

#if ENABLE_INPUT_SYSTEM
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f2Key.wasPressedThisFrame)
            {
                TogglePanel();
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.F2))
            {
                TogglePanel();
            }
#endif
        }

        private void BuildUi()
        {
            if (transform is RectTransform root)
            {
                root.anchorMin = Vector2.zero;
                root.anchorMax = Vector2.one;
                root.offsetMin = Vector2.zero;
                root.offsetMax = Vector2.zero;
            }

            GameObject panelObject = new GameObject(
                "VoiceTestPanel",
                typeof(RectTransform),
                typeof(Image),
                typeof(VerticalLayoutGroup));
            panelObject.transform.SetParent(transform, false);

            RectTransform panelRect = panelObject.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0f, 0f);
            panelRect.anchorMax = new Vector2(1f, 0.72f);
            panelRect.offsetMin = new Vector2(20f, 20f);
            panelRect.offsetMax = new Vector2(-20f, -20f);

            Image background = panelObject.GetComponent<Image>();
            background.color = PanelColor;
            background.raycastTarget = true;

            VerticalLayoutGroup layout = panelObject.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(20, 20, 18, 18);
            layout.spacing = 8f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            _panel = panelObject;

            CreateHeader(panelObject.transform);
            CreateVoiceRow(panelObject.transform);
            _speakerText = CreateSpeakerText(panelObject.transform);
            _bodyText = CreateBodyArea(panelObject.transform);
            CreateSentenceButtons(panelObject.transform);
            CreateButton(panelObject.transform, "SKIP TYPING", RequestSkip, 54f);
        }

        private void CreateHeader(Transform parent)
        {
            GameObject header = CreateRow(parent, "Header", 44f);
            AddLabel(header.transform, "MUMBLE TEST", 28f, TextAlignmentOptions.Left, AccentColor);

            Button close = CreateButton(header.transform, "CLOSE", () => SetPanelVisible(false), 40f);
            LayoutElement closeLayout = close.GetComponent<LayoutElement>();
            closeLayout.preferredWidth = 120f;
            closeLayout.flexibleWidth = 0f;
        }

        private void CreateVoiceRow(Transform parent)
        {
            GameObject row = CreateRow(parent, "VoiceRow", 60f);
            HorizontalLayoutGroup layout = row.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = 8f;

            for (int index = 0; index < _profiles.Count; index++)
            {
                CharacterVoiceProfileSO profile = _profiles[index];
                if (profile == null)
                {
                    continue;
                }

                CharacterVoiceProfileSO captured = profile;
                Button button = CreateButton(row.transform, ShortName(profile), () => Audition(captured), 54f);
                LayoutElement element = button.GetComponent<LayoutElement>();
                element.minHeight = 54f;
                element.preferredHeight = 54f;
            }
        }

        private TMP_Text CreateSpeakerText(Transform parent)
        {
            GameObject speakerObject = new GameObject("Speaker", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            speakerObject.transform.SetParent(parent, false);

            LayoutElement element = speakerObject.GetComponent<LayoutElement>();
            element.minHeight = 34f;
            element.preferredHeight = 34f;

            TextMeshProUGUI speaker = speakerObject.GetComponent<TextMeshProUGUI>();
            speaker.font = ResolveFont();
            speaker.fontSize = 26f;
            speaker.fontStyle = FontStyles.Bold;
            speaker.color = AccentColor;
            speaker.alignment = TextAlignmentOptions.Left;
            speaker.raycastTarget = false;
            speaker.textWrappingMode = TextWrappingModes.NoWrap;
            speaker.text = "VOICE";

            return speaker;
        }

        private TMP_Text CreateBodyArea(Transform parent)
        {
            GameObject bodyObject = new GameObject(
                "Body",
                typeof(RectTransform),
                typeof(Image),
                typeof(Button),
                typeof(LayoutElement));
            bodyObject.transform.SetParent(parent, false);

            LayoutElement element = bodyObject.GetComponent<LayoutElement>();
            element.flexibleHeight = 1f;
            element.minHeight = 120f;

            Image hitArea = bodyObject.GetComponent<Image>();
            hitArea.color = new Color(0f, 0f, 0f, 0.0001f);
            hitArea.raycastTarget = true;

            Button button = bodyObject.GetComponent<Button>();
            button.targetGraphic = hitArea;
            button.onClick.AddListener(RequestSkip);

            GameObject textObject = new GameObject("BodyText", typeof(RectTransform), typeof(TextMeshProUGUI));
            textObject.transform.SetParent(bodyObject.transform, false);

            RectTransform textRect = textObject.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(12f, 8f);
            textRect.offsetMax = new Vector2(-12f, -8f);

            TextMeshProUGUI body = textObject.GetComponent<TextMeshProUGUI>();
            body.font = ResolveFont();
            body.fontSize = 32f;
            body.enableAutoSizing = true;
            body.fontSizeMin = 20f;
            body.fontSizeMax = 34f;
            body.color = new Color32(242, 244, 248, 255);
            body.alignment = TextAlignmentOptions.TopLeft;
            body.textWrappingMode = TextWrappingModes.Normal;
            body.raycastTarget = false;
            body.text = "Tap a voice, then a sentence.";

            return body;
        }

        private void CreateSentenceButtons(Transform parent)
        {
            GameObject list = new GameObject("Sentences", typeof(RectTransform), typeof(VerticalLayoutGroup));
            list.transform.SetParent(parent, false);

            VerticalLayoutGroup layout = list.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 6f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            foreach (string sentence in _sentences)
            {
                string captured = sentence;
                CreateButton(list.transform, captured, () => Speak(captured), 52f);
            }
        }

        private GameObject CreateRow(Transform parent, string name, float height)
        {
            GameObject row = new GameObject(
                name,
                typeof(RectTransform),
                typeof(HorizontalLayoutGroup),
                typeof(LayoutElement));
            row.transform.SetParent(parent, false);

            LayoutElement element = row.GetComponent<LayoutElement>();
            element.minHeight = height;
            element.preferredHeight = height;

            HorizontalLayoutGroup layout = row.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = 8f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;
            return row;
        }

        private Button CreateButton(Transform parent, string label, UnityAction action, float height)
        {
            GameObject buttonObject = new GameObject(
                label,
                typeof(RectTransform),
                typeof(Image),
                typeof(Button),
                typeof(LayoutElement));
            buttonObject.transform.SetParent(parent, false);

            Image image = buttonObject.GetComponent<Image>();
            image.color = ButtonColor;

            LayoutElement element = buttonObject.GetComponent<LayoutElement>();
            element.minHeight = height;
            element.preferredHeight = height;

            Button button = buttonObject.GetComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(action);

            AddLabel(buttonObject.transform, label, 22f, TextAlignmentOptions.Center, Color.white);
            return button;
        }

        private TextMeshProUGUI AddLabel(Transform parent, string text, float size, TextAlignmentOptions alignment, Color color)
        {
            GameObject labelObject = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            labelObject.transform.SetParent(parent, false);

            RectTransform rect = labelObject.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(10f, 4f);
            rect.offsetMax = new Vector2(-10f, -4f);

            TextMeshProUGUI label = labelObject.GetComponent<TextMeshProUGUI>();
            label.font = ResolveFont();
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.text = text;
            return label;
        }

        private TMP_FontAsset ResolveFont()
        {
            return _font != null ? _font : TMP_Settings.defaultFontAsset;
        }

        private void Audition(CharacterVoiceProfileSO profile)
        {
            _activeProfile = profile;
            _controller.PlayDialogue(profile, _sentences[0]);
        }

        private void Speak(string sentence)
        {
            _controller.PlayDialogue(_activeProfile, sentence);
        }

        private void RequestSkip()
        {
            _controller.RequestSkip();
        }

        private void TogglePanel()
        {
            SetPanelVisible(_panel != null && !_panel.activeSelf);
        }

        private void SetPanelVisible(bool isVisible)
        {
            if (_panel != null)
            {
                _panel.SetActive(isVisible);
            }

            if (!isVisible)
            {
                _controller.Stop();
            }
        }

        private static string ShortName(CharacterVoiceProfileSO profile)
        {
            string name = profile.CharacterName;
            return string.IsNullOrWhiteSpace(name) ? profile.name : name;
        }
    }
}
