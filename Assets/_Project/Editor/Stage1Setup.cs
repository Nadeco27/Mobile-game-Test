using System;
using System.IO;
using System.Reflection;
using StudioClock.UI;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace StudioClock.EditorTools
{
    /// <summary>
    /// One-shot project bootstrap: folder layout, Android portrait player settings and the
    /// responsive MainScene. Run headless through -executeMethod; safe to run more than once.
    /// </summary>
    public static class Stage1Setup
    {
        private const string SceneFolder = "Assets/_Project/Scenes";
        private const string ScenePath = SceneFolder + "/MainScene.unity";
        private const string AndroidPackageId = "com.studioclock.clockidle";

        private static readonly string[] FolderPaths =
        {
            "Assets/_Project",
            "Assets/_Project/Scripts",
            "Assets/_Project/Scripts/Core",
            "Assets/_Project/Scripts/Clock",
            "Assets/_Project/Scripts/Upgrades",
            "Assets/_Project/Scripts/UI",
            "Assets/_Project/Scripts/Data",
            "Assets/_Project/Prefabs",
            "Assets/_Project/Scenes",
            "Assets/_Project/ScriptableObjects"
        };

        private static readonly string[] EmptyFolderKeepers =
        {
            "Assets/_Project/Scripts/Core",
            "Assets/_Project/Scripts/Clock",
            "Assets/_Project/Scripts/Upgrades",
            "Assets/_Project/Scripts/Data",
            "Assets/_Project/Prefabs",
            "Assets/_Project/ScriptableObjects"
        };

        public static void Apply()
        {
            try
            {
                CreateFolders();
                ConfigureAndroidPlayer();
                BuildMainScene();
                LogDOTweenState();

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                Debug.Log("[Stage1] Complete.");
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Stage1] Failed: {exception}");
                EditorApplication.Exit(1);
            }
        }

        private static void CreateFolders()
        {
            foreach (string path in FolderPaths)
            {
                CreateFolderRecursive(path);
            }

            foreach (string folder in EmptyFolderKeepers)
            {
                string keeperPath = Path.Combine(folder, ".gitkeep");
                if (!File.Exists(keeperPath))
                {
                    File.WriteAllText(keeperPath, string.Empty);
                }
            }

            AssetDatabase.Refresh();
            Debug.Log("[Stage1] Folder layout ready.");
        }

        private static void CreateFolderRecursive(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (string.IsNullOrEmpty(parent))
            {
                return;
            }

            CreateFolderRecursive(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static void ConfigureAndroidPlayer()
        {
            bool switched = EditorUserBuildSettings.SwitchActiveBuildTarget(
                BuildTargetGroup.Android,
                BuildTarget.Android);
            if (!switched)
            {
                Debug.LogWarning("[Stage1] Android build target switch reported failure.");
            }

            PlayerSettings.companyName = "StudioClock";
            PlayerSettings.productName = "ClockIdle";

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;
            PlayerSettings.useAnimatedAutorotation = false;

            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, AndroidPackageId);
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel25;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);

            Debug.Log("[Stage1] Android portrait settings applied.");
        }

        private static void BuildMainScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            CreateCamera();
            CreateEventSystem();
            Canvas canvas = CreateCanvas();
            CreateSafeAreaPanel(canvas.transform);
            CreateUIRoot(canvas.transform);

            bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
            if (!saved)
            {
                throw new IOException($"Could not save scene at {ScenePath}.");
            }

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            Debug.Log("[Stage1] MainScene created and registered as build index 0.");
        }

        private static void CreateCamera()
        {
            GameObject cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            cameraObject.tag = "MainCamera";

            Camera camera = cameraObject.GetComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 5f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.05f, 0.06f, 0.09f, 1f);
            camera.transform.position = new Vector3(0f, 0f, -10f);

            // Added by reflection so this bootstrap does not hard-depend on the URP assembly.
            Type additionalCameraData = Type.GetType(
                "UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            if (additionalCameraData != null)
            {
                cameraObject.AddComponent(additionalCameraData);
            }
        }

        private static void CreateEventSystem()
        {
            GameObject eventSystemObject = new GameObject("EventSystem", typeof(EventSystem));
            ObjectFactory.AddComponent<InputSystemUIInputModule>(eventSystemObject);
        }

        private static Canvas CreateCanvas()
        {
            GameObject canvasObject = new GameObject(
                "Canvas",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster));

            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            return canvas;
        }

        private static void CreateSafeAreaPanel(Transform parent)
        {
            GameObject panel = new GameObject("SafeAreaPanel", typeof(RectTransform));
            panel.transform.SetParent(parent, false);
            Stretch(panel.GetComponent<RectTransform>());
            panel.AddComponent<SafeAreaFitter>();
        }

        private static void CreateUIRoot(Transform parent)
        {
            GameObject uiRoot = new GameObject("UIRoot", typeof(RectTransform));
            uiRoot.transform.SetParent(parent, false);
            Stretch(uiRoot.GetComponent<RectTransform>());
        }

        private static void Stretch(RectTransform rectTransform)
        {
            rectTransform.anchorMin = Vector2.zero;
            rectTransform.anchorMax = Vector2.one;
            rectTransform.offsetMin = Vector2.zero;
            rectTransform.offsetMax = Vector2.zero;
        }

        private static void LogDOTweenState()
        {
            Type dotweenSettings = Type.GetType("DG.Tweening.Core.DOTweenSettings, DOTween");
            bool hasSettingsAsset = File.Exists(Path.Combine("Assets/Resources", "DOTweenSettings.asset"));

            Debug.Log($"[Stage1] DOTween assembly: {(dotweenSettings != null ? "found" : "missing")}. " +
                      $"DOTweenSettings asset: {(hasSettingsAsset ? "found" : "missing - run Tools/Demigiant/DOTween Utility Panel > Setup")}.");
        }
    }
}
