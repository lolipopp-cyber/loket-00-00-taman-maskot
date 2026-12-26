using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>Builds the APK. Batch mode: -buildTarget Android -executeMethod AndroidBuild.Run</summary>
public static class AndroidBuild
{
    [MenuItem("Loket/Build Android APK")]
    public static void Run()
    {
        var android = NamedBuildTarget.Android;
        PlayerSettings.SetApplicationIdentifier(android, "com.tamanmaskot.loket0000");
        // 64-bit phones reject 32-bit apps, and ARM64 needs IL2CPP.
        PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.bundleVersionCode = 1;
        PlayerSettings.Android.renderOutsideSafeArea = false;
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        EditorUserBuildSettings.buildAppBundle = false;
        AssetDatabase.SaveAssets();

        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Main.unity" },
            locationPathName = "Build/Android/Loket-00-00-Taman-Maskot-Android.apk",
            target = BuildTarget.Android,
            targetGroup = BuildTargetGroup.Android
        });
        Debug.Log("AndroidBuild " + report.summary.result + ", errors " + report.summary.totalErrors);
        if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }
}
