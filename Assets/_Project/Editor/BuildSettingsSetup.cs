using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;

namespace StudioClock.EditorTools
{
    /// <summary>
    /// Applies the shipping Android player profile: portrait, ARM64/IL2CPP, release codegen,
    /// GLES3-first graphics and ASTC textures. Safe to re-run; no scene changes.
    /// </summary>
    public static class BuildSettingsSetup
    {
        private const string AndroidPackageId = "com.studioclock.clockidle";
        private const int TargetFrameRate = 60;

        [MenuItem("StudioClock/Configure Build Settings")]
        public static void Run()
        {
            ConfigureIdentity();
            ConfigureOrientation();
            ConfigureAndroid();
            ConfigureRendering();

            AssetDatabase.SaveAssets();
            Debug.Log(
                "[BuildSettings] Android profile applied: " +
                $"{PlayerSettings.productName} {PlayerSettings.bundleVersion}, " +
                $"minSdk={PlayerSettings.Android.minSdkVersion}, " +
                $"arch={PlayerSettings.Android.targetArchitectures}, " +
                $"backend={PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android)}, " +
                $"frameRate={TargetFrameRate}.");
        }

        private static void ConfigureIdentity()
        {
            PlayerSettings.companyName = "StudioClock";
            PlayerSettings.productName = "ClockIdle";
            PlayerSettings.bundleVersion = "1.0";
            PlayerSettings.Android.bundleVersionCode = 1;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, AndroidPackageId);
        }

        private static void ConfigureOrientation()
        {
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;
            PlayerSettings.useAnimatedAutorotation = false;

            // Editor and desktop standalones open at the authored canvas size.
            PlayerSettings.defaultScreenWidth = 1080;
            PlayerSettings.defaultScreenHeight = 1920;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = false;
        }

        private static void ConfigureAndroid()
        {
            PlayerSettings.SetScriptingBackend(
                NamedBuildTarget.Android,
                ScriptingImplementation.IL2CPP);
            PlayerSettings.SetIl2CppCompilerConfiguration(
                NamedBuildTarget.Android,
                Il2CppCompilerConfiguration.Release);
            PlayerSettings.SetIl2CppCodeGeneration(
                NamedBuildTarget.Android,
                Il2CppCodeGeneration.OptimizeSpeed);
            PlayerSettings.SetManagedStrippingLevel(
                NamedBuildTarget.Android,
                ManagedStrippingLevel.Medium);
            PlayerSettings.SetApiCompatibilityLevel(
                NamedBuildTarget.Android,
                ApiCompatibilityLevel.NET_Standard);

            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel25;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.textureCompressionFormats = new[]
            {
                TextureCompressionFormat.ASTC
            };
            PlayerSettings.Android.optimizedFramePacing = true;

            PlayerSettings.gcIncremental = true;
            PlayerSettings.stripEngineCode = true;
        }

        private static void ConfigureRendering()
        {
            // GLES3 first keeps older phones happy; Vulkan stays as the fallback for modern GPUs.
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(
                BuildTarget.Android,
                new[] { GraphicsDeviceType.OpenGLES3, GraphicsDeviceType.Vulkan });

            DisableHdr();
        }

        private static void DisableHdr()
        {
            const string assetPath = "Assets/Settings/UniversalRP.asset";
            UnityEngine.Object asset = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(
                assetPath);
            if (asset == null)
            {
                Debug.LogWarning($"[BuildSettings] URP asset missing at {assetPath}.");
                return;
            }

            SerializedObject serialized = new SerializedObject(asset);
            SerializedProperty hdr = serialized.FindProperty("m_SupportsHDR");
            if (hdr == null)
            {
                Debug.LogWarning("[BuildSettings] URP asset has no HDR flag to disable.");
                return;
            }

            // The 2D game has no post-processing volumes, so HDR is pure bandwidth on phones.
            hdr.boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        [MenuItem("StudioClock/Log Build Settings")]
        public static void Log()
        {
            Debug.Log(
                "[BuildSettings] active=" + EditorUserBuildSettings.activeBuildTarget +
                $" backend={PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android)}" +
                $" api={PlayerSettings.GetApiCompatibilityLevel(NamedBuildTarget.Android)}" +
                $" minSdk={PlayerSettings.Android.minSdkVersion}" +
                $" targetSdk={PlayerSettings.Android.targetSdkVersion}" +
                $" arch={PlayerSettings.Android.targetArchitectures}" +
                $" stripping={PlayerSettings.GetManagedStrippingLevel(NamedBuildTarget.Android)}" +
                $" il2cpp={PlayerSettings.GetIl2CppCodeGeneration(NamedBuildTarget.Android)}" +
                $" gfx={string.Join(",", PlayerSettings.GetGraphicsAPIs(BuildTarget.Android))}");
        }
    }
}
