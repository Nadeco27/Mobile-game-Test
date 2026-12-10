using System;
using System.IO;
using StudioClock.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace StudioClock.EditorTools
{
    /// <summary>
    /// Adds the red notification dot to the calendar launcher, the chrono bank claim button
    /// and the reusable upgrade card. Existing dots are replaced so the setup is idempotent.
    /// </summary>
    public static class NotificationBadgeSetup
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainScene.unity";
        private const string SpritePath = "Assets/_Project/Art/Sprites/Notification.png";
        private const string UpgradeCardPath = "Assets/_Project/Prefabs/UI/UpgradeCard.prefab";

        private const float CalendarBadgeSize = 44f;
        private const float BankBadgeSize = 44f;
        private const float UpgradeBadgeSize = 40f;

        [MenuItem("StudioClock/Build Notification Badges")]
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
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(SpritePath);
                if (sprite == null)
                {
                    throw new IOException($"Notification sprite missing at {SpritePath}.");
                }

                Scene scene = EditorSceneManager.GetActiveScene();
                if (scene.path != ScenePath)
                {
                    scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                }

                BuildSceneBadges(sprite);
                BuildUpgradeBadge(sprite);

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.SaveAssets();

                Debug.Log("[Notification] Badges built for calendar, chrono bank and upgrade cards.");
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Notification] Badge build failed: {exception}");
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

        private static void BuildSceneBadges(Sprite sprite)
        {
            GameObject hud = GameObject.Find("Hud");
            if (hud == null)
            {
                throw new IOException("Hud object missing from MainScene.");
            }

            Transform calendarButton = hud.transform.Find("CalendarButton");
            if (calendarButton == null)
            {
                throw new IOException("Hud/CalendarButton missing; run Build Calendar Overlay first.");
            }

            NotificationBadge calendarBadge =
                AttachBadge(calendarButton, sprite, CalendarBadgeSize);
            CalendarOverlayController calendarController =
                UnityEngine.Object.FindFirstObjectByType<CalendarOverlayController>(
                    FindObjectsInactive.Include);
            if (calendarController == null)
            {
                throw new IOException("CalendarOverlayController missing from MainScene.");
            }

            SerializedObject calendarSerialized = new SerializedObject(calendarController);
            calendarSerialized.FindProperty("_notificationBadge").objectReferenceValue = calendarBadge;
            calendarSerialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(calendarController);

            Transform chronoBank = hud.transform.Find("ChronoBank");
            Transform claimButton = chronoBank != null ? chronoBank.Find("ClaimButton") : null;
            if (claimButton == null)
            {
                throw new IOException("Hud/ChronoBank/ClaimButton missing; run Add New Upgrades first.");
            }

            NotificationBadge bankBadge = AttachBadge(claimButton, sprite, BankBadgeSize);
            ChronoBankView bankView = chronoBank.GetComponent<ChronoBankView>();
            if (bankView == null)
            {
                throw new IOException("ChronoBankView missing on Hud/ChronoBank.");
            }

            SerializedObject bankSerialized = new SerializedObject(bankView);
            bankSerialized.FindProperty("_notificationBadge").objectReferenceValue = bankBadge;
            bankSerialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(bankView);
        }

        private static void BuildUpgradeBadge(Sprite sprite)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(UpgradeCardPath) == null)
            {
                throw new IOException($"Upgrade card prefab missing at {UpgradeCardPath}.");
            }

            using (PrefabUtility.EditPrefabContentsScope scope =
                new PrefabUtility.EditPrefabContentsScope(UpgradeCardPath))
            {
                GameObject root = scope.prefabContentsRoot;
                UpgradeItemView itemView = root.GetComponent<UpgradeItemView>();
                if (itemView == null)
                {
                    throw new IOException("UpgradeCard prefab is missing UpgradeItemView.");
                }

                Transform costButton = root.transform.Find("CostButton");
                if (costButton == null)
                {
                    throw new IOException("UpgradeCard/CostButton missing; rebuild the upgrade card first.");
                }

                NotificationBadge badge = AttachBadge(costButton, sprite, UpgradeBadgeSize);

                SerializedObject serializedView = new SerializedObject(itemView);
                serializedView.FindProperty("_notificationBadge").objectReferenceValue = badge;
                serializedView.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static NotificationBadge AttachBadge(Transform parent, Sprite sprite, float size)
        {
            Transform existing = parent.Find("NotificationBadge");
            if (existing != null)
            {
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
            }

            GameObject badgeObject = new GameObject(
                "NotificationBadge",
                typeof(RectTransform),
                typeof(Image),
                typeof(NotificationBadge));
            badgeObject.transform.SetParent(parent, false);
            badgeObject.transform.SetAsLastSibling();

            RectTransform rect = badgeObject.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(1f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(size, size);

            Image image = badgeObject.GetComponent<Image>();
            image.sprite = sprite;
            image.color = Color.white;
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.enabled = false;

            NotificationBadge badge = badgeObject.GetComponent<NotificationBadge>();
            SerializedObject serializedBadge = new SerializedObject(badge);
            serializedBadge.FindProperty("_icon").objectReferenceValue = image;
            serializedBadge.ApplyModifiedPropertiesWithoutUndo();

            return badge;
        }
    }
}
