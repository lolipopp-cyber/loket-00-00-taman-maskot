using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>Builds the PC version. Batch mode: -executeMethod WindowsBuild.Run</summary>
public static class WindowsBuild
{
    public const string Folder = "Build/Windows";

    [MenuItem("Midnight Booth/Build for Windows")]
    public static void Run()
    {
        ProjectSetup.SetupPlayer();
        if (Directory.Exists(Folder)) Directory.Delete(Folder, true);
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Main.unity", MapSetup.ScenePath },
            locationPathName = Folder + "/" + ProjectSetup.ProductName + ".exe",
            target = BuildTarget.StandaloneWindows64,
            targetGroup = BuildTargetGroup.Standalone,
            options = BuildOptions.CompressWithLz4HC
        });
        long size = Directory.Exists(Folder) ? new DirectoryInfo(Folder).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) : 0;
        Debug.Log("WindowsBuild " + report.summary.result + ", errors " + report.summary.totalErrors + ", " + (size / 1048576f).ToString("0") + " MB");
        foreach (var group in report.packedAssets.SelectMany(p => p.contents).GroupBy(c => c.type.Name).Select(g => (g.Key, g.Sum(c => (long)c.packedSize))).OrderByDescending(g => g.Item2).Take(8))
            Debug.Log("WindowsBuild " + group.Key + " " + (group.Item2 / 1048576f).ToString("0.0") + " MB before compression");
        if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }
}
