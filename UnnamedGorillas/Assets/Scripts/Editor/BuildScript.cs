#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class BuildScript
{
    // Unity Build Automation: set "Pre-export method name" to  BuildScript.PreExport
    public static void PreExport()
    {
        ProjectSetup.Run();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        Debug.Log("[BuildScript] Pre-export done. Config objects: " + string.Join(", ", EditorBuildSettings.GetConfigObjectNames()));
    }

    // Optional: command line / custom build method
    public static void BuildAndroid()
    {
        ProjectSetup.Run();
        string output = Environment.GetEnvironmentVariable("UCB_OUTPUT_PATH") ?? "Builds/UnnamedGorillas.apk";

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            locationPathName = output,
            target = BuildTarget.Android,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
        {
            Debug.LogError("Build failed: " + report.summary.totalErrors + " errors");
            EditorApplication.Exit(1);
        }
    }

    [MenuItem("Unnamed Gorillas/Build Android APK")]
    public static void BuildAndroidMenu()
    {
        BuildAndroid();
    }
}
#endif
