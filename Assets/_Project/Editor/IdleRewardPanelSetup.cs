using System;
using System.IO;
using EasyTextEffects;
using EasyTextEffects.Effects;
using StudioClock.Core;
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
    /// Builds the idle reward overlay: dim backdrop, dark panel, animated title, away line,
    /// cash/time cards and the claim button. Re-running replaces only the generated overlay.
    /// </summary>
    public static class IdleRewardPanelSetup
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainScene.unity";
        private const string FontPath = "Assets/_Project/Font/W95F SDF.asset";
        private const string CashIconPath = "Assets/_Project/Art/Sprites/Cash.png";
        private const string TimeIconPath = "Assets/_Project/Art/Sprites/Clock.png";
        private const string WaveEffectPath = "Assets/Samples/Easy Text Effects/Effects/Move_Wave.asset";
        private const string RainbowEffectPath = "Assets/_Project/Effects/Color_Rainbow.asset";
        private const string OverlayName = "IdleRewardOverlay";

        private static readonly Color TextColor = new Color32(242, 244, 248, 255);
        private static readonly Color MutedColor = new Color32(150, 160, 180, 255);
        private static readonly Color GoldColor = new Color32(255, 200, 92, 255);
        private static readonly Color ClaimTextColor = new Color32(18, 23, 34, 255);
        private static readonly Color OverlayColor = new Color32(8, 11, 18, 236);
        private static readonly Color PanelColor = new Color32(20, 26, 40, 255);
        private static readonly Color CardColor = new Color32(28, 34, 48, 255);
        private static readonly Color BorderColor = new Color32(255, 200, 92, 115);

        [MenuItem("StudioClock/Build Idle Reward Panel")]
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
                TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
                if (font == null)
                {
                    font = TMP_Settings.defaultFontAsset;
                }

                if (font == null)
                {
                    throw new IOException("TMP font missing. Import TMP Essential Resources first.");
                }

                Sprite cashIcon = LoadSprite(CashIconPath);
                Sprite timeIcon = LoadSprite(TimeIconPath);
                TextEffectInstance wave = LoadEffect(WaveEffectPath);
                TextEffectInstance rainbow = LoadEffect(RainbowEffectPath);

                Scene scene = EditorSceneManager.GetActiveScene();
                if (scene.path != ScenePath)
                {
                    scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                }

                GameObject uiRootObject = GameObject.Find("UIRoot");
                if (uiRootObject == null)
                {
                    throw new IOException("UIRoot missing - run the stage 3 builder first.");
                }

                RectTransform uiRoot = (RectTransform)uiRootObject.transform;
                Transform existing = uiRoot.Find(OverlayName);
                if (existing != null)
                {
                    UnityEngine.Object.DestroyImmediate(existing.gameObject);
                }

                IdleRewardPanel panel = BuildOverlay(
                    uiRoot,
                    font,
                    cashIcon,
                    timeIcon,
                    wave,
                    rainbow,
                    out CanvasGroup canvasGroup,
                    out RectTransform panelRect,
                    out TextEffect titleEffect,
                    out TMP_Text awayText,
                    out TMP_Text cashText,
                    out TMP_Text timeText,
                    out Button claimButton,
                    out RectTransform confettiRoot);

                WirePanel(
                    panel,
                    canvasGroup,
                    panelRect,
                    titleEffect,
                    awayText,
                    cashText,
                    timeText,
                    claimButton,
                    confettiRoot,
                    cashIcon,
                    timeIcon);

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.SaveAssets();

                Debug.Log("[IdleReward] Panel built under UIRoot with wave + rainbow title.");
            }
            catch (Exception exception)
            {
                Debug.LogError($"[IdleReward] Panel setup failed: {exception}");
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

        private static IdleRewardPanel BuildOverlay(
            RectTransform uiRoot,
            TMP_FontAsset font,
            Sprite cashIcon,
            Sprite timeIcon,
            TextEffectInstance wave,
            TextEffectInstance rainbow,
            out CanvasGroup canvasGroup,
            out RectTransform panelRect,
            out TextEffect titleEffect,
            out TMP_Text awayText,
            out TMP_Text cashText,
            out TMP_Text timeText,
            out Button claimButton,
            out RectTransform confettiRoot)
        {
            GameObject overlayObject = new GameObject(
                OverlayName,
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

            canvasGroup = overlayObject.GetComponent<CanvasGroup>();
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;

            // Sits before the panel so the icon burst starts behind it and escapes the edges.
            GameObject confettiObject = new GameObject("ConfettiRoot", typeof(RectTransform));
            confettiObject.transform.SetParent(overlayObject.transform, false);
            confettiRoot = confettiObject.GetComponent<RectTransform>();
            confettiRoot.anchorMin = Vector2.zero;
            confettiRoot.anchorMax = Vector2.one;
            confettiRoot.offsetMin = Vector2.zero;
            confettiRoot.offsetMax = Vector2.zero;

            GameObject panelObject = new GameObject(
                "Panel",
                typeof(RectTransform),
                typeof(Image),
                typeof(Outline));
            panelObject.transform.SetParent(overlayObject.transform, false);

            panelRect = panelObject.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.pivot = new Vector2(0.5f, 0.5f);
            panelRect.anchoredPosition = new Vector2(0f, -20f);
            panelRect.sizeDelta = new Vector2(920f, 1000f);

            Image panelImage = panelObject.GetComponent<Image>();
            panelImage.color = PanelColor;

            Outline panelOutline = panelObject.GetComponent<Outline>();
            panelOutline.effectColor = BorderColor;
            panelOutline.effectDistance = new Vector2(3f, -3f);

            GameObject accentObject = new GameObject("TopAccent", typeof(RectTransform), typeof(Image));
            accentObject.transform.SetParent(panelObject.transform, false);
            RectTransform accentRect = accentObject.GetComponent<RectTransform>();
            accentRect.anchorMin = new Vector2(0f, 1f);
            accentRect.anchorMax = new Vector2(1f, 1f);
            accentRect.pivot = new Vector2(0.5f, 1f);
            accentRect.anchoredPosition = Vector2.zero;
            accentRect.sizeDelta = new Vector2(0f, 6f);
            Image accentImage = accentObject.GetComponent<Image>();
            accentImage.color = GoldColor;
            accentImage.raycastTarget = false;

            GameObject titleObject = new GameObject(
                "TitleText",
                typeof(RectTransform),
                typeof(TextMeshProUGUI),
                typeof(TextEffect));
            titleObject.transform.SetParent(panelObject.transform, false);
            ConfigureRect(
                titleObject.GetComponent<RectTransform>(),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -56f),
                new Vector2(840f, 100f));

            TextMeshProUGUI titleText = titleObject.GetComponent<TextMeshProUGUI>();
            titleText.font = font;
            titleText.fontSize = 60f;
            titleText.fontStyle = FontStyles.Bold;
            titleText.color = GoldColor;
            titleText.alignment = TextAlignmentOptions.Center;
            titleText.text = "IDLE REWARD";
            titleText.raycastTarget = false;

            titleEffect = titleObject.GetComponent<TextEffect>();
            ConfigureTitleEffects(titleEffect, titleText, wave, rainbow);

            awayText = CreateText(
                panelObject.transform,
                "AwayText",
                font,
                "You were away for 2h 15m",
                26f,
                MutedColor,
                TextAlignmentOptions.Center,
                new Vector2(0f, -156f),
                new Vector2(840f, 44f));

            GameObject cardsObject = new GameObject("Cards", typeof(RectTransform));
            cardsObject.transform.SetParent(panelObject.transform, false);
            ConfigureRect(
                cardsObject.GetComponent<RectTransform>(),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -214f),
                new Vector2(860f, 440f));

            cashText = BuildCard(
                cardsObject.transform,
                font,
                "CashCard",
                cashIcon,
                true,
                "IDLE CASH",
                "1.2K",
                new Vector2(0f, 1f),
                new Vector2(0f, 1f));

            timeText = BuildCard(
                cardsObject.transform,
                font,
                "TimeCard",
                timeIcon,
                false,
                "IDLE TIME",
                "02:15:00",
                new Vector2(1f, 1f),
                new Vector2(1f, 1f));

            claimButton = BuildClaimButton(panelObject.transform, font);
            return overlayObject.GetComponent<IdleRewardPanel>() ??
                overlayObject.AddComponent<IdleRewardPanel>();
        }

        private static TMP_Text BuildCard(
            Transform parent,
            TMP_FontAsset font,
            string name,
            Sprite icon,
            bool isCash,
            string label,
            string amount,
            Vector2 anchor,
            Vector2 pivot)
        {
            GameObject cardObject = new GameObject(
                name,
                typeof(RectTransform),
                typeof(Image),
                typeof(Outline));
            cardObject.transform.SetParent(parent, false);

            RectTransform cardRect = cardObject.GetComponent<RectTransform>();
            ConfigureRect(
                cardRect,
                anchor,
                anchor,
                pivot,
                Vector2.zero,
                new Vector2(400f, 440f));

            Image cardImage = cardObject.GetComponent<Image>();
            cardImage.color = CardColor;

            Outline cardOutline = cardObject.GetComponent<Outline>();
            cardOutline.effectColor = new Color(BorderColor.r, BorderColor.g, BorderColor.b, 0.22f);
            cardOutline.effectDistance = new Vector2(2f, -2f);

            GameObject iconObject = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconObject.transform.SetParent(cardObject.transform, false);
            ConfigureRect(
                iconObject.GetComponent<RectTransform>(),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, isCash ? -52f : -44f),
                isCash ? new Vector2(268f, 116f) : new Vector2(132f, 132f));

            Image iconImage = iconObject.GetComponent<Image>();
            iconImage.sprite = icon;
            iconImage.preserveAspect = true;
            iconImage.raycastTarget = false;

            TMP_Text amountText = CreateText(
                cardObject.transform,
                "Amount",
                font,
                amount,
                46f,
                GoldColor,
                TextAlignmentOptions.Center,
                new Vector2(0f, -218f),
                new Vector2(360f, 64f));
            amountText.fontStyle = FontStyles.Bold;

            TMP_Text labelText = CreateText(
                cardObject.transform,
                "Label",
                font,
                label,
                24f,
                MutedColor,
                TextAlignmentOptions.Center,
                new Vector2(0f, -302f),
                new Vector2(360f, 40f));
            labelText.characterSpacing = 6f;

            return amountText;
        }

        private static Button BuildClaimButton(Transform parent, TMP_FontAsset font)
        {
            GameObject buttonObject = new GameObject(
                "ClaimButton",
                typeof(RectTransform),
                typeof(Image),
                typeof(Button));
            buttonObject.transform.SetParent(parent, false);

            RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
            ConfigureRect(
                buttonRect,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 80f),
                new Vector2(460f, 116f));

            Image buttonImage = buttonObject.GetComponent<Image>();
            buttonImage.color = GoldColor;

            Button button = buttonObject.GetComponent<Button>();
            button.targetGraphic = buttonImage;

            TMP_Text label = CreateText(
                buttonObject.transform,
                "ClaimLabel",
                font,
                "CLAIM",
                42f,
                ClaimTextColor,
                TextAlignmentOptions.Center,
                Vector2.zero,
                Vector2.zero);
            RectTransform labelRect = label.rectTransform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;
            label.fontStyle = FontStyles.Bold;
            label.characterSpacing = 4f;

            return button;
        }

        private static void ConfigureTitleEffects(
            TextEffect textEffect,
            TMP_Text titleText,
            TextEffectInstance wave,
            TextEffectInstance rainbow)
        {
            SerializedObject serialized = new SerializedObject(textEffect);
            serialized.FindProperty("text").objectReferenceValue = titleText;
            serialized.FindProperty("usePreset").boolValue = false;
            serialized.FindProperty("updatesPerSecond").intValue = 60;

            SerializedProperty entries = serialized.FindProperty("globalEffects");
            entries.arraySize = 2;
            SetGlobalEffect(entries.GetArrayElementAtIndex(0), wave);
            SetGlobalEffect(entries.GetArrayElementAtIndex(1), rainbow);

            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(textEffect);
        }

        private static void SetGlobalEffect(SerializedProperty entry, TextEffectInstance effect)
        {
            entry.FindPropertyRelative("triggerWhen").enumValueIndex = 0;
            entry.FindPropertyRelative("effect").objectReferenceValue = effect;
            entry.FindPropertyRelative("overrideTagEffects").boolValue = false;
        }

        private static void WirePanel(
            IdleRewardPanel panel,
            CanvasGroup canvasGroup,
            RectTransform panelRect,
            TextEffect titleEffect,
            TMP_Text awayText,
            TMP_Text cashText,
            TMP_Text timeText,
            Button claimButton,
            RectTransform confettiRoot,
            Sprite cashIcon,
            Sprite timeIcon)
        {
            SaveSystem saveSystem = UnityEngine.Object.FindFirstObjectByType<SaveSystem>(
                FindObjectsInactive.Include);
            if (saveSystem == null)
            {
                throw new IOException("SaveSystem missing from MainScene.");
            }

            SerializedObject serialized = new SerializedObject(panel);
            serialized.FindProperty("_saveSystem").objectReferenceValue = saveSystem;
            serialized.FindProperty("_cashIcon").objectReferenceValue = cashIcon;
            serialized.FindProperty("_timeIcon").objectReferenceValue = timeIcon;
            serialized.FindProperty("_canvasGroup").objectReferenceValue = canvasGroup;
            serialized.FindProperty("_panelRect").objectReferenceValue = panelRect;
            serialized.FindProperty("_titleEffect").objectReferenceValue = titleEffect;
            serialized.FindProperty("_awayText").objectReferenceValue = awayText;
            serialized.FindProperty("_cashText").objectReferenceValue = cashText;
            serialized.FindProperty("_timeText").objectReferenceValue = timeText;
            serialized.FindProperty("_claimButton").objectReferenceValue = claimButton;
            serialized.FindProperty("_confettiRoot").objectReferenceValue = confettiRoot;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(panel);
        }

        private static Sprite LoadSprite(string path)
        {
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
            {
                throw new IOException($"Sprite missing at {path}.");
            }

            return sprite;
        }

        private static TextEffectInstance LoadEffect(string path)
        {
            TextEffectInstance effect = AssetDatabase.LoadAssetAtPath<TextEffectInstance>(path);
            if (effect == null)
            {
                throw new IOException($"Text effect missing at {path}.");
            }

            return effect;
        }

        private static TMP_Text CreateText(
            Transform parent,
            string name,
            TMP_FontAsset font,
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
            ConfigureRect(
                rect,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                anchoredPosition,
                sizeDelta);

            TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
            text.font = font;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = alignment;
            text.text = content;
            text.raycastTarget = false;
            return text;
        }

        private static void ConfigureRect(
            RectTransform rect,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = sizeDelta;
        }
    }
}
