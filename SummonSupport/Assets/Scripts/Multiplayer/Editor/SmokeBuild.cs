using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;

public static class SmokeBuild
{
    public static void BuildAndExit()
    {
        // Project rule: test builds go to Builds/Multiplayer_TestBuilds, one folder per build named by date and time.
        string folder = System.IO.Path.GetFullPath(UnityEngine.Application.dataPath + "/../Builds/Multiplayer_TestBuilds/"
            + System.DateTime.Now.ToString("yyyy-MM-dd_HH-mm"));
        System.IO.Directory.CreateDirectory(folder);
        string outputPath = folder + "/SummonSupport.exe";
        string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        BuildReport report = BuildPipeline.BuildPlayer(scenes, outputPath, BuildTarget.StandaloneWindows64, BuildOptions.None);
        UnityEngine.Debug.Log("SMOKE BUILD OUTPUT: " + outputPath);
        EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }
}
