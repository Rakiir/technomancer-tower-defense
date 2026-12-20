using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Technomancer.EditorTools
{
    /// <summary>
    /// Command-line and menu builds.
    ///
    /// Unity -batchmode -quit -projectPath . -executeMethod Technomancer.EditorTools.BuildScript.BuildAndroid
    ///
    /// Optional environment variables:
    ///   TTD_BUILD_OUTPUT    output path (default Builds/Android/TechnomancerTD-[version].apk or .aab)
    ///   TTD_BUILD_AAB       "1" to build an Android App Bundle instead of an APK
    ///   TTD_VERSION         overrides the version name, TTD_VERSION_CODE the integer version code
    ///   TTD_KEYSTORE_PATH, TTD_KEYSTORE_PASS, TTD_KEYALIAS_NAME, TTD_KEYALIAS_PASS
    ///                       release signing; without them the build is signed with the debug key
    ///
    /// When a variable is unset, the matching GameCI command-line argument is used instead
    /// (-buildVersion, -androidVersionCode, -androidKeystoreName, -androidKeystorePass,
    /// -androidKeyaliasName, -androidKeyaliasPass), because GameCI's container does not pass
    /// custom environment variables through. A -buildVersion of "none" is ignored.
    /// </summary>
    public static class BuildScript
    {
        [MenuItem("Technomancer/Build Android APK")]
        public static void BuildAndroidFromMenu() => Build(false, false);

        [MenuItem("Technomancer/Build Android App Bundle")]
        public static void BuildAndroidBundleFromMenu() => Build(true, false);

        /// <summary>Entry point for -executeMethod; exits with a non-zero code on failure.</summary>
        public static void BuildAndroid() => Build(Env("TTD_BUILD_AAB") == "1", true);

        private static void Build(bool appBundle, bool batch)
        {
            ProjectSetup.ApplyAll();

            string version = Setting("TTD_VERSION", "-buildVersion");
            if (!string.IsNullOrEmpty(version) && version != "none") PlayerSettings.bundleVersion = version;
            if (int.TryParse(Setting("TTD_VERSION_CODE", "-androidVersionCode"), out int code) && code > 0)
                PlayerSettings.Android.bundleVersionCode = code;

            string keystore = Setting("TTD_KEYSTORE_PATH", "-androidKeystoreName");
            bool signed = !string.IsNullOrEmpty(keystore) && File.Exists(keystore);
            PlayerSettings.Android.useCustomKeystore = signed;
            if (signed)
            {
                PlayerSettings.Android.keystoreName = keystore;
                PlayerSettings.Android.keystorePass = Setting("TTD_KEYSTORE_PASS", "-androidKeystorePass");
                PlayerSettings.Android.keyaliasName = Setting("TTD_KEYALIAS_NAME", "-androidKeyaliasName");
                PlayerSettings.Android.keyaliasPass = Setting("TTD_KEYALIAS_PASS", "-androidKeyaliasPass");
            }
            else Debug.LogWarning("[Technomancer] No release keystore configured; signing with the debug key.");

            EditorUserBuildSettings.buildAppBundle = appBundle;
            string output = Env("TTD_BUILD_OUTPUT");
            if (string.IsNullOrEmpty(output))
                output = "Builds/Android/TechnomancerTD-" + PlayerSettings.bundleVersion + (appBundle ? ".aab" : ".apk");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));

            var options = new BuildPlayerOptions
            {
                scenes = new[] { ProjectSetup.ScenePath },
                locationPathName = output,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            bool ok = summary.result == BuildResult.Succeeded;
            Debug.Log(string.Format("[Technomancer] Android build {0}: {1} ({2:N1} MB, {3} errors, {4:N0}s)",
                summary.result, output, summary.totalSize / (1024.0 * 1024.0), summary.totalErrors, summary.totalTime.TotalSeconds));
            if (batch) EditorApplication.Exit(ok ? 0 : 1);
        }

        private static string Env(string name) => Environment.GetEnvironmentVariable(name) ?? "";

        /// <summary>The environment variable if set, otherwise the value after the command-line argument.</summary>
        private static string Setting(string envName, string argName)
        {
            string value = Env(envName);
            if (!string.IsNullOrEmpty(value)) return value;
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == argName && !args[i + 1].StartsWith("-")) return args[i + 1];
            return "";
        }
    }
}
