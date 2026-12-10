using System;
using StudioClock.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace StudioClock.EditorTools
{
    /// <summary>
    /// Headless checks for the notification dots: sprite, top-right placement, hidden default,
    /// and that each owning button/controller references its badge.
    /// </summary>
    public static class NotificationBadgeValidation
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainScene.unity";
        private const string SpritePath = "Assets/_Project/Art/Sprites/Notification.png";
        private const string UpgradeCardPath = "Assets/_Project/Prefabs/UI/UpgradeCard.prefab";

        [MenuItem("StudioClock/Validate Notification Badges")]
        public static void Run()
        {
            int exitCode = 0;

            try
            {
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(SpritePath);
                if (sprite == null)
                {
                    throw new InvalidOperationException($"Notification sprite missing at {SpritePath}.");
                }

                ValidateSceneBadges(sprite);
                ValidateUpgradeBadge(sprite);

                Debug.Log("[Notification] Badge validation passed.");
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Notification] Badge validation failed: {exception}");
                exitCode = 1;
            }
            finally
            {
                EditorApplication.Exit(exitCode);
            }
        }

        private static void ValidateSceneBadges(Sprite sprite)
        {
            Scene scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            GameObject hud = GameObject.Find("Hud");
            if (hud == null)
            {
                throw new InvalidOperationException("Hud object missing from MainScene.");
            }

            Transform calendarButton = hud.transform.Find("CalendarButton");
            NotificationBadge calendarBadge = ValidateBadge(calendarButton, sprite);
            CalendarOverlayController calendarController =
                UnityEngine.Object.FindFirstObjectByType<CalendarOverlayController>(
                    FindObjectsInactive.Include);
            ExpectReference(
                new SerializedObject(calendarController),
                "_notificationBadge",
                calendarBadge);

            Transform claimButton = hud.transform.Find("ChronoBank/ClaimButton");
            NotificationBadge bankBadge = ValidateBadge(claimButton, sprite);
            ChronoBankView bankView = claimButton != null
                ? claimButton.GetComponentInParent<ChronoBankView>(true)
                : null;
            ExpectReference(new SerializedObject(bankView), "_notificationBadge", bankBadge);

            Debug.Log("[Notification] Scene badges verified (calendar and chrono bank).");
        }

        private static void ValidateUpgradeBadge(Sprite sprite)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(UpgradeCardPath);
            if (prefab == null)
            {
                throw new InvalidOperationException($"Upgrade card prefab missing at {UpgradeCardPath}.");
            }

            Transform costButton = prefab.transform.Find("CostButton");
            NotificationBadge badge = ValidateBadge(costButton, sprite);
            UpgradeItemView itemView = prefab.GetComponent<UpgradeItemView>();
            ExpectReference(new SerializedObject(itemView), "_notificationBadge", badge);

            Debug.Log("[Notification] Upgrade card badge verified.");
        }

        private static NotificationBadge ValidateBadge(Transform parent, Sprite sprite)
        {
            if (parent == null)
            {
                throw new InvalidOperationException("Badge parent button missing.");
            }

            Transform badgeTransform = parent.Find("NotificationBadge");
            if (badgeTransform == null)
            {
                throw new InvalidOperationException($"NotificationBadge missing under {parent.name}.");
            }

            RectTransform rect = badgeTransform.GetComponent<RectTransform>();
            if (rect.anchorMin != Vector2.one || rect.anchorMax != Vector2.one)
            {
                throw new InvalidOperationException("NotificationBadge must anchor to the button's top-right.");
            }

            if (rect.sizeDelta.x < 32f || Math.Abs(rect.sizeDelta.x - rect.sizeDelta.y) > 0.01f)
            {
                throw new InvalidOperationException("NotificationBadge must be a square of at least 32 px.");
            }

            Image image = badgeTransform.GetComponent<Image>();
            if (image == null || image.sprite != sprite)
            {
                throw new InvalidOperationException("NotificationBadge must use Notification.png.");
            }

            if (!image.preserveAspect || image.raycastTarget)
            {
                throw new InvalidOperationException("NotificationBadge must preserve aspect and ignore raycasts.");
            }

            if (image.enabled)
            {
                throw new InvalidOperationException("NotificationBadge must start hidden.");
            }

            NotificationBadge badge = badgeTransform.GetComponent<NotificationBadge>();
            if (badge == null)
            {
                throw new InvalidOperationException("NotificationBadge component missing.");
            }

            SerializedObject serialized = new SerializedObject(badge);
            ExpectReference(serialized, "_icon", image);

            float interval = serialized.FindProperty("_jumpIntervalSeconds").floatValue;
            if (Math.Abs(interval - 7f) > 0.01f)
            {
                throw new InvalidOperationException("NotificationBadge jump interval must be 7 seconds.");
            }

            return badge;
        }

        private static void ExpectReference(
            SerializedObject serialized,
            string field,
            UnityEngine.Object expected)
        {
            if (serialized.targetObject == null)
            {
                throw new InvalidOperationException($"Missing owner for {field}.");
            }

            SerializedProperty property = serialized.FindProperty(field);
            if (property == null || property.objectReferenceValue != expected)
            {
                throw new InvalidOperationException($"{field} is not wired to its NotificationBadge.");
            }
        }
    }
}
