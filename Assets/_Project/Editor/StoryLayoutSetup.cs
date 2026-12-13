using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace StudioClock.EditorTools
{
    /// <summary>
    /// Places the Pay Debt button as a wide call to action under the active-event banner instead
    /// of a narrow strip on the debt gauge. Safe to re-run.
    /// </summary>
    public static class StoryLayoutSetup
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainScene.unity";
        private const string HudName = "Hud";
        private const string TrackerName = "DebtTracker";
        private const string BannerName = "ActiveEventBanner";
        private const string ButtonName = "PayDebtButton";

        private const float ButtonWidth = 520f;
        private const float ButtonHeight = 104f;
        private const float GapBelowBanner = 16f;
        private const float FallbackBannerY = 690f;
        private const float LabelFontSize = 36f;

        [MenuItem("StudioClock/Fix Pay Debt Layout")]
        public static void Run()
        {
            Scene scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            GameObject hudObject = GameObject.Find(HudName);
            GameObject trackerObject = GameObject.Find(TrackerName);
            if (hudObject == null || trackerObject == null)
            {
                Debug.LogError("[StoryLayout] Hud or DebtTracker missing.");
                return;
            }

            Transform tracker = trackerObject.transform;
            Transform button = FindDeep(tracker, ButtonName) ?? FindDeep(hudObject.transform, ButtonName);
            if (button == null)
            {
                Debug.LogError("[StoryLayout] PayDebtButton missing.");
                return;
            }

            RectTransform banner = FindDeep(hudObject.transform, BannerName) as RectTransform;
            float bannerY = banner != null ? banner.anchoredPosition.y : FallbackBannerY;

            RectTransform buttonRect = (RectTransform)button;
            button.SetParent(hudObject.transform, false);
            buttonRect.anchorMin = new Vector2(0.5f, 0f);
            buttonRect.anchorMax = new Vector2(0.5f, 0f);
            buttonRect.pivot = new Vector2(0.5f, 1f);
            buttonRect.anchoredPosition = new Vector2(0f, bannerY - GapBelowBanner);
            buttonRect.sizeDelta = new Vector2(ButtonWidth, ButtonHeight);

            // Sit right after the banner so the CTA covers it, but the debt gauge stays on top.
            int siblingIndex = banner != null ? banner.GetSiblingIndex() + 1 : hudObject.transform.childCount;
            button.SetSiblingIndex(Mathf.Min(siblingIndex, hudObject.transform.childCount - 1));

            TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                label.fontSize = LabelFontSize;
                label.fontStyle = FontStyles.Bold;
            }

            Button payButton = button.GetComponent<Button>();
            if (payButton != null)
            {
                payButton.targetGraphic = button.GetComponent<Image>();
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[StoryLayout] Pay Debt button moved under the event banner and enlarged.");
        }

        private static Transform FindDeep(Transform root, string name)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == name)
                {
                    return child;
                }
            }

            return null;
        }
    }
}
