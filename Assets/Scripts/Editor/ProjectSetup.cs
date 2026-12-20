using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Technomancer.EditorTools
{
    /// <summary>
    /// One-click (and automatic, on first open) project configuration: creates the bootstrap scene,
    /// generates config assets, and applies the Android player settings. The game itself is built
    /// entirely from code at runtime by <see cref="Technomancer.Game.Bootstrap"/>, so the scene is empty.
    /// </summary>
    [InitializeOnLoad]
    public static class ProjectSetup
    {
        public const string ProductName = "Technomancer Tower Defense";
        public const string CompanyName = "Technomancer";
        public const string PackageId = "io.github.rakiir.technomancertd";
        public const string Version = "1.0.0";
        public const int VersionCode = 1;
        public const string ScenePath = "Assets/Scenes/Main.unity";
        public const string IconPath = "Assets/Art/AppIcon.png";
        private const string AppliedKey = "Technomancer.ProjectSetup.Applied.v1";

        static ProjectSetup()
        {
            EditorApplication.delayCall += AutoSetup;
        }

        private static void AutoSetup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isBatchMode) return;
            if (!ConfigAssetGenerator.AssetsExist) ConfigAssetGenerator.Generate();
            if (!File.Exists(ScenePath)) EnsureScene();
            // Applied once per project; re-run any time from the Technomancer menu.
            if (EditorPrefs.GetString(AppliedKey, "") != Application.dataPath)
            {
                ApplyPlayerSettings();
                EditorPrefs.SetString(AppliedKey, Application.dataPath);
            }
        }

        [MenuItem("Technomancer/Apply Project Settings")]
        public static void ApplyAll()
        {
            if (!ConfigAssetGenerator.AssetsExist) ConfigAssetGenerator.Generate();
            EnsureScene();
            ApplyPlayerSettings();
            Debug.Log("[Technomancer] Project settings applied.");
        }

        /// <summary>Creates the (empty) bootstrap scene if needed and registers it in the build settings.</summary>
        public static void EnsureScene()
        {
            if (!File.Exists(ScenePath))
            {
                var active = SceneManager.GetActiveScene();
                bool canReplace = string.IsNullOrEmpty(active.path) && !active.isDirty;
                Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
                Scene scene = canReplace
                    ? EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single)
                    : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                EditorSceneManager.SaveScene(scene, ScenePath);
                if (!canReplace) EditorSceneManager.CloseScene(scene, true);
                AssetDatabase.Refresh();
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        public static void ApplyPlayerSettings()
        {
            PlayerSettings.productName = ProductName;
            PlayerSettings.companyName = CompanyName;
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, PackageId);
            PlayerSettings.Android.bundleVersionCode = VersionCode;

            // Portrait only.
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;
            PlayerSettings.Android.startInFullscreen = true;
            PlayerSettings.runInBackground = false;

            // Rendering: gamma space suits the additive neon look and runs everywhere.
            PlayerSettings.colorSpace = ColorSpace.Gamma;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, true);
            PlayerSettings.Android.blitType = AndroidBlitType.Auto;

            // Build: IL2CPP, 32- and 64-bit ARM, modern Android.
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARMv7 | AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel23;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.SetManagedStrippingLevel(BuildTargetGroup.Android, ManagedStrippingLevel.Low);
            PlayerSettings.stripEngineCode = true;

            // Offline and private: no internet permission, no analytics or crash reporting.
            PlayerSettings.Android.forceInternetPermission = false;
            PlayerSettings.Android.forceSDCardPermission = false;
            PlayerSettings.enableCrashReportAPI = false;
            UnityEditor.Analytics.AnalyticsSettings.enabled = false;
            UnityEditor.Analytics.PerformanceReportingSettings.enabled = false;
            UnityEditor.CrashReporting.CrashReportingSettings.enabled = false;

            // Launch screen matches the game background.
            Color bg = new Color32(0x07, 0x0A, 0x1A, 0xFF);
            PlayerSettings.SplashScreen.backgroundColor = bg;
            PlayerSettings.SplashScreen.unityLogoStyle = PlayerSettings.SplashScreen.UnityLogoStyle.LightOnDark;
            PlayerSettings.SplashScreen.animationMode = PlayerSettings.SplashScreen.AnimationMode.Static;
            PlayerSettings.SplashScreen.showUnityLogo = false; // Ignored on licenses that require the logo.
            PlayerSettings.SplashScreen.show = false;          // Ignored on licenses that require a splash.

            ApplyIcon();
            AssetDatabase.SaveAssets();
        }

        private static void ApplyIcon()
        {
            var importer = AssetImporter.GetAtPath(IconPath) as TextureImporter;
            if (importer == null) { Debug.LogWarning("[Technomancer] App icon not found at " + IconPath); return; }
            if (importer.textureCompression != TextureImporterCompression.Uncompressed || importer.mipmapEnabled)
            {
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            if (icon == null) return;
            // The default icon is used for every Android icon size (legacy, round and adaptive
            // fallback) unless a platform-specific override is set in Player Settings.
            PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Unknown, new[] { icon });
        }
    }
}
