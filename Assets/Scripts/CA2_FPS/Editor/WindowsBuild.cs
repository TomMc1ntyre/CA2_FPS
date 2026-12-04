using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// CA2 editor tool: menu "CA2 > Build Windows".
// Makes the Windows build in the Builds/Windows folder (outside Assets, ignored by Git).
public static class WindowsBuild
{
    [MenuItem("CA2/Build Windows")]
    public static void Build()
    {
        var options = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/CA2_Main.unity" },
            locationPathName = "Builds/Windows/FacilityLockdown.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        PlayerSettings.productName = "Facility Lockdown";
        PlayerSettings.companyName = "Tom McIntyre";
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;

        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result == BuildResult.Succeeded)
        {
            Debug.Log("Windows build succeeded: " + report.summary.outputPath + " (" + report.summary.totalSize / (1024 * 1024) + " MB)");
            EditorUtility.RevealInFinder(report.summary.outputPath);
        }
        else
        {
            Debug.LogError("Windows build failed: " + report.summary.result);
        }
    }
}
