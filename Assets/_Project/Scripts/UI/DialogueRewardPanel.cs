using System;
using System.Collections.Generic;
using DG.Tweening;
using EasyTextEffects;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StudioClock.UI
{
    /// <summary>One row in the dialogue reward panel, resolved by the reward service.</summary>
    public readonly struct DialogueRewardDisplay
    {
        public DialogueRewardDisplay(Sprite icon, string title, string value, Color accent)
        {
            Icon = icon;
            Title = title;
            Value = value;
            Accent = accent;
        }

        public Sprite Icon { get; }
        public string Title { get; }
        public string Value { get; }
        public Color Accent { get; }
    }

    /// <summary>
    /// Celebration panel shown after a rewarded dialogue. Styled like the idle reward panel:
    /// dim backdrop, dark bordered card, animated title, icon rows and a single Continue button.
    /// Rewards are already applied when this opens; closing it only resumes progression.
    /// </summary>
    public sealed class DialogueRewardPanel : MonoBehaviour
    {
        private static readonly Color TextColor = new Color32(242, 244, 248, 255);
        private static readonly Color MutedColor = new Color32(150, 160, 180, 255);
        private static readonly Color GoldColor = new Color32(255, 200, 92, 255);
        private static readonly Color ButtonTextColor = new Color32(18, 23, 34, 255);
        private static readonly Color CardColor = new Color32(28, 34, 48, 255);
        private static readonly Color BorderColor = new Color32(255, 200, 92, 63);

        [Header("Panel")]
        [SerializeField] private TMP_FontAsset _font;
        [SerializeField] private CanvasGroup _canvasGroup;
        [SerializeField] private RectTransform _panelRect;
        [SerializeField] private TextEffect _titleEffect;
        [SerializeField] private RectTransform _listContent;
        [SerializeField] private Button _continueButton;
        [SerializeField] private RectTransform _confettiRoot;

        [Header("Fallback art")]
        [SerializeField] private Sprite _fallbackIcon;

        [Header("Motion")]
        [SerializeField] private float _fadeDuration = 0.24f;
        [SerializeField] private float _openScale = 0.92f;
        [SerializeField] private int _confettiCount = 36;
        [SerializeField] private float _confettiSpread = 720f;
        [SerializeField] private float _confettiRise = 340f;
        [SerializeField] private float _confettiFall = 440f;
        [SerializeField] private float _confettiDuration = 1.05f;

        private Tween _fadeTween;
        private Sequence _panelSequence;
        private Action _onClosed;
        private bool _isOpen;

        public bool IsOpen => _isOpen;

        private void Awake()
        {
            SetVisible(false);

            if (_continueButton != null)
            {
                _continueButton.onClick.AddListener(HandleContinueClicked);
            }
        }

        private void OnDestroy()
        {
            _fadeTween?.Kill();
            _panelSequence?.Kill();
        }

        public void Show(IReadOnlyList<DialogueRewardDisplay> rewards, Action onClosed)
        {
            if (_isOpen || rewards == null || rewards.Count == 0)
            {
                return;
            }

            _isOpen = true;
            _onClosed = onClosed;
            Populate(rewards);

            SetVisible(true);

            if (_canvasGroup != null)
            {
                _fadeTween?.Kill();
                _canvasGroup.alpha = 0f;
                _fadeTween = _canvasGroup.DOFade(1f, _fadeDuration).SetUpdate(true);
            }

            if (_titleEffect != null)
            {
                _titleEffect.Refresh();
            }

            if (_panelRect != null)
            {
                _panelSequence?.Kill();
                _panelSequence = DOTween.Sequence().SetUpdate(true);
                _panelRect.localScale = Vector3.one * _openScale;
                _panelRect.localRotation = Quaternion.Euler(0f, 0f, -2f);
                _panelSequence
                    .Append(_panelRect.DOScale(Vector3.one, _fadeDuration).SetEase(Ease.OutBack))
                    .Join(_panelRect.DORotate(Vector3.zero, _fadeDuration).SetEase(Ease.OutCubic));
            }

            SpawnConfetti(rewards);
        }

        public void Close()
        {
            if (!_isOpen)
            {
                return;
            }

            _isOpen = false;
            _panelSequence?.Kill();
            Action onClosed = _onClosed;
            _onClosed = null;

            if (_canvasGroup == null)
            {
                SetVisible(false);
                onClosed?.Invoke();
                return;
            }

            _canvasGroup.interactable = false;
            _canvasGroup.blocksRaycasts = false;
            _fadeTween?.Kill();
            _fadeTween = _canvasGroup
                .DOFade(0f, _fadeDuration)
                .SetUpdate(true)
                .OnComplete(() => SetVisible(false));
            onClosed?.Invoke();
        }

        private void HandleContinueClicked()
        {
            Close();
        }

        private void Populate(IReadOnlyList<DialogueRewardDisplay> rewards)
        {
            if (_listContent == null)
            {
                return;
            }

            for (int index = _listContent.childCount - 1; index >= 0; index--)
            {
                Destroy(_listContent.GetChild(index).gameObject);
            }

            // Three rows fit the authored list; longer reward lists shrink so they never
            // spill into the Continue button.
            const float baseHeight = 120f;
            const float baseStep = 132f;
            float available = _listContent.rect.height > 0f ? _listContent.rect.height : 420f;
            float rowStep = rewards.Count > 3
                ? Mathf.Min(baseStep, available / rewards.Count)
                : baseStep;
            float rowHeight = rewards.Count > 3
                ? Mathf.Max(baseHeight * 0.6f, rowStep - 12f)
                : baseHeight;
            float total = (rewards.Count - 1) * rowStep + rowHeight;
            float startY = total * 0.5f;

            for (int index = 0; index < rewards.Count; index++)
            {
                DialogueRewardDisplay reward = rewards[index];
                CreateRow(reward, -(startY - index * rowStep), rowHeight);
            }
        }

        private void CreateRow(DialogueRewardDisplay reward, float y, float height)
        {
            float scale = Mathf.Clamp01(height / 120f);

            GameObject rowObject = new GameObject(
                "RewardRow",
                typeof(RectTransform),
                typeof(Image));
            rowObject.transform.SetParent(_listContent, false);

            RectTransform rowRect = rowObject.GetComponent<RectTransform>();
            rowRect.anchorMin = new Vector2(0f, 0.5f);
            rowRect.anchorMax = new Vector2(1f, 0.5f);
            rowRect.pivot = new Vector2(0.5f, 0.5f);
            rowRect.anchoredPosition = new Vector2(0f, y);
            rowRect.sizeDelta = new Vector2(0f, height);

            Image background = rowObject.GetComponent<Image>();
            background.color = CardColor;
            background.raycastTarget = false;

            GameObject accentObject = new GameObject("Accent", typeof(RectTransform), typeof(Image));
            accentObject.transform.SetParent(rowObject.transform, false);
            RectTransform accentRect = accentObject.GetComponent<RectTransform>();
            accentRect.anchorMin = new Vector2(0f, 0f);
            accentRect.anchorMax = new Vector2(0f, 1f);
            accentRect.pivot = new Vector2(0f, 0.5f);
            accentRect.anchoredPosition = Vector2.zero;
            accentRect.sizeDelta = new Vector2(8f, 0f);
            Image accent = accentObject.GetComponent<Image>();
            accent.color = reward.Accent;
            accent.raycastTarget = false;

            Sprite iconSprite = reward.Icon != null ? reward.Icon : _fallbackIcon;
            if (iconSprite != null)
            {
                GameObject iconObject = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                iconObject.transform.SetParent(rowObject.transform, false);
                RectTransform iconRect = iconObject.GetComponent<RectTransform>();
                iconRect.anchorMin = new Vector2(0f, 0.5f);
                iconRect.anchorMax = new Vector2(0f, 0.5f);
                iconRect.pivot = new Vector2(0f, 0.5f);
                iconRect.anchoredPosition = new Vector2(32f, 0f);
                iconRect.sizeDelta = Vector2.one * Mathf.Min(88f, height - 20f);

                Image iconImage = iconObject.GetComponent<Image>();
                iconImage.sprite = iconSprite;
                iconImage.preserveAspect = true;
                iconImage.raycastTarget = false;
            }

            CreateText(
                rowObject.transform,
                "Title",
                reward.Title,
                24f * scale,
                MutedColor,
                TextAlignmentOptions.Left,
                new Vector2(140f, 20f * scale),
                new Vector2(660f, 36f * scale));

            CreateText(
                rowObject.transform,
                "Value",
                reward.Value,
                36f * scale,
                reward.Accent,
                TextAlignmentOptions.Left,
                new Vector2(140f, -32f * scale),
                new Vector2(660f, 52f * scale)).fontStyle = FontStyles.Bold;
        }

        private TMP_Text CreateText(
            Transform parent,
            string name,
            string content,
            float fontSize,
            Color color,
            TextAlignmentOptions alignment,
            Vector2 anchoredPosition,
            Vector2 sizeDelta)
        {
            GameObject textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            textObject.transform.SetParent(parent, false);

            RectTransform rect = textObject.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = sizeDelta;

            TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
            TMP_FontAsset font = _font != null ? _font : TMP_Settings.defaultFontAsset;
            if (font != null)
            {
                text.font = font;
            }

            text.fontSize = fontSize;
            text.color = color;
            text.alignment = alignment;
            text.text = content;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            return text;
        }

        private void SpawnConfetti(IReadOnlyList<DialogueRewardDisplay> rewards)
        {
            if (_confettiRoot == null)
            {
                return;
            }

            List<Sprite> sprites = new List<Sprite>();
            foreach (DialogueRewardDisplay reward in rewards)
            {
                if (reward.Icon != null)
                {
                    sprites.Add(reward.Icon);
                }
            }

            if (sprites.Count == 0 && _fallbackIcon != null)
            {
                sprites.Add(_fallbackIcon);
            }

            if (sprites.Count == 0)
            {
                return;
            }

            Vector2 origin = GetPanelCenterInConfettiSpace();
            for (int index = 0; index < _confettiCount; index++)
            {
                Sprite sprite = sprites[index % sprites.Count];
                GameObject iconObject = new GameObject(
                    "Confetti",
                    typeof(RectTransform),
                    typeof(Image));
                iconObject.transform.SetParent(_confettiRoot, false);

                RectTransform rect = iconObject.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0.5f, 0.5f);
                rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(72f, 72f);
                rect.anchoredPosition = origin;
                rect.localScale = Vector3.one * UnityEngine.Random.Range(0.6f, 1.0f);
                rect.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(-18f, 18f));

                Image image = iconObject.GetComponent<Image>();
                image.sprite = sprite;
                image.preserveAspect = true;
                image.raycastTarget = false;

                float angle = UnityEngine.Random.Range(15f, 165f);
                Vector3 direction = Quaternion.Euler(0f, 0f, angle) * Vector3.right;
                float distance = UnityEngine.Random.Range(
                    _confettiSpread * 0.55f,
                    _confettiSpread);
                Vector2 peak = origin + new Vector2(
                    direction.x * distance,
                    Mathf.Abs(direction.y) * _confettiRise +
                    UnityEngine.Random.Range(0f, _confettiRise * 0.3f));
                Vector2 landing = new Vector2(
                    peak.x + UnityEngine.Random.Range(-70f, 70f),
                    peak.y - _confettiFall);

                float duration = _confettiDuration * UnityEngine.Random.Range(0.85f, 1.2f);
                float spin = UnityEngine.Random.Range(-420f, 420f);

                Sequence burst = DOTween.Sequence().SetUpdate(true);
                burst.Append(rect.DOAnchorPos(peak, duration * 0.55f).SetEase(Ease.OutCubic));
                burst.Append(rect.DOAnchorPos(landing, duration * 0.45f).SetEase(Ease.InQuad));
                burst.Join(rect
                    .DORotate(new Vector3(0f, 0f, spin), duration, RotateMode.FastBeyond360)
                    .SetEase(Ease.Linear));
                burst.Insert(duration * 0.68f, image.DOFade(0f, duration * 0.32f).SetEase(Ease.InQuad));
                burst.OnComplete(() =>
                {
                    if (iconObject != null)
                    {
                        Destroy(iconObject);
                    }
                });
            }
        }

        private Vector2 GetPanelCenterInConfettiSpace()
        {
            if (_panelRect == null)
            {
                return Vector2.zero;
            }

            Vector3 worldCenter = _panelRect.TransformPoint(_panelRect.rect.center);
            Vector3 localCenter = _confettiRoot.InverseTransformPoint(worldCenter);
            return new Vector2(localCenter.x, localCenter.y);
        }

        private void SetVisible(bool visible)
        {
            if (_canvasGroup == null)
            {
                return;
            }

            _canvasGroup.alpha = visible ? 1f : 0f;
            _canvasGroup.interactable = visible;
            _canvasGroup.blocksRaycasts = visible;

            if (_titleEffect != null)
            {
                _titleEffect.enabled = visible;
            }
        }
    }
}
