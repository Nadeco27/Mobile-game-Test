using System;
using System.IO;
using StudioClock.Clock;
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
    /// Authors the stage 2 clock, HUD and feedback prefab into MainScene. Safe to re-run.
    /// </summary>
    public static class Stage2SceneBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainScene.unity";
        private const string PrefabFolder = "Assets/_Project/Prefabs/UI";
        private const string PrefabPath = PrefabFolder + "/FloatingFeedback.prefab";
        private const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
        private const string FaceSpritePath = "UI/Skin/Knob.psd";
        private const string HandSpritePath = "UI/Skin/UISprite.psd";

        private static readonly Color FaceColor = new Color32(18, 23, 34, 255);
        private static readonly Color BezelColor = new Color32(198, 160, 86, 255);
        private static readonly Color TickColor = new Color32(91, 100, 122, 255);
        private static readonly Color HourMinuteColor = new Color32(242, 244, 248, 255);
        private static readonly Color SecondColor = new Color32(255, 90, 95, 255);
        private static readonly Color TextColor = new Color32(242, 244, 248, 255);
        private static readonly Color GoldColor = new Color32(255, 200, 92, 255);

        public static void Build()
        {
            try
            {
                TMP_FontAsset font = LoadFont();
                if (font == null)
                {
                    Debug.LogError("[Stage2] TMP font missing. Import TMP Essential Resources first.");
                    EditorApplication.Exit(2);
                    return;
                }

                Sprite faceSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>(FaceSpritePath);
                Sprite handSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>(HandSpritePath);
                if (faceSprite == null || handSprite == null)
                {
                    Debug.LogError("[Stage2] Built-in UI sprites unavailable.");
                    EditorApplication.Exit(2);
                    return;
                }

                Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

                GameObject safeAreaPanel = GameObject.Find("SafeAreaPanel");
                if (safeAreaPanel == null)
                {
                    Debug.LogError("[Stage2] SafeAreaPanel missing - run Stage1 setup first.");
                    EditorApplication.Exit(1);
                    return;
                }

                GameObject uiRootObject = GameObject.Find("UIRoot");
                if (uiRootObject == null)
                {
                    Debug.LogError("[Stage2] UIRoot missing - run Stage1 setup first.");
                    EditorApplication.Exit(1);
                    return;
                }

                RectTransform uiRoot = (RectTransform)uiRootObject.transform;
                if (uiRoot.parent != safeAreaPanel.transform)
                {
                    // Stage 1 left the content root outside the safe area; content belongs inside it.
                    uiRoot.SetParent(safeAreaPanel.transform, false);
                }

                uiRoot.anchorMin = Vector2.zero;
                uiRoot.anchorMax = Vector2.one;
                uiRoot.offsetMin = Vector2.zero;
                uiRoot.offsetMax = Vector2.zero;

                RemoveIfExists("GameManagers");
                RemoveIfExists("ClockRoot");
                RemoveIfExists("Hud");

                TMP_Text floatingPrefab = BuildFloatingPrefab(font);

                ClockEconomyManager manager = CreateEconomyManager();
                RectTransform clockRoot = CreateClock(uiRoot, manager, faceSprite, handSprite, font);
                CreateHud(uiRoot, manager, font, floatingPrefab);

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, ScenePath);

                Debug.Log("[Stage2] Scene built. ClockRoot children: " + clockRoot.childCount);
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Stage2] Build failed: {exception}");
                EditorApplication.Exit(1);
            }
        }

        private static TMP_FontAsset LoadFont()
        {
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            return font != null ? font : TMP_Settings.defaultFontAsset;
        }

        private static void RemoveIfExists(string objectName)
        {
            GameObject existing = GameObject.Find(objectName);
            if (existing != null)
            {
                UnityEngine.Object.DestroyImmediate(existing);
            }
        }

        private static ClockEconomyManager CreateEconomyManager()
        {
            GameObject managers = new GameObject("GameManagers");
            return managers.AddComponent<ClockEconomyManager>();
        }

        private static RectTransform CreateClock(
            Transform uiRoot,
            ClockEconomyManager manager,
            Sprite faceSprite,
            Sprite handSprite,
            TMP_FontAsset font)
        {
            GameObject clockObject = new GameObject("ClockRoot", typeof(RectTransform));
            clockObject.transform.SetParent(uiRoot, false);

            RectTransform clockRoot = clockObject.GetComponent<RectTransform>();
            clockRoot.anchorMin = new Vector2(0.5f, 0.5f);
            clockRoot.anchorMax = new Vector2(0.5f, 0.5f);
            clockRoot.pivot = new Vector2(0.5f, 0.5f);
            clockRoot.sizeDelta = new Vector2(700f, 700f);
            clockRoot.anchoredPosition = new Vector2(0f, 40f);

            CreateStretchedImage(clockRoot, "Bezel", faceSprite, BezelColor, new Vector2(-22f, -22f), false);
            RectTransform face = CreateStretchedImage(clockRoot, "ClockFace", faceSprite, FaceColor, Vector2.zero, true);
            CreateTickMarks(face, handSprite);
            CreateHand(face, "HourHand", handSprite, new Vector2(20f, 200f), HourMinuteColor);
            CreateHand(face, "MinuteHand", handSprite, new Vector2(14f, 272f), HourMinuteColor);
            RectTransform secondHand = CreateHand(face, "SecondHand", handSprite, new Vector2(5f, 314f), SecondColor);

            WallClockController clock = clockObject.AddComponent<WallClockController>();
            RectTransform hourHand = (RectTransform)face.Find("HourHand");
            RectTransform minuteHand = (RectTransform)face.Find("MinuteHand");
            clock.Initialize(manager, secondHand, minuteHand, hourHand);

            clockObject.AddComponent<ClockClickFeedback>().Initialize(manager, clockRoot);

            return clockRoot;
        }

        private static RectTransform CreateStretchedImage(
            RectTransform parent,
            string name,
            Sprite sprite,
            Color color,
            Vector2 inset,
            bool raycastTarget)
        {
            GameObject imageObject = new GameObject(name, typeof(RectTransform), typeof(Image));
            imageObject.transform.SetParent(parent, false);

            RectTransform rect = imageObject.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset.x, inset.y);
            rect.offsetMax = new Vector2(-inset.x, -inset.y);

            Image image = imageObject.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = raycastTarget;

            return rect;
        }

        private static void CreateTickMarks(RectTransform face, Sprite sprite)
        {
            GameObject ticksObject = new GameObject("Ticks", typeof(RectTransform));
            ticksObject.transform.SetParent(face, false);

            RectTransform ticksRoot = ticksObject.GetComponent<RectTransform>();
            ticksRoot.anchorMin = Vector2.zero;
            ticksRoot.anchorMax = Vector2.one;
            ticksRoot.offsetMin = Vector2.zero;
            ticksRoot.offsetMax = Vector2.zero;

            for (int index = 0; index < 12; index++)
            {
                float angle = index * 30f;
                bool isMajor = index % 3 == 0;
                Vector2 size = isMajor ? new Vector2(8f, 34f) : new Vector2(5f, 20f);
                float radius = isMajor ? 296f : 300f;

                GameObject tickObject = new GameObject($"Tick{index:00}", typeof(RectTransform), typeof(Image));
                tickObject.transform.SetParent(ticksRoot, false);

                RectTransform tickRect = tickObject.GetComponent<RectTransform>();
                tickRect.anchorMin = new Vector2(0.5f, 0.5f);
                tickRect.anchorMax = new Vector2(0.5f, 0.5f);
                tickRect.pivot = new Vector2(0.5f, 0.5f);
                tickRect.sizeDelta = size;
                tickRect.anchoredPosition = new Vector2(
                    Mathf.Sin(angle * Mathf.Deg2Rad) * radius,
                    Mathf.Cos(angle * Mathf.Deg2Rad) * radius);
                tickRect.localEulerAngles = new Vector3(0f, 0f, -angle);

                Image tickImage = tickObject.GetComponent<Image>();
                tickImage.sprite = sprite;
                tickImage.color = TickColor;
                tickImage.raycastTarget = false;
            }
        }

        private static RectTransform CreateHand(
            RectTransform parent,
            string name,
            Sprite sprite,
            Vector2 size,
            Color color)
        {
            GameObject handObject = new GameObject(name, typeof(RectTransform), typeof(Image));
            handObject.transform.SetParent(parent, false);

            RectTransform rect = handObject.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.sizeDelta = size;
            rect.anchoredPosition = Vector2.zero;
            rect.localEulerAngles = Vector3.zero;

            Image image = handObject.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;

            return rect;
        }

        private static TMP_Text BuildFloatingPrefab(TMP_FontAsset font)
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Prefabs"))
            {
                AssetDatabase.CreateFolder("Assets/_Project", "Prefabs");
            }

            if (!AssetDatabase.IsValidFolder(PrefabFolder))
            {
                AssetDatabase.CreateFolder("Assets/_Project/Prefabs", "UI");
            }

            GameObject root = new GameObject("FloatingFeedback", typeof(RectTransform), typeof(CanvasGroup));

            RectTransform rect = root.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(320f, 90f);

            TextMeshProUGUI text = root.AddComponent<TextMeshProUGUI>();
            text.font = font;
            text.fontSize = 52f;
            text.alignment = TextAlignmentOptions.Center;
            text.color = GoldColor;
            text.text = "+1s";
            text.raycastTarget = false;

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            UnityEngine.Object.DestroyImmediate(root);

            GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefabAsset == null)
            {
                throw new IOException($"Floating feedback prefab could not be saved at {PrefabPath}.");
            }

            return prefabAsset.GetComponent<TMP_Text>();
        }

        private static void CreateHud(
            Transform uiRoot,
            ClockEconomyManager manager,
            TMP_FontAsset font,
            TMP_Text floatingPrefab)
        {
            GameObject hudObject = new GameObject("Hud", typeof(RectTransform));
            hudObject.transform.SetParent(uiRoot, false);

            RectTransform hudRoot = hudObject.GetComponent<RectTransform>();
            hudRoot.anchorMin = Vector2.zero;
            hudRoot.anchorMax = Vector2.one;
            hudRoot.offsetMin = Vector2.zero;
            hudRoot.offsetMax = Vector2.zero;

            TMP_Text timeText = CreateText(
                hudRoot,
                "TimeText",
                font,
                "00:00:00",
                68f,
                TextColor,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -36f),
                new Vector2(760f, 100f));

            TMP_Text goldText = CreateText(
                hudRoot,
                "GoldText",
                font,
                "0",
                76f,
                GoldColor,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 56f),
                new Vector2(760f, 120f));

            GameObject anchorObject = new GameObject("FeedbackAnchor", typeof(RectTransform));
            anchorObject.transform.SetParent(hudRoot, false);

            RectTransform feedbackAnchor = anchorObject.GetComponent<RectTransform>();
            feedbackAnchor.anchorMin = new Vector2(0.5f, 0.5f);
            feedbackAnchor.anchorMax = new Vector2(0.5f, 0.5f);
            feedbackAnchor.pivot = new Vector2(0.5f, 0.5f);
            feedbackAnchor.sizeDelta = new Vector2(10f, 10f);
            feedbackAnchor.anchoredPosition = new Vector2(0f, 360f);

            hudObject.AddComponent<ClockHudView>().Initialize(
                manager,
                timeText,
                goldText,
                feedbackAnchor,
                floatingPrefab);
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
            text.alignment = TextAlignmentOptions.Center;
            text.text = content;
            text.color = color;
            text.raycastTarget = false;

            return text;
        }
    }
}
