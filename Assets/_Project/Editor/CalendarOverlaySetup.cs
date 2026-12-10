using System;
using StudioClock.Calendar;
using StudioClock.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace StudioClock.EditorTools
{
    /// <summary>
    /// Adds the HUD date launcher and the full-screen calendar overlay to MainScene.
    /// Re-running replaces only the generated objects and re-links the controller.
    /// </summary>
    public static class CalendarOverlaySetup
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainScene.unity";
        private const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
        private const string LauncherSpritePath = "Assets/_Project/Art/Sprites/Calendar.png";

        private static readonly Color TextColor = new Color32(242, 244, 248, 255);
        private static readonly Color MutedColor = new Color32(150, 160, 180, 255);
        private static readonly Color GoldColor = new Color32(255, 200, 92, 255);
        private static readonly Color LauncherTextColor = new Color32(18, 23, 34, 255);
        private static readonly Color OverlayColor = new Color32(8, 11, 18, 248);
        private static readonly Color DetailColor = new Color32(20, 26, 40, 255);
        private static readonly Color CloseColor = new Color32(58, 70, 96, 255);

        [MenuItem("StudioClock/Build Calendar Overlay")]
        public static void SetupFromMenu()
        {
            Execute(false);
        }

        public static void Build()
        {
            Execute(true);
        }

        private static void Execute(bool exitWhenDone)
        {
            int exitCode = 0;

            try
            {
                TMP_FontAsset font = LoadFont();
                if (font == null)
                {
                    throw new InvalidOperationException("TMP font missing. Import TMP Essential Resources first.");
                }

                Scene scene = EditorSceneManager.GetActiveScene();
                if (scene.path != ScenePath)
                {
                    scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                }

                GameObject hudObject = GameObject.Find("Hud");
                GameObject uiRootObject = GameObject.Find("UIRoot");
                if (hudObject == null || uiRootObject == null)
                {
                    throw new InvalidOperationException("Hud or UIRoot missing - run stage 3 builder first.");
                }

                RectTransform hud = (RectTransform)hudObject.transform;
                RectTransform uiRoot = (RectTransform)uiRootObject.transform;

                Sprite launcherSprite = LoadLauncherSprite();

                RemoveChild(hud, "CalendarButton");
                RemoveChild(uiRoot, "CalendarOverlay");

                Button openButton = BuildLauncher(
                    hud,
                    font,
                    launcherSprite,
                    out TMP_Text buttonDayText,
                    out TMP_Text buttonMonthText);
                CalendarOverlayController controller = BuildOverlay(
                    uiRoot,
                    font,
                    out CanvasGroup panelCanvasGroup,
                    out Button closeButton,
                    out TMP_Text headerDateText,
                    out RectTransform listContent,
                    out TMP_Text detailDateText,
                    out TMP_Text detailNameText,
                    out TMP_Text detailShortText,
                    out TMP_Text detailLongText,
                    out TMP_Text detailEffectsText);

                WireController(
                    controller,
                    openButton,
                    buttonDayText,
                    buttonMonthText,
                    panelCanvasGroup,
                    closeButton,
                    headerDateText,
                    listContent,
                    detailDateText,
                    detailNameText,
                    detailShortText,
                    detailLongText,
                    detailEffectsText,
                    font);

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.SaveAssets();

                Debug.Log("[Calendar] Overlay built: Hud/CalendarButton + UIRoot/CalendarOverlay.");
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Calendar] Overlay setup failed: {exception}");
                exitCode = 1;
            }
            finally
            {
                if (exitWhenDone)
                {
                    EditorApplication.Exit(exitCode);
                }
            }
        }

        private static TMP_FontAsset LoadFont()
        {
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            return font != null ? font : TMP_Settings.defaultFontAsset;
        }

        private static Sprite LoadLauncherSprite()
        {
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(LauncherSpritePath);
            if (sprite == null)
            {
                throw new InvalidOperationException(
                    $"Calendar launcher sprite missing at {LauncherSpritePath}.");
            }

            return sprite;
        }

        private static Button BuildLauncher(
            RectTransform hud,
            TMP_FontAsset font,
            Sprite sprite,
            out TMP_Text dayText,
            out TMP_Text monthText)
        {
            GameObject buttonObject = new GameObject(
                "CalendarButton",
                typeof(RectTransform),
                typeof(Image),
                typeof(Button));
            buttonObject.transform.SetParent(hud, false);

            RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
            buttonRect.anchorMin = new Vector2(0f, 1f);
            buttonRect.anchorMax = new Vector2(0f, 1f);
            buttonRect.pivot = new Vector2(0f, 1f);
            buttonRect.anchoredPosition = new Vector2(24f, -24f);
            buttonRect.sizeDelta = new Vector2(128f, 160f);

            Image buttonImage = buttonObject.GetComponent<Image>();
            buttonImage.sprite = sprite;
            buttonImage.color = Color.white;
            buttonImage.preserveAspect = true;

            Button button = buttonObject.GetComponent<Button>();
            button.targetGraphic = buttonImage;

            dayText = CreateText(
                buttonObject.transform,
                "DayText",
                font,
                "09",
                44f,
                LauncherTextColor,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, -19f),
                new Vector2(90f, 42f));

            monthText = CreateText(
                buttonObject.transform,
                "MonthText",
                font,
                "DEC",
                26f,
                LauncherTextColor,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, -57.3f),
                new Vector2(90f, 42f));

            return button;
        }

        private static CalendarOverlayController BuildOverlay(
            RectTransform uiRoot,
            TMP_FontAsset font,
            out CanvasGroup panelCanvasGroup,
            out Button closeButton,
            out TMP_Text headerDateText,
            out RectTransform listContent,
            out TMP_Text detailDateText,
            out TMP_Text detailNameText,
            out TMP_Text detailShortText,
            out TMP_Text detailLongText,
            out TMP_Text detailEffectsText)
        {
            GameObject overlayObject = new GameObject(
                "CalendarOverlay",
                typeof(RectTransform),
                typeof(Image),
                typeof(CanvasGroup));
            overlayObject.transform.SetParent(uiRoot, false);
            overlayObject.transform.SetAsLastSibling();

            RectTransform overlayRect = overlayObject.GetComponent<RectTransform>();
            overlayRect.anchorMin = Vector2.zero;
            overlayRect.anchorMax = Vector2.one;
            overlayRect.offsetMin = Vector2.zero;
            overlayRect.offsetMax = Vector2.zero;

            Image overlayImage = overlayObject.GetComponent<Image>();
            overlayImage.color = OverlayColor;
            overlayImage.raycastTarget = true;

            panelCanvasGroup = overlayObject.GetComponent<CanvasGroup>();
            panelCanvasGroup.alpha = 0f;
            panelCanvasGroup.interactable = false;
            panelCanvasGroup.blocksRaycasts = false;

            TMP_Text headerText = CreateText(
                overlayObject.transform,
                "Header",
                font,
                "CALENDAR",
                46f,
                GoldColor,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -28f),
                new Vector2(600f, 64f));
            headerText.fontStyle = FontStyles.Bold;

            headerDateText = CreateText(
                overlayObject.transform,
                "HeaderDate",
                font,
                "01/01/2000",
                28f,
                MutedColor,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -104f),
                new Vector2(600f, 44f));

            closeButton = CreateCloseButton(overlayObject.transform, font);

            RectTransform scrollRect = CreateScrollView(overlayObject.transform, out listContent);
            Debug.Log($"[Calendar] Overlay list area {scrollRect.rect.width}x{scrollRect.rect.height}.");

            GameObject detailObject = new GameObject(
                "DetailPanel",
                typeof(RectTransform),
                typeof(Image));
            detailObject.transform.SetParent(overlayObject.transform, false);
            RectTransform detailRect = detailObject.GetComponent<RectTransform>();
            detailRect.anchorMin = new Vector2(0f, 0f);
            detailRect.anchorMax = new Vector2(1f, 0f);
            detailRect.pivot = new Vector2(0.5f, 0f);
            detailRect.anchoredPosition = new Vector2(0f, 24f);
            detailRect.sizeDelta = new Vector2(-48f, 640f);

            Image detailImage = detailObject.GetComponent<Image>();
            detailImage.color = DetailColor;

            detailDateText = CreateText(
                detailObject.transform,
                "DetailDate",
                font,
                "01/01/2000",
                24f,
                MutedColor,
                TextAlignmentOptions.Left,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(24f, -20f),
                new Vector2(920f, 36f));

            detailNameText = CreateText(
                detailObject.transform,
                "DetailName",
                font,
                "Event name",
                40f,
                GoldColor,
                TextAlignmentOptions.Left,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(24f, -58f),
                new Vector2(984f, 58f));
            detailNameText.fontStyle = FontStyles.Bold;

            detailShortText = CreateText(
                detailObject.transform,
                "DetailShort",
                font,
                "Short description",
                28f,
                TextColor,
                TextAlignmentOptions.Left,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(24f, -124f),
                new Vector2(984f, 64f));

            detailLongText = CreateText(
                detailObject.transform,
                "DetailLong",
                font,
                "Detail description",
                24f,
                MutedColor,
                TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(24f, -196f),
                new Vector2(984f, 150f));

            detailEffectsText = CreateText(
                detailObject.transform,
                "DetailEffects",
                font,
                "Effects",
                26f,
                TextColor,
                TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(24f, -358f),
                new Vector2(984f, 260f));

            CalendarOverlayController controller = overlayObject.AddComponent<CalendarOverlayController>();
            return controller;
        }

        private static Button CreateCloseButton(Transform parent, TMP_FontAsset font)
        {
            GameObject buttonObject = new GameObject(
                "CloseButton",
                typeof(RectTransform),
                typeof(Image),
                typeof(Button));
            buttonObject.transform.SetParent(parent, false);

            RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
            buttonRect.anchorMin = new Vector2(1f, 1f);
            buttonRect.anchorMax = new Vector2(1f, 1f);
            buttonRect.pivot = new Vector2(1f, 1f);
            buttonRect.anchoredPosition = new Vector2(-24f, -24f);
            buttonRect.sizeDelta = new Vector2(96f, 96f);

            Image buttonImage = buttonObject.GetComponent<Image>();
            buttonImage.color = CloseColor;

            Button button = buttonObject.GetComponent<Button>();
            button.targetGraphic = buttonImage;

            CreateText(
                buttonObject.transform,
                "X",
                font,
                "X",
                46f,
                TextColor,
                TextAlignmentOptions.Center,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero);

            return button;
        }

        private static RectTransform CreateScrollView(Transform parent, out RectTransform content)
        {
            GameObject scrollObject = new GameObject(
                "ScrollView",
                typeof(RectTransform),
                typeof(ScrollRect));
            scrollObject.transform.SetParent(parent, false);
            RectTransform scrollRect = scrollObject.GetComponent<RectTransform>();
            scrollRect.anchorMin = Vector2.zero;
            scrollRect.anchorMax = Vector2.one;
            scrollRect.offsetMin = new Vector2(24f, 720f);
            scrollRect.offsetMax = new Vector2(-24f, -160f);

            GameObject viewportObject = new GameObject(
                "Viewport",
                typeof(RectTransform),
                typeof(Image),
                typeof(RectMask2D));
            viewportObject.transform.SetParent(scrollObject.transform, false);
            RectTransform viewportRect = viewportObject.GetComponent<RectTransform>();
            viewportRect.anchorMin = Vector2.zero;
            viewportRect.anchorMax = Vector2.one;
            viewportRect.offsetMin = Vector2.zero;
            viewportRect.offsetMax = Vector2.zero;

            Image viewportImage = viewportObject.GetComponent<Image>();
            viewportImage.color = new Color(0f, 0f, 0f, 0f);
            viewportImage.raycastTarget = true;

            GameObject contentObject = new GameObject(
                "Content",
                typeof(RectTransform),
                typeof(VerticalLayoutGroup),
                typeof(ContentSizeFitter));
            contentObject.transform.SetParent(viewportObject.transform, false);
            content = contentObject.GetComponent<RectTransform>();
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;

            VerticalLayoutGroup layout = contentObject.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(8, 8, 8, 8);
            layout.spacing = 12f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            ContentSizeFitter fitter = contentObject.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect scroll = scrollObject.GetComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = viewportRect;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.inertia = true;
            scroll.scrollSensitivity = 30f;

            return scrollRect;
        }

        private static void WireController(
            CalendarOverlayController controller,
            Button openButton,
            TMP_Text buttonDayText,
            TMP_Text buttonMonthText,
            CanvasGroup panelCanvasGroup,
            Button closeButton,
            TMP_Text headerDateText,
            RectTransform listContent,
            TMP_Text detailDateText,
            TMP_Text detailNameText,
            TMP_Text detailShortText,
            TMP_Text detailLongText,
            TMP_Text detailEffectsText,
            TMP_FontAsset font)
        {
            GameCalendar calendar = UnityEngine.Object.FindFirstObjectByType<GameCalendar>(
                FindObjectsInactive.Include);
            CalendarScheduler scheduler = UnityEngine.Object.FindFirstObjectByType<CalendarScheduler>(
                FindObjectsInactive.Include);

            if (calendar == null || scheduler == null)
            {
                throw new InvalidOperationException("Calendar managers missing; run Build Calendar System first.");
            }

            SerializedObject serialized = new SerializedObject(controller);
            serialized.FindProperty("_gameCalendar").objectReferenceValue = calendar;
            serialized.FindProperty("_scheduler").objectReferenceValue = scheduler;
            serialized.FindProperty("_openButton").objectReferenceValue = openButton;
            serialized.FindProperty("_buttonDayText").objectReferenceValue = buttonDayText;
            serialized.FindProperty("_buttonMonthText").objectReferenceValue = buttonMonthText;
            serialized.FindProperty("_panelCanvasGroup").objectReferenceValue = panelCanvasGroup;
            serialized.FindProperty("_closeButton").objectReferenceValue = closeButton;
            serialized.FindProperty("_headerDateText").objectReferenceValue = headerDateText;
            serialized.FindProperty("_listContent").objectReferenceValue = listContent;
            serialized.FindProperty("_detailDateText").objectReferenceValue = detailDateText;
            serialized.FindProperty("_detailNameText").objectReferenceValue = detailNameText;
            serialized.FindProperty("_detailShortText").objectReferenceValue = detailShortText;
            serialized.FindProperty("_detailLongText").objectReferenceValue = detailLongText;
            serialized.FindProperty("_detailEffectsText").objectReferenceValue = detailEffectsText;
            serialized.FindProperty("_font").objectReferenceValue = font;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(controller);
        }

        private static TMP_Text CreateText(
            Transform parent,
            string name,
            TMP_FontAsset font,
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
            text.font = font;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = alignment;
            text.text = content;
            text.raycastTarget = false;

            return text;
        }

        private static void RemoveChild(Transform parent, string childName)
        {
            Transform existing = parent.Find(childName);
            if (existing != null)
            {
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
            }
        }
    }
}
