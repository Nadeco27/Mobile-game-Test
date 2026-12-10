using System;
using System.IO;
using StudioClock.Calendar;
using StudioClock.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StudioClock.EditorTools
{
    /// <summary>
    /// Builds the HUD card that names today's calendar event and lists its effects.
    /// Kept separate from the HUD builder so the clock layout is never rebuilt.
    /// </summary>
    public static class CalendarEventBannerSetup
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainScene.unity";
        private const string FontPath = "Assets/_Project/Font/W95F SDF.asset";
        private const string BannerName = "ActiveEventBanner";

        private static readonly Color NameColor = new Color32(242, 244, 248, 255);
        private static readonly Color EffectColor = new Color32(126, 226, 160, 255);

        [MenuItem("StudioClock/Build Active Event Banner")]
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
                Scene scene = EditorSceneManager.GetActiveScene();
                if (scene.path != ScenePath)
                {
                    scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                }

                BuildBanner();

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.SaveAssets();

                Debug.Log("[Calendar] Active event banner built under the cash readout.");
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Calendar] Active event banner build failed: {exception}");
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

        private static void BuildBanner()
        {
            GameObject hud = GameObject.Find("Hud");
            if (hud == null)
            {
                throw new IOException("Hud object missing from MainScene.");
            }

            CalendarEventEffectController effectController =
                UnityEngine.Object.FindFirstObjectByType<CalendarEventEffectController>(
                    FindObjectsInactive.Include);
            if (effectController == null)
            {
                throw new IOException("CalendarEventEffectController missing; run Build Calendar System first.");
            }

            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (font == null)
            {
                font = TMP_Settings.defaultFontAsset;
            }

            Transform existing = hud.transform.Find(BannerName);
            if (existing != null)
            {
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
            }

            GameObject root = new GameObject(BannerName, typeof(RectTransform), typeof(ActiveEventBanner));
            root.transform.SetParent(hud.transform, false);

            RectTransform rootRect = root.GetComponent<RectTransform>();
            // Sits just under the cash readout and stays behind floating cash popups.
            rootRect.anchorMin = new Vector2(0.5f, 0f);
            rootRect.anchorMax = new Vector2(0.5f, 0f);
            rootRect.pivot = new Vector2(0.5f, 0f);
            rootRect.anchoredPosition = new Vector2(0f, 690f);
            rootRect.sizeDelta = new Vector2(760f, 64f);

            Transform feedbackAnchor = hud.transform.Find("FeedbackAnchor");
            if (feedbackAnchor != null)
            {
                root.transform.SetSiblingIndex(feedbackAnchor.GetSiblingIndex());
            }

            GameObject card = new GameObject("Card", typeof(RectTransform));
            card.transform.SetParent(root.transform, false);

            RectTransform cardRect = card.GetComponent<RectTransform>();
            cardRect.anchorMin = Vector2.zero;
            cardRect.anchorMax = Vector2.one;
            cardRect.offsetMin = Vector2.zero;
            cardRect.offsetMax = Vector2.zero;

            TMP_Text nameText = CreateText(
                card.transform,
                "EventNameText",
                font,
                "QUARTERLY REVIEW",
                26f,
                NameColor,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 1f),
                Vector2.zero,
                new Vector2(0f, 28f));

            TMP_Text effectText = CreateText(
                card.transform,
                "EventEffectText",
                font,
                "+8% gold output",
                22f,
                EffectColor,
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0.5f, 0f),
                Vector2.zero,
                new Vector2(0f, 34f));

            card.SetActive(false);

            ActiveEventBanner banner = root.GetComponent<ActiveEventBanner>();
            banner.Initialize(effectController, card, nameText, effectText);
        }

        private static TMP_Text CreateText(
            Transform parent,
            string name,
            TMP_FontAsset font,
            string content,
            float fontSize,
            Color color,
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
            text.alignment = TextAlignmentOptions.Center;
            text.text = content;
            text.raycastTarget = false;

            return text;
        }
    }
}
