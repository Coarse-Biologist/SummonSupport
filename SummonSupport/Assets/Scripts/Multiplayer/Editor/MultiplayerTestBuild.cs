using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Windows player builds for multiplayer testing.
/// Menu builds go to Builds/Multiplayer_TestBuilds/&lt;date_time&gt; and are shared through Google Drive
/// by Tools/BuildSharing/ShareBuild.ps1 (see Docs/SharingBuilds.md).
/// </summary>
public static class MultiplayerTestBuild
{
    static string ProjectRoot => Directory.GetParent(Application.dataPath).FullName;
    static string TestBuildsRoot => Path.Combine(ProjectRoot, "Builds", "Multiplayer_TestBuilds");
    static string ShareScriptPath => Path.Combine(ProjectRoot, "Tools", "BuildSharing", "ShareBuild.ps1");

    [MenuItem("SummonSupport/Builds/Build And Share Test Build")]
    static void BuildAndShare()
    {
        string folder = Path.Combine(TestBuildsRoot, DateTime.Now.ToString("yyyy-MM-dd_HH-mm"));
        if (BuildWindowsPlayer(folder).summary.result != BuildResult.Succeeded)
        {
            UnityEngine.Debug.LogError("Test build failed, nothing was shared.");
            return;
        }
        RunShareScript(folder);
    }

    [MenuItem("SummonSupport/Builds/Share Latest Test Build")]
    static void ShareLatest() => RunShareScript(null);

    [MenuItem("SummonSupport/Builds/Open Test Builds Folder")]
    static void OpenTestBuildsFolder()
    {
        Directory.CreateDirectory(TestBuildsRoot);
        EditorUtility.RevealInFinder(TestBuildsRoot + Path.DirectorySeparatorChar);
    }

    /// <summary>Batchmode entry for smoke tests: -executeMethod MultiplayerTestBuild.SmokeBuildAndExit</summary>
    public static void SmokeBuildAndExit()
    {
        string folder = Path.Combine(Path.GetTempPath(), "SummonSupport-smoke-build-" + DateTime.Now.ToString("yyyyMMdd-HHmm"));
        BuildReport report = BuildWindowsPlayer(folder);
        EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }

    static BuildReport BuildWindowsPlayer(string folder)
    {
        Directory.CreateDirectory(folder);
        string outputPath = Path.Combine(folder, PlayerSettings.productName + ".exe");
        string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        BuildReport report = BuildPipeline.BuildPlayer(scenes, outputPath, BuildTarget.StandaloneWindows64, BuildOptions.None);
        UnityEngine.Debug.Log($"Test build {report.summary.result}: {outputPath}");
        return report;
    }

    /// <summary>Opens a PowerShell window that zips, uploads and lists the build; it stays open to show the links.</summary>
    static void RunShareScript(string buildFolder)
    {
        string args = $"-NoProfile -ExecutionPolicy Bypass -NoExit -File \"{ShareScriptPath}\"";
        if (!string.IsNullOrEmpty(buildFolder))
            args += $" -BuildFolder \"{buildFolder}\"";
        Process.Start(new ProcessStartInfo("powershell.exe", args) { UseShellExecute = true, WorkingDirectory = ProjectRoot });
    }
}
