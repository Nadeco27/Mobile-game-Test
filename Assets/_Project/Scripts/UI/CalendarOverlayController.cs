using System;
using System.Collections.Generic;
using System.Globalization;
using DG.Tweening;
using StudioClock.Audio;
using StudioClock.Calendar;
using StudioClock.Core;
using StudioClock.Dialogue;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StudioClock.UI
{
    /// <summary>One forecast day shown in the calendar overlay.</summary>
    public readonly struct CalendarDayEntry
    {
        public CalendarDayEntry(
            long dayIndex,
            DateTime date,
            ScheduledCalendarEvent scheduled,
            CalendarEventDefinitionSO definition)
        {
            DayIndex = dayIndex;
            Date = date;
            Scheduled = scheduled;
            Definition = definition;
        }

        public long DayIndex { get; }
        public DateTime Date { get; }
        public ScheduledCalendarEvent Scheduled { get; }
        public CalendarEventDefinitionSO Definition { get; }
    }

    /// <summary>
    /// Full-screen calendar overlay: forecast days, one row per date, and a detail block for the
    /// selected event. Rows are generated at runtime so the forecast window can change with speed.
    /// </summary>
    public sealed class CalendarOverlayController : MonoBehaviour
    {
        private const float RowHeight = 112f;
        private const float RowSpacing = 12f;

        private static readonly Color TextColor = new Color32(242, 244, 248, 255);
        private static readonly Color MutedColor = new Color32(150, 160, 180, 255);
        private static readonly Color GoldColor = new Color32(255, 200, 92, 255);
        private static readonly Color PenaltyColor = new Color32(255, 138, 122, 255);
        private static readonly Color CardColor = new Color32(28, 34, 48, 255);
        private static readonly Color SelectedCardColor = new Color32(44, 56, 84, 255);
        private static readonly Color NeutralAccent = new Color32(70, 80, 100, 255);

        [SerializeField] private GameCalendar _gameCalendar;
        [SerializeField] private CalendarScheduler _scheduler;
        [SerializeField] private SaveSystem _saveSystem;

        [Header("Launcher")]
        [SerializeField] private Button _openButton;
        [SerializeField] private TMP_Text _buttonDayText;
        [SerializeField] private TMP_Text _buttonMonthText;
        [SerializeField] private NotificationBadge _notificationBadge;

        [Header("Panel")]
        [SerializeField] private CanvasGroup _panelCanvasGroup;
        [SerializeField] private Button _closeButton;
        [SerializeField] private TMP_Text _headerDateText;
        [SerializeField] private RectTransform _listContent;

        [Header("Detail")]
        [SerializeField] private TMP_Text _detailDateText;
        [SerializeField] private TMP_Text _detailNameText;
        [SerializeField] private TMP_Text _detailShortText;
        [SerializeField] private TMP_Text _detailLongText;
        [SerializeField] private TMP_Text _detailEffectsText;

        [Header("Style")]
        [SerializeField] private TMP_FontAsset _font;
        [SerializeField] private float _fadeDuration = 0.18f;
        [SerializeField] private int _maxRows = 21;

        private readonly List<CalendarDayEntry> _entries = new List<CalendarDayEntry>();
        private readonly List<Image> _rowBackgrounds = new List<Image>();
        private Tween _fadeTween;
        private bool _isOpen;
        private bool _isFeatureLocked;
        private CanvasGroup _launcherCanvasGroup;

        public bool IsOpen => _isOpen;
        public bool IsFeatureLocked => _isFeatureLocked;

        private void Awake()
        {
            if (_saveSystem == null)
            {
                _saveSystem = FindFirstObjectByType<SaveSystem>(FindObjectsInactive.Include);
            }

            if (_panelCanvasGroup != null)
            {
                _panelCanvasGroup.alpha = 0f;
                _panelCanvasGroup.interactable = false;
                _panelCanvasGroup.blocksRaycasts = false;
            }

            ResolveLauncherTexts();
            ResolveLauncherCanvasGroup();
            ApplyFeatureLock();
            UpdateButtonDate();
        }

        private void OnEnable()
        {
            ResolveLauncherTexts();

            if (_openButton != null)
            {
                _openButton.onClick.AddListener(HandleOpenButtonClicked);
            }

            if (_closeButton != null)
            {
                _closeButton.onClick.AddListener(Close);
            }

            if (_gameCalendar != null)
            {
                _gameCalendar.OnDateChanged += HandleDateChanged;
            }

            if (_scheduler != null)
            {
                _scheduler.OnScheduleChanged += HandleScheduleChanged;
                _scheduler.OnEventScheduled += HandleEventScheduled;
            }

            if (_saveSystem != null)
            {
                _saveSystem.OnFeaturesChanged += ApplyFeatureLock;
                _saveSystem.OnLoadCompleted += ApplyFeatureLock;
            }

            UpdateButtonDate();
        }

        private void OnDisable()
        {
            if (_openButton != null)
            {
                _openButton.onClick.RemoveListener(HandleOpenButtonClicked);
            }

            if (_closeButton != null)
            {
                _closeButton.onClick.RemoveListener(Close);
            }

            if (_gameCalendar != null)
            {
                _gameCalendar.OnDateChanged -= HandleDateChanged;
            }

            if (_scheduler != null)
            {
                _scheduler.OnScheduleChanged -= HandleScheduleChanged;
                _scheduler.OnEventScheduled -= HandleEventScheduled;
            }

            if (_saveSystem != null)
            {
                _saveSystem.OnFeaturesChanged -= ApplyFeatureLock;
                _saveSystem.OnLoadCompleted -= ApplyFeatureLock;
            }
        }

        private void OnDestroy()
        {
            _fadeTween?.Kill();
        }

        public void Toggle()
        {
            if (_isOpen)
            {
                Close();
            }
            else
            {
                Open();
            }
        }

        private void HandleOpenButtonClicked()
        {
            if (_isFeatureLocked)
            {
                return;
            }

            if (_notificationBadge != null)
            {
                _notificationBadge.SetVisible(false);
            }

            Toggle();
        }

        /// <summary>
        /// Calendar is a dialogue reward. Locked launcher stays visible but dim and inert so the
        /// player can see the feature exists before the unlock lands.
        /// </summary>
        private void ApplyFeatureLock()
        {
            _isFeatureLocked = _saveSystem != null &&
                               !_saveSystem.IsFeatureUnlocked(FeatureUnlock.EventsCalendar);

            if (_openButton != null)
            {
                _openButton.interactable = !_isFeatureLocked;
            }

            if (_launcherCanvasGroup != null)
            {
                _launcherCanvasGroup.alpha = _isFeatureLocked ? 0.4f : 1f;
            }

            if (_isFeatureLocked)
            {
                if (_isOpen)
                {
                    Close();
                }

                if (_notificationBadge != null)
                {
                    _notificationBadge.SetVisible(false);
                }
            }
        }

        private void HandleEventScheduled()
        {
            if (_notificationBadge != null)
            {
                _notificationBadge.SetVisible(true);
            }
        }

        public void Open()
        {
            UpdateButtonDate();
            Refresh();

            if (_panelCanvasGroup != null)
            {
                _panelCanvasGroup.interactable = true;
                _panelCanvasGroup.blocksRaycasts = true;
                _fadeTween?.Kill();
                _fadeTween = _panelCanvasGroup.DOFade(1f, _fadeDuration).SetUpdate(true);
            }

            _isOpen = true;
        }

        public void Close()
        {
            _isOpen = false;

            if (_panelCanvasGroup != null)
            {
                _panelCanvasGroup.interactable = false;
                _panelCanvasGroup.blocksRaycasts = false;
                _fadeTween?.Kill();
                _fadeTween = _panelCanvasGroup.DOFade(0f, _fadeDuration).SetUpdate(true);
            }
        }

        /// <summary>Rebuilds the forecast list and selects the current day when possible.</summary>
        public void Refresh()
        {
            _entries.Clear();
            _entries.AddRange(CollectEntries(_gameCalendar, _scheduler, _maxRows));

            if (_headerDateText != null && _gameCalendar != null)
            {
                _headerDateText.text = _gameCalendar.CurrentDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            }

            RebuildRows();

            int preferred = FindEntryIndex(_scheduler != null ? _scheduler.CurrentDayIndex : 0L);
            SelectEntry(preferred >= 0 ? preferred : 0);
        }

        /// <summary>
        /// Current day plus the forecast window, capped by the row budget. Definition is null on
        /// days without a scheduled event so the list can still show them.
        /// </summary>
        public static List<CalendarDayEntry> CollectEntries(
            GameCalendar gameCalendar,
            CalendarScheduler scheduler,
            int maxRows)
        {
            List<CalendarDayEntry> entries = new List<CalendarDayEntry>();
            if (gameCalendar == null || scheduler == null)
            {
                return entries;
            }

            int days = Mathf.Max(1, scheduler.ForecastDays);
            if (maxRows > 0)
            {
                days = Mathf.Min(days, maxRows);
            }

            long currentDay = scheduler.CurrentDayIndex;
            for (int offset = 0; offset < days; offset++)
            {
                long dayIndex = currentDay + offset;
                ScheduledCalendarEvent scheduled = scheduler.GetScheduledEvent(dayIndex);
                entries.Add(new CalendarDayEntry(
                    dayIndex,
                    gameCalendar.GetDateForDayIndex(dayIndex),
                    scheduled,
                    scheduler.ResolveDefinition(scheduled)));
            }

            return entries;
        }

        /// <summary>Plain-language line for one event effect, used by the detail block.</summary>
        public static string FormatEffect(EventEffectEntry effect)
        {
            if (effect == null)
            {
                return string.Empty;
            }

            double value = effect.Value;
            string amount = effect.IsPercent
                ? $"{FormatSigned(value)}%"
                : $"{FormatSigned(value)}";

            if (!effect.IsPercent)
            {
                return effect.Stat switch
                {
                    EventStat.CritChance => $"{amount} crit points",
                    EventStat.OfflineCap => $"{amount} h offline cap",
                    EventStat.ChronoBank => $"{amount} s chrono bank",
                    _ => $"{amount} {StatLabel(effect.Stat)}"
                };
            }

            return $"{amount} {StatLabel(effect.Stat)}";
        }

        public static string StatLabel(EventStat stat)
        {
            return stat switch
            {
                EventStat.IdleRate => "idle speed",
                EventStat.ClickPower => "tap power",
                EventStat.GoldRate => "gold output",
                EventStat.CritChance => "crit chance",
                EventStat.OfflineCap => "offline cap",
                EventStat.ChronoBank => "chrono bank",
                _ => "stat"
            };
        }

        private void RebuildRows()
        {
            if (_listContent == null)
            {
                return;
            }

            for (int index = _listContent.childCount - 1; index >= 0; index--)
            {
                Destroy(_listContent.GetChild(index).gameObject);
            }

            _rowBackgrounds.Clear();

            for (int index = 0; index < _entries.Count; index++)
            {
                CreateRow(index);
            }
        }

        private void CreateRow(int index)
        {
            CalendarDayEntry entry = _entries[index];
            bool isToday = _gameCalendar != null && entry.DayIndex == _scheduler.CurrentDayIndex;
            CalendarEventDefinitionSO definition = entry.Definition;

            GameObject rowObject = new GameObject(
                "DayRow",
                typeof(RectTransform),
                typeof(Image),
                typeof(Button),
                typeof(LayoutElement));
            rowObject.transform.SetParent(_listContent, false);

            RectTransform rowRect = (RectTransform)rowObject.transform;
            rowRect.sizeDelta = new Vector2(0f, RowHeight);

            LayoutElement layout = rowObject.GetComponent<LayoutElement>();
            layout.preferredHeight = RowHeight;
            layout.minHeight = RowHeight;
            layout.flexibleWidth = 1f;

            Image background = rowObject.GetComponent<Image>();
            background.color = CardColor;

            Button button = rowObject.GetComponent<Button>();
            button.targetGraphic = background;
            ButtonClickSfxBinder.Attach(button);
            int capturedIndex = index;
            button.onClick.AddListener(() => SelectEntry(capturedIndex));

            GameObject accentObject = new GameObject("Accent", typeof(RectTransform), typeof(Image));
            accentObject.transform.SetParent(rowObject.transform, false);
            RectTransform accentRect = accentObject.GetComponent<RectTransform>();
            accentRect.anchorMin = new Vector2(0f, 0f);
            accentRect.anchorMax = new Vector2(0f, 1f);
            accentRect.pivot = new Vector2(0f, 0.5f);
            accentRect.anchoredPosition = Vector2.zero;
            accentRect.sizeDelta = new Vector2(8f, 0f);
            Image accent = accentObject.GetComponent<Image>();
            accent.raycastTarget = false;
            accent.color = definition == null
                ? NeutralAccent
                : definition.IsPositive ? GoldColor : PenaltyColor;

            TMP_Text dateText = CreateText(
                rowObject.transform,
                "DateText",
                entry.Date.ToString("dd/MM", CultureInfo.InvariantCulture),
                26f,
                isToday ? GoldColor : MutedColor,
                TextAlignmentOptions.Left,
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f),
                new Vector2(28f, 0f),
                new Vector2(140f, 40f));

            TMP_Text eventText = CreateText(
                rowObject.transform,
                "EventText",
                definition != null ? definition.DisplayName : "No scheduled event",
                28f,
                definition != null ? TextColor : MutedColor,
                TextAlignmentOptions.Left,
                new Vector2(0f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 0.5f),
                Vector2.zero,
                Vector2.zero);
            RectTransform eventRect = eventText.rectTransform;
            eventRect.offsetMin = new Vector2(190f, 8f);
            eventRect.offsetMax = new Vector2(-16f, -8f);

            _rowBackgrounds.Add(background);
        }

        private void SelectEntry(int index)
        {
            if (_entries.Count == 0)
            {
                ClearDetail();
                return;
            }

            int clamped = Mathf.Clamp(index, 0, _entries.Count - 1);
            for (int rowIndex = 0; rowIndex < _rowBackgrounds.Count; rowIndex++)
            {
                _rowBackgrounds[rowIndex].color = rowIndex == clamped ? SelectedCardColor : CardColor;
            }

            CalendarDayEntry entry = _entries[clamped];
            CalendarEventDefinitionSO definition = entry.Definition;

            if (_detailDateText != null)
            {
                _detailDateText.text = entry.Date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            }

            if (_detailNameText != null)
            {
                _detailNameText.text = definition != null ? definition.DisplayName : "No event scheduled";
                _detailNameText.color = definition == null
                    ? MutedColor
                    : definition.IsPositive ? GoldColor : PenaltyColor;
            }

            if (_detailShortText != null)
            {
                _detailShortText.text = definition != null
                    ? definition.ShortDescription
                    : "The office has a quiet day.";
            }

            if (_detailLongText != null)
            {
                _detailLongText.text = definition != null
                    ? definition.DetailDescription
                    : "No corporate event is on the books for this date.";
            }

            if (_detailEffectsText != null)
            {
                _detailEffectsText.text = BuildEffectsSummary(definition);
            }
        }

        private void ClearDetail()
        {
            if (_detailDateText != null)
            {
                _detailDateText.text = string.Empty;
            }

            if (_detailNameText != null)
            {
                _detailNameText.text = "No forecast";
            }

            if (_detailShortText != null)
            {
                _detailShortText.text = string.Empty;
            }

            if (_detailLongText != null)
            {
                _detailLongText.text = string.Empty;
            }

            if (_detailEffectsText != null)
            {
                _detailEffectsText.text = string.Empty;
            }
        }

        private static string BuildEffectsSummary(CalendarEventDefinitionSO definition)
        {
            if (definition == null || definition.Effects == null || definition.Effects.Count == 0)
            {
                return $"<color=#{ColorUtility.ToHtmlStringRGB(MutedColor)}>No stat changes.</color>";
            }

            List<string> lines = new List<string>(definition.Effects.Count);
            foreach (EventEffectEntry effect in definition.Effects)
            {
                if (effect == null)
                {
                    continue;
                }

                string color = effect.IsPositive
                    ? ColorUtility.ToHtmlStringRGB(GoldColor)
                    : ColorUtility.ToHtmlStringRGB(PenaltyColor);
                lines.Add($"<color=#{color}>{FormatEffect(effect)}</color>");
            }

            return string.Join("\n", lines);
        }

        private void UpdateButtonDate()
        {
            if (_gameCalendar == null)
            {
                return;
            }

            DateTime date = _gameCalendar.CurrentDate;
            if (_buttonDayText != null)
            {
                _buttonDayText.text = FormatDay(date);
            }

            if (_buttonMonthText != null)
            {
                _buttonMonthText.text = FormatMonth(date);
            }
        }

        /// <summary>Zero-padded day number for the calendar button.</summary>
        public static string FormatDay(DateTime date)
        {
            return date.Day.ToString("00", CultureInfo.InvariantCulture);
        }

        /// <summary>Latin month abbreviation, JAN through DEC.</summary>
        public static string FormatMonth(DateTime date)
        {
            return date.ToString("MMM", CultureInfo.InvariantCulture).ToUpperInvariant();
        }

        private void ResolveLauncherCanvasGroup()
        {
            if (_openButton == null)
            {
                return;
            }

            _launcherCanvasGroup = _openButton.GetComponent<CanvasGroup>();
            if (_launcherCanvasGroup == null)
            {
                _launcherCanvasGroup = _openButton.gameObject.AddComponent<CanvasGroup>();
            }
        }

        private void ResolveLauncherTexts()
        {
            if (_openButton == null)
            {
                return;
            }

            if (_buttonDayText == null)
            {
                _buttonDayText = FindLauncherText("DayText");
            }

            if (_buttonMonthText == null)
            {
                _buttonMonthText = FindLauncherText("MonthText");
            }
        }

        private TMP_Text FindLauncherText(string childName)
        {
            Transform child = _openButton.transform.Find(childName);
            return child != null ? child.GetComponent<TMP_Text>() : null;
        }

        private int FindEntryIndex(long dayIndex)
        {
            for (int index = 0; index < _entries.Count; index++)
            {
                if (_entries[index].DayIndex == dayIndex)
                {
                    return index;
                }
            }

            return -1;
        }

        private void HandleDateChanged(DateTime date)
        {
            UpdateButtonDate();
            if (_isOpen)
            {
                Refresh();
            }
        }

        private void HandleScheduleChanged()
        {
            if (_isOpen)
            {
                Refresh();
            }
        }

        private TMP_Text CreateText(
            Transform parent,
            string name,
            string content,
            float fontSize,
            Color color,
            TextAlignmentOptions alignment,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta)
        {
            GameObject textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            textObject.transform.SetParent(parent, false);

            RectTransform rect = textObject.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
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
            text.raycastTarget = false;
            return text;
        }

        private static string FormatSigned(double value)
        {
            return value.ToString("+0.#;-0.#;0", CultureInfo.InvariantCulture);
        }
    }
}
