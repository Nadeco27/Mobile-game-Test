using System;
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
    /// Wires the stage 4 bottom sheet controls into MainScene: controller, drag handle and toggle button.
    /// Re-running replaces the generated children and re-links the serialized references.
    /// </summary>
    public static class UpgradeSheetSetup
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainScene.unity";
        private const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

        private static readonly Color HandleColor = new Color32(91, 100, 122, 255);
        private static readonly Color ButtonColor = new Color32(198, 160, 86, 255);
        private static readonly Color ButtonTextColor = new Color32(18, 23, 34, 255);

        public static void Build()
        {
            try
            {
                TMP_FontAsset font = LoadFont();
                if (font == null)
                {
                    Debug.LogError("[SheetSetup] TMP font missing.");
                    EditorApplication.Exit(2);
                    return;
                }

                Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                GameObject sheetObject = GameObject.Find("UpgradeSheet");
                if (sheetObject == null)
                {
                    Debug.LogError("[SheetSetup] UpgradeSheet missing - run stage 3 builder first.");
                    EditorApplication.Exit(1);
                    return;
                }

                RectTransform sheetRect = (RectTransform)sheetObject.transform;
                ConfigureHeader(sheetRect);

                RemoveChild(sheetRect, "DragHandle");
                RemoveChild(sheetRect, "ToggleButton");

                Image handleImage = CreateDragHandle(sheetRect);
                Button toggleButton = CreateToggleButton(sheetRect, font, out RectTransform arrowTransform);

                UpgradeSheetController controller = sheetObject.GetComponent<UpgradeSheetController>();
                if (controller == null)
                {
                    controller = sheetObject.AddComponent<UpgradeSheetController>();
                }

                WireController(controller, sheetRect, toggleButton, arrowTransform);
                WireDragHandle(handleImage.gameObject, controller);

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.SaveAssets();

                Debug.Log("[SheetSetup] Sheet controls wired. Closed 120 / Open 560 / Expanded 820.");
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogError($"[SheetSetup] Failed: {exception}");
                EditorApplication.Exit(1);
            }
        }

        private static TMP_FontAsset LoadFont()
        {
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            return font != null ? font : TMP_Settings.defaultFontAsset;
        }

        private static void ConfigureHeader(RectTransform sheet)
        {
            Transform headerTransform = sheet.Find("Header");
            if (headerTransform == null)
            {
                throw new InvalidOperationException("Header child missing on UpgradeSheet.");
            }

            RectTransform headerRect = (RectTransform)headerTransform;
            headerRect.anchoredPosition = new Vector2(0f, -38f);
            headerRect.sizeDelta = new Vector2(480f, 46f);

            TMP_Text headerText = headerTransform.GetComponent<TMP_Text>();
            if (headerText != null)
            {
                headerText.fontSize = 34f;
            }
        }

        private static Image CreateDragHandle(RectTransform sheet)
        {
            GameObject handleObject = new GameObject(
                "DragHandle",
                typeof(RectTransform),
                typeof(Image),
                typeof(UpgradeSheetDragHandle));
            handleObject.transform.SetParent(sheet, false);

            RectTransform handleRect = handleObject.GetComponent<RectTransform>();
            handleRect.anchorMin = new Vector2(0.5f, 1f);
            handleRect.anchorMax = new Vector2(0.5f, 1f);
            handleRect.pivot = new Vector2(0.5f, 1f);
            handleRect.anchoredPosition = new Vector2(0f, -10f);
            handleRect.sizeDelta = new Vector2(160f, 16f);

            Image handleImage = handleObject.GetComponent<Image>();
            handleImage.color = HandleColor;
            handleImage.raycastTarget = true;

            return handleImage;
        }

        private static Button CreateToggleButton(
            RectTransform sheet,
            TMP_FontAsset font,
            out RectTransform arrowTransform)
        {
            GameObject buttonObject = new GameObject(
                "ToggleButton",
                typeof(RectTransform),
                typeof(Image),
                typeof(Button));
            buttonObject.transform.SetParent(sheet, false);

            RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
            buttonRect.anchorMin = new Vector2(1f, 1f);
            buttonRect.anchorMax = new Vector2(1f, 1f);
            buttonRect.pivot = new Vector2(1f, 1f);
            buttonRect.anchoredPosition = new Vector2(-24f, -24f);
            buttonRect.sizeDelta = new Vector2(96f, 72f);

            Image buttonImage = buttonObject.GetComponent<Image>();
            buttonImage.color = ButtonColor;

            Button button = buttonObject.GetComponent<Button>();
            button.targetGraphic = buttonImage;

            GameObject arrowObject = new GameObject("Arrow", typeof(RectTransform), typeof(TextMeshProUGUI));
            arrowObject.transform.SetParent(buttonObject.transform, false);

            arrowTransform = arrowObject.GetComponent<RectTransform>();
            arrowTransform.anchorMin = Vector2.zero;
            arrowTransform.anchorMax = Vector2.one;
            arrowTransform.offsetMin = Vector2.zero;
            arrowTransform.offsetMax = Vector2.zero;

            TextMeshProUGUI arrowText = arrowObject.GetComponent<TextMeshProUGUI>();
            arrowText.font = font;
            arrowText.fontSize = 46f;
            arrowText.alignment = TextAlignmentOptions.Center;
            arrowText.color = ButtonTextColor;
            arrowText.text = ">";
            arrowText.raycastTarget = false;

            return button;
        }

        private static void WireController(
            UpgradeSheetController controller,
            RectTransform sheet,
            Button toggleButton,
            RectTransform arrowTransform)
        {
            SerializedObject serializedController = new SerializedObject(controller);
            serializedController.FindProperty("_sheetRoot").objectReferenceValue = sheet;
            serializedController.FindProperty("_closedHeight").floatValue = 120f;
            serializedController.FindProperty("_openHeight").floatValue = 560f;
            serializedController.FindProperty("_expandedHeight").floatValue = 820f;
            serializedController.FindProperty("_openDuration").floatValue = 0.28f;
            serializedController.FindProperty("_closeDuration").floatValue = 0.22f;
            serializedController.FindProperty("_toggleButton").objectReferenceValue = toggleButton;
            serializedController.FindProperty("_arrowTransform").objectReferenceValue = arrowTransform;
            serializedController.FindProperty("_arrowClosedAngle").floatValue = -90f;
            serializedController.FindProperty("_arrowOpenAngle").floatValue = 90f;
            serializedController.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(controller);
        }

        private static void WireDragHandle(GameObject handleObject, UpgradeSheetController controller)
        {
            UpgradeSheetDragHandle dragHandle = handleObject.GetComponent<UpgradeSheetDragHandle>();
            SerializedObject serializedHandle = new SerializedObject(dragHandle);
            serializedHandle.FindProperty("_controller").objectReferenceValue = controller;
            serializedHandle.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(dragHandle);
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
